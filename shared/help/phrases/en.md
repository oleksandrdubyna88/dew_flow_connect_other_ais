<!-- words: clipboard, button, snippet, sentence, copy, paste, retype, prompt -->
# Phrases: the sentences you stopped retyping

## whatItIs

A list of sentences you keep. Each one is a button in the **Phrases** section of the coai sidebar. Press it, and the sentence is on the clipboard.

![section] The Phrases section. Each button copies its own sentence; the last one opens the list.

## why

Some instructions get typed many times a day: explain this, run the tests, make a pull request. A button is faster, and the words are the same every time.

## setup

Press **Edit phrases…** in the section, or run **ConnectOtherAIs: Edit phrases** from the command palette.

- **Add a phrase** makes a new row.
- **Name** is what the button says. Leave it empty, and the button shows the first line of the phrase.
- **What it copies** is the sentence itself. It may have many lines.
- **Remove** takes a row away.

Everything is saved as you type. A new install starts with seven examples: change them or remove them.

![editor] The tab where the list is edited. The colour of a row is the colour of its button.

## usage

Press a phrase, click into the box where you write, and paste with `Ctrl+V`. The phrase arrives exactly as you wrote it, with its spaces and lines.

The list is one of your VS Code settings, `coai.phrases`. coai keeps a copy in its data folder, so the same phrases also stand in the coai line above the box of Claude Code. They are not sent to a reviewer or to a Team server.

## whatCanGoWrong

**A phrase is missing.** A row without text in **What it copies** is not kept, even if it has a name.

**The page says that the phrase could not be saved.** It shows the reason and keeps what you typed. Most often the window is older than the extension: reload the window and try again.

**Nothing appears in Claude Code after a press.** The button only copies. Paste it yourself: coai never types into your session.
