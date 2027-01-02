<!-- words: bugs, pairs, keep, drop, before, after, comment, real code, checkout, callers -->
# The Review bugs page

## whatItIs

On this page you read the bugs that Bugz collected, and you decide which ones to keep. Each row is one method with its code before and after the repair.

## why

A program found these pairs, and some of them are wrong or useless. Only what you keep can be sent.

## setup

Press **Collect** in the section **Bugz** of the sidebar first. When there is at least one pair, press **Review bugs**.

## usage

![list] The list of pairs. One is kept, one is dropped, and two wait for a decision

- Press a row to open it. You see where the bug was, why it is a bug, what the reviewers proposed as the repair, and the code.
- Tick the rows that you have read, and press **Keep selected** or **Drop selected**.
- With more than one project or language, press a tab at the top to see only one of them.
- **Expand all** and **Collapse all** open and close every row.

![pair] An open pair with the code before and after, and the field for a comment

**Real code** shows the code with its real names. Without it you see what would be sent: the same code with replaced names, texts and numbers. The button changes only the view, never what is sent.

To see the code in its file:

- The button that begins with **Open at** opens the file as the reviewers saw it.
- **Open CURRENT (may differ)** opens the file as it is now. Its project must be open in this window.
- The button that begins with **Check out** opens the whole project of that time in a new window. This takes longer and needs room on the disk. To remove such copies, run **ConnectOtherAIs: Review checkouts on this machine**.
- **Who calls this?** lists the methods that use this one now, and the methods that it uses.

**CoAI: choose** puts the pair into a chat, always with the replaced names. You pick the model and the question there.

**Your comment on this pair** is stored by itself while you type, and it is sent together with the pair. It is public and not anonymised, so write no names and no passwords. It can have up to 1000 characters.

## whatCanGoWrong

- **“Nothing has been collected yet.”** Press **Collect** in the section **Bugz**.
- **The pairs could not be read.** The reason stands beside it. Close the page and open it again. If this does not help, update coai-mcp in **Settings**, **Setup**, **MCP server**.
- **Open at is missing.** The commit, the file or the whole project is not there any more, or it was never noted. The row says why. If **Open CURRENT (may differ)** is there, try it.
- **The comment cannot be changed.** The pair was sent already. The line under the comment says when it was sent. It also says so if the server did not store your comment.
