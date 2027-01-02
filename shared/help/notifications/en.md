<!-- words: messages, toast, warning, error, missed message, secret, secret findings, unread, notices -->
# Notifications: every message, kept

## whatItIs

VS Code shows a message for some seconds, and then it is gone. The notifications page keeps every message of ConnectOtherAIs: what happened, when, and what to do about it.

Messages of the server are there too, also those that never appeared on the screen.

## why

A message that you missed can explain why something does not work. Here you can read it later.

## setup

There is nothing to set up. The messages are two files in the data folder of coai: `notifications.jsonl` for the extension and `server-notices.jsonl` for the server.

## usage

The section **Notifications** in the sidebar says how many messages are new. Press **Read them**. You can also run **ConnectOtherAIs: Show notifications** from the command palette.

![section] Three new messages in the sidebar

The page has a tab for each kind of message, such as failure, refusal, confirmation or outcome. One row is one problem. If it happened many times, the column **Repeats** says how often.

![page] The notifications page with the tab of failures open

- **What to do** tells you how to repair it.
- Search for any word, pick a **Source**, or set **From** and **To**. **Clear** removes the filters.
- Press the name of a column to sort. **Previous** and **Next** turn the page.

Messages count as read when the page has shown them. While a filter is on, nothing is marked as read. **Mark everything read** also marks the old messages that the page does not show.

**Secret findings** is a tab for one special case. A project can have commands that run before a model starts to write code. When such a command prints something that looks like a password or a key, there is a row here. It names the kind of secret, its line and the words around it. The value itself is left out.

![secrets] Secret findings: the kind and the line, with the secret itself left out

## whatCanGoWrong

- **The page is empty, but you saw a message.** There can be two data folders on one PC, one for Windows and one for WSL. The page says at the top which folder it reads. Open the page in a window of the other side.
- **A row says `1000+`.** The same message came so often that the counting stopped. Repair its cause first.
- **Older messages are missing.** The page loads only the newest ones and says so. The older ones are still in the file.
- **The sidebar says that the notifications could not be read.** The data folder cannot be reached. Check that its drive is connected.
- **There is a secret finding.** The work went on, and the models have seen the text. If the secret is real, change the password or the key. Then change the command so that it does not print it any more.
