# RUNBOOK: the sessions spike (for the owner, at most 30 minutes)

This is the run of story s1 task t2. You sit at the Windows window. A small program asks creds the questions and writes the
answers into a results draft. You click, and you do three small things in a terminal. You do not type secrets.

## Before you start (once, 5 minutes)

1. Node.js 20 or newer must work in PowerShell: type `node --version`.
2. The creds extension is installed in VS Code and the vault is unlocked.
3. The creds MCP is installed (creds menu, "Install the MCP Server..."). Run `creds-mcp --version` by its full path if you are not sure.
4. In creds the entries `ai1-dev2` and `ai2-dev2` are open to agents (visible and usable). `ai2-dev2` must have the consent
   setting "every time", because the dialog test needs a dialog.
5. In creds the folder named `coai sessions` is open to agents with create and edit, consent "once every 12 hours".
6. Best: make one Terminal entry in the folder `coai sessions`. Its command is `tmux new-session -A -s coai-spike`, and it runs on
   the SSH entry `ai1-dev2`. If you do not make one, the driver tries to make one itself (creds shows a dialog for that).
7. You have the folder `spike-sessions` (6 files). Nothing else of the repository is needed. The driver does not change any file
   outside its own `out` folder.

## The Windows run (about 15 minutes)

1. Open PowerShell. Go to the folder: `cd <path>\spike-sessions`
2. Start: `node start.mjs`
   The command opens ONE new VS Code window and waits. Do not close the PowerShell window.
3. In the new window, wait 5 seconds. Messages appear at the bottom right and in the output panel "coai spike". Read each one.
4. Questions with two buttons ("Did a creds dialog ask you...?"): answer from what you saw on your screen. A dialog from creds
   asks you first: click Allow when you are asked. Answer the question honestly, also when no dialog came.
5. Three terminal cases. For each one a terminal `Creds: ai1-dev2` opens (on the SSH host entry), and a message tells you what to do:
   - case 1: type `exec tmux new-session -A -s coai-spike` and press Enter; then type `tmux kill-session` and press Enter. The terminal should close.
   - case 2: press Enter, then type `~.` (tilde, dot). If the terminal stays open, end `ssh.exe` in Task Manager, or switch the
     network off for 10 seconds. The terminal should close. The driver asks how you cut the connection: click your way.
   - case 3: click the trash icon of the terminal.
   There is one more short case for `creds_run`: close the terminal that opens, with the trash icon. If no terminal opens, wait: the driver goes on after 30 seconds.
6. The PNG step needs no action. Click Allow if a dialog comes.
7. The dialog test: a dialog appears. Do NOT click for about 5 seconds. Then a message says "Now answer the dialog": click Allow.
8. The long test is skipped by default (start with `--long-test` to run it). If you run it, the driver asks "Run the long test?" and leaves a dialog open for up to 6 minutes to see how long creds waits. If you run it, do NOT click the dialog; do something else; the driver says when it is over.
9. A last message says "coai spike finished". PowerShell prints: `Finished. Results draft: <path>.md`.

## The Remote-WSL run (about 10 minutes)

1. Open a WSL shell (Ubuntu). Go to the same folder with its WSL path (`/mnt/c/...` or a copy of the folder in your WSL home).
2. Start: `node start.mjs --label wsl`
   `code` from WSL opens a Remote-WSL window. Do steps 3 to 9 of the Windows run there.
3. If the driver says "no creds-mcp binary of the creds extension found", give the full path: `node start.mjs --label wsl --creds-mcp /full/path/to/creds-mcp`.
   That the road works or does not work from WSL is itself a result: it is written into the draft.

## The re-run for the close events only

For this re-run use `node start.mjs --only-s2`. It measures the three close events (and the creds_run probe) and skips the PNG step and the dialog-wait step.
The three terminals now open on the SSH host entry itself (`ai1-dev2`), not on the terminal entry: creds refuses `creds_open_terminal` for a terminal entry.
Creds opens the SSH entry as a local PowerShell terminal (`Creds SSH: ...`) and types the `ssh` command into it. When ssh ends, the terminal does NOT close: the PowerShell prompt comes back. So the driver measures the end of the ssh command (S2b: shell execution events, with the exit code only, never the command text) and you close the terminal yourself at the end.
Case 1: in the new terminal type `exec tmux new-session -A -s coai-spike` and press Enter, then `tmux kill-session` and Enter; when the PowerShell prompt is back, click the trash icon.
Case 2: type `kill -9 $PPID` and press Enter; when the PowerShell prompt is back, click the trash icon.
Case 3: click the trash icon.
With `--auto-cases` the driver does the three cases itself (it types only these fixed lines into the terminal, waits at most 30 s for the end of the ssh command, then closes the terminal). You only answer the creds dialogs.
The long test is skipped by default. To run it, add `--long-test`.

## When something goes wrong

- A step that fails is written as "not run" with the reason, and the driver goes on. You can stop at any time: close the window.
  The draft is saved after every step. Closing the window ends the creds MCP program it started. "Reload Window" does not start the run again by itself:
  the run folder already has a results file. To measure again, start a new run with `node start.mjs`.
- The program never starts through `cmd.exe`. If no `Code.exe` is found, it stops and asks for `--code` with a full path.
- No window opens: give the program: `node start.mjs --code "C:\Users\<you>\AppData\Local\Programs\Microsoft VS Code\Code.exe"`.
- To see the options: `node start.mjs --help`. To use other entries: `--host NAME --dialog-host NAME --folder NAME`.

## What to send

Send the two files `results-windows.md` and `results-wsl.md` from the run folders under `out\` (the paths are printed). They hold
names of entries, durations, close events and two sha256 values. When creds refuses a call, they also hold its `error` and `hint` text (each cut at 300 characters).
They hold the name of the terminal that creds opened (only names that start with `Creds: `) and the path of the creds-mcp program with your home folder written as `~`.
They hold no secret and no answer body of a list or an exec call. Look at them once before you send them.

## After the run

The step that creates a terminal entry may have made the entry `coai-spike` in your vault. Delete the entry `coai-spike` after the run (in creds: right-click the entry, Delete).
The run also leaves a working folder under `out\run-<time>\work`; it is removed when the creds MCP program ends, and it is inside `out\` in any case.
