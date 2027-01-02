<!-- words: explain, ask, second opinion, another model, chat, translate, selection, question, answer, gemini, codex, claude, screenshot, prompt, preset, language, agent mode, send, clipboard -->
# Chat with other AI: ask a second model about a text

## whatItIs

Select a text in the answer of Claude Code, press `Ctrl+Alt+A`, and another model explains it in a tab of VS Code. You can go on asking there.

![chat] A chat. The text that you selected stands at the top. Your questions are on the right.

It also works with a file in the editor, with text from a terminal, and with the question that Claude Code is asking you.

## why

A long answer is not always a clear one. The model that wrote it would explain it in the same words. Another model reads it fresh, in your language, and you do not have to copy the text into a browser.

## setup

On **Models** in Settings, tick **chat** on at least one model. A chat can run on Claude, Codex or Antigravity. You cannot tick it on a model of a Team server. Such a model answers only if it was your chat model before Settings had the tab **Models**.

The rest is in Settings, tab **Chat**. Everything there is saved as you type.

![settings] The tab Chat in Settings.

- **Which model a chat opens on**: choose one. The text in its box **Opens with** stands in the box of every new chat with that model.
- **What to ask about the selection**: which of your saved prompts goes with the text.
- **Answer in**: the language of the answers. It is English until you change it.
- **Who presses send**: whether the question goes at once or waits for your Enter. As installed, the keys send at once.
- **Prompt presets**: your saved prompts. **Add a prompt** makes a new one. The one marked **main** is used when nothing else is chosen.

**ConnectOtherAIs: Edit chat presets** in the command palette opens the same tab.

## usage

**From Claude Code or a file.** Select the text and press `Ctrl+Alt+A`, or press the right mouse button:

- **CoAI: default** sends the text at once to the model you chose in Settings.
- **CoAI: choose** puts the text into the chat and waits. Change the model or the prompt, then press Enter.

In the panel of Claude Code, copy the text before you press the right mouse button. In a file, coai takes the whole file if you select nothing. It asks first if the file is long.

**From a terminal.** Copy the text, then press **Ask other AI** in the title bar of the terminal panel, or `Ctrl+Alt+A`.

**A question that Claude asks you.** Press the right mouse button in the panel of Claude Code:

- **CoAI: take the question** puts the question, with all its options, into the chat.
- **CoAI: add the question** adds it under what you already wrote there.

Both wait for your Enter.

A terminal named `Creds: <host> / <session>` has the same two in the **…** menu of the terminal panel. They read the session on that host over ssh. The first time coai asks for your permission: give it, then press the item again.

**In the chat:**

- Enter sends, Shift+Enter makes a new line. You can paste a screenshot.
- You can ask the next question while an answer runs. It waits in a list, and **✕** takes it back. **Stop** ends the answer that runs.
- Choose another model at any time. The conversation goes with you. To ask it your last question again, leave the box empty and press **Re-ask**.
- **Copy answer** copies the whole answer. **Copy block** copies one block of it. When you ask for a prompt that you can paste into Claude, tell the model to put it into a code block with the tag `reply`. Its button then says **Copy the reply prompt**.
- **Carry nothing above**, on the last answer, draws a line. Another model, or a Team server, gets only what comes after it.
- **Asked** shows what you wrote in the Claude session that the chat came from.
- **New chat** starts an empty conversation in the same tab. The old one is kept.
- **Agent mode — full access** lets the model read and change any file and run any command on this computer without asking. Leave it off when you only want an explanation. coai asks before it turns it on. A chat from a terminal, a model of a Team server and a window without a folder do not have it.

The chat shows what the conversation has cost so far. A `~` means an estimate.

## whatCanGoWrong

**“copying the selection needs Windows”.** The keys can copy a selection out of the Claude Code panel only on Windows, or in a WSL window of it. Elsewhere, copy the text yourself and use the right mouse button.

**`Ctrl+Alt+A` does nothing in a terminal.** Your own setting `terminal.integrated.commandsToSkipShell` hides the key. Add `coai.askFromTerminal` to that list. If it is one of your user settings, coai offers to do it.

**The question was not taken.** It is answered already, or two sessions in this folder wait for an answer. The message says which.

**No model can answer.** Tick **chat** on a model on the tab **Models**, and check that its own program is signed in.

**A chat with a Team server stops after three questions.** Such a model does not remember, so the whole conversation is sent every time. Press **Start a new conversation**, or choose a model of your own computer.

**A picture is refused.** Codex and Team servers do not take pictures here yet. Choose Claude or Antigravity.

**An answer failed.** The red box says why. Press **Try again**.
