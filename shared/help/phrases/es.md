<!-- en: 1d9ea8a3fb29 -->
# Phrases: las frases que deja de reescribir

## whatItIs

Una lista de frases que usted guarda, como botones en la sección **Phrases** del panel. Pulse una y pasa al portapapeles; la pega donde iba a escribirla, normalmente en el cuadro de Claude Code. La lista se edita en una pestaña propia: **ConnectOtherAIs: Edit phrases**.

## why

Algunas instrucciones se escriben varias veces al día — *haz un pull request, acéptalo, despliega, comprueba que funciona*. Volver a escribirlas no es trabajo, es fricción, y una frase reescrita de memoria es una frase que va cambiando.

**Copia en lugar de escribir en el cuadro por usted, y eso fue una decisión, no un atajo.** Claude Code no tiene ninguna orden que acepte texto arbitrario: la que sí acepta un prompt solo rellena una conversación NUEVA, nunca aquella en la que usted está. Quedaba una pulsación sintética a través de la API de Windows — solo Windows, cerca de un segundo, y nunca medida en ese sentido. Un `Ctrl+V` es mejor precio que un mecanismo que puede fallar en silencio en la máquina de otra persona.

## setup

Abra **Edit phrases** desde la sección *Phrases* del panel o desde la paleta de comandos. Pulse **Add a phrase**, dele un nombre para el botón y escriba la frase en el cuadro grande. Todo se guarda un instante después de que deje de escribir.

El nombre es solo una etiqueta; al portapapeles va la frase misma. Deje el nombre vacío y el botón llevará la primera línea de la propia frase.

**Una instalación nueva empieza con siete frases de ejemplo** — las que una persona escribe con más frecuencia en Claude Code. Edítelas, elimínelas o añada las suyas; en cuanto guarde una lista, es suya, y una lista que vació se queda vacía.

## usage

La sección **Phrases** muestra un botón por frase. Púlselo, pegue, siga trabajando. La lista es solo suya: nunca se envía a `coai-mcp` ni se refleja en un Team server, y es la misma lista en ambos lados con *This side* activado — una frase que usted escribió no es una propiedad de la máquina donde la escribió.

Una frase se guarda exactamente como la escribió, espacios y saltos de línea incluidos: un fragmento indentado se pega indentado y un salto de línea final se queda donde usted lo puso.

## whatCanGoWrong

**Una frase sin texto se descarta.** El nombre es la etiqueta y el texto es la cosa, así que una fila sin nada dentro no es una frase. Una fila que usted escribió mal en `settings.json` se descarta por sí sola y el resto de la lista sigue funcionando: perder todas las frases por una equivocada sería el fallo peor.

**Un guardado que no llega lo dice, y dice por qué.** La pestaña conserva lo que usted escribió y muestra el motivo del rechazo con las palabras de quien lo rechazó, en vez de redibujar la lista sin sus palabras. El motivo más frecuente es una ventana que no se ha puesto al día con una actualización: VS Code sigue conociendo solo los ajustes que registró al abrirse la ventana, así que una frase no se puede guardar hasta que la recargue — y la línea dice justo eso, con el botón que lo hace.

**Nada se pulsa por usted.** La frase llega al portapapeles y se detiene ahí; pegarla, y enviarla, siguen siendo suyas.
