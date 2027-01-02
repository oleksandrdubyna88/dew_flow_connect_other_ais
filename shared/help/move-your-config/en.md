<!-- words: export, import, settings file, new PC, new computer, colleague, share settings, copy settings, JSON, transfer, restore settings, undo import -->
# Export config and Import config: take your setup with you

## whatItIs

**Export config** writes your coai settings and your own prompt texts into one file. **Import config** reads such a file on another PC and applies it.

![menu] Drawing: the ⋯ menu in the title bar of the coai sidebar. It lists Export config and Import config.

## why

You choose models, limits, roles and prompts over weeks. On a new PC, or for a colleague, you do not want to do that again by hand.

## setup

Nothing. The file is plain JSON. Read it before you send it: your prompt texts are in it word for word.

## usage

**To export:** press **⋯** in the title bar of the coai sidebar, then **Export config**. Or run **ConnectOtherAIs: Export config** from the command palette. Choose where the file goes. It holds the settings that differ from the default, and the prompt texts that you wrote, except the one for the Codex coder.

**To import:** choose **Import config** in the same menu, or run **ConnectOtherAIs: Import config**, and choose the file. Before anything changes, coai asks you. It says:

- how many settings and prompt texts it will apply
- how many prompt texts of yours it will replace
- what it will not apply, and why
- which models need a key, if that key is not on this PC or coai cannot tell.

![question] Drawing: the question before an import. Nothing has changed until you press Import.

Settings that the file does not name stay as they are. If the file brings models or consultants, they replace all of yours. So when you press **Import**, coai first saves your present setup in the folder `config-backups` of the data folder. The question names that file. Import it to get your models back. Prompt texts that the import added stay.

**These things never travel:**

- the access key of CredsForDevs, and everything that is not a setting, such as sign-ins
- paths of this PC: the data folder, the backup folder, the watched folders, the folders that consask may read, the homes of Vibe and Kimi, and the path of every program
- choices for this PC only, such as how often it backs up
- the settings of one side, if each side has its own. Only the shared values are exported, and an import does not change the values of a side.

A program path that you already have on this PC is kept when you import.

## whatCanGoWrong

**"This is not a ConnectOtherAIs config file."** The file was not made by **Export config**, or its first lines were changed.

**The file is of another version.** It was made by a newer extension. Update the extension here.

**A setting was not applied.** This version does not know it, its value has the wrong type, or it is a path that never travels. The question names it; the rest is applied.

**The import stopped in the middle.** Everything that it had changed is put back. If something could not be put back, the message names it.

**A model fails after the import.** Its key, its sign-in or its program is not on this PC. Add the key in CredsForDevs and restart your AI client, or sign in with the program of that model.
