# Plan bundle: v2 epoch 4 e3-claude-mod

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

# Spec — epoch 4, E3 "Claude mod: phrases, active consults, failures"

> Status: **plan only, nothing built, 2026-12-02.** Plan gate 2026-12-02: proceed (codex only; the agy quota was spent); the accepted findings are in the text (the last section). The owner approved the plan of epoch 4 on 2026-12-02 («одобряю план 4», as the lead gave it). Not started: hour 0 is the first code, and it is not set.
> Scope: a new folder `mods/coai-band`, the installer of `src_mcp`, one reader mode, one small file of the extension.
> Written by the planner from `v2/`, the code at main `48ff5c60` and `dew_flow_mods` at `origin/main` `9119e1e`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget: [BUDGET.md](../BUDGET.md); architecture: [extension.md](../../architecture/extension.md) §6, §10 rows 5 and 8.
> Stories and tasks: the YAML tree under `stories/` (4 stories, 10 tasks, complexity sum 45, no task above complexity 7).

## 0. Goal, and what is there today

Goal: a person who works in the Claude CLI sees coai there. A band above the prompt shows the phrases as buttons, the
consultations that run now, and the failures that are open.

What is there today:

- `coai-mcp --band-json` exists (`src_mcp/src/BandJsonMode.cs`). It prints `{phrases, consultations, failures}`. It is a
  reader. `phrases` is always empty: the phrases are in the VS Code user settings (`coai.phrases`,
  `src_vs_code/src/phrases.ts`) and the server has no file to read them from.
- There is no `mods/` folder in this repository.
- The mod `agent-models` is the model for the structure (`dew_flow_mods · plugins/agent-models`: `.claude-plugin/plugin.json`,
  `hooks/register.tsx`, `tests/`). Its CI runs the vendor validator and the mod tests with no sign-in.
- **The install road changed after the architecture was written.** extension.md §6 says: append the folder to
  `env.CLAUDE_CODE_PLUGIN_DIRS`. Since 2026-11-23 `agent-models` is installed through the plugin marketplace
  `dew-flow-mods` (`dew_flow_mods · README.md`). So it is not known which road loads a local mod today and keeps the other
  mod. Story 1 measures it.
- The installer has a target list for each client (`InstallTargets.For` in `src_mcp/src/Install/IInstallTarget.cs`).

## 1. Decisions that change extension.md

1. **The road is measured first.** The installer uses the road that story 1 chose: a plugin entry made by the vendor
   commands, or the variable. The rule of §6 stays for both: what was there is kept.
2. **The phrases go through a file.** The extension writes a person-level file `phrases.json` in the data directory.
   `--band-json` reads it. The source of the phrases stays the VS Code setting (§10 row 5).
3. **Linux and WSL only in this epoch.** Native Windows is not run and is said as not run.

## A. Story 1: the measure and the skeleton

The measure runs in a scratch `HOME` and a scratch `CLAUDE_CONFIG_DIR`. It makes no model call and reads no real config.

| Road | What is measured |
|---|---|
| A, a plugin entry | a local marketplace folder is added and the mod is installed by the vendor commands |
| B, the variable | the folder is appended to `env.CLAUDE_CODE_PLUGIN_DIRS` in `settings.json` |

Each road is run with `agent-models` installed first and installed second, and compared by what the files hold. The
result names one road. Only that road is then proven in real sessions: one early session with the skeleton (s1 t2), and
both install orders at the end (s4 t1). A road that was not chosen is not run in a real session. Then the skeleton
is made: the manifest, an empty band, and one CI job on Linux that runs the vendor validator and the mod tests. The
Claude Code package is a devDependency of the mod folder only, at one exact version. The extension and the server get no
new dependency.

## B. The phrase file

`src_vs_code/src/phrasesFile.ts` writes `<dataDir>/phrases.json` with the atomic writer: when the phrases change, and one
time after the sidebar said `menuReady`. Nothing is written during activation (the 2 s budget).

`BandJsonMode` reads the file: at most 30 phrases, each text at most 2000 characters. A missing, empty or broken file is
an empty list. The mode stays a reader and never makes the data directory.

## C. The band (`hooks/register.tsx`)

- A timer of 5 seconds from the start of the session. Each tick runs `coai-mcp --band-json` by its **full path**, as a
  program with an argument list, with a timeout of 3 seconds. The installer wrote the path into the mod config. A name is
  never looked up in the current folder.
- On a timeout, and when the session ends or the mod is unloaded, the whole process tree of the call is killed and
  reaped before the next tick starts. The call runs in its own process group; the group gets the kill signal; the tick
  waits for the exit.
- Three parts: phrase buttons (a press puts the text into the prompt box and does not send it), one row for each active
  `cons` and `consask`, each open failure in red with its title cut to 120 characters.
- Every text from the JSON is shown as text. Control characters and escape sequences are removed from what is SHOWN.
- **A phrase has two texts.** The label of the button is the cleaned first line, cut to 40 characters. The payload of
  the button is the exact original text, with its new lines and tabs.
- Faults: exit 64 (a binary too old for the mode), a missing binary and a timeout each show one short line one time. The
  band stays. Every event is passed on to the next handler.
- No band in a `-p` run, and none when `COAI_BAND` is `0`.

## D. The tests of the mod

They run with the vendor test command: the three lists from a fixture, the empty object, a failure title with an escape
sequence, a phrase press, and three stand-in programs (exit 64, missing, a sleep of 10 seconds). The timer must not stack
calls. Two more: a stand-in that starts a child and sleeps (after the timeout both process ids are gone), and a phrase
with two lines and a tab (the press gives the exact original text).

## E. Install (`ClaudeMod`)

A new target of the Claude client, kind `mod`, after the two that exist.

1. The built files of `mods/coai-band` are embedded in the binary. The release asset stays one file.
2. A first install writes them to a temporary folder beside the target and renames it into place. It writes the full
   path of `coai-mcp` into the mod config.
3. **An upgrade never renames onto the folder that is there** (a rename over a folder that is not empty fails on
   Linux). The steps: (a) the new files go to a temporary folder beside the mod folder; (b) the old folder is moved
   aside under a name that the install record holds; (c) the new folder is renamed into place; (d) the registration
   is written; (e) the aside is deleted.
4. **One transaction.** The old folder and the old registration stay until (c) and (d) both succeeded. A failure at any
   step puts both back and reports the step. A run that finds the marks of a stopped run (an aside with no folder in
   place, or a temporary folder) first restores or removes them. Only a folder that the install record names is ever
   moved or deleted. Task s3 t3 tests a failure and a stop at each step, and a retry.
5. It registers the mod by the measured road. With the variable road the value is appended with the delimiter of the
   platform. An entry that was there stays, byte for byte.
6. A second run changes nothing. A new binary replaces the files and the path. A remove run takes out our entry and our
   folder only.

**The stop rule.** When story 1 finds no road that keeps both mods, s3 is not started. The mod is then installed by hand
with the lines of the README, and the install half of the `doneWhen` line is not met. A change of that line needs the
approval of the owner: ledger epoch 3 has its one allowed change (entry 3.1), so such a change is the second one and stops the plan for a whole re-review.

## F. Security rules

1. The mod starts one program, `coai-mcp`, by a full path that the installer wrote. It never builds a shell line.
2. The band shows text from the notice file, which another process wrote. It is cleaned before the render.
3. The installer writes inside the Claude config folder of the host only. A mods folder that is a link to another place
   is refused.
4. The mod holds no secret and reads none. `--band-json` opens no vault.
5. Tasks that touch these rules have `security: true` (3 of 10).

## G. Growth and interruption

- `phrases.json`: one file, at most about 60 KB (30 phrases of 2000 characters). It is replaced, never appended.
- The mod folder: replaced on install, removed on a remove run. An upgrade leaves at most one aside and one temporary
  folder for a short time; the next run removes what a stopped run left.
- One child process each 5 seconds for each open Claude session, at most 3 seconds long. A tick does not start while the
  call before it runs. The timer ends with the session.

## H. Not in E3

- The mod on native Windows.
- Editing a phrase in the band.
- The mod in the marketplace `dew-flow-mods`. It is a second repository and a second release gate. It is planned only
  when story 1 shows that no local road works, and then the owner decides.
- A toast in the CLI. The band is the place for failures.

## I. Risks, and what the owner decided

1. **No local road keeps both mods.** See the stop rule of section E.
2. **Two bands above the prompt** (agent-models and coai) take space. The plan builds a short band: one line for the
   phrases, one line for each active row. This was not among the five questions that the owner answered on 2026-12-02;
   the owner can change it, and it is no condition of the start.
3. **The real sessions need a sign-in in a scratch config folder.** The owner gives it before hour 0 (answer 3 of
   2026-12-02, BUDGET.md section 7), through the environment of the runner.
4. **A new Claude Code changes the mod API.** The validator and the tests run in CI with one exact version. A newer
   installed CLI is not a gate (ledger entry 1.8); a band that cannot render shows nothing.

## J. Build order, test plan, Definition of Done

Order: s1 → s2 → s3 → s4. Each code task is red first. The mod tests run with the vendor test command. The installer
tests use a scratch home. The epic is done when the `doneWhen` line of `epic.yaml` holds and the two real sessions (one
for each install order) are recorded.

## Changes to doneWhen

| Line | Was | Now | Reason |
|---|---|---|---|
| 1 | "mod: phrases, active consults, failures; appends to CLAUDE_CODE_PLUGIN_DIRS in both install orders" | "mod: phrases, active consults, failures; installed by the road that story 1 measured (a plugin entry or CLAUDE_CODE_PLUGIN_DIRS, appended and never replaced); agent-models stays loaded in both install orders" | agent-models is installed through the marketplace `dew-flow-mods` since 2026-11-23, so the variable may not be the road that works |

It is a part of ledger entry 3.1 of [PLAN.md](../../PLAN.md), which the owner approved on 2026-12-02.

## Plan gate 2026-12-02: the accepted findings, and where each one is

| Finding | Where |
|---|---|
| 1. A rename over a mod folder that is not empty fails on Linux | section E steps 3 and 4; s3 t1, s3 t3 |
| 2. In part: the CHOSEN road is proven by a real session in both install orders, both mods loaded. Not every candidate road (rejected for the budget) | section A; s1 t2, s4 t1 |
| 3. Kill and reap the whole process tree of the call | section C; s2 t2, s2 t3 |
| 4. A phrase of more than one line: the payload is the exact text | section C; s2 t2, s2 t3 |
| 5. The install is one transaction over the folder and the registration | section E step 4; s3 t1, s3 t3 (new task) |

## epic.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: e3-claude-mod
title: "Claude mod: phrases, active consults, failures"
half: extension
dependsOn: []
doneWhen:
  - "mod: phrases, active consults, failures; installed by the road that story 1 measured (a plugin entry or CLAUDE_CODE_PLUGIN_DIRS, appended and never replaced); agent-models stays loaded in both install orders"
spec: SPEC.md
```

## stories/s1-road-and-skeleton/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s1-road-and-skeleton
title: "Measure which road loads a local mod on the installed Claude Code beside agent-models, and make the mod skeleton that the vendor validator accepts"
dependsOn: []
```

## stories/s1-road-and-skeleton/tasks/t1-install-road-measure/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-install-road-measure
title: "Measure in a scratch config folder: a plugin entry and CLAUDE_CODE_PLUGIN_DIRS, each with agent-models present, in both install orders"
kind: measure
complexity: 4
dependsOn: []
parallel: false
security: false
files:
  - v2/epoch-4/e3-claude-mod/RESULTS_s1_install_road.md
dod:
  - id: d1
    item: "every run uses a scratch HOME and a scratch CLAUDE_CONFIG_DIR; the real config of claude is not read and not written; no model call is made"
  - id: d2
    item: "road A: a local marketplace folder added and the mod installed by the vendor commands; road B: the folder appended to env.CLAUDE_CODE_PLUGIN_DIRS in settings.json; the file has for each road the exact commands or file change, the exit codes and what the files hold after"
  - id: d3
    item: "for each road, with agent-models installed first and installed second (by its marketplace and by the variable): the file says if both mods are still registered after the second install"
  - id: d4
    item: "the file ends with one chosen road and the reason; when no road keeps both mods, the task stops, and story s3 is not started (SPEC section E)"
```

## stories/s1-road-and-skeleton/tasks/t2-mod-skeleton/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-mod-skeleton
title: "The mod folder mods/coai-band with its manifest, an empty band and its test command in CI"
kind: code
complexity: 4
dependsOn:
  - t1-install-road-measure
parallel: false
security: false
files:
  - mods/coai-band/.claude-plugin/plugin.json
  - mods/coai-band/hooks/register.tsx
  - mods/coai-band/package.json
  - mods/coai-band/package-lock.json
  - mods/coai-band/tests/band.test.tsx
  - .github/workflows/ci.yml
dod:
  - id: d1
    item: "the folder has the structure of the agent-models mod (dew_flow_mods, plugins/agent-models): the manifest, hooks/register.tsx and tests; the vendor validator accepts it with no finding"
  - id: d2
    item: "the Claude Code package is a devDependency of the mod folder only, at one exact version, with its licence and publisher named in the result; the extension and the server get no new dependency"
  - id: d3
    item: "one CI job on Linux runs the validator and the mod tests with no sign-in; it runs only when a file under mods/ changed or on main"
  - id: d4
    item: "the skeleton, installed by the chosen road in a scratch config folder beside agent-models, is seen loaded in one real session before story s2 starts; the sign-in of that session comes from the environment of the runner and is never copied from the real config folder"
```

## stories/s2-band/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s2-band
title: "The band above the prompt: phrase buttons, active consultations and open failures, read from coai-mcp --band-json every 5 seconds"
dependsOn:
  - s1-road-and-skeleton
```

## stories/s2-band/tasks/t1-phrases-file/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-phrases-file
title: "The phrases reach the band: the extension keeps a person-level phrase file, and --band-json reads it"
kind: code
complexity: 4
dependsOn: []
parallel: false
security: false
files:
  - src_vs_code/src/phrasesFile.ts
  - src_vs_code/src/phrases.ts
  - src_vs_code/src/test/phrasesFile.test.ts
  - src_mcp/src/BandJsonMode.cs
  - src_mcp/tests/BandJsonModeTests.cs
dod:
  - id: d1
    item: "red first; the extension writes phrases.json in the data directory with the atomic writer when the phrases change and one time after the sidebar said menuReady; nothing is written during activation"
  - id: d2
    item: "BandJsonMode reads the file into phrases: at most 30 phrases, each text at most 2000 characters; a missing, empty or broken file is an empty list and exit 0; the mode stays a reader and never makes the data directory"
  - id: d3
    item: "the phrase text is the same in the settings and in the band: a test sets a phrase with quotes, a new line and non-Latin letters and reads it back equal"
```

## stories/s2-band/tasks/t2-band-render/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-band-render
title: "register.tsx: the 5 second timer, the call of coai-mcp by its full path, and the three parts of the band"
kind: code
complexity: 6
dependsOn:
  - t1-phrases-file
parallel: false
security: true
files:
  - mods/coai-band/hooks/register.tsx
  - mods/coai-band/hooks/band.ts
  - mods/coai-band/hooks/coai.ts
dod:
  - id: d1
    item: "the timer starts with the session and runs coai-mcp --band-json by the full path that the installer wrote into the mod config, as a program with an argument list and a timeout of 3 seconds; a name is never looked up in the current folder"
  - id: d2
    item: "on a timeout, and when the session ends or the mod is unloaded, the whole process tree of the call is killed and reaped before the next tick starts: the call runs in its own process group, the group gets the kill signal, and the tick waits for the exit"
  - id: d3
    item: "the band shows phrase buttons (a press puts the text into the prompt box and does not send it), one row for each active cons and consask, and each open failure in red with its title cut to 120 characters"
  - id: d4
    item: "every text from the JSON is shown as text: control characters and escape sequences are removed from what is SHOWN; the label of a phrase button is the cleaned first line cut to 40 characters, and the payload of the button is the exact original text of the phrase, with its new lines and tabs"
  - id: d5
    item: "exit 64 (a binary too old for the mode), a missing binary and a timeout each show one short line one time, and the band stays; every event is passed on to the next handler"
  - id: d6
    item: "a -p run and a session with COAI_BAND set to 0 show no band and start no timer"
```

## stories/s2-band/tasks/t3-band-tests/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-band-tests
title: "The mod tests: the three lists, the empty object, the faults, and a phrase press"
kind: test
complexity: 5
dependsOn:
  - t2-band-render
parallel: false
security: false
files:
  - mods/coai-band/tests/band.test.tsx
  - mods/coai-band/tests/coai.test.ts
  - mods/coai-band/tests/fixtures/band.json
dod:
  - id: d1
    item: "with a fixture that holds 2 phrases, 1 cons, 1 consask and 2 failures the band shows each; with three empty lists the band shows nothing"
  - id: d2
    item: "a failure title with an escape sequence and a new line is shown clean; a phrase press fills the prompt and sends nothing"
  - id: d3
    item: "a stand-in program that exits 64, one that is missing and one that sleeps 10 seconds each give the one line; the timer does not stack calls"
  - id: d4
    item: "a stand-in program that starts a child and then sleeps: after the timeout the program and its child are gone (their process ids do not exist), and the next tick starts only after that"
  - id: d5
    item: "a phrase with two lines and a tab: the button shows one clean line, and a press puts the exact original text into the prompt box"
```

## stories/s3-install/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s3-install
title: "coai-mcp --setup-clients installs and upgrades the mod as one transaction by the measured road, and keeps every mod that was there"
dependsOn:
  - s2-band
```

## stories/s3-install/tasks/t1-mod-target/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-mod-target
title: "ClaudeMod: the mod files carried in the binary, installed and upgraded as one transaction, and registered by the measured road"
kind: code
complexity: 7
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/src/Install/ClaudeMod.cs
  - src_mcp/src/Install/IInstallTarget.cs
  - src_mcp/src/Install/InstallHost.cs
  - src_mcp/src/CoaiMcp.csproj
  - src_mcp/tests/TheClaudeModTargetTests.cs
dod:
  - id: d1
    item: "red first; the built files of mods/coai-band are embedded in the binary; a first install writes them to a temporary folder beside the target, renames it into place, and writes the full path of coai-mcp into the mod config"
  - id: d2
    item: "an upgrade never renames onto the mod folder that is there (a rename over a folder that is not empty fails on Linux): the new files go to a temporary folder beside it, the old folder is moved aside under a name that the install record holds, the new folder is renamed into place, and the aside is deleted last"
  - id: d3
    item: "the install is one transaction over the folder and the registration: the old folder and the old registration stay until both updates succeeded; a failure at any step puts back the old folder and the old registration and reports the step"
  - id: d4
    item: "a run that finds the marks of a stopped run (an aside with no folder in place, or a temporary folder) first restores the aside or removes the temporary folder and then goes on; only a folder that the install record names is ever moved or deleted"
  - id: d5
    item: "the registration uses the road of s1; with the variable road the value of env.CLAUDE_CODE_PLUGIN_DIRS is appended with the delimiter of the platform and an entry that was there stays, byte for byte"
  - id: d6
    item: "a second run changes nothing; a new binary replaces the mod files and the path; a remove run takes out our entry and our folder only"
  - id: d7
    item: "a settings file that is not a JSON object, or a mods folder that is a link to another place, is refused before anything is written"
```

## stories/s3-install/tasks/t2-install-orders/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-install-orders
title: "Both install orders with agent-models in a scratch home, on Linux and with the Windows delimiter"
kind: test
complexity: 4
dependsOn:
  - t1-mod-target
parallel: false
security: false
files:
  - src_mcp/tests/TheClaudeModKeepsOtherModsTests.cs
dod:
  - id: d1
    item: "agent-models first, then coai: both are registered; coai first, then a stand-in of the agent-models install: both are registered; the test names the road of s1 it runs"
  - id: d2
    item: "the Windows case uses the Windows delimiter and a path with a space; every test uses a scratch home"
```

## stories/s3-install/tasks/t3-install-transaction/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-install-transaction
title: "The upgrade and the transaction are tested step by step: a failure and a stop at each step, then a retry"
kind: test
complexity: 5
dependsOn:
  - t1-mod-target
parallel: false
security: true
files:
  - src_mcp/tests/TheClaudeModInstallIsATransactionTests.cs
dod:
  - id: d1
    item: "an upgrade over a mod folder that holds files ends with the new files in place, no aside and no temporary folder; the test runs on Linux, where a rename over a folder that is not empty fails"
  - id: d2
    item: "a failure is put in at each step in turn (the temporary folder written, the old folder moved aside, the new folder renamed in, the registration written): after each one the old folder is in place byte for byte and the registration is as it was"
  - id: d3
    item: "a stop is put in at each step in turn (the run ends there and cleans nothing): the next run recovers and ends with the new mod installed and registered, and with no leftover folder"
  - id: d4
    item: "a retry after each failure succeeds; an aside or a temporary folder that the install record does not name is never touched"
```

## stories/s4-proof/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-proof
title: "Proof: one real WSL session shows the band, and the documents"
dependsOn:
  - s3-install
```

## stories/s4-proof/tasks/t1-real-session/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-real-session
title: "Two real sessions in tmux, one for each install order: both mods are loaded, and the phrases, one active consultation and one failure are on the band"
kind: measure
complexity: 4
dependsOn: []
parallel: false
security: false
files:
  - v2/epoch-4/e3-claude-mod/RESULTS_e3_proof.md
dod:
  - id: d1
    item: "two real sessions, each with its own scratch config folder: in the first agent-models is installed first and coai second, in the second coai first and agent-models second, each through --setup-clients by the chosen road of s1; in both sessions both mods are seen loaded, and the file has the list of loaded mods of the client and the text of the pane with both bands"
  - id: d2
    item: "only the chosen road is proven in real sessions; a road that s1 did not choose is not run this way, and the file says so"
  - id: d3
    item: "the sign-in of the sessions comes from the environment of the runner; the task never copies it from the real config folder, and it is in no file of the result"
  - id: d4
    item: "a phrase press is recorded: the text is in the prompt box and was not sent; the file says the platform (WSL) and that native Windows was not run"
```

## stories/s4-proof/tasks/t2-docs/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-docs
title: "Docs: the mod in README.md, the knowledge base and extension.md"
kind: docs
complexity: 2
dependsOn:
  - t1-real-session
parallel: false
security: false
files:
  - README.md
  - research/module_extension.md
  - research/module_server.md
  - research/module_tests.md
  - v2/architecture/extension.md
dod:
  - id: d1
    item: "README.md says what the band shows, how it is installed and how to turn it off; research/module_tests.md lists the mod tests"
  - id: d2
    item: "extension.md gets the section \"What epoch 4 E3 decided differently from section 6\": the install road that was measured and the phrase file"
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

