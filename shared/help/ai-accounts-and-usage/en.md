<!-- words: limit, quota, usage, percent, reset, account, email, plan, subscription, which account, claude, codex, antigravity, agy, ssh, hosts -->
# AI accounts and usage: who is signed in where, and how much is left

## whatItIs

One tab that shows which Claude Code, Codex and Antigravity accounts are signed in on your machines, and how much of each limit is left.

![tab] The tab, grouped by server. Each row is one program on one host.

It reads the hosts of the terminals that are open in VS Code: a terminal named `Creds: <host> / <session>`, and your open saved sessions. In a window on Windows, an open WSL terminal of these two kinds makes it read WSL: every user, root too, of each distribution that runs.

## why

With several machines and several accounts it is hard to remember which account works where. When a limit is reached, the work on that machine stops. Here you see how much is left, in one place, before that happens.

## setup

Nothing to install. Press the account icon in the title bar of the terminal panel, or run **AI accounts and usage** from the command palette.

The first time, coai asks one question: may it read these hosts over ssh, with your own ssh settings and keys? Nothing is read until you choose **Allow reading**. After that it reads every 10 minutes while such a terminal is open. Windows, each WSL distribution and each remote machine ask once of their own. The hosts that you open later are read too.

A saved session on a server counts only when its name in creds (the extension CredsForDevs, which keeps your servers) is exactly the name of a `Host` in your ssh configuration. A name with `*` or `?` does not count.

What is read: the version, the account, the plan and the usage of each program. To get them, coai starts `claude`, `codex` and `agy` on the host for a moment. Each of them asks its own vendor with its own sign-in. coai itself does not take or show your keys and tokens.

## usage

- Every number says what is **left**, not what is used. A dash means that the host gave no number.
- Keep the mouse over an age or a reset time to see the exact date and time.
- **Group by** shows the same numbers by **Server**, by **Claude account** or by **User**.
- **Sort by**, or a click on the title of a column, changes the order.
- **Refresh now** reads at once. In the first minute after a read it reads nothing and tells you so.
- **Stop the round** clears the numbers and stops reading until you press **Start the round**. A round here is one pass over all your servers, not a review round.
- **Not this host** stops reading one server. **Read this host again** turns it back on.
- **Withdraw the permission** stops all reading on this PC.

## whatCanGoWrong

**No host to read.** No terminal that counts is open. Open one and press **Refresh now**.

**A saved session on a server is missing.** Its name in creds and the name of the `Host` in your ssh configuration are not the same. Make them the same.

**Only the saved sessions are missing.** You allowed reading before saved sessions were included. Keep the terminal of one open, run **CoAI: hosts read over ssh** and choose **Allow the saved sessions too…**.

**“jq is missing on this host”.** The program `jq` is needed there. Press **Copy install command**, if it is there, and run the command on that host yourself.

**The last read failed.** The host did not answer over ssh. The tab keeps the older numbers and shows how old they are. Check that `ssh` to this host works in a terminal.

**“Quota not read” for Antigravity.** The quota command did not answer with numbers, so coai stopped asking this host. Press **Refresh now** if the message says that it asks again. Otherwise it asks again after an update of Antigravity there, or after **Read this host again**.

**“runs as root although … is writable by another user”.** Another user of that machine could replace a program that root starts. Correct the owner and the rights of that folder.

**The tab is gone after a reload of the window.** It is not opened again by itself. Press the icon.
