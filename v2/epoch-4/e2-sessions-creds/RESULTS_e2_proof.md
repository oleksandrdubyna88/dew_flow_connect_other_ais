# E2 proof: one real pass on the owner's Windows (s4 t2)

Date: 2026-12-28. Machine: the owner's Windows PC, a local (not remote) VS Code window, the coai extension built from this
branch, CredsForDevs extension 1.28.0. Host: the AI1 VM, root, reached through its creds SSH entry. What the owner saw is
quoted from their reports in the session; times on the host are UTC, read from the host's own clock.

## Builds used

| Part | Version |
|---|---|
| coai extension | this branch at `0e557a58` for steps 1-3 and 5-7 and the first try of step 4; at `e2dbff96` (the fix below) for the second try of step 4 |
| CredsForDevs extension (Windows) | 1.28.0 |
| creds-mcp.exe (Windows, the one coai starts) | 0.13.0, installed by hand during the pass (see "Found before step 2") |
| Claude Code on AI1 | 2.1.358 |

## Found before step 2

1. **coai said "Update creds" although the extension was 1.28.0.** The extension had not replaced its own
   `bin\creds-mcp.exe` in its storage folder: the file was still 0.12.0, and two running copies of it held the file. It
   was replaced by hand with the 0.13.0 release file (the old one kept as `creds-mcp.exe.old-0.12.0`). A window reload
   did not help either: the editor's extension host had run since the morning and coai still held a creds-mcp started
   before the swap; the owner restarted VS Code. A creds follow-up (the extension does not update a binary in use).
2. **The new session appeared in the tree and vanished; Claude never started.** creds starts
   `tmux new-session -A -s <name> -- claude` as the ssh command, which a non-interactive shell runs, so `~/.profile`
   is not read. On AI1, `claude` is in `/root/.local/bin`, which only `~/.profile` puts on the PATH: the pane ended with
   127 at once, the terminal closed and coai dropped the provisional record, as built. Reproduced on the host with the
   same tmux line (pane dead, status 127); with the full path Claude started. Workaround on AI1 only: a launcher
   `/usr/local/bin/claude` that runs `$HOME/.local/bin/claude`. The fix belongs to creds: run the start through the
   person's login shell (follow-up, in the list below).

## The steps

| Step | What was done | What the owner saw | Result |
|---|---|---|---|
| Prep | A Claude session on AI1 root; its id written down with `/status` before the pass | — | done |
| 1. Tree | Saved sessions view | the VM and its user | works |
| 2. Create | New saved session…, AI1 root, no id | a terminal `Creds SSH: ssh connections / ai1-root [<name>]` with Claude in it; the row stayed | works (after the two fixes above) |
| 3. Attach | closed the terminal, Attach on the row | the same tmux session with Claude | works |
| 4. Cut, first try (`0e557a58`) | the ssh session processes of the terminal killed on the host at 16:46:07 | the terminal closed: `The terminal process "C:\WINDOWS\System32\OpenSSH\ssh.exe '-t', …" terminated with exit code: -1`; nothing reattached ("more than 25 s"); the host saw no client for 120 s | **failed**: coai read only 255 as a drop |
| 4. Cut, second try (`e2dbff96`) | after a reload, a new session, the ssh session processes killed on the host at 17:09:12 | a notice came; the session was back in "about 5 seconds" | works: the host saw the new client at 17:09:24 (12 s by the host clock, from the kill to the attached client). No time was predicted before this run; the backoff's first try is at 1 s, and the rest is the connect, the consent dialog and the attach |
| 5. Clean exit | `/exit` in Claude, then `exit` | the terminal closed, no reattach | works |
| 6. Resume | New saved session… with the id written down before the pass; then Resume the Claude session on that row | Claude opened with that conversation | works for the create with a typed id. Resume on the row was asked for; the owner reported "6 отработал" for the step as a whole and did not report the Resume press separately, so the row lookup of the stored id is **not shown** by this pass. On a row with no stored id (`e2test`, after `/exit`) Resume did not bring the conversation back: there was no id to resume (follow-up 3 below) |
| 7. Remove | Remove on the rows | the rows went from the tree | works; the tmux session on the host stays (as built: remove touches only coai's record) |

**The fix found by the pass (`e2dbff96`):** in the one case measured, a cut on the server side (the sshd session
processes of the terminal killed), the editor reported exit code -1 for OpenSSH's ssh.exe on Windows. Other ways a
connection is lost (a network cut on the PC, a sleep, a VPN drop) were not measured and may end with another code. Before, only 255 (the code of ssh for a lost connection, never measured on Windows in the
spike: there the server-side kill gave 1 through shell integration, with no creds terminal) was read as a drop. Now -1
is a drop too (`isDropCode` in `sessionReconnect.ts`; tests in `sessionReconnect.test.ts` and
`sessionRecordConfirm.test.ts`). A drop caused by a network cut on the PC side (Wi-Fi off) was not run.

## Consent dialogs of creds (d2)

creds asked the owner twice (the owner's count): once at the first open of a session, and once at the restore (the
reconnect after the cut in step 4). Not run: a network cut on the PC side; the typing check in Settings → Chat → Prompt
presets (not reported).

## Matches the contract (d3)

Rule R1 is retired (owner decision 2026-12-05): the reconnect is automatic, and step 4 shows it with the fix above.
Rule R2 does not apply (lead decision 2026-12-05, `RESULTS_s1_spike.md` row 16). The doneWhen line "tree VM → user →
session; create/attach/resume; reconnect backoff; no retry on 0" is shown by steps 1-6, except Resume's lookup of a stored id on the row (step 6: not shown separately); step 5 is the no-retry on 0.

## What the owner asked for during the pass (follow-ups, not built here)

Agreed order (owner, 2026-12-28): merge this pull request, then a creds pull request and release, then a coai pull
request with the features.

creds:
1. Start `claude` through the person's login shell, so `~/.profile` sets the PATH (the AI1 launcher can then go).
2. The terminal title of a session without the creds folder: `Creds SSH: ai1-root [e2test]`.
3. A `start` that names the Claude session and sets its id: `claude --session-id <uuid> --name <session>` (both are
   flags of Claude Code 2.1.358; `--resume` takes an id or a name).
4. What coai needs to end a tmux session on the host (for 5 and 6 below).
5. The extension updates its `creds-mcp` binary also when a copy of it runs.

coai:
1. At create, coai makes the Claude session id itself and names the Claude session as the coai session; Resume after
   `/exit` continues that conversation (today it cannot: the record has no id unless one was typed).
2. A tree action that ends the tmux session; Remove ends it too, after a confirmation.
3. "Resume all sessions" on a user and on a server node.
4. A "minus" on a session: greyed, skipped by "resume all", still resumable by hand.
5. Several sessions can be opened at once, without waiting for each one.
