<!-- en: e8d08185a59f -->
# La página Review bugs: conservar, descartar y leer el código

## whatItIs

**Review bugs**, en la sección Bugz de la barra lateral, abre una página con cada par que ha hecho Collect: una fila por método, plegada, con su gravedad, su categoría, su título y su decisión hasta ahora — *undecided*, *kept* o *dropped*. La línea de arriba dice cuántos esperan todavía por usted. Abierta, una fila muestra dónde estaba el hallazgo y qué dijeron los revisores, el código Before y After, los botones que abren ese código y **Your comment on this pair**.

## why

Un par solo se envía si una persona lo conservó, y una persona solo puede conservar lo que ha leído. Doscientos pares mostrando cada uno dos esqueletos es una página que nadie recorre, así que lo primero que muestra la página es la LISTA, y el código cuando usted lo pide — y cada forma de llegar al archivo real dice de qué revisión se trata.

## setup

Nada que configurar. El botón está desactivado hasta que Collect haya hecho al menos un par. **Which project** y **Which language**, sobre la lista, la reducen a uno de cada.

## usage

**Marque filas y decídalas juntas.** **Keep selected** y **Drop selected** deciden cada fila marcada, **Clear selection** las desmarca todas, y la casilla de la cabecera marca todas las filas. **Expand all** y **Collapse all** abren y pliegan todas las filas; un clic en la línea de una fila abre esa.

**Real code** cambia el Before y el After de los esqueletos anonimizados a los métodos tal como son de verdad. Es solo una vista: lo que transmite un envío es el esqueleto, muestre esto lo que muestre.

**Tres caminos al código, y cada uno dice qué código es.** **Open at <sha>** abre el archivo tal como era en el commit que leyeron los revisores, en solo lectura, directamente desde git — incluso cuando ninguna rama alcanza ya ese commit, que tras un squash-merge es lo habitual. **Open CURRENT (may differ)** abre el archivo tal como está ahora en su árbol de trabajo, que es donde se haría un arreglo y puede no ser ya el código que leyeron los revisores. **Check out <sha> in a new window** extrae el repositorio entero en ese commit a una carpeta propia; es más lento, porque es una extracción real y la primera además trae los submódulos. **Who calls this?** pregunta al soporte del lenguaje quién llama al método y a qué llama él — en la copia de trabajo ACTUAL, cosa que el botón dice antes de que lo pulse, porque la fila trata del commit que leyeron los revisores.

**Your comment on this pair** viaja con él: se envía con el par al servidor del corpus, en público y sin anonimizar, exactamente como lo escribió, hasta mil caracteres. Una vez que el servidor tiene el par, el cuadro pasa a solo lectura y dice cuándo se envió.

## whatCanGoWrong

**Una página que no pudo leer los pares lo dice**, con el motivo del servidor, y *Nothing has been collected yet* significa otra cosa: pulse Collect. Las dos le mandan a sitios distintos, por eso nunca son la misma frase.

**Un comentario es público.** Es lo único de esta página que se envía tal como lo escribió en lugar de anonimizado, y la línea bajo cada cuadro de comentario lo dice. Un comentario que el servidor no guardó después de enviarse el par se nombra en la fila, con el motivo.

**Open at <sha>** no se ofrece cuando no se puede leer el commit o el archivo en él, y la fila dice por qué al lado, en lugar de ofrecer un botón que no abre nada.
