<!-- en: 20d5bc4cf0be -->
<!-- words: instalar, instalación, configurar, servidor, coai-mcp, binario, bloque de configuración, config block, mcpServers, registrar, claude.json, config.toml, actualizar, versión, desinstalar, quitar, reiniciar, código de salida -->
# Empiece aquí: instale el servidor MCP

## whatItIs

Las revisiones las hace `coai-mcp`, un pequeño programa que su asistente de IA inicia y con el que habla. Esta extensión es su pantalla. Mientras `coai-mcp` no esté instalado, no se revisa nada.

coai tiene dos mitades, y cada una tiene su propia versión: esta extensión y `coai-mcp`. La extensión la actualiza VS Code. `coai-mcp` se actualiza con un botón de esta extensión.

## why

Una revisión dura varios minutos, inicia las herramientas de otros proveedores y no debe terminar cuando usted cierra la ventana. Por eso funciona en un programa propio.

## setup

**Instalar.** Abra **Settings**, el engranaje de la parte superior de la barra lateral de ConnectOtherAIs, y después **Setup › MCP server**. Pulse **Install coai-mcp**. El comando **ConnectOtherAIs: Install the MCP server…** hace lo mismo; también está en el menú `⋯` de la barra lateral.

![menu] Dibujo: el menú ⋯ de la barra lateral de ConnectOtherAIs.

La primera vez, coai pregunta dónde guardar sus datos. La carpeta predeterminada es una buena respuesta. La descarga se compara con su suma de comprobación publicada. El archivo va al almacenamiento propio de la extensión, no a su `PATH`.

**Registrar.** coai registra `coai-mcp` por sí mismo en los clientes de IA que encuentra en este equipo. Lo hace una vez en cada ventana de VS Code, cuando usted abre por primera vez la barra lateral de coai o ejecuta un comando de coai, y de nuevo después de una instalación o una actualización.

- Claude Code: la entrada `coai` en `~/.claude.json`, para todos sus proyectos. coai añade además un hook (un paso que Claude Code ejecuta automáticamente), para que otros modelos puedan responder a una pregunta de Claude Code antes de que le llegue a usted. En Linux, WSL y macOS añade la franja de coai, una pequeña vista de estado dentro de Claude Code.
- Codex: la entrada `coai` en `~/.codex/config.toml`.
- En Antigravity y otros clientes no se escribe nada. Regístrelo allí a mano.

Las demás entradas de esos archivos quedan como están. Antes de cada cambio se hace una copia de cada archivo.

**Reinicie el cliente de IA.** Solo lee su lista de servidores cuando se inicia.

**Registrar a mano.** Una instalación deja un bloque de configuración en su portapapeles. **ConnectOtherAIs: Copy the MCP config block** lo copia de nuevo. Péguelo una vez en el archivo de configuración de su cliente. En el `.mcp.json` de un proyecto sirve tal cual. En `.vscode/mcp.json` la clave principal debe ser `servers`, no `mcpServers`.

## usage

**Setup › MCP server** dice qué versión está instalada y cuál está publicada. Si hay una más nueva, aparece el botón **Update coai-mcp** (actualizar coai-mcp). coai busca una versión nueva una vez cada media hora como máximo; **Check again** (comprobar de nuevo) la busca ahora. La primera vez que usa coai en una ventana, un aviso ofrece también **Install it** (instalarla) si hay una versión más nueva.

![server] Hay una versión más nueva publicada: el botón actualiza coai-mcp.

La tabla **MCP clients**, en la misma página, muestra dónde está registrado `coai`. Mira Claude Code para este equipo, Claude Code para este proyecto y VS Code para este proyecto. Claude Code puede guardar una entrada para un solo proyecto en dos sitios: en el `.mcp.json` del proyecto y en `projects`, dentro de `~/.claude.json`. Codex también queda registrado, pero no está en la tabla.

![clients] La tabla de los clientes. La primera fila avisa de una entrada para un solo proyecto dentro de `~/.claude.json`.

Después de una actualización, reinicie el cliente de IA. Hasta entonces usa la versión anterior.

**En un terminal.** El propio programa puede mostrar y deshacer el registro. En estos comandos, escriba la ruta completa del programa en lugar de `coai-mcp`. La ruta está en el bloque de configuración, después de `command`. Use un terminal normal, no uno dentro de Claude Code.

- `coai-mcp --setup-clients --dry-run` muestra qué cambiaría y no cambia nada.
- `coai-mcp --setup-clients --remove` quita las entradas de coai. La extensión las vuelve a poner la próxima vez que use coai en una ventana nueva. Para quitarlas del todo, desinstale primero la extensión.
- `coai-mcp --setup-clients --restore latest` devuelve las entradas a como estaban antes del último cambio. Una entrada que haya cambiado desde entonces no se toca.

Windows y WSL son dos lados de un mismo PC. Cada lado tiene su propio `coai-mcp`: instálelo en una ventana de cada lado que use.

## whatCanGoWrong

**El asistente no muestra las herramientas de coai.** Reinícielo. Si eso no lo soluciona, mire la tabla **MCP clients**. Una entrada para un proyecto tiene prioridad sobre la entrada para el equipo. Si contiene una ruta antigua, corríjala o bórrela, en `.mcp.json` o en `projects`, dentro de `~/.claude.json`.

**Un aviso dice que coai-mcp no pudo configurar un cliente de IA.** Indica el cliente y el motivo. Corríjalo, recargue la ventana y abra la barra lateral de coai: coai lo intenta de nuevo.

**La actualización dice que el archivo está en uso.** En Windows, un cliente de IA en marcha mantiene abierto `coai-mcp`. Cierre el cliente y pulse otra vez el botón.

**La instalación termina, pero no se copió ningún bloque de configuración.** No se pudo guardar la carpeta de datos. Ejecute **ConnectOtherAIs: Change where your data lives**, elija una carpeta y después copie el bloque.

**La página dice que no se pudo leer la versión publicada.** GitHub no respondió. Una versión ya instalada sigue funcionando. Si no hay ninguna instalada, el botón de instalar solo aparece cuando GitHub responda. Pulse **Check again** más tarde.

**La página dice que coai-mcp no pudo informar de sus revisores.** Entonces ninguna tarjeta de **Models** puede decir si su modelo funcionaría. Por lo general, una actualización lo arregla.

**No hay una versión para esta plataforma.** Las hay para Windows, Linux y macOS, cada una para `x64` y `arm64`. En cualquier otro sistema, la instalación se detiene y lo dice.
