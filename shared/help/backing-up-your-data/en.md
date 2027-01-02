<!-- words: backup, copy, save, restore, recover, lost data, schedule, daily, drive, disk failure, restore point, series, NAS, coai-backups -->
# Back up your data, and restore it

## whatItIs

coai can copy its data folder to another drive, once or twice a day or when you press a button. Each copy is a restore point: from it you get back your history as it was at that time.

![backup] Setup, MCP server: the Backup block after a finished backup.

## why

Your review rounds, chats and prompt texts are in one folder on one disk. A copy on a second drive survives a broken disk and a mistake.

## setup

- Open the Settings page at **Setup**, then **MCP server**, and go to **Backup**.
- Choose a **Schedule**: **Off**, **Daily** or **Every 12 hours**. **Daily** is set at first, and means once a day, from 5 a.m. of your local time.
- Press **Choose…** and take a folder on another drive. coai makes the folder `coai-backups` inside it and starts the first backup.
- Wait for the line **Last backup** with the word complete.

Nothing is backed up until you choose a folder. The choices are the settings `coai.backupDirectory` and `coai.backupSchedule`. The same buttons are in the command palette: **Choose the backup folder**, **Back up your data now** and **Restore a backup**.

## usage

**Every day there is nothing to do.** A backup starts by itself when it is due, if VS Code or your AI client is running. It copies only files that changed, and it reads back every file that it wrote. The newest 7 restore points are kept. The times on the page are in UTC.

**What is not in it:** the sign-ins to Team servers, the Claude keys for jobs, and jobs that are not finished. After a restore, sign in again and add the keys again.

**Restore.**

- Press **Restore a backup…** and choose a restore point. On a new PC coai first asks for the folder of the backup: it is `default` inside `coai-backups`, or the name of the side.
- Choose an empty folder. coai never restores into the folder that is in use.
- Wait for the line that says how many files were restored. You may close the window in the meantime.
- Press **Change where your data lives…** and choose the restored folder. coai copies a new entry for the settings of your AI client. Paste it there, restart the client, and reload your VS Code windows.
- Press **Choose…** and take the backup folder again. coai sees the old backups there and offers **Continue this series here**. Press it, and the next backups go on in the same place.

## whatCanGoWrong

![missing] The backup folder was not found. The block says what failed and what to do.

**The last attempt failed.** The red line gives the reason, and the line below it the cure. Most often the drive is not connected, or it is full. Repair it and press **Back up now**; by itself coai tries again after an hour. The restore points made before are still good.

**"The folder … is saved, but the server has not read it yet."** The server takes a new folder within seconds. Wait a moment and press **Start a new series here**. If the page still says that no backup folder is chosen, press **Choose…** again. Extensions up to 3.6.0 lost the folder here, so update the extension too.

**The folder is on the same drive as the data.** coai warns you, because such a copy does not survive a broken disk. Choose another drive, or press **Use it anyway**.

**The folder is refused.** It must not be the data folder, a folder inside it, or a folder above it.

**The folder holds the backups of another installation.** Press **Continue this series here** only if that installation is gone, for example because you reinstalled the PC. Otherwise choose another folder.

**The MCP server does not know the backup.** It is too old. Update it on the same page.

**No extension can start any more.** The repository of coai has the scripts `scripts/backup/restore-by-hand.sh` and `scripts/backup/restore-by-hand.ps1`. They restore without coai.
