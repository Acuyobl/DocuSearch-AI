# DocuSearch AI — Pregunta. Cita. Decide.

Presentación web animada de **12 diapositivas** sobre DocuSearch AI: un repositorio documental que responde preguntas en lenguaje natural con RAG, agentes, MCP y control de permisos.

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

## 12 diapositivas

1. **Portada** — tus documentos tienen respuestas; captura real del asistente.
2. **Problema** — la información está, pero la respuesta no; captura del buscador.
3. **La idea** — repositorio y conversación, con capturas reales.
4. **Cómo funciona** — sube, prepara, pregunta y comprueba.
5. **Pregunta natural** — captura real y pregunta escrita en vivo.
6. **RAG simple** — busca, lee y cita; captura de fuentes.
7. **Agentes** — resumir, comparar, analizar y revisar.
8. **MCP** — otras herramientas con los mismos permisos; diagrama animado.
9. **Seguridad** — capturas de auditoría y administración.
10. **Todo en una app** — galería de dashboard, documentos, visor y carga.
11. **Resultados** — 13 documentos, 99 páginas, 123 fragmentos y pruebas reales.
12. **Demo** — pregunta, cita y decisión; captura del visor.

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

La zona superior derecha con el nombre del usuario fue difuminada. No se incluyen correos, credenciales ni secretos.

## Datos reales usados

- 13 documentos en el repositorio de demostración.
- 99 páginas preparadas.
- 123 fragmentos recuperables.
- 4 herramientas MCP: `list_documents`, `search_documents`, `get_document_page`, `rag_query`.
- Checks: 76 base, 120 RAG y 82 autenticación.
- No se prometen métricas de negocio ni ahorros que no se hayan medido.

## Personalizar

- Colores y tipografía: variables CSS en `:root` dentro de `presentacion.html`.
- Textos y métricas: directamente en las secciones `<section>`.
- Notas del ponente: cada diapositiva tiene un `<aside class="notes">`.
- Gráfico: datos `[76, 120, 82]` en `initChart()`.
- Capturas: reemplaza los archivos de `assets/` o cambia el atributo `src`.

## Archivos

```text
docs/presentacion/repositorio/
├─ presentacion.html       # autocontenido (CSS y JS embebidos)
├─ README.md
├─ PROMPT-PRESENTACION.md  # prompt maestro para reconstruirla
└─ assets/                 # capturas reales de la app
```
