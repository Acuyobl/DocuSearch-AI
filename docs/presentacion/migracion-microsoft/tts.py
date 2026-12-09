"""Regenera la narración de la presentación con Microsoft Edge TTS.

Uso:  pip install edge-tts mutagen
      python tts.py            # todas las escenas
      python tts.py 03 09      # solo esas escenas
Al terminar imprime la duración de cada audio en ms para copiarla en data-duration.
"""
import asyncio
import pathlib
import sys

import edge_tts

VOICE = "es-CR-MariaNeural"
OUT = pathlib.Path(__file__).parent / "assets" / "audio"

SCENES = {
    "00-inicio": "DocuSearch con Microsoft. En este recorrido verás cómo llevar todo el motor de inteligencia artificial de DocuSearch a Microsoft Foundry, sin reescribir la aplicación, y cómo ganar gobernanza de datos con Purview y Entra ID. Empezamos.",
    "01-hoy": "Hoy, el texto de los documentos sale de la red corporativa hacia tres proveedores externos, sin un contrato de tratamiento de datos común. La pregunta y los fragmentos autorizados viajan a DeepSeek, a través de OpenCode. El texto de cada página, y cada pregunta, va a Pinecone para calcular los embeddings. Si se usa el índice de Pinecone, también salen los vectores y sus metadatos. Y con Langfuse activo, salen los metadatos de cada llamada. El resto, la reordenación, la lectura de PDF, la identidad y la gobernanza, ya se queda dentro.",
    "02-clave": "La pieza que aporta la gobernanza es Microsoft Purview. Pero Purview solo aplica sus políticas cuando la llamada al modelo lleva la identidad del usuario, con un token de Entra ID. Por eso el primer paso no es cambiar de modelo, sino de inicio de sesión. Primero Entra ID, después Foundry, y entonces Purview puede gobernar cada pregunta y cada respuesta.",
    "03-equivalencias": "Cada componente externo tiene un sustituto de Microsoft. Entra ID reemplaza el inicio de sesión propio. Azure OpenAI en Foundry reemplaza a OpenCode y DeepSeek. Microsoft Agent Framework, a LangChain y LangGraph. Los embeddings pasan a Foundry, y los vectores se quedan en SQL Server. Document Intelligence añade el OCR que hoy falta. Casi todo está disponible de forma general; solo la orquestación en punto NET y las etiquetas de Purview dentro de AI Search siguen en vista previa.",
    "04-modelos": "Para DocuSearch conviene un modelo pequeño y barato para las respuestas con citas, y uno mayor solo para resúmenes y análisis de varios documentos. Todas las opciones propuestas se pueden desplegar con Data Zone en Europa: los datos se procesan solo dentro de esa zona. Incluso DeepSeek V4 Flash se vende en Foundry, así que el cambio puede empezar con el mismo modelo de hoy. Ojo: Phi-4 y Llama 3.3 solo existen con despliegue global, y no sirven si se exige residencia.",
    "05-privacidad": "¿Qué pasa con los datos dentro de Foundry? Las preguntas, las respuestas y los embeddings no se usan para entrenar modelos. Con Data Zone Europa, los datos se procesan solo en países de la Unión Europea, y en reposo quedan en esa geografía. Y un punto que hay que decidir: Microsoft conserva datos para vigilar abusos, y la exención dejará de estar disponible para los modelos publicados desde el primero de noviembre de 2026.",
    "06-identidad": "Esta es la diferencia clave. Con una clave de API compartida, como hoy, Purview solo ve las interacciones, en la auditoría y en el explorador de actividad. Con el token de Entra ID del usuario, Purview puede además aplicar sus políticas: retención, etiquetas, prevención de pérdida de datos y señales de riesgo, persona por persona.",
    "07-purview": "Purview no parte de cero. DocuSearch ya tiene bitácora, panel de consumo, rutinas de limpieza y niveles de confidencialidad. Purview los lleva al nivel de toda la organización: inventario de IA, auditoría central, eDiscovery, retención y etiquetas comunes con Office y SharePoint. Y aporta lo que hoy no existe: detectar datos sensibles, como documentos de identidad o cuentas bancarias, y bloquear las preguntas que los contengan.",
    "08-se-queda": "Hay cosas que no cambian: la aplicación Blazor, SQL Server, los permisos por rol, departamento y confidencialidad, y el verificador de citas AG-02. La seguridad por documento sigue en la aplicación. El RAG filtra antes de enviar nada al modelo, y AG-02 revalida las citas al final. Purview no sustituye ese control. Y esa revalidación cubre también el retraso de Azure AI Search al revocar un permiso.",
    "09-fases": "El plan tiene seis fases, y cada una deja la aplicación funcionando. Fase cero: decisiones de zona y licencias. Fase uno: identidad con Entra ID, la puerta para todo lo demás. Fase dos: modelos y embeddings en Foundry, solo si la evaluación del RAG es igual o mejor que hoy. Fases tres y cuatro, en paralelo: gobernanza con Purview y OCR de los documentos escaneados. Y fase cinco: la orquestación en punto NET, cuando Agent Framework sea estable.",
    "10-costes": "Los importes aún no se han calculado, porque dependen del volumen de preguntas y de las licencias que ya tenga la organización. Los factores son claros: los tokens de los modelos y de los embeddings, las páginas analizadas con OCR, la facturación por uso de Purview y, si hace falta, Entra ID P1 para el acceso condicional. A cambio, se ahorran las suscripciones de Pinecone y Langfuse. La aplicación ya mide los tokens por modelo para estimarlo.",
    "11-riesgos": "Toda migración tiene riesgos, y cada uno tiene su mitigación. Cambiar de embeddings obliga a reindexar: se hace fuera de horario, con las herramientas que ya existen. Otro modelo puede responder distinto: se compara con la evaluación del RAG, y AG-02 bloquea las citas inválidas. Lo que está en vista previa no entra en producción. Y para no depender de un solo proveedor, se mantiene la abstracción de perfiles de modelo.",
    "12-decisiones": "Antes de empezar, la organización debe responder cinco preguntas. Qué zona de datos exige. Si ya tiene Microsoft 365 con Entra ID y Purview. Si los documentos seguirán en SQL Server o pasarán a SharePoint. Si acepta que Microsoft guarde temporalmente preguntas y respuestas para vigilar abusos. Y qué volumen mensual hay que presupuestar.",
    "13-cierre": "En resumen: identidad, modelos, gobernanza, datos y orquestación, en ese orden. El mismo DocuSearch, con los datos bajo contrato de Microsoft y gobernados por Purview. El siguiente paso es responder las preguntas abiertas y arrancar la fase cero.",
}


async def main(only):
    OUT.mkdir(parents=True, exist_ok=True)
    for slug, text in SCENES.items():
        if only and slug[:2] not in only:
            continue
        await edge_tts.Communicate(text, VOICE).save(str(OUT / f"{slug}.mp3"))
    try:
        from mutagen.mp3 import MP3
        for slug in SCENES:
            path = OUT / f"{slug}.mp3"
            if path.exists():
                print(slug, round(MP3(path).info.length * 1000) + 900)
    except ImportError:
        print("Instala mutagen para ver las duraciones.")


asyncio.run(main(set(sys.argv[1:])))
