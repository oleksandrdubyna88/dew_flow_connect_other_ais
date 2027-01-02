<!-- words: band, line, status, strip, claude code, mod, plugin, phrases, buttons, above the prompt, turn off, COAI_BAND, setup-clients, failures, terminal -->
# The coai band in Claude Code

## whatItIs

A few lines of coai right above the prompt of Claude Code: your phrases as buttons, the questions that other models are answering now, and what went wrong lately.

![band] Drawing: the band above the prompt. Claude Code draws it in the terminal.

- **Phrases**: a press puts the whole text into the prompt box. Nothing is sent: you press Enter yourself.
- **Failures** of the coai server in the last 24 hours, in red.
- **Consultations**: one line for each model that is being asked now, by `cons` or `consask`. It shows the folder, the branch and the model.

When there is nothing to show, there is no band.

## why

You see that another model is still thinking without leaving the terminal. And a phrase that you use many times a day is one press away.

## setup

Nothing, when the coai server is installed. The extension sets the band up by itself, when you first open the coai side bar after a start of VS Code. Start a new Claude Code session after that.

The band is a mod, a small add-on of Claude Code. It works on Linux and in WSL. On Windows itself it is not installed.

The phrases are the ones of the section **Phrases** in the coai side bar. Press **Edit phrases…** there to change them. The band shows up to 30 phrases, and a phrase longer than 2000 characters is left out.

Without the extension, this command does the same:

`coai-mcp --setup-clients`

## usage

There is nothing to do. The band asks coai every 5 seconds and changes by itself. With many lines it shows the first ones and then, for example, `+3 more`.

**To turn it off for a session**, start Claude Code with `COAI_BAND=0` in its environment:

`COAI_BAND=0 claude`

To keep it off, put `export COAI_BAND=0` into the start file of your shell.

**To remove it**, run `coai-mcp --setup-clients --remove`. This also takes coai out of the settings of your AIs. The extension puts everything back after the next start of VS Code, so `COAI_BAND=0` is the way to keep only the band away.

## whatCanGoWrong

When the band cannot read from coai, it shows one line with the reason, and keeps what it showed before.

- **“this coai-mcp is too old for the band”**: update the server in the coai side bar.
- **“no coai-mcp path in the mod config”**: run `coai-mcp --setup-clients`, then start a new session.
- **“setsid is missing”**: install the package `util-linux`.
- **“coai-mcp took longer than 3 s”**: the computer is busy. The band tries again by itself.

**There is no band at all.** There may be nothing to show. Add a phrase to see it. Also check that `COAI_BAND` is not `0`, and that the session started after the setup.

**A failure stays after you repaired it.** It goes away 24 hours after it happened. The band has no button to close it.
