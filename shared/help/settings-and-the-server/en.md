<!-- words: settings, settings.json, server, reload, restart, next round, environment, variable, COAI_, config, default, not applied, data folder -->
# Under the hood: how a setting reaches the server

## whatItIs

The extension shows your settings, but the reviewing is done by `coai-mcp`, another program. So the extension writes your settings into the file `settings.json` in the coai data folder, and `coai-mcp` reads them there.

![file] Drawing: the file after two numbers in **Reviews › Limits** were changed.

## why

You change a number in Settings, and the next round uses it. You need not copy anything or restart your AI.

## setup

Nothing to set up. **Setup › MCP server** shows which data folder is used.

## usage

**When a change counts.** `coai-mcp` looks at the file each time your AI calls a tool. If the file is new, it reads it before it answers. A round that already runs keeps its old settings.

**What needs a restart of your AI client:** a new `coai-mcp` after an update, and a changed key in CredsForDevs. Both are read only at the start.

**What the file holds.** Only what differs from the defaults. If you set a number back to its default, its line disappears. Keys of vendors are never in it. Do not edit the file by hand: the extension writes it again.

**Variables of the AI client win.** In the config file of your AI client, the entry `coai` may have variables whose names begin with `COAI_`. Such a variable is stronger than the file. This is good for a machine without VS Code.

**Windows and WSL.** They can share one set of settings or have one for each side. The article about this side explains it.

## whatCanGoWrong

**You change a setting, and nothing happens.** Look at the entry `coai` in the config file of your AI client. If it has a variable for this setting, remove it and restart the client. An old config block may still have some.

**A notice says that the settings file could not be read, and every setting is at its default.** The file is broken, or the program may not open it. Change any setting: the extension then writes the file again. `coai-mcp` reads it at the next call.

**A notice says that the server could not understand some settings.** It runs without them. Most often `coai-mcp` is older than the extension. Update it in **Setup › MCP server**.

**Another window is busy writing the file.** `coai-mcp` keeps the last good settings and tries again at the next call.
