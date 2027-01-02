<!-- en: f1c80421aa11 -->
<!-- words: captura de pantalla, pantallazo, imagen, foto, portapapeles, pegar, terminal, ssh, wsl, tmux, png, adjuntar una imagen, paste image -->
# Pegue una imagen en una sesión de Claude

## whatItIs

Un botón que envía una captura de pantalla del portapapeles de Windows a Claude Code en una sesión guardada, en un servidor o en WSL. Claude la muestra como `[Image #1]`.

![paste] Dibujo: el botón en la barra de título del panel de terminales, y la imagen en la línea donde se escribe en Claude Code.

## why

Claude Code, cuando está en un servidor, no puede ver el portapapeles de su equipo, así que su propia tecla de pegar no encuentra allí ninguna imagen. Sin el botón, usted tendría que copiar el archivo a esa máquina y escribir su ruta a mano.

## setup

El terminal debe haberse abierto desde la vista **Saved sessions** (sesiones guardadas).

- **Una sesión en WSL** no necesita nada más.
- **Una sesión en un servidor** necesita una versión de CredsForDevs que acepte imágenes. Si la suya es demasiado antigua, coai lo dice y no se envía nada.

El botón funciona en una ventana de VS Code en Windows, y en una ventana de WSL de ese equipo. En Linux y macOS no se muestra.

## usage

- Haga una captura de pantalla, o copie un solo archivo de imagen: PNG, JPEG, GIF o WebP.
- Haga clic en el terminal de la sesión.
- Pulse **Paste image into Claude session** (pegar la imagen en la sesión de Claude) en la barra de título del panel de terminales, o `Ctrl+Shift+Alt+V`. También está en la paleta de comandos.
- Escriba su texto y pulse usted Enter. coai no envía el mensaje.

Si es un servidor, creds (la extensión CredsForDevs, que guarda sus servidores) puede pedirle que lo permita.

**Qué tamaño puede tener.** Una imagen de más de 3 MB se envía como JPEG. Se rechaza si el JPEG también pasa de 3 MB, o si el archivo copiado pasa de 32 MB. Una imagen WebP de más de 3 MB se rechaza, porque Windows no puede convertirla.

**Dónde se guarda la imagen.** Es un archivo en `.coai-images`, dentro de la carpeta personal del usuario en la máquina donde funciona Claude. Solo ese usuario puede leerlo. Cada imagen nueva elimina las que tienen más de un día. Si quiere eliminarlas antes, borre la carpeta.

## whatCanGoWrong

**«This terminal is not a saved session of coai» (este terminal no es una sesión guardada de coai).** Abra la sesión desde la vista **Saved sessions** y pulse allí el botón. Si Claude Code funciona directamente en su propio equipo, use su propia tecla de pegar.

**«coai cannot say for certain which saved session this terminal shows» (coai no puede saber con seguridad qué sesión guardada muestra este terminal).** Se cambió el nombre de la pestaña, se cambió el host en creds o se recargó la ventana. Cierre el terminal y vuelva a conectarse a la sesión. Su sesión sigue en marcha. Un servidor al que se llega a través de otro host (`-J`) se rechaza siempre.

**«creds could not be read» (no se pudo leer creds).** Abra la ventana de CredsForDevs, desbloquee el almacén e inténtelo de nuevo.

**Solo aparece una ruta, y ninguna imagen.** Compruebe que Claude Code está en marcha en este terminal y espera a que usted escriba. Si no es así, borre la ruta, inicie Claude Code y pulse otra vez el botón.
