<!-- words: log, logs, log file, debug, trace, why did it fail, diagnosis, command line of a reviewer, COAI_LOG_LEVEL -->
# The log files of the server

## whatItIs

The MCP server writes down what it does: one text file for each time it starts. The files show each round step by step, and the full reason when a reviewer failed.

![file] Drawing: a few lines of such a file. The names and numbers are made up.

## why

A round tells you its result in one sentence. When you want to know why one reviewer failed, or why a round took so long, one sentence is not enough.

## setup

Nothing. The files are in the folder `logs` of the data folder, sorted into one folder for each day:

- `logs/2027-01-14/coai-mcp-09-42-07-4127.log`

The name has the time of the start and the number of the process. The times in the name and in the file are in UTC. If you chose no data folder, it is `%LOCALAPPDATA%\coai-mcp` on Windows and `~/.local/share/coai-mcp` elsewhere. If this side has a name in the data folder, `logs` is inside the folder of that side.

To write more or less, put `COAI_LOG_LEVEL` into the `coai` entry of your AI client and restart the client. The words are `verbose`, `debug`, `information`, `warning` and `error`. `information` is used if you choose nothing. With `error` you do not see why a reviewer failed: that line is a warning.

## usage

Open the newest file in any editor and search for `FAILED`. These lines are there:

- **opening**: which reviewers were started, in which folder, and how long they may take.
- **left out**: a reviewer that is switched on but could not be asked, and why.
- **started** and **answered**: for each reviewer, with the time, the number of findings, the tokens and the cost.
- **FAILED**: with the whole reason.
- The verdict of the round with its sums, and then one line for each finding.

With `debug`, the file also shows which program coai started for each reviewer, and with which arguments. Jobs and backups write files of their own into the same folders.

You do not have to read a log alone: give your AI the path of the file and ask what went wrong.

## whatCanGoWrong

**The folder grows.** coai never removes old log files. You may delete the folders of old days yourself.

**There is no file for today.** Your AI client has not started the server today, or it writes into another data folder. Look at **Setup**, **MCP server**.

**You want to send a log to somebody.** Read it first. It has the names of your folders and repositories, and with `debug` it has more.
