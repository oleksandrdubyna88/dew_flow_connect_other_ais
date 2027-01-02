<!-- en: 9e0a26e46f28 -->
# Pegar una imagen en la sesión de Claude: el icono de imagen en la barra de título del terminal

## whatItIs

El botón **Paste image into Claude session** (el icono de imagen justo después de **AI accounts and usage** en la barra de título del panel del terminal, en una ventana de Windows; también en la paleta de comandos, y con Ctrl+Shift+Alt+V mientras el terminal tiene el foco) toma la imagen del portapapeles de su ordenador, la guarda en la máquina donde se ejecuta la sesión guardada del terminal activo y pega su ruta en Claude Code, que la muestra como `[Image #1]`. No se pulsa Enter: añada su texto y envíe el mensaje usted.

## why

Claude Code en un servidor, o en tmux dentro de WSL, no ve el portapapeles de su ordenador, así que su propia tecla de pegar no encuentra allí ninguna imagen. Sin el botón tendría que copiar el archivo a la máquina a mano y escribir su ruta.

## setup

El terminal debe ser una sesión de la vista **Saved sessions**, abierta con Attach o Resume. Una sesión en una distribución WSL de este ordenador no necesita nada más. Una sesión en un servidor pasa por CredsForDevs y necesita una versión de creds que pueda recibir una imagen; con una anterior, el botón lo dice antes de leer el portapapeles y no se envía nada. creds puede pedir su consentimiento.

## usage

Haga una captura de pantalla o copie UN archivo de imagen (PNG, JPEG, GIF o WebP), haga clic en el terminal de la sesión y pulse el botón. Una imagen de más de 3 MB se envía como JPEG. Se rechaza si también así supera los 3 MB, si es una imagen WebP de más de 3 MB (Windows no puede convertirla) o si el archivo copiado supera los 32 MB.

La imagen es un archivo privado en la carpeta `.coai-images` del directorio personal del usuario de la sesión: solo ese usuario puede leerla. Cada imagen nueva elimina primero las que tienen más de un día, y nada más las elimina: una imagen se queda hasta que envíe otra un día o más después. Borre la carpeta si quiere eliminarla antes. No se escribe ninguna otra copia: con una sesión de WSL el archivo está en esa distribución y en Windows no se guarda nada.

## whatCanGoWrong

*coai cannot say for certain which saved session this terminal shows*: se cambió el nombre de la pestaña, se modificó la entrada del host en creds después de abrir la pestaña o se recargó la ventana. Cierre el terminal y vuelva a conectar la sesión; la sesión de tmux sigue en marcha. Si en el terminal no se ejecuta Claude Code, la ruta es solo texto en la línea de comandos: bórrela. En macOS y Linux, y en una ventana de Remote-SSH, no se puede leer el portapapeles.
