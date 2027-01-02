<!-- words: checkout, worktree, review tree, commit, code of a commit, disk space, remove checkout, clean up, ten, limit, new window -->
# Review checkouts on this machine

## whatItIs

A review checkout is a folder with your whole repository as it was at one commit. The command **Review checkouts on this machine** lists these folders, and opens or removes one.

![list] Drawing: the list that the command shows.

## why

On the page **Review bugs** you can look at a finding in the code that the reviewers saw. For this, coai puts that commit into a folder of its own, so your working folder is not touched. These folders take disk space, and they are never removed by themselves.

## setup

Nothing. The command uses the MCP server that the extension installed.

## usage

**Make one.** Open a finding on the page **Review bugs** and press **Check out … in a new window**. The first time for a commit takes a while; later the same folder is opened again. Submodules are filled from your own checkout. If one is empty there, it stays empty, and coai names it.

**See what you have.** Run **ConnectOtherAIs: Review checkouts on this machine** from the command palette. Each line has the repository, the commit, the day, and the state. Choose a line:

- **Open it in a new window**: only for one that is ready.
- **Remove it**: the folder is deleted, and your repository stays as it is.

**Files that you changed or added are safe.** If there are any in the folder, coai removes nothing and names them. If only ignored files are there, such as build results, it asks first, and says how many and shows some names. Did you commit something in the folder? Put it on a branch before you remove the folder.

The list shows the path of each folder. Usually they are in `~/.local/share/coai-mcp/review-worktrees`, on Windows in `%LOCALAPPDATA%\coai-mcp\review-worktrees`.

## whatCanGoWrong

**"this machine already holds 10 review checkouts, which is the limit"** Remove one with this command, then press the button again. coai never removes one by itself.

**A line says "never finished being made".** The work was interrupted, and **Remove it** does not work for such a line. Wait ten minutes, then press **Check out … in a new window** for the same commit again. coai clears the half-made folder and starts anew. If there are changes in it, coai leaves it alone: look into it, and delete it by hand.

**A line says "git no longer knows it" or "the checkout it came from is gone".** coai cannot tell whether the files are yours, so it does not remove them. Look into the folder, and delete it by hand if nothing in it is yours.

**A line says "its folder is gone".** Somebody deleted the folder by hand. **Remove it** takes the line away.

**"this server is too old to list or remove review checkouts"** Update the MCP server on the Settings page, under **Setup**, **MCP server**.
