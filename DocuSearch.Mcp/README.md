# Servidor MCP de DocuSearch

> **Estado verificado:** 28/11/2026.

Dos transportes con el mismo contrato **read-only**:

- **stdio**: proceso separado `DocuSearch.Mcp`, pensado para OpenCode/Claude Desktop local.
- **HTTP**: endpoint `/mcp` de la app, autenticado con Bearer y tokens por usuario en SQL.

El HTTP está **desactivado por defecto** (`Mcp:Http:Enabled=false`). El servidor no
tiene tools de escritura, aprobación, administración, SQL libre ni shell.

## Requisitos

- .NET 10.
- SQL Server con la base `DocuSearch` migrada (incluye `McpApiTokens`).
- stdio: `DOCUSEARCH_MCP_USER` y `DOCUSEARCH_MCP_CONNECTION`.
- HTTP: `Mcp__Http__Enabled=true` y un token creado por la API administrativa.
- Permiso de lectura SQL para el proceso/usuario configurado.
- Un usuario activo en `Users`; el rol y departamento se leen de SQL.

No se guardan secretos en el repositorio.

## Transportes

### stdio

La identidad se fija por entorno; el cliente MCP no puede elegir usuario ni rol.

```powershell
$env:DOCUSEARCH_MCP_CONNECTION = "Server=127.0.0.1,14331;Database=DocuSearch;User Id=sa;Password=<secreto>;TrustServerCertificate=True;Encrypt=False"
$env:DOCUSEARCH_MCP_USER = "<usuario-activo@ejemplo>"
dotnet build DocuSearch.Mcp/DocuSearch.Mcp.csproj -c Debug
python tests/mcp/smoke.py
```

Resultado de referencia:

```text
OK tools: ['get_document_page', 'list_documents', 'rag_query', 'search_documents']
OK search_documents: 3 resultado(s)
OK get_document_page: MAN-2026-79618166FCB9
OK rag_query: 13 expediente(s) accesible(s).
```

### HTTP

```powershell
$env:Mcp__Http__Enabled = "true"
```

Endpoint: `http://127.0.0.1:5068/mcp`.

Crear un token con cookie de administrador:

```powershell
curl.exe -s -b cookies.txt -H "Content-Type: application/json" `
  -X POST http://127.0.0.1:5068/api/mcp/tokens `
  --data '{"name":"OpenCode","validDays":90}'
```

La respuesta incluye `token` **una sola vez**. Se guarda solo su SHA-256.

Listar y revocar:

```powershell
curl.exe -s -b cookies.txt http://127.0.0.1:5068/api/mcp/tokens
curl.exe -s -b cookies.txt -X DELETE http://127.0.0.1:5068/api/mcp/tokens/<id>
```

- Sin token, incorrecto, revocado, vencido o endpoint desactivado: **401**.
- Con token válido: JSON-RPC MCP y RBAC real del usuario.
- Rate limit: `Mcp:RateLimitPerMinute` (60 por defecto), por usuario o IP.
- Scopes: se almacenan como `documents:read`; hoy el control efectivo es RBAC.
- `Mcp__Http__User`/`Mcp__Http__Token` son solo compatibilidad de arranque local.
  Los tokens nuevos deben crearse por la API y guardarse como secreto.

## Tools

| Tool | Parámetros | Resultado |
|---|---|---|
| `list_documents` | `limit` 1–20 | Metadatos de documentos legibles |
| `search_documents` | `query` 1–2000; `limit` 1–20 | Hits léxicos con snippet ≤ 500 caracteres |
| `get_document_page` | `documentCode`, `page` 1–1000 | Texto de página autorizada ≤ 20 000 caracteres |
| `rag_query` | `question` 1–2000 | Respuesta extractiva con fuentes; no llama a un LLM |

Todas las tools:

- resuelven identidad desde el servidor o el token; nunca desde argumentos;
- aplican `Permissions`/`DocumentService`;
- registran `MCP_TOOL` en auditoría;
- devuelven `not_authorized` genérico cuando el recurso no es legible;
- no escriben documentos ni exponen administración.

### Diferencias importantes con el diseño inicial

- `search_documents` usa búsqueda **léxica** (`LocalSearch`), no el retrieval híbrido.
- `rag_query` es **extractivo**; no acepta `generate` y no llama a OpenCode/DeepSeek.
- No hay tools `get_audit_summary`, `get_rag_metrics` ni resources/prompts MCP.

## Compilar

```powershell
dotnet build DocuSearch.Mcp/DocuSearch.Mcp.csproj -c Release
```

## Registrar en OpenCode

### stdio

```json
{
  "mcp": {
    "docusearch": {
      "type": "local",
      "command": ["<RUTA_REPO>/DocuSearch.Mcp/bin/Release/net10.0/DocuSearch.Mcp.exe"],
      "environment": {
        "DOCUSEARCH_MCP_USER": "<usuario-activo@ejemplo>",
        "DOCUSEARCH_MCP_CONNECTION": "<cadena-sql>"
      },
      "enabled": true
    }
  }
}
```

### HTTP

Usa `DocuSearch.Mcp/opencode.remote.sample.json` y sustituye el token. La URL es
`http://127.0.0.1:5068/mcp`.

## Pruebas

```powershell
# stdio
$env:DOCUSEARCH_MCP_CONNECTION = "Server=127.0.0.1,14331;Database=DocuSearch;User Id=sa;Password=<secreto>;TrustServerCertificate=True;Encrypt=False"
$env:DOCUSEARCH_MCP_USER = "<usuario-activo@ejemplo>"
python tests/mcp/smoke.py

# HTTP con token creado por la API y endpoint activo
$env:MCP_HTTP_URL = "http://127.0.0.1:5068/mcp"
$env:MCP_HTTP_TOKEN = "dsmcp_..."
python tests/mcp/http_smoke.py
```

Suite pytest:

```powershell
$env:MCP_LOW_USER = "<usuario-consultor@ejemplo>"
$env:MCP_RESTRICTED_DOCUMENT_CODE = "REG-2026-55F63E9C1E3F"
python -m pytest tests/mcp -q
```

Estado stdio verificado: **14 passed**. La suite HTTP requiere endpoint activo,
`MCP_HTTP_TOKEN` y credenciales de administrador para el ciclo de tokens/auditoría.
Con el endpoint apagado, las pruebas HTTP fallan con 401 y no son concluyentes.

## Limitaciones

- La API de tokens no tiene UI; se gestiona por endpoints administrativos.
- `rag_query` es extractivo; no usa OpenCode/DeepSeek ni LangGraph.
- `search_documents` es léxico, no híbrido.
- El rate limit es global para `/mcp`, no por tool.
- Los scopes se guardan, pero no se aplican por tool.
- No hay tools de escritura, aprobación, administración ni SQL libre.
- El transporte stdio no abre puertos.
