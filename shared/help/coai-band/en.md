<!-- words: band, line, status, strip, claude code, mod, plugin, phrases, buttons, above the prompt, turn off, COAI_BAND, setup-clients, failures, terminal -->
# The coai band in Claude Code

## whatItIs

A few lines of coai right above the prompt of Claude Code: your phrases as buttons, the questions that other models are answering now, and what went wrong lately.

![band] Drawing: the band above the prompt. Claude Code draws it in the terminal.

- **Phrases**: a button shows the beginning of the phrase. A press puts the whole text into the prompt box. Nothing is sent: you press Enter yourself.
- **Failures** of the coai server in the last 24 hours, in red.
- **Consultations** with `cons` and `consask` that are not finished. A line shows the folder and the branch. For `cons` it also shows the model, and every model has a line.

When there is nothing to show, there is no band.

## why

You see that another model is still thinking without leaving the terminal. And a phrase that you use many times a day is one press away.

## setup

Nothing, when the coai server is installed. The extension sets the band up by itself, when you first open the coai side bar, or run a coai command, after a start of VS Code. Start a new Claude Code session after that.

The band is a mod, a small add-on of Claude Code. It works on Linux and in WSL. On Windows itself it is not installed.

The phrases are the ones of the section **Phrases** in the coai side bar. Press **Edit phrases…** there to change them. Phrases in the settings of one project only are not shown. The band shows up to 30 phrases, and a phrase longer than 2000 characters is left out.

Without the extension, the command `coai-mcp --setup-clients` does the same. `coai-mcp` is the coai server. It is not in the `PATH` of your terminal: write its full path, which is the `command` of the entry `coai` in the settings of your AI.

## usage

There is nothing to do. The band asks coai every 5 seconds and changes by itself. With many lines it shows the first ones and then, for example, `+3 more`.

**To turn it off for a session**, start Claude Code with `COAI_BAND=0` in its environment:

`COAI_BAND=0 claude`

To keep it off, add `export COAI_BAND=0` to the start file of your shell, for example `~/.bashrc`.

**To remove it**, run `coai-mcp --setup-clients --remove`. This also takes coai out of the settings of your AIs. The extension puts everything back after the next start of VS Code, so `COAI_BAND=0` is the way to keep only the band away.

## whatCanGoWrong

When the band cannot read from coai, it shows one line with the reason, and keeps what it showed before.

- **“this coai-mcp is too old for the band”**: choose **Install the MCP server…** in the **…** menu of the coai side bar.
- **“no coai-mcp path in the mod config”**: run `coai-mcp --setup-clients`, then start a new session.
- **“setsid is missing”**: install the package `util-linux`.
- **“coai-mcp took longer than 3 s”**: the computer is busy. The band tries again by itself.

**There is no band at all.** There may be nothing to show. Add a phrase to see it. Also check that `COAI_BAND` is not `0`, and that the session started after the setup.

**A failure stays after you repaired it.** It goes away 24 hours after it happened. The band has no button to close it.
