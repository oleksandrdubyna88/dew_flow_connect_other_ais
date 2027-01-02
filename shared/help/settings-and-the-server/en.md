<!-- words: settings, settings.json, server, reload, restart, next round, environment, variable, COAI_, config, default, not applied, data folder -->
# Under the hood: how a setting reaches the server

## whatItIs

The extension shows your settings, but the reviewing is done by `coai-mcp`, another program. So the extension writes your settings into the file `settings.json` in the coai data folder, and `coai-mcp` reads them there.

![file] Drawing: the file after two numbers in **Reviews › Limits** were changed.

## why

You change a number in Settings, and the next round uses it. You need not copy anything or restart your AI.

## setup

Nothing to set up. **Setup › MCP server** shows the data folder of this VS Code window.

## usage

**When a change counts.** `coai-mcp` looks at the file each time your AI calls a tool. If the file has changed since the last look, it reads the new settings before it answers. A round that already runs keeps its old settings.

**What needs a restart of your AI client:** a new `coai-mcp` after an update, a changed key in CredsForDevs or a changed **CredsForDevs config key**, and another data folder. These are read only at the start.

**What the file holds.** Only what differs from the defaults, and the version of the extension that wrote it. If you set a number back to its default, its line disappears. The API keys of vendors are never in it, only the CredsForDevs config key. Do not edit the file by hand: the extension writes it again.

**Variables of the AI client win.** In the config file of your AI client, the entry `coai` may have variables whose names begin with `COAI_`. Such a variable is used instead of the same setting in the file. This is good for a machine without VS Code.

**Windows and WSL.** They can share one set of settings or have one for each side. You choose that in **Setup › This side**.

## whatCanGoWrong

**You change a setting, and nothing happens.** Look at the entry `coai` in the config file of your AI client. If it has a variable for this setting, remove it and restart the client. An old config block may still have some.

If there is none, the program may read another folder. Ask your AI to call the tool `providers`: its answer names the settings file. Compare it with the data folder in **Setup › MCP server**. If they differ, copy the config block again, paste it, and restart the client.

A third reason is an old window. If a notice offers **Reload Window**, press it.

**A notice says that the settings file could not be read, and every setting is at its default.** If the file is damaged, change any setting: the extension then writes it again. If a program has no right to open it, correct the rights of the file first. `coai-mcp` looks again at the next call.

**A notice says that the server could not understand some settings.** It runs without them. Most often `coai-mcp` is older than the extension. Update it in **Setup › MCP server** and restart the AI client. If it is new, the notice names the value to correct.

**The extension says that it could not write the settings.** Another window may hold the file, or you may not write in the folder. Close the other window or correct the rights, then press **Try again**.
