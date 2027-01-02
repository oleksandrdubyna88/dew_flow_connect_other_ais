<!-- en: cae4b6381e60 -->
<!-- words: fallos, errores, bugs, colección, corpus, recopilar, collect, enviar, pares, antes y después, modelo, servidor de recogida, ingest server, clave de contribuidor, anonimizado -->
# Bugz: reúna los fallos que encontraron las revisiones

## whatItIs

Bugz crea una colección de fallos reales a partir de sus revisiones. Toma los hallazgos importantes de las revisiones de código que su IA aceptó. Deben tratar de fiabilidad, rendimiento o seguridad. Para cada uno busca el código de antes y de después de la corrección, y guarda los dos como un par.

Usted decide qué pares son buenos. Solo entonces puede enviarlos a un servidor que los reúne para su equipo.

## why

Un fallo junto con su corrección es un buen ejemplo. Puede aprender de él, probar un modelo con él o entrenar uno. Sus revisiones ya encontraron fallos así, de modo que nadie tiene que escribir los ejemplos a mano.

## setup

La recopilación no empieza sin un modelo que funcione en este PC. Por ahora solo se anota su nombre junto a la recopilación. El modelo todavía no lee nada.

- Abra **Settings**, después **Models**, y marque **Bugz ranking** (ordenar los hallazgos de Bugz) en la tarjeta de un modelo local.
- Abra la sección **Bugz** de la barra lateral. El modelo está en **Ranking model** (modelo que ordena). Si su programa local tiene más de un modelo, puede elegir otro.

Enviar es un segundo paso, y puede prescindir de él. Necesita la dirección de un servidor y una clave:

- Pulse **Set the ingest server…** (definir el servidor de recogida) y escriba la dirección. Hágalo antes de introducir la clave. La dirección debe empezar por `https://`. Después el botón la muestra.
- Pulse **Set the contributor key…** (definir la clave de contribuidor) y escriba la clave que le dio el administrador del servidor. En la paleta de comandos se llama **ConnectOtherAIs: Set the bugs contributor key**.

La clave se guarda en el almacén de secretos de VS Code en este PC, no en los ajustes.

![section] La sección Bugz después de una recopilación. Hay seis pares conservados que esperan a ser enviados

## usage

- Pulse **Collect** (recopilar). El botón muestra cómo va. Cada vez se toman hasta 200 hallazgos. Cada par se guarda en cuanto está listo.
- Pulse **Review bugs** (revisar los fallos). Lea los pares, y conserve o descarte cada uno. La página tiene su propio artículo.
- Pulse **Send** (enviar). El botón dice cuántos pares esperan. Solo se envían los pares que usted conservó, hasta 200 de una vez.

En un par que se envía, el código está anonimizado: se sustituyen los nombres, los textos y los números. En la página **Review bugs** puede escribir un comentario sobre un par. El comentario no se anonimiza. Se envía tal como lo escribió, y otros pueden leerlo.

Después de nuevas revisiones, pulse **Collect again** (recopilar de nuevo). Solo toma lo que no se había mirado antes.

**Who holds a key** (quién tiene una clave) es para el administrador del servidor. Tiene su propio artículo.

## whatCanGoWrong

- **No se puede elegir ningún modelo.** Ningún modelo está marcado para **Bugz ranking**. Solo se puede marcar un modelo que funcione en este PC.
- **Se omiten muchos hallazgos.** Es normal. Solo se leen C#, TypeScript y JavaScript. A menudo no se encuentra la corrección, o el hallazgo no trata de un solo método.
- **La última recopilación se interrumpió.** Se cerró la ventana o el PC entró en suspensión. Pulse **Collect again**.
- **Send está en gris.** No hay ningún par conservado que no se haya enviado ya. Pulse **Review bugs** y conserve alguno.
- **El envío se detuvo sin terminar.** Pulse **Send** otra vez. Los pares que ya llegaron no se guardan dos veces.
- **El envío dice que el servidor respondió 401.** El servidor no acepta su clave. Cada servidor tiene su propia clave. Pida una a su administrador y escríbala de nuevo.
- **Su clave desapareció después de una actualización.** Las versiones antiguas guardaban la clave sin su servidor. Ejecute **ConnectOtherAIs: Settle old Bugz keys**.
