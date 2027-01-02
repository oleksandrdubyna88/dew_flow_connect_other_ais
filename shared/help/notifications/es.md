<!-- en: 5b628dbb584f -->
# Notifications: todo lo que la extensión le ha dicho

## whatItIs

Una página con todos los mensajes que ConnectOtherAIs ha mostrado en su pantalla, conservados después de que el aviso desapareciera: qué decía, cuándo, desde dónde, qué hacer al respecto y cuántas veces ha ocurrido. La sección **Notifications** del panel dice cuántos son nuevos y la abre.

## why

Un mensaje que usted no estaba mirando es un mensaje que nunca ocurrió. El 16-09-2026 un rol borrado a las 19:05 siguió siendo revisado durante once rondas, porque el espejo de ajustes se había detenido a las 18:27 y lo dijo exactamente una vez, en un aviso que nadie vio. Noventa minutos del día de una persona se fueron en averiguarlo. Ahora cada mensaje entra primero en un archivo y después en la pantalla, para que la respuesta a «¿qué decía?» esté en otro sitio que no sea la memoria de alguien.

## setup

Nada que configurar. Esta extensión escribe en `notifications.jsonl`, en la misma carpeta de datos que todo lo demás. La página también lee `server-notices.jsonl` al lado, donde escribirá el servidor MCP: esa mitad aún no está construida, así que hoy, en una instalación en uso, el archivo sencillamente no existe. Mover esa carpeta los mueve con ella.

## usage

La sección **Notifications** del panel dice cuántos hay desde la última vez que miró y abre la página. En ella, una pestaña por TIPO — un fallo, un rechazo, una parada, una tormenta, una pregunta que usted respondió — y una fila por cosa ocurrida, por muchas veces que haya ocurrido.

**Una fila es un fallo, no una aparición.** Si algo salió mal cuatrocientas veces, eso es una fila que dice cuatrocientas, con la rapidez con que llegaron al lado. Ordene por cualquier columna; los vacíos van al final en ambos sentidos, así que un ritmo que no pudo medirse nunca sube arriba. La búsqueda encuentra cualquier palabra de la fila, incluido el propio mensaje. **Source** reduce a lo que dijo una parte de la extensión, **From** y **To** a un intervalo de tiempo, y **Clear** los quita todos de una vez. **Previous** y **Next** recorren las filas página a página.

Abrir la página marca como leídos los registros que cargó. **Con un filtro puesto no marca nada** — tres filas en pantalla no deben afirmar que se leyeron tres mil — y la línea sobre la tabla dice cuál de las dos cosas está pasando. **Mark everything read** es el botón para un historial que no piensa recorrer hacia atrás.

## whatCanGoWrong

**Un fallo repetido está acotado y lo dice, en vez de fingir.** Una misma cosa puede registrarse mil veces en una ejecución de la ventana; a partir de ahí el archivo se detiene y la fila se lee *1000+*, nunca un número que nadie puede saber. Tres ventanas que llegan cada una a ese punto se muestran como *1000+ in each of 3 runs*, porque tres ventanas con problemas no son un incidente tres veces mayor.

**La página muestra los últimos miles de registros, no el archivo.** Cuando hay más antiguos lo dice, y siguen sin leer hasta que usted vaya a ellos o pulse **Mark everything read**.

**Un recuento que no pudo leerse lo dice en lugar de mostrar cero.** «Todavía no se ha escrito nada», «no se pudieron leer las notificaciones» y «nada nuevo» son tres frases distintas a propósito: una lectura rota que aparece como un cero limpio es lo que enseña a una persona a dejar de fiarse de un contador — y este existe porque a alguien se le escapó un mensaje.

**Los secretos se quitan a la entrada.** Una contraseña, un token o una clave en una URL o en un mensaje de error se sustituyen antes de que la línea llegue al archivo, y el archivo conserva todo lo demás. En una misma máquina pueden existir dos carpetas de datos, una para Windows y otra para WSL; la página nombra la que está leyendo, porque «está vacía» y «está mirando la otra» son problemas distintos.
