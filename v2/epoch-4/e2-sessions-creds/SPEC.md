# Spec — epoch 4, E2 "tmux sessions through the creds MCP"

> Status: **plan only, nothing built, 2026-12-02.** No plan gate yet. The owner has not approved the plan of epoch 4.
> Scope: the extension half (`src_vs_code`). No change of the creds repository. Written by the planner from `v2/`, the code
> at main `48ff5c60` and `dew_flow_creds_for_devs` at `origin/main` `e7c6715c`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget: [BUDGET.md](../BUDGET.md); architecture: [extension.md](../../architecture/extension.md) §5, §10 row 2.
> Stories and tasks: the YAML tree under `stories/` (4 stories, 11 tasks, complexity sum 49, no task above complexity 6).

## 0. Goal, and what is there today

Goal: the person sees every Claude session on every VM in one tree in VS Code and opens one with one click. A session that
drops comes back by itself.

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

The result file ends with the table "the product may rely on". Every later story reads that table.

## B. The module and the view

`shell/modules/sessions/index.ts` → `dist/modules/sessions.js`, one more row in `scripts/bundle-entries.json` with a byte
budget. The view `coai.sessions` is in `package.json` with the activation event `onView:coai.sessions`. The entry registers
a tree provider whose first call loads the module. Activation does nothing else: `entryPurity.test.ts` and the entry
firewall hold it. The 2 s budget is measured again in s4.

## C. The client of the creds MCP (`credsMcpClient.ts`)

One road, used by every call. It starts the creds MCP as a program with an argument list (the road of S1), speaks
`initialize` and `tools/call`, and has a timeout of 30 seconds for each call. The child tree ends on a timeout and when
the module is disposed.

A refusal of creds comes as a normal result with the body `{error, hint}`. The client reads the body before it believes a
call. The person sees `error` and `hint` as creds wrote them. A creds MCP that is absent, too old or silent gives one
sentence that names the cure. None of these is shown as an empty tree.

## D. The tree (`sessionsTree.ts`)

A pure function of the answers of `creds_folders` and `creds_list`:

- **VM**: a host entry or a folder of the sessions folder.
- **OS user**: the user of the entry.
- **Session**: a `terminal` entry whose saved command starts a tmux session.

Opening the view makes two calls and no ssh connection. A name that does not pass the classes of `credsSession.ts` is
shown as text with the reason and has no action. A state that was not read is "not known", never "stopped".

## E. Create, attach, resume (`sessionCommands.ts`)

- **Create**: `creds_create` of a terminal entry in the sessions folder. The command is built from three checked fields
  only: the host entry id, a session name of the session class, and an optional resume id that is a UUID. Free text never
  reaches the command. creds asks the person.
- **Attach**: the entry is opened through the tool that the spike chose. The terminal has the creds name, so the existing
  readers work on it.
- **Resume**: the id of the Claude session comes from `readRemoteSession`. With no id the command attaches and says so.

## F. Reconnect (`sessionReconnect.ts`)

A pure state machine with a timer seam.

| Event | What it does |
|---|---|
| the dropped-session signal of S2 | attach only, after 1, 2, 4, 8, 16, 30, 60 s, then 60 s again; at most 10 tries; then one message |
| the session stayed alive 30 s | the count is reset |
| exit code 0, a close by the person, a removed session | no try |

**The stop rule.** When S2 shows no signal for a dropped session, the backoff is not built. The tree node gets a
`reattach` action, the result file says so, and the second `doneWhen` line is reported as not met for "reconnect
backoff". A creds change (ssh as the process of the terminal) is then named in a plan of the creds repository. It is not
made here.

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
terminal comes back. The creds entries that coai makes are the person's: creds lists them and the person deletes them.

## I. Not in E2

- The image paste command and its key binding.
- A live list of the tmux sessions of a VM.
- The creds API v1 of extension.md §5 (the owner replaced it on 2026-11-22).
- Any change of the creds repository.
- The shared VM instance of epoch 2 E2.

## J. Risks, and what only the owner can answer

1. **The owner is needed** for s1 t2 and s4 t2 (about 30 minutes each). While the owner is away, s2 goes on with the
   fake creds MCP. BUDGET.md says how the wait is counted.
2. **No signal of a drop.** See the stop rule of section F.
3. **Many consent dialogs.** creds asks for each `creds_create` and, by default, for each run. Question for the owner:
   may the sessions folder have the consent setting "once every 12 hours"? The plan recommends yes.
4. **A Remote-WSL window.** The creds extension runs on the Windows side. S1 records if the road works from an extension
   host in WSL. When it does not, the view says so and works on a local Windows window only.

## K. Build order, test plan, Definition of Done

Order: s1 → s2 → s3 → s4. Tests: each code task is red first. Unit tests use the fake creds MCP (a node script). The host
scenario runs in a real editor on Linux and Windows CI. The epic is done when the `doneWhen` lines of `epic.yaml` hold,
the start budget holds and the real pass is recorded.

## Changes to doneWhen

None. Both lines are kept as they are. The part "reconnect backoff" of line 2 has the stop rule of section F; when the
stop rule applies, the lead records the change.
