<!-- words: tmux, session, terminal, resume, attach, reconnect, ssh, server, wsl, creds, restart, reboot, continue, conversation, workspace, startup, empty window -->
# Saved sessions: your Claude Code sessions, one press away

## whatItIs

A list of your Claude Code sessions that run in `tmux`, on this PC, in WSL or on a server. One press opens a session in a terminal again, also after a restart of VS Code or of the PC.

The list is the view **Saved sessions** in the ConnectOtherAIs side bar. It groups the sessions by machine, then by the user of that machine.

![tree] Drawing: the view Saved sessions. The first row is the workspace that opens by itself. An excluded session is grey.

Two words that this page uses:

- A **tmux session** is a terminal that lives on the machine itself. It goes on when your window is closed or the connection is lost.
- **CredsForDevs** is a separate VS Code extension that keeps your servers and their passwords. coai asks it to open the connection, and never sees the password.

## why

You work with several Claude sessions, some of them on servers. After a restart you would have to find each machine, connect, and remember which conversation ran there. Here each of them is a row with a button.

## setup

- **A session in WSL or on this PC** needs `tmux` and Claude Code there, and nothing else.
- **A session on a server** needs the CredsForDevs extension. Open its vault, and open the entry of the host to agents there. The server needs `tmux` and Claude Code.

**A new session.** Press **+** in the title of the view, or run **New saved session...** from the command palette.

- Choose where it runs: a local target, or a host from creds.
- For a local target, choose **New tmux session…**, or a session that runs already, to add it to the list. Adding starts nothing.
- Give the session a name: letters, digits, `_` and `-`.
- Paste the id of an earlier Claude session, or leave the box empty for a new one.

creds may ask you to allow the connection. A new session gets its row after its terminal has stayed open for 15 seconds.

**The workspace that comes back.** The terminals of local sessions belong to a VS Code workspace. After the PC was off, VS Code can start with an empty window, without them. Press the first row, **When VS Code starts**, or run **Choose the workspace that comes back when VS Code starts**. Choose a workspace from the list, or **Browse for a folder…**, **Browse for a workspace file…** or **Nothing**. coai opens it once at the start of VS Code, when the first window is empty. If that window already holds a file or a terminal of yours, the workspace opens in a new window.

## usage

Move the mouse over a row to see its buttons.

![resume] Drawing: resuming a session. Press Resume on its row, a terminal opens, and the conversation goes on.

- **Attach to the saved session** opens its terminal. If the `tmux` session no longer runs, a new one is made under the same name.
- **Resume the Claude session** does the same, and a new `tmux` session goes on with the earlier Claude conversation, when coai knows its id. If `tmux` still runs, you are only attached to what is there.
- **Resume the sessions under this row** stands on a machine and on a user. It resumes them one after another, and you can cancel it. It skips the ones that are open here or excluded.
- **Exclude from resume all** takes a session out of that. **Include in resume all** puts it back. Resume on its own row always works.

Press the right mouse button on a session for two more:

- **End the tmux session** stops every program in it, Claude Code too. Unsaved work is lost. The row stays.
- **Remove the session** ends the `tmux` session and removes the row. Both ask you first. An entry of creds is never deleted by coai: remove it in creds.

**Refresh the saved sessions**, in the title of the view, reads the list from creds again. When a row says that it waits for your answer in creds, answer the dialog there, or press **Cancel the wait for creds** on that row.

**When the connection to a server is lost**, coai attaches the session again by itself, up to 10 times. After a reload or a restart of VS Code it attaches the server sessions that were open in this window. VS Code itself brings back the local terminals.

## whatCanGoWrong

**A session is not in the list.** Only sessions saved in creds, and those made or added here, are listed. Add a local one with **+**. For a server, press **+**, choose the host and type the name of the running session: you are attached to it.

**“Nothing is opened to agents in creds yet”.** In creds, open the host entry to agents, then refresh the view.

**“The creds MCP was not found”.** Install the CredsForDevs extension, run **Install the MCP Server…** there, then refresh the view. Local sessions work without it.

**“host not found on this machine”.** The list travels with the settings sync of VS Code, so it can show a host that this PC does not have. Open that host in creds, or remove the row.

**Resume says that no Claude session id was found.** coai does not know which conversation ran there, so it opened the session without one. Close Claude if it runs there, run `claude --resume` in the terminal and choose the conversation.

**The session ended with an exit code.** coai does not attach it again by itself. The message names the cause, for example that `claude` or `tmux` is not installed there.

**The workspace was not opened.** The drive is not connected, or the folder was moved. Your choice stays: press **Choose another**. A workspace on a server or in a container cannot be chosen. If VS Code opened a window with a folder by itself, coai opens nothing.
