<!-- en: 741327e175f7 -->
<!-- words: terminal, línea de comandos, consola, coai-mcp, código de salida, exit code, estado de salida, 64, 65, 69, 70, 74, 75, 78, script, JSON, versión, funciones, ayuda, binario, programa, ruta -->
# coai-mcp en un terminal y sus códigos de salida

## whatItIs

`coai-mcp` es el programa que hay detrás de todo en coai. Si se inicia sin argumentos, es el servidor MCP de su cliente de IA; si se inicia con un argumento, hace una sola cosa, muestra la respuesta y termina.

![terminal] Dibujo: dos preguntas al programa en un terminal, y el código de salida de una tercera.

## why

La mayoría de las personas nunca necesita esto. Ayuda cuando algo no funciona y usted o su IA quieren preguntar directamente al programa, o cuando un script necesita un número de coai.

## setup

Para encontrar la ruta del programa, abra **⋯** en la barra de título de la barra lateral de coai y pulse **Copy the MCP config block** (copiar el bloque de configuración MCP). La ruta está en ese bloque, después de `command`.

Si usted eligió una carpeta de datos, el bloque tiene también `COAI_DATA_DIR` y, si el lado tiene nombre, `COAI_DATA_SIDE`. Defina primero las dos variables en el terminal. Si no, el programa lee la carpeta predeterminada.

## usage

**Estos argumentos puede usarlos cuando quiera.** No llaman a ningún modelo y no cambian ni sus ajustes ni su historial:

- `--version` muestra la versión.
- `--help` muestra la ayuda incorporada con los argumentos.
- `--features` muestra lo que sabe hacer esta versión.
- `--providers` muestra qué modelos están activados y cuáles de ellos pueden funcionar.
- `--consultants` muestra quién da consejos y si se encontró su programa.
- `--log --paged` muestra las rondas de revisión más recientes.
- `--findings --session <id> --stage <stage> --number <n>` muestra los hallazgos de una ronda.
- `--round-counts` muestra cuántas rondas hubo en las últimas 5 horas, 24 horas y 7 días.
- `--gates-json` muestra los controles de diseño y de arquitectura: los que esperan una elección y los últimos terminados.
- `--roles` muestra los modelos de cada rol.
- `--prompts-json` muestra todos los prompts.
- `--backup-status` muestra el estado de la copia de seguridad.
- `--trees` muestra las copias del código para revisión.
- `--validate-work <folder>` comprueba los archivos de un plan de trabajo.
- `--validate-toolchain <repository>` muestra las comprobaciones que ejecutaría una tarea de coder (la que escribe código).
- `--setup-clients --dry-run` muestra lo que escribiría en sus clientes de IA.
- `--migrate-v2` muestra lo que haría una migración de la carpeta de datos.

**Estos cambian algo o cuestan dinero.** Úselos solo cuando de verdad lo quiera:

- `--backup` hace una copia de seguridad, y `--backup-restore --from <backup> --to <empty folder>` restaura una.
- `--setup-clients` sin `--dry-run` escribe la entrada `coai` en sus clientes de IA.
- `--migrate-v2 --apply` hace la migración.
- `--check-consultant --caller <claude, codex, gemini or other>` hace una pregunta a un modelo real.

Casi todas las respuestas son JSON, así que un script puede leerlas. Las explicaciones van a la salida de errores.

## whatCanGoWrong

Cuando el programa termina, da un número: el código de salida. **0** significa que funcionó. Los demás son:

- **1**: la comprobación se hizo, y la respuesta es no. Por ejemplo, un plan de trabajo tiene errores.
- **64**: esta versión no conoce el argumento. Compruebe cómo está escrito y después actualice el servidor MCP.
- **65**: el argumento es conocido, pero su valor es incorrecto.
- **66** y **73**: no se pudo leer un archivo de entrada, o no se pudo escribir un resultado o una copia de seguridad.
- **69**: lo que pidió no existe o no es accesible: esa ronda no existe, no se encontró el programa o no hay conexión.
- **70**: un error dentro del programa, o una respuesta de un modelo que no se puede usar.
- **74**: no se pudo leer o escribir un archivo, una carpeta o la base de datos. A menudo es la carpeta de datos la que falta.
- **75**: alguien más lo está usando, o se alcanzó un límite. Inténtelo más tarde.
- **76**: la conexión se cortó en medio de una respuesta.
- **77**: se rechazó una clave o un inicio de sesión.
- **78**: algo no está configurado todavía, como la carpeta de las copias de seguridad.

**«command not found» (comando no encontrado).** El programa no está en la ruta de búsqueda del terminal. Use su ruta completa.

**El terminal parece bloqueado.** Inició el programa sin argumentos, así que está esperando a un cliente de IA. Pulse `Ctrl+C`.
