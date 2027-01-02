# Under the hood: how a setting reaches the server

## whatItIs

What you set in the Settings tab is written into a file in the server's own data directory, and the server re-reads that file whenever it changes.

## why

Settings used to reach the server only inside the pasted config block, which made every change to a threshold a chore: copy the block, find the client config, paste, restart. And then they applied only at startup — a gap invisible from both ends, because the panel saves instantly and says so.

## setup

Nothing to set up. A change in the Settings tab is in effect for the NEXT round; there is no restart and nothing to re-paste.

## usage

A variable set in your assistant's own config still outranks the file — a variable there is more specific than a file any window may rewrite.

Only what DIFFERS from the defaults is written, so returning a setting to its default removes it from the file rather than pinning it.

Separate settings for each side: one machine can hold several working environments - a local window and one or more WSL distros - and VS Code hands the SAME settings file to all of them. Turn on **Separate settings for each side**, in Settings → This side, and each side keeps its own values, seeded from what it had at that moment, so nothing changes until you edit something. For one person working for two companies on one machine that is a different proxy, a different CLI path and a different vault key per side. Your text size and help language stay shared, because they belong to you rather than to the work.

The sides this profile has been used on: every window stamps its side once a day — Windows, or WSL / Linux for a WSL distro or a remote host — and Settings → This side lists them with the day each was last seen, and a **Forget** button for a side you no longer use; a side not seen for 90 days is forgotten on its own. Once a Windows side and a WSL / Linux side have both been seen, a path setting — a CLI path, a consask folder, a watched data folder — can hold one path for each, and **Path fields per side** decides it: *Automatic* (two fields once both sides have been seen), *Always two* or *Always one*. That switch is yours rather than a side's, so every window reads the same value, and *Export settings* never carries it.

A reviewer's CLI path belongs to the side that saved it: `C:\tools\codex.cmd` saved in a Windows window is the Windows side's, and a WSL window keeps running its own `/usr/local/bin/codex` rather than being handed the Windows one. Emptying the field means *look the CLI up on PATH* on that side. Once both sides are known (or with *Always two*), Settings → Models shows two CLI-path fields: this side's first, labelled **This side — Windows** (or *This side — WSL / Linux* with the distro's name), then the other side's in a box of its own whose title names that side and the day it was last seen — *Used by the server on that side. This window does not check it.* You type it as text (there is no browsing: this window cannot see that disk), and a path spelled for this side's own system is refused beside the box. With **Separate settings for each side** on, the other side's CLI path and its folder box are not shown: this side's settings are its own, and that side never reads them — *This side keeps its own settings — set the other side's value from a window on that side.* A shared path spelled for this side's system is not shown as the other side's either: that box stays empty, with a note that the other side looks its CLI up on PATH. consask's folders are listed the same way — this side's, the other side's (type one in, then press Enter) and *Both sides / unclear* — and so are the watched data folders on Setup › MCP server, which also shows the other side's data directory read-only: change it from a window on that side. While a previously saved CLI path is missing, **Restore** sits beside the field too. One limit while two versions of this extension are in use (a WSL remote installs its own copy, which can lag behind): an older copy reads only the one shared path — the one the side that saved last left there — and when it saves, the other side's own path is dropped, so that side looks its CLI up on PATH until you set it again. A window of this version then says so once, naming the previously saved value, with **Restore** to put it back — it never restores on its own. Update the extension on both sides.

## whatCanGoWrong

A half-written file leaves the last good configuration in place. A torn read that produced an empty vendor list would fail every reviewer and then report a panel that agreed with itself.
