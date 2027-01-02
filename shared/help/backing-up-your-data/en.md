# Backing up your data folder

## whatItIs

coai copies its data folder — the rounds database, the sessions, the chats and the prompts you edited — to a backup folder you choose, as restore points: the newest seven dated folders, each with a `manifest.json` that names every file and its SHA-256. It never copies `keys/` or `servers/`. The backup is a copy, not a mirror: a restore point is a state you can go back to.

## why

A folder on a NAS can go away when the NAS does, and a data folder you moved is one disk. A backup on another drive survives that, and a restore point is checked file by file, so a copy that is wrong says so instead of looking fine.

## setup

Open **Setup › MCP server › Backup** (or the command palette: **Choose the backup folder**) and press **Choose…**. Pick a folder on ANOTHER drive than your data. coai never creates the folder you name, only its own `coai-backups` inside it, and the first press starts a series there and then the first backup. The folder is kept per side of the machine, as `coai.backupDirectory` (the server reads it as `COAI_BACKUP_DIR`), and the schedule as `coai.backupSchedule`: off, daily (the first start after 5 a.m.) or every 12 hours.

## usage

**Back up now** (the palette: **Back up your data now**) starts a backup at once and shows what the server answered, a failure in the first seconds included; the block then shows the progress of a live run, and, after it, the time, size and what was copied. **Restore a backup…** (the palette: **Restore a backup**) lists the restore points, asks for an EMPTY folder and restores into it — never into a live data folder; then use **Change where your data lives…** to point coai at it. A folder that already holds a series is never started over: the block offers **Continue this series here**. A folder on the same disk as your data is refused until you press **Use it anyway**. By hand, without coai, `scripts/backup/restore-by-hand.sh` or `restore-by-hand.ps1` (the README describes both) copy exactly the files a manifest names; then run `coai-mcp --backup-restore --repair-rounds <the restored folder>`, which writes the rounds the session files hold and the database lacks.

## whatCanGoWrong

A failed backup shows its reason in red with what to do: the folder is not there (reconnect the drive), is not writable, overlaps your data, the drive stopped taking data (10 minutes without a byte) or the run took more than 6 hours. Two interrupted runs in a row count as a failure. A backup runs only while coai-mcp or this extension runs; there is no operating-system task. If the block says this coai-mcp does not know the backup, your choices are saved and the buttons wait for an update of the MCP server.
