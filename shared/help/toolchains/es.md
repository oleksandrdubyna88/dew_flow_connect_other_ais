<!-- en: afebf034404a -->
<!-- words: toolchain.yaml, toolchain, cadena de herramientas, compilar, build, pruebas, test, comprobaciones, dotnet, node, npm, validate_work, plan, error, clave, token, setup-token, conjunto de claves, límite, inicio de sesión, COAI_ROLE_CLAUDE_PERSON_SIGN_IN -->
# Toolchains: qué necesita coai antes de poder trabajar solo

## whatItIs

Cuando coai escribe código por sí mismo, necesita tres cosas: saber cómo compilar y probar su proyecto, un plan sin errores y una clave de Claude si una tarea usa Claude.

- Un **toolchain** es la lista de comandos que compilan y prueban su proyecto.
- `validate_work` es una herramienta que busca errores en un plan de trabajo.
- El **conjunto de claves** («key pool») es una lista de claves de Claude que solo usan las tareas de coai.

![file] Dibujo: un ejemplo de un archivo de toolchain.

Solo necesita esta página para las ejecuciones de un plan y las tareas de rol. Las revisiones, las consultas y el chat no usan nada de esto.

## why

Un modelo puede decir que su código funciona. coai no se fía: ejecuta la compilación y las pruebas de su proyecto. Y con claves propias, las tareas largas no usan el inicio de sesión con el que usted trabaja.

## setup

**El toolchain.** En un proyecto de .NET o de Node con npm normalmente no hay que hacer nada: coai encuentra los archivos del proyecto y conoce los comandos. Node necesita un `package.json` y un archivo de bloqueo de npm.

Para cualquier otro proyecto, escriba el archivo `.coai/toolchain.yaml` en la carpeta principal del proyecto y haga commit del archivo:

- `version` es siempre `1`.
- `projects` es una lista. Cada proyecto tiene su carpeta en `path` y su tipo en `adapter`: `dotnet`, `node`, `php`, `rust`, `python` o `java`.
- `build` y `test` son los dos comandos, escritos como una lista con una palabra en cada línea. Se ejecutan desde la carpeta principal, no desde `path`, y los signos como `&&` o `|` no funcionan.

Su IA puede escribir el archivo por usted. Cuando el archivo esté en un commit, este comando muestra lo que ejecutaría coai, sin ejecutarlo: `coai-mcp --validate-toolchain <top folder>`.

**Las claves de Claude.** Hacen falta cuando una tarea usa Claude.

`coai-mcp` es el servidor de coai. No está en el `PATH` de su terminal. Escriba su ruta completa: es el valor `command` de la entrada `coai` en los ajustes de su IA.

- Ejecute `claude setup-token` en un terminal e inicie sesión. El comando muestra una clave.
- Ejecute `coai-mcp --keys add --label work`, pegue la clave y pulse Enter. Al pegarla no se ve. `work` es un nombre que puede elegir usted.
- Haga lo mismo con otra cuenta, si la tiene. Las tareas usan las claves por turnos.

Sin ninguna clave, puede permitir que las tareas usen el mismo inicio de sesión que usted: ponga la variable de entorno `COAI_ROLE_CLAUDE_PERSON_SIGN_IN` en `1`. Esto solo funciona mientras no haya ninguna clave, ni siquiera una desactivada.

## usage

**Comprobar un plan.** Pídaselo a su IA: «Comprueba el plan de trabajo de la nueva página de pago con `validate_work` de coai». No cambia nada. Usted recibe cada error con el archivo en el que está, y la lista de las historias que necesitan su modelo más potente.

**Gestionar las claves.** Estos comandos se ejecutan en un terminal:

- `coai-mcp --keys list` muestra el ID y el nombre de cada clave, y si se puede usar. Nunca muestra una clave.
- `coai-mcp --keys disable --id <id>` impide que se use una clave, y `enable` lo permite de nuevo.
- `coai-mcp --keys remove --id <id>` la borra de este equipo. Para anularla en todas partes, revóquela también en su cuenta de Claude.

Cuando una clave llega a su límite, la tarea sigue con la siguiente, hasta tres veces.

## whatCanGoWrong

**Una tarea termina con `not-configured`.** coai no encontró ningún proyecto que pueda probar. Escriba `.coai/toolchain.yaml`.

**Una tarea termina con `toolchain-refused`.** El archivo tiene un error, o coai encontró un proyecto que no puede probar sin ese archivo: por ejemplo PHP, Python, Rust o Java, o Node con pnpm, yarn o bun, o sin archivo de bloqueo. El mensaje indica la carpeta. Escriba los comandos en `.coai/toolchain.yaml`.

**Una prueba falla solo en una tarea.** En las tareas, las pruebas se ejecutan sin internet. Una prueba que lo necesite falla.

**El plan es correcto en un equipo e incorrecto en otro.** Los límites, como el número de historias de una épica, pueden cambiarse en cada equipo. La respuesta indica los límites que se usaron.

**Una clave está `dead` (inservible).** Su texto apareció en la respuesta de un modelo o en un archivo modificado. No se puede volver a usar. Revóquela en su cuenta de Claude, quítela y añada una nueva.
