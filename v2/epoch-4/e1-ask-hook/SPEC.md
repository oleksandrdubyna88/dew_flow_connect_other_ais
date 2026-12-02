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
