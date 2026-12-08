# DocuSearch AI: migración a LLM y herramientas de Microsoft con gobernanza de datos

**Fecha de corte:** 08/12/2026

## Resumen y recomendación

Todo el motor de IA de DocuSearch puede pasar a Microsoft Foundry sin reescribir la aplicación. La pieza que aporta la gobernanza de datos es **Microsoft Purview**, pero solo aplica sus políticas a llamadas hechas con la identidad del usuario en **Entra ID**. Por eso el primer paso no es cambiar de modelo, sino de inicio de sesión.

Recomendación, en este orden:

1. **Identidad:** sustituir el login propio con TOTP por Entra ID (SSO y MFA corporativos). Es el requisito de Purview y de la seguridad por documento en Azure.
2. **Modelos:** llamar a Azure OpenAI en Foundry con despliegue *Data Zone* (los datos se procesan solo dentro de la zona elegida, EU o US). DeepSeek-V4-Flash también se vende en Foundry con Data Zone Europa, así que el cambio puede empezar con el mismo modelo que se usa hoy, ya bajo contrato de Microsoft.
3. **Gobernanza:** activar Purview para Foundry (auditoría, eDiscovery, retención, etiquetas de confidencialidad, DSPM para IA). Complementa, no sustituye, la bitácora, el doble control y los presupuestos que ya tiene la aplicación.
4. **Datos y RAG:** mantener SQL Server como almacén vectorial (el tipo `VECTOR` ya es GA) y retirar Pinecone. Añadir OCR con Document Intelligence para los PDF escaneados.
5. **Orquestación:** sustituir los workers Python de LangChain y LangGraph por Microsoft Agent Framework en .NET, cuando su paquete .NET salga de *prerelease*.

Lo que no cambia: la aplicación Blazor, SQL Server, el modelo de permisos por rol, departamento y confidencialidad, y el verificador de citas AG-02.

## Pila actual de DocuSearch AI

Hoy el texto de los documentos sale de la red corporativa hacia tres proveedores externos sin contrato de tratamiento de datos común: DeepSeek (a través de OpenCode), Pinecone y, si está activo, Langfuse.

| Función | Componente actual | Qué datos salen |
| --- | --- | --- |
| Generación de respuestas | OpenCode local como pasarela hacia DeepSeek (`deepseek-flash`) y modelos gratuitos; cliente DeepSeek directo, desactivado | Pregunta y fragmentos autorizados de los documentos |
| Orquestación | Workers Python de LangChain y LangGraph (worker residente en loopback) | Ninguno por sí mismos; llaman a OpenCode |
| Embeddings | Pinecone Inference, modelo `multilingual-e5-large` (1024 dimensiones) | Texto de cada página al indexar y cada pregunta |
| Almacén vectorial | SQL Server (por defecto) o índice de Pinecone | Con Pinecone: vectores y metadatos |
| Reordenación | Cross-encoder local (puerto 4098) | Ninguno |
| Extracción de PDF | PdfPig, sin OCR: los escaneados quedan como «Requiere OCR» | Ninguno |
| Observabilidad | Trazas propias (`AgentTraces`) y Langfuse opcional | Con Langfuse: metadatos de cada llamada |
| Identidad | Usuarios propios con TOTP, bloqueo de cuenta en SQL Server | Ninguno |
| Gobernanza propia | Bitácora de solo inserción, doble control, rutinas, presupuesto y registro de consumo de IA, verificador de citas AG-02 | Ninguno |
| Integración | Servidor MCP (`/mcp` y stdio) | Lo que pida el cliente MCP, filtrado por permisos |

## Equivalencias en Microsoft

Cada componente externo tiene un sustituto de Microsoft con estado GA, salvo la orquestación en .NET y las etiquetas de Purview dentro de AI Search, que siguen en *preview*.

| Componente actual | Alternativa de Microsoft | Estado | Qué aporta a la gobernanza | Esfuerzo |
| --- | --- | --- | --- | --- |
| Login propio con TOTP | Microsoft Entra ID (SSO, MFA, acceso condicional) | GA | Identidad del usuario en cada llamada: requisito para que Purview aplique políticas | Medio |
| OpenCode + DeepSeek | [Azure OpenAI en Foundry](https://learn.microsoft.com/en-us/azure/foundry/foundry-models/concepts/models-sold-directly-by-azure-region-availability) con despliegue Data Zone; también DeepSeek-V4-Flash vendido por Azure | GA | Contrato de Microsoft, residencia por zona, sin uso para entrenar | Bajo |
| LangChain y LangGraph (Python) | [Microsoft Agent Framework](https://learn.microsoft.com/en-us/agent-framework/overview/) en .NET, con flujos en grafo y MCP | .NET en *prerelease* | Elimina Python y un proceso más que auditar | Alto |
| Embeddings de Pinecone (`multilingual-e5-large`) | `text-embedding-3-large` o `-small` en Foundry, Data Zone Europa | GA | El texto de los documentos ya no sale hacia un tercero | Medio (reindexar) |
| Índice de Pinecone | [SQL Server 2025 / Azure SQL con tipo `VECTOR`](https://learn.microsoft.com/en-us/sql/relational-databases/vectors/vectors-sql-server); o [Azure AI Search](https://learn.microsoft.com/en-us/azure/search/search-document-level-access-overview) | GA (índice vectorial de SQL Server 2025 en *preview*) | Los vectores quedan en la base ya gobernada | Bajo con SQL |
| Cross-encoder local | Cohere-rerank-v4.0 vendido por Azure (Data Zone Europa) o el ranker semántico de AI Search | GA | Opcional: el local no saca datos | Bajo |
| PdfPig sin OCR | [Azure Document Intelligence](https://learn.microsoft.com/en-us/azure/ai-services/document-intelligence/overview) v4.0 (Read, Layout) o Content Understanding | GA | Los escaneados pasan a ser buscables y clasificables | Medio |
| Langfuse | Trazas de Foundry con Application Insights (a verificar) + `AgentTraces` propias | — | Trazas en el mismo tenant | Bajo |
| Gobernanza propia | Se conserva, y se suma [Purview para Foundry](https://learn.microsoft.com/en-us/purview/ai-azure-foundry) | GA en la página sin etiqueta de *preview* | Auditoría, eDiscovery, retención y etiquetas a nivel de organización | Medio |

## Modelos de lenguaje en Microsoft Foundry

Para DocuSearch conviene un modelo pequeño y barato para las respuestas con citas y uno mayor solo para resúmenes y análisis de varios documentos. Ambos están disponibles con despliegue Data Zone Standard en Europa, según la [tabla de disponibilidad por región](https://learn.microsoft.com/en-us/azure/foundry/foundry-models/concepts/models-sold-directly-by-azure-region-availability) (actualizada el 19/10/2026).

| Uso en DocuSearch | Hoy | Opción en Foundry | Data Zone Europa |
| --- | --- | --- | --- |
| Respuesta con citas (consulta normal) | `deepseek-flash` vía OpenCode | `gpt-5.4-mini`, o `DeepSeek-V4-Flash` vendido por Azure para no cambiar de modelo | Sí |
| Resumen y análisis multiagente (LangGraph) | `deepseek-flash` | `gpt-5.4` o `gpt-5.5` | Sí |
| Ficha del Catalogador AG-01 (JSON estructurado) | `deepseek-flash` | `gpt-5.4-mini` | Sí |
| Embeddings del RAG | `multilingual-e5-large` en Pinecone | `text-embedding-3-large` o `text-embedding-3-small` | Sí |
| Reordenación | Cross-encoder local | `Cohere-rerank-v4.0-fast` | Sí |
| OCR con IA | — | `mistral-ocr-4-0` o Document Intelligence | Sí (Mistral) |

También están en el catálogo las series `gpt-5.6` y `gpt-6.x` (septiembre a noviembre de 2026), Mistral Large y Phi-4. Phi-4 y Llama 3.3 solo aparecen con despliegue *Global* (procesado en cualquier región del mundo), así que no sirven si se exige residencia en la zona.

Condiciones de uso de los datos según la [página de privacidad de Foundry](https://learn.microsoft.com/en-us/azure/foundry/responsible-ai/openai/data-privacy):

- Las preguntas, respuestas y embeddings **no se usan para entrenar** modelos ni para mejorar los servicios de los proveedores.
- Con Data Zone EU, los datos solo se procesan en países de la UE; los datos en reposo, incluido el almacén de vigilancia de abusos, quedan en la geografía elegida.
- Microsoft conserva datos para vigilancia de abusos. La exención (*modified abuse monitoring*) dejará de estar disponible para modelos publicados desde el 01/11/2026, con al menos 30 días de aviso. La página no indica cuántos días se guardan esos datos.

## Gobernanza de datos con Purview y Entra ID

Purview puede ver y gobernar cada pregunta y respuesta del asistente, pero solo aplica sus políticas cuando la llamada a Foundry lleva un token de Entra ID con el contexto del usuario. Con una clave de API compartida, como hoy, las interacciones solo aparecen en la auditoría y en el explorador de actividad ([Purview para Foundry](https://learn.microsoft.com/en-us/purview/ai-azure-foundry)).

| Capacidad de Purview | Qué cubre en DocuSearch | Qué ya existe en la aplicación |
| --- | --- | --- |
| DSPM para IA | Inventario de apps y agentes de IA, riesgos por agente, datos sensibles en preguntas y respuestas | Panel de consumo de IA e incidentes |
| Auditoría | Registro central de cada interacción, con el resto de la organización | Bitácora de solo inserción con antes y después |
| eDiscovery | Búsqueda de interacciones para casos legales | Exportación CSV de la bitácora |
| Retención (Data Lifecycle Management) | Plazos de conservación y borrado de interacciones | Rutina LIMPIEZA de trazas y aprobaciones |
| Etiquetas de confidencialidad | Clasificación común con Office y SharePoint | Nivel de confidencialidad propio por expediente |
| Clasificación de datos | Detección de tipos sensibles (DNI, IBAN, salud) en el texto | No existe |
| DLP | Solo bloquear preguntas con tipos sensibles, por PowerShell y para una app registrada en Entra | No existe |
| Riesgo interno y cumplimiento de comunicaciones | Señales de uso indebido por usuario | Alertas del auditor AG-05 |

Requisitos y límites:

- Activar la seguridad de datos de Purview en el plano de control de Foundry (o en Defender for Cloud) y la **facturación por uso** de Purview para gestionar políticas.
- La seguridad por documento sigue en la aplicación: el RAG filtra por rol, departamento y confidencialidad antes de enviar nada al modelo, y el verificador AG-02 revalida las citas. Purview no sustituye ese control.
- Si los documentos pasan a SharePoint o a almacenamiento de Azure, [Azure AI Search](https://learn.microsoft.com/en-us/azure/search/search-document-level-access-overview) puede recortar resultados por las ACL de Entra o de SharePoint (GA con la API 2026-10-01). Aplicar las etiquetas de Purview dentro de la búsqueda sigue en *preview*.
- Revocar un permiso no es inmediato en AI Search: depende de la siguiente actualización del índice. La revalidación final que ya hace DocuSearch evita ese hueco.

## Costes y riesgos

No se han calculado importes: dependen del volumen de preguntas y de las licencias que ya tenga la organización. Los factores de coste son estos, y el registro de consumo de IA de la aplicación ya mide tokens por modelo para estimarlos.

| Concepto | Cómo se cobra | Nota |
| --- | --- | --- |
| Modelos de Foundry | Por token de entrada y de salida, según modelo y tipo de despliegue | Data Zone suele costar algo más que Global (a confirmar en la página de precios) |
| Embeddings | Por token al indexar y en cada pregunta | La reindexación inicial es un coste único |
| Document Intelligence | Por página analizada | Solo para los PDF sin texto |
| Purview | Facturación por uso para políticas sobre IA; la auditoría entra en la licencia de Purview | Depende de las licencias de Microsoft 365 |
| Entra ID | Incluido en Microsoft 365; el acceso condicional requiere P1 | A confirmar con TI |
| Retirada de Pinecone y Langfuse | Ahorro de sus suscripciones | |

| Riesgo | Impacto | Mitigación |
| --- | --- | --- |
| Cambiar de modelo de embeddings obliga a reindexar todo | El RAG no responde bien hasta terminar | `--rag-reindex` y el inspector del índice RAG ya existen; reindexar fuera de horario |
| Respuestas distintas con otro modelo | Peor calidad o formato de citas | Comparar con `--rag-eval` antes y después; AG-02 bloquea citas inválidas |
| Agent Framework .NET aún en *prerelease* | Cambios de API | Mantener los workers Python hasta su versión estable |
| Etiquetas de Purview en AI Search en *preview* | No usarlas en producción | Seguir con el filtrado de permisos propio |
| Fin de la exención de vigilancia de abusos para modelos nuevos | Microsoft guarda una copia temporal de preguntas y respuestas | Valorarlo con el responsable de protección de datos |
| Dependencia de un solo proveedor | Menos margen de negociación | Mantener la abstracción de perfiles de modelo de `AssistantRuntime` |

## Plan de migración por fases

La identidad con Entra ID abre la puerta al resto de la migración. Cada fase termina en una puerta de salida:

0. **Decisiones previas.** Zona de datos (UE o EE. UU.), licencias de Microsoft 365, Entra ID y Purview, suscripción de Azure. Responsables: TI, protección de datos y dirección.
    - Puerta: zona y licencias aprobadas.
1. **Identidad con Entra ID.** Inicio de sesión OpenID Connect en Blazor; roles y departamentos desde grupos de Entra. Sustituye `AuthService`, `TotpService` y `LoginThrottle`; la bitácora registra el usuario de Entra.
    - Puerta: todos los usuarios entran con Entra.
2. **Modelos en Foundry.** Perfil de Azure OpenAI en `AssistantRuntime` con el token del usuario; retirar OpenCode y DeepSeek directo. Embeddings `text-embedding-3` en `EmbeddingClient`, reindexado completo y baja de Pinecone.
    - Puerta: `--rag-eval` igual o mejor que hoy.
3. **Gobernanza con Purview.** Activar Purview en Foundry: auditoría, DSPM para IA, retención y eDiscovery. Hacer corresponder los niveles de confidencialidad propios con etiquetas de Purview.
    - Puerta: las interacciones aparecen en Purview con su usuario.
4. **OCR de escaneados.** Document Intelligence (Read o Layout) en `PdfProcessor` para las páginas sin texto. Los expedientes «Requiere OCR» se reprocesan y entran en el RAG.
    - Puerta: ningún expediente pendiente de OCR.
5. **Orquestación en .NET.** Microsoft Agent Framework sustituye los workers de LangChain y LangGraph y el entorno Python. Solo cuando su paquete .NET deje de estar en *prerelease*.

Cada fase se entrega en un PR propio y deja la aplicación funcionando: los perfiles de modelo de `AssistantRuntime` permiten tener Foundry y OpenCode activos a la vez durante la fase 2, y `PythonWorker:Resident` mantiene los workers actuales hasta la fase 5. Las fases 3 y 4 no dependen entre sí y pueden ir en paralelo.

## Preguntas abiertas

- [ ] ¿Qué zona de datos exige la organización: UE, Estados Unidos u otra? Decide el tipo de despliegue y los modelos disponibles.
- [ ] ¿La organización ya tiene Microsoft 365 con Entra ID y licencias de Purview? Si no, el coste de la gobernanza cambia mucho.
- [ ] ¿Los documentos seguirán en SQL Server o pasarán a SharePoint? Con SharePoint, AI Search puede heredar sus permisos.
- [ ] ¿Es aceptable que Microsoft guarde temporalmente preguntas y respuestas para vigilancia de abusos?
- [ ] ¿Qué volumen mensual de preguntas y de páginas nuevas hay que presupuestar?

## Fuentes

Páginas de Microsoft Learn consultadas el 08/12/2026:

- [Disponibilidad por región de los modelos vendidos por Azure](https://learn.microsoft.com/en-us/azure/foundry/foundry-models/concepts/models-sold-directly-by-azure-region-availability)
- [Datos, privacidad y seguridad en Foundry](https://learn.microsoft.com/en-us/azure/foundry/responsible-ai/openai/data-privacy)
- [Purview para Microsoft Foundry](https://learn.microsoft.com/en-us/purview/ai-azure-foundry)
- [Control de acceso por documento en Azure AI Search](https://learn.microsoft.com/en-us/azure/search/search-document-level-access-overview)
- [Azure Document Intelligence](https://learn.microsoft.com/en-us/azure/ai-services/document-intelligence/overview)
- [Microsoft Agent Framework](https://learn.microsoft.com/en-us/agent-framework/overview/)
- [Vectores en SQL Server y Azure SQL](https://learn.microsoft.com/en-us/sql/relational-databases/vectors/vectors-sql-server)

Los datos de la pila actual salen del código de DocuSearch AI en `main` (commit `eaed198`).
