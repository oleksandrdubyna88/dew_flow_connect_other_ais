<!-- en: 18d5f1c4dd96 -->
<!-- words: copia de seguridad, respaldo, backup, copiar, guardar, restaurar, recuperar, datos perdidos, horario, diario, unidad, disco, fallo del disco, punto de restauración, serie, NAS, coai-backups -->
# Hacer una copia de seguridad de sus datos y restaurarla

## whatItIs

coai puede copiar su carpeta de datos a otra unidad, una o dos veces al día o cuando usted pulse un botón. Cada copia es un punto de restauración: con ella recupera su historial tal como estaba en ese momento.

![backup] Setup, MCP server: el bloque Backup después de terminar una copia.

## why

Sus rondas de revisión, sus chats y sus prompts están en una sola carpeta de un solo disco. Una copia en otra unidad le protege si el disco se rompe o si usted comete un error.

## setup

- Abra la página Settings en **Setup**, luego **MCP server**, y vaya a **Backup** (copia de seguridad).
- Elija un horario en **Schedule**: **Off** (desactivado), **Daily** (diario) o **Every 12 hours** (cada 12 horas). Al principio está en **Daily**, es decir, una vez al día a partir de las 5 de la mañana, hora local.
- Pulse **Choose…** (elegir) y seleccione una carpeta de otra unidad. coai crea dentro la carpeta `coai-backups` y empieza la primera copia.
- Espere a que la línea **Last backup** (última copia) muestre la palabra complete.

No se copia nada hasta que elija una carpeta. Lo que elige se guarda en los ajustes `coai.backupDirectory` y `coai.backupSchedule`. Los mismos botones están en la paleta de comandos: **Choose the backup folder**, **Back up your data now** y **Restore a backup**.

## usage

**En el día a día no hay que hacer nada.** La copia empieza sola cuando le toca, si VS Code o su cliente de IA está en marcha. Solo copia los archivos que cambiaron, y vuelve a leer cada archivo que escribió para comprobarlo. Se conservan los 7 puntos de restauración más recientes. Las horas de la página están en UTC.

**Qué no incluye:** los inicios de sesión en los Team servers, las claves de Claude para tareas y las tareas sin terminar. Después de restaurar, inicie sesión de nuevo y vuelva a añadir las claves.

**Restaurar.**

- Pulse **Restore a backup…** (restaurar una copia) y elija un punto de restauración. En un PC nuevo, coai pide primero la carpeta de la copia: es `default`, dentro de `coai-backups`, o el nombre del lado.
- Elija una carpeta vacía. coai nunca restaura en la carpeta que está en uso.
- Espere a la línea que dice cuántos archivos se restauraron. Mientras tanto puede cerrar la ventana.
- Pulse **Change where your data lives…** (cambiar dónde están sus datos) y elija la carpeta restaurada. coai copia una entrada nueva para la configuración de su cliente de IA. Péguela allí, reinicie el cliente y recargue sus ventanas de VS Code.
- Pulse **Choose…** y elija otra vez la carpeta de las copias. coai ve allí las copias anteriores y le ofrece **Continue this series here** (continuar esta serie aquí). Púlselo, y las próximas copias seguirán en el mismo sitio.

## whatCanGoWrong

![missing] No se encontró la carpeta de las copias. El bloque dice qué falló y qué hacer.

**El último intento falló.** La línea roja da el motivo, y la línea de debajo, el remedio. Lo más habitual es que la unidad no esté conectada o esté llena. Corríjalo y pulse **Back up now** (hacer la copia ahora); si no lo pulsa, coai lo intenta de nuevo al cabo de una hora. Los puntos de restauración anteriores siguen siendo válidos.

**«The folder … is saved, but the server has not read it yet.» (la carpeta está guardada, pero el servidor aún no la ha leído).** El servidor tarda unos segundos en reconocer una carpeta nueva. Espere un momento y pulse **Start a new series here** (empezar una serie nueva aquí). Si la página sigue diciendo que no hay carpeta elegida, pulse otra vez **Choose…**. Las versiones de la extensión hasta la 3.6.0 perdían la carpeta en este paso, así que actualice también la extensión.

**La carpeta está en la misma unidad que los datos.** coai le avisa porque, si el disco se rompe, también se pierde la copia. Elija otra unidad, o pulse **Use it anyway** (usarla de todos modos).

**La carpeta se rechaza.** No puede ser la carpeta de datos, ni una carpeta dentro de ella, ni una que la contenga.

**La carpeta contiene las copias de otra instalación.** Pulse **Continue this series here** solo si esa instalación ya no existe, por ejemplo porque reinstaló el PC. Si no, elija otra carpeta.

**El servidor MCP no conoce las copias de seguridad.** Es demasiado antiguo. Actualícelo en la misma página.

**Ya no se puede iniciar ninguna extensión.** El repositorio de coai tiene los scripts `scripts/backup/restore-by-hand.sh` y `scripts/backup/restore-by-hand.ps1`. Restauran sin coai.
