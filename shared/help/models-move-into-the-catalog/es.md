<!-- en: 5eb2464a5931 -->
# Sus modelos pasan a un solo catálogo: Models

## whatItIs

Esta versión traslada cada modelo que usted definió a un solo catálogo, dibujado como **Models**, la primera pestaña de Settings: sus revisores, los modelos de consultor y de consultor de preguntas (todos los que puede; vea más abajo) y sus modelos de chat guardados. La fila del consultor o de la pregunta nombra entonces un modelo de allí en lugar de repetir su entorno de ejecución, modelo, endpoint y ruta de la CLI, y cada modelo se marca en su tarjeta para aquello en lo que se usa. Una instalación migrada abre Settings en Models con cada antiguo revisor, consultor y modelo de chat en ella, y el traslado en sí no cambia ninguna ronda: coai-mcp ejecuta los mismos modelos que antes.

## why

Hasta ahora un mismo modelo podía estar definido tres veces —como revisor, como consultor y como fila del consultor de preguntas— y editar una copia dejaba atrás las demás. Una sola lista, con una casilla para cada uso, es el remedio.

## setup

No hay nada que configurar. Se ejecuta una vez al iniciarse la extensión: para sus propios ajustes y para los ajustes propios de este lado cuando **separate settings for each side** está activado. Una copia de cómo estaban se guarda en `coai.migratedFrom`, y `coai.catalogMigration` deja constancia de que los ajustes se trasladaron. Sus presets de modelos de chat se trasladan igual: cada uno pasa a ser un modelo propio con Chat marcado, y `coai.chatPresetsMoved` recuerda cuáles se trasladaron, así que un modelo de chat que quite de Models no vuelve.

## usage

Para deshacerlo, ejecute **ConnectOtherAIs: Restore settings from before the catalog** desde la paleta de comandos. Nombra los ajustes que va a cambiar, pregunta una vez y devuelve sus revisores, consultores y filas del consultor de preguntas exactamente como estaban. Los ajustes restaurados no se vuelven a trasladar por sí solos.

## whatCanGoWrong

Un consultor cuyo nombre no es un id de modelo válido (minúsculas, dígitos y guiones) se queda donde está, y un aviso dice cuál. Un traslado que llevaría la lista a más de 64 modelos no se hace en absoluto, y el aviso dice cuántos habría necesitado. Un ajuste de modelo en el propio `.vscode/settings.json` de un repositorio nunca se aplica ni se traslada: los modelos de una revisión se leen solo de sus propios ajustes.

Una versión anterior de esta extensión que guarde la lista de modelos pierde los campos adicionales de las filas nuevas; esta versión devuelve los que necesita la próxima vez que se inicie. **Volver a una versión anterior no es un camino de vuelta:** no sobrescribirá el archivo de ajustes que esta versión marcó para coai-mcp, así que lo que edite en ella nunca llega a coai-mcp — el camino de vuelta es esta misma versión otra vez. Los antiguos presets de chat se quedan donde estaban, así que una versión anterior todavía los lee, y **Restore settings from before the catalog** devuelve los ajustes antiguos. Restaurar reemplaza todo lo que haya cambiado en estos tres ajustes desde el traslado.
