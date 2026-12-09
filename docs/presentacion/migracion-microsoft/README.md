# DocuSearch con Microsoft: presentación animada

Recorrido narrado de unos 13 minutos que explica la propuesta de migrar el motor de IA de DocuSearch a Microsoft Foundry, con la gobernanza de datos en Purview y Entra ID.

El contenido sale del análisis [DocuSearch AI: migración a LLM y herramientas de Microsoft con gobernanza de datos](https://claude.ai/artifact/GNW2wgCZ556zK9nYTeNVKZ) (fuentes de Microsoft Learn consultadas el 08/12/2026). La estructura sigue [../PROMPT-MAESTRO.md](../PROMPT-MAESTRO.md).

## Cómo abrirla

Abre `index.html` con doble clic. No necesita servidor ni compilación. `index.html#N` abre directamente la escena N.

Teclado: ← y → para cambiar de escena, espacio para reproducir o pausar. Si el navegador bloquea el audio, se puede avanzar a mano.

## Escenas

| # | Escena | Qué se ve | Interacción |
|---|---|---|---|
| 00 | Inicio | DocuSearch rodeado de Entra ID, Foundry, Purview y Document Intelligence | Parallax con el puntero |
| 01 | Hoy | Mapa de la red corporativa y los datos que salen a DeepSeek, Pinecone y Langfuse | Pulsar cada flujo |
| 02 | Las piezas de Microsoft | Qué es Entra ID, Foundry, Purview, Document Intelligence, Agent Framework y AI Search, y su papel en DocuSearch | Pulsar cada pieza |
| 03 | La clave | Cadena Persona → Entra ID → Foundry → Purview | Pulsar cada eslabón |
| 04 | Lo que hay y su reemplazo | Tabla única: cada función, la pieza de hoy y su sustituto en Microsoft (incluidos los modelos), con estado y esfuerzo | Pulsar cada fila |
| 05 | Privacidad | Sin entrenamiento, residencia en la zona, vigilancia de abusos | Pulsar cada condición |
| 06 | Identidad y Purview | Qué capacidades se activan con clave compartida o con token de Entra ID | Interruptor |
| 07 | Qué aporta Purview | Lo que aporta Purview frente a lo que ya tiene DocuSearch | Pulsar cada fila |
| 08 | Lo que no cambia | Flujo de una pregunta con los dos controles propios (filtro RAG y AG-02) | Pulsar cada paso |
| 09 | Plan por fases | Las 6 fases (la 3 y la 4 en paralelo), con su puerta de salida | Pulsar cada fase |
| 10 | Costes | Factores de coste, sin importes | — |
| 11 | Riesgos | 6 riesgos de la migración con su mitigación | Pulsar cada riesgo |
| 12 | Decisiones | Las 5 preguntas abiertas de la fase 0 | Marcarlas como resueltas |
| 13 | Cierre | Orden recomendado y enlace al análisis completo | — |

## Archivos

- `demo.css` y `demo.js`: el motor (navegación, narración y pasos sincronizados con el audio), copiado de `../demo-empresa/`. En `demo.js` cambian solo los grupos de entrada escalonada y se añade la lista de decisiones.
- `migracion.css`: los estilos de las escenas propias de esta presentación.
- `assets/audio/*.mp3`: la narración, con la voz `es-CR-MariaNeural`.
- `tts.py`: el guion hablado de cada escena. Regenera los audios y muestra sus duraciones.

## Cambiar la narración

```bash
pip install edge-tts mutagen
python tts.py          # todas las escenas
python tts.py 04 09    # solo esas escenas
```

Copia cada duración que imprime el script en el `data-duration` de su escena en `index.html`.

### Pronunciación

`tts.py` aplica el diccionario `PRONUNCIACION` antes de sintetizar: los términos en inglés se escriben como los lee una voz en español (`Purview` → `Pérviu`, `Foundry` → `Fáundri`). Si una palabra suena mal, corrígela allí y regenera solo esa escena. `python tts.py --ver` muestra el texto tal como se envía a la voz.
