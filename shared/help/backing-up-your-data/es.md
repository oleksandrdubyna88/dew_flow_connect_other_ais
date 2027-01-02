<!-- en: 27f5ba608559 -->
# Copia de seguridad de la carpeta de datos

## whatItIs

coai copia su carpeta de datos — la base de datos de rondas, las sesiones, los chats y los prompts que editó — a una carpeta de copias que usted elige, como puntos de restauración: las siete carpetas más recientes con fecha, cada una con un `manifest.json` que nombra cada archivo y su SHA-256. Nunca copia `keys/` ni `servers/`. Es una copia, no un espejo: un punto de restauración es un estado al que puede volver.

## why

Una carpeta en un NAS desaparece con el NAS, y una carpeta de datos movida es un solo disco. Una copia en otra unidad lo sobrevive, y un punto de restauración se comprueba archivo por archivo: una copia mala lo dice, en vez de parecer buena.

## setup

Abra **Setup › MCP server › Backup** (o la paleta de comandos: **Choose the backup folder**) y pulse **Choose…**. Elija una carpeta en OTRA unidad distinta de sus datos. coai nunca crea la carpeta que usted nombra, solo su propio `coai-backups` dentro; la primera pulsación inicia allí una serie y luego la primera copia. La carpeta se guarda por lado de la máquina como `coai.backupDirectory` (el servidor la lee como `COAI_BACKUP_DIR`) y el horario como `coai.backupSchedule`: off, daily (el primer arranque después de las 5 a. m.) o cada 12 horas.

## usage

**Back up now** (paleta: **Back up your data now**) inicia una copia de inmediato y muestra lo que respondió el servidor, también un fallo en los primeros segundos; después el bloque muestra el avance de una ejecución en curso y, al terminar, la hora, el tamaño y lo copiado. **Restore a backup…** (paleta: **Restore a backup**) lista los puntos de restauración, pide una carpeta VACÍA y restaura en ella — nunca en una carpeta de datos activa; luego **Change where your data lives…** apunta coai a ella. Una carpeta que ya tiene una serie nunca se empieza de nuevo: el bloque ofrece **Continue this series here**. Una carpeta en el mismo disco que sus datos se rechaza hasta que pulse **Use it anyway**. A mano, sin coai, `scripts/backup/restore-by-hand.sh` o `restore-by-hand.ps1` (ambos descritos en el README) copian exactamente los archivos que nombra un manifiesto; después ejecute `coai-mcp --backup-restore --repair-rounds <la carpeta restaurada>`, que escribe las rondas que tienen los archivos de sesión y falta en la base de datos.

## whatCanGoWrong

Una copia fallida muestra su motivo en rojo y qué hacer: la carpeta no está (reconecte la unidad), no se puede escribir, se solapa con sus datos, la unidad dejó de aceptar datos (10 minutos sin un byte) o la ejecución duró más de 6 horas. Dos ejecuciones interrumpidas seguidas cuentan como fallo. Una copia solo corre mientras corre coai-mcp o esta extensión; no hay tarea del sistema operativo. Si el bloque dice que este coai-mcp no conoce la copia de seguridad, sus elecciones están guardadas y los botones esperan una actualización del servidor MCP.
