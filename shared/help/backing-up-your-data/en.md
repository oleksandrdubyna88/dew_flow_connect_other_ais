<!-- words: backup, copy, save, restore, recover, lost data, schedule, daily, drive, disk failure, restore point, series, NAS, coai-backups -->
# Back up your data, and restore it

## whatItIs

coai can copy its whole data folder to another drive, once or twice a day or when you press a button. Each copy is a restore point: from it you get back everything as it was at that time.

![backup] Setup, MCP server: the Backup block after a finished backup.

## why

Your review rounds, chats and prompt texts are in one folder on one disk. A copy on a second drive survives a broken disk and a mistake.

## setup

- Open the Settings page at **Setup**, then **MCP server**, and go to **Backup**.
- Choose a **Schedule**: off, daily, or every 12 hours. Daily is set at first, and means the first start after 5 a.m.
- Press **Choose…** and take a folder on another drive. coai makes the folder `coai-backups` inside it and starts the first backup.
- Wait for the line **Last backup** with the word complete.

Without a folder nothing is backed up, whatever the schedule says. The choices are the settings `coai.backupDirectory` and `coai.backupSchedule`. The same buttons are in the command palette: **Choose the backup folder**, **Back up your data now** and **Restore a backup**.

## usage

**Every day there is nothing to do.** A backup starts by itself when it is due, while VS Code or your AI client is running. It copies only files that changed, and it reads back every file that it wrote. The newest 7 restore points are kept. The times on the page are in UTC.

**What is not in it:** the access keys for Team servers and the sign-ins to them. Sign in again after a restore.

**Restore.**

- Press **Restore a backup…** and choose a restore point.
- Choose an empty folder. coai never restores into the folder that is in use.
- Wait for the line that says how many files were restored. You may close the window in the meantime.
- Press **Change where your data lives…** and choose the restored folder. Put the new entry into your AI client, and restart it.
- Press **Continue this series here**, if the button is there, so that the next backups go on in the same place.

## whatCanGoWrong

![missing] The backup drive is not connected. The block says what failed and what to do.

**The last attempt failed.** The red line gives the reason, and the line below it the cure. Most often the drive is not connected, or it is full. The restore points made before are still good.

**"The folder … is saved, but the server has not read it yet."** If the page still says after a minute that no backup folder is chosen, switch on **Separate settings for each side** under **Setup**, **This side**, and choose the folder again. Or write the folder into `coai.backupDirectory` in the VS Code settings.

**The folder is on the same drive as the data.** coai warns you, because such a copy does not survive a broken disk. Choose another drive, or press **Use it anyway**.

**The folder is refused.** It must not be the data folder, a folder inside it, or a folder above it.

**The folder holds the backups of another installation.** Press **Continue this series here** only if that installation is gone, for example after you reinstalled the PC. Otherwise choose another folder.

**The MCP server does not know the backup.** It is too old. Update it on the same page.

**No extension can start any more.** The repository of coai has the scripts `scripts/backup/restore-by-hand.sh` and `scripts/backup/restore-by-hand.ps1`. They restore without coai.
