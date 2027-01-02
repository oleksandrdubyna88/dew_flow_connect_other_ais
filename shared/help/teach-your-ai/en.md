<!-- words: snippet, AGENTS.md, CLAUDE.md, GEMINI.md, instructions, rules, conventions, git url, teach, tell, paste, outdated, gates -->
# Next: tell your AI to use the gates

## whatItIs

The coai snippet is a short text for the file `AGENTS.md` of your repository. It tells the AI that works there to have its work reviewed by coai.

![snippet] Drawing: the snippet in `AGENTS.md` of a repository.

It says these things:

- The work passes the gates in this order: plan, code, tests, then the pull request. The coai review comes in addition to the AI's own review.
- A document that is the result itself goes to `review_document`. A plan of three or more epics gets `review_feature` once, before the release.
- Every plan says whether it changes the user interface or the architecture. A yes opens the design gate or the architecture gate, where a variant is chosen before the code is written.
- Before the AI asks you something, it asks `cons` or `consask`.
- Once per task the AI reads your shared conventions.
- At the end it reports each verdict, what was not reviewed, and which findings it declined and why.

## why

An AI that has the tools does not always use them. The snippet is the instruction to do so. It stays in the repository, so it works for everyone who works there.

## setup

- Run **ConnectOtherAIs: Copy the coai snippet (v22)**. It is also in the `⋯` menu of the ConnectOtherAIs sidebar.
- Paste it into `AGENTS.md` in the top folder of the repository.
- Claude Code reads `CLAUDE.md`. Put the line `@AGENTS.md` into that file. Codex reads `AGENTS.md` itself.
- Commit both files.

**Shared conventions.** These are rules for all your projects, kept in one git repository. **Conventions git URL** in **Settings › Reviews › The gate** says where they are. It takes a git URL, the full path of a local folder, or `off`. The default is a public repository.

The snippet names this URL. The default URL goes in without a question. For another URL coai asks first, because everyone who reads your repository will see it. A local folder, `off`, or a URL with a password in it is never written into the snippet.

## usage

Give your AI a task as usual. It opens a session, sends its plan, answers the findings, writes the code and sends that too. You can follow it with **Show review rounds**.

coai keeps its own copy of the conventions in its data folder. It looks for a new version when the server starts, and before a round when the last look is an hour old. The AI finds the copy with the tool `conventions`, which also works offline. Reviewers get the same rules.

**Keep the snippet up to date.** The text in your repository does not change by itself. Open the repository in VS Code and look at **Setup › MCP server**. It names every file whose snippet is old.

![stale] The line about an old snippet, and the button that replaces it.

Press **Update the snippet**, or run **ConnectOtherAIs: Update the coai snippet in this workspace**. Only the block between its two markers is replaced. The file is changed but not saved: look at the change, then save it.

## whatCanGoWrong

**The AI does not use the gates.** Nothing can force it. Look whether the snippet is in the repository, whether `CLAUDE.md` has the line `@AGENTS.md`, and whether the AI lists the coai tools. Then start a new conversation.

**The snippet is old, but there is no button.** A snippet from before version 21 has no closing marker. Copy the new one and replace the whole old block by hand.

**The page says that the snippet is newer than this build.** Somebody updated it with a newer extension. Keep the text and update your extension.

**The page says that the snippet names another conventions source.** Your **Conventions git URL** was changed after the snippet was pasted. Press **Update the snippet**.

**There are no conventions yet.** At a first start without a network there is no copy. The tool and the round say so. If a later look fails, coai keeps the old copy and says how old it is. A private repository must be open to `git` on this machine.
