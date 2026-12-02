# Plan bundle: v2 epoch 4 e2-sessions-creds

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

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
terminal comes back. The creds entries that coai makes are the person's: creds lists them and the person deletes them.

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
before the fallback counts as done. Each is a plan change of its own: ledger epoch 3 has its one allowed change (entry 3.1), so such a change is the second one and stops the plan for a whole re-review.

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

## epic.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: e2-sessions-creds
title: "tmux sessions through the creds MCP (spike = story 1)"
mvp: true
half: extension
dependsOn: []
doneWhen:
  - "real Windows/WSL spike: disconnect event recorded; PNG round-trip hash matches"
  - "tree VM → user → session; create/attach/resume; reconnect backoff; no retry on 0"
spec: SPEC.md
```

## stories/s1-spike/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s1-spike
title: "Real Windows and WSL spike: the road to the creds MCP, what a dropped session looks like, and a PNG round trip with its hash"
dependsOn: []
```

## stories/s1-spike/tasks/t1-spike-driver/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-spike-driver
title: "A spike driver outside the product bundle: it speaks to the creds MCP, opens a session terminal, records the close event and sends a PNG"
kind: code
complexity: 5
dependsOn: []
parallel: false
security: true
files:
  - src_vs_code/scripts/spike-sessions/driver.ts
  - src_vs_code/scripts/spike-sessions/README.md
dod:
  - id: d1
    item: "the driver is not in scripts/bundle-entries.json and not in the VSIX; it starts the installed creds MCP as a stdio client from the extension host, calls initialize and tools/list, and records the tool names"
  - id: d2
    item: "it opens one session terminal through creds_run or creds_open_terminal on an entry the owner opened to agents, and records for onDidCloseTerminal: the terminal name, exitStatus.code and exitStatus.reason, for three cases: the tmux session is ended, the ssh connection is cut, the person closes the terminal"
  - id: d3
    item: "it sends a PNG of less than 100 KiB to the host through the road it names (creds_exec or another verb) and compares the sha256 of the file on the host with the local one"
  - id: d4
    item: "it records which calls open a consent dialog in creds, if creds answers a second call while a first call waits for the person, and how long creds itself waits for the person before it gives up"
  - id: d5
    item: "the driver holds no credential and no command text of its own beyond the fixed lines of the README; every call that creds refuses is recorded with its error and hint as creds wrote them"
```

## stories/s1-spike/tasks/t2-run-and-record/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-run-and-record
title: "The run on the owner's Windows with a WSL or VM host, recorded as facts and as the rules the product may rely on"
kind: measure
complexity: 3
dependsOn:
  - t1-spike-driver
parallel: false
security: false
files:
  - v2/epoch-4/e2-sessions-creds/RESULTS_s1_spike.md
dod:
  - id: d1
    item: "the file has one row for each fact: the road to the creds MCP on a Windows host and on a Remote-WSL host, the tools found, the three close events, the PNG hash pair, the consent dialogs that appeared and how long each call took"
  - id: d2
    item: "the file ends with a table \"the product may rely on\": the signal of a dropped session (or \"none\"), the signal of a clean end, the PNG road (or \"none, needs a creds change\"), each with the row that proves it"
  - id: d3
    item: "when the dropped session gives no signal, the file says so and the lead asks the owner at once (rule R1 of the SPEC): the automatic reconnect is left out only with the approved change of doneWhen line 2; no change of the creds repository is made in this epic"
  - id: d4
    item: "when no road gives a PNG with an equal hash on the host, the file says so and the lead asks the owner at once (rule R2 of the SPEC): \"no PNG road\" is a result of this story only with the approved change of doneWhen line 1; without it the story is not done"
```

## stories/s2-client-and-tree/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s2-client-and-tree
title: "The sessions module: a lazy view, the one client of the creds MCP, and the tree VM, user, session"
dependsOn:
  - s1-spike
```

## stories/s2-client-and-tree/tasks/t1-sessions-module/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-sessions-module
title: "The module shell/modules/sessions and the view coai.sessions, loaded only when the view is opened"
kind: code
complexity: 5
dependsOn: []
parallel: false
security: false
files:
  - src_vs_code/shell/modules/sessions/index.ts
  - src_vs_code/shell/entry.ts
  - src_vs_code/shell/ids.ts
  - src_vs_code/shell/lazy.ts
  - src_vs_code/package.json
  - src_vs_code/scripts/bundle-entries.json
  - src_vs_code/src/test/entryPurity.test.ts
dod:
  - id: d1
    item: "package.json has the view coai.sessions and the activation event onView:coai.sessions; the entry registers a tree provider whose first call loads the module, and nothing else"
  - id: d2
    item: "the bundle dist/modules/sessions.js is in bundle-entries.json with a byte budget and the rule that it does not hold the runtime state; the entry bundle stays inside its 16 KiB budget"
  - id: d3
    item: "entryPurity.test.ts and the entry firewall pass: activation makes no file, process, network or settings call for the new view"
```

## stories/s2-client-and-tree/tasks/t2-creds-client/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-creds-client
title: "credsMcpClient: the one road from the extension to the creds MCP, with a timeout and with refusals passed on as creds wrote them"
kind: code
complexity: 7
dependsOn:
  - t1-sessions-module
parallel: false
security: true
files:
  - src_vs_code/src/credsMcpClient.ts
  - src_vs_code/src/test/credsMcpClient.test.ts
  - src_vs_code/src/test/fakeCredsMcp.mjs
dod:
  - id: d1
    item: "red first; the client starts the creds MCP by the road of the spike as a program with an argument list, never a shell line; a call that never asks the person (creds_list, creds_folders) has a deadline of 30 seconds; a call that can open a consent dialog (the list of the spike: creds_create, creds_run, creds_open_terminal, creds_exec) has a consent deadline of 5 minutes, and the view shows \"waiting for your answer in creds\" with a cancel action"
  - id: d2
    item: "calls are matched by their id, so a call that waits for the person holds no other call: the test delays the consent of a create call past 30 seconds on a fake clock, and a list call made in that time is answered; when the spike recorded that creds answers no second call while a dialog is open, the client queues the calls and the view says what it waits for"
  - id: d3
    item: "a deadline that passes or a cancel ends that one call with a sentence, and the client stays usable; the child tree is ended when the module is disposed, and it is started again only when it answers no call"
  - id: d4
    item: "an answer whose body is {error, hint} is a refusal: the person sees both texts as creds wrote them; it is never shown as an empty list or as a success"
  - id: d5
    item: "a creds MCP that is not installed, is too old for a tool, or does not answer gives one sentence that says what to install or open; the tree shows that sentence, not a spinner"
  - id: d6
    item: "the client sends only entry ids and the checked fields of s3; no answer body is written to a log; the fake creds MCP of the test is a node script that speaks the same lines"
```

## stories/s2-client-and-tree/tasks/t3-tree/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-tree
title: "sessionsTree: VM, then OS user, then session, built from the creds folders and entries; no connection until a node is opened"
kind: code
complexity: 5
dependsOn:
  - t2-creds-client
parallel: false
security: true
files:
  - src_vs_code/src/sessionsTree.ts
  - src_vs_code/src/credsSession.ts
  - src_vs_code/src/test/sessionsTree.test.ts
dod:
  - id: d1
    item: "red first; the tree is a pure function of the answers of creds_folders and creds_list: a VM is a host entry or folder of the sessions folder, a user is the user of the entry, a session is a terminal entry whose saved command starts a tmux session"
  - id: d2
    item: "a host or session name that does not pass the classes of credsSession.ts is shown as text with the reason and has no action; the classes are reused, not copied"
  - id: d3
    item: "opening the view makes one creds_folders call and one creds_list call and no ssh connection; a refresh command reads again; an empty list shows the sentence of creds about opening entries to agents"
  - id: d4
    item: "the view shows each session with its state as known (open in this window, or not known); a state that was not read is shown as not known, never as stopped"
  - id: d5
    item: "the view is named \"Saved sessions\" and its description says that it lists the sessions saved in creds and that a tmux session started in another way is not listed; no text of the view or of a command says \"all sessions\""
```

## stories/s3-create-attach-reconnect/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s3-create-attach-reconnect
title: "Create, attach and resume a session, and reconnect with a backoff when the session drops; never after a clean end"
dependsOn:
  - s2-client-and-tree
```

## stories/s3-create-attach-reconnect/tasks/t1-create-attach-resume/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-create-attach-resume
title: "The three commands: a session entry made from checked fields only, attach through creds, resume with the id of the Claude session"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: true
files:
  - src_vs_code/src/sessionCommands.ts
  - src_vs_code/shell/modules/sessions/index.ts
  - src_vs_code/package.json
  - src_vs_code/shell/ids.ts
  - src_vs_code/src/test/sessionCommands.test.ts
dod:
  - id: d1
    item: "red first; create calls creds_create for a terminal entry in the sessions folder; its command is built from three checked fields only: the host entry id, a session name of the session class, and an optional resume id that is a UUID; free text never reaches the command"
  - id: d2
    item: "attach opens the entry through the tool that the spike chose; the terminal has the name Creds: <host> / <session>, so the existing readers of credsSession.ts and terminalReattach.ts work on it"
  - id: d3
    item: "resume takes the session id from the existing reader of the Claude session (readRemoteSession of remoteSessionHost.ts) and adds it as the resume id; when no id is read, it attaches without one and says so"
  - id: d4
    item: "the fallback is tested: with no session id read, the command line has no resume part, the terminal attaches, and the message says that no id was found"
  - id: d5
    item: "a refusal of creds (the person said no, the folder has no create right) is shown with its hint and changes nothing in the tree"
```

## stories/s3-create-attach-reconnect/tasks/t2-reconnect/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-reconnect
title: "sessionReconnect: a pure state machine with a timer seam: backoff 1, 2, 4, 8, 16, 30, 60 seconds, at most 10 tries, no try after exit code 0"
kind: code
complexity: 6
dependsOn:
  - t1-create-attach-resume
parallel: false
security: false
files:
  - src_vs_code/src/sessionReconnect.ts
  - src_vs_code/src/test/sessionReconnect.test.ts
dod:
  - id: d1
    item: "red first; on the dropped-session signal of the spike the machine asks for an attach after 1 s, then 2, 4, 8, 16, 30 and 60 s, then 60 s again, and stops after 10 tries with one message"
  - id: d2
    item: "an attach that fails before a terminal opens (creds refused it, the call passed its deadline, the creds MCP is gone) is an event of the machine: it counts as a try, and the next try comes by the same backoff and the same limit of 10; the test has two failed attaches and then one that works"
  - id: d3
    item: "a session that stayed alive 30 seconds resets the count; exit code 0, a terminal the person closed and a session the person removed never start a try"
  - id: d4
    item: "the reconnect is attach only: it never creates an entry and never sends keys; the test drives the timer seam and waits no real second"
  - id: d5
    item: "when the spike found no signal of a dropped session, rule R1 of the SPEC decides: with the approved change of doneWhen line 2 this task builds the reattach action of the tree node only, and the result file says that no automatic reconnect exists; without that approval the task stays open and the epic is not done"
```

## stories/s3-create-attach-reconnect/tasks/t3-host-scenario/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-host-scenario
title: "The host scenario in a real editor with the fake creds MCP: the tree, create, attach, a drop with code 255 and then a clean end"
kind: test
complexity: 6
dependsOn:
  - t2-reconnect
parallel: false
security: false
files:
  - src_vs_code/src/test/host/sessionsScenario.ts
  - src_vs_code/src/test/host/scenarios.ts
dod:
  - id: d1
    item: "the scenario opens the view in a real editor run, finds the VM, the user and the session of the fake, creates a session and attaches to it"
  - id: d2
    item: "the fake terminal ends with code 255: one attach follows after the first delay; it ends with code 0: no attach follows; ten drops in a row end with the one message"
  - id: d3
    item: "an attach that the fake refuses two times and then accepts ends attached, with the first two delays of the backoff between the tries"
  - id: d4
    item: "resume with a known session id opens the entry with that id; resume with no id attaches and shows the message"
  - id: d5
    item: "when rule R1 removed the automatic reconnect, the scenario checks that contract in place of the two lines above: after a drop no attach follows by itself, the node shows the reattach action, and the action attaches"
  - id: d6
    item: "the scenario passes on Linux and on Windows CI"
```

## stories/s4-proof/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-proof
title: "Proof: the start budget measured again, one real pass on the owner's machine, the documents"
dependsOn:
  - s3-create-attach-reconnect
```

## stories/s4-proof/tasks/t1-start-budget/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-start-budget
title: "The 2 s start budget measured again with the sessions view registered"
kind: measure
complexity: 3
dependsOn: []
parallel: false
security: false
files:
  - research/RESULTS_v2_start.md
dod:
  - id: d1
    item: "npm run measure:host gives a new row for Linux and for Windows CI with M1 and M2 inside their limits (M2 at most 2000 ms on Linux, 3000 ms on Windows); the row names the commit"
  - id: d2
    item: "the sessions bundle is not loaded in the samples: the marks show no moduleEval of sessions before menuReady"
```

## stories/s4-proof/tasks/t2-real-pass/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-real-pass
title: "One real pass on the owner's Windows: the tree, a new session, attach, a cut connection, the reconnect"
kind: measure
complexity: 3
dependsOn:
  - t1-start-budget
parallel: false
security: false
files:
  - v2/epoch-4/e2-sessions-creds/RESULTS_e2_proof.md
dod:
  - id: d1
    item: "the file records each step with what the owner saw: the tree with a real VM, a session made in the sessions folder, the attach, a resume of a Claude session whose id was written down before the pass (the session that opens has that id and shows its earlier messages), the cut and the time to the reconnect, and a clean exit with no retry"
  - id: d2
    item: "each consent dialog of creds that appeared is listed; a step that could not be run is said as not run with the reason"
  - id: d3
    item: "the proof matches the contract that was built: with rule R1 applied the file shows the approved doneWhen line, the cut with no attach by itself, and the reattach action; with rule R2 applied it shows the approved line for the PNG"
```

## stories/s4-proof/tasks/t3-docs/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-docs
title: "Docs: the sessions view in README.md, the knowledge base and extension.md"
kind: docs
complexity: 2
dependsOn:
  - t2-real-pass
parallel: false
security: false
files:
  - README.md
  - research/module_extension.md
  - research/module_tests.md
  - v2/architecture/extension.md
dod:
  - id: d1
    item: "README.md says what the view shows (the sessions saved in creds, not a live list of the sessions of a VM), what the person must open in creds first, the consent wait and the reconnect rule; research/module_tests.md lists the new scenario"
  - id: d2
    item: "extension.md gets the section \"What epoch 4 E2 decided differently from section 5\": the road to the creds MCP, the signal of a drop, and that the image paste is not built here"
```

## The epoch BUDGET.md

# Budget — coai v2 epoch 4 "Operator": at most 50 hours

> Status: **plan only, nothing built. Approved by the owner on 2026-12-02 («одобряю план 4», as the lead gave it). NOT
> started: hour 0 is the first code of epoch 4, and it is not set.** Written by the planner with the five SPECs.
> Plan gate 2026-12-02: proceed for all five epics (codex only; the agy quota was spent). The accepted findings are in the
> SPECs and the tasks; section 9 says what they did to the hours.
> The owner's limit (2026-12-02): each epoch is at most 50 hours of wall clock, from the first code to the merge into main,
> with the coai gates, the CI fixes and the security verifies inside.
> The hours below are estimates. No hour of this table was measured. Epoch 3 took about 5 days and each of its epics
> needed 1 to 3 CI fix rounds; this plan is smaller on purpose (section 6).

## 1. The result

| | Hours |
|---|---|
| The longest lane (E4), wall clock | 33.5 |
| The merge tail (E5 merges after E4; the baseline step after the last merge) | 2.25 |
| **Planned end** | **35.75** |
| Reserve for CI and gates, 20% of 50 | 10.0 |
| End with the whole reserve used | 45.75 |
| Not assigned | 4.25 |
| **The owner's limit** | **50.0** |

Work of all agents together: 101 h of story work and 43.25 h of gates, CI and merges, in 5 lanes.

## 2. The hours of each story

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E1 ask hook](e1-ask-hook/SPEC.md) (MVP) | s1-spike 3 · s2-hook-mode 5 · s3-consask-answer 6 · s4-install 3.5 · s5-proof 3 | 20.5 | 14 |
| [E2 sessions](e2-sessions-creds/SPEC.md) (MVP) | s1-spike 3.25 · s2-client-and-tree 5.5 · s3-create-attach-reconnect 6.75 · s4-proof 3.25 | 18.75 | 11 |
| [E3 Claude mod](e3-claude-mod/SPEC.md) | s1-road-and-skeleton 3.75 · s2-band 5.5 · s3-install 5.5 · s4-proof 2.5 | 17.25 | 10 |
| [E4 local pages](e4-local-pages/SPEC.md) | s1-kit-page-host 5.25 · s2-prompts-commands-server 5.25 · s3-prompts-commands-page 6.25 · s4-notifications-tab 5.25 · s5-budget-and-docs 2.5 | 24.5 | 15 |
| [E5 Plans page](e5-features-page/SPEC.md) | s1-plan-tree 7 · s2-plans-page 8 · s3-speed-baseline 2.5 · s4-proof 2.5 | 20.0 | 11 |
| **Sum** | 22 stories | **101.0** | **61** |

The hours of a lane outside the stories:

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E1 | 1 | 1.5 | 2 | 2 | 2.25 | 0.75 | 9.5 | **30.0** |
| E2 | 1 | 1 | 2 | 2 | 1.5 | 0.75 | 8.25 | **27.0** |
| E3 | 1 | 1 | 2 | 2 | 2 | 0.75 | 8.75 | **26.0** |
| E4 | 1 | 1.5 | 2 | 2 | 1.75 | 0.75 | 9.0 | **33.5** |
| E5 | 1 | 0 | 2 | 2 | 2 | 0.75 | 7.75 | **27.75** |

One plan gate and one code gate for each epic. The plan gate ran on 2026-12-02; its hour stays in each lane. When the
lead counts it as before hour 0, each lane is 1 hour shorter. One security verify for each epic that has security tasks
(E1 8 tasks, E2 4, E3 3, E4 6); E5 has one such task and the code gate covers it.

## 3. The parallel lanes

Five lanes, one agent for each epic, all from hour 0. A lane does its stories one after the other.

| Lane | Hour 12 | Hour 23 | Ready to merge | Merged |
|---|---|---|---|---|
| E1 | s2 done, s3 in work | all stories done | 29.25 | 30.0 |
| E2 | s2 done, s3 in work | all stories done | 26.25 | 27.0 |
| E3 | s2 done, s3 in work | all stories done | 25.25 | 26.0 |
| E4 | s2 done, s3 in work | s4 done, s5 in work | 32.75 | 33.5 |
| E5 | s1 done, s2 in work | all stories done | 27.0, then it waits for E4 | 35.5 |

Where the lanes meet:

1. **E5 s2 needs E4 s1** (the pages module, the chips, the test harness). E4 s1 ends at about hour 6; E5 s1 ends at
   about hour 8, so E5 does not wait. The E5 branch takes the E4 s1 commits from the E4 branch. **E5 merges after E4.**
2. **Shared files.** `InstallTargets.For` (E1, E3); the mode list of `.agents/PROJECT.md` and `Program.cs` (E1, E4, E5);
   `package.json`, `shell/ids.ts`, `scripts/bundle-entries.json` (E2, E4, E5); `BandJsonMode.cs` (E3 only);
   `RoleJobNotices.cs` and `RolePrompts.cs` (E4 only). Each lane adds lines and removes none. The later merge takes main
   and adds its lines again.
3. **Merges are serial**, in this order: E3, E2, E1, E4, E5. A merge takes 0.75 hour and the next lane is ready 1 hour
   or more after the one before it, so no merge waits for another, except E5.
4. **The step after the last merge** (0.25 hour, the lead): the script of E5 s3 runs again on main, and the baseline
   table gets the rows of E5 and of every epic that merged after the first run, as one docs commit.
5. **The build lock.** At most 3 planned full runs for each epic: one before the code gate, one after its fixes, one
   after the last CI fix. 15 runs of about 25 minutes are about 6 hours of lock time in 33 hours. A lane runs the narrow
   tests of its task while it works.

## 4. The critical path

`E4 plan gate → E4 s1 → s2 → s3 → s4 → s5 → security verify → code gate → CI → merge (hour 33.5) → E5 takes main, one CI run, merge (hour 35.5) → the baseline step (hour 35.75)`.

What makes it longer, and what the plan does:

- **CI cannot read the kit package** (E4 s1 t1). It stops E4 and E5 s2. The owner gives the access before hour 0 (section 7).
- **The start budget fails on Windows CI** (E4 s5). The fix is in the entry or the sidebar bundle; it uses the reserve.
- **E4 is late.** E5 can merge first when its page does not need a later E4 commit; then E4 s1 goes to main as its own
  small pull request under the E4 plan gate. The lead decides at hour 23.

## 5. The reserve, the checkpoints and the next cuts

The reserve is 10 hours (20% of 50). It is for a third CI fix round, a second gate round, a long lock queue and the two
flaky tests named in section 8. It is not for new scope.

| Checkpoint | A lane is late when | Then |
|---|---|---|
| Hour 12 | it is behind its row of section 3 | the lead reads why; no cut yet |
| Hour 23 | its stories are not done (E4: s4 not done) | the next cut of the list below, for that lane |
| Hour 34 | it is not in the merge queue | the next cut; the reserve starts |
| Hour 45.75 | it is not merged | it is not merged in this epoch; its branch stays, the lead writes a todo |

The next cuts, in this order. Each one is said to the owner when it is made.

**A cut that takes away a part of a `doneWhen` line is made only with the approval of the owner.** It is a plan
change: ledger epoch 3 has its one allowed change (entry 3.1), so such a change is the second one and stops the plan for a whole re-review. The scenario and the proof of the epic are changed with it, so they check what was built. Cuts 1 and 3 are
such cuts.

1. E3 s3 (the installer of the mod, 5.5 h): the mod is installed by hand with the lines of the README. `doneWhen` line 1
   of E3 changes.
2. E5 s3 (the speed baseline, 2.5 h): it goes back to `todo/PLAN_claude_writes_code_faster.md`.
3. E2 s3 t2 (the automatic reconnect): the tree node gets the reattach action only, by rule R1 of the E2 SPEC.
   `doneWhen` line 2 of E2 changes.
4. E3 whole: epoch 5.
5. E5 whole: epoch 5.

Never cut by this list: E1; the tree and the attach of E2; the page, the override editor and the notifications tab of
E4; the start measure.

## 6. Cut to fit: what is not in epoch 4, and why

| What | Where it goes | Why |
|---|---|---|
| Kit 0.3.0 (K1 to K6) and its release | epoch 2 E5, where it is planned | a second repository with its own release; the page needs only `Tabs` and `DataTable` of 0.2.0 |
| The phrases page and the rounds page built again on the kit; the notifications page on the kit | todo | they work today; the two notification lines are met on the page that exists |
| Prompt overrides in the device document and their sync | epoch 2 | no device document exists |
| The override of a command; editing a chat preset on the new page | todo | a command is a tool description in the binary; the presets have their editor |
| The image paste command `coai.pasteImageToSession` | todo | `doneWhen` asks for the PNG round trip in the spike only |
| A live `tmux list-sessions` in the tree | todo | one consent dialog for each VM at each open; the view is named "Saved sessions" |
| Any change of the creds repository | a plan of that repository, if the spike asks for it | another repository and another release |
| The mod on native Windows; the mod in the marketplace `dew-flow-mods`; phrase editing in the band | todo | each is a second platform or a second release gate |
| A real session for every candidate install road of the mod (plan gate, E3 finding 2, the rejected part) | not built | only the chosen road is proven in real sessions, in both install orders |
| "A remote-only plan through the hub" (E5 `doneWhen` line 3, second half) | the hub pages of epoch 2 | the hub is not built |
| The status written into the YAML files | not built | computed on read gives the same answer with no second writer |
| The kit tree component; the columns model and parallel lane of the Plans page | todo | kit 0.3.0; the scheduler of epoch 3 E5 is not on main |
| Speed plan item 1, second half: a shorter default for each long prompt | todo, after the baseline | it needs a paid before-and-after measure for each prompt |
| Speed plan item 2: rules loaded by need | todo | the loader is the conventions repository; it needs a quality measure over many tasks |
| Speed plan item 3: prompt cache and lighter models | todo | a paid measure for each role |
| Speed plan item 4: the end-to-end gain of the scheduler | after epoch 3 E5 is on main | its code is not on main |
| Speed plan item 5: one global build lock | **recommended to the lead as a step before hour 0, outside the 50 h** | it is our dev setup, not the product; it makes section 3 point 5 cheaper |
| Epoch 3 E4 todo: a solution owns only the projects it names | epoch 5 E3 (adapters), with a plan entry | detection work of the adapters |
| Epoch 3 E4 todo: a node project for `src_vs_code` in `.coai/toolchain.yaml` | todo | waits for the owner's answer on this repository's own steps |
| Epoch 3 E3 s7 todo: the codex and agy main-AI rows | stays there | the owner's answer is missing |
| Epoch 3 E3 s7 and s8, E4 s2, s3 and s5 TODO files: the open "should" items of the security verifies | stay there | boundary and detection work, not operator work |

Folded in, not cut:

| What | Where |
|---|---|
| The speed plan "measure first" | E5 s3 (the baseline) |
| Speed plan item 1, first half: the size and token estimate of every prompt and command, the long ones marked | E4 s2 and s3 |
| Ledger entries 1.5 and 2.1: the tab for `instructions-secret`, the row of `coder-tool-unknown` | E4 s4 |
| Epoch 3 E4 todo: the sentence on `COAI_ROLES_MODELS` | E5 s4 t2 |

No epic was removed. Three `doneWhen` lines were changed (E1 line 4, E3 line 1, E5 line 3) and one epic title (E4); each
SPEC has the table "Changes to doneWhen". They are ONE ledger entry, 3.1 of `v2/PLAN.md`, which came with the approval
of the owner on 2026-12-02 (answer 5, «да»). Two more changes are possible later, by the rules R1 and R2 of the E2 SPEC;
each would be the second change of ledger epoch 3.

## 7. Before hour 0

The plan is approved. It is not started. Hour 0 is the first code of epoch 4; nobody has set it.

**The checklist of the owner.** The owner said on 2026-12-02 (answer 3, «да») that these actions are done before hour 0.
The actor of each line is the owner. The lead ticks a line when the action is seen to work.

- [ ] **owner** — gives this repository read access to the package `@oleksandrdubyna88/vscode-webview-kit` on GitHub
      Packages (E4 s1, E5 s2). Without it E4 and E5 s2 stop.
- [ ] **owner** — opens in creds one host entry and one sessions folder to agents, with the right to create (E2).
- [ ] **owner** — gives a scratch claude sign-in for the three real sessions of E3 (s1 t2, s4 t1), through the
      environment of the runner. No task copies it from the real config folder.
- [ ] **owner** — names two slots of 30 minutes at the Windows window: one for the E2 spike (s1 t2), one for the E2
      real pass (s4 t2).

A line that is open at hour 0 makes its lane wait. A wait for the owner is not work time, but it is wall clock. When the
owner is not there, E2 does s2 t1 (the module and the view, which need no spike fact) and then waits. A wait of more
than 2 hours is taken from the reserve and is said in the report of the epoch. The same holds for a wait for the answer
to rule R1 or R2 of E2.

**The lead.** Every gate, `cons` and `consask` call of epoch 4 names its `workItem`, and a task that ends gets
`status: done` in its `task.yaml`. Without this the Plans page and the baseline of E5 have no data of this epoch.

**The answers of the owner, 2026-12-02** («1 да, 2 да, 3 да, 4 нет, 5 да», as the lead gave them):

| # | The question | The answer | Where it is |
|---|---|---|---|
| 1 | Are "commands" the texts that coai gives the main AI, read-only? | yes | E4 SPEC sections B and I |
| 2 | Is a task done when it is declared done (or its coder job is green) AND its code gate advanced? | yes | E5 SPEC sections B and H |
| 3 | Does the owner do the actions of the checklist before hour 0? | yes | the checklist above |
| 4 | A toast for each question that the consultants answer? | no: the notifications page only | E1 SPEC sections E and J; s3 t4 |
| 5 | Are the changed `doneWhen` lines one ledger entry, with the approval of the plan? | yes | `v2/PLAN.md`, entry 3.1 |

Two smaller points of the SPECs were not among these questions, and they are no condition of the start: the consent
setting of the sessions folder (E2 SPEC J3) and the height of the band (E3 SPEC I2). The plan uses its own choice for
each; the owner can change it.

## 8. Risks that the budget does not remove

1. Two known flaky tests (`ACheckBoundaryPreflightTests`, row `windows-exe`; `HeldFileInheritableOnLinuxTests`) can make
   a CI run red. A re-run is from the reserve.
2. E1 s5 t2 makes at most 6 paid model calls. Nothing else in the epoch calls a paid model, outside the gates.
3. Three spikes (E1 s1, E2 s1, E3 s1) can end with "stop". Each SPEC says what is then built and what is reported as
   not met. A stop makes the epoch shorter, not longer.
4. The not-assigned time went from 7.5 to 4.25 hours with the plan gate. A new finding of a code gate that adds scope
   has no free hour: it uses the reserve or it is a todo.

## 9. What the plan gate of 2026-12-02 did to the hours

| Epic | Story work before | After | Change | Tasks | The main cost |
|---|---|---|---|---|---|
| E1 | 19.0 | 20.5 | +1.5 | 14 → 14 | the fail-open measure in each permission mode; the lock, the input checks and their process tests |
| E2 | 17.0 | 18.75 | +1.75 | 11 → 11 | the consent deadline; attach failures in the reconnect machine; the resume checks |
| E3 | 14.5 | 17.25 | +2.75 | 9 → 10 | the install as one transaction with its step tests (new task s3 t3); real sessions in both orders |
| E4 | 21.5 | 24.5 | +3.0 | 13 → 15 | the redacted-line contract of the server (new task s4 t1); the proof that an override reaches the invocation (new task s2 t3) |
| E5 | 18.0 | 20.0 | +2.0 | 11 → 11 | the latest-wins rule; the parent numbers over real events; the poll and the search limits |
| **Sum** | 90.0 | 101.0 | **+11.0** | 58 → 61 | |

The planned end went from hour 32.5 to hour 35.75 (the E4 lane +3.0, the baseline step +0.25). The reserve stays 10
hours. Nothing was cut to pay for the findings. One cut of the list of section 5 was removed (the override editor of E4
stays, finding 4 of E4), and two cuts of that list now need the approval of the owner.

