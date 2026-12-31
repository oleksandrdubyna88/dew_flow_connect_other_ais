# Spec — epoch 4, E2 "tmux sessions through the creds MCP"

> Status: **in progress, 2026-12-15: the code and the tests of s1, s2 and s3 are done.** Done 2026-12-28: the real pass on the owner's Windows (s4 t2, `RESULTS_e2_proof.md`, with the fix of exit code -1 it found); it showed the real answer of creds for s2 t2 and s3 t1. Not shown by it: Resume's lookup of a stored id on the row. Open: the CI row of the start budget (s4 t1) and the Windows run of the host scenarios (s3 t3, d6). Plan gate 2026-12-02: proceed (codex only; the agy quota was spent); the six accepted findings are in the text (the last section). The owner approved the plan of epoch 4 on 2026-12-02 («одобряю план 4», as the lead gave it). The owner said on 2026-12-12 to finish E2 before epoch 5. After ledger entry 3.2 the whole plan was re-read (2026-12-12): its findings are folded in and listed in the last section.
> Scope: the extension half (`src_vs_code`). No change of the creds repository. Written by the planner from `v2/`, the code
> at main `48ff5c60` and `dew_flow_creds_for_devs` at `origin/main` `e7c6715c`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget: [BUDGET.md](../BUDGET.md); architecture: [extension.md](../../architecture/extension.md) §5, §10 row 2.
> Stories and tasks: the YAML tree under `stories/` (4 stories, 11 tasks, complexity sum 51, no task above complexity 7).

## 0. Goal, and what is there today

Goal: the person sees every SAVED Claude session of every VM in one tree in VS Code and opens one with one click. A
session that drops comes back by itself.

"Saved" is the limit of the claim: the tree lists the sessions that are saved as creds entries, or as coai records (a session made from the view, section E). It does not find a tmux
session that was started in another way; the live list was cut (section 1, decision 1). The view is named "Saved
sessions", and its description says this limit.

What is there today:

- The owner's decision of 2026-11-22: coai uses the creds MCP that exists. No new creds API is built.
- The creds MCP has the tools `creds_list`, `creds_folders`, `creds_create`, `creds_run`, `creds_open_terminal` and
  `creds_exec` (`dew_flow_creds_for_devs · src_mcp/src/UseTools.cs`, `FolderTools.cs`). `creds_create` and every folder
  verb always ask the person. `creds_open_terminal` of creds 1.28.0 (creds-mcp 0.13.0) opens one session of a host entry (`entry`, `session`, `sessionMode`, `start`) and answers `{opened, session, sessionMode, start, reused, terminal, window}`.
- A creds entry of kind `terminal` holds a saved command and can run it on a saved SSH connection. creds names its
  session terminals `Creds SSH: [folder / ]<entry> [<session>]` (creds PR 445, released 2026-12-12 as extension 1.28.0 and creds-mcp 0.13.0); the older shape `Creds: <host> / <session>` is still read. The `terminal` of an answer is `<entry> [<session>]`, the last part of that title.
- The extension already reads that name with one pattern (`src_vs_code/src/credsSession.ts`), joins a restored chat with
  its terminal (`terminalReattach.ts`) and reads the Claude session of a terminal (`readRemoteSession` in
  `remoteSessionHost.ts`).
- Before this epic there was no view `coai.sessions`, no module `shell/modules/sessions`, and no client of the creds MCP in the extension; s2 and s3 built them.
- Two facts are not known (extension.md §10 row 2): does a dropped ssh close the creds terminal with an exit code, and can
  a file go to the host through the MCP. Story 1 measures both.

## 1. Decisions that change extension.md

1. **The tree is built from creds entries, not from a live `tmux list-sessions`.** A live list needs one `creds_exec` call
   for each VM, and each call can ask the person. The tree shows the sessions that are saved as creds entries, and the records of coai (section D).
2. **The image paste is not built.** `doneWhen` asks for the PNG round trip in the spike only. The command
   `coai.pasteImageToSession` moves out (BUDGET.md, Cut to fit).
3. **The reconnect depends on the spike.** When a dropped session gives no signal, the product gets a reattach action on
   the tree node and no automatic retry (section F).

## A. Story 1: the spike (real Windows and WSL)

A driver outside the product bundle (`src_vs_code/scripts/spike-sessions/`; deleted when E2 closed, where to find it is the last section of `RESULTS_s1_spike.md`). It needs the owner at the Windows window for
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
a tree provider whose first call loads the module. Activation registers and sets one timer, the step of the window's
start (section H, issue #1221), and does nothing else: `entryPurity.test.ts` and the entry firewall hold it. The 2 s budget is measured again in s4.

## C. The client of the creds MCP (`credsMcpClient.ts`)

One road, used by every call. It starts the creds MCP as a program with an argument list (the road of S1) and speaks
`initialize` and `tools/call`. The child tree ends when the module is disposed. `dispose()` and `stop()` are one shutdown: every caller of `stop()` waits for the trees of all children, also of one whose leader has already exited. A tree that was not confirmed gone is said once on the console. Limit on Windows: a descendant of a child that exited by itself is neither ended nor seen.

**Two deadlines.** A call that never asks the person (`creds_list`, `creds_folders`) has 30 seconds. A call that can
open a consent dialog (`creds_create`, `creds_run`, `creds_open_terminal`, `creds_exec`; the list of S4) has a consent
deadline of 5 minutes, and the view shows "waiting for your answer in creds" with a cancel action. Calls are matched by
their id, so a call that waits holds no other call. A deadline or a cancel ends that one call; the client stays
usable. When S4 shows that creds answers no second call while a dialog is open, the client queues and says so.

A refusal of creds comes as a normal result with the body `{error, hint}`. The client reads the body before it believes a
call. The person sees `error` and `hint` as creds wrote them. A creds MCP that is absent, too old or silent gives one
sentence that names the cure. None of these is shown as an empty tree.

**A child that ends (re-review 2026-12-12, finding 3).** When the child exits or fails, every call in flight ends at once with the same clear error ("the creds MCP ended"), a call that waits for the person too; the handle is cleared, so the next call starts a new child and initializes it again. No call waits for its deadline on a child that is gone. The test holds two calls in flight when the child exits.

**An older creds (findings 1 and 7).** The client reads `tools/list` of the child before it sends a session call: when the tool `creds_open_terminal` has no `session` argument, or no `start` argument for a call that sends one (`inputSchema.properties`), the call is not sent, and the state is "update creds" (creds extension 1.28.0 and creds-mcp 0.13.0 or newer; section K). A tool that is not listed gives the same state. A `tools/list` that got no answer in time is not final: the next call that carries a session argument asks for it once more, and calls that wait at the same time share that request. An answer without the arguments, or an error answer, is final. An answer with no echo of the session or of the start is an older window and the same state. The tests use a fake creds MCP that lists the old schema.

**A local cancel or deadline is not the end of the dialog in creds (finding 5).** creds does not cancel its consent dialog when coai stops waiting. The client keeps the call, and the guard of its session, until creds answers or the child ends, with no time cut-off (a dialog of creds that nobody answers stays open, so a cut-off would let a second terminal open later; the sentence the person gets says to answer or close that dialog): while it is possible, no second open of the SAME host entry and session is sent (the person is told why; the reconnect counts a failed try), and an answer that comes late is handed to the module. A late "opened" is reconciled: a create that was waited for becomes a provisional record with its terminal (section E); an attach of a known row is tracked by the reconnect; any other terminal is said. A late answer that is not an opened session records nothing. The guard ends with the answer of creds or with the end of the child (an answer that is not an opened session, a refusal included, ends it too).

## D. The tree (`sessionsTree.ts`)

A pure function of the answers of `creds_folders` and `creds_list` and of the saved records of coai (owner 2026-12-12, option b: the record of a session made from the view lives in coai's own storage):

- **VM**: a host entry or a folder of the sessions folder.
- **OS user**: the user of the entry. Of a local target it is the OS user there. Records without one get it by themselves after the rows are drawn (`src/localUsers.ts`, issue #1211): one try for each target in a window, which fills the records that lack a user at that moment; a later record, or a failed try, waits for an attach, a resume or the next window. A WSL, Linux or macOS window uses its own user. A Windows window runs `id -un` in the distro, only when WSL lists it as running (at most 4 looks, 20 s apart). A stopped distro is not started for it, except when it is stopped in the moment between that list and the read.
- **Session**: a `terminal` entry whose saved command starts a tmux session, or a coai record. A creds entry and a record of the same (host entry id, session name) are one row, marked as in both.
- A record whose host entry is not in a list of creds that was read is the row "host not found on this machine" (finding 8; a record synced from another machine, or a host entry no longer opened to agents): Remove works on it, attach and resume say why they cannot, and creds is never called with that id. A list that could not be read says nothing about the host, so no record is marked then.
- A record is shown whatever creds answered: a locked, refused, unreachable or partial answer never removes one; the view then shows creds' sentence and the records.

Opening the view makes two calls and no ssh connection. A name that does not pass the classes of `credsSession.ts` is
shown as text with the reason and has no action. A state that was not read is "not known", never "stopped".

## E. Create, attach, resume (`sessionCommands.ts`)

- **Create** (owner 2026-12-12, option b): `creds_open_terminal` of the host entry with the session, `create-or-attach` and a structured `start` of Claude Code; then, only when the terminal has proved itself (finding 4: "opened" says that the editor made a terminal, not that ssh connected or that Claude started), a record in coai's own storage (`globalState`, registered with `setKeysForSync`) that holds the host entry id, the session name, display text, for a local session the folder of its Claude (issue #1233), and an OPTIONAL Claude session id (owner 2026-12-12: a UUID, checked on write and on read, never free text; not a credential, it grants nothing). The id that was typed at create is stored with the record; a later resume that reads an id updates it; a resume of a record sends it as the `resume` field of the structured `start`. The record is PROVISIONAL after the answer: it is written when the session's terminal has stayed up 15 seconds, or has ended with code 0 or with no code (a close by the person); it is dropped, and the person is told why, when the terminal ends sooner with a failing code (255: ssh could not connect or the connection was lost; 127: `claude` was not found on the host; any other code is named); a terminal that creds only showed (`reused`) confirms at once, unless the first open of the session still waits for its proof (then that wait goes on), and it never replaces the Claude session id that the record holds, because it started no Claude; a window that ends first writes nothing. The reconnect (section F) is armed for a new session only by its confirmation: a create that exits 255 within the confirm time, before the write of the record has started, drops the record and makes no reconnect try. One exception: a terminal that exits 255 while the write of the record is pending (the terminal is no longer open) is still a drop; the reconnect is armed after the write, the close is then delivered, and one attach follows (`sessionsCreateReconnect.test.ts`). The record is keyed by (host entry id, session name) and a save is an UPSERT on confirm: a save with no Claude session id keeps the id that the stored record holds, a new id replaces it. It is built from three checked fields only: the host entry id, a session name of the session class, and an optional resume id that is a UUID (sent as the `resume` field at the first open, and kept in the record). Free text never reaches a call. creds asks the person; a declined dialog leaves no record. No `creds_create` is made: creds refuses a host on a terminal entry.
- **Remove**: a coai record is deleted after the person confirms; a creds entry is never deleted by coai (the sentence says to remove it in creds); a session in both loses the record and keeps the row until the creds entry is removed. The tmux session on the host is never touched.
- **Attach**: `creds_open_terminal` of the HOST entry with `session` and `sessionMode` (`create-or-attach` for a person, `attach-only` for the reconnect); the terminal is titled `Creds SSH: [folder / ]<entry> [<session>]` and is found by the `terminal` of the answer, so the terminal match and the reattach of a restored chat work on it (the tests drive the title of the 1.28.0 shape through both). The remote read of a running Claude session does NOT work on it: the resume reader's road refuses a `Creds SSH:` title with its own sentence before any consent or ssh (the terminal was opened by creds over its own connection and its entry is no ssh host of coai), so the view cannot read an id from the terminal; resume takes the id of the record or of the saved command. For a session that creds saves, what a plain attach starts in a NEW session comes only from the saved command of its entry (a command that starts no Claude starts none, also when a record holds an id; Resume is the action that uses the id).
- **Resume**: ONE order of the id of the Claude session: the id that `readRemoteSession` reads (the view passes no reader yet: creds cuts the output of `creds_exec` at 256 KB and every read would open a consent dialog, so the owner chose to keep the id in the record), then the Claude session id of the coai record (a UUID), then the id in the saved command of the creds entry, else the command opens the session with a start of Claude that has no id (an existing session is only attached) and says that no id was found; an id that is not a UUID is no id. A plain attach that starts Claude in a new session (the saved command starts it, or the session is a record of coai alone) uses the record's id before the saved command's too; one whose saved command starts no Claude starts none (Attach).
  a test holds this fallback. The real pass resumes a session whose id was written down before, and checks that id.

### The Claude of a local session (`localClaude.ts`, issue #1233)

A record of a LOCAL session (a WSL distro, this machine) follows the Claude that really runs in its tmux session. Before, a Resume that only attached kept an id that coai had made, the record had no folder, and an id that Claude did not find started a new, empty conversation without a word.

- **Read**: before an adopt, a create, an attach and a resume, and every 60 seconds while a terminal of the session is open in the window (the first read is when the module starts; `coai.sessions.localOpen` of the workspace says that a local session was open, and then the module is loaded at the start of the window as for the SSH tabs, because the editor revives those terminals itself). One fixed script on the target asks tmux for the session, finds the `claude` processes under its panes and reads the file that Claude Code keeps for each running process (`~/.claude/sessions/<pid>.json`: id, folder, start time). That file is not a documented interface: what cannot be read is "not known" and changes nothing. On Linux the start time in the file must be the one of the process, because a pid is used again after a restart; macOS has no such check. A distro that does not run is not started for the read of every minute.
- **Kept**: the id and the folder, in one write, and the last five ids that were replaced (`earlier`); the tooltip of the row then shows how to open the current one and each of them. A slow read never replaces what a newer read of the same session kept. The editor revives a terminal after a restart with its OLD words, so a conversation that was changed with `/clear` or `/resume` after the terminal was opened comes back as the older one, and the later id is then in `earlier`. The running Claude wins over the id of the record and over a typed one. `/clear` and `/resume` inside Claude are followed too.
- **An id is made** only when tmux says that there is no such session and no id is known. An answer that is not clear is not "no session".
- **Start**: a known id is `claude --resume <id>` in the kept folder and nothing else. Exit codes 0 and 127 (no `claude`) close the session. After any other code the words of Claude stay on the screen with one line of coai and a login shell; no new conversation is started. Only an id made just now starts one (`--session-id`).
- The creds road is not changed: creds builds its start line (`resumeIfSaved`), and a read would open its dialog.

## F. Reconnect (`sessionReconnect.ts`)

A pure state machine with a timer seam.

| Event | What it does |
|---|---|
| exit code 255 of the session terminal (the connection was lost; the signal of the creds contract, 2026-12-06), or -1 (the code the editor reported for ssh.exe on Windows when the server ended the ssh session, measured 2026-12-28; other losses on Windows were not measured) | attach only, after 1, 2, 4, 8, 16, 30, 60 s, then 60 s again; at most 10 tries; then one message |
| an attach that fails before a terminal opens and a retry can mend it (a deadline; the child of creds ended; a second open held back because an earlier one may still be answered) | it counts as a try; the next try comes by the same backoff and the same limit |
| an attach that no retry mends (an explicit refusal or decline, a cancel, no creds MCP, "update creds", a session that is gone) | the tries end at once and ONE message says why, with a manual "Attach again" action (finding 2) |
| the session stayed alive 30 s | the count is reset |
| exit code 0 (a clean end: tmux detached or ended), a close by the person, a removed session | no try, and nothing is said |
| exit code 127 after a `start` (`claude` was not found on the host); any other non-zero code (not 255 or -1, the drop codes above) | ONE message with the code and the reason; no try (a retry would end the same way) |
| a new session whose provisional record is not yet confirmed (section E) | the reconnect is not armed: a create that exits 255 within the confirm time drops the record and makes no try; a confirmed session whose terminal is open is armed |

**Rule R1, no automatic reconnect: RETIRED (owner 2026-12-05).** The signal of a drop is the exit code of the session terminal (255), so the automatic reconnect stays and `doneWhen` line 2 is kept as it is. What follows is the history of the rule. Two things can remove the automatic reconnect: S2 shows no signal for a dropped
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

Nothing new is stored on disk except the records in `globalState` and the open SSH tabs of a window in `workspaceState` (both below). The tree is read again on a refresh. The child process of the client is one for each
window and ends with the module. A reconnect that is interrupted by a window reload is not resumed as such. Since issue #1221 the window remembers which SSH sessions have a tab (`workspaceState`, key `coai.sessions.openTabs`: the host entry id and the session name, nothing else), attaches them again when the window starts, with nothing of coai opened (the step of `shell/entry.ts`, 1 s after the activation; when the sidebar was asked for by then, it starts this work after its `menuReady`, and the step looks once more 6 s later, also when no menu ever came), attach only and one call at a time (`src/openTabs.ts`, `src/restoreTabs.ts`), and arms the reconnect for them and for the local terminals that the editor revives. An exit 255 of a terminal that is not tracked makes no try. The records that coai makes (owner 2026-12-12, option b) are the person's, in `globalState` (key `coai.sessions.saved`, a few hundred bytes for each session: two ids, two short texts and an optional UUID, kept until the person removes the session with the remove command; Settings Sync carries them). coai makes no creds entry; a creds entry is deleted by the person in creds only. **Known limit (finding 24):** Settings Sync replaces the whole `coai.sessions.saved` array, so with two machines that change the list at the same time the last writer wins and a record of the other machine can be lost. Two windows of one profile share the list through the editor, and a window that writes before the other's change has reached it replaces that change; the person repeats the action, and no remote session is touched. A record on a machine whose creds lacks its host entry stays and is shown as "host not found on this machine" (section D).

## I. Not in E2

- The image paste command and its key binding.
- A live list of the tmux sessions of a VM.
- The creds API v1 of extension.md §5 (the owner replaced it on 2026-11-22).
- Any change of the creds repository.
- The shared VM instance of epoch 2 E2.

## J. Risks, and what the owner decided

1. **The owner is needed** for s1 t2 and s4 t2. One ssh host entry is opened to agents in creds before the real run; its dialog comes from `creds_open_terminal` and follows that entry's consent setting. The owner said on 2026-12-02 (answer 3, «да») that the creds folder is
   open to agents before hour 0 and that two slots of 30 minutes at the Windows window are given (BUDGET.md section 7).
   While the owner is away, s2 t1 goes on. BUDGET.md says how a wait is counted.
2. **No signal of a drop, or no PNG road.** See rule R1 of section F and rule R2 of section A.
3. **Many consent dialogs.** The dialog of an open comes from `creds_open_terminal` and follows the consent setting of the HOST entry (only one ssh host entry needs to be open to agents); creds asks for each run by default. The plan uses the consent
   setting "once every 12 hours" on the host entry. This was not among the five questions that the owner answered
   on 2026-12-02; the owner can change it, and it is no condition of the start.
4. **A Remote-WSL window.** The creds extension runs on the Windows side. S1 records if the road works from an extension
   host in WSL. When it does not, the view says so and works on a local Windows window only.

## K. Build order, test plan, Definition of Done

**Prerequisite (findings 1 and 7):** the creds extension 1.28.0 or newer and creds-mcp 0.13.0 or newer, both released 2026-12-12. An older creds is the state "update creds" (section C), never a half-working attach.

**To reconcile with the s1 t2 result table before s4 (re-review round 2, finding 4):** s2 and s3 were built before the owner's real run of s1 t2, so these behaviours are what the code does and are not yet measured: the WSL road (`CREDS_MCP_WINDOWS_BINARY`, the Linux half of a Remote-WSL host) against the S1 table of roads, and the queuing of calls while a consent dialog is open (S4: the client sends a second call at once and does not queue, and a plain call waits on its own 30 s). Where the table differs, the code or the text changes before s4 starts.

Order: s1 → s2 → s3 → s4. Tests: each code task is red first. Unit tests use the fake creds MCP (a node script). The host
scenario runs in a real editor in the CI job `extension · a real editor`, which runs on Linux only (`ubuntu-latest`, `npm run test:host`) and reports without blocking (`continue-on-error`); no CI job runs it on Windows, so its Windows run is the owner's real pass (s4 t2). The epic is done when the `doneWhen` lines of `epic.yaml` hold,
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

These notes follow the creds change (creds repository PR 445, `PLAN_open_terminal_attaches_a_session.md` sections 5, 6, 15 and 16, not released). They changed the text above where it spoke of the older creds shapes (the title in sections 0 and E, the attach in section E); they changed no `doneWhen` line.

- Attach (section E) is `creds_open_terminal` of the HOST entry with `session` and `sessionMode`; the terminal is titled `Creds SSH: [folder / ]<entry> [<session>]`, and the editor's terminal is found by the `terminal` of the answer. The terminal is transient: its process is ssh and it closes with ssh's exit code.
- Resume (section E): the id of the Claude session is the `resume` field of the structured `start` of the call (a new session runs `claude --resume <id>`; an existing session is only attached). The id follows the one order of section E (the id read, then the record's, then the saved command's), else none, and the message says so. Nothing is sent as a command string.
- Reconnect (section F): the signal is the exit code of the session terminal (255 a drop, and -1 too: the code the editor reports for ssh.exe on Windows when the connection is lost, measured in the owner's pass of 2026-12-28; 0 a clean end; 127 after a start: claude was not found, said and not retried; any other code is said and not retried). The reconnect is `attach-only` and sends no start. Rule R1 does not apply (owner decision 2026-12-05).
- An older creds (no `session`, no `start`, or a window that did not start Claude) is the state "update creds" and never a half-working attach.

## Re-review 2026-12-12 (after ledger entry 3.2): the accepted findings, and where each one is

The whole-plan re-review read this SPEC at commit 0884474a and gave "revise" with nine findings. All nine were accepted. They are re-review findings, not plan changes, so they are no ledger entries. The text fixes of the second read (the judge, 2026-12-12) are in the same commit.

| Finding | Where |
|---|---|
| 0 and 6. The terminal title is `Creds SSH: [folder / ]<entry> [<session>]` | sections 0 and E; the test of the real title in `sessionsRealTitle.test.ts` |
| 1 and 7. creds 1.28.0 and creds-mcp 0.13.0 are required; how an older creds is told | sections C and K; the old-creds tests of the client |
| 2. Reconnect stops at once on what no retry mends | section F; `sessionReconnect.test.ts`, `sessionsReconnector.test.ts`, `sessionCommands.test.ts` |
| 3. A child that ends fails every call and is respawned | section C; the two-calls test of the client |
| 4. A record only after a real start | section E; `sessionRecordConfirm.test.ts` |
| 5. A local cancel does not cancel the dialog in creds | section C; the lingering tests of the client, `sessionsLate.test.ts` |
| 8. A synced record whose host entry this machine lacks | sections D and H; the tree, controller and command tests |

Round 2 of the re-review (the same day, at ea4f96e2, proceed) had six findings to fold in: the reconnect arms only after the confirmation (sections E and F; `sessionsCreateReconnect.test.ts`); the exit-code rules and the retired rule R1 (section F); the upsert that keeps a stored id (section E; `sessionRecords.test.ts`); one order of the resume id (section E; `sessionCommands.test.ts`); the status of s1 and the list to reconcile before s4 (the status line and section K); and a late answer with no time cut-off (section C; `credsMcpClient.test.ts`). Two findings were rejected with reasons and are not built: a remote start signal needs a second consent, and a pending create is not persisted across a reload.

Two owner answers of 2026-12-12 followed the re-review, and neither is a new ledger line. (A) The record KEEPS an optional Claude session id (a UUID, checked on write and on read, never free text; it is not a credential and grants nothing): it completes entry 3.2 as the owner answered, and sections E and H and the pass step of `todo.md` say so. (B) E2 stays in epoch 4 as the owner's recorded exception to the 50-hour limit, and epoch 5 starts after E2: it is the budget record of `BUDGET.md` section 0.
