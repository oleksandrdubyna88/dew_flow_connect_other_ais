# Spec — epoch 4, E2 "tmux sessions through the creds MCP"

> Status: **plan only, nothing built, 2026-12-02.** Plan gate 2026-12-02: proceed (codex only; the agy quota was spent); the six accepted findings are in the text (the last section). The owner approved the plan of epoch 4 on 2026-12-02 («одобряю план 4», as the lead gave it). Not started: hour 0 is the first code, and it is not set.
> Scope: the extension half (`src_vs_code`). No change of the creds repository. Written by the planner from `v2/`, the code
> at main `48ff5c60` and `dew_flow_creds_for_devs` at `origin/main` `e7c6715c`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget: [BUDGET.md](../BUDGET.md); architecture: [extension.md](../../architecture/extension.md) §5, §10 row 2.
> Stories and tasks: the YAML tree under `stories/` (4 stories, 11 tasks, complexity sum 51, no task above complexity 7).

## 0. Goal, and what is there today

Goal: the person sees every SAVED Claude session of every VM in one tree in VS Code and opens one with one click. A
session that drops comes back by itself.

"Saved" is the limit of the claim: the tree lists the sessions that are saved as creds entries. It does not find a tmux
session that was started in another way; the live list was cut (section 1, decision 1). The view is named "Saved
sessions", and its description says this limit.

What is there today:

- The owner's decision of 2026-11-22: coai uses the creds MCP that exists. No new creds API is built.
- The creds MCP has the tools `creds_list`, `creds_folders`, `creds_create`, `creds_run`, `creds_open_terminal` and
  `creds_exec` (`dew_flow_creds_for_devs · src_mcp/src/UseTools.cs`, `FolderTools.cs`). `creds_create` and every folder
  verb always ask the person. `creds_open_terminal` answers only that it opened.
- A creds entry of kind `terminal` holds a saved command and can run it on a saved SSH connection. creds names its
  terminals `Creds: <host> / <session>`.
- The extension already reads that name with one pattern (`src_vs_code/src/credsSession.ts`), joins a restored chat with
  its terminal (`terminalReattach.ts`) and reads the Claude session of a terminal (`readRemoteSession` in
  `remoteSessionHost.ts`).
- There is no view `coai.sessions`, no module `shell/modules/sessions`, and no client of the creds MCP in the extension.
- Two facts are not known (extension.md §10 row 2): does a dropped ssh close the creds terminal with an exit code, and can
  a file go to the host through the MCP. Story 1 measures both.

## 1. Decisions that change extension.md

1. **The tree is built from creds entries, not from a live `tmux list-sessions`.** A live list needs one `creds_exec` call
   for each VM, and each call can ask the person. The tree shows the sessions that are saved as entries.
2. **The image paste is not built.** `doneWhen` asks for the PNG round trip in the spike only. The command
   `coai.pasteImageToSession` moves out (BUDGET.md, Cut to fit).
3. **The reconnect depends on the spike.** When a dropped session gives no signal, the product gets a reattach action on
   the tree node and no automatic retry (section F).

## A. Story 1: the spike (real Windows and WSL)

A driver outside the product bundle (`src_vs_code/scripts/spike-sessions/`). It needs the owner at the Windows window for
about 30 minutes, because creds shows consent dialogs. Before the run the owner opens one host entry and one sessions
folder to agents in creds.

| Measure | What is recorded |
|---|---|
| S1 the road | how the extension host starts the creds MCP, on a Windows host and on a Remote-WSL host; the tools it lists |
| S2 the close event | for a tmux session that ended, a cut ssh connection and a close by the person: the terminal name, `exitStatus.code`, `exitStatus.reason` |
| S3 the PNG | the road for a file of less than 100 KiB to the host, and the two sha256 values |
| S4 the dialogs | which calls asked the person, and how long each call took |

S4 also records if creds answers a second call while a first call waits for the person, and how long creds waits.

The result file ends with the table "the product may rely on". Every later story reads that table.

**Rule R2, no PNG road.** When no road gives a PNG with an equal hash on the host, `doneWhen` line 1 is not met. "No
PNG road" is a result of the spike only when the owner approved a change of that line. The lead asks at once. Without
the approval the story is not done. The cost of such a change is in the section "Changes to doneWhen".

## B. The module and the view

`shell/modules/sessions/index.ts` → `dist/modules/sessions.js`, one more row in `scripts/bundle-entries.json` with a byte
budget. The view `coai.sessions` is in `package.json` with the activation event `onView:coai.sessions`. The entry registers
a tree provider whose first call loads the module. Activation does nothing else: `entryPurity.test.ts` and the entry
firewall hold it. The 2 s budget is measured again in s4.

## C. The client of the creds MCP (`credsMcpClient.ts`)

One road, used by every call. It starts the creds MCP as a program with an argument list (the road of S1) and speaks
`initialize` and `tools/call`. The child tree ends when the module is disposed.

**Two deadlines.** A call that never asks the person (`creds_list`, `creds_folders`) has 30 seconds. A call that can
open a consent dialog (`creds_create`, `creds_run`, `creds_open_terminal`, `creds_exec`; the list of S4) has a consent
deadline of 5 minutes, and the view shows "waiting for your answer in creds" with a cancel action. Calls are matched by
their id, so a call that waits holds no other call. A deadline or a cancel ends that one call; the client stays
usable. When S4 shows that creds answers no second call while a dialog is open, the client queues and says so.

A refusal of creds comes as a normal result with the body `{error, hint}`. The client reads the body before it believes a
call. The person sees `error` and `hint` as creds wrote them. A creds MCP that is absent, too old or silent gives one
sentence that names the cure. None of these is shown as an empty tree.

## D. The tree (`sessionsTree.ts`)

A pure function of the answers of `creds_folders` and `creds_list` and of the saved records of coai (owner 2026-12-12, option b: the record of a session made from the view lives in coai's own storage):

- **VM**: a host entry or a folder of the sessions folder.
- **OS user**: the user of the entry.
- **Session**: a `terminal` entry whose saved command starts a tmux session, or a coai record. A creds entry and a record of the same (host entry id, session name) are one row, marked as in both.
- A record is shown whatever creds answered: a locked, refused, unreachable or partial answer never removes one; the view then shows creds' sentence and the records.

Opening the view makes two calls and no ssh connection. A name that does not pass the classes of `credsSession.ts` is
shown as text with the reason and has no action. A state that was not read is "not known", never "stopped".

## E. Create, attach, resume (`sessionCommands.ts`)

- **Create** (owner 2026-12-12, option b): `creds_open_terminal` of the host entry with the session, `create-or-attach` and a structured `start` of Claude Code; then, only when creds answered that the terminal opened, a record in coai's own storage (`globalState`, registered with `setKeysForSync`) that holds the host entry id, the session name and display text. It is built from three checked fields only: the host entry id, a session name of the session class, and an optional resume id that is a UUID (used for the first open, not stored). Free text never reaches a call. creds asks the person; a declined dialog leaves no record. No `creds_create` is made: creds refuses a host on a terminal entry.
- **Remove**: a coai record is deleted after the person confirms; a creds entry is never deleted by coai (the sentence says to remove it in creds); a session in both loses the record and keeps the row until the creds entry is removed. The tmux session on the host is never touched.
- **Attach**: the entry is opened through the tool that the spike chose. The terminal has the creds name, so the existing
  readers work on it.
- **Resume**: the id of the Claude session comes from `readRemoteSession`. With no id the command attaches and says so;
  a test holds this fallback. The real pass resumes a session whose id was written down before, and checks that id.

## F. Reconnect (`sessionReconnect.ts`)

A pure state machine with a timer seam.

| Event | What it does |
|---|---|
| the dropped-session signal of S2 | attach only, after 1, 2, 4, 8, 16, 30, 60 s, then 60 s again; at most 10 tries; then one message |
| an attach that fails before a terminal opens (a refusal, a deadline, no creds MCP) | it counts as a try; the next try comes by the same backoff and the same limit |
| the session stayed alive 30 s | the count is reset |
| exit code 0, a close by the person, a removed session | no try |

**Rule R1, no automatic reconnect.** Two things can remove the automatic reconnect: S2 shows no signal for a dropped
session, or the budget cut of BUDGET.md section 5 is made. In both cases `doneWhen` line 2 must be changed with the
approval of the owner (see "Changes to doneWhen" for its cost), from "reconnect backoff; no retry on 0" to "a reattach action on the node;
no attach by itself". The lead asks at once. With the approval: s3 t2 builds the reattach action only, the host
scenario checks "no attach by itself, the action attaches", and the real pass shows the same. Without the approval the
epic is not done. A creds change (ssh as the process of the terminal) is then named in a plan of the creds
repository. It is not made here.

## G. Security rules

1. A secret never reaches coai. The creds window holds it. coai sends entry ids and checked fields.
2. A command is never built from free text, from a tree label or from a terminal name.
3. A program is started as an executable with an argument list, with a timeout, and its tree is ended.
4. No answer body goes to a log.
5. The spike driver is not in the VSIX.
6. Tasks that touch these rules have `security: true` (4 of 11).

## H. Growth and interruption

Nothing new is stored on disk. The tree is read again on a refresh. The child process of the client is one for each
window and ends with the module. A reconnect that is interrupted by a window reload starts again from zero when the
terminal comes back. The records that coai makes (owner 2026-12-12, option b) are the person's, in `globalState` (key `coai.sessions.saved`, a few hundred bytes for each session: two ids and two short texts, kept until the person removes the session with the remove command; Settings Sync carries them). coai makes no creds entry; a creds entry is deleted by the person in creds only.

## I. Not in E2

- The image paste command and its key binding.
- A live list of the tmux sessions of a VM.
- The creds API v1 of extension.md §5 (the owner replaced it on 2026-11-22).
- Any change of the creds repository.
- The shared VM instance of epoch 2 E2.

## J. Risks, and what the owner decided

1. **The owner is needed** for s1 t2 and s4 t2. The owner said on 2026-12-02 (answer 3, «да») that the creds folder is
   open to agents before hour 0 and that two slots of 30 minutes at the Windows window are given (BUDGET.md section 7).
   While the owner is away, s2 t1 goes on. BUDGET.md says how a wait is counted.
2. **No signal of a drop, or no PNG road.** See rule R1 of section F and rule R2 of section A.
3. **Many consent dialogs.** creds asks for each `creds_create` and, by default, for each run. The plan uses the consent
   setting "once every 12 hours" for the sessions folder. This was not among the five questions that the owner answered
   on 2026-12-02; the owner can change it, and it is no condition of the start.
4. **A Remote-WSL window.** The creds extension runs on the Windows side. S1 records if the road works from an extension
   host in WSL. When it does not, the view says so and works on a local Windows window only.

## K. Build order, test plan, Definition of Done

Order: s1 → s2 → s3 → s4. Tests: each code task is red first. Unit tests use the fake creds MCP (a node script). The host
scenario runs in a real editor on Linux and Windows CI. The epic is done when the `doneWhen` lines of `epic.yaml` hold,
the start budget holds and the real pass is recorded.

## Changes to doneWhen

None today. Both lines are kept as they are. Two changes are possible later, and each needs the approval of the owner
before the fallback counts as done. Each is a plan change of its own: ledger epoch 3 has two entries (3.1, and 3.2 of 2026-12-12: the saved record in coai storage, option b; it changes no `doneWhen` line), so such a change is the third one.

| Rule | Line | When | The line then says |
|---|---|---|---|
| R1 | 2 | no signal of a drop in the spike, or the budget cut | "tree VM → user → session; create/attach/resume; a reattach action on the node; no attach by itself" |
| R2 | 1 | no road gives a PNG with an equal hash | "real Windows/WSL spike: disconnect event recorded; no PNG road through the creds MCP, recorded with the reason" |

## Plan gate 2026-12-02: the accepted findings, and where each one is

| Finding | Where |
|---|---|
| 1. A removed reconnect needs an approved `doneWhen` change, with matching checks | rule R1 (section F); s1 t2, s3 t2, s3 t3, s4 t2; BUDGET.md section 5 |
| 2. The same for "no PNG road" | rule R2 (section A); s1 t2, s4 t2 |
| 3. An attach that fails before a terminal opens | section F; s3 t2, s3 t3 |
| 4. The tree shows saved entries only | section 0; s2 t3, s4 t3 |
| 5. A deadline that knows of the consent dialog | section C; s1 t1, s2 t2 |
| 6. The real pass resumes a known session; the fallback with no id | section E; s3 t1, s3 t3, s4 t2 |

## Notes of 2026-12-06: the creds contract and the `start` request

These notes follow the creds change (creds repository PR 445, `PLAN_open_terminal_attaches_a_session.md` sections 5, 6, 15 and 16, not released). They do not change a line above.

- Attach (section E) is `creds_open_terminal` of the HOST entry with `session` and `sessionMode`; the terminal is titled `Creds SSH: [folder / ]<entry> [<session>]`, and the editor's terminal is found by the `terminal` of the answer. The terminal is transient: its process is ssh and it closes with ssh's exit code.
- Resume (section E): the id of the Claude session is the `resume` field of the structured `start` of the call (a new session runs `claude --resume <id>`; an existing session is only attached). The id is the one read, else the one in the saved command, else none, and the message says so. Nothing is sent as a command string.
- Reconnect (section F): the signal is the exit code of the session terminal (255 a drop; 0 a clean end; 127 after a start: claude was not found, said and not retried; any other code is said and not retried). The reconnect is `attach-only` and sends no start. Rule R1 does not apply (owner decision 2026-12-05).
- An older creds (no `session`, no `start`, or a window that did not start Claude) is the state "update creds" and never a half-working attach.
