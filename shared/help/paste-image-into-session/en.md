<!-- words: screenshot, picture, clipboard, image, paste, terminal, ssh, wsl, tmux, png, attach a picture -->
# Paste an image into a Claude session

## whatItIs

A button that sends a screenshot from your clipboard to Claude Code, also when Claude runs on a server or in WSL. Claude shows it as `[Image #1]`.

![paste] Drawing: the button in the title bar of the terminal panel, and the image in the input line of Claude Code.

## why

Claude Code on a server cannot see the clipboard of your computer, so its own paste key finds no image there. Without the button you would copy the file to that machine by hand and type its path.

## setup

The terminal must be a session of the view **Saved sessions**, opened with Attach or Resume.

- **A session in WSL** needs nothing more.
- **A session on a server** needs a version of CredsForDevs that can take an image. If yours is too old, coai says so, and nothing is sent.

The button works in a VS Code window on Windows, and in a WSL window of that computer.

## usage

- Take a screenshot, or copy one picture file: PNG, JPEG, GIF or WebP.
- Click into the terminal of the session.
- Press **Paste image into Claude session** in the title bar of the terminal panel, or `Ctrl+Shift+Alt+V`. The command palette has it too.
- Add your words and press Enter yourself. coai does not send the message.

For a server, creds may ask you to allow it.

**How large it may be.** An image over 3 MB is sent as a JPEG. It is refused if the JPEG is over 3 MB too, or if the copied file is over 32 MB. A WebP image over 3 MB is refused, because Windows cannot convert it.

**Where the image is kept.** It is a file in the folder `.coai-images`, in the home folder of the user of the session. Only that user can read it. Each new image removes the ones that are older than a day. Delete the folder to remove them sooner.

## whatCanGoWrong

**“This terminal is not a saved session of coai”.** Open the session from the view **Saved sessions**, and press the button there. A Claude Code that runs on your own computer takes an image with its own paste key.

**“coai cannot say for certain which saved session this terminal shows”.** The tab was renamed, the host was changed in creds, or the window was reloaded. Close the terminal and attach the session again. The session itself goes on.

**“creds could not be read”.** Open the CredsForDevs window, unlock the vault, and try again.

**There is only a path, and no image.** Claude Code does not run in this terminal, so the path is plain text. Delete it, start Claude Code, and press the button again.
