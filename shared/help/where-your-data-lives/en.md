<!-- words: data, folder, data directory, database, history, disk, NAS, network drive, reinstall, move, delete, one folder, two folders, empty list, COAI_DATA_DIR, side name -->
# Where your data lives, and how to move it

## whatItIs

coai keeps everything that it remembers in one folder, the data folder: the database of review rounds, the sessions, your chats with their pictures, your own prompt texts, the costs and the logs.

![places] Setup, MCP server: the folder of this window, and who writes into which folder. Here Claude Code uses another folder than the window.

If you choose nothing, the folder is `%LOCALAPPDATA%\coai-mcp` on Windows and `~/.local/share/coai-mcp` elsewhere.

## why

The default folder is on the system disk. When you reinstall the system, your history is gone. On a second drive or a network drive it stays. After a new install you choose the same folder, and every round is there again.

## setup

When you install the MCP server for the first time, coai asks where to keep the data. You can change it later. Open the Settings page at **Setup**, then **MCP server**. The same actions are in the command palette.

- **Change where your data lives…** makes this window use another folder. It copies nothing. Choose it when that folder already holds your history, or to go back to the default folder.
- **Move what is here to another folder…** copies your history to an empty folder, checks the copy, and then uses the new folder. In the palette it is **Move your data to another folder**.
- **Use one folder…** is for the case in the picture: this window and Claude Code use two folders. In the palette it is **Use one data folder with Claude Code**.

The folder is kept for each side of your PC in `coai.dataDirectory`, because Windows and WSL use different paths for the same folder. If two sides use one folder, give each a name in `coai.dataSide`. Each then has its own part in that folder. Otherwise leave the name empty. `COAI_DATA_DIR`, if somebody set it on this PC, wins over the setting.

**After a change, tell your AI client.** The MCP server takes the folder from the `coai` entry of your client. coai puts the right entry on the clipboard. Paste it into the client, restart the client, and reload your VS Code windows.

## usage

**Move your data.**

- Let running reviews finish, and close your AI client.
- Press **Move what is here to another folder…** and choose an empty folder.
- coai shows how many rounds and sessions it will copy. Press **Copy it**.
- It compares the new folder with the old one. Only when both are the same does the window change to the new one.
- Paste the new entry into your AI client, restart it, and reload your VS Code windows.

Nothing is deleted by a move. Sign-ins to Team servers and the Claude keys for jobs stay behind: they belong to the PC that made them. Jobs that are not finished stay behind too.

**Delete the old folder.** Restart every AI client first, so that nobody writes into it. Look whether your history is in the new one. Then press **Delete the old folder…** on the same page, or run **ConnectOtherAIs: Delete the old data folder**. coai asks once more. It refuses if the copy was not checked, if something was written into the old folder after the copy, or if your backup is inside it. It refuses too if this window or the saved settings of this side still use the folder. It cannot see your other VS Code windows, so reload them all first. If WSL, an SSH machine or another PC uses the same folder, choose another folder there first. It knows only moves made on this side, and none made with version 3.7.0 or older. Delete the folder of such a move yourself.

**Use one folder with Claude Code.** Close the chats of coai and press **Use one folder…**. coai copies the chats of this window into the folder of Claude Code, checks each file, and then changes the setting. It overwrites nothing and deletes nothing. Reload your VS Code windows afterwards. The rounds of the old folder are not copied. You can still read them: choose the old folder above the list in **Show review rounds**.

## whatCanGoWrong

**The list of rounds is empty, but your AI says that it reviews.** The window and the server use two folders. Look at **Where the data is** on the page **MCP server**, and press **Use one folder…** if the button is there.

![missing] A chosen folder that was not found is marked in red, and the tabs count it.

**The folder is red.** You chose it, and it is not there: a drive is not connected, or the path is wrong. coai does not create it, and the server refuses its tools until the folder is back. Connect the drive, or choose another folder. Then restart your AI client.

**"… still running against this folder."** coai does not move a folder while a reviewer writes into it. Let the round finish, and start the move again.

**The new folder is refused.** It already holds a history, or it is inside the old folder or above it. Choose an empty folder somewhere else. To go on with a history that is already there, use **Change where your data lives…**.

**The side name is refused.** It may have lower-case Latin letters, digits, dot, dash and underscore.
