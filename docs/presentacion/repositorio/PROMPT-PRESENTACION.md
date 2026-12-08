# PROMPT MAESTRO — PRESENTACIÓN DOCUSEARCH AI

> Copia todo el contenido de este documento y entrégalo a un agente de diseño/front-end.
> El objetivo es reconstruir la presentación `docs/presentacion/repositorio/presentacion.html`:
> 12 diapositivas, capturas reales de la app, explicación sencilla y animaciones.

---

## 1. ROL Y MISIÓN

Actúa como **diseñador y desarrollador front-end senior**, especializado en presentaciones técnicas y productos de datos/IA. Debes construir una presentación web tipo PowerPoint, visual, clara y fácil de exponer, para el producto **DocuSearch AI**.

La presentación no debe parecer un catálogo, un archivo ni un dashboard genérico. Debe comunicar dos ideas juntas:

1. DocuSearch es un **repositorio documental**.
2. Sobre ese repositorio se hacen **preguntas en lenguaje natural** y se reciben **respuestas con fuente**.

La audiencia es mixta: decisores técnicos y de negocio. Debe entenderse sin explicar embeddings, chunking, LangGraph ni MCP por dentro.

## 2. OBJETIVO EDITORIAL

- Explicar el problema documental original, no los problemas internos de la app.
- Demostrar que la solución es real y ya funciona, con capturas reales.
- Mantener una idea por diapositiva y frases cortas.
- Usar 12 diapositivas, no 8. Se permite más espacio y ritmo.
- Duración objetivo: 8–10 minutos.
- Idioma: español neutro.
- No inventar métricas, clientes, ahorros ni funcionalidades.

## 3. RESTRICCIONES TÉCNICAS OBLIGATORIAS

- Un único archivo principal: `presentacion.html`.
- Solo HTML, CSS y JavaScript.
- Sin frameworks de build: nada de React, Vue, Angular, Vite ni Next.
- Librerías desde CDN:
  - Reveal.js 5.
  - GSAP 3.
  - Chart.js 4.
  - Google Fonts.
- Imágenes locales en `assets/`.
- Formato 16:9; lienzo lógico 1280 × 720 px.
- Debe abrirse con doble clic en Chrome o Edge.
- Navegación con flechas, espacio, clic, swipe y botones visibles.
- Barra de progreso, número de diapositiva, pantalla completa, notas del ponente y ayuda.
- Exportación a PDF con `@media print`: una diapositiva por página, horizontal.
- Responsive para laptop, proyector y móvil.
- Sin desbordes en 1366 × 768 ni en 1920 × 1080.
- Sin imágenes externas de stock.
- No incluir credenciales, correos, tokens, rutas internas del sistema ni datos personales visibles.

## 4. IDENTIDAD VISUAL

### Concepto

**Repositorio + conversación.** La metáfora visual es una aplicación real: documentos a la izquierda, pregunta y respuesta a la derecha. Nada de estética de catálogo, fichas de biblioteca o “archivo” físico.

### Paleta

```css
--paper:  #f4f2ec;   /* fondo principal */
--paper-2:#eae7df;   /* paneles suaves */
--white:  #fffdf8;   /* tarjetas */
--ink:    #11151d;   /* texto */
--dark:   #0f141f;   /* diapositiva problema */
--muted:  #626a76;   /* texto secundario */
--line:   #d7d3c8;   /* reglas */
--cobalt: #2447f0;   /* color de producto */
--lime:   #d7f26b;   /* evidencia / respuesta */
--coral:  #e15b43;   /* problema / riesgo */
--mint:   #6ac7a4;   /* verificación */
```

### Tipografía

- Titulares: **Bricolage Grotesque** (600), tracking negativo.
- Texto: **IBM Plex Sans** (400/500/600).
- Datos, etiquetas y código: **DM Mono** (400/500).
- Títulos grandes: 48–64 px. Cuerpo: 15–18 px. Etiquetas mono: 8–10 px.

### Lenguaje visual

- Fondo claro con retícula de puntos muy sutil.
- Diapositiva 2 oscura para contraste narrativo.
- Marcos de navegador con barra superior de tres puntos para las capturas.
- Burbujas de conversación redondeadas.
- Bordes finos, esquinas de 10–18 px en capturas y burbujas.
- Tarjetas solo cuando aportan estructura; evitar el “kit SaaS” de tarjetas idénticas.
- Un detalle memorable: el panel azul cobalto de la portada con la captura real y las burbujas flotantes.
- No usar glassmorphism exagerado, neón, degradados arcoíris ni emojis decorativos.

## 5. IMÁGENES OBLIGATORIAS

Usar capturas reales de la aplicación, no mockups inventados. Deben estar en `assets/` y mostrarse dentro de marcos de navegador.

```text
assets/dashboard.png       Panel con métricas y documentos
assets/documents.png       Catálogo de documentos
assets/search.png          Buscador con fragmentos y fuentes
assets/agent.png           Asistente con pregunta, respuesta y cita
assets/viewer.png          Visor de documento/página
assets/audit.png           Auditoría
assets/admin.png           Administración de usuarios/roles
assets/upload.png          Carga de PDFs
```

Reglas para las capturas:

- No deformarlas ni recortar texto importante.
- Difuminar la zona superior derecha donde aparece el nombre del usuario.
- No incluir correos, tokens, credenciales ni datos personales.
- Enmarcarlas como ventana de navegador, con una barra de tres puntos y una etiqueta.
- Añadir pie de captura breve: “captura real”, “pregunta y respuesta con fuente”, etc.
- Usar `object-fit: cover; object-position: top` en las miniaturas; evitar que el texto quede ilegible en la medida de lo posible.
- Si una captura no está disponible, usar un placeholder de color con el texto `[CAPTURA PENDIENTE]`; no inventar una interfaz.

## 6. ESTRUCTURA EXACTA: 12 DIAPOSITIVAS

### 01 · Portada

- Etiqueta de sección: “Repositorio + preguntas”.
- Titular: **“Tus documentos tienen respuestas.”**
- Parte destacada en cobalto: **“tienen respuestas.”**
- Subtítulo: “Pregunta en lenguaje natural. DocuSearch busca en tu repositorio y responde citando el documento y la página exacta.”
- Chips: `.NET 10`, `Blazor`, `RAG`, `Agentes`, `MCP`.
- Línea de estado: “repositorio operativo · permisos en servidor”.
- Metadatos: autor “Equipo DocuSearch AI”, 12 diapositivas, ~10 min.
- Visual: panel cobalto a la derecha con marco de navegador y captura `agent.png`; pequeña burbuja flotante con la pregunta y una etiqueta lima “respuesta con cita”.
- Animación: la captura aparece con recorte; las burbujas flotan suavemente.

### 02 · Problema

- Fondo oscuro.
- Titular: **“La información está. La respuesta no.”**
- Tres problemas:
  1. “Está todo disperso” — PDFs, carpetas y correos sin un lugar único para preguntar.
  2. “Encontrar no es entender” — una búsqueda devuelve fragmentos, no siempre la respuesta.
  3. “La IA puede inventar” — sin fuente no sabes qué creer ni qué permiso tenía.
- Cita inferior: “No faltaba información. Faltaba una respuesta comprobable.”
- Visual: captura `search.png` en marco, pie: “5 fragmentos encontrados · ¿cuál es la respuesta?”.
- Animación: los tres problemas entran en secuencia; la captura se revela.

### 03 · La idea

- Titular: **“Tus documentos conversan contigo.”**
- Subtítulo: “Primero se organiza el repositorio. Después se pregunta en lenguaje natural y la respuesta vuelve a la fuente.”
- Visual: dos capturas enfrentadas, `dashboard.png` → `agent.png`, con una flecha central.
- Pie: “tus documentos, ordenados” y “una pregunta, una respuesta con fuente”.
- Nota inferior: “La diferencia: no buscas entre archivos. Preguntas y recibes una respuesta que puedes comprobar.”

### 04 · Cómo funciona

- Titular: **“Sube. Pregunta. Recibe. Comprueba.”**
- Cuatro pasos:
  1. “Sube tus PDFs” — individual o en lote; la app guarda archivo y datos.
  2. “Se prepara” — extrae texto, lo ordena y lo deja listo.
  3. “Pregunta” — escribe como hablarías.
  4. “Recibe y comprueba” — obtiene respuesta con documento y página.
- Chips: `PDF · hasta 25 MB`, `texto por página`, `cita verificable`, `modo extractivo si no hay IA`.
- Nota: “No necesitas saber dónde está el dato. La app busca en las fuentes permitidas y te devuelve la evidencia.”
- Animación: los cuatro pasos aparecen en cascada con una línea de color distinta.

### 05 · Pregunta en lenguaje natural

- Titular: **“Una pregunta normal. Una respuesta con fuente.”**
- Captura grande: `agent.png` en marco de navegador.
- A la derecha, una caja de pregunta **escrita en vivo** con efecto máquina de escribir: “¿Qué cubre el contrato de servicios y qué nivel de servicio garantiza?”
- Tres llamadas:
  1. “pregunta” — no hay que usar palabras clave ni códigos.
  2. “respuesta” — la app explica con lenguaje claro, no copia un muro de texto.
  3. “cita” — documento y página al final; se pueden abrir.
- Animación: typewriter de 25–50 ms por carácter; al terminar, cursor desaparece. Las llamadas aparecen escalonadas.

### 06 · RAG explicado simple

- Titular: **“Busca, lee y cita.”**
- Subtítulo: “Antes de responder, la app recupera los fragmentos relevantes de tus documentos y le pide al modelo que use solo esa información.”
- Tres pasos:
  1. “Busca en tu repositorio” — encuentra pasajes relacionados, no toda la biblioteca.
  2. “Lee solo lo necesario” — recibe contexto justo, sin conocimiento externo.
  3. “Responde con cita” — documento y página; si no hay información, se declara.
- Frase: “Buscar no es inventar. Citar no es decorar.”
- Visual: captura `search.png` en marco, pie: “cada respuesta nace de fragmentos como estos”.
- No explicar embeddings, chunking, tokens ni nombres de modelos.

### 07 · Agentes

- Titular: **“No solo busca. También organiza y revisa.”**
- Subtítulo: “Cuando la pregunta necesita varios pasos, el agente planifica, consulta las fuentes autorizadas y revisa su respuesta antes de mostrarla.”
- Cuatro tarjetas de ejemplo:
  - RESUME: “Hazme un resumen de este contrato en tres puntos.”
  - COMPARA: “¿Qué cambia entre la versión A y la versión B?”
  - ANALIZA: “¿Qué riesgos y plazos aparecen en estos documentos?”
  - VERIFICA: comprueba que las citas existan antes de responder.
- Nota: “El agente no tiene acceso a internet, SQL ni al sistema de archivos. Trabaja sobre el contexto autorizado y devuelve una respuesta que el servidor puede verificar.”
- No explicar LangGraph por dentro; usar “agente”.

### 08 · MCP

- Titular: **“Otras herramientas. Los mismos permisos.”**
- Subtítulo: “MCP permite que OpenCode, Claude Desktop o Cursor consulten el repositorio desde fuera de la app, con el token de cada usuario y las mismas reglas de acceso.”
- Diagrama horizontal:
  - Clientes: OpenCode, Claude Desktop, Cursor.
  - Conector: “MCP · token” con un paquete lima animado que viaja de izquierda a derecha.
  - Destino: panel cobalto “DocuSearch · repositorio documental · RBAC · auditoría”.
- Tres ventajas: IDENTIDAD (cada usuario usa su token), LÍMITES (rate limit y tools de solo lectura), TRAZA (cada consulta queda auditada).
- Nota: “No se copian documentos a otra herramienta. La herramienta consulta el repositorio; el servidor decide qué devuelve y registra la llamada.”

### 09 · Seguridad

- Titular: **“La IA responde. El servidor controla.”**
- Subtítulo: “La autenticación, los permisos y la auditoría están fuera del modelo. Cada usuario ve su repositorio y cada consulta deja rastro.”
- Visual: dos capturas, `audit.png` y `admin.png`, en marcos.
- Tres mensajes:
  - “Entra con TOTP” — doble factor.
  - “Cada rol ve su repositorio” — el modelo solo recibe fuentes autorizadas.
  - “Todo queda auditado” — consultas y acciones sensibles dejan evidencia.
- No afirmar que el modelo es infalible ni que la app está certificada.

### 10 · Todo en una app

- Titular: **“Todo el recorrido, en una sola app.”**
- Subtítulo: “Desde la carga hasta la consulta, el mismo lugar y los mismos permisos.”
- Galería de cuatro capturas: dashboard, documentos, visor, carga.
- Tres mensajes inferiores: “Un mismo repositorio”, “Una misma identidad”, “Una misma evidencia”.
- Animación: las cuatro capturas entran escalonadas.

### 11 · Resultados

- Titular: **“Menos carpetas. Más conversaciones.”**
- Cuatro cifras reales del entorno de demostración:
  - 13 documentos en el repositorio.
  - 99 páginas preparadas.
  - 123 fragmentos recuperables.
  - 4 herramientas MCP.
- Ventajas: respuesta con documento y página, preguntas naturales, permisos fuera del modelo, agentes y MCP, modo extractivo, auditoría.
- Gráfico Chart.js de barras:
  - Base 76.
  - RAG 120.
  - Auth 82.
- Nota: “Datos reales de la suite local · 28/11/2026”.
- No inventar porcentajes de ahorro, satisfacción ni clientes.

### 12 · Demo y cierre

- Titular: **“Pregunta. Cita. Decide.”**
- Cinco pasos de demo:
  1. Muestra el repositorio.
  2. Haz una pregunta.
  3. Señala la cita.
  4. Abre la fuente.
  5. Conecta una herramienta MCP.
- Visual: captura `viewer.png` en marco, pie “de la respuesta a la página exacta”.
- Cierre: “Del archivo a la respuesta.” y “Preguntas al final”.
- Animación: pasos escalonados; captura con recorte.

## 7. ANIMACIÓN

- Reveal.js con transición `slide` entre diapositivas.
- GSAP solo para entradas y para el typewriter; no saturar.
- Al entrar en cada diapositiva:
  - los bloques con `[data-anim]` entran con `y: 16 → 0`, `opacity: 0 → 1`, escalonado 45 ms;
  - las capturas `.browser-frame` se revelan con `clip-path: inset(0 0 100% 0)` a `inset(0 0 0 0)`;
  - se animan contadores `[data-count]`;
  - en la diapositiva 5 se escribe la pregunta.
- Animación continua discreta:
  - paquete del diagrama MCP viajando;
  - burbujas flotantes de la portada;
  - barra de progreso.
- Respetar `prefers-reduced-motion`: sin animaciones, textos completos y typewriter inmediato.
- No usar animaciones de rebote, giros exagerados ni transiciones que impidan leer.

## 8. NAVEGACIÓN, AYUDA Y PDF

- Botones visibles: anterior, siguiente, pantalla completa, notas, PDF y ayuda.
- Teclas: flechas/espacio para navegar, `F` pantalla completa, `S` notas, `?` ayuda, `Esc` cerrar.
- Clic en la diapositiva avanza, salvo en botones, capturas, paneles o código.
- Swipe táctil mediante Reveal.
- Barra de progreso y contador `NN / 12`.
- Notas del ponente en cada diapositiva con 2–4 frases.
- Botón PDF abre `?print-pdf`; imprimir en horizontal, una diapositiva por página, gráficos de fondo activados.
- `@media print` debe ocultar rail, footer, barra de progreso y ayuda.

## 9. ACCESIBILIDAD

- Contraste AA.
- Foco visible en todos los botones.
- Textos alternativos en todas las imágenes.
- No depender del ratón.
- No usar solo color para transmitir información.
- Respetar movimiento reducido.
- Evitar scroll vertical inesperado.

## 10. DATOS Y COPY

- No cambiar el problema por incidencias internas de la app.
- No hablar de modelos duplicados, selectores, bugs de login ni rendimiento del RAG.
- No usar la palabra “catálogo” para describir el producto.
- Usar “repositorio”, “documentos”, “preguntas”, “respuestas”, “fuentes”.
- No prometer que la IA “nunca falla”.
- No prometer ahorro de tiempo ni métricas de negocio no medidas.
- Mantener las cifras reales: 13 documentos, 99 páginas, 123 fragmentos, 4 herramientas MCP, checks 76/120/82.
- Mantener el tono: claro, directo, sin jerga innecesaria.

## 11. CRITERIOS DE ACEPTACIÓN

- Exactamente 12 diapositivas.
- `presentacion.html` abre con doble clic y funciona sin build.
- Las capturas utilizadas de `assets/` cargan correctamente y tienen alt. Hay 10 capturas disponibles; la presentación usa 8 en diapositivas y puede reutilizarlas.
- La zona del usuario en las capturas está difuminada.
- No hay 404 ni errores de consola.
- No hay desbordes en 1366 × 768, 1920 × 1080 ni scroll horizontal en 390 px.
- 12 notas del ponente presentes.
- La pregunta de la diapositiva 5 se escribe completamente al terminar la animación.
- El gráfico muestra 76, 120, 82.
- El PDF conserva una diapositiva por página.
- El botón de ayuda y los atajos funcionan.
- No se mencionan credenciales, usuarios reales, rutas internas ni datos sensibles.
- No se inventan métricas ni funcionalidades.

## 12. ENTREGABLE

```text
docs/presentacion/repositorio/
├─ presentacion.html
├─ README.md
└─ assets/
   ├─ dashboard.png
   ├─ documents.png
   ├─ search.png
   ├─ agent.png
   ├─ viewer.png
   ├─ audit.png
   ├─ admin.png
   ├─ upload.png
   ├─ pipeline.png
   └─ observability.png
```

Al final, reporta:

- número de diapositivas;
- capturas utilizadas;
- animaciones implementadas;
- resultado de las pruebas de tamaño y consola;
- cualquier dato que falte o marcador pendiente.
