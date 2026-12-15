# RESULTS of the spike (epic E2, story s1, task t2)

Date: 2026-12-05. Measured by the driver of s1 t1 (`src_vs_code/scripts/spike-sessions/`, deleted when E2 closed: see "Where the driver is" at the end) on the owner's Windows PC (VS Code 1.149.0, creds-mcp 0.11.1) and in a Remote-WSL window (creds-mcp 0.11.0). The drafts are in `C:\Users\strug\coai-spike-sessions\out\`; the run folders are named in the "Proof" column. Only names, numbers and sha256 values are written here: no secret, no key path, no command text.

Runs used:

- W1 = `run-2026-12-03T16-41-38-768Z` (Windows, S1, S3, S4 including the long test)
- W2 = `run-2026-12-04T09-36-04-767Z` (Windows, S2 by hand)
- W3 = `run-2026-12-05T10-19-58-470Z` (Windows, S2 and S2b with `--auto-cases`)
- L1 = `run-2026-12-05T10-30-27-276Z` (Remote-WSL, S2)
- W0 = `run-2026-12-03T16-27-40-439Z` (Windows, a shorter run of S3 and S4)

## The facts (task dod d1)

| # | Fact | Value | Proof |
|---|---|---|---|
| 1 | Road on Windows | `creds-mcp.exe` in the storage folder of the creds extension (`remsoftdev.creds-for-devs\bin`), version 0.11.1, answers `initialize` in about 60 to 75 ms, ends by itself at the end of stdin | W1, W2, W3 (S1) |
| 2 | Road in a Remote-WSL window | `~/.local/bin/creds-mcp`, version 0.11.0. It needs the variable `CREDS_MCP_WINDOWS_BINARY` (the driver passes it with `--creds-windows-binary`). `initialize` in 317 ms | L1 (S1) |
| 3 | Tools found | 18 tools, among them the six that coai calls: `creds_list`, `creds_folders`, `creds_create`, `creds_run`, `creds_open_terminal`, `creds_exec` | W1, L1 (S1) |
| 4 | Argument of the entry id | `entry` for `creds_exec`, `creds_open_terminal`, `creds_run` (not `id`) | run 1, fixed in the driver |
| 5 | `creds_open_terminal` on a `terminal` entry | Refused: "terminal entities cannot terminal." So a terminal entry cannot be attached | W1 |
| 6 | `creds_open_terminal` on an SSH entry, Windows local window | Opens a LOCAL PowerShell terminal named `Creds SSH: <folder> / <entry>`. creds types `ssh -i <key> user@host` into it. The terminal runs PowerShell, not ssh | W2, W3 |
| 7 | Close event 1, the tmux session ends | The terminal does NOT close; the PowerShell prompt comes back. Close event only when the person (or the driver) closes it: code undefined, reason User (3) by hand, Extension (4) by the driver. Exit code of the ssh command through shell integration: 0 | W2, W3 |
| 8 | Close event 2, the connection is cut (`kill -9 $PPID` on the server) | Same: the terminal does not close. Exit code of the ssh command: 1 (not 255) | W2, W3 |
| 9 | Close event 3, the person closes the terminal | code undefined, reason User (3) | W2 |
| 10 | Shell integration | Available about 0.9 to 1.2 s after the terminal opens; the remote prompt is seen about 2.3 to 2.4 s after the ssh start | W3 |
| 11 | Escape `~.` of ssh | Does not work in that terminal | W2 |
| 12 | Open terminal of the same entry | creds reuses it: `terminalManager.ts:47` calls `show()` and returns. A reconnect must dispose the old terminal first | owner's reading of the creds source, W3 |
| 13 | Remote-WSL window | The terminals open in ANOTHER window, not in the Remote-WSL window: no open or close event is seen there | L1 (S2: "no terminal opened in this window") |
| 14 | A `terminal` kind entry | Has no host. The entry `coai-spike` lists `command` null, and `creds_run` refuses it: "has no command". So a saved tmux session cannot be a terminal entry | W1, W2, W3, L1 |
| 15 | `creds_create` into the folder `coai sessions` | Refused on Windows ("not open to agents for creating"); the WSL-side list shows `create=true`. Not worked around | run 1 |
| 16 | PNG, 1968 bytes through `creds_exec` | Equal sha256 (local = host) | W1, W0 |
| 17 | PNG, 47832 bytes through `creds_exec` | Fails at once (7 ms): "An error occurred invoking 'creds_exec'." No hash. The 64 KB base64 line is too long for this road | W1, W0 |
| 18 | Consent dialogs | `creds_folders`, `creds_list`: no dialog (20 to 250 ms). `creds_open_terminal`, `creds_run`, `creds_exec`: a dialog, and the call takes 4 to 14 s with the person's click | W1, W3, L1 (S4) |
| 19 | A second call while a dialog waits | creds ANSWERS it (`creds_folders` and `creds_list` returned `ok`). The first call waited 12157 ms | W1 (S4-wait) |
| 20 | How long creds waits for a dialog | 300013 ms, then the call ends as refused | W1 (S4-wait, long test) |

## The product may rely on (task dod d2, as the lead reads it)

| Rely on | Value | Proof row |
|---|---|---|
| Signal of a dropped session | The terminal closing is NOT a signal: it never closes by itself. Today the only signal is the exit code of the ssh command through shell integration (1 for a server-side kill; 255 is the usual ssh code for a lost connection, not measured here). A signal that is read from the terminal's own exit status needs the creds change below | 7, 8, 10 |
| Signal of a clean end | Exit code 0 of the ssh command through shell integration (tmux session ended). Terminal close is not a signal | 7 |
| A close by the person | Terminal closed, code undefined, reason User (3) | 9 |
| Attach tool | `creds_open_terminal` on the SSH host entry, not on a terminal entry. creds reuses an open terminal of the entry, so dispose the old one first | 5, 6, 12 |
| Where the terminal opens | A Remote-WSL window cannot see it: the terminal opens in another window | 13 |
| Saved session as a creds entry | A terminal entry cannot hold it (no host, command not run) | 14 |
| Second call while a dialog waits | Answered: the client needs no queue (`serializesCalls` stays `false`) | 19 |
| Dialog wait | creds gives up after 300 s | 20 |
| PNG road | `creds_exec` with the fixed line, only up to a small file (1968 bytes equal). 47832 bytes fails. For real images: none, needs a creds change | 16, 17 |

## The owner decision (2026-12-05): "creds change first"

The owner decided that the creds repository changes first, in its own repository, pull request and release: `creds_open_terminal` takes an optional tmux session name, runs ssh as the terminal's own process (so the terminal closes with the ssh exit code), and opens the terminal in the window that asked. The words of E2 stay unchanged: there is NO change of `doneWhen`, and rule R1 does NOT apply. The reconnect and the real pass of E2 (s3 t2 and t3, s4 t2) wait for that creds release. See `todo.md`.

Rule R2 (no PNG road): a 1968 byte file has an equal hash, a 47832 byte file has none. Lead decision (2026-12-05): a road gives a PNG with an equal hash (row 16), so rule R2 does NOT apply and doneWhen line 1 holds as written. The road is limited: about 47 KB already fails (row 17), so real screenshots need a stdin or upload road in creds. The image paste is not built in this epic (s4 t3); that road is a todo for the creds change that follows the owner decision.

## Notes for the lead

- dod d3 of this task says "no change of the creds repository is made in this epic". The owner's decision above is a change in the creds repository, made outside this epic's code. The dod words were not touched.
- Historical, as of 2026-12-05: the product kept `dropSignal` at `'unknown'` (it acted as `'none'`: nothing reattached by itself) until the creds change was measured. Since 2026-12-06 there is no such gate: the signal is the exit code of the session terminal (255 is a drop), and the reconnect is automatic (SPEC section F).

## Where the driver is

The driver of s1 t1 (`src_vs_code/scripts/spike-sessions/`: `driver.mjs`, `start.mjs`, `mcpStdio.mjs`, `results.mjs`, `ext/`, `README.md`, `RUNBOOK.md`) and its test `src_vs_code/src/test/spikeDriver.test.mjs` were a measuring tool, never in the bundle or the VSIX. They were deleted when E2 closed, in the pull request #1116 of this repository, and nothing in the product reads them. The last commit that holds them is `7ef6aff8` (the head of the branch `feat/v2-ep4-e2` before the deletion): `git show 7ef6aff8:src_vs_code/scripts/spike-sessions/RUNBOOK.md`, or `git ls-tree -r 7ef6aff8 -- src_vs_code/scripts/spike-sessions`. If that commit is gone after a squash, read the pull request's commits (`refs/pull/1116/head`). The facts above are the result; `src_vs_code/src/credsSpikeFacts.ts` is the product code that keeps them.
