# DocuSearch AI

Control documental con **Blazor Interactive Server, ASP.NET Core 10 y SQL Server Express**.
Se compila y ejecuta con .NET y NuGet; **no necesita Node.js ni npm para compilar**. El
asistente puede usar un servidor **OpenCode** opcional (instalado aparte) o el modo
LangChain sobre OpenCode; si ambos están desactivados responde en modo extractivo.

## Índice

- [Índice de toda la documentación](docs/README.md)
- [Guía de mejoras y plan por fases](docs/GUIA-MEJORAS.md)
- [Especificaciones del agente](#especificaciones-del-agente)
- [Estado de implementación](docs/estado/ESTADO-IMPLEMENTACION.md)
- [Guía de pruebas](docs/operacion/GUIA-PRUEBAS.md)
- [Resumen ejecutivo de la presentación](docs/estado/RESUMEN-EJECUTIVO.md)
- [Detalle completo del agente](docs/arquitectura/AGENTE-DETALLE.md)
- [Investigación de integración con Langfuse](docs/arquitectura/LANGFUSE-INTEGRACION.md)
- [Conexión ya configurada](#conexión-ya-configurada)
- [Arranque](#arranque)
- [Módulos conservados](#módulos-conservados)
- [Procesamiento y almacenamiento](#procesamiento-y-almacenamiento)
- [Integridad y concurrencia](#integridad-y-concurrencia)
- [Asistente generativo: OpenCode, LangChain y Ollama](#asistente-generativo-opencode-langchain-y-ollama)
- [Observabilidad local sin Node.js](#observabilidad-local-sin-nodejs)
- [Autenticación en dos pasos (TOTP), permisos y modo local](#autenticación-en-dos-pasos-totp-permisos-y-modo-local)
- [Recuperar datos del navegador anterior](#recuperar-datos-del-navegador-anterior)
- [Validación](#validación)
- [Migraciones y publicación](#migraciones-y-publicación)
- [Cómo se construyó](#cómo-se-construyó)
- [Licencia](#licencia)

## Especificaciones del agente

El paquete [Specs del agente](agente-ia/specs/001-agente-documental/spec.md)
documenta requisitos, arquitectura, modelo de datos, decisiones, inicio rápido y
tareas con trazabilidad. Índice completo en [agente-ia](agente-ia/README.md).
Incluye LangChain/Ollama local, permisos, ingesta, chat y observabilidad sin Node.js;
distingue lo implementado de las mejoras propuestas.

## Conexión ya configurada

La instalación de referencia usa una instancia local ya inicializada. No es la única
opción: cualquier SQL Server 2019 o compatible accesible desde tu equipo sirve, y la
base se crea o se actualiza con `dotnet run -- --initialize-database`.

| Propiedad | Valor de referencia |
|---|---|
| Instancia | `localhost\SQLEXPRESS` (ejemplo) |
| Motor detectado | SQL Server 2019 Express, versión 15.0.2200.2 |
| Base de la aplicación | `DocuSearch` |
| Autenticación | Windows, mediante la identidad que ejecuta ASP.NET Core |
| Compatibilidad del proveedor | SQL Server 2019, nivel 150 |

La base de referencia fue creada e inicializada con cinco expedientes, tres usuarios
(los tres autorizados por TOTP) y seis departamentos. No se modificaron bases ajenas.
Para las pruebas se creó una base independiente `DocuSearch_tests`. No necesitas
instalar otro motor de base de datos ni configurar una contraseña SQL.

Para una instalación limpia, define la instancia y la cadena en el entorno antes de
inicializar. Así no dependes del nombre de equipo de quien creó este repositorio:

```powershell
$env:SQL_INSTANCE = "TU_EQUIPO\SQLEXPRESS"
$env:ConnectionStrings__Documents = "Server=$env:SQL_INSTANCE;Database=DocuSearch;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=8"
dotnet run -- --initialize-database
```

`SQL_INSTANCE` es solo una variable de apoyo para componer la cadena; la aplicación lee
`ConnectionStrings__Documents`. La cadena de referencia de `appsettings.json` es:

```text
Server=localhost\SQLEXPRESS;Database=DocuSearch;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=8
```

`TrustServerCertificate=True` permite el certificado local autofirmado de la instancia
de referencia. No desactiva el cifrado, pero omite validar su identidad: no lo uses en
un despliegue remoto. Con certificado confiable, configura `TrustServerCertificate=False`.
No se leen archivos `.env`.

## Arranque

Requisitos: SDK de .NET 10, acceso de tu usuario de Windows a la instancia configurada
y, para la generación configurada, Python 3.14 con LangChain y Ollama abierto.
Instala el entorno Python una vez con `.\LangChain\setup.ps1`.

```powershell
dotnet restore
dotnet run
```

Abre <http://localhost:5068>. La aplicación redirige a **/login**. La primera vez, abre
<http://localhost:5068/enroll> y escanea con tu app autenticadora el QR del correo que te
corresponde (o teclea la clave manual). Después entra con ese correo y el código de 6
dígitos que muestre el teléfono; los módulos respetan tu rol. **Salir**, en la cabecera,
o `GET /account/logout` cierra la sesión y vuelve al formulario de inicio.

```powershell
Invoke-RestMethod http://localhost:5068/health
```

La respuesta saludable indica `status: ready`, `database: SQL Server` y
`assistant: opencode:<proveedor>/<modelo>` (OpenCode directo), `langchain+opencode:<proveedor>/<modelo>` (LangChain)
(o `ollama-local` en modo directo), o `local-extractive` si desactivas las dos
generaciones.
Este campo identifica la configuración, no certifica la disponibilidad del modelo:
usa **Comprobar conexión** en el asistente. Una conexión o esquema SQL no disponible devuelve HTTP 503
y un error explícito; no existe respaldo en memoria que simule éxito.

Para orquestadores hay dos sondas adicionales: `GET /health/live` (proceso vivo, sin tocar la
base) y `GET /health/ready` (base disponible y **sin migraciones pendientes**; devuelve 503 si
falta aplicar el esquema).

Para inicializar una instalación nueva o aplicar las migraciones pendientes:

```powershell
dotnet run -- --initialize-database
```

Este comando es idempotente: aplica migraciones y solo inserta ejemplos si no existen
usuarios. No restablece expedientes existentes.
Si cambias de equipo, configura el nombre de servidor y permite a la identidad del proceso
acceder a la base. Crear una base requiere permisos de creación; operar una base existente
requiere permisos sobre sus tablas. No concedas privilegios de administrador del servidor
para un despliegue definitivo.

Para cambiar la conexión sin editar el archivo:

```powershell
dotnet user-secrets set "ConnectionStrings:Documents" "Server=OTRO_EQUIPO\SQLEXPRESS;Database=DocuSearch;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=8"
```

Los secretos de usuario se cargan en Development. También puedes proporcionar
`ConnectionStrings__Documents` mediante variables de entorno. No se leen archivos `.env`.
La aplicación web continúa siendo una demo local independientemente de la autenticación
de Windows utilizada para conectarse a SQL Server.

## Módulos conservados

| Módulo | Implementación actual |
|---|---|
| Dashboard | KPIs, distribución por categoría, ingesta mensual, almacenamiento y expedientes más consultados |
| Documentos | Catálogo, filtros, paginación, metadatos, borrado confirmado y descarga |
| Carga | Individual o lote, hasta 20 archivos con progreso y resultado independiente |
| Pipeline | Estado persistente, SHA-256 y reprocesamiento real |
| Buscador | Pestañas Buscar documentos y Asistente IA; coincidencia exacta o relevancia híbrida (léxica + embeddings locales), filtros e historial de sesión |
| Asistente integrado en el buscador | Respuestas generativas con OpenCode (agente sin herramientas) o LangChain/Ollama local, con citas; listas, fichas, páginas y entidades exactas; seguimiento del expediente anterior |
| Visor | Original PDF, texto por página, zoom, resumen, entidades, notas y ficha técnica |
| Reportes | Catálogo CSV, informe HTML autónomo e impresión a PDF |
| Auditoría | Eventos persistentes, filtros, resumen de riesgos AG-05 y exportación del historial |
| Observabilidad | Metadatos del agente, duración, errores y tokens reportados; acceso de administración general y auditoría |
| Calidad documental | Inspector determinista de OCR pendiente, originales ausentes, metadatos incompletos, duplicados SHA-256 e integridad; acceso de administración general y auditoría |
| Administración | Perfiles, roles, activación, departamentos, responsables y cuotas |
| Arquitectura | Descripción del sistema implementado |

En `/search`, alterna **Buscar documentos** y **Asistente IA** sin perder los
resultados ni la conversación mientras permanezcas en el buscador. Los filtros
de búsqueda no restringen el contexto del chat: el asistente consulta las fuentes
autorizadas para tu usuario autenticado. La dirección anterior `/agent` abre el mismo
buscador con el asistente seleccionado; ya no hay un módulo separado en el menú.

En el formulario de metadatos, **Sugerir ficha** (AG-01) propone título, categoría,
departamento, confidencialidad, palabras clave y resumen con **una sola llamada** al motor
activo. Exige una casilla de consentimiento, no guarda nada por sí solo, aplica el verificador
AG-02 y **bloquea** documentos `Confidencial`/`Estrictamente Secreto` cuando el motor es remoto;
el usuario revisa y pulsa **Guardar cambios** para aplicarla.

Se conserva el diseño de panel ejecutivo, tema oscuro/claro, acentos índigo/violeta, cabecera
y menú lateral compacto. El dashboard incluye tarjetas de indicadores con iconografía SVG,
distribución por categorías con colores y ranking de expedientes. El diseño es adaptable a móvil
y respeta la preferencia de movimiento reducido. La interfaz está reimplementada en Razor y CSS, no es una reproducción
píxel a píxel. El JavaScript propio se ejecuta únicamente en el navegador para tema,
transferencia de archivos y recuperación de datos anteriores.

La pantalla **Documentos** se reconstruyó tomando como referencia la copia del
prototipo original: cabecera y navegación compactas, filtros en cuatro columnas,
tabla con autor/fecha, categoría, confidencialidad por color y acciones con iconos.
El filtro por año sigue disponible como opción desplegable. Se conservan la
paginación y la búsqueda por etiquetas, y se recupera la búsqueda por palabras clave.
Las acciones de descarga y reprocesamiento requieren un PDF original y los permisos
correspondientes; no se reproducen las descargas simuladas ni las afirmaciones de
OCR vectorial del prototipo.

El resto de las pantallas también toma como referencia la estructura del prototipo:
banner ejecutivo y gráficos en Dashboard; fases de procesamiento en Pipeline;
buscador central con modos contextual/exacto; conversación con sugerencias y citas;
reportes con exportaciones y métricas; bitácora filtrable; administración por pestañas;
y arquitectura por capas. Las ventanas de carga individual/lote y edición recuperan
su cabecera y distribución, y el visor usa pantalla completa con documento y panel
lateral de resumen, entidades, notas y ficha técnica. En móvil estos paneles se apilan.
Se mantienen las confirmaciones de carga, los límites actuales y los permisos en servidor.
El catálogo y el asistente actualizan su lista al entrar. Si cargas un PDF desde otra
pestaña mientras permaneces en una pantalla, usa **Actualizar documentos** para
reflejar los cambios sin recargar el navegador ni borrar la conversación.
La presentación se adapta a funciones reales: no se muestran latencias, tendencias,
porcentajes de éxito ni servicios de IA simulados. No se afirma igualdad píxel a píxel.

## Procesamiento y almacenamiento

- Límite por PDF: **25 MB**, **500 páginas**, 250 000 caracteres por página y cinco
  millones de caracteres totales.
- Lote: hasta **20 PDF**, procesados secuencialmente, cada uno con su propia transacción.
  Un fallo no revierte los archivos del lote guardados anteriormente.
  Selecciona primero los archivos en el control de carga: «Procesar lote» permanece
  desactivado mientras la lista esté vacía. Si el selector no abre en la vista previa
  de VS Code, utiliza la aplicación en Edge o Chrome en `http://localhost:5068/`.
- PdfPig extrae la **capa de texto**, no imágenes. Una página sin texto marca el expediente
  como **Requiere OCR**; no se inventa contenido.
- La ingesta mantiene resúmenes extractivos y entidades por reglas. El asistente añade
  generación con OpenCode (local o remoto según configuración) o con Ollama local; el
  modo determinista sigue disponible sin modelo.
- **RAG híbrido:** recuperación léxica + embeddings locales (`bge-m3`, 1024 dimensiones) por
  página, guardados en `PageEmbeddings`; el vector de la consulta se calcula con Ollama local.
  Si el índice o el modelo no están disponibles, se usa solo el índice léxico.
- La indexación semántica se ejecuta al cargar, editar o reprocesar un expediente. Para una
  base existente, aplica primero la migración con `dotnet run -- --initialize-database` y
  después ejecuta `dotnet run -- --reindex-embeddings`; el comando informa cuántas páginas
  actualizó. El contenedor demo aplica la migración al arrancar. Los vectores no salen del
  equipo: se calculan contra `Embeddings:BaseUrl`.
- Las páginas sin capa de texto no generan embeddings: se marcan **Requiere OCR** y no se
  inventa contenido.

Configuración en `appsettings.json` (o variables `Embeddings__*`):

| Clave | Valor por defecto | Uso |
|---|---|---|
| `Embeddings:Enabled` | `true` | Activa el índice y la consulta semántica |
| `Embeddings:BaseUrl` | `http://127.0.0.1:11434` | Ollama local; en Docker: `http://host.docker.internal:11434` |
| `Embeddings:Model` | `bge-m3` | Modelo de embeddings (1024 dimensiones) |
| `Embeddings:Dimensions` | `1024` | Validación de dimensión del vector |
| `Embeddings:TimeoutSeconds` | `60` | Límite por llamada de embeddings |
| `Embeddings:MaxChars` | `2000` | Texto máximo por página que se vectoriza |

La demo Docker ya arranca con `Embeddings__BaseUrl=http://host.docker.internal:11434`.
Si el servidor no responde, la búsqueda y el asistente siguen funcionando en modo léxico.

**Pinecone opcional.** Además del índice local, se puede sincronizar el mismo vector de
página con Pinecone y consultarlo con filtros de `documentId` para respetar el RBAC. Pinecone
recibe **solo id, vector y metadatos** (código, página, modelo, departamento y
confidencialidad), nunca el texto ni el PDF. La API key se pasa por entorno
(`Pinecone__ApiKey`) y no se versiona. El índice debe existir previamente con dimensión
**1024** y métrica **cosine** (por ejemplo, `docusearch-rag`). Si Pinecone no responde,
la búsqueda sigue con SQL Server y el índice léxico.

```powershell
# Sincronizar todos los vectores locales a Pinecone (requiere Pinecone__ApiKey)
dotnet run -- --sync-pinecone

# La reindexación local también sincroniza Pinecone si está habilitado
dotnet run -- --reindex-embeddings
```

| Clave | Valor por defecto | Uso |
|---|---|---|
| `Pinecone:Enabled` | `false` | Activa el índice externo opcional |
| `Pinecone:ApiKey` | vacío | Se recomienda `Pinecone__ApiKey` por entorno; no versionar |
| `Pinecone:IndexName` | `docusearch-rag` | Índice existente, 1024 dims, cosine |
| `Pinecone:Namespace` | `docusearch` | Separación lógica de vectores |
| `Pinecone:TopK` | `12` | Candidatos por consulta |
| `Pinecone:MinScore` | `0.35` | Similitud mínima para aceptar un candidato |
| `Pinecone:TimeoutSeconds` | `30` | Límite de red con Pinecone |
- Los cinco ejemplos conservan sus páginas de referencia y notas, pero no incluyen PDF
  original. Sus hashes históricos no prueban un archivo que no se proporcionó; la
  interfaz los identifica como **Sin original**.
- Metadatos en tablas relacionales, páginas y notas JSON en `nvarchar(max)` con validación
  `ISJSON`, originales en `varbinary(max)`.
- Transacciones y `sp_getapplock` serializan las mutaciones entre circuitos; las lecturas
  no toman el lock y los contadores se actualizan con `ExecuteUpdateAsync`.
- Las cuotas cuentan solo PDF originales realmente guardados. No incluyen tamaños ficticios
  de ejemplos sin archivo. SQL Server Express 2019 tiene un límite global de **10 GB por base**
  para datos: las cuotas departamentales no amplían ese límite. El motor informa explícitamente
  si se queda sin espacio. Para una colección mayor, migra a una edición con mayor capacidad
  o diseña un almacenamiento externo protegido para los originales.
- Notas compartidas persistentes; usa **Actualizar notas** para ver cambios de otros circuitos.
  No se afirma sincronización en tiempo real.

## Integridad y concurrencia

- **Integridad al servir:** al abrir o descargar un PDF se recalcula su SHA-256 y se
  compara con el registrado. Si no coincide, la entrega se cancela y se audita
  `INTEGRITY_MISMATCH` con estado **ADVERTENCIA**.
- **Ejemplos sin original:** los expedientes de ejemplo que no incluyen PDF original ya
  no muestran un hash como garantía; la interfaz indica **Sin original** y las acciones
  que requieren el archivo siguen deshabilitadas.
- **Lecturas sin lock:** `ViewAsync` y `FileAsync` ya no toman `sp_getapplock`. El
  bloqueo queda solo para las mutaciones, y el parseo PDF del reproceso se ejecuta fuera
  de la transacción y del lock para no retenerlo durante el trabajo pesado.
- **Contadores:** se actualizan con `ExecuteUpdateAsync`, sin lecturas intermedias.

## Asistente generativo: OpenCode, LangChain y Ollama

El motor se elige explícitamente: **OpenCode** (si `OpenCode:Enabled=true`), después
**LangChain/Ollama local** (si `Ollama:Enabled=true`) y, si ambos están desactivados,
respuesta **extractiva** por reglas. En todos los modos la recuperación de fuentes, el
RBAC y la validación de citas siguen en C#; el modelo solo recibe fragmentos autorizados.

### Motor OpenCode (opcional, prioritario)

`OpenCode` es un agente de terminal que ya está instalado en este equipo (Node 24 +
`opencode`). La aplicación **no lo arranca**: se conecta a un servidor `opencode serve`.
En cada consulta se envían **todas las herramientas desactivadas**, de modo que el modelo
no accede a archivos, shell ni internet.

Compatible **solo con OpenCode 2** (CLI 2.2.5+, incluida en OpenCode Desktop/IDE).
El cliente usa `/api/info`, `/api/provider`, `/api/model`, `/api/agent` y `/api/session`.
En cada generación crea una sesión con **permisos denegados** (sin herramientas), envía el
prompt y espera el mensaje del asistente; las citas se validan en C#.

```powershell
# OpenCode 2 (CLI incluido en OpenCode Desktop/IDE)
$env:OPENCODE_SERVER_PASSWORD = "cambia-esta-clave"
$cli = Get-ChildItem "$env:APPDATA\ai.opencode.desktop\cli" -Recurse -Filter opencode-cli.exe |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
& $cli.FullName serve --port 4097 --hostname 127.0.0.1
```

> OpenCode 1 **ya no es compatible**. Si el servidor responde la API clásica de OpenCode 1,
> el asistente muestra un error explícito en lugar de intentar el protocolo antiguo.

Configuración en `appsettings.json` (o variables `OpenCode__*`):

| Clave | Valor de referencia | Nota |
|---|---|---|
| `Enabled` | `true` | Con `true` el asistente usa el catálogo de OpenCode |
| `BaseUrl` | `http://127.0.0.1:4097` | Debe ser loopback salvo `AllowNonLoopback=true` |
| `Username` / `Password` | `opencode` / *(vacío)* | Basic auth de `OPENCODE_SERVER_PASSWORD`; la contraseña no se versiona |
| `Agent` | *(vacío)* | Si está vacío se usa el agente por defecto de OpenCode; en cada consulta se envían **todas las herramientas desactivadas**. Si se indica un nombre, debe existir en `opencode.json` |
| `ProviderId` / `ModelId` | `ollama` / `qwen3:4b` | Solo valores de reserva para llamadas sin perfil; el selector usa el catálogo descubierto |
| `TimeoutSeconds` | `120` | 5–600 |
| `UseLangChain` | `false` (la demo Docker lo activa) | Orquesta la generación con LangChain (Python) usando OpenCode como proveedor; no requiere Ollama |
| `PythonExecutable` | *(ruta al Python de LangChain)* | Solo con `UseLangChain=true`; por defecto el venv de `LangChain\setup.ps1` |
| `AllowNonLoopback` | `false` | Necesario para `host.docker.internal`; exige contraseña |

### Modelos gratis y locales: catálogo dinámico (funciona en cualquier equipo)

No hay modelos escritos a mano. Al abrir el asistente (y al pulsar **Actualizar motores**)
la aplicación consulta `GET /api/provider` y `GET /api/model` de OpenCode 2 y construye el
selector con:

- **Pago** — modelos con coste de proveedores conectados (p. ej. los dos de DeepSeek:
  `deepseek-flash` y `deepseek-v4-pro`). Se envían fragmentos autorizados al proveedor y
  el coste lo marca su tarifa; no hay fallback automático entre proveedores.
- **Gratis** — **visibles por defecto**: modelos con `cost.input = 0` y `cost.output = 0`
  de proveedores conectados. Suelen ser los `*-free` del proveedor `opencode`. En OpenCode 2
  la sesión se crea con permisos `deny` para que el modelo no use herramientas; la cuota
  gratuita puede agotarse y se informa el error.
- **Locales** — opcionales y **ocultos por defecto** (`Assistant:IncludeLocalModels=false`):
  proveedores `ollama`/`lmstudio`/`llamacpp` o con `baseURL` de loopback.
- **Sin LLM** — modo extractivo por reglas, siempre disponible.

El catálogo depende del OpenCode de cada máquina, no del repositorio; por eso funciona
igual en otro equipo. Límites y preferencias:

| Clave | Valor | Efecto |
|---|---|---|
| `Assistant:DefaultProfile` | `free:opencode/deepseek-v4.1-flash-free` | Id preferido (`free:opencode/…`, `paid:deepseek/deepseek-flash`, `extractive`). Si no existe: modelo de pago preferido, luego gratis, luego locales |
| `Assistant:MaxFreeModels` | `40` | Máximo de modelos gratis listados |
| `Assistant:MaxPaidModels` | `10` | Máximo de modelos de pago por proveedor (`0` los oculta) |
| `Assistant:MaxLocalModels` | `20` | Máximo de modelos locales listados |
| `Assistant:IncludeFreeModels` | `true` | Muestra el grupo Gratis |
| `Assistant:IncludeLocalModels` | `false` | Muestra el grupo Locales y el perfil LangChain/Ollama |

El **administrador general** cambia de motor en el selector **Motor** de la cabecera del
asistente, sin editar archivos ni reiniciar; el cambio es inmediato y vive en memoria.
Un usuario normal ve el motor activo. La lista se puede inspeccionar sin abrir la
interfaz con `GET /assistant/engines` (requiere sesión autenticada).

**Aviso sobre los modelos gratis:** dependen de la cuota del proveedor en OpenCode. Si el
proveedor agota esa cuota, el asistente devuelve la respuesta extractiva con las fuentes
autorizadas; no se queda esperando indefinidamente ni cambia de proveedor por su cuenta.

### Resiliencia ante fallos del motor

Las llamadas al modelo pasan por una política de resiliencia (`AgentResilience`):

- **Reintentos con backoff exponencial + jitter**: hasta 3 intentos (400 ms → 5 s) solo
  para fallos transitorios (timeout, conexión, HTTP 408/429/5xx). Un fallo determinista
  (respuesta sin citas, validación) no se reintenta.
- **Circuit breaker**: tras 5 consultas consecutivas fallidas se abre el circuito durante
  60 s; las llamadas siguientes fallan rápido en lugar de seguir consumiendo cuota.
- **Timeout por intento**: 75 s por intento, además del timeout propio de OpenCode y del
  worker de LangChain.
- **Fallback a revisión humana**: si se agotan los reintentos o el circuito está abierto,
  el asistente devuelve la respuesta extractiva con las fuentes autorizadas, la etiqueta
  «revisión humana» y la traza con `human_fallback`. No se cambia de proveedor ni se
  inventa una respuesta.

Configuración (`Resilience` en `appsettings.json`):

| Clave | Valor | Efecto |
|---|---|---|
| `MaxAttempts` | `3` | Intentos totales por operación |
| `BaseDelayMs` / `MaxDelayMs` | `400` / `5000` | Backoff y tope |
| `FailureThreshold` | `5` | Fallos consecutivos para abrir el circuito |
| `BreakSeconds` | `60` | Tiempo con el circuito abierto |
| `AttemptTimeoutSeconds` | `75` | Timeout por intento (0 lo desactiva) |

`GET /assistant/engines` incluye `circuit` con el estado (`closed`, `closed:N fallo(s)` u
`open:Ns`).

La aplicación crea una sesión por consulta (`POST /api/session`), envía pregunta + fuentes a
`POST /api/session/:id/prompt`, consulta el mensaje del asistente, valida que la respuesta sea JSON con citas dentro de las
fuentes enviadas y elimina la sesión al terminar. La contraseña se pasa por entorno
(`OpenCode__Password`), nunca en el repositorio.

En el compositor del chat, **Enter envía la pregunta** y **Mayús+Enter** inserta un salto
de línea; el botón *Consultar* hace lo mismo. El compositor queda fijo al pie del panel
para que siga accesible mientras crece la conversación.

Conexión **LangChain/Ollama**: ASP.NET Core → Python / LangChain → Ollama →
`qwen2.5-coder:7b`. Está disponible como perfil **LangChain · Ollama local** dentro del
grupo **Locales** del selector cuando `Ollama:Enabled=true`, incluso con OpenCode activo;
si Ollama no responde el perfil aparece como «sin conexión». Requiere Ollama activo, el
modelo descargado y el entorno Python de `setup.ps1`; la aplicación no instala ni
descarga modelos automáticamente.

Python corre como **worker residente** (`LangChain/worker_server.py`, `PythonWorker:Resident=true`):
la aplicación lo lanza con `-I` la primera vez que hace falta y lo reutiliza, así que cada
consulta ya no paga el arranque del intérprete ni la importación de LangChain/LangGraph
(2–3 s antes; ahora milisegundos). Escucha solo en `127.0.0.1`, en un puerto efímero, y
exige un token aleatorio que la aplicación genera en cada arranque. Termina cuando la
aplicación cierra su stdin y se relanza solo si muere. Si no puede arrancar, cada consulta
vuelve al modo anterior (`PythonWorker:Resident=false`): un proceso hijo por consulta, con
la pregunta y las fuentes por stdin y la respuesta JSON por stdout. En ambos modos nada se
guarda en archivos temporales, el entorno heredado se restringe y el tracing
LangSmith/LangChain se desactiva para evitar envío de consultas a telemetría externa.

Preparación única (descarga paquetes de PyPI, no documentos):

```powershell
.\LangChain\setup.ps1
```

El entorno virtual se instala fuera del proyecto en
`%LOCALAPPDATA%\DocuSearch\LangChain\.venv`. La publicación incluye el worker,
no Python ni el entorno virtual; ejecuta la preparación también al cambiar de equipo.
Si necesitas otra ubicación, configura `Ollama:PythonExecutable` con la ruta absoluta
al Python del entorno virtual (se admite `%LOCALAPPDATA%`).

LangChain usa `ChatPromptTemplate`, `ChatOllama` y salida estructurada con esquema
Pydantic. No es un agente autónomo con herramientas: no añade por sí solo memoria,
OCR. Los embeddings se calculan en C# contra el Ollama local; LangChain solo
organiza la preparación de mensajes y la generación estructurada local. La recuperación
híbrida y la autorización siguen en C#.

#### LangChain sin Ollama (usando OpenCode)

Con `OpenCode:UseLangChain=true` **no hace falta Ollama**: el worker
`LangChain/opencode_worker.py` usa LangChain (`ChatPromptTemplate` + `Runnable` +
`StrOutputParser`) para preparar el prompt y guardar el parsing, y llama al servidor
OpenCode 2 (`/api/session` + `/api/session/:id/prompt`) con el modelo **gratis o de pago** que el
usuario haya elegido en el selector. Las herramientas se desactivan con permisos `deny` y la
validación de citas sigue en C#. La etiqueta del motor y el selector muestran
«LangChain · OpenCode · proveedor/modelo».

Configúralo con:

```json
"OpenCode": {
  "UseLangChain": true,
  "PythonExecutable": "%LOCALAPPDATA%\\DocuSearch\\LangChain\\.venv\\Scripts\\python.exe"
}
```

En Docker hay que instalar `python3` y las dependencias de `LangChain/requirements.txt`
en la imagen y apuntar `OpenCode:PythonExecutable` a ese Python (por ejemplo
`/usr/bin/python3`). Verificado sin Ollama con OpenCode 2 real (prueba C#
`--langchain-opencode`) y 6 pruebas Python del worker (`LangChain/test_opencode_worker.py`).

Configuración en `appsettings.json`:

```json
"Ollama": {
  "Enabled": true,
  "UseLangChain": true,
  "BaseUrl": "http://127.0.0.1:11434",
  "Model": "qwen2.5-coder:7b",
  "TimeoutSeconds": 240
}
```

- Solo se admiten IP de loopback, sin credenciales, redirecciones ni proxy HTTP.
- Antes de enviar fragmentos al modelo, tanto C# como el worker comprueban `/api/show`: formato GGUF, capacidad
  generativa y ausencia de `remote_host`/`remote_model`. Se rechazan modelos cloud.
- La recuperación usa los permisos actuales; se envían como máximo seis fragmentos,
  de hasta 1000 caracteres más el indicador de truncamiento cada uno, con código,
  título y página. No se envía el PDF, la base completa ni el historial de conversación.
- Las citas JSON deben pertenecer a las fuentes enviadas. Al terminar se comprueba
  nuevamente el acceso, por si el perfil o los permisos cambiaron durante la generación.
- Las listas, fichas, metadatos, entidades y páginas explícitas mantienen la respuesta
  exacta por reglas, sin pasar por el modelo. Sin fuentes no se genera una respuesta.
  Cada mensaje identifica si se utilizó LangChain/Ollama o extracción local.
- El modelo no dispone de herramientas ni acceso directo a archivos, SQL o internet.
  La IA puede equivocarse: validar los IDs de cita no garantiza que su texto sea cierto.
  La búsqueda es híbrida (léxica + embeddings locales); el contexto sigue siendo parcial.
  Si Ollama/embeddings no están disponibles, se usa el índice léxico.
- Si Python, LangChain u Ollama falla o excede el tiempo de espera, se muestra el error y se libera la
  interfaz; no se cambia silenciosamente a otro motor o proveedor.
- Para usar solo la extracción existente, configura `Enabled: false`.
- Para elegir explícitamente la conexión C# directa anterior, configura
  `UseLangChain: false`; nunca se usa como fallback automático.

**Comprobar conexión** verifica el modelo local y la importación del worker LangChain
sin enviar documentos ni generar una respuesta. La primera
generación puede tardar más por la carga en memoria. El seguimiento usa el último
código de expediente, no una memoria conversacional completa.

Como defensa adicional a nivel del servidor Ollama, su documentación permite configurar
`OLLAMA_NO_CLOUD=1` y reiniciarlo. No se modifica ni reinicia automáticamente este servicio
compartido; las restricciones anteriores se aplican a la conexión de esta aplicación.
Consulta la [FAQ oficial](https://docs.ollama.com/faq#how-do-i-disable-ollamas-cloud-features).

## Observabilidad local sin Node.js

El módulo **Observabilidad** (`/observability`) es una implementación propia en
Blazor/C# y SQL Server; **no es Langfuse**. El servidor de Langfuse utiliza Node.js,
incluso en contenedores, por lo que no se incorpora para respetar la prohibición
de usar Node.js. No requiere Docker, servicios de telemetría ni dependencias adicionales.

- Cada llamada al agente registra al terminar una fila en `AgentTraces`: ID aleatorio,
  fecha UTC, motor/modelo, estado, duración total, categoría de error y tokens disponibles.
- No se guardan preguntas, respuestas, fragmentos, códigos de documento, usuarios,
  nombres ni mensajes de excepción en estas trazas. Los nuevos eventos `AGENT_QUERY`
  de la auditoría también omiten el texto de la pregunta. Los eventos históricos de
  auditoría se conservan sin modificación; podrían contener consultas anteriores.
- Duración: recuperación de fuentes, comprobaciones y generación; no incluye guardar
  la propia traza. Las consultas extractivas también se registran. Las comprobaciones
  de conexión y las cargas PDF no son consultas del agente y no generan estas trazas.
- Tokens: uso reportado por Ollama, transmitido desde los metadatos de `ChatOllama`
  o desde la API directa. No se estiman ni se piden al modelo. Sin generación o sin
  contadores se muestra «—», no un cero inventado. Los errores pueden no disponer de uso.
- El panel muestra las últimas 500 consultas, media y percentil 95 de duración,
  conteos por estado y suma de los tokens disponibles. **Actualizar métricas** vuelve
  a consultar la base; no hay actualización en tiempo real ni alertas automáticas.
- Solo administración general y auditoría pueden leer el panel; la comprobación se
  realiza también en el servicio C#. La autorización se aplica al usuario autenticado.
- Las trazas persisten al reiniciar. No se borran automáticamente: las 500 filas son
  el límite de visualización, no una política de retención. No se calcula costo,
  calidad de respuestas ni tiempos separados por etapa. La administración general puede
  **purgar trazas anteriores a `Observability:RetentionDays`** (90 por defecto) desde el panel;
  la purga deja un evento `PURGE_TRACES` en la bitácora.
- Con `Logging:Json=true` los logs salen en JSON con `RequestId`; cada respuesta incorpora
  `X-Request-Id` (o reutiliza el recibido). No se registra query string ni contenido.
- Un fallo al persistir observabilidad se informa explícitamente en la interfaz y
  en la consola con ID y tipo de fallo, sin registrar el contenido de la consulta.
  No se reporta observabilidad exitosa si SQL Server no pudo guardarla.

La migración aditiva `AgentObservability` crea únicamente la tabla e índice de
trazas. Antes de ejecutar la nueva versión contra una base existente:

```powershell
dotnet run -- --initialize-database
```

No restablece los documentos existentes. LangSmith y los exportadores externos
permanecen desactivados; no se conecta a Langfuse Cloud.

## Autenticación en dos pasos (TOTP), permisos y modo local

La aplicación usa **cookie de autenticación de ASP.NET Core** y exige **verificación en
dos pasos con TOTP** (RFC 6238: HMAC-SHA1, 6 dígitos, pasos de 30 s), compatible con
Google Authenticator, Microsoft Authenticator, Authy, 1Password y similares. La
contraseña no se escribe: **la clave de acceso es el código temporal de la app
autenticadora**.

- `GET /login`: formulario con correo y código de 6 dígitos. `POST /account/login`
  recibe `email`, `code`, `returnUrl` y el token antiforgery.
- `GET /enroll`: alta de dispositivos. Muestra el QR y la clave manual de cada usuario;
  cada persona escanea **solo su** código. Se desactiva con `Auth:EnrollmentEnabled=false`
  cuando todos los teléfonos estén inscritos. **Solo responde desde loopback**, porque la
  página muestra secretos TOTP.
- `GET /account/logout` o el botón **Salir** de la cabecera cierran la sesión.
- La cookie se llama `DocuSearch.Auth`, es HttpOnly y la sesión es deslizante con
  `Auth:SessionHours` (8 horas por defecto).
- Cada código TOTP es de **un solo uso**: se rechaza reutilizar el mismo paso de 30 s,
  aunque siga dentro de la ventana de tolerancia (`Auth:TotpWindow`, ±1 por defecto).
- Tras varios intentos fallidos por cuenta se aplica un **bloqueo temporal**
  (`Auth:MaxFailedAttempts`, 10 por defecto; `Auth:LockoutMinutes`, 5 por defecto). Es un
  bloqueo en memoria por instancia; no sustituye un bloqueo distribuido en varias instancias.
- La identidad procede de los claims del usuario (`NameIdentifier`, `Name`, `Email`,
  `Role` y `department`); `LocalSession` se rellena con ellos y el RBAC se sigue
  aplicando en el servidor. La cabecera muestra el usuario autenticado.
- Los usuarios se sincronizan con la configuración: en el primer acceso se crea el
  usuario con el rol y el departamento indicados en `Auth:Users` (o se actualizan).
- La autenticación de Windows se usa solo para conectar con SQL Server; no identifica a
  los usuarios del navegador.

Usuarios autorizados en `Auth:Users` de `appsettings.json`:

| Correo | Rol | Departamento |
|---|---|---|
| `admin.demo@example.test` | Administrador General | Tecnología & TI |
| `gestor.demo@example.test` | Gestor Documental | Tecnología & TI |
| `auditor.demo@example.test` | Auditor de Seguridad | Auditoría & Control |

Los secretos TOTP **no se versionan** en `appsettings.json`. Cada entrada de `Auth:Users` solo
declara correo, nombre, rol y departamento; el secreto Base32 se guarda fuera del repositorio,
en user-secrets o en una variable de entorno (`Auth__TotpSecrets__<correo>`):

```powershell
dotnet user-secrets set "Auth:TotpSecrets:admin.demo@example.test" "<BASE32_DE_32_CARACTERES>"
dotnet user-secrets set "Auth:TotpSecrets:gestor.demo@example.test" "<BASE32_DE_32_CARACTERES>"
dotnet user-secrets set "Auth:TotpSecrets:auditor.demo@example.test" "<BASE32_DE_32_CARACTERES>"
dotnet user-secrets list
```

Las cuentas del repositorio son de ejemplo (`@example.test`). Las cuentas reales tampoco se
versionan: se sobrescriben por posición en user-secrets (o con `Auth__Users__0__Email`, etc.):

```powershell
dotnet user-secrets set "Auth:Users:0:Email" "persona@empresa.com"
dotnet user-secrets set "Auth:Users:0:Name" "Nombre Apellido"
dotnet user-secrets set "Auth:TotpSecrets:persona@empresa.com" "<BASE32_DE_32_CARACTERES>"
```

El CI falla si aparece un correo de un proveedor personal (Gmail, Outlook, Yahoo…) en un
archivo versionado.

`Auth:EnrollmentEnabled` es `false` por defecto. Para inscribir o reinscribir un teléfono,
actívalo temporalmente (`dotnet user-secrets set "Auth:EnrollmentEnabled" "true"`) y abre
`/enroll`; cuando todos los dispositivos estén dados de alta, vuelve a desactivarlo. Para
rotar un dispositivo, genera un secreto Base32 nuevo de 160 bits (32 caracteres), guárdalo
con `dotnet user-secrets set`, activa el alta y vuelve a escanear el QR: los códigos
anteriores dejan de ser válidos. La integración continua falla si `appsettings.json` vuelve a
contener un secreto `TotpSecret`. Los roles siguen en configuración: para producción hay que
sustituir este esquema por ASP.NET Core Identity u OIDC con TOTP o passkeys, junto con TLS.
Ya no es un selector de perfiles sin autenticación.

El middleware `Demo:LocalOnly` (por defecto `true`) rechaza las peticiones que no
provengan de loopback y también las que traigan cabeceras de reenvío (`X-Forwarded-*`
o `Forwarded`), lo que mitiga el bypass por proxy. Al publicar, ponlo en `false` y
configura TLS (`Security:Https:Enabled`). Se envían además cabeceras de seguridad:
`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`,
`Permissions-Policy` y `Cross-Origin-Opener-Policy`.

Las operaciones se autorizan en servidor:

- Administrador general: todos los documentos y operaciones.
- Administrador departamental: hasta Confidencial, solo su departamento; carga, edición y reproceso.
- Gestor: hasta Confidencial; carga, edición y reproceso.
- Consultor: Público y Uso Interno.
- Auditor: lectura hasta Estrictamente Secreto y auditoría; sin edición.
- Borrado y administración: solo administrador general.
- Descarga explícita: confidenciales para perfiles de gestión y secretos solo para administrador.

La misma matriz rige catálogo, búsqueda, agente, visor y reportes. Esto corrige la exposición
de fuentes restringidas que permitían algunas pantallas del prototipo.
Un PDF entregado al navegador puede guardarse desde el visor integrado: el botón restringido
de descarga **no es DRM**.

La bitácora es de solo anexado desde la aplicación y sobrevive al restablecimiento.
Un administrador de SQL Server puede modificarla; no se afirma inmutabilidad criptográfica.

## Recuperar datos del navegador anterior

No borres localStorage ni IndexedDB hasta comprobar la importación.

1. Detén la aplicación e iníciala en el mismo **origen anterior**:

   ```powershell
   $env:ASPNETCORE_ENVIRONMENT = "Development"
   dotnet run --no-launch-profile --urls http://localhost:5173
   ```

2. En el mismo navegador y perfil que usabas antes abre <http://localhost:5173/migrate.html>.
   Si usabas `127.0.0.1`, otro puerto o HTTPS, reproduce exactamente ese origen.
3. Exporta el respaldo completo. Solo lee los datos anteriores. Si no existía la base de PDF,
   usa la opción explícita **solo metadatos**, que no incluye originales.
4. Entra al sistema como administrador y abre **Administración → Migración y datos**.
5. Importa el JSON y verifica documentos, notas y originales antes de eliminar datos antiguos.

Límites del respaldo: 100 MB de JSON, 100 documentos, 1000 usuarios, 100 departamentos
y 10 000 eventos históricos. La importación es una transacción completa: un conflicto revierte
todo el respaldo. Actualiza documentos del mismo ID; no elimina un PDF del servidor por
estar ausente del respaldo. Los PDF importados se analizan de nuevo y se recalcula su hash.
El historial importado se identifica como no verificado, separado de los eventos del servidor.
Los respaldos mayores requieren división controlada antes de importarlos.

Los archivos `.txt` y `.docx` originales se conservan como requisitos históricos, no como
código, dependencias o instrucciones vigentes de compilación.

## Validación

```powershell
dotnet build
dotnet run --project .\tests\DocuSearch.Checks.csproj
```

87 comprobaciones sin servicios: datos, permisos, búsqueda, respuestas locales, CSV seguro,
HTML, PDF reales, límites exactos, esquema SQL Server, TOTP y Ollama/OpenCode con HTTP
simulado: privacidad, contexto acotado, citas, errores y liberación del estado ocupado.
El verificador determinista AG-02 añade **10 comprobaciones** de citas, páginas, fuentes y
duplicados, también sin servicios:

```powershell
dotnet run --project .\tests\DocuSearch.Checks.csproj -- --verifier
```

Ese comando ejecuta **97** comprobaciones (87 base + 10 del verificador). Un fallo produce
código de salida no cero.

El inspector determinista AG-10 añade **5 comprobaciones** de calidad documental:

```powershell
dotnet run --project .\tests\DocuSearch.Checks.csproj -- --inspector
```

Ese comando ejecuta **92** comprobaciones (87 base + 5 del inspector).

El parser del Catalogador AG-01 añade **5 comprobaciones** de la ficha propuesta:

```powershell
dotnet run --project .\tests\DocuSearch.Checks.csproj -- --catalog
```

Ese comando ejecuta **92** comprobaciones (87 base + 5 del catalogador).

El Auditor determinista AG-05 añade **5 comprobaciones** de riesgos de la bitácora:

```powershell
dotnet run --project .\tests\DocuSearch.Checks.csproj -- --audit
```

Ese comando ejecuta **92** comprobaciones (87 base + 5 del auditor).

El bloqueo temporal de login añade **5 comprobaciones**:

```powershell
dotnet run --project .\tests\DocuSearch.Checks.csproj -- --auth
```

Ese comando ejecuta **92** comprobaciones (87 base + 5 de autenticación).

El RAG híbrido añade **5 comprobaciones** (coseno, recuperación vectorial, híbrida y serialización):

```powershell
dotnet run --project .\tests\DocuSearch.Checks.csproj -- --rag
```

Ese comando ejecuta **92** comprobaciones (87 base + 5 de RAG).

Para ejecutar todas las suites deterministas de una vez:

```powershell
.\tests\run-all.ps1
```

La integración con SQL Server se añade con `-IncludeDatabase` y
`DOCUSEARCH_TEST_CONNECTION` apuntando a una base desechable terminada en `_tests`.

La integración continua ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)) ejecuta
la compilación y las 87 comprobaciones sin servicios.

Para añadir una generación real con el modelo local, usando únicamente una fuente sintética:

```powershell
dotnet run --project .\tests\DocuSearch.Checks.csproj -- --langchain
```

Esto añade tres pruebas: disponibilidad del worker, rechazo de endpoint remoto y
generación real desde C# con LangChain y Ollama. `--ollama` permite probar también
la conexión directa anterior. La integración con OpenCode se prueba contra un servidor real:

```powershell
$env:DOCUSEARCH_OPENCODE_URL = "http://127.0.0.1:4097"
$env:DOCUSEARCH_OPENCODE_PASSWORD = "cambia-esta-clave"
$env:DOCUSEARCH_OPENCODE_PROVIDER = "deepseek"      # o "ollama"
$env:DOCUSEARCH_OPENCODE_MODEL = "deepseek-flash"   # o "qwen3:4b"
dotnet run --project .\tests\DocuSearch.Checks.csproj -- --opencode
```

Añade dos pruebas (salud + agente y generación con cita) y envía únicamente una fuente
sintética. Pruebas Python (ocho, sin modelo ni red):

```powershell
& "$env:LOCALAPPDATA\DocuSearch\LangChain\.venv\Scripts\python.exe" -m unittest discover -s .\LangChain -p "test_*.py" -v
```

Pruebas reales de integración en una base **exclusiva y desechable**:

```powershell
$env:DOCUSEARCH_TEST_CONNECTION = "Server=localhost\SQLEXPRESS;Database=DocuSearch_tests;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=8"
dotnet run --project .\tests\DocuSearch.Checks.csproj -- --database
```

La suite exige el sufijo `_tests` y restablece sus ejemplos. **No la apuntes a datos que
quieras conservar.** La base se crea automáticamente si la identidad tiene permisos.
La suite con `--database --langchain` ejecuta 102 comprobaciones: las 87 sin
servicios, tres de LangChain real y once de SQL Server. Incluye inicialización idempotente, cargas,
original persistente, metadatos, notas, reproceso, permisos reales, cuotas, agente, importación,
notas concurrentes, rollback de importaciones fallidas, contexto autorizado del consultor
y bloqueo de una respuesta si cambia el perfil durante la generación.
Se validan también la persistencia y privacidad de las trazas, la omisión de las
preguntas en nuevos eventos de auditoría y el acceso restringido al panel.
La base principal `DocuSearch` no se utiliza para pruebas destructivas.
También se comprobaron en el navegador los diez módulos, el agente con apertura de su
página citada, la restricción del consultor y la generación de CSV.

## Migraciones y publicación

```powershell
dotnet tool restore
dotnet ef migrations has-pending-model-changes
dotnet ef migrations script --idempotent
dotnet publish -c Release
```

Las migraciones SQL Server y su snapshot están en `Data\Migrations`.
Para cambiar el esquema, modifica el modelo, genera `dotnet ef migrations add Nombre`
y revisa el SQL antes de aplicarlo. Respalda la base con SQL Server Management Studio
o `BACKUP DATABASE` antes de cualquier cambio. Como los PDF están en la base, el respaldo
incluye sus originales.

La publicación se genera en `bin\Release\net10.0\publish`. Se ejecuta con
`dotnet .\DocuSearch.dll` desde esa carpeta y requiere acceso Windows a la instancia.
Por defecto sigue siendo una aplicación **solo local**: `Demo:LocalOnly` limita el acceso
a loopback. Para publicarla, sustituye las credenciales de demostración por ASP.NET Core
Identity u OIDC, activa TLS (`Security:Https:Enabled`), pon `Demo:LocalOnly` en `false`
y no publiques la carpeta completa del proyecto como sitio estático.

Antes de exponerla, el arranque valida la configuración con `ProductionGuard`: con
`Demo:LocalOnly=false` exige TLS, `/enroll` apagado, reset y seed apagados, sin secretos TOTP
inline, sin `TrustServerCertificate=True` y con `AllowedHosts` real. La plantilla
`appsettings.Production.example.json` sirve de punto de partida. El endurecimiento aplicado y
lo que sigue pendiente están en [`PRODUCCION-CAMBIOS.md`](docs/operacion/PRODUCCION-CAMBIOS.md); la hoja de
ruta completa, en [`DE-DEMO-A-PRODUCCION.md`](docs/operacion/DE-DEMO-A-PRODUCCION.md).

## Cómo se construyó

El prototipo inicial se generó con IA a partir de los prompts históricos conservados en
el repositorio. Sobre esa referencia se reimplementó y verificó la aplicación .NET/Blazor
descrita aquí. Los commits que contaron con asistencia de GitHub Copilot declaran su
coautoría en el mensaje con la línea `Co-authored-by: Copilot <copilot@github.com>`.

## Licencia

Este proyecto se distribuye bajo la licencia **MIT**. El texto completo está en
[LICENSE](LICENSE). Las dependencias de terceros conservan sus propias licencias.
