<!-- en: cd1fc0bcff55 -->
<!-- words: registro, log, logs, archivo de registro, depurar, debug, traza, por qué falló, diagnóstico, línea de comandos de un revisor, COAI_LOG_LEVEL -->
# Los archivos de registro del servidor

## whatItIs

El servidor MCP anota lo que hace: un archivo de texto cada vez que se inicia. Los archivos muestran cada ronda paso a paso, y el motivo completo cuando un revisor falló.

![file] Dibujo: unas líneas de un archivo así. Los nombres y los números son inventados.

## why

Una ronda le dice su resultado en una frase. Cuando quiere saber por qué falló un revisor, o por qué una ronda tardó tanto, una frase no basta.

## setup

Nada. Los archivos están en la carpeta `logs` de la carpeta de datos, repartidos en una carpeta por día:

- `logs/2027-01-14/coai-mcp-09-42-07-4127.log`

El nombre lleva la hora de inicio y el número del proceso. Las horas del nombre y del archivo están en UTC. Si no eligió una carpeta de datos, es `%LOCALAPPDATA%\coai-mcp` en Windows y `~/.local/share/coai-mcp` en los demás sistemas. Si este lado tiene un nombre en la carpeta de datos, `logs` está dentro de la carpeta de ese lado.

Para registrar más o menos detalles, ponga `COAI_LOG_LEVEL` en la entrada `coai` de su cliente de IA y reinicie el cliente. Las palabras son `verbose`, `debug`, `information`, `warning` y `error`. Si no elige nada, se usa `information`. Con `error` no verá por qué falló un revisor: esa línea es un aviso (`warning`).

## usage

Abra el archivo más reciente en cualquier editor y busque `FAILED`. Encontrará estas líneas:

- **opening** (apertura): qué revisores se iniciaron, en qué carpeta y cuánto pueden tardar.
- **left out** (excluido): un revisor que está activado, pero al que no se pudo preguntar, y por qué.
- **started** (iniciado) y **answered** (respondió): para cada revisor, con el tiempo, el número de hallazgos, los tokens y el coste.
- **FAILED** (falló): con el motivo completo.
- El veredicto de la ronda con sus totales, y después una línea por cada hallazgo.

Con `debug`, el archivo muestra además qué programa inició coai para cada revisor, y con qué argumentos. Las tareas y las copias de seguridad escriben sus propios archivos en las mismas carpetas.

No tiene que leer un registro sin ayuda: dele a su IA la ruta del archivo y pregúntele qué salió mal.

## whatCanGoWrong

**La carpeta crece.** coai nunca elimina los registros antiguos. Puede borrar usted las carpetas de los días pasados.

**No hay ningún archivo de hoy.** Su cliente de IA no ha iniciado hoy el servidor, o este escribe en otra carpeta de datos. Mire en **Setup**, **MCP server**.

**Quiere enviar un registro a alguien.** Léalo antes. Contiene los nombres de sus carpetas y repositorios, y con `debug` contiene más.
