<!-- words: WSL, Windows, side, two systems, distro, remote, separate settings, per side, path, folder, CLI path, watched folders, other installation, shared settings, company -->
# Windows and WSL on one PC: settings for each side

## whatItIs

A side is one place where VS Code runs its extensions: Windows itself, one WSL distro, or a remote computer. This page decides whether your sides share their coai settings, and how many path fields you see.

![this-side] Setup, This side: the switch, the sides that were used, and how many path fields are shown.

## why

VS Code gives one settings file to every window on your PC. That is comfortable until the sides need different things. You may work for two companies, or a program may be in `C:\tools` on Windows and in `/usr/local/bin` in WSL.

## setup

Open the Settings page at **Setup**, then **This side**.

**Separate settings for each side** is off at first: all sides share one set. Switch it on, and this side keeps its own values from then on: models, roles, gates, limits, keys, advice, backup. At that moment it takes over what it had, so nothing changes until you change something. Switch it on once; it counts for every side. If you switch it off and on again, a side finds its own values again.

Text size, text tone, the language of the help, phrases and chat prompts stay shared.

**Path fields per side** has three choices:

- **Automatic**: two fields, one for Windows and one for WSL / Linux, as soon as both were seen in the last 90 days.
- **Always two**.
- **Always one**.

The settings behind them are `coai.perSideSettings` and `coai.pathFieldsPerSide`.

## usage

**See your sides.** Every window writes its side into the list once a day. A side that was not seen for 90 days leaves the list by itself. **Forget** takes one out now; it deletes no settings and no data.

**Give each side its own path.** With two fields, a model card shows the path for this side first and the path for the other side in a box below it. Type the other one as text: this window cannot look at that disk. An empty field means that the side looks for the program by itself.

![two-fields] The part Connection of a model card with two path fields, seen from a WSL window.

**Three values are always separate**, whatever the switch says: the data folder, the name of the side in it, and the backup folder.

**See the other side's numbers.** `coai.alsoWatchDataDirectories` is a list of data folders that belong to other sides or installations. This window only reads them. The state of their consultants and the number of their rounds then stand beside yours. Write the list in the VS Code settings, each folder as this side sees it. An example for a Windows window: `\\wsl.localhost\Debian\home\alex\.local\share\coai-mcp`. The page **Setup**, **MCP server** shows the list.

## whatCanGoWrong

**A path is refused beside its field.** It is written for the other system, for example `C:\tools` in the field for WSL / Linux. Put it into the field of the other side.

**The field for the other side is not there.** Either that side was not seen in the last 90 days, or **Separate settings for each side** is on. In the second case, open a window on that side and set it there.

**The other side runs an old program after you saved a path.** The extension is installed separately on each side, and an older one knows only one path. Update the extension on both sides.

**A watched folder is red.** It was not found. Connect the drive, or start the WSL distro. Otherwise take the folder out of the list.
