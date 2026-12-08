# DocuSearch AI — Pregunta. Cita. Decide.

Presentación web animada de **18 diapositivas más una despedida** (~15 min) sobre DocuSearch AI: un repositorio documental que responde preguntas en lenguaje natural con RAG, agentes, MCP y control de permisos.

## Abrirla

Abre `presentacion.html` con doble clic en Chrome o Edge.

También puedes servir la carpeta:

```powershell
python -m http.server 8088 --bind 127.0.0.1
```

Y visitar `http://127.0.0.1:8088/presentacion.html`.

La presentación usa Reveal.js, GSAP, Chart.js y Google Fonts desde CDN; necesita conexión a internet para cargar esos recursos.

## Atajos

| Acción | Control |
|---|---|
| Avanzar | `→`, `Espacio`, clic o swipe |
| Retroceder | `←` |
| Pantalla completa | `F` o botón **Pantalla** |
| Notas del ponente | `S` o botón **Notas** |
| Ayuda | `?` |
| Cerrar ayuda | `Esc` |
| Exportar a PDF | Botón **PDF** |

## Exportar a PDF

1. Pulsa **PDF**. Se abrirá la presentación en modo de impresión de Reveal.
2. En el diálogo de impresión elige **Guardar como PDF**.
3. Activa **Gráficos de fondo**, orientación horizontal y una diapositiva por página.

Las reglas `@media print` fuerzan una diapositiva por página.

## Dirección visual

**Repositorio + conversación.** La presentación muestra la app real y usa un lenguaje sencillo, sin arquitectura innecesaria.

- Fondo claro, tinta oscura y azul cobalto como color de producto.
- Lima para evidencia, coral para riesgos y menta para verificación.
- **Bricolage Grotesque** para titulares, **IBM Plex Sans** para texto y **DM Mono** para datos.
- Burbujas de pregunta/respuesta, marcos de navegador y capturas reales de la app.
- Una diapositiva oscura para el problema; el resto es claro y directo.
- Animaciones: transición entre diapositivas, entrada de capturas con recorte, burbujas, pasos, contadores y pregunta escrita en vivo en la diapositiva 5.
- Se respeta `prefers-reduced-motion`.

## Diapositivas

1. **Portada** — tus documentos tienen respuestas; captura real del asistente.
2. **Problema** — la información está, pero la respuesta no.
3. **La idea** — repositorio y conversación.
4. **Cómo funciona** — sube, prepara, pregunta y comprueba.
5. **Pregunta natural** — captura real y pregunta escrita en vivo.
6. **RAG simple** — busca, lee y cita.
7. **Recorrido RAG** — entiende, busca doble, ordena, redacta y verifica.
8. **Calidad medida** — recall 0,667 → 0,767, MRR 0,342 → 0,631, precisión 0,105 → 0,346; motores y presupuesto de IA.
9. **Agentes** — resumir, comparar, analizar y verificar.
10. **Equipo de agentes** — AG-01, 02, 03, 04, 05, 06 y 10; 5 de 7 sin IA generativa.
11. **MCP** — otras herramientas con los mismos permisos; diagrama animado.
12. **MCP en detalle** — 4 herramientas de solo lectura, transportes y garantías del token.
13. **MCP en uso** — ejemplo ilustrativo en OpenCode y casos por área.
14. **Seguridad** — auditoría y administración.
15. **Todo en una app** — panel, documentos, visor y carga.
16. **Por qué DocuSearch** — comparación con un buscador y un chat de IA genérico.
17. **Resultados** — 13 documentos, 99 páginas, 193 fragmentos, 4 herramientas MCP y checks.
18. **Demo y cierre** — pregunta, cita y decide.
19. **Despedida** — «Gracias.» (el contador muestra «Fin»).

La numeración de las diapositivas es automática: al añadir o quitar una, se renumeran solas.

Las métricas de la diapositiva 8 provienen de la evaluación del 28/11/2026 de la versión del RAG del PR #4
(30 preguntas, acierto por página). Para que la demo en vivo coincida, ese PR debe estar fusionado y el
servicio de reordenación (cross-encoder) en marcha.

## Imágenes

Las capturas están en `assets/` y provienen de la app real:

```text
assets/dashboard.png
assets/documents.png
assets/search.png
assets/agent.png
assets/viewer.png
assets/audit.png
assets/upload.png
assets/pipeline.png
assets/observability.png
assets/admin.png
```

La zona superior derecha con el nombre del usuario fue difuminada. Además, la presentación usa copias anonimizadas donde las capturas originales mostraban datos personales:

- `admin-anon.png`: nombres y correos de los usuarios pixelados.
- `audit-anon.png`: columna de usuario pixelada.
- `documents-anon.png`: autor con nombre de usuario pixelado.
- `upload-anon.png`: URL interna pixelada.

Los originales siguen en `assets/` pero la presentación no los usa.

## Datos reales usados

- 13 documentos en el repositorio de demostración.
- 99 páginas preparadas.
- 193 fragmentos recuperables (tras el reindexado con fragmentos de 300 tokens).
- 4 herramientas MCP: `list_documents`, `search_documents`, `get_document_page`, `rag_query`.
- Checks: 80 base, 128 RAG y 86 autenticación (código integrado, 28/11/2026).
- No se prometen métricas de negocio ni ahorros que no se hayan medido.

## Personalizar

- Colores y tipografía: variables CSS en `:root` dentro de `presentacion.html`.
- Textos y métricas: directamente en las secciones `<section>`.
- Notas del ponente: cada diapositiva tiene un `<aside class="notes">`.
- Gráfico: datos `[80, 128, 86]` en `buildChart()`.
- Capturas: reemplaza los archivos de `assets/` o cambia el atributo `src`.

## Archivos

```text
docs/presentacion/repositorio/
├─ presentacion.html       # autocontenido (CSS y JS embebidos)
├─ README.md
├─ PROMPT-PRESENTACION.md  # prompt maestro para reconstruirla
├─ presentacion.anterior.html / README.anterior.md  # versión previa (copia de seguridad)
└─ assets/                 # capturas reales de la app
```
