<!-- en: cec774f49726 -->
# Bajo el capó: el registro de auditoría

## whatItIs

Un fichero de log por arranque del servidor, en `logs/<día>/` dentro de la misma carpeta donde el servidor guarda todo lo demás — vea *Dónde viven sus datos*. Contiene el reparto de cada ronda, el arranque y la respuesta de cada revisor con tokens y dinero, cada negativa como aviso con su motivo, y cada hallazgo con su procedencia.

## why

El resumen de una ronda es deliberadamente una frase, y una frase no responde a «por qué falló ese revisor». Esa pregunta surgió dos veces en una puerta real, y las dos veces no había nada que responder.

## setup

Nada que configurar. Los niveles vienen de la configuración y no de los puntos de llamada, y cada arranque escribe un fichero nuevo — no uno por día, porque casi siempre se pregunta qué hizo AQUELLA ejecución.

## usage

En nivel debug se escribe la línea de comandos exacta de cada revisor: esa es la diferencia entre «saber que se preguntó al proveedor» y «pegar el comando en una terminal y ver la misma negativa».

## whatCanGoWrong

El log es el único sitio donde algunas cosas quedan registradas. No rota ni se recorta: un año de trabajo denso es una carpeta de ficheros pequeños — no es un problema, pero limpiarla le toca a usted.
