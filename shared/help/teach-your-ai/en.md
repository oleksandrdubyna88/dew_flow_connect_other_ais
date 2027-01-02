# And: tell your AI to use the gate

## whatItIs

The ⋯ menu of the ConnectOtherAIs sidebar → **Copy the coai snippet** gives you a short block to paste into the `AGENTS.md` of the repository you want reviewed. It tells the AI working there that its work passes the gates — plan, then code, then tests, then the pull request; a document that is itself the deliverable goes to `review_document`, a plan of three or more epics to `review_feature` once — what is always asked of you, and what to report. One line points it at the shared conventions: once per task it calls coai's `conventions` tool, reads the local copy that tool names, and applies the rules that fit the project; the repository's own instruction files win.

## why

An assistant that has the tools but no instruction will not think to open a review session or to read shared rules. The snippet is the instruction, and it lives in the repository rather than in this extension because it is a property of the project, not of your editor. How each tool is called is in the server's own instructions and tool descriptions, so the snippet stays a few lines long.

## setup

Copy it, paste it into that repository's `AGENTS.md` and commit. Codex reads that file itself; Claude Code reads it through a line `@AGENTS.md` in `CLAUDE.md`. The conventions URL in it is your **Conventions git URL** setting (Settings › Reviews › The gate): the default public repository goes in without a question, another URL only after you agree that it will be committed and read by everyone who works there, and a local folder or `off` never — a path on your machine does not belong in a repository.

## usage

From then on the assistant opens a session, sends its plan, resolves the findings, implements, sends the diff, and resolves again. You watch it in **Show review rounds**.

The conventions are not pinned. coai keeps a copy of the source's latest `main` in its data folder and refreshes it (at start, and before a round when the last try is an hour old); `coai-mcp --conventions-path` prints where it is. Reviewers get it once per content revision: a CLI reviewer that can read files gets a one-line pointer to a frozen copy of it, an API, local or Team-server reviewer gets the text, and a round says when the conventions changed since the last one.

## whatCanGoWrong

Nothing enforces the snippet. An assistant can ignore it, and the gate cannot make itself be called — what it CAN do is refuse to review code before a plan has passed, which it does.

**A pasted snippet goes stale silently**, because it lives in somebody's repository and this extension moves on. The **Setup › MCP server** tab of Settings reads every instruction file that holds one and names each that is behind — or NEWER than this build, and then it is this build that wants updating. From v21 on a snippet has a closing marker, so **Update the snippet** there replaces just that block in place, in every file that holds one, as one edit you review and save. An older paste has no closing marker: copy the snippet again and replace the whole old coai block. The tab also says when `CLAUDE.md` lacks the `@AGENTS.md` line, and when the snippet names another conventions source than your setting.

Without a copy yet — a first start offline, a source that cannot be reached — the `conventions` tool and the round say so instead of going quiet; a refresh that fails keeps the previous copy and says how old it is.
