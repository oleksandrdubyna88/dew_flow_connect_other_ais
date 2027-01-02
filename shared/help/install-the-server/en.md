# Start here: install the MCP server

## whatItIs

The extension is a face. The reviewing is done by `coai-mcp`, a small program your AI assistant starts and talks to. Nothing reviews anything until it is installed.

## why

The review has to run where your code is, drive vendor CLIs, and keep going for minutes at a time. A VS Code extension cannot do any of that, and a server that VS Code owned would die with the window.

## setup

Open **Setup › MCP server** in Settings. It shows what is installed, what is published, and a button when those differ — press it. **Install the MCP server…** in the ⋯ menu of the ConnectOtherAIs sidebar is the same install from the other door. The download is verified against the release's own `.sha256`, and the binary lands in this extension's private storage, never on your `PATH`.

Installing puts the MCP config block on your clipboard; **Copy the MCP config block**, in the ⋯ menu of the ConnectOtherAIs sidebar, copies it again whenever you need it. Paste it into your assistant's config. That is pasted ONCE. Restart the assistant so it starts the server.

## usage

After that **Setup › MCP server** is somewhere you visit rarely: it re-checks the published version at most every half hour, and **Check again** asks now.

The binary is per-platform. Windows, macOS and Linux builds are published for every release; a machine with no published build says so rather than downloading the wrong one.

## whatCanGoWrong

If **Setup › MCP server** says the published version cannot be read, GitHub was unreachable — nothing is broken, and the installed server keeps working.

If it says *The installed coai-mcp could not report its reviewers*, the server was asked which reviewers it would run and gave no answer, so no card on **Models** can say whether coai-mcp would run that model. That is a fact about the binary rather than about any one model, which is why it is said here and not as a badge on every card; an update usually fixes it.

If your assistant does not list the tools after pasting the block, it has not restarted. The config block names the exact binary path; a copied block from another machine points at a path that does not exist here.
