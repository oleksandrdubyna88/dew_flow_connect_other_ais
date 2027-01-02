<!-- en: 2d05c218c7bf -->
<!-- words: fallos, errores, bugs, pares, conservar, keep, descartar, drop, antes, después, comentario, código real, checkout, quién lo llama -->
# La página Review bugs

## whatItIs

En esta página lee los fallos que reunió Bugz, y decide cuáles conservar. Cada fila es un método con su código de antes y de después de la corrección.

## why

Estos pares los encontró un programa, y algunos son incorrectos o no sirven. Solo se puede enviar lo que usted conserve.

## setup

Pulse primero **Collect** (recopilar) en la sección **Bugz** de la barra lateral. Cuando haya al menos un par, pulse **Review bugs** (revisar los fallos).

## usage

![list] La lista de pares. Uno está conservado, otro está descartado y dos esperan una decisión

- Pulse una fila para abrirla. Ve dónde estaba el fallo, por qué lo es, qué corrección propusieron los revisores y el código.
- Marque las filas que haya leído y pulse **Keep selected** (conservar las seleccionadas) o **Drop selected** (descartar las seleccionadas).
- Si hay más de un proyecto o lenguaje, pulse una pestaña de la parte superior para ver solo uno.
- **Expand all** (abrir todas) y **Collapse all** (cerrar todas) abren y cierran todas las filas.

![pair] Un par abierto con el código de antes y de después, y el campo para un comentario

**Real code** (código real) muestra el código con sus nombres reales. Si no lo activa, ve lo que se enviaría: el mismo código con los nombres, los textos y los números sustituidos. El botón solo cambia la vista, nunca lo que se envía.

Para ver el código en su archivo:

- El botón que empieza por **Open at** (abrir en) abre el archivo tal como lo vieron los revisores.
- **Open CURRENT (may differ)** (abrir el actual, puede ser distinto) abre el archivo tal como está ahora. Su proyecto debe estar abierto en esta ventana.
- El botón que empieza por **Check out** abre en una ventana nueva el proyecto entero de aquel momento. Tarda más y necesita espacio en el disco. Para quitar esas copias, ejecute **ConnectOtherAIs: Review checkouts on this machine**.
- **Who calls this?** (¿quién llama a esto?) muestra los métodos que ahora usan este método, y los métodos que este usa.

**CoAI: choose** (elegir) pone el par en un chat, siempre con los nombres sustituidos. Allí elige usted el modelo y la pregunta.

**Your comment on this pair** (su comentario sobre este par) se guarda automáticamente mientras escribe, y se envía junto con el par. Es público y no se anonimiza, así que no escriba nombres ni contraseñas. Puede tener hasta 1000 caracteres.

## whatCanGoWrong

- **«Nothing has been collected yet.» (todavía no se ha recopilado nada).** Pulse **Collect** en la sección **Bugz**.
- **No se pudieron leer los pares.** El motivo está al lado. Cierre la página y ábrala de nuevo. Si eso no lo soluciona, actualice coai-mcp en **Settings**, **Setup**, **MCP server**.
- **Falta el botón Open at.** El commit, el archivo o el proyecto entero ya no está, o nunca se anotó. La fila dice por qué. Si aparece **Open CURRENT (may differ)**, pruébelo.
- **No se puede cambiar el comentario.** El par ya se envió. La línea debajo del comentario dice cuándo se envió. También avisa si el servidor no guardó su comentario.
