# Demo para la empresa — búsqueda documental

Demo autónomo, animado e interactivo, sin dependencias de JavaScript, preparado para exponer la aplicación a la empresa en unos 12 minutos. Además del valor de negocio, explica cómo funciona por dentro (LLM, RAG, indexación, bases vectoriales, agentes y MCP), cómo se protege y cuáles son sus límites y riesgos.

## Abrir

Con el servidor local ya iniciado:

```text
http://127.0.0.1:5070
```

También se puede abrir directamente `index.html`; las capturas usan rutas relativas. Para abrir una escena concreta, añade su número al final: `index.html#6`.

## Recorrido

| # | Capítulo | Idea que transmite |
|---|---|---|
| 00 | Inicio | La memoria documental de la empresa ahora conversa |
| 01 | El problema | La información existe, pero cuesta encontrarla |
| 02 | La respuesta | Una pregunta, una respuesta y una fuente |
| 03 | Qué es un LLM | Predice la siguiente palabra; redacta bien, pero no conoce tus documentos (laboratorio de probabilidades) |
| 04 | Qué es RAG | Recuperar, aumentar, generar; comparación interactiva sin RAG / con RAG |
| 05 | Preparar la biblioteca | Indexación: carga, texto/OCR, fragmentos, embeddings e índice |
| 06 | Bases vectoriales | Búsqueda semántica frente a palabras clave; mapa interactivo de vecinos cercanos; SQL Server con caché y Pinecone |
| 07 | RAG paso a paso | Los seis pasos de una pregunta real, de la corrección a la verificación |
| 08 | Qué es un agente | Chat frente a agente con el mismo encargo; para qué sirven los agentes en la solución |
| 09 | Cómo funciona un agente | Agente = LLM + instrucciones + herramientas + reglas + memoria; ciclo objetivo → responder |
| 10 | El equipo de agentes | Los 7 agentes y el relevo Recuperador → Redactor → Verificador |
| 11 | Qué es MCP | El estándar abierto para conectar asistentes; las 4 herramientas de solo lectura |
| 12 | MCP en acción | Descubrir, decidir, autenticar, ejecutar/auditar y devolver |
| 13 | Con fuentes | La respuesta se puede comprobar y respeta permisos |
| 14 | En el día a día | El cambio entre buscar a ciegas y decidir con contexto |
| 15 | Herramientas | Ingesta, búsqueda híbrida, agentes, MCP, permisos, auditoría, coste y calidad |
| 16 | Control | Gobernanza, roles y doble control |
| 17 | Seguridad | Cinco capas: acceso TOTP, permisos, IA protegida, trazabilidad y plataforma |
| 18 | Limitaciones y riesgos | Seis riesgos con su mitigación: errores del modelo, calidad, vigencia, datos externos, escala y coste |
| 19 | Cómo empezar | Una implantación gradual: ordenar, probar y ampliar |
| 20 | Glosario | Ocho términos en tarjetas que se giran |
| 21 | Cierre | Menos tiempo buscando, más tiempo decidiendo |

## Interactividad y movimiento

- Las escenas 03–09, 11, 12, 17, 18 y 20 tienen laboratorios: pestañas, estaciones, pasos o tarjetas que responden a clics.
- Durante la narración, los pasos avanzan sincronizados con la voz; al pausar, avanzan solos en bucle y se pueden recorrer a mano.
- Fondo de red de nodos que reacciona al cursor, parallax en las escenas de apertura, capturas que se inclinan al pasar el ratón y entradas escalonadas.
- Con `prefers-reduced-motion` se desactivan el fondo animado y las transiciones.

## Controles

- **Interactivo**: en las escenas marcadas, pulsa pestañas, estaciones, pasos o tarjetas.

- **Comenzar recorrido**: inicia la reproducción automática.
- **Siguiente / anterior**: navegación manual.
- **Espacio** o botón central: reproducir o pausar.
- **← / →**: escenas anterior y siguiente.
- **Rueda del capítulo**: salta a una escena.
- **Pantalla completa**: botón superior derecho o inferior derecho.

La última escena incluye el enlace al buscador web real de la aplicación.

## Narración

El demo incluye voz neural pregrabada en español de Costa Rica:

```text
assets/audio/00-inicio.mp3 ... 10-cierre.mp3   (escenas originales)
assets/audio/llm.mp3, rag.mp3, indexar.mp3, rag-pasos.mp3,
            agentes-llm.mp3, mcp.mp3, mcp-accion.mp3, glosario.mp3,
            vectores.mp3, seguridad.mp3, limitaciones.mp3, agente.mp3
```

La narración comienza al pulsar **Comenzar recorrido**. Los controles permiten reproducir, pausar, repetir la escena, silenciar la narración.

La voz se genera con Microsoft Edge TTS (`es-CR-MariaNeural`) y queda almacenada localmente; no necesita conexión durante la presentación.

## Recursos

Las imágenes anonimizadas están en `assets/anon/` y provienen de la aplicación real:

```text
dashboard.png
search.png
pipeline.png
agent.png
admin.png
audit.png
```

La demo funciona sin conexión; las tipografías se cargan desde Google Fonts y, si no hay internet, se usan fuentes del sistema.
