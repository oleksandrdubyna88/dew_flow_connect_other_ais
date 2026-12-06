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
  program with an argument list, with a timeout of 3 seconds. The installer wrote the path into the mod option
  `pluginConfigs["coai-band"].options.coaiPath` (Claude Code reads the options of a mod only from `options`; a key one level
  above it is never read, and the next install run moves it). A name is never looked up in the current folder.
- **The one recorded exception to "no shell".** The call is `/bin/sh -c <fixed text> coai-band <seconds> <pid file> <path> --band-json`: a
  fixed script that gives the program its own session (`setsid`) and a watchdog, with the path as an argument. The end of the
  call at a session end is a second fixed script (`/bin/sh -c <fixed text> coai-band-kill <pid file>`), also with its data as
  an argument. The first line of
  the script fixes `PATH=/usr/sbin:/usr/bin:/sbin:/bin`, so `setsid` and `sleep` are looked up in system folders only, never
  in the current folder and never through an empty, relative or `.` entry of the person's PATH. The trap is set before the
  program starts.
- On a timeout, and when the session ends or the mod is unloaded, the whole process tree of the call is killed. The call
  runs in its own process group; the group gets the kill signal; the tick waits for the supervisor's exit, and the
  supervisor waits up to half a second until no member of the group is left, not even a zombie. That wait is the bound: a
  member whose new parent (init, or a subreaper of the session) has not reaped it within the half second stays a zombie of
  that parent when the call returns and the next tick may start; it runs nothing and holds nothing but its pid.
  At a session end (an unload raises one too) the call writes its supervisor's pid into a file in the mod's
  data folder, and the second script stops that supervisor, whose trap kills the group; it returns when the supervisor is gone.
  A call that has no pid file (the mod's data folder could not be worked out) cannot be stopped this way: it ends by its own
  3 second watchdog.
- Three parts: phrase buttons (a press puts the text into the prompt box and does not send it), one row for each active
  `cons` and `consask`, each open failure in red with its title cut to 120 characters.
- Every text from the JSON is shown as text. Control characters and escape sequences are removed from what is SHOWN.
- **A phrase with a control or format character (Unicode Cc or Cf: the bidirectional and invisible ones among them) or a
  Unicode tag character is left out whole** — by the server when it reads `phrases.json`, and
  again by the mod when it reads the answer. Allowed controls: tab, line feed, and a carriage return that is part of CRLF. The
  mod also applies the limits again (30 phrases, 2000 characters by code point).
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
   path of `coai-mcp` into the mod option `pluginConfigs["coai-band"].options.coaiPath`.
3. **An upgrade never renames onto the folder that is there** (a rename over a folder that is not empty fails on
   Linux). The steps: (a) the new files go to a temporary folder beside the mod folder; (b) the old folder is moved
   aside under a name that the install record holds; (c) the new folder is renamed into place; (d) the registration
   is written; (e) the aside is deleted.
4. **One transaction.** The old folder and the old registration stay until (c) and (d) both succeeded. A failure at any
   step up to and including (d) puts both back and reports the step. A failure after a good registration (saving the run as
   committed, or (e), the delete of the aside) is not undone: the new folder and the registration stay, the answer is
   "done" with the step that did not end, and the next run finishes it. A run that finds the marks of a stopped run (an aside with no folder in
   place, or a temporary folder) first restores or removes them. Only a folder that the install record names is ever
   moved or deleted. Task s3 t3 tests a failure and a stop at each step, and a retry. The record is written BEFORE each move
   and a later run decides what to undo from what is on the disk, so a run that ends between a move and the next record
   leaves nothing behind. The settings are put back only when the file holds the bytes this run wrote at the moment they are
   compared, with the mode it has, and a settings file that was there before the run is never deleted by the undo; one that
   this run created, and that still holds only this run's bytes when the read-back fails, is removed again (the state
   before the run had no file). Residual race: a write by another program
   between that compare and the rename is overwritten (Claude Code takes no lock, so there is no shared one).
   **Only a mod folder this installer made is ever replaced or deleted:** `mods/coai-band` must hold the marker file
   `.coai-installed`. A `mods/coai-band` without it is left as it is and the target is refused with a sentence. The marker
   rule is for the mod folder only: the temporary folder and the aside are deleted by the name the install record holds
   (the shape `ClaudeMod` makes, beside the mod folder), because a stop can come before the marker is written into them.
   The mod folder itself is deleted by first renaming it to the temporary name the record holds, then deleting that: a
   delete goes in directory order, so a stop in it could take the marker first and leave a folder no later run would touch.
   Each move of an undo is preceded by a saved step ("undoing-new-folder" before the new folder goes, "undoing" before the
   aside comes back), and an undo whose step cannot be saved stops before its move. A remove run that stopped before its
   unregistration landed keeps the folder the settings still list.
5. It registers the mod by the measured road. With the variable road the value is appended with the delimiter of the
   platform. An entry that was there stays, byte for byte — the raw bytes of the value, escapes included. One exception:
   when the raw value cannot be split the way Claude reads it (our entry, or a delimiter, spelled with JSON escapes), the
   list is written from its decoded value, so every other entry keeps the text Claude reads, not its escapes. A value in the
   shell variable is replaced by the settings value (measured), so when the settings have none, the shell's entries are
   written first and ours after them. A Claude folder that is not an absolute path, or that holds the delimiter, is refused at
   plan time. The same path with files or a registration that are not current is updated by a run with no `--binary`.
6. A second run changes nothing. A new binary replaces the files and the path. A remove run takes out our entry and our
   folder only.

**The stop rule.** When story 1 finds no road that keeps both mods, s3 is not started. The mod is then installed by hand
with the lines of the README, and the install half of the `doneWhen` line is not met. A change of that line needs the
approval of the owner: ledger epoch 3 has its one allowed change (entry 3.1), so such a change is the second one and stops the plan for a whole re-review.

## F. Security rules

1. The mod starts one program, `coai-mcp`, by a full path that the installer wrote. It never builds a shell line.
2. The band shows text from the notice file, which another process wrote. It is cleaned before the render.
3. The installer writes inside the Claude config folder of the host only. A mods folder that is a link to another place
   is refused. A mod folder it did not make (no marker file) is never replaced, moved or deleted.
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
