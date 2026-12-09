"""Regenera la narración de la presentación con Microsoft Edge TTS.

Uso:  pip install edge-tts mutagen
      python tts.py            # todas las escenas
      python tts.py 03 09      # solo esas escenas
Al terminar imprime la duración de cada audio en ms para copiarla en data-duration.

Los textos se escriben con la ortografía normal. Antes de sintetizar, PRONUNCIACION
cambia los términos en inglés por una grafía que la voz en español lee bien
("Purview" -> "Pérviu"). Si una palabra suena mal, añádela allí, no en el guion.
"""
import asyncio
import pathlib
import re
import sys

import edge_tts

VOICE = "es-CR-MariaNeural"
RATE = "-4%"
OUT = pathlib.Path(__file__).parent / "assets" / "audio"

# Términos en inglés -> grafía para la voz en español. Se aplican de más largo a más corto.
PRONUNCIACION = {
    "Microsoft 365": "Máicrosoft tres seis cinco",
    "Microsoft": "Máicrosoft",
    "Foundry": "Fáundri",
    "Purview": "Pérviu",
    "Entra ID": "Entra ai di",
    "Azure OpenAI": "Ásur Oupen ei ai",
    "Azure AI Search": "Ásur ei ai Serch",
    "AI Search": "ei ai Serch",
    "Azure": "Ásur",
    "OpenCode": "Oupen coud",
    "DeepSeek": "Dipsik",
    "Pinecone": "Páincoun",
    "Langfuse": "Langfiús",
    "text embedding": "tekst embéding",
    "embeddings": "embédings",
    "LangChain": "Lang chéin",
    "LangGraph": "Lang graf",
    "Agent Framework": "Éiyent Fréimwork",
    "Document Intelligence": "Dókiument Intélijens",
    "Data Zone": "Déita Zóun",
    "Blazor": "Bléisor",
    "SQL Server": "ese cu ele Sérver",
    "eDiscovery": "i Discóveri",
    "DSPM": "de ese pe eme",
    "SharePoint": "Shérpoint",
    "Office": "Ófis",
    "Cohere": "Coujír",
    "prerelease": "pri rilís",
    "workers": "uórkers",
    "Python": "Páiton",
    "punto NET": "punto net",
    "GPT": "ge pe te",
    "TOTP": "te o te pe",
    "API": "a pe i",
    "OCR": "o ce erre",
    "DLP": "de ele pe",
    "P1": "pe uno",
    "AG-01": "a ge cero uno",
    "AG-02": "a ge cero dos",
    "AG-05": "a ge cero cinco",
    "VECTOR": "véctor",
}
_PATRON = re.compile(
    r"(?<![\w-])(" + "|".join(re.escape(k) for k in sorted(PRONUNCIACION, key=len, reverse=True)) + r")(?![\w-])"
)


def hablado(texto: str) -> str:
    return _PATRON.sub(lambda m: PRONUNCIACION[m.group(1)], texto)


SCENES = {
    "00-inicio": "Bienvenidos. DocuSearch es el buscador inteligente de documentos de la organización: permite hacer preguntas en lenguaje natural y responde citando los documentos de origen, respetando los permisos de cada persona. En este recorrido verás una propuesta concreta: llevar todo su motor de inteligencia artificial a Microsoft Foundry, sin reescribir la aplicación, y poner cada pregunta y cada respuesta bajo la gobernanza de datos de la organización, con Purview y Entra ID. Veremos qué pasa hoy con los datos, qué piezas aporta Microsoft, qué se reemplaza y qué se queda, y el plan para llegar. Empezamos.",
    "01-hoy": "Empecemos por la situación actual. Cuando alguien hace una pregunta, DocuSearch busca los fragmentos de documentos que esa persona puede ver y se los pasa a un modelo de lenguaje, que redacta la respuesta. El problema es dónde ocurre eso: hoy, el texto sale de la red corporativa hacia tres proveedores externos, sin un contrato de tratamiento de datos común. Primero, la generación: la pregunta y los fragmentos autorizados viajan a DeepSeek, a través de OpenCode. Segundo, los embeddings: el texto de cada página, y cada pregunta, va a Pinecone para convertirse en vectores, la representación numérica que permite buscar por significado y no solo por palabras. Tercero, si se usa el índice de Pinecone, también salen esos vectores y sus metadatos. Cuarto, con Langfuse activo, salen los datos de cada llamada, como tiempos y consumo. Lo demás, la reordenación de resultados, la lectura de PDF, la identidad y la bitácora, ya funciona dentro de la red.",
    "02-piezas": "Antes de seguir, conozcamos las piezas de Microsoft que aparecen en la propuesta. Entra ID es el directorio de identidades de la organización: el mismo usuario de Microsoft 365, con inicio de sesión único y doble factor. Microsoft Foundry es la plataforma de Azure para desplegar modelos de inteligencia artificial bajo el contrato de Microsoft; dentro de ella están los modelos de Azure OpenAI y de otros fabricantes. Purview es la herramienta de gobernanza de datos: audita, clasifica, etiqueta, conserva y evita fugas de información. Document Intelligence lee documentos escaneados y extrae su texto, lo que se conoce como OCR. Agent Framework es la librería de Microsoft para coordinar agentes de inteligencia artificial en punto NET, el mismo lenguaje de DocuSearch. Y Azure AI Search es un buscador gestionado, una alternativa opcional para el índice de vectores.",
    "03-clave": "Ahora, la idea más importante de toda la propuesta. Quien aporta la gobernanza es Purview. Pero Purview solo puede aplicar sus políticas si sabe quién hizo cada pregunta, y eso solo ocurre cuando la llamada al modelo lleva la identidad del usuario, en forma de un token de Entra ID. Sigamos la cadena. Una persona entra en DocuSearch. Entra ID la reconoce, con el inicio de sesión corporativo y el doble factor, y le entrega un token. DocuSearch llama al modelo en Foundry con ese token, y no con una clave compartida. Y así Purview sabe quién preguntó, y aplica las políticas de esa persona. Por eso el primer paso no es cambiar de modelo, sino de inicio de sesión.",
    "04-reemplazos": "Esta es la tabla completa: a la izquierda, lo que hay hoy; a la derecha, lo que lo reemplaza en Microsoft. El inicio de sesión propio, con códigos TOTP, pasa a Entra ID. El modelo que redacta las respuestas con citas, DeepSeek a través de OpenCode, pasa a GPT cinco punto cuatro mini en Foundry; e incluso se puede empezar con el mismo DeepSeek, que Azure también ofrece. Para resúmenes y análisis de varios documentos, un modelo mayor, solo cuando hace falta. La coordinación de agentes, hoy en LangChain y LangGraph, pasa a Agent Framework. Los embeddings de Pinecone pasan a text embedding tres, en Foundry, lo que obliga a reindexar. El índice de vectores sale de Pinecone y se queda en SQL Server, con su tipo VECTOR. La reordenación sigue siendo local, con Cohere como opción. Los escaneados, que hoy no se leen, pasan a Document Intelligence. Y Langfuse, a las trazas de Foundry. Todo se despliega en la zona de datos de Europa, y casi todo está disponible de forma general.",
    "05-privacidad": "¿Y qué pasa con los datos una vez dentro de Foundry? Hay tres condiciones que conviene entender. La primera: las preguntas, las respuestas y los embeddings no se usan para entrenar modelos, ni de Microsoft ni de terceros. La segunda: con un despliegue Data Zone Europa, los datos se procesan solo en países de la Unión Europea, y cuando se guardan, quedan en la geografía elegida; es decir, no viajan a otro continente. La tercera es una decisión pendiente: Microsoft conserva temporalmente algunos datos para vigilar abusos, como intentos de generar contenido dañino. Hasta ahora se podía pedir una exención, pero dejará de estar disponible para los modelos publicados desde el primero de noviembre de 2026, y Microsoft no indica cuántos días se guardan.",
    "06-identidad": "Veamos esa diferencia en la práctica. Con una clave de API compartida, como hoy, todas las llamadas parecen venir de la aplicación, no de una persona. Purview solo puede ver las interacciones: las registra en la auditoría y en el explorador de actividad, pero no sabe quién preguntó. En cambio, con el token de Entra ID del usuario, cada llamada lleva su identidad. Entonces Purview puede además aplicar sus políticas: plazos de retención, etiquetas de confidencialidad, prevención de pérdida de datos, que bloquea preguntas con información sensible, y señales de riesgo interno, persona por persona.",
    "07-purview": "Purview no parte de cero, porque DocuSearch ya tiene controles propios. En cada fila, a la izquierda, lo que aporta Purview, y a la derecha, lo que ya existe. DSPM para IA da un inventario de aplicaciones y agentes, frente al panel de consumo actual. La auditoría pasa a un registro central, junto al resto de la organización. eDiscovery permite buscar interacciones para casos legales. La retención aplica plazos comunes de conservación y borrado. Las etiquetas de confidencialidad se comparten con Office y SharePoint. Y aporta dos cosas que hoy no existen: la clasificación, que detecta datos sensibles como documentos de identidad o cuentas bancarias, y la prevención de pérdida de datos, que bloquea las preguntas que los contienen. Por último, el riesgo interno complementa las alertas del auditor AG-05.",
    "08-se-queda": "Ahora, lo que no cambia. La aplicación Blazor, la base de datos SQL Server, los permisos por rol, departamento y confidencialidad, y el verificador de citas AG-02 se mantienen. Esto es importante: la seguridad por documento sigue en la aplicación, no en Microsoft. Sigamos una pregunta. Primero, la persona pregunta. Segundo, el filtro del RAG elige solo los fragmentos que esa persona puede ver, antes de enviar nada al modelo. Tercero, el modelo en Foundry redacta la respuesta solo con lo autorizado. Y cuarto, AG-02 revalida las citas y los permisos al final. Purview no sustituye este control, y esa revalidación final cubre además el retraso de Azure AI Search al revocar un permiso.",
    "09-fases": "El plan tiene seis fases. Cada una es un cambio independiente, deja la aplicación funcionando y tiene una puerta de salida: una condición que hay que cumplir antes de pasar a la siguiente. Fase cero: las decisiones previas, la zona de datos y las licencias. Fase uno: identidad con Entra ID, que abre la puerta a todo lo demás. Fase dos: modelos y embeddings en Foundry, que solo se aprueba si la evaluación del RAG da resultados iguales o mejores que hoy. Fase tres: gobernanza con Purview, activando auditoría, retención y etiquetas. Fase cuatro, en paralelo con la tres: OCR de los documentos escaneados. Y fase cinco: la coordinación de agentes en punto NET, que solo se hace cuando Agent Framework sea estable.",
    "10-costes": "¿Cuánto cuesta? Los importes todavía no se han calculado, porque dependen del volumen de preguntas y de las licencias que ya tenga la organización. Pero los factores están claros. Los modelos se pagan por token, es decir, por cada trozo de texto de entrada y de salida; y la zona de datos europea suele costar algo más que el despliegue global. Los embeddings también se pagan por token, y la reindexación inicial es un coste único. Document Intelligence cobra por página, solo para los PDF sin texto. Purview factura por uso las políticas de IA. Y Entra ID viene con Microsoft 365, aunque el acceso condicional requiere el plan P1. A cambio, se ahorran las suscripciones de Pinecone y Langfuse. La aplicación ya mide los tokens por modelo, así que la estimación se puede hacer con datos reales.",
    "11-riesgos": "Toda migración tiene riesgos, y cada uno tiene su mitigación. Uno: cambiar de embeddings obliga a reindexar todo, y el RAG no responde bien hasta terminar; se hace fuera de horario, con las herramientas que ya existen. Dos: otro modelo puede responder distinto o cambiar el formato de las citas; se compara con la evaluación del RAG antes y después, y AG-02 bloquea las citas inválidas. Tres: Agent Framework está en prerelease y puede cambiar; se mantienen los workers de Python hasta su versión estable. Cuatro: las etiquetas dentro de AI Search están en vista previa; se sigue con el filtrado de permisos propio. Cinco: la vigilancia de abusos implica una copia temporal de los datos; hay que valorarla con el responsable de protección de datos. Y seis: depender de un solo proveedor; se mantiene la capa de perfiles de modelo, para poder cambiar.",
    "12-decisiones": "Antes de empezar, la organización debe responder cinco preguntas, que cierran la fase cero. Una: qué zona de datos exige, porque decide el despliegue y los modelos disponibles. Dos: si ya tiene Microsoft 365 con Entra ID y Purview; si no, el coste de la gobernanza cambia mucho. Tres: si los documentos seguirán en SQL Server o pasarán a SharePoint, donde AI Search puede heredar sus permisos. Cuatro: si acepta que Microsoft guarde temporalmente preguntas y respuestas para vigilar abusos. Y cinco: qué volumen mensual de preguntas y páginas hay que presupuestar.",
    "13-cierre": "En resumen, la recomendación sigue este orden. Primero, identidad, con Entra ID. Después, modelos, en Foundry con la zona de datos europea. Luego, gobernanza, con Purview. Después, datos y RAG, con vectores en SQL Server y OCR. Y por último, la coordinación de agentes, con Agent Framework. El resultado es el mismo DocuSearch, con los datos bajo contrato de Microsoft y gobernados por Purview. El siguiente paso es responder las preguntas abiertas y arrancar la fase cero. Gracias.",
}


async def main(only):
    OUT.mkdir(parents=True, exist_ok=True)
    for slug, text in SCENES.items():
        if only and slug[:2] not in only:
            continue
        await edge_tts.Communicate(hablado(text), VOICE, rate=RATE).save(str(OUT / f"{slug}.mp3"))
    try:
        from mutagen.mp3 import MP3
        for slug in SCENES:
            path = OUT / f"{slug}.mp3"
            if path.exists():
                print(slug, round(MP3(path).info.length * 1000) + 900)
    except ImportError:
        print("Instala mutagen para ver las duraciones.")


if __name__ == "__main__":
    if "--ver" in sys.argv:
        for slug, text in SCENES.items():
            print(slug, "->", hablado(text), "\n")
    else:
        asyncio.run(main(set(sys.argv[1:])))
