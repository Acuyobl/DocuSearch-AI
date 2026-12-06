# Demo para la empresa — búsqueda documental

Demo autónomo, animado y sin dependencias de JavaScript, preparado para exponer la aplicación a la empresa en unos 4 minutos.

## Abrir

Con el servidor local ya iniciado:

```text
http://127.0.0.1:5070
```

También se puede abrir directamente `index.html`; las capturas usan rutas relativas.

## Recorrido

| Capítulo | Idea que transmite |
|---|---|
| Inicio | La memoria documental de la empresa ahora conversa |
| El problema | La información existe, pero cuesta encontrarla |
| La respuesta | Una pregunta, una respuesta y una fuente |
| Cómo responde | Buscar primero, redactar después y verificar siempre |
| Agentes | Los 7 agentes y el flujo Recuperador → Redactor → Verificador |
| Con fuentes | La respuesta se puede comprobar y respeta permisos |
| En el día a día | El cambio concreto entre buscar a ciegas y decidir con contexto |
| Herramientas | Ingesta, búsqueda híbrida, agentes, conectores, permisos, auditoría, coste y calidad |
| Cómo empezar | Una implantación gradual: ordenar, probar y ampliar |
| Control | Gobernanza, roles y doble control |
| Cierre | Menos tiempo buscando, más tiempo decidiendo |

## Controles

- **Comenzar recorrido**: inicia la reproducción automática.
- **Siguiente / anterior**: navegación manual.
- **Espacio** o botón central: reproducir o pausar.
- **← / →**: escenas anterior y siguiente.
- **Rueda del capítulo**: salta a una escena.
- **Pantalla completa**: botón superior derecho o inferior derecho.

La última escena incluye el enlace al buscador web real de la aplicación.

## Narración

El demo incluye voz neural pregrabada en español de Costa Rica y subtítulos:

```text
assets/audio/00-inicio.mp3 ... 10-cierre.mp3
```

La narración comienza al pulsar **Comenzar recorrido**. Los controles permiten reproducir, pausar, repetir la escena, silenciar y seguir los subtítulos visuales.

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
