# Cómo probar MCP en DocuSearch

> **Estado verificado:** 28/11/2026.
>
> Hay dos transportes: **stdio** (`DocuSearch.Mcp`) y **HTTP** (`/mcp`).
> El HTTP está desactivado por defecto (`Mcp:Http:Enabled=false`). Las pruebas stdio
> funcionan sin OpenCode ni modelo generativo; `rag_query` es extractivo.

## Requisitos generales

- `DocuSearch.Mcp` compilado: `dotnet build DocuSearch.Mcp/DocuSearch.Mcp.csproj -c Debug`.
- Base `DocuSearch` migrada.
- Un usuario **activo** en `Users`, con su rol y departamento reales.
- `DOCUSEARCH_MCP_CONNECTION` o `ConnectionStrings__Documents` para stdio.
- No guardar contraseñas, tokens ni secretos TOTP en el repositorio.

---

## Opción A — stdio

### 1. Compilar

```powershell
dotnet build DocuSearch.Mcp/DocuSearch.Mcp.csproj -c Debug
```

### 2. Definir identidad y conexión

```powershell
$env:DOCUSEARCH_MCP_CONNECTION = "Server=127.0.0.1,14331;Database=DocuSearch;User Id=sa;Password=<secreto>;TrustServerCertificate=True;Encrypt=False"
$env:DOCUSEARCH_MCP_USER = "<usuario-activo@ejemplo>"
```

`DOCUSEARCH_MCP_USER` debe existir en `Users`, estar `Activo` y tener un rol real.
El servidor lee el rol y el departamento de SQL; no se aceptan desde el cliente.

### 3. Ejecutar el smoke test

```powershell
python tests/mcp/smoke.py
```

Salida observada en el entorno de demostración (puede variar el número de documentos):

```text
OK tools: ['get_document_page', 'list_documents', 'rag_query', 'search_documents']
OK search_documents: 3 resultado(s)
OK get_document_page: MAN-2026-79618166FCB9
OK rag_query: 13 expediente(s) accesible(s).
```

### 4. Probar RBAC con un usuario de bajo privilegio

```powershell
$env:DOCUSEARCH_MCP_USER = "<usuario-consultor@ejemplo>"
$env:MCP_EXPECT_RESTRICTED = "1"
$env:MCP_PAGE_CODE = "REG-2026-55F63E9C1E3F"
python tests/mcp/smoke.py
```

Esperado:

- el listado no contiene documentos `Confidencial` ni `Estrictamente Secreto`;
- `get_document_page` devuelve `not_authorized`;
- `rag_query` solo cuenta las fuentes accesibles (12 en la demo, frente a 13 del admin).

### 5. OpenCode con stdio

En la configuración de OpenCode:

```json
{
  "mcp": {
    "docusearch": {
      "type": "local",
      "command": ["<RUTA_REPO>/DocuSearch.Mcp/bin/Debug/net10.0/DocuSearch.Mcp.exe"],
      "environment": {
        "DOCUSEARCH_MCP_USER": "<usuario-activo@ejemplo>",
        "DOCUSEARCH_MCP_CONNECTION": "<cadena-sql>"
      },
      "enabled": true
    }
  }
}
```

Arranca OpenCode desde una consola que tenga definidas las variables.

---

## Opción B — HTTP `/mcp`

### 1. Activar el endpoint

Por defecto está desactivado en `appsettings.json`:

```json
"Mcp": {
  "Http": { "Enabled": false },
  "RateLimitPerMinute": 60
}
```

En local:

```powershell
$env:Mcp__Http__Enabled = "true"
dotnet run --project DocuSearch.csproj
```

En Docker, añade `Mcp__Http__Enabled=true` al arranque del contenedor y reinícialo.

### 2. Crear un token

El endpoint administrativo exige una **cookie de sesión de administrador**.
Inicia sesión en la app y, desde la misma pestaña, ejecuta en DevTools:

```js
fetch('/api/mcp/tokens', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ name: 'Prueba MCP', validDays: 7 })
}).then(r => r.json()).then(console.log)
```

Copia el campo `token`; **solo se muestra una vez**. Se guarda únicamente su SHA-256.

Listar y revocar:

```js
fetch('/api/mcp/tokens').then(r => r.json()).then(console.log)
fetch('/api/mcp/tokens/<id>', { method: 'DELETE' }).then(r => console.log(r.status))
```

Los endpoints también responden por `curl` usando la cookie de sesión.

### 3. Probar el endpoint

```powershell
$env:MCP_HTTP_URL = "http://127.0.0.1:5068/mcp"
$env:MCP_HTTP_TOKEN = "dsmcp_..."
python tests/mcp/http_smoke.py
```

Esperado:

```text
OK initialize
OK tools: ['get_document_page', 'list_documents', 'rag_query', 'search_documents']
OK tools/call list_documents
OK token incorrecto rechazado
```

Sin token, token incorrecto, revocado o vencido: **401**. El endpoint desactivado
también devuelve 401 antes de llegar a las tools.

### 4. OpenCode con HTTP

Usa `DocuSearch.Mcp/opencode.remote.sample.json` y sustituye el token:

```json
{
  "mcp": {
    "docusearch": {
      "type": "remote",
      "url": "http://127.0.0.1:5068/mcp",
      "headers": { "Authorization": "Bearer dsmcp_..." },
      "enabled": true
    }
  }
}
```

---

## Suite pytest completa

Instalar dependencias:

```powershell
python -m pip install -r tests/mcp/requirements.txt
```

Configurar las pruebas stdio:

```powershell
$env:DOCUSEARCH_MCP_CONNECTION = "Server=127.0.0.1,14331;Database=DocuSearch;User Id=sa;Password=<secreto>;TrustServerCertificate=True;Encrypt=False"
$env:DOCUSEARCH_MCP_USER = "<usuario-admin@ejemplo>"
$env:MCP_LOW_USER = "<usuario-consultor@ejemplo>"
$env:MCP_RESTRICTED_DOCUMENT_CODE = "REG-2026-55F63E9C1E3F"
python -m pytest tests/mcp -q
```

Estado stdio verificado el 28/11/2026:

```text
14 passed
```

Para el ciclo HTTP completo hay que activar el endpoint y aportar un token:

```powershell
$env:Mcp__Http__Enabled = "true"
$env:MCP_HTTP_URL = "http://127.0.0.1:5068/mcp"
$env:MCP_HTTP_TOKEN = "dsmcp_..."
$env:MCP_ADMIN_EMAIL = "<usuario-admin@ejemplo>"
$env:MCP_ADMIN_TOTP_SECRET = "<secreto-totp>"
python -m pytest tests/mcp -q
```

Advertencia: si `/mcp` está desactivado, las pruebas que esperan HTTP fallan con
**401**, no porque las tools estén mal, sino porque el endpoint no está habilitado.
Las pruebas `test_missing_token_is_rejected` y `test_wrong_token_is_rejected` también
dependen de que `/mcp` responda; con el endpoint apagado el resultado no es concluyente.

## Prueba manual JSON-RPC

Con el endpoint HTTP activo y un token válido:

```powershell
$headers = @{
  Authorization = "Bearer dsmcp_..."
  Accept = "application/json, text/event-stream"
}
$body = '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"manual","version":"1.0"}}}'
Invoke-WebRequest -Uri 'http://127.0.0.1:5068/mcp' -Method POST -Headers $headers `
  -ContentType 'application/json' -Body $body -UseBasicParsing
```

La respuesta es `text/event-stream`; la línea `data:` contiene el JSON.

## Problemas frecuentes

| Síntoma | Causa probable |
|---|---|
| `401` en todas las llamadas HTTP | `Mcp:Http:Enabled=false`, token revocado/vencido o encabezado incorrecto |
| `401` solo en pruebas pytest HTTP | Endpoint desactivado; actívalo o ejecuta solo la parte stdio |
| `rate_limited` | `Mcp:RateLimitPerMinute` agotado; espera la ventana de un minuto |
| `Falta DOCUSEARCH_MCP_USER` | Variable no definida en la consola que lanza stdio |
| No enumera tools | Ruta del DLL incorrecta o `DocuSearch.Mcp` no compilado |
| No conecta a SQL | Cadena incorrecta; en Docker local usa el proxy `14331` |
| Usuario sin documentos | Usuario inactivo, rol sin acceso o departamento distinto |
| TOTP rechazado | Código de 30 s reutilizado; espera al siguiente intervalo |

## Comandos de verificación rápida

```powershell
dotnet build DocuSearch.sln -c Debug
python tests/mcp/smoke.py          # stdio
python tests/mcp/http_smoke.py     # HTTP, requiere endpoint activo y token
python -m pytest tests/mcp -q      # suite completa según variables disponibles
```
