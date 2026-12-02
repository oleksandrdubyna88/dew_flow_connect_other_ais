# Spec — epoch 4, E3 "Claude mod: phrases, active consults, failures"

> Status: **plan only, nothing built, 2026-12-02.** No plan gate yet. The owner has not approved the plan of epoch 4.
> Scope: a new folder `mods/coai-band`, the installer of `src_mcp`, one reader mode, one small file of the extension.
> Written by the planner from `v2/`, the code at main `48ff5c60` and `dew_flow_mods` at `origin/main` `9119e1e`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget: [BUDGET.md](../BUDGET.md); architecture: [extension.md](../../architecture/extension.md) §6, §10 rows 5 and 8.
> Stories and tasks: the YAML tree under `stories/` (4 stories, 9 tasks, complexity sum 36, no task above complexity 6).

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

Each road is run with `agent-models` installed first and installed second. The result names one road. Then the skeleton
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
- Three parts: phrase buttons (a press puts the text into the prompt box and does not send it), one row for each active
  `cons` and `consask`, each open failure in red with its title cut to 120 characters.
- Every text from the JSON is shown as text. Control characters and escape sequences are removed first.
- Faults: exit 64 (a binary too old for the mode), a missing binary and a timeout each show one short line one time. The
  band stays. Every event is passed on to the next handler.
- No band in a `-p` run, and none when `COAI_BAND` is `0`.

## D. The tests of the mod

They run with the vendor test command: the three lists from a fixture, the empty object, a failure title with an escape
sequence, a phrase press, and three stand-in programs (exit 64, missing, a sleep of 10 seconds). The timer must not stack
calls.

## E. Install (`ClaudeMod`)

A new target of the Claude client, kind `mod`, after the two that exist.

1. The built files of `mods/coai-band` are embedded in the binary. The release asset stays one file.
2. The target writes them to the mods folder under the Claude config folder with a temporary folder and one rename. It
   writes the full path of `coai-mcp` into the mod config.
3. It registers the mod by the measured road. With the variable road the value is appended with the delimiter of the
   platform. An entry that was there stays, byte for byte.
4. A second run changes nothing. A new binary replaces the files and the path. A remove run takes out our entry and our
   folder only.

**The stop rule.** When story 1 finds no road that keeps both mods, s3 is not started. The mod is then installed by hand
with the lines of the README, and the lead records that the install half of the `doneWhen` line is not met.

## F. Security rules

1. The mod starts one program, `coai-mcp`, by a full path that the installer wrote. It never builds a shell line.
2. The band shows text from the notice file, which another process wrote. It is cleaned before the render.
3. The installer writes inside the Claude config folder of the host only. A mods folder that is a link to another place
   is refused.
4. The mod holds no secret and reads none. `--band-json` opens no vault.
5. Tasks that touch these rules have `security: true` (2 of 9).

## G. Growth and interruption

- `phrases.json`: one file, at most about 60 KB (30 phrases of 2000 characters). It is replaced, never appended.
- The mod folder: replaced on install, removed on a remove run.
- One child process each 5 seconds for each open Claude session, at most 3 seconds long. A tick does not start while the
  call before it runs. The timer ends with the session.

## H. Not in E3

- The mod on native Windows.
- Editing a phrase in the band.
- The mod in the marketplace `dew-flow-mods`. It is a second repository and a second release gate. It is planned only
  when story 1 shows that no local road works, and then the owner decides.
- A toast in the CLI. The band is the place for failures.

## I. Risks, and what only the owner can answer

1. **No local road keeps both mods.** See the stop rule of section E.
2. **Two bands above the prompt** (agent-models and coai) take space. Question for the owner: is a second band wanted, or
   one line only? The plan builds a short band: one line for the phrases, one line for each active row.
3. **A new Claude Code changes the mod API.** The validator and the tests run in CI with one exact version. A newer
   installed CLI is not a gate (ledger entry 1.8); a band that cannot render shows nothing.

## J. Build order, test plan, Definition of Done

Order: s1 → s2 → s3 → s4. Each code task is red first. The mod tests run with the vendor test command. The installer
tests use a scratch home. The epic is done when the `doneWhen` line of `epic.yaml` holds and the real session is recorded.

## Changes to doneWhen

| Line | Was | Now | Reason |
|---|---|---|---|
| 1 | "mod: phrases, active consults, failures; appends to CLAUDE_CODE_PLUGIN_DIRS in both install orders" | "mod: phrases, active consults, failures; installed by the road that story 1 measured (a plugin entry or CLAUDE_CODE_PLUGIN_DIRS, appended and never replaced); agent-models stays loaded in both install orders" | agent-models is installed through the marketplace `dew-flow-mods` since 2026-11-23, so the variable may not be the road that works |
