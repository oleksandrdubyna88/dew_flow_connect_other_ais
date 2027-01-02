<!-- words: terminal, command line, coai-mcp, exit code, exit status, 64, 65, 69, 70, 74, 75, 78, script, JSON, version, features, help text, binary, path -->
# coai-mcp in a terminal, and its exit codes

## whatItIs

`coai-mcp` is the program behind everything in coai. Started without an argument it is the MCP server of your AI client; started with an argument it does one thing, prints the answer and ends.

![terminal] Drawing: two questions to the program in a terminal, and the exit code of a third.

## why

Most people never need this. It helps when something does not work and you or your AI want to ask the program directly, or when a script needs a number from coai.

## setup

To find the path of the program, open **⋯** in the title bar of the coai sidebar and press **Copy the MCP config block**. The path stands in the block after `command`.

If you chose a data folder, the block also has `COAI_DATA_DIR`, and with a side name `COAI_DATA_SIDE`. Set both in the terminal first. Otherwise the program reads the default folder.

## usage

**These you can run at any time.** They call no model and change none of your settings or your history:

- `--version` prints the version.
- `--help` prints the built-in help with the arguments.
- `--features` prints what this version can do.
- `--providers` prints which models are switched on and which of them can run.
- `--consultants` prints who gives advice, and whether its program was found.
- `--log --paged` prints the newest review rounds.
- `--findings --session <id> --stage <stage> --number <n>` prints the findings of one round.
- `--round-counts` prints how many rounds ran in the last 5 hours, 24 hours and 7 days.
- `--gates-json` prints the design and architecture gates: those that wait for a choice, and the newest finished ones.
- `--roles` prints the models for each role.
- `--prompts-json` prints all prompts.
- `--backup-status` prints the state of the backup.
- `--trees` prints the review checkouts.
- `--validate-work <folder>` checks the files of a work plan.
- `--validate-toolchain <repository>` prints the checks that a coder job would run.
- `--setup-clients --dry-run` prints what it would write into your AI clients.
- `--migrate-v2` prints what a migration of the data folder would do.

**These change something or cost money.** Run them only when you mean it:

- `--backup` makes a backup, and `--backup-restore --from <backup> --to <empty folder>` restores one.
- `--setup-clients` without `--dry-run` writes the `coai` entry into your AI clients.
- `--migrate-v2 --apply` does the migration.
- `--check-consultant --caller <claude, codex, gemini or other>` asks a real model one question.

Nearly every answer is JSON, so a script can read it. The explanations go to the error output.

## whatCanGoWrong

When the program ends, it gives a number, the exit code. **0** means that it worked. The others are:

- **1**: the check ran, and the answer is no. For example, a work plan has errors.
- **64**: this version does not know the argument. Check the spelling, then update the MCP server.
- **65**: the argument is known, but its value is wrong.
- **66** and **73**: an input file could not be read, or an output or a backup could not be written.
- **69**: what you asked for is not there or cannot be reached: no such round, no program found, no connection.
- **70**: an error inside the program, or an answer of a model that cannot be used.
- **74**: a file, a folder or the database could not be read or written. Often the data folder is not there.
- **75**: somebody else is busy with it, or a limit is reached. Try again later.
- **76**: the connection broke in the middle of an answer.
- **77**: a key or a sign-in was refused.
- **78**: something is not set up yet, such as the backup folder.

**"command not found".** The program is not in the search path of the terminal. Use its full path.

**The terminal seems to hang.** You started the program without an argument, so it is waiting for an AI client. Press `Ctrl+C`.
