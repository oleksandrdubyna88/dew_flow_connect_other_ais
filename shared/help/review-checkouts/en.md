<!-- words: checkout, worktree, review tree, commit, code of a commit, disk space, remove checkout, clean up, ten, limit, new window -->
# Review checkouts on this machine

## whatItIs

A review checkout is a folder with your whole repository as it was at one commit. The command **Review checkouts on this machine** lists these folders, and opens or removes one.

![list] Drawing: the list that the command shows.

## why

On the page **Review bugs** you can look at a finding in the code that the reviewers saw. For this, coai makes a copy of that commit in a folder of its own, so your own working folder is not touched. Such copies take disk space, and nobody else removes them.

## setup

Nothing. The command uses the MCP server that the extension installed.

## usage

**Make one.** Open a finding on the page **Review bugs** and press **Check out … in a new window**. The first one of a repository takes longer, because it also fetches the submodules.

**See what you have.** Run **ConnectOtherAIs: Review checkouts on this machine** from the command palette. Each line has the repository, the commit, the day, and the state. Choose a line:

- **Open it in a new window**: only for one that is ready.
- **Remove it**: the folder goes, and your repository stays as it is.

**Nothing of yours is thrown away.** If you changed files in the folder, coai removes nothing and names the files. If only ignored files are there, such as build results, it asks first and says how many.

The folders are in `~/.local/share/coai-mcp/review-worktrees`, on Windows in `%LOCALAPPDATA%\coai-mcp\review-worktrees`. Their names begin with `coai-review-`.

## whatCanGoWrong

**"this machine already holds 10 review checkouts, which is the limit"** Remove one with this command, then press the button again. coai never removes one by itself.

**A line says "never finished being made".** The work was interrupted. Press **Check out … in a new window** for the same commit again: coai clears the half-made folder and starts anew.

**A line says "git no longer knows it" or "the checkout it came from is gone".** coai cannot tell whose the files are, so it does not remove them. Look into the folder, and delete it by hand if nothing in it is yours.

**"this server is too old to list or remove review checkouts"** Update the MCP server under **Setup**, **MCP server**.
