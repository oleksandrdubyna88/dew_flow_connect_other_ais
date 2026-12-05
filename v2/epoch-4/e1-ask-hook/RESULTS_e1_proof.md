# Results — epoch 4 E1, story 5 task 2: the proof run in a real session

SUPERSEDED for the short answer below by the section "Fourth attempt, 2026-12-05" at the end of this file: the real consask answer was measured there and the dod is met. Date: 2026-12-03. The `status` of task t2 is `in-progress` (the validator allows open, in-progress, done only): its dod is NOT met. Measured by the E1 coder, on the code of the branch `feat/v2-ep4-e1` at `90d9b80d`.

## Short answer

- NOT PROVEN: a question answered by the real consask rows. The one real row (claude, `haiku`) could not start: `exit 1: Not logged in · Please run /login`.
  The hook then did what it must do. It failed open: the person got the native widget for both questions, one notice was written.
- PROVEN in the real client: the built binary runs as the hook with `args: ["--ask-hook"]`; the `env` of the project settings reaches it; with the rows unable to
  answer it prints nothing and exits 0, and the widget is shown; with a binary path that does not exist the widget is shown.
- The rule "if the CLI asks for a login, stop and report" was followed: no workaround was tried. Another run needs a row that has a credential (see open points).

## What was run (dod d1)

- Claude Code `2.1.335` (history only), model `haiku` for the session, in tmux (a private tmux server), scratch home and scratch config folder, `AGENT_MODELS_MOD=off`,
  `ANTHROPIC_API_KEY` not set. The sign-in lock of the epoch was held for the run and released after it.
- Scratch project folder `proof/proj2` (a git repository with one empty commit) with its own `.claude/settings.json`: one `PreToolUse` group, matcher `AskUserQuestion`,
  `{type:"command", command:<the built coai-mcp of the branch, Debug>, args:["--ask-hook"], timeout:120}`, and an `env` block with a scratch `COAI_DATA_DIR`,
  `COAI_CONSASK_ROWS` (one row: `claude`, model `haiku`, prompt `question-opinion`) and `COAI_CONSASK_ROW_MINUTES=2`. The real home and the real data folder were not touched.
- The session was started in permission mode **`default`**. All four modes of the record (`default`, `plan`, `acceptEdits`, `auto`) are in `answerModes`, so no supported
  mode is outside the list and no start in an unlisted mode was needed (dod d3).
- Paid model calls: 5 of at most 6. Session 1: 3 calls of the session model (call 1 of the tool, call 2 of the tool, the final text). The row made 0 (it was not logged in). Session 2: 2 calls.

## The two questions (session 1, mode `default`)

The model was asked to call AskUserQuestion twice, one call at a time.

| Question | Text | What the screen showed | Who answered |
|---|---|---|---|
| 1 | `P1: Which test style do you prefer?` (Unit tests / Integration tests) | the native widget, 4.6 s after the prompt was sent | the test driver pressed Enter (first option) |
| 2 | `P2: Which colour should the button be?` (Blue / Green) | the native widget, 1.4 s after the answer to question 1 | the test driver pressed Enter |

Question 1 should have been answered by the rows and was not (below). The widget of question 2 is what the window gives: the first call reserved the window of 30 minutes (it was the winner), and the reservation stays
when the winner cannot answer (SPEC section 1, decision 3; C). So call 2 found an open window, printed nothing, wrote no notice, and the person got the widget. This part of the design worked as written.

### Why question 1 was not answered

The record of the consask call (`question-consults`, scratch data folder) has one row `haiku`: status `failed`, reason `exit 1: Not logged in · Please run /login`, 0.9 s, 0 tokens in,
0 out, no cost. A consask row of the runtime `claude` is not started with the sign-in of the session that runs the hook: the child told us it has none. The sign-in folder of this task
holds the session's sign-in only (task rules). So this run could not have a real answer. The verdict was "not settled" and the output was empty.

### The notice that was written

One line in `server-notices.jsonl` (scratch data folder), class `outcome`, source `ask-hook`, code `ask-hook-not-settled`, no toast:

- title: `The consultants did not agree on an AI question, so you were asked`
- detail: `Question 1 had no answer that more than half of the 1 launched row(s) gave; 0 row(s) gave a valid answer. Claude Code showed its own question to you.`
- cure: `Nothing is needed. You can answer the question that is on your screen.`

No notice `ask-hook-failed` was written: a row that fails is a row that gave no answer, and the verdict is not settled (SPEC D).
(Open point: the title says "did not agree", but here the only row failed. The text is true for the person: they were asked. A more exact title for "no row could answer" is a small change.)

## The binary path made wrong (dod d2)

Scratch project folder `proof/proj3`: the same settings, but `command` is a path that does not exist. One question (`P3: Which test style do you prefer?`), mode `default`.

- The screen showed `PreToolUse:AskUserQuestion hook failed` and `Error occurred while executing hook command: ENOENT: no such file or directory, posix_spawn '<the path>'`, and then the NATIVE WIDGET.
- No answer was given by any hook, the tool result was a normal answer of the person (the driver pressed Enter).

So the hook fails open in the real client when the command cannot be started.

## What this run adds to the measures of story 1

- The `args` form of a hook handler (`command` + `args`) is run by the client as written. The environment of `settings.json` (`env`) reaches the hook process.
- With a hook that exits 0 and prints nothing, the widget shows (same as M2, now with the real binary).
- Time of the hook with a row that fails at once: the widget came 4.6 s after the prompt, and that time includes the first call of the model. The real times of rows that answer were NOT measured (risk 3 of SPEC J stays open).

## Open points

1. Run again with a row that has its own credential (an `ANTHROPIC_API_KEY` or a pool key for the `claude` row, or a codex or agy row with its own sign-in). That run needs a person to
   supply the credential; the rules of this task do not allow the coder to read or make one. Cost: 4 more calls (2 of the session for question 1, plus the second question and the final text), and one for each row.
2. Decide if a row that cannot start (not logged in) should say so in the notice. Today it is a "not settled" notice with the text above.
3. The answered path of the real binary is covered by the tests with the fake CLI (`TheAskHookEpicAcceptanceTests`) and the real client by the spike M0 of story 1 with a stand-in hook; the two have not met in one run.

## Second attempt, 2026-12-05: blocked before the first model call

The plan was: the same scratch project, a codex row (it reads `$HOME/.codex` of the scratch home) as the active consask row, and the claude sign-in in a scratch config folder under the sign-in lock.
Everything was prepared (binary built from `f956a150`, three project folders with the hook in their own settings file, the codex login of the scratch home checked with `codex login status`, no model call).
The session started, the folder was trusted (a scratch folder made for this run), and no organization dialog "Managed settings require approval" appeared. The first prompt was refused by Claude Code:
`You've hit your weekly limit · resets 9am (Europe/Paris)` (screen text; `Usage limit reached`). So:

- Paid model calls made in this attempt: 0 of at most 6. The hook was not started (no file in the scratch data folder). Nothing was measured.
- By the rules of this task the run stopped there: no other account or key was tried. The sign-in lock was released, the sign-in copy was removed from the scratch config folder, and the scratch sign-in file was refreshed from it.
- Task t2 stays `in-progress`. The dod is NOT met. Run it again after the limit resets, with the same prepared folders.

## Third attempt, 2026-12-05 (after the owner said "no limit now"): blocked the same way

The same prepared setup was run again under the sign-in lock. The session started with no dialog. The first prompt was refused again with
`You've hit your weekly limit · resets 9am (Europe/Paris)`. So: 0 paid model calls in this attempt, the hook did not run, nothing was measured. The run stopped by the rules;
the lock was released and the sign-in copy removed. Task t2 stays `in-progress`; the dod is NOT met.

## Fourth attempt, 2026-12-05 (new sign-in, Claude Max): the dod is met

Setup: Claude Code `2.1.337` (history only), model `haiku`, tmux (private server), scratch HOME `ep4-e1-spike/home` (it holds the codex sign-in as `$HOME/.codex`; not read), scratch config folder, `AGENT_MODELS_MOD=off`, no `ANTHROPIC_API_KEY`, sign-in lock held and released.
Built binary of `f956a150` (Debug) as the hook (`args: ["--ask-hook"]`) in the project's own `.claude/settings.json`. Row (scratch `COAI_CONSASK_ROWS`, the only active row): `codex`, runtime `codex`, no model (the CLI's own default), prompt `question-opinion`, `COAI_CONSASK_ROW_MINUTES=2`.
No managed-settings dialog and no theme picker appeared; the only dialog was "Yes, I trust this folder" for each scratch project folder made for this run (accepted).
The permission mode of the session: **`default`** (the screen said "manual mode on"). All supported modes are in `answerModes`, so no start in an unlisted supported mode was needed (d3).

### Run A: two questions (mode `default`, project `proj-ok`)

| Question | What the screen showed | Who answered |
|---|---|---|
| 1 `P1: Which test style do you prefer?` (Unit tests / Integration tests) | NO widget. The screen showed `Answered Claude's questions: P1 ... -> Unit tests` | the real consask row `codex` (record status `answered`, 5.7 s, 16310 tokens in, 85 out, no cost field) |
| 2 `P2: Which colour should the button be?` (Blue / Green) | the NATIVE WIDGET (options Blue, Green, "Type something.", "Chat about this") | nobody: the window (30 minutes) was open, the hook printed nothing; the session was stopped at the widget |

Time from the prompt to widget 2: 11.6 s, including both model calls of the session and the codex row. The row's home was the scratch home: it found its sign-in (the earlier failure "Not logged in" did not repeat).

The notice written (one line, class `outcome`, source `ask-hook`, code `ask-hook-answered`, no other notice):
- title: `The consultants answered 1 question of an AI session in your place`
- detail: `Q1 "P1: Which test style do you prefer?": Unit tests; agreed: codex. Reason given: <the row's reason, cut by the hook>`
- cure: `Nothing is needed. To stop this, set COAI_ASK_HOOK to 0. The AI got these answers as if you gave them.`

This closes open point 3 of the first run: the answered path of the real binary and the real client met in one run.

### Run B: the binary path made wrong (d2, project `proj-bad`, mode `default`)

Question `P3: Which test style do you prefer?`. The native widget was shown 3.3 s after the prompt (options Unit tests, Integration tests). No hook ran, no data folder was made. (The text of the hook-failed line was not on the screen when the pane was read; the first run recorded it: `ENOENT ... posix_spawn`.) The hook fails open in the real client.

### Run C: mode `dontAsk` (project `proj-dontask`; a mode outside `answerModes`, notMeasured in the record)

The model called AskUserQuestion once. The client DENIED the tool itself: `Permission to use AskUserQuestion has been denied because Claude Code is running in don't ask mode.` No widget was shown, and the model said it did not retry. No file was made in the scratch data folder of the run, so it is not known if the hook was started; its output (nothing) did not matter, because the denial is the client's.
Fact for the record: in `dontAsk` there is no widget for AskUserQuestion; the question is not asked at all. The hook cannot make it worse.

### Not run

- `bypassPermissions`: not run: the owner did not allow the bypass confirmation.
- exit code 2 of the hook and the 120 s timeout: not run; the hook never exits with 2 and the cap of paid calls did not leave room for a changed hook.

### Paid calls

Model calls of the session as counted by turns: run A 2 (tool call 1, tool call 2; the session was stopped at widget 2, no final text) + 1 codex row call; run B 1; run C 2 (tool call, text). Total 6 of at most 6. Claude Code may also make its own small calls (a suggested next prompt was shown in run C) that are not counted here.
A first start of run B typed the prompt into the trust dialog and chose "No, exit": no model call was made by that start.
