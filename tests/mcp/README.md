# Pruebas del servidor MCP

Estado verificado: **28/11/2026**.

## Smoke HTTP

Requiere la app arrancada, `/mcp` activo y un token válido:

```powershell
$env:Mcp__Http__Enabled = "true"
$env:MCP_HTTP_URL = "http://127.0.0.1:5068/mcp"
$env:MCP_HTTP_TOKEN = "<token>"
python tests/mcp/http_smoke.py
```

Comprueba initialize, tools/list, tools/call y rechazo de token incorrecto.
Sin token el endpoint debe responder **401**.

Si el endpoint está desactivado, `/mcp` también responde 401 y el smoke HTTP falla:
eso no es un fallo de las tools.

## Smoke del protocolo stdio

```powershell
$env:DOCUSEARCH_MCP_CONNECTION = "Server=127.0.0.1,14331;Database=DocuSearch;User Id=sa;Password=<secreto>;TrustServerCertificate=True;Encrypt=False"
$env:DOCUSEARCH_MCP_USER = "<usuario-activo@ejemplo>"
python tests/mcp/smoke.py
```

Comprueba:

- `initialize`,
- `tools/list` con las 4 tools,
- `list_documents`,
- `search_documents`,
- `get_document_page`,
- `rag_query`.

Resultado observado en la demo:

```text
OK tools: ['get_document_page', 'list_documents', 'rag_query', 'search_documents']
OK search_documents: 3 resultado(s)
OK get_document_page: MAN-2026-79618166FCB9
OK rag_query: 13 expediente(s) accesible(s).
```

## RBAC con usuario de bajo privilegio

Crear o usar un usuario `consultor` activo en la base de prueba:

```powershell
$env:DOCUSEARCH_MCP_USER = "<usuario-consultor@ejemplo>"
$env:MCP_EXPECT_RESTRICTED = "1"
$env:MCP_PAGE_CODE = "REG-2026-55F63E9C1E3F"
python tests/mcp/smoke.py
```

Esperado:

- el listado no contiene documentos `Confidencial` ni `Estrictamente Secreto`;
- `get_document_page` responde `not_authorized`;
- las suites no fallan.

## Arnés pytest

```powershell
python -m pip install -r tests/mcp/requirements.txt

$env:DOCUSEARCH_MCP_CONNECTION = "Server=127.0.0.1,14331;Database=DocuSearch;User Id=sa;Password=<secreto>;TrustServerCertificate=True;Encrypt=False"
$env:DOCUSEARCH_MCP_USER = "<usuario-admin@ejemplo>"
$env:MCP_LOW_USER = "<usuario-consultor@ejemplo>"
$env:MCP_RESTRICTED_DOCUMENT_CODE = "REG-2026-55F63E9C1E3F"

python -m pytest tests/mcp -q
```

Estado stdio observado: **14 passed**.

Para el ciclo HTTP y de tokens:

```powershell
$env:Mcp__Http__Enabled = "true"
$env:MCP_HTTP_URL = "http://127.0.0.1:5068/mcp"
$env:MCP_HTTP_TOKEN = "<token>"
$env:MCP_ADMIN_EMAIL = "<usuario-admin@ejemplo>"
$env:MCP_ADMIN_TOTP_SECRET = "<secreto-totp>"
python -m pytest tests/mcp -q
```

- Sin `MCP_HTTP_TOKEN`, se omiten las pruebas que requieren token.
- Sin `MCP_ADMIN_*`, se omiten el ciclo de revocación y la comprobación de auditoría.
- **Las pruebas HTTP que no dependen de `MCP_HTTP_TOKEN` sí se ejecutan**; requieren
  `/mcp` activo. Con el endpoint apagado fallan con 401 y el resultado no es concluyente.
- Fallos de snippet o página indican regresiones reales del contrato.
