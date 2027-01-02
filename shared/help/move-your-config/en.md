<!-- words: export, import, settings file, new PC, new computer, colleague, share settings, copy settings, JSON, transfer, restore settings, undo import -->
# Export config and Import config: take your setup with you

## whatItIs

**Export config** writes your coai settings and your own prompt texts into one file. **Import config** reads such a file on another PC and applies it.

![menu] Drawing: the ⋯ menu in the title bar of the coai sidebar. Export config and Import config stand in it.

## why

You choose models, limits, roles and prompts over weeks. On a new PC, or for a colleague, you do not want to do that again by hand.

## setup

Nothing. The file is plain JSON. You can read it, keep it in a repository, or send it.

## usage

**To export:** press **⋯** in the title bar of the coai sidebar, then **Export config**. Or run **ConnectOtherAIs: Export config** from the command palette. Choose where the file goes. It holds the settings that differ from the default, and every prompt text that you wrote.

**To import:** choose **Import config** in the same menu, or run **ConnectOtherAIs: Import config**, and choose the file. Before anything changes, coai asks you. It says:

- how many settings and prompt texts it will apply
- how many prompt texts of yours it will replace
- what it will not apply, and why
- which models need a key that is not on this PC.

![question] Drawing: the question before an import. Nothing has changed until you press Import.

Settings that the file does not name stay as they are. If the file brings models, they replace all of your models. Therefore coai first saves your present setup in the folder `config-backups` of the data folder, and the question names that file. Import it to get your models back.

**These things never travel:**

- the access key of CredsForDevs, and everything that is not a setting, such as sign-ins
- paths of this PC: the data folder, the backup folder, the watched folders, the folders that consask may read, and the path of every program
- choices for this PC only, such as how often it backs up
- the settings of one side, if each side has its own. Only the shared values are exported.

A program path that you already have on this PC is kept when you import.

## whatCanGoWrong

**"This is not a ConnectOtherAIs config file."** The file was not made by **Export config**, or somebody edited its beginning.

**The file is of another version.** Export it again with the same version of the extension, or update this one.

**A setting was not applied.** This version does not know it, or its value has the wrong type. The question names it; the rest is applied.

**The import stopped in the middle.** Everything that it had changed is put back. If something could not be put back, the message names it.

**A model fails after the import.** Its key is not on this PC. Add the key in CredsForDevs, and look at **Setup**, **Vendor keys**.
