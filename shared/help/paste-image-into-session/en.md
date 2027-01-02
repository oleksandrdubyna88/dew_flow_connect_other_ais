# Paste image into Claude session: the picture icon in the terminal title bar

## whatItIs

The button **Paste image into Claude session** (the picture icon right after **AI accounts and usage** in the title bar of the terminal panel, in a window on Windows; also in the command palette, and Ctrl+Shift+Alt+V while the terminal has the focus) takes the image from the clipboard of your computer, stores it on the machine where the saved session of the active terminal runs, and pastes its path into Claude Code, which shows it as `[Image #1]`. Enter is not pressed: add your words and send the message yourself.

## why

Claude Code on a server, or in tmux inside WSL, cannot see the clipboard of your computer, so its own paste key finds no image there. Without the button you would copy the file to the machine by hand and type its path.

## setup

The terminal must be a session from the **Saved sessions** view, opened with Attach or Resume. A session in a WSL distro of this computer needs nothing more. A session on a server goes through CredsForDevs and needs a creds version that can take an image; with an older one the button says so before it reads the clipboard, and nothing is sent. creds may ask for your consent.

## usage

Take a screenshot or copy ONE picture file (PNG, JPEG, GIF or WebP), click into the terminal of the session, and press the button. An image over 3 MB is sent as a JPEG. It is refused when that is over 3 MB too, when it is a WebP image over 3 MB (Windows cannot convert it), or when the copied file is over 32 MB.

The image is a private file in the folder `.coai-images` of the home of the session's user: only that user can read it. Each new image first removes the ones older than a day, and nothing else removes them: an image stays until you send another one a day or more later. Delete the folder when you want it gone sooner. No other copy is written: with a WSL session the file is in that distro, and nothing is saved on the Windows side.

## whatCanGoWrong

*coai cannot say for certain which saved session this terminal shows*: the tab was renamed, the host entry in creds was changed after the tab was opened, or the window was reloaded. Close the terminal and attach the session again; the tmux session keeps running. When Claude Code is not running in the terminal, the path is only text at the prompt: delete it. On macOS and Linux, and in a Remote-SSH window, the clipboard cannot be read.
