<!-- en: 199a10376eef -->
# El panel y la pestaña Settings

## whatItIs

La barra lateral es lo que está pasando ahora: **Active questions** — lo que el consask está respondiendo —, y luego **Notifications**, **Design gates** y **Architecture gates** — los archivos de las dos puertas —,  **Phrases** y **Bugz**. Todo lo que se configura una vez está en la pestaña **Settings**, que abre el engranaje junto al botón de ayuda en la barra de título del panel. Tiene siete pestañas, en este orden. **Models** es cada modelo que este lado puede usar, añadido una sola vez, cada uno una tarjeta con aquello para lo que se usa marcado en ella. **Reviews** contiene la puerta de revisión en cuatro subpestañas: **Stages** (las rondas y el umbral de cada rol, los interruptores de reparto y lo que recibe un revisor), **Roles & prompts** (los roles, sus prompts y el único interruptor de cada rol), **The gate** (qué pasa cuando se agotan las rondas) y **Limits**. **Cons & consask** contiene **Cons** y **Consask**. **Chat** es en qué modelo se abre un chat, cómo se envía un pasaje y los presets de prompt. **Setup** contiene **Vendor keys**, **Team servers**, **MCP server** y **This side**. **Prompts & Commands** lista cada texto que coai envía a un modelo o da a la IA principal, con su tamaño, y deja guardar un texto propio para un prompt que el servidor permite. **Plans** muestra cada plan de las carpetas abiertas como un árbol con estado y progreso. Cada una se carga al abrir su pestaña por primera vez, y los comandos **CoAI: Prompts and Commands** y **CoAI: show the plans** abren Settings en esas pestañas.

## why

Catorce secciones plegadas en una columna estrecha obligaban a pasar por diez cosas configuradas una vez para llegar a las cuatro por las que se vuelve. Las pestañas tienen los mismos controles que tenían las secciones, con el mismo efecto — solo cambió dónde se dibujan —, así que una elección hecha en una pestaña se guarda exactamente como se guardaba la misma elección en la barra lateral. **Models va primero** porque un modelo se define una vez y cada función elige de ahí: un revisor, un consultor, una fila del consask, una pareja de seguridad, el chat y Bugz nombran cada uno un modelo de Models en lugar de guardar una copia de sus ajustes, así que editar una tarjeta cambia ese modelo en todos los sitios donde se usa.

## setup

No hay nada que configurar. **ConnectOtherAIs: Settings** en la paleta de comandos abre la misma pestaña. Hay una por ventana: pulsar de nuevo el engranaje la trae de vuelta en lugar de abrir otra, y se abre en el lugar en el que estuvo por última vez en esta ventana.

**Esta es la única página de Settings.** La página a la que sustituyó ya no existe, y con ella sus propias pestañas de revisores, roles, órdenes de la puerta y presets de chat, y el interruptor entre las dos páginas. Tres órdenes de aquella página — **Edit review roles**, **Edit the gate's commands** y **Edit chat presets** — siguen en la paleta de comandos una versión más y abren esta pestaña en **Reviews › Roles & prompts**, **Reviews › Commands** y **Chat**. Un enlace a un lugar antiguo abre el lugar que ahora lo contiene.

## usage

Pulse una pestaña o use el teclado: Izquierda y Derecha recorren la franja y al llegar a un extremo pasan al otro, Inicio y Fin van a la primera y a la última, y Tab sale de la franja. Una pestaña con subpestañas tiene una franja propia que funciona igual, y se abre en la subpestaña en la que estuvo por última vez. Cada cambio se guarda al hacerlo, como en la barra lateral, y una respuesta nueva — una versión de CLI, una lista de modelos, un precio — se muestra en cuanto llega. Ctrl+F busca en el lugar en el que está. Los dos pares ± junto al título cambian el tamaño del texto y su tono aquí como en cualquier otra página.

**En el lugar de una función — Consultants, Security lane, Chat — una línea arriba nombra los modelos marcados para ella**, y **Change on Models** abre Models acotado a los modelos marcados para esa función. **Edit roles…**, en Reviews › Stages, y **Edit commands…**, en Reviews › The gate, saltan a Reviews › Roles & prompts y Reviews › Commands.

**Un pequeño ? junto a un ajuste dice qué significa** cuando pasa el puntero por encima: qué hace el ajuste y por qué existe, en una frase con la que se puede actuar. Estas páginas dicen lo mismo por extenso; el ? es para el momento en que está mirando el control. Una pestaña cuyo lugar contiene una ruta de este lado que ahora no se encuentra lleva tras su etiqueta un ● rojo con el recuento — las palabras están en su tooltip — y la propia fila queda marcada dentro.

## whatCanGoWrong

El engranaje se ve mientras el puntero está sobre el panel o este tiene el foco, como cualquier botón de la barra de título de VS Code; la entrada de la paleta de comandos está siempre. Tras recargar la ventana, la pestaña Settings no vuelve sola: pulse otra vez el engranaje, y se abrirá en **Models**, porque el lugar en el que estaba solo se recuerda mientras vive la ventana. Una consulta en curso aparece en **Show review rounds**, pestaña *Consultations*, no en **Cons & consask › Cons**: en el registro se la ve, y en Consultants se decide a quién se pregunta.
