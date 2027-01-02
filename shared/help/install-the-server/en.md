<!-- words: install, setup, server, coai-mcp, binary, config block, mcpServers, register, claude.json, config.toml, update, version, uninstall, remove, restart, exit code -->
# Start here: install the MCP server

## whatItIs

The reviewing is done by `coai-mcp`, a small program that your AI assistant starts and talks to. This extension is the screen for it. Until `coai-mcp` is installed, nothing is reviewed.

coai has two halves, and each has its own version: this extension, and `coai-mcp`. The extension is updated by VS Code. `coai-mcp` is updated by a button in this extension.

## why

A review runs for minutes, starts the tools of other vendors, and must not end when you close the window. So it runs in a program of its own.

## setup

**Install.** Open **Settings**, the gear at the top of the ConnectOtherAIs sidebar, then **Setup › MCP server**. Press **Install coai-mcp**. The command **ConnectOtherAIs: Install the MCP server…** does the same; it is also in the `⋯` menu of the sidebar.

![menu] Drawing: the ⋯ menu of the ConnectOtherAIs sidebar.

The first time, coai asks where to keep its data. The default folder is a good answer. The download is checked against its published checksum. The file goes into the extension's own storage, not onto your `PATH`.

**Register.** coai registers `coai-mcp` by itself in the AI clients that it finds on this machine. It does this once in each VS Code window, when you first open the coai sidebar or run a coai command, and again after an install or an update.

- Claude Code: the entry `coai` in `~/.claude.json`, for all your projects. coai also adds a hook, so that other models may answer a question of Claude Code before it reaches you. On Linux, WSL and macOS it adds the coai band, a small status view inside Claude Code.
- Codex: the entry `coai` in `~/.codex/config.toml`.
- Antigravity and other clients are not written. Register those by hand.

Other entries in these files stay as they are. A copy of each file is made before every change.

**Restart the AI client.** It reads its list of servers only when it starts.

**Register by hand.** An install puts a config block on your clipboard. **ConnectOtherAIs: Copy the MCP config block** copies it again. Paste it once into the config file of your client. In `.mcp.json` of a project it fits as it is. In `.vscode/mcp.json` the outer name must be `servers`, not `mcpServers`.

## usage

**Setup › MCP server** says which version is installed and which one is published. If a newer one is published, there is a button **Update coai-mcp**. coai looks for a new version at most every half hour; **Check again** looks now. The first time you use coai in a window, a notice also offers **Install it** if there is a newer version.

![server] A newer version is published: the button updates it.

The table **MCP clients** on the same page shows where `coai` is registered. It looks at Claude Code for this machine, Claude Code for this project, and VS Code for this project. Claude Code can keep an entry for one project in two places: in `.mcp.json` of the project, and under `projects` in `~/.claude.json`. Codex is registered too, but it is not in the table.

![clients] The table of the clients. The first row warns about an entry for one project inside `~/.claude.json`.

After an update, restart the AI client. Until then it runs the old version.

**In a terminal.** The program can show and undo the registration itself. In these commands, write the full path of the program instead of `coai-mcp`. You find the path in the config block, after `command`. Use a normal terminal, not one inside Claude Code.

- `coai-mcp --setup-clients --dry-run` shows what would change and changes nothing.
- `coai-mcp --setup-clients --remove` takes the entries of coai out. The extension puts them back the next time you use coai in a new window. To be rid of them, uninstall the extension first.
- `coai-mcp --setup-clients --restore latest` brings the entries back as they were before the last change. An entry that was changed since then is left alone.

Windows and WSL are two sides of one PC. Each side has its own `coai-mcp`: install it in a window of each side that you use.

## whatCanGoWrong

**The assistant does not list the coai tools.** Restart it. If that does not help, look at the table **MCP clients**. An entry for one project wins over the entry for the machine. If it names an old path, correct or delete it, in `.mcp.json` or under `projects` in `~/.claude.json`.

**A notice says that coai-mcp could not set up an AI client.** It names the client and the reason. Correct that, then reload the window and open the coai sidebar: coai tries again.

**The update says that the file is in use.** A running AI client holds `coai-mcp` open on Windows. Quit the client, then press the button again.

**An install ends, but no config block was copied.** The data folder could not be saved. Run **ConnectOtherAIs: Change where your data lives** and choose a folder, then copy the block.

**The page says that the published version could not be read.** GitHub did not answer. An installed version goes on working. Without an installed one, the install button comes only after GitHub answers. Press **Check again** later.

**The page says that coai-mcp could not report its reviewers.** Then no card on **Models** can say whether its model would run. An update usually cures it.

**There is no build for this platform.** Builds exist for Windows, Linux and macOS, each for `x64` and `arm64`. On any other system the install stops and says so.
