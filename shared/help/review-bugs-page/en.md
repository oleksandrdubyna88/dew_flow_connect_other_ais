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

- Press a row to open it. You see where the bug was, why it is a bug, how it was repaired, and the code.
- Tick the rows that you have read, and press **Keep selected** or **Drop selected**.
- With more than one project or language, the tabs at the top show one of them.
- **Expand all** and **Collapse all** open and close every row.

![pair] An open pair with the code before and after, and the field for a comment

**Real code** shows the code with its real names. Without it you see what would be sent: the same code with other names. The button changes only the view, never what is sent.

To see the code in its file:

- **Open at** and a commit opens the file as the reviewers saw it.
- **Open CURRENT (may differ)** opens the file as it is now.
- **Check out** and a commit opens the whole project of that time in a new window. This takes longer.
- **Who calls this?** lists the places that use the method now.

**CoAI: choose** puts the pair into a chat. You pick the model and the question there.

**Your comment on this pair** is sent together with the pair. Write it as if everybody could read it: no names, no passwords. It can have up to 1000 characters.

## whatCanGoWrong

- **“Nothing has been collected yet.”** Press **Collect** in the section **Bugz**.
- **The pairs could not be read.** The reason stands beside it. Often the server was stopped. Open the page again.
- **Open at is missing.** The commit or the file is not in your repository any more. The row says why. Use **Open CURRENT (may differ)**.
- **The comment cannot be changed.** The pair was sent already. The line under the comment says when.
