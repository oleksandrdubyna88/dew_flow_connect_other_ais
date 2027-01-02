<!-- en: 2e863d451653 -->
# Puertas de diseño y de arquitectura

## whatItIs

Dos puertas entre el plan y el código, para un cambio que usted quiere ver antes de que se construya. En una puerta Claude dibuja 2 o 3 variantes del cambio junto a *Today* — pantallas para el diseño, diagramas para la arquitectura — y usted, o los modelos, eligen una. La barra lateral muestra sus archivos en **Design gates** y **Architecture gates**.

## why

Un plan en palabras no muestra cómo será una pantalla ni cómo se unirán las partes. Elegir entre dibujos antes de escribir el código cuesta menos que cambiar el código después.

## setup

Un plan enviado a `review_plan` debe llevar dos líneas: `UI change: yes|no — <reason>` y `Architecture change: yes|no — <reason>`. Un plan sin ellas se rechaza antes de la primera ronda.

En Settings, **Reviews › Stages** tiene dos selectores: **Design gate** y **Architecture gate**. Con **Wait for me** (por defecto) el agente le espera. Con **Let the models pick** cada revisor de la puerta elige y da su razón: la elección se guarda solo cuando todos responden y están de acuerdo; si no, usted recibe un aviso y elige.

Debajo está **Language of the gate texts** (`coai.gateLanguage`): inglés, ruso, ucraniano, alemán o español. Es el idioma de los botones, los títulos y las explicaciones que escribe el agente. Las palabras dentro de un dibujo quedan como en el producto. Cuenta desde el próximo archivo que dibuje Claude, sin reiniciar. Un archivo ya dibujado conserva su idioma, pero los botones que lo rodean cambian cuando usted lo abre de nuevo.

## usage

Cuando el plan dice yes, tras la etapa del plan la sesión va a la puerta de arquitectura (si la arquitectura es yes), luego a la de diseño (si la UI es yes) y solo entonces a la revisión del código. En una puerta Claude dibuja las variantes, coai comprueba el archivo, los modelos de otros proveedores lo revisan una vez (`review_variants`), el agente lo corrige y lo muestra (`show_variants`), y después eligen usted o los modelos.

Cada sección de la barra lateral muestra solo los archivos que le esperan, bajo el nombre de la sesión de terminal cuyo agente pregunta, los más nuevos primero. Los demás, los decididos en último lugar, están en la pestaña **Gates** de **Show review rounds**: cuándo, el título, qué se eligió y quién — usted o los modelos — o *Redraw asked* o *Models picking*. Pulse allí un título para ver todas las variantes ofrecidas, con su esfuerzo y su riesgo, y su nota. ⟳ en la pestaña vuelve a leer todos los lados, también los servidores abiertos en sus terminales. **Open** muestra el archivo en un panel de VS Code.

Las dos páginas tienen el mismo aspecto. La fila sobre el dibujo tiene una pestaña por variante (**1**, **2**, **3**), **Compare** para dos cualesquiera, una al lado de la otra, **All** para todas y **Today** cuando lo que cambia ya existe. Un diseño se abre en la variante 1 y una arquitectura en **All**; un archivo ya decidido, en la variante elegida. Junto a las pestañas están la lista de pantallas, **Interact** y **Move**, las marcas de cambios (añadido, cambiado, quitado) y el zoom, que mueve todos los dibujos a la vez. **Narrow** y **Wide** abren a la derecha las explicaciones: el problema, qué cambia, las variantes con lo bueno y lo malo, el esfuerzo y el riesgo, la comparación y la revisión. **Recommended** marca una variante, y su tarjeta dice por qué. **Wide** pone las variantes y la comparación en una columna propia; un panel estrecho tiene una sola columna. Pulse otra vez el ancho activo para ocultar los textos. El engranaje de al lado guarda cómo están los textos al abrir una puerta y si las pantallas de un dibujo son una lista o botones en una fila propia. Los mismos dos ajustes están en **Reviews › Stages**. Un archivo dibujado por un coai anterior conserva su aspecto. Cada bloque de un diagrama tiene un texto al pasar el ratón.

La fila superior del panel tiene el título, un botón por variante, **Neither** (necesita una nota: qué deben cambiar los dibujos nuevos), **Add a note** y **Send**; a la derecha están el número del archivo, **Go to …** y los iconos para guardar una copia y para la pantalla completa. Al pulsar el número, se copia. **Go to …** también lo copia y muestra el terminal del agente que pregunta, o conecta su sesión guardada: pegue allí el número para hablar del archivo antes o después de elegir. Si coai no conoce el terminal, el botón está apagado. Un nombre largo se corta y aparece entero al pasar el ratón. Nada está preseleccionado. Tras la elección los botones quedan, todos apagados y el elegido marcado, con quién eligió y, si el servidor lo sabe, cuándo; **Note** abre la nota. Después los revisores del código leen la variante elegida y su nota junto con el alcance.

**Capturas en la nota.** Pulse **Añadir una nota**: se abre como una columna a la derecha. **Ctrl+V** allí añade una captura, y el campo de debajo es para lo que quiere decir con ella. Una nota admite hasta 5 imágenes (PNG, JPEG, GIF o WebP), de 5 MB cada una y 12 MB en total. Al pulsar una imagen se ve en grande; ✕ la quita y pasa su texto a la nota. El agente recibe sus palabras y las imágenes como archivos; los revisores, las palabras y el número de imágenes. Hasta que pulse **Enviar**, las imágenes están solo en este panel: si lo cierra, se pierden.

## whatCanGoWrong

**This file is no longer current** — se rechaza una elección para un archivo que ya fue sustituido.

**Update coai-mcp to see gate files** en ambas secciones significa que el `coai-mcp` instalado es demasiado antiguo.

Nada de un dibujo puede ejecutarse: coai lo reconstruye según una lista de lo permitido y lo muestra en marcos aislados.

**Actualice coai-mcp en … para enviar imágenes** significa que el `coai-mcp` de ese lado es demasiado antiguo para ellas; una nota en palabras sí se envía. Un servidor al que coai llega solo por CredsForDevs no admite imágenes.
