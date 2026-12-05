# MCP en DocuSearch AI — estado e implementación

> **Estado verificado:** 28/11/2026.
>
> El servidor MCP está implementado en dos transportes: **stdio** (`DocuSearch.Mcp`) y
> **HTTP** (`/mcp` en la app). Es de solo lectura, reutiliza el RBAC de DocuSearch y
> registra cada llamada como `MCP_TOOL`. El HTTP está desactivado por defecto
> (`Mcp:Http:Enabled=false`).

## 1. Resumen

MCP (**Model Context Protocol**) es la capa de contrato entre un cliente de IA
(OpenCode, Claude Desktop, Cursor, un agente propio) y las capacidades autorizadas
de DocuSearch. No es un modelo, no sustituye a RAG, RBAC ni AG-02 y no añade
herramientas de escritura.

| Capacidad | Estado |
|---|---|
| Servidor stdio `DocuSearch.Mcp` | Implementado |
| Endpoint HTTP `/mcp` | Implementado, desactivado por defecto |
| Tools read-only | Implementadas: 4 |
| Identidad stdio | `DOCUSEARCH_MCP_USER` |
| Identidad HTTP | Bearer token por usuario en SQL; fallback de configuración local |
| RBAC | `DocumentService`/`Permissions` en cada llamada |
| Auditoría | `MCP_TOOL` por llamada, sin contenido documental |
| Rate limit HTTP | `Mcp:RateLimitPerMinute`, 60/min por usuario/IP |
| Escritura/administración por MCP | No implementada; prohibida por diseño |

## 2. Arquitectura real

```text
Cliente MCP
  ├─ stdio: DocuSearch.Mcp (proceso .NET)
  │    └─ DOCUSEARCH_MCP_USER + DOCUSEARCH_MCP_CONNECTION
  │
  └─ HTTP: POST /mcp
       └─ Bearer dsmcp_… → McpHttpAuth → McpTokenService → SQL

                    ▼
             McpIdentity
       stdio: variable de entorno
       HTTP: claims del token validado
                    ▼
       ReadOnlyDocumentTools
       ├─ list_documents
       ├─ search_documents
       ├─ get_document_page
       └─ rag_query
                    ▼
       DocumentService.LoadAsync()
       Permissions.CanRead() / RBAC real
                    ▼
       JSON + evento de auditoría MCP_TOOL
```

### Ubicación de archivos

```text
DocuSearch.Mcp/
├─ Program.cs                  # host stdio + DI
├─ DocuSearch.Mcp.csproj
├─ opencode.sample.json
├─ opencode.remote.sample.json
└─ README.md

Services/Mcp/
├─ ReadOnlyDocumentTools.cs    # las 4 tools
├─ McpIdentity.cs              # identidad stdio/HTTP
├─ McpHttpAuth.cs              # validación Bearer
├─ McpHttpOptions.cs           # configuración HTTP
└─ McpTokenService.cs          # tokens, hash, expiración y revocación

Data/Migrations/20261120143619_McpApiTokens.cs
tests/mcp/
```

## 3. Tools y contrato actual

Todas las tools reciben la identidad del servidor o del token. **Ninguna acepta
usuario, rol, departamento, SQL ni ruta de archivo como argumento.**

### `list_documents`

```json
{ "limit": 20 }
```

- `limit`: 1–20; por defecto 20.
- Devuelve metadatos de documentos legibles: `internalCode`, `title`, `department`,
  `confidentiality`, `pageCount`, `category`.
- No devuelve texto completo.

### `search_documents`

```json
{ "query": "nivel de servicio", "limit": 8 }
```

- `query`: 1–2000 caracteres.
- `limit`: 1–20; por defecto 8.
- Usa `LocalSearch` **léxico** sobre el snapshot autorizado. No usa Pinecone ni el
  retrieval híbrido del asistente.
- Cada hit devuelve `internalCode`, `title`, `pageNumber`, `snippet` (máximo 500
  caracteres) y `score`.

### `get_document_page`

```json
{ "documentCode": "CNT-2026-…", "page": 4 }
```

- `documentCode`: obligatorio.
- `page`: 1–1000 y existente en el documento.
- Devuelve `internalCode`, `title`, `pageNumber` y `text` (máximo 20 000 caracteres).
- Si el documento no es legible: `{ "error": "not_authorized" }` sin revelar si existe.

### `rag_query`

```json
{ "question": "¿Qué nivel de servicio garantiza el contrato?" }
```

- `question`: 1–2000 caracteres.
- Devuelve una respuesta **extractiva** generada por `LocalAgent.AnswerFromSources`.
- No llama a OpenCode, DeepSeek ni LangGraph.
- Incluye `text` y `sources`; cada fuente se limita a 500 caracteres de snippet.
- No existe el parámetro `generate` que aparecía en la propuesta inicial.

## 4. Identidad y tokens

### stdio

- `DOCUSEARCH_MCP_USER`: correo de un usuario activo en `Users`.
- `DOCUSEARCH_MCP_CONNECTION` o `ConnectionStrings__Documents`: cadena SQL.
- El rol y departamento se leen de SQL; no se aceptan desde el cliente.

### HTTP

- Cabecera `Authorization: Bearer dsmcp_…`.
- `McpTokenService` busca el **SHA-256** en `McpApiTokens`, comprueba revocación,
  expiración y que el usuario siga activo, y actualiza `LastUsedUtc`.
- La respuesta `POST /api/mcp/tokens` sample el token una sola vez; no se guarda en claro.
- El token se crea con `scopes = "documents:read"`. **Hoy los scopes se almacenan
  como metadato, pero no se aplican por tool**; el control efectivo es RBAC.
- `Mcp__Http__User`/`Mcp__Http__Token` existen solo como compatibilidad de arranque
  local. Para producción, usar tokens de la API.

Endpoints administrativos (cookie de administración):

```text
GET    /api/mcp/tokens
POST   /api/mcp/tokens
DELETE /api/mcp/tokens/{id}
```

## 5. Configuración

`appsettings.json`:

```json
"Mcp": {
  "Http": {
    "Enabled": false
  },
  "RateLimitPerMinute": 60
}
```

Variables útiles:

```powershell
$env:Mcp__Http__Enabled = "true"
$env:Mcp__RateLimitPerMinute = "60"
```

El rate limit se aplica a `/mcp` por correo del usuario o, si no hay correo, por IP.
No es un límite independiente por tool.

## 6. RBAC, auditoría y límites

- Cada tool carga `DocumentService.LoadAsync()` y usa `Permissions.CanRead`.
- Un documento no autorizado devuelve `not_authorized` genérico.
- La auditoría registra `MCP_TOOL` con tool, usuario, estado
  (`EXITOSO`/`DENEGADO`/`ERROR`) y duración. No guarda texto documental.
- No hay tools de escritura, borrado, aprobación, administración, SQL libre ni shell.
- Límites actuales: query/pregunta 2000 caracteres; list/search 20 resultados;
  snippet 500; página 20 000 caracteres.

## 7. Registro en OpenCode

### stdio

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

No guardar contraseñas, tokens ni secretos TOTP en la configuración MCP.

### HTTP

Ver `DocuSearch.Mcp/opencode.remote.sample.json`. La URL local es
`http://127.0.0.1:5068/mcp` y requiere `Mcp:Http:Enabled=true` y un Bearer válido.

## 8. Pruebas: estado real

Pruebas stdio verificadas el 28/11/2026:

```text
python tests/mcp/smoke.py
OK tools: ['get_document_page', 'list_documents', 'rag_query', 'search_documents']
OK search_documents: 3 resultado(s)
OK get_document_page: MAN-2026-79618166FCB9
OK rag_query: 13 expediente(s) accesible(s).
```

Con el usuario de bajo privilegio (`consultor`), el listado excluye
Confidencial/Secreto y la página restringida devuelve `not_authorized`.

Suite pytest stdio (sin HTTP/auditoría/token):

```text
14 passed
```

La suite HTTP completa requiere:

1. `Mcp__Http__Enabled=true`.
2. `MCP_HTTP_TOKEN` para las pruebas de token válido.
3. `MCP_ADMIN_EMAIL` y `MCP_ADMIN_TOTP_SECRET` para el ciclo de tokens y auditoría.

Sin el endpoint activo, las pruebas que esperan HTTP fallan con 401; no deben
interpretarse como un fallo del servidor MCP. Ver `MCP-PRUEBAS.md`.

## 9. Limitaciones y pendientes

- HTTP desactivado por defecto y sin UI de administración de tokens.
- `search_documents` es léxico: no usa el retrieval híbrido del RAG.
- `rag_query` es extractivo: no genera con OpenCode/DeepSeek ni LangGraph.
- No hay resources/prompts MCP ni tools de auditoría/métricas.
- Los scopes del token se guardan, pero todavía no se aplican por tool.
- El rate limit es global para `/mcp`, no por herramienta.
- El transporte stdio no abre puertos y usa la identidad del proceso.

## 10. Historial

La propuesta original de implementación (Fase 1 stdio + Fase 2 HTTP) quedó
materializada en el código actual. Las diferencias principales respecto a aquella
propuesta son:

- `search_documents` usa búsqueda léxica, no híbrida.
- `rag_query` es extractivo y no acepta `generate`.
- `get_audit_summary`, `get_rag_metrics` y resources/prompts no están implementados.
- La identidad stdio es `DOCUSEARCH_MCP_USER`, no `Mcp:UserEmail`.
- La autenticación HTTP usa tokens SQL; la configuración `User/Token` es solo legacy.
