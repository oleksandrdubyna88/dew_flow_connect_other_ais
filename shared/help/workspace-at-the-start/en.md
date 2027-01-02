# The workspace that comes back when VS Code starts

## whatItIs

The first row of **Saved sessions**, *When VS Code starts: …*, names the folder or workspace that coai opens by itself when VS Code starts with an empty window. Nothing is chosen until you choose.

## why

After the PC was switched on, VS Code can start with an empty window. The terminals of your sessions in WSL and on this computer belong to the workspace, so they come back only with it.

## setup

Press the row (or run **Choose the workspace that comes back when VS Code starts** from the command palette). The list holds the workspaces that were opened last in this VS Code, in a Windows window and in a WSL window; **Browse for a folder…** and **Browse for a workspace file…** name any other. **Nothing** switches it off. The choice stays on this PC. A workspace on an SSH host or in a container cannot be chosen.

## usage

Start VS Code. When its first window is empty, the chosen workspace opens in it, once. It opens in a new window instead when the empty one holds something of yours: an unsaved file, a tab other than Welcome, a terminal, or sessions that were open there. A second window, **Close Folder**, **Close Remote**, a reload and a new window that you open yourself never open it. When VS Code brings your last windows back by itself, and the first one has a folder, coai opens nothing.

## whatCanGoWrong

*… was not opened: … is not there*: the drive is not connected or the folder was moved. The choice stays; **Choose another** opens the list. When VS Code brings back an empty window together with a WSL or SSH window, the workspace may stay closed: coai cannot always tell this from a remote window that you closed. When the tooltip of the row says that coai cannot tell a start of this VS Code, nothing opens by itself. Questions of VS Code and Claude about trusting a folder stay with you.
