<!-- en: 0f16df45b2cb -->
<!-- words: notificaciones, mensajes, avisos, aviso, error, mensaje perdido, secreto, secret findings, no leído, toast -->
# Notificaciones: mensajes para leer más tarde

## whatItIs

VS Code muestra un mensaje unos segundos, y después desaparece. La página de notificaciones conserva los mensajes de ConnectOtherAIs: qué pasó, cuándo y qué hacer al respecto.

También están los mensajes del servidor, incluso los que nunca aparecieron en la pantalla.

## why

Un mensaje que no llegó a ver puede explicar por qué algo no funciona. Aquí puede leerlo más tarde.

## setup

No hay nada que configurar. Los mensajes se guardan en dos archivos de la carpeta de datos de coai: `notifications.jsonl` para la extensión y `server-notices.jsonl` para el servidor.

## usage

La sección **Notifications** (notificaciones) de la barra lateral dice cuántos mensajes son nuevos. Pulse **Read them** (leerlos), o **Open notifications** (abrir las notificaciones) cuando no hay nada nuevo. También puede ejecutar **ConnectOtherAIs: Show notifications** desde la paleta de comandos.

![section] Tres mensajes nuevos en la barra lateral

La página tiene una pestaña para cada tipo de mensaje, como fallo, rechazo, confirmación o resultado. Cada fila es un problema. Si ocurrió muchas veces, la columna **Repeats** (repeticiones) dice cuántas. **Where** (dónde) indica a qué modelo o a qué elemento se refiere.

![page] La página de notificaciones con la pestaña de los fallos abierta

- **What to do** (qué hacer) le dice cómo arreglarlo.
- Busque una palabra, elija un origen en **Source** o indique **From** (desde) y **To** (hasta). **Clear** (limpiar) quita los filtros.
- Pulse el nombre de una columna para ordenar. **Previous** (anterior) y **Next** (siguiente) pasan de página.

Cuando se abre la página, todos los mensajes que ha cargado cuentan como leídos, también los de las otras pestañas. Los nuevos tienen una línea de color a la izquierda. **Mark everything read** (marcar todo como leído) marca también los mensajes antiguos que la página no muestra.

**Secret findings** (secretos encontrados) es una pestaña para un caso especial. Un proyecto puede tener comandos que se ejecutan antes de que un modelo empiece a escribir código. Cuando uno de esos comandos muestra algo que parece una contraseña o una clave, aquí aparece una fila. Indica el tipo de secreto y, si se conocen, su línea y las palabras que lo preceden. El valor mismo no se incluye.

![secrets] Secret findings: el tipo y la línea, sin el secreto mismo

## whatCanGoWrong

- **La página está vacía, pero usted vio un mensaje.** En un mismo PC puede haber dos carpetas de datos, una para Windows y otra para WSL. La página dice en la parte superior qué carpeta lee. Si trabaja en los dos, abra la página en una ventana de Windows y en una ventana de WSL.
- **Una fila dice `1000+`.** Después de 1000 veces en una ventana, el mismo mensaje ya no se anota más. Corrija primero su causa.
- **Faltan mensajes antiguos.** La página solo carga los más nuevos, y lo dice. Los anteriores siguen en el archivo.
- **La barra lateral dice que no se pudieron leer las notificaciones.** No se puede acceder a la carpeta de datos, o responde demasiado despacio. Compruebe que la unidad de la carpeta está conectada y que usted tiene permiso para leerla.
- **Se ha encontrado un secreto.** La tarea no se detuvo, y los modelos han visto lo que mostró el comando. También está guardado en la carpeta de la tarea. Si el secreto es real, cambie la contraseña o la clave. Después cambie el comando para que no lo muestre más.
