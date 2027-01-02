<!-- en: 2b04ac7ba853 -->
<!-- words: variantes, maqueta, mockup, dibujo, captura de pantalla, cambio de interfaz, cambio de arquitectura, neither, ninguna, volver a dibujar, elegir, diagrama, archivo de la puerta, gate, nota, puerta, puertas, puerta de diseño, puerta de arquitectura, control, control de diseño, control de arquitectura -->
# Controles de diseño y de arquitectura

## whatItIs

En estos dos controles («gates»), su IA dibuja dos o tres variantes de un cambio antes de escribir el código, y usted elige una. El control de diseño muestra pantallas. El control de arquitectura muestra diagramas de las partes y de cómo están conectadas.

Los dos controles están entre el plan y el código. Si un cambio necesita los dos, la arquitectura va primero. No se revisa ningún código hasta que se elija una variante.

## why

Un plan escrito con palabras no muestra cómo será una pantalla. Si ve los dibujos uno junto a otro, puede elegir en un minuto. Cambiar código terminado lleva mucho más tiempo.

## setup

Los controles se abren solos. Cada plan debe decir en dos líneas si cambia lo que ven las personas y si cambia la estructura:

- `UI change: yes` o `no`, y un motivo breve
- `Architecture change: yes` o `no`, y un motivo breve

Un plan sin estas líneas se rechaza. Las instrucciones que coai da a su IA le dicen que las escriba.

Para cambiar cómo funcionan los controles, abra **Settings**, después **Reviews** y después **Stages** (etapas), y busque **Design and architecture gates** (controles de diseño y de arquitectura).

![settings] Los ajustes de los dos controles

- **Design gate** (control de diseño) y **Architecture gate** (control de arquitectura): con **Wait for me** (esperarme) elige usted. Con **Let the models pick** (que elijan los modelos) eligen los modelos marcados para **reviews plans** (revisar planes). Para eso hacen falta al menos dos modelos, y todos deben elegir la misma variante. En cualquier otro caso elige usted.
- **Language of the gate texts** (idioma de los textos del control): el idioma de los botones y de las explicaciones. Las palabras dentro de un dibujo quedan como están en su producto. Las explicaciones de un archivo ya dibujado conservan su idioma.
- **Texts when a gate opens** (textos al abrirse un control): **Hidden** (ocultos) muestra solo el dibujo. **Narrow** (estrecho) y **Wide** (ancho) muestran las explicaciones a su lado.
- **Screens of a drawing** (pantallas de un dibujo): **A list** (una lista) o **Buttons** (botones), para un dibujo con más de una pantalla. El engranaje de la página de un control cambia este ajuste y el anterior.
- **Rounds** (rondas) y **Passes at or under** (se supera con este número de hallazgos o menos) son los dos números para la revisión de los dibujos.

## usage

Su IA dibuja las variantes, y los modelos marcados para **reviews plans** revisan los dibujos. Luego pide consejo una vez más con `cons`. Después el archivo aparece en la barra lateral, en la sección **Design gates** o **Architecture gates**. Su fila muestra el repositorio y la rama. Encima está el nombre de la sesión de terminal que pide la elección. Si no hay ningún archivo, pulse ⟳ para comprobarlo de nuevo.

![sidebar] Dos archivos esperan una elección, cada uno de su propia sesión

**Para elegir una variante:**

- Pulse **Open** (abrir). El dibujo se abre en una página de VS Code. Después de actualizar coai-mcp, un archivo que aún le espera se abre con el aspecto nuevo. Sus dibujos y textos no cambian.
- Mire las variantes con las pestañas **1**, **2** y, si hay una tercera, **3**. **Today** (hoy) muestra cómo es ahora, salvo que se trate de algo nuevo. **Compare** (comparar) muestra dos, una al lado de la otra, y **All** (todas) las muestra todas.
- Pulse el botón de la variante que quiera, en la fila de arriba. No hay nada elegido hasta que lo pulse.
- Pulse **Send** (enviar). Su IA sigue con esa variante.

![choose] La variante 1, después la 2, el momento de pulsar la variante 1 y la página después de Send

Si no le gusta ninguna, pulse **Neither** (ninguna) y escriba en la nota qué tiene que ser distinto. Su IA dibuja entonces un archivo nuevo.

**Lo que muestra la página.** **Marks** (marcas) colorea lo que se añade, se cambia y se quita. **Narrow** y **Wide** abren los textos: el problema, cada variante con sus ventajas e inconvenientes, el esfuerzo y el riesgo. Allí una variante está marcada como **Recommended** (recomendada). Con **Interact** (interactuar) puede pulsar los botones que hay dentro de un dibujo. Con **Move** (mover) arrastra el dibujo. El zoom cambia todos los dibujos a la vez. Los dos botones pequeños del extremo derecho guardan una copia de la página y la muestran a pantalla completa. Si un modelo que da consejo no respondió, la página dice cuál y por qué.

![texts] El dibujo con sus explicaciones a la derecha

**Para decir algo más con su elección,** pulse **Add a note** (añadir una nota). La nota se abre a la derecha. También puede mostrar lo que quiere decir:

- Copie una captura de pantalla y pulse **Ctrl+V** en la página.
- La imagen aparece en la nota. Escriba debajo qué quiere indicar.
- Pulse la imagen para verla grande. Pulse ✕ para quitarla. El texto que había debajo pasa entonces a la nota.

![screenshot] Una nota, la captura pegada, las palabras debajo de ella, y la captura en grande

En una nota caben hasta 5 imágenes, de 5 MB cada una como máximo y 12 MB en total. Pueden ser PNG, JPEG, GIF o WebP. Su IA recibe las palabras y las imágenes. Los revisores del código también reciben su nota, pero no las imágenes.

**Para hablar antes sobre los dibujos,** pulse el botón que empieza por **Go to** (ir a). Copia el número del archivo y abre el terminal de la IA que pregunta. Pegue allí el número y escriba su pregunta.

**Más tarde** encontrará los archivos ya decididos en **Show review rounds** (mostrar las rondas de revisión), en la pestaña **Gates** (controles). Allí se ve qué se eligió, cuándo y quién lo eligió. Pulse un título para ver todas las variantes que se ofrecieron y su nota. En la misma pestaña están las pruebas manuales que usted envió.

Su IA usa para esto tres herramientas del servidor: `review_variants` para la revisión de los dibujos, `show_variants` para mostrárselos a usted y `variant_choice` para esperar su respuesta.

## whatCanGoWrong

- **Se rechaza el plan.** Falta una de las dos líneas, aparece dos veces o su motivo tiene menos de tres palabras. Su IA tiene que corregirlo.
- **Send sigue en gris.** Todavía no ha pulsado ninguna variante, o aún se está leyendo una imagen.
- **«Neither» necesita una nota.** Escriba en la nota, o debajo de una imagen, qué tiene que cambiar.
- **Usted ya eligió, pero su IA no sigue.** Puede que terminara su turno mientras esperaba. Escríbale que ya ha elegido.
- **El botón dice «Terminal not known» (terminal desconocido).** La sesión se cerró o está en otro PC. La elección funciona igualmente.
- **Update coai-mcp to see gate files** (actualice coai-mcp para ver los archivos de los controles). El servidor instalado es demasiado antiguo. Actualícelo en **Settings**, **Setup**, **MCP server**.
- **No se puede añadir una imagen.** Los programas que copian a la vez un texto y una imagen solo pegan el texto. Haga en su lugar una captura de pantalla. Un coai-mcp antiguo, y un servidor al que solo se llega a través de CredsForDevs, aceptan palabras pero no imágenes.
- **Cerró la página antes de pulsar Send.** La nota y las imágenes que no se enviaron se han perdido. Añádalas de nuevo.
