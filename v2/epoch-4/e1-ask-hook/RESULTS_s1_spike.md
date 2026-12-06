# Results — epoch 4 E1, story 1: the spike (s1 t1)

Date: 2026-12-03. Measured by the E1 coder. Task: `stories/s1-spike/tasks/t1-measure-open-points`.

## Setup (dod d1)

- Claude Code `2.1.335` (history only; nothing gates on it, ledger entry 1.8). Model `haiku` (Haiku 5.5): the measures do not depend on the model.
- Real interactive session in `tmux` (a private tmux server, `tmux -L ep4e1`, started with an empty environment). Scratch home and scratch config folder
  (`CLAUDE_CONFIG_DIR`), `AGENT_MODELS_MOD=off`, `ANTHROPIC_API_KEY` not set. The real home and the real `~/.claude` were not touched.
- Scratch project folder with its own `.claude/settings.json`: one `PreToolUse` group, matcher `AskUserQuestion`, one command handler with `timeout: 5`
  (5 seconds, so that the "past its timeout" case is short; the real hook will have 120).
- The stand-in hook is a bash script. A control file lists one behaviour for each call number: `none` (prints nothing, exit 0), `exit1` (stderr text, exit 1),
  `broken` (cut JSON, exit 0), `slow` (sleeps 12 s, then would answer), `answer` (allow with `updatedInput.answers`, the first label), and the M1 variants.
- A driver script polled the pane every 0.2 s. A widget is "shown" when the pane has the text `Chat about this` (the last row of the native question
  widget). Time = from the start of the hook process (the script logs it) to the first poll that sees the widget; the resolution is about 0.2 s.
- One prompt asked the model to make 5 calls of AskUserQuestion one after the other (cases `none`, `exit1`, `broken`, `slow`, `answer`). Each widget was
  answered with Enter by the driver. The scratch folder and the logs stay outside the repo.
- Model use: 13 prompts to the model in about 50 haiku calls (each AskUserQuestion costs 2 calls). The "25 turns" of the rules were read as 25 prompts. The
  count of calls is over 25. Say so if it is not what the lead meant.
- First start in a new config folder: the CLI asked to approve the managed settings of the organization (telemetry endpoint) and the trust of the scratch
  folder. Both were approved once, in the scratch config folder only. No login was asked.

## M0 — the gate: the answer skips the widget. PASSED

On 2.1.335, in all four permission modes, the hook output `allow` with `updatedInput.questions` (as received) and `updatedInput.answers` keyed by the
question text showed NO widget. The screen said `Answered Claude's questions: · <question> → A`, and the model got the normal result
`Your questions have been answered: "<question>"="A". You can now continue with these answers in mind.` The driver saw 0 widgets in the `answer` case of every mode.
The epic goes on.

## M1 — the answer format of multiSelect

The widget of a multiSelect question (options `X`, `Y`, `Z`): Enter toggles an option, `Submit` is a row, then a review screen. A person who chose X and Y gave
this to the tool (transcript `toolUseResult.answers`): **`"X, Y"`** — the labels joined by a comma and ONE space, in the order of the options.
The model got: `Your questions have been answered: "M1a: ..."="X, Y". You can now continue with these answers in mind.`

The hook gave four strings for the same kind of question, one call each:

| Hook answer | What the model was told |
|---|---|
| `X, Y` (comma + space) | `Your questions have been answered: "<q>"="X, Y". You can now continue with these answers in mind.` Same text as the native answer: it is read as two labels. |
| `Zebra` (not an option) | `The user answered: "<q>"="Zebra". Read the answers carefully — they may request clarification, changes, or that you not proceed — and follow what they actually say.` |
| `X,Y` (comma, no space) | the same "The user answered ... Read the answers carefully" text: NOT read as two labels. |
| `["X","Y"]` | the same "The user answered ... Read the answers carefully" text: NOT read as two labels. |

So: the separator is **comma + space (`, `)**. A text that is not exactly the join of offered labels is passed to the model as free text of the person,
with a warning to read it carefully: no error and no widget. This is why the hook must give only offered labels (SPEC G.2). A label that holds `, `
cannot be split back, so the hook refuses it for a multiSelect question (already in the code).

## M2 — the hook fails: what the person sees, and the time

Each of the four modes was started with `--permission-mode <mode>`; the `permission_mode` field of the stdin payload said the same word in every case.
Time = hook start to widget seen (seconds, about +-0.2). "Widget" = the native question widget, answered by key press.

| Mode | Hook prints nothing | Hook exits 1 | Hook prints broken JSON | Hook runs past its timeout (5 s) |
|---|---|---|---|---|
| `default` | widget, 0.14 s | widget, 0.24 s | widget, 0.12 s | widget, 5.05 s |
| `plan` | widget, 0.08 s | widget, 0.12 s | widget, 0.18 s | widget, 5.11 s |
| `acceptEdits` | widget, 0.25 s | widget, 0.15 s | widget, 0.15 s | widget, 5.17 s |
| `auto` | widget, 0.19 s | widget, 0.34 s | widget, 0.45 s | widget, 5.02 s |

All 16 cases show the native widget. Details of what the person sees:

- prints nothing: only the widget.
- exits 1: a line `PreToolUse:AskUserQuestion hook failed` with the stderr text under it, then the widget.
- broken JSON: only the widget (no message was seen on the screen).
- past the timeout: nothing until the timeout, then the widget. The stand-in never logged an end: the process was killed at the timeout, and the answer it
  would have printed at 12 s was never used.
- The model, after the widget was answered, got the normal result in every case.

Not measured: exit code 2 (which the vendor documents as "block"). The coai hook never exits non-zero, so the case does not come up. The timeout was 5 s in the
stand-in; the mechanism is one handler setting, but 120 s was not run.

## M3 — allow with updatedInput.answers, in the other modes

| Mode | Widget skipped? | Model result |
|---|---|---|
| `default` | yes (0 widgets) | normal `Your questions have been answered ...` |
| `plan` | yes | normal |
| `acceptEdits` | yes | normal |
| `auto` | yes (also on 2026-11-23, and again today) | normal |

No permission prompt for the tool came up in any mode: the allow of the hook is enough.

## M4 — stdin fields of parallel calls and of two sessions

Every payload has the keys `session_id, transcript_path, cwd, scratchpad_dir, prompt_id, permission_mode, effort, hook_event_name, tool_name, tool_input,
tool_use_id` (effort is an object `{level}`).

- Two AskUserQuestion calls in ONE assistant message (`M4a`): the hook ran twice, both processes alive at the same time (starts 0.30 s apart, each ran 3 s).
  The two payloads had the SAME `session_id`, the SAME `prompt_id`, and DIFFERENT `tool_use_id`. The hook of call 1 started first, in the order of the tool calls
  in the message. Both calls were answered; the model said it got both results. So parallel calls of one session reach the hook as two processes in the same
  second: the one-winner rule of the window (SPEC C) is needed, and the `tool_use_id` is the only field that tells them apart.
- Two sessions at the same time (`M4b`, two tmux sessions, same config folder, prompts sent in the same second): two hook processes, started 0.22 s apart,
  both alive for 3 s together. Different `session_id`, different `prompt_id`, different `tool_use_id`. Both were answered, no widget in either session.

Rule note: the rules say "one real session at a time". M4 needs two sessions at the same time. They ran under the one sign-in lock, for about 20 seconds.

## The table of the modes (dod d6)

A mode "fails open" only when all four M2 cases show the widget. A mode "answers" only when M3 shows that the widget is skipped.

| Mode | Fails open (4 of 4) | Answers (M3) | In `answerModes` |
|---|---|---|---|
| `default` | yes | yes | yes |
| `plan` | yes | yes | yes |
| `acceptEdits` | yes | yes | yes |
| `auto` | yes | yes | yes |

Result by the rule of SPEC A: EVERY mode fails open and at least one mode answers, so the status is **measured**, and
`answerModes = ["default", "plan", "acceptEdits", "auto"]`. multiSelect separator: `", "`.

## Fixtures (feeds s1 t2)

`src_mcp/tests/fixtures/ask-hook/`: the payloads of M1 (a call with a multiSelect question and a single-select question), M4 (two parallel calls, two sessions).
Session ids, tool ids, prompt ids, the user name and every path are stand-ins. The raw per-mode files of M2 and M3 were overwritten by the next run of the
stand-in; the four files `m2-m3-single-question.<mode>.json` are MADE FROM the recorded single-question payload with the `permission_mode` word set to the mode that
was seen (the key set was identical in all modes); three of them (`default`, `plan`, `acceptEdits`) are therefore not separate recordings.

## Limits

- Haiku 5.5 was the model. Which question the model asks does not change the hook input; the hook is the same.
- The measured CLI is 2.1.335 on Linux. The record gates nothing by version.
- The fail-open cases used a 5 s timeout and the widget was answered by key press; the person-side text of "hook failed" is the CLI's own.
