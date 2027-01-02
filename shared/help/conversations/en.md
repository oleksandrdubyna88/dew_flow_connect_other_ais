<!-- words: switch, list, history, old chat, find a chat, go back, go to, reopen, forget, delete, trash, permission, ssh, hosts, jump -->
# Conversations: find a chat, go to it and back

## whatItIs

coai keeps every chat with another AI. Press the same keys to go from a Claude tab, a file or a terminal to its chat, and back again.

![there-and-back] Drawing: `Ctrl+Alt+G` goes from a Claude Code tab to its chat, and back.

There is also a list of all your conversations.

![list] Drawing: the list that **CoAI: switch conversations…** opens. VS Code draws it.

## why

After a few hours you have several Claude tabs and several chats. Here you do not search for the right tab, and a closed chat is not lost.

## setup

Nothing. A chat is saved when you ask something in it, and it stays for 90 days after its last change.

A chat that came from a terminal on a server may need a permission, see “Reading hosts over ssh” below.

## usage

**To the chat.** In a Claude Code tab, in a file or in a terminal, press `Ctrl+Alt+G` (`Cmd+Alt+G` on a Mac). In a Claude Code tab and in a file it is also **CoAI: go to conversation** in the menu of the right mouse button. In a terminal it is **CoAI: go to this terminal's conversation** in the **…** menu of the terminal panel.

- An open chat comes to the front, and a closed one opens again.
- If this tab has no chat yet, the list opens with **New conversation for …**. Nothing is made until you choose it.
- In any other tab, for example Settings, the full list opens.
- If more than one chat could be meant, the list shows only those, and you choose.

**Back.** In the chat press the same key, or use **CoAI: back to where this chat came from** in the menu of the right mouse button. The Claude Code tab, the file or the terminal comes to the front. A Claude Code tab or a file that you closed opens again.

**The list.** Press `Ctrl+Shift+Alt+G` (`Cmd+Shift+Alt+G` on a Mac), or run **CoAI: switch conversations…**.

- Type a word of the title, of the model, or of the last thing that was said.
- **Open** shows the chats of this window. **Recent** shows the other chats of this folder, the newest first. It holds 100: type a word to find an older one.
- The globe shows the chats of every folder, not only of this one.
- The trash button forgets a closed chat. `Alt+Delete` (`Cmd+Delete` on a Mac) does the same with the chosen row: **CoAI: forget the picked conversation**. coai does not ask first. An open chat cannot be forgotten: close its tab first.

A chat that you open again shows everything that was said. No model runs until you ask something. The first question then sends the conversation along.

**Reading hosts over ssh.** coai reads a Claude session on a server only with your permission. **CoAI: hosts read over ssh**, in the **…** menu of the ConnectOtherAIs side bar, shows the permission and every host:

- **Allow reading…** gives the permission for the hosts of your `Creds: <host> / <session>` terminals and of your open saved sessions.
- **Withdraw the permission** stops all reading.
- **Not this host** stops one host, and **Read this host again** allows it again.
- **Forget** removes an answer of an older version. It changes nothing about what is read.

It is the same permission that **AI accounts and usage** uses.

## whatCanGoWrong

**“… is already open in another VS Code window”.** Go to that window. The same chat cannot be open in two windows.

**“The terminal … is not open”.** The chat came from a terminal that you closed. Open the terminal again. It must have the same name, and no other terminal may have it.

**“This conversation does not know where it came from”.** Nothing was saved about its source. Open the file or the Claude session yourself.

**The list is not ready.** After a start coai reads your chats in the background. Open the list again in a moment.

**The keys do nothing in a terminal.** Your own setting `terminal.integrated.commandsToSkipShell` hides them. Add `coai.goToFromTerminal` to that list.

**You forgot the wrong chat.** It is gone from the list, and there is no button to bring it back. Its file is deleted later, after 90 days.
