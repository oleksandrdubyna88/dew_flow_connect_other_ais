# Plan bundle: v2 epoch 4 e1-ask-hook

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

# Spec — epoch 4, E1 "AskUserQuestion hook"

> Status: **plan only, nothing built, 2026-12-02.** Plan gate 2026-12-02: proceed (codex only; the agy quota was spent); the five accepted findings are in the text (the last section). The owner approved the plan of epoch 4 on 2026-12-02 («одобряю план 4», as the lead gave it). Not started: hour 0 is the first code, and it is not set.
> Scope: the server half (`src_mcp`, `shared/`). Written by the planner from `v2/` and the code at main `48ff5c60`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §3, §6, §17 item 5, §22 item 1.
> Stories and tasks: the YAML tree under `stories/` (5 stories, 14 tasks, complexity sum 69, no task above complexity 7).

## 0. Goal, and what is there today

The owner's requirement 7 (2026-11-22): a question that Claude asks the person is caught. The consultants answer the first
question as if the person answered. In the next 30 minutes coai does not answer, so Claude shows its next question to the
person at once.

What is there today (checked at `48ff5c60`):

- The first spike is done (`v2/spikes/RESULTS_spikes_2026-11-23.md`, claude 2.1.330, permission mode `auto`): a `PreToolUse`
  hook that returns `allow` with `updatedInput.answers` answers the tool, and no widget is shown. A partial `answers` map
  leaves the other questions without an answer and the person is never asked. The spike did not measure: the answer format of
  `multiSelect`, a hook that fails or runs too long, the other permission modes, parallel calls.
- There is no `--ask-hook` mode (`src_mcp/src/Program.cs`, the `Startup` list).
- The installer writes one `SessionStart` handler and nothing else (`src_mcp/src/Install/ClaudeHook.cs`). Two tests hold that
  no `PreToolUse` hook is ever written (`AClaudeHookIsAddedAsLinesTests.cs`, `AnUnknownFlagIsSixtyFiveTests.cs`).
- `consask` answers prose, one fenced answer for each row (`QuestionConsultService.AskAsync`). A row may run 5 minutes
  (`QuestionConsultSettings.DefaultRowMinutes`). The hook has 120 seconds.
- Notices are written through `NoticeWriter` to `server-notices.jsonl`; the band and the notifications page read them.

## 1. Decisions that change server.md

1. **The version is history.** §17 item 5 says "only when the spike passed for the installed Claude Code version". Ledger
   entry 1.8 says that no CLI version gates anything. So: the spike result is a shipped record (`claude.askHook` in
   `shared/install-clients.json`). The installer reads its status only. The hook checks the shape of its input at run time
   and fails open (entry 1.17).
2. **The majority counts the launched rows.** §3 says "strict majority per question". A row that failed counts as launched.
   So one valid answer of three rows is not an answer of the person.
3. **The reservation stays when the winner cannot answer.** The person then has the widget, and the 30 minutes go to the
   person. This is the owner's rule read strictly: coai answers at most one call in a window.
4. **The notice is local.** §3 says "pushed to the hub". The hub is epoch 2 and is not built. The notice goes to the local
   notice file.
5. **The installer writes the hook from epoch 4**, not from epoch 3 E4 as §6 says.

## A. Story 1: the spike

The spike runs on the installed Claude Code, in a scratch project folder with its own `.claude/settings.json`, in tmux. It
edits no file of the real home. It measures M0 to M4 (task s1 t1). M0 is the gate of the epic: when the widget is not
skipped, the epic stops after s1, the record says `failed`, and the installer never writes the hook.

**The fail-open rule.** M2 runs in each supported permission mode (`default`, `plan`, `acceptEdits`, `auto`): the hook
prints nothing, exits non-zero, prints broken JSON, and runs past its timeout. A mode fails open only when all four
cases show the widget. The record is `measured` only when EVERY mode fails open and at least one mode answers. A mode
that fails open and does not answer is left out of `answerModes`: the hook prints nothing in that mode.

The result is two things: `RESULTS_s1_spike.md`, and the record `claude.askHook` with `status`, the date, the version as
history, the `multiSelect` answer format and `answerModes`. The recorded stdin payloads become test fixtures with stand-in names.

## B. The mode `--ask-hook`

A one-shot mode, chosen by `args[0]` before any transport (`.agents/PROJECT.md` gets the name). Its rules:

- **Exit 0 always.** Bad input, an exception, the switch off, a missing data root, the deadline: exit 0 and an empty stdout.
  Claude Code then shows its own widget. This is "fails open".
- **One JSON object or nothing** on stdout. Notes go to the log file and to stderr.
- **Strict input.** At most 256 KiB. Accepted only: `hook_event_name` `PreToolUse`, `tool_name` `AskUserQuestion`,
  `session_id` of 1 to 128 characters, `permission_mode` one of `answerModes`, `tool_input.questions` with 1 to 4
  questions, each with a text and 2 to 4 option labels. Anything else prints nothing.
- **No two questions with the same text.** The answers map is keyed by the question text, so such a call prints nothing.
- **Checks first.** Every input check runs before the window store is touched. A call with no legal `session_id` makes
  no file.
- **Internal deadline 105 seconds** (the hook timeout of 120 minus 15). It starts with the process and covers the read
  of stdin; the read of stdin alone has a limit of 5 seconds. At the deadline every child process tree is killed.
- **The switch** `COAI_ASK_HOOK`: `0` turns the hook off without a new install. It is read like every other setting.

## C. The window

State: `<dataDir>/ask-hook/<sha256(session_id)>.json` with `state`, `reservedUtc`, `windowEndsUtc`. The session id is
never used as a path.

**One lock that is never deleted.** Every read, reservation and sweep runs under the exclusive lock file
`ask-hook/window.lock` (`HeldFile`). A lock on the state file itself is not safe: the sweep deletes that file, and a
second process could then lock a new file with the same name. The lock is held only for the read and the write of a
state file, never while rows run. Before each delete the sweep reads the file again under the lock and deletes it only
when its window has ended. A test runs a sweep against a reservation on a file whose window has ended, 50 times.

| The call finds | What it does |
|---|---|
| no file, or a window that ended | it reserves a window of 30 minutes and is the winner |
| a window that has not ended | it prints nothing: the person gets the widget |
| a lock it cannot take in 2 s, a file it cannot read | it prints nothing |

Two calls at the same time: the lock gives the reservation to one. The other finds an open window. So there is one winner.
The 30 minutes are a named constant (the owner's number), not a setting.

## D. The answer

1. **The question.** `AskHookQuestion` writes one consask question: each question with its number, its option labels and
   descriptions and its `multiSelect` flag. The prompt is the embedded `ask-hook.md` with the id `ask-hook` in `RolePrompts`,
   so a person can override it like every prompt. It asks for one JSON object `{answers:[{index,labels,why}]}`.
2. **The context.** The options again, and the last assistant text of the session transcript, cut to
   `QuestionConsultService.MaxContextBytes`. The transcript is read only when its path is inside the Claude projects folder
   of this user. A transcript that cannot be read gives the options only.
3. **The rows.** The enabled rows of `COAI_CONSASK_ROWS` run in parallel through `QuestionConsultService` and
   `QuestionFanOut`. There is no second launcher. The record is written like a consask call, marked as asked by the hook.
   The admission rule of consask decides what an internet row gets; a refused row is a failed row.
4. **The verdict** (`AskHookVerdict`, pure). A row answer is valid only when every label is exactly an offered label. A
   question is settled when more than half of the launched rows gave the same label set. **All questions or none**: when
   one question is not settled, the mode prints nothing.
5. **The output.** `hookSpecificOutput` with `permissionDecision: "allow"` and `updatedInput` with the questions as received
   and `answers` keyed by the question text. The only model text in it is an offered label. The `why` of a row goes to
   the notice, not to Claude.

The model sees a normal answer of the person. This is the owner's rule ("as if the person"). The person sees every answer
in the notifications.

## E. Notices (the owner's requirement 6: only important facts)

| Code | Class | When | Toast |
|---|---|---|---|
| `ask-hook-answered` | outcome | one for each answered call: the questions, the labels, the models that agreed | no |
| `ask-hook-not-settled` | outcome | the rows did not agree, the person got the widget | no |
| `ask-hook-failed` | failure | consask off or no row, the deadline, an output that could not be written; at most one a day for each reason | by the rules of the page |

Every text passes `Redaction` before it is written.

## F. Install

A new target `ClaudeAskHook` (`IInstallTarget`, kind `ask-hook`) beside `ClaudeHook`. It writes ONE group in
`hooks.PreToolUse`: matcher `AskUserQuestion`, `type: command`, the path of `coai-mcp`, `args: ["--ask-hook"]`,
`timeout: 120`. The splice code of `ClaudeHook` is widened and shared (reuse first). A group that is not ours is not
touched. The target is planned only when the record says `measured`, and that word includes the fail-open rule of
section A for every permission mode; else it is `skipped` with the reason. The two old
tests are rewritten to hold the new rule, and still hold the old one when the record says `failed`.

## G. Security rules

1. stdin is data. No value of it is run. `transcript_path` is opened only inside the Claude projects folder, by the
   existing reader, for reading.
2. The output holds only offered labels. A model cannot put free text into the answer of the person.
3. Question and context pass `Redaction` and the consask admission before they leave the machine.
4. No secret value in argv or in a log line. The log holds counts and sizes of stdin, not its text.
5. A fault never blocks the person: every fault is an empty stdout and exit 0.
6. Tasks that touch these rules have `security: true` (8 of 14). One security verify runs for the epic.

## H. Growth and interruption

- `ask-hook/*.json`: one file of less than 300 bytes for each session, and the one lock file. At 200 sessions a week that is about 60 KB. A winner
  deletes at most 50 files older than 7 days.
- `question_consults`: one record for each answered call, at most one for each 30 minutes of a session. It is retired by
  the existing consask retention.
- Notices: at most one for each call; the notice file has its own roll.
- A process that is killed while it holds the reservation leaves the state `answering`. The window still ends 30 minutes
  after `reservedUtc`. No state has no end.

## I. Not in E1

- Codex and agy have no documented hook of this kind (server.md §3). Not in scope.
- A free-text answer ("Other") is never produced.
- A push of the answers to the hub (epoch 2).
- A setting for the length of the window.

## J. Risks, and what the owner decided

1. **A newer Claude Code changes the behaviour.** The hook fails open by its input check. The record stays `measured`
   until a person records a new spike. Accepted by entry 1.8.
2. **The answers are wrong.** The consultants see little context. The person sees each answer in the notifications and
   can turn the hook off with one switch. **Decided by the owner on 2026-12-02 (answer 4, «нет»): no toast for a
   question that the consultants answered.** Such an answer is shown on the notifications page only (section E).
3. **The 105 seconds are too short for slow rows.** Then the call is not settled and the person gets the widget. The
   proof run (s5 t2) records the real times.

## K. Build order, test plan, Definition of Done

Order: s1 → s2 → s3 → s5; s4 needs s1 only and can run beside s3. Tests: each code task is red first. The process tests
run the real binary. Rows are FakeCli except in s5 t2 (at most 6 paid model calls). The epic is done when the `doneWhen`
lines of `epic.yaml` hold and the full suite is green on Linux, Windows and macOS.

## Changes to doneWhen

| Line | Was | Now | Reason |
|---|---|---|---|
| 4 | "the installer writes the hook only when the spike passed for the installed Claude Code version" | "the installer writes the hook only when the spike of story 1 passed (the answer skips the widget, and an empty output, a timeout and a failure still show it in every supported permission mode) and is recorded as a capability; the measured version is history and gates nothing" | ledger entry 1.8 (the owner, 2026-11-26): no CLI version gates anything; the plan gate (finding 3): the install depends on the fail-open behaviour too |

Lines 1 to 3 are kept as they are. Their exact reading is in sections A to D. It is a part of ledger entry 3.1 of [PLAN.md](../../PLAN.md), which the owner approved on 2026-12-02.

## Plan gate 2026-12-02: the accepted findings, and where each one is

| Finding | Where |
|---|---|
| 1. The sweep can make the lock of a live reservation invalid | section C; s2 t2 (one lock file that is never deleted, the check before each delete, the race test) |
| 2. Two questions with the same text break the answers map | section B; s2 t1, s2 t3, s5 t1 |
| 3. The install must depend on the fail-open behaviour | sections A and F; s1 t1 (M2 in each mode), s1 t2 (`answerModes`, the status rule), s4 t1; `doneWhen` line 4 |
| 4. A `session_id` that is missing or empty | section B; s2 t1, s2 t3 |
| 5. The deadline must cover the read of stdin | section B; s2 t1, s2 t3 (a real process with an open stdin) |

## epic.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: e1-ask-hook
title: "AskUserQuestion hook (spike = story 1)"
mvp: true
half: server
dependsOn: []
doneWhen:
  - "spike on the installed Claude Code: updatedInput.answers skips the widget"
  - "first question answered by consask; later ones in 30 min reach the person; fails open"
  - "exit 0 always; one JSON object or nothing; one winner for parallel calls"
  - "the installer writes the hook only when the spike of story 1 passed (the answer skips the widget, and an empty output, a timeout and a failure still show it in every supported permission mode) and is recorded as a capability; the measured version is history and gates nothing"
spec: SPEC.md
```

## stories/s1-spike/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s1-spike
title: "Spike on the installed Claude Code: the open points of the 2026-11-23 spike are measured, and the result is recorded as a capability"
dependsOn: []
```

## stories/s1-spike/tasks/t1-measure-open-points/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-measure-open-points
title: "Measure in a real interactive session: the answer format of multiSelect, a hook that fails, the permission modes and parallel calls"
kind: measure
complexity: 5
dependsOn: []
parallel: false
security: false
files:
  - v2/epoch-4/e1-ask-hook/RESULTS_s1_spike.md
dod:
  - id: d1
    item: "the run uses a scratch project folder with its own .claude/settings.json and a tmux session; the real settings of the home folder are not edited; the results file names the CLI version as history only"
  - id: d2
    item: "M1: the file has the answer string that makes Claude Code accept two labels of a multiSelect question, and what the model is told for a label that is not one of the options"
  - id: d3
    item: "M2: the file has, for each of the permission modes default, plan, acceptEdits and auto, what the person sees and how long it takes when the hook prints nothing, exits non-zero, prints broken JSON and runs past its timeout; each of the 16 cases says if the native widget is shown"
  - id: d4
    item: "M3: the file says for the permission modes default, plan and acceptEdits if allow with updatedInput.answers still skips the widget (auto was measured on 2026-11-23)"
  - id: d5
    item: "M4: the file has the stdin fields of two AskUserQuestion calls of one turn and of two sessions at the same time: session_id, tool_use_id and the order of the calls"
  - id: d6
    item: "the file has one table of the modes: a mode \"fails open\" only when all four M2 cases show the widget, and a mode \"answers\" only when M3 (or the spike of 2026-11-23 for auto) shows that the widget is skipped"
  - id: d7
    item: "M0 is the gate of the epic: if updatedInput.answers does not skip the widget on the installed Claude Code, the task stops, the file says so, and no later story starts"
```

## stories/s1-spike/tasks/t2-capability-and-fixtures/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-capability-and-fixtures
title: "Record the capability in shared/install-clients.json and keep the recorded hook inputs as test fixtures"
kind: config
complexity: 3
dependsOn:
  - t1-measure-open-points
parallel: false
security: false
files:
  - shared/install-clients.json
  - src_mcp/tests/fixtures/ask-hook
dod:
  - id: d1
    item: "shared/install-clients.json has claude.askHook with status measured or failed, the date, the measured version as history, the answer format of M1 and answerModes, the list of the permission modes in which the hook may answer; no code reads the version to decide something (ledger entry 1.8)"
  - id: d2
    item: "the status is measured only when EVERY supported permission mode fails open in the table of t1 (an empty stdout, a timeout and a failure each still show the widget) and at least one mode answers; in every other case the status is failed, and the installer never writes the hook"
  - id: d3
    item: "a mode that fails open and does not answer is left out of answerModes: the hook is off in that mode"
  - id: d4
    item: "the fixtures folder holds the recorded stdin payloads of M1 to M4 with the session id, the user name and the paths replaced by stand-ins"
  - id: d5
    item: "a test reads the capability record and fails when the status is not one of the two legal words, or when it is measured with an empty answerModes"
```

## stories/s2-hook-mode/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s2-hook-mode
title: "The one-shot mode --ask-hook: strict input, the 30 minute window with one winner, exit 0 always, one JSON object or nothing"
dependsOn:
  - s1-spike
```

## stories/s2-hook-mode/tasks/t1-mode-and-input/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-mode-and-input
title: "Startup.AskHook and AskHookMode: read stdin, accept only the measured shape, exit 0 on every road"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/src/Program.cs
  - src_mcp/src/Hooks/AskHookMode.cs
  - src_mcp/src/Hooks/AskHookInput.cs
  - .agents/PROJECT.md
  - src_mcp/tests/TheAskHookInputTests.cs
dod:
  - id: d1
    item: "red first: the test file is written first and seen red; the mode is chosen by args[0] before any transport is opened, and .agents/PROJECT.md names --ask-hook in its list of one-shot modes"
  - id: d2
    item: "stdin is read up to 256 KiB; the input is accepted only when hook_event_name is PreToolUse, tool_name is AskUserQuestion, session_id is a text of 1 to 128 characters with no control character, permission_mode is one of answerModes of the shipped record, and tool_input.questions holds 1 to 4 questions, each with a question text and 2 to 4 option labels; any other input prints nothing"
  - id: d3
    item: "two questions with the same text are refused, because the answers map is keyed by the question text: the call prints nothing"
  - id: d4
    item: "every input check runs before the window store is touched: a call with a missing, an empty or a too long session_id, or with two equal question texts, reads and makes no file and no folder under ask-hook/"
  - id: d5
    item: "the process exits 0 on every road: bad input, an exception, the switch COAI_ASK_HOOK set to 0, a missing data root, and the internal deadline of 105 seconds (the hook timeout of 120 seconds minus 15); the deadline starts when the process starts and covers the read of stdin, and the read of stdin alone has a named limit of 5 seconds"
  - id: d6
    item: "stdout holds exactly one JSON object or nothing; notes go to the log file and to stderr only; no value of stdin is written to a log except the count and the sizes"
  - id: d7
    item: "the path in transcript_path and the value of cwd are never opened or run by this task"
```

## stories/s2-hook-mode/tasks/t2-window-store/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-window-store
title: "QuestionWindowStore: one state file for each session, one lock file that is never deleted, exactly one winner, and the sweep of old files"
kind: code
complexity: 7
dependsOn:
  - t1-mode-and-input
parallel: false
security: true
files:
  - src_mcp/src/Hooks/QuestionWindowStore.cs
  - src_mcp/runners/Files/HeldFile.cs
  - src_mcp/tests/TheQuestionWindowStoreTests.cs
dod:
  - id: d1
    item: "red first; the state is the file ask-hook/<sha256 of session_id>.json in the data directory with state, reservedUtc and windowEndsUtc; the session id is never a part of a path as given"
  - id: d2
    item: "the first call of a session reserves the window and is the winner; a call that finds a window that has not ended is not a winner and prints nothing, so the native widget reaches the person"
  - id: d3
    item: "every read, reservation and sweep runs under ONE exclusive lock file of the folder (ask-hook/window.lock, taken through HeldFile); that file is never deleted, so the lock is the same lock when a state file is deleted; the lock is held only for the read and the write of a state file, never while rows run"
  - id: d4
    item: "the window is 30 minutes from the reservation (a named constant, the owner's number); a call after the end reserves a new window and is a winner again"
  - id: d5
    item: "the reservation stays when the winner cannot answer (no majority, all rows failed, the deadline): the person has the widget and the next 30 minutes go to the person"
  - id: d6
    item: "a lock that cannot be taken in 2 seconds, a file that cannot be read or a file with unknown content makes the call not a winner: it fails open"
  - id: d7
    item: "growth: one file of less than 300 bytes for each session and the one lock file; a winner deletes at most 50 state files older than 7 days, and under the lock, just before each delete, it reads the file again and deletes it only when its window has ended; the test names the count"
  - id: d8
    item: "the race is tested: a sweep and a reservation start together on a state file whose window has ended, 50 times in a row: each time the session has exactly one winner, and the reservation of that winner is on disk after both have ended"
```

## stories/s2-hook-mode/tasks/t3-process-tests/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-process-tests
title: "The real binary as a process: exit 0 and an empty stdout for every bad input, and the window read from disk"
kind: test
complexity: 5
dependsOn:
  - t2-window-store
parallel: false
security: false
files:
  - src_mcp/tests/TheAskHookModeTests.cs
dod:
  - id: d1
    item: "the test starts the built coai-mcp with --ask-hook for each fixture of s1 and for 12 bad inputs (empty, 300 KiB, not JSON, another tool, no questions, 5 questions, an option with no label, two questions with the same text, no session_id, an empty session_id, a permission mode outside answerModes, a missing data root): exit 0 and empty stdout each time, and no file under ask-hook/ after the inputs that have no legal session id"
  - id: d2
    item: "a real process that gets the first half of a payload, and whose stdin then stays open, exits 0 with an empty stdout in less than 10 seconds"
  - id: d3
    item: "a state file with a reservation 10 minutes old makes the call print nothing; one with a reservation 31 minutes old lets the call go to the answer road (a stand-in answer through the seam of s3)"
  - id: d4
    item: "the mode is in Program.WriterModes or has its own rule for a missing named root, and the test of that rule names --ask-hook"
```

## stories/s3-consask-answer/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s3-consask-answer
title: "The winner asks every consask row, takes a strict majority for each question, and answers all questions or none"
dependsOn:
  - s2-hook-mode
```

## stories/s3-consask-answer/tasks/t1-hook-question/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-hook-question
title: "AskHookQuestion: the consask question and context made from the tool input, with the answer contract"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/src/Hooks/AskHookQuestion.cs
  - src_mcp/src/Hooks/ask-hook.md
  - src_mcp/src/CoaiMcp.csproj
  - src_mcp/src/Server/RolePrompts.cs
  - src_mcp/tests/TheAskHookQuestionTests.cs
dod:
  - id: d1
    item: "red first; the question text holds each question with its number, its option labels and descriptions and its multiSelect flag; the prompt ask-hook.md is embedded, has the id ask-hook in RolePrompts and asks for one JSON object {answers:[{index,labels,why}]} with labels copied exactly from the options"
  - id: d2
    item: "the context holds the options again and the last assistant text of the session transcript, cut to QuestionConsultService.MaxContextBytes; the transcript is read only when its path is inside the Claude projects folder of this user, through the existing transcript reader; a transcript that cannot be read gives the options only"
  - id: d3
    item: "the question and the context pass the shared Redaction before they leave the process; the existing admission rule of consask (QuestionAdmission) decides what an internet row gets, and a refused row counts as a failed row"
  - id: d4
    item: "a question text or a label that holds a control character or is longer than the measured limit makes the call print nothing"
```

## stories/s3-consask-answer/tasks/t2-rows-in-one-shot/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-rows-in-one-shot
title: "AskHookConsultants: the consask rows run from the one-shot process through the same service as the consask tool"
kind: code
complexity: 7
dependsOn:
  - t1-hook-question
parallel: false
security: true
files:
  - src_mcp/src/Hooks/AskHookConsultants.cs
  - src_mcp/src/Server/QuestionConsult/QuestionConsultService.cs
  - src_mcp/src/Server/QuestionConsult/QuestionFanOut.cs
  - src_mcp/tests/TheAskHookConsultantsTests.cs
dod:
  - id: d1
    item: "red first; the rows are the enabled rows of COAI_CONSASK_ROWS and run in parallel through QuestionConsultService and QuestionFanOut, not through a second launcher; the record is written to question_consults like a consask call, marked as asked by the hook"
  - id: d2
    item: "each row has the time that is left to the internal deadline, never more than its own RowBudget; at the deadline every row process tree is killed before the process exits"
  - id: d3
    item: "consask switched off, rows that cannot be read, no row enabled or a spent quota gives no answer and one notice a day; nothing is sent then"
  - id: d4
    item: "the secret values of the rows reach the child processes the same way as for the consask tool; no secret value is in argv or in a log line; the test runs with FakeCli rows only"
```

## stories/s3-consask-answer/tasks/t3-majority/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-majority
title: "AskHookVerdict: strict parse of each row, strict majority for each question, all or none, and the one JSON object"
kind: code
complexity: 5
dependsOn:
  - t2-rows-in-one-shot
parallel: false
security: true
files:
  - src_mcp/src/Hooks/AskHookVerdict.cs
  - src_mcp/tests/TheAskHookVerdictTests.cs
dod:
  - id: d1
    item: "red first; the type is pure; a row answer is valid only when it is one JSON object, has one entry for each question index, and every label is exactly one of the offered labels of that question; one label for a single question, one or more for multiSelect"
  - id: d2
    item: "a question is settled when more than half of the launched rows gave the same label set; rows that failed or answered badly count as launched; with one row that row decides, with two rows both must agree"
  - id: d3
    item: "when one question is not settled the result is nothing: no partial answers map is ever printed (design rule 1 of server.md section 22)"
  - id: d4
    item: "the output is hookSpecificOutput with hookEventName PreToolUse, permissionDecision allow and updatedInput with the questions as received and answers keyed by the question text, in the format that M1 of s1 recorded; no text of a model other than an offered label is in the output"
```

## stories/s3-consask-answer/tasks/t4-notices-and-one-winner/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-notices-and-one-winner
title: "The notices of the hook, and the proof that parallel calls have one winner"
kind: code
complexity: 4
dependsOn:
  - t3-majority
parallel: false
security: true
files:
  - src_mcp/core/Notices/ServerNoticeCodes.cs
  - src_mcp/src/Hooks/AskHookNotices.cs
  - src_mcp/tests/TheAskHookHasOneWinnerTests.cs
dod:
  - id: d1
    item: "the notice ask-hook-answered is written one time for an answered call: its class is outcome, and it names each question, the labels that were chosen and the models that agreed, through Redaction; it makes no toast and is shown on the notifications page only (the owner, 2026-12-02): the server writes it to the notice file and no other place"
  - id: d2
    item: "the notice ask-hook-failed has the class failure and is written at most one time a day for each reason (consask off or no row, the deadline, an output that could not be written); a call with no majority writes ask-hook-not-settled, not a failure"
  - id: d3
    item: "the test starts 10 processes of the real binary at the same time with one session id and FakeCli rows that agree: exactly one stdout holds the JSON object and 9 are empty; the test passes 10 times in a row"
```

## stories/s4-install/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-install
title: "The installer writes the PreToolUse handler for AskUserQuestion only when the capability is recorded as measured"
dependsOn:
  - s1-spike
```

## stories/s4-install/tasks/t1-claude-ask-hook-target/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-claude-ask-hook-target
title: "ClaudeAskHook: one handler in hooks.PreToolUse with the matcher AskUserQuestion, spliced like the SessionStart handler"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/src/Install/ClaudeAskHook.cs
  - src_mcp/src/Install/ClaudeHook.cs
  - src_mcp/src/Install/FileEdit.cs
  - src_mcp/src/Install/IInstallTarget.cs
  - src_mcp/tests/TheClaudeAskHookTargetTests.cs
dod:
  - id: d1
    item: "red first; the target writes ONE group in hooks.PreToolUse: matcher AskUserQuestion, type command, command the path of coai-mcp, args --ask-hook, timeout 120; the splice code of ClaudeHook is widened and shared, not copied"
  - id: d2
    item: "the target is planned only when claude.askHook.status of the shipped record is measured, and that word says that every supported permission mode fails open (s1 t2); with failed or no record the target is reported as skipped with the reason, and nothing is written"
  - id: d3
    item: "a group of PreToolUse that is not ours is byte for byte as it was; a second run changes nothing; a new binary path replaces the command in place; the file is read again before the rename as ClaudeHook does"
  - id: d4
    item: "a remove run takes out our group only; no version of the installed CLI is read to decide (ledger entry 1.8)"
```

## stories/s4-install/tasks/t2-old-guards-rewritten/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-old-guards-rewritten
title: "The two tests that held \"no PreToolUse hook is ever written\" now hold the new rule"
kind: test
complexity: 4
dependsOn:
  - t1-claude-ask-hook-target
parallel: false
security: true
files:
  - src_mcp/tests/AClaudeHookIsAddedAsLinesTests.cs
  - src_mcp/tests/AnUnknownFlagIsSixtyFiveTests.cs
  - src_mcp/src/Install/SetupClientsMode.cs
dod:
  - id: d1
    item: "with the capability measured, after every kind of run the only PreToolUse group that the installer made is the AskUserQuestion group, and no other event but SessionStart and PreToolUse was touched"
  - id: d2
    item: "with the capability failed or absent, the old assertion holds unchanged: no PreToolUse and no AskUserQuestion text in the settings file"
  - id: d3
    item: "every test uses a scratch home; the remarks of ClaudeHook.cs and SetupClientsMode.cs say the new rule and name section 17.5 of server.md"
```

## stories/s5-proof/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s5-proof
title: "Proof: the epic acceptance on the real binary, one real session with real consask rows, the documents"
dependsOn:
  - s3-consask-answer
  - s4-install
```

## stories/s5-proof/tasks/t1-epic-acceptance/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-epic-acceptance
title: "The epic acceptance on the real binary with FakeCli rows: answered, then the person, then answered again after the window"
kind: test
complexity: 5
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/tests/TheAskHookEpicAcceptanceTests.cs
dod:
  - id: d1
    item: "call 1 of a session prints the JSON object with an answer for every question; call 2 five minutes later (the state file is written by the test) prints nothing; a call with a reservation 31 minutes old is answered again"
  - id: d2
    item: "rows that disagree, rows that all fail and a row that answers with a label that was not offered each give an empty stdout and exit 0"
  - id: d3
    item: "a call in a permission mode outside answerModes, a call with two equal question texts and a call with no session_id each print nothing and leave no state file"
  - id: d4
    item: "the installer part: a scratch home gets the group when the record says measured and stays without it when the record says failed"
```

## stories/s5-proof/tasks/t2-real-session/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-real-session
title: "One real interactive session: the first question is answered by the real consask rows, the second reaches the widget"
kind: measure
complexity: 3
dependsOn:
  - t1-epic-acceptance
parallel: false
security: false
files:
  - v2/epoch-4/e1-ask-hook/RESULTS_e1_proof.md
dod:
  - id: d1
    item: "the run uses a scratch project folder with the hook in its own settings file and the built binary; at most 6 paid model calls; the file records the two questions, what the screen showed and the notice that was written"
  - id: d2
    item: "a run with the binary path made wrong shows the native widget: the hook fails open in the real client"
  - id: d3
    item: "the file names the permission mode of the session; when a supported mode is not in answerModes, one start in that mode shows the widget for the first question"
```

## stories/s5-proof/tasks/t3-docs/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-docs
title: "Docs: the hook in ARCHITECTURE.md, README.md and the knowledge base; server.md records what E1 decided differently"
kind: docs
complexity: 3
dependsOn:
  - t2-real-session
parallel: false
security: false
files:
  - ARCHITECTURE.md
  - README.md
  - research/module_server.md
  - research/module_tests.md
  - v2/architecture/server.md
dod:
  - id: d1
    item: "README.md says what the hook does, the 30 minute window, the switch COAI_ASK_HOOK and how to see the answers in the notifications; research/module_tests.md lists the new scenarios"
  - id: d2
    item: "server.md gets the section \"What epoch 4 E1 decided differently from sections 3, 6, 17 and 22\": the majority counts the launched rows, the notice is local (no hub), the version is history, and the installer writes the hook from epoch 4"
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

