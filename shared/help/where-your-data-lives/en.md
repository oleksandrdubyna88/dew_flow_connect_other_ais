# Where your data lives, and how to keep it

## whatItIs

One folder holds everything this product remembers: the rounds database, the sessions, your chats and their pictures, the prompts you edited, the spending ledger and the audit records. By default it is `%LOCALAPPDATA%\coai-mcp` on Windows and `~/.local/share/coai-mcp` elsewhere. The **Setup › MCP server** tab of Settings names the folder this window is reading.

## why

A default folder lives on the system drive, and a system drive is the thing you reformat. Point the folder at a network drive or a NAS instead and your history outlives the operating system on top of it: reinstall, install the MCP server again, choose the same folder, and every round you have ever run is still there. The same folder can also be shared by a Windows window and a WSL one on the same machine.

## setup

Installing the MCP server asks, the first time on each side of a machine: keep the default folder, or choose one. Choosing a folder that already holds a database ADOPTS it — that is the point, and it is how a reinstalled machine picks its own history back up. You can also set where your data lives yourself in Settings, as `coai.dataDirectory`, and a name for this installation inside it as `coai.dataSide`. Both are kept per side of the machine, because the same NAS is `Z:\coai` in a Windows window and `/mnt/z/coai` in a WSL one. Afterwards the **Setup › MCP server** tab of Settings carries **Change where your data lives…** and **Move what is here to another folder…**, and the command palette has the same two entries.

## usage

A server only learns the folder from the client entry that starts it, so the block *Install the MCP server…* copies to your clipboard carries it for you: paste it once, restart your assistant, and both halves are reading the same place.

Give a side a name when two installations share one folder, and each keeps its own database, sessions and sign-ins inside it. Leave it empty when only this installation uses that folder.

**Data folders of other installations** — the setting `coai.alsoWatchDataDirectories` — name the folders of the other side of a machine (a Claude Code session inside WSL, say) that this window also reads: its consultants’ health and its rounds’ counts appear beside your own, read-only, and nothing is written there.

## whatCanGoWrong

The panel and the server can end up reading different folders — that is what an empty rounds list means while your assistant says it is reviewing. The MCP server tab names the folder THIS WINDOW reads and hands over the two lines that make a server agree with it.

A side name may contain lower-case letters, digits, dot, dash and underscore. Anything else is refused rather than quietly ignored, and the server will not start on it: falling back to the shared folder would put every installation on one database, which is the opposite of what a side is for.

Moving a folder that already has things in it is a copy you make while nothing is running, and it is more than the database — the sessions, the chats and their ledgers, the prompts you edited, the spending ledger and the audit records and the logs all move with it — with one exception: if you have given this installation a side name, the server writes its logs to the folder ABOVE the side, so a move cannot reach them and says so before it starts. Leave the scratch worktrees and the sign-in tokens behind: a token belongs to the side that made it.

**Move your data to another folder** — the button **Move what is here to another folder…** in the same tab — does that copy for you: it refuses while anything is still writing, refuses a folder that already holds a history of its own, copies, and then reads the new folder back and compares it with the old one before pointing this window at it. It deletes nothing. **Delete the old data folder** is a separate action, and it stays refused until a move has checked out — a copy that did not verify is a copy whose old folder may be the only place something still exists.

**A data folder you NAMED that does not exist is red** — in **Setup › MCP server**, counted on the Setup tab, and said at every window start with **Open in Settings** — and nothing creates it: not the notice, not the settings file the extension writes for the server, not a chat or a ledger. Nor does the MCP server: **Check** on the Cons tab and on Models is not started — it says the folder is missing and that nothing was sent — the server's own actions that write (collecting bugs, deciding and uploading pairs, probing an API key) stop at once and name the folder, and an MCP client that starts the server while the folder `COAI_DATA_DIR` names is missing gets a server that answers but refuses every tool with that folder's name: restore it, then restart the MCP server. A folder the disk will not describe — a sleeping share, a refused read — is never treated as missing. Until the folder is there the server keeps reading its previous settings file, and what this window would have written down is kept in its memory only — **Notifications** lists it and says it is held in this window’s memory. Make the folder, mount the drive, or point `coai.dataDirectory` elsewhere, and the writes resume within seconds. The default folder is never red: it is created the first time it is needed, and so is a side folder inside a folder that exists.

**One folder for the window and Claude Code.** **Where the data is**, on the MCP server tab of Setup, names every place with its folder and its newest round. When this window and Claude Code use two folders, **Use one folder…** copies the chats of the window into the folder of Claude Code, checks every copy, and then changes the setting. Nothing is overwritten and nothing is deleted; the rounds of the old folder stay there and can still be read on the Review rounds page. It changes nothing while a chat is open in a window: close the chat and press again.
