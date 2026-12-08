# Documentación de DocuSearch AI

Punto de partida: el [README del proyecto](../README.md). Plan de mejoras vigente: [GUIA-MEJORAS.md](GUIA-MEJORAS.md).

## Arquitectura

| Documento | Tema |
|---|---|
| [AGENTE-DETALLE.md](arquitectura/AGENTE-DETALLE.md) ([PDF](arquitectura/AGENTE-DETALLE.pdf)) | El agente en detalle |
| [MULTIAGENTES-ANALISIS.md](arquitectura/MULTIAGENTES-ANALISIS.md) | Multiagentes: análisis y propuesta |
| [RBAC-ACCESO.md](arquitectura/RBAC-ACCESO.md) | Flujo de acceso por rol del agente |
| [LANGGRAPH-IMPLEMENTACION.md](arquitectura/LANGGRAPH-IMPLEMENTACION.md) | LangGraph: implementación |
| [PROMPT-LANGGRAPH.md](arquitectura/PROMPT-LANGGRAPH.md) | Revisión de agentes y prompt para LangGraph |
| [MCP-IMPLEMENTACION.md](arquitectura/MCP-IMPLEMENTACION.md) | MCP: revisión y guía de implementación |
| [LANGFUSE-INTEGRACION.md](arquitectura/LANGFUSE-INTEGRACION.md) ([PDF](arquitectura/LANGFUSE-INTEGRACION.pdf)) | Langfuse: investigación e integración |
| [MODERN-WEB-GUIDANCE-ANALISIS.md](arquitectura/MODERN-WEB-GUIDANCE-ANALISIS.md) | Modern Web Guidance aplicado al proyecto |
| [ANALISIS-MIGRACION-MICROSOFT.md](arquitectura/ANALISIS-MIGRACION-MICROSOFT.md) | Migración a LLM y herramientas de Microsoft con gobernanza de datos (Foundry, Purview, Entra ID) |
| [PROCESO_ACTUAL.svg](arquitectura/PROCESO_ACTUAL.svg) | Diagrama del proceso actual |

## Operación y pruebas

| Documento | Tema |
|---|---|
| [GUIA-PRUEBAS.md](operacion/GUIA-PRUEBAS.md) | Pruebas de la app, agentes y RAG |
| [MCP-PRUEBAS.md](operacion/MCP-PRUEBAS.md) | Cómo probar MCP |
| [MCP-TEST-IMPLEMENTACION.md](operacion/MCP-TEST-IMPLEMENTACION.md) | MCP aplicado a las pruebas |
| [PLAN-TEST-LANGGRAPH.md](operacion/PLAN-TEST-LANGGRAPH.md) | Pruebas C# de LangGraph con runner falso |
| [DE-DEMO-A-PRODUCCION.md](operacion/DE-DEMO-A-PRODUCCION.md) | Hoja de ruta de demo a producción |
| [PRODUCCION-CAMBIOS.md](operacion/PRODUCCION-CAMBIOS.md) | Cambios de producción aplicados |

## Estado del proyecto

| Documento | Tema |
|---|---|
| [ESTADO-IMPLEMENTACION.md](estado/ESTADO-IMPLEMENTACION.md) | Lo implementado y lo pendiente |
| [ANALISIS_PROYECTO.md](estado/ANALISIS_PROYECTO.md) | Estado anterior (se solapa con el anterior; pendiente de fusionar) |
| [RAG-AUDITORIA.md](estado/RAG-AUDITORIA.md) | Auditoría del RAG |
| [REVISION-COMPONENTES.md](estado/REVISION-COMPONENTES.md) | Revisión completa de componentes |
| [RESUMEN-EJECUTIVO.md](estado/RESUMEN-EJECUTIVO.md) ([PDF](estado/RESUMEN-EJECUTIVO.pdf)) | Resumen ejecutivo |

## Presentación

[PRESENTACION.md](presentacion/PRESENTACION.md) · [presentacion.html](presentacion/presentacion.html) · [PDF](presentacion/presentacion.pdf) · [instrucciones](presentacion/presentacion-LEEME.md)

- [Presentación del repositorio](presentacion/repositorio/README.md) ([presentacion.html](presentacion/repositorio/presentacion.html)): recorrido comercial animado.
- [Demo ejecutiva](presentacion/demo-empresa/README.md) ([index.html](presentacion/demo-empresa/index.html)): recorrido narrado de once escenas con marca anonimizada.

## Archivo

Material histórico que ya no describe el estado actual: [comparación con el prompt maestro RAG](archivo/COMPARACION-RAG-PROMPT-MAESTRO.md), los prompts originales del prototipo (`archivo/Prompt*.txt`) y el documento `archivo/Panel Ejecutivo de Control Documental.docx`.

Especificaciones del agente: [agente-ia/](../agente-ia/README.md). Evaluación del RAG: [eval/](../eval/README.md).
