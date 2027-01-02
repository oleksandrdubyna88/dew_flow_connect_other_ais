# ConnectOtherAIs

**Your coding agent cannot see its own assumptions. This puts the plan and the diff in front of
other vendors' models — before either reaches you.**

[![CI](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/actions/workflows/ci.yml/badge.svg)](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/actions/workflows/ci.yml)
[![VS Code Marketplace](https://img.shields.io/visual-studio-marketplace/v/remsoftdev.connect-other-ais?label=marketplace)](https://marketplace.visualstudio.com/items?itemName=remsoftdev.connect-other-ais)
[![Native AOT](https://img.shields.io/badge/server-Native%20AOT%20·%20.NET%2010-512BD4)](ARCHITECTURE.md)
[![No listening ports](https://img.shields.io/badge/transport-stdio%20·%20no%20open%20ports-2ea043)](#no-ports-nothing-listening)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

> **The value is not more review. It is review by a model that cannot see the author's reasoning —
> the only kind that catches the author's assumptions.**

![The rounds log: every round, every finding, who found it, what was accepted and what it cost](assets/rounds-log-with-findings.png)

*Every round, every finding, which vendor raised it, whether it was accepted or rejected and why —
and what it cost. That table is the product.*

## The problem

You already review your agent's work with your agent. It reads the diff it just wrote, with the
reasoning that produced it still in the context, and agrees with itself.

| Reviewing with one vendor | With ConnectOtherAIs |
|---|---|
| The model that wrote it also judges it | Other vendors read it with no memory of the reasoning that produced it |
| Formatting nits arrive as findings | Only `Blocking` and `Major` count toward the gate — [one line of code](src_mcp/core/Findings/Finding.cs) |
| Three bots raise one defect three times | Same file, lines within ±5, same remark → one finding ([`LineSlack = 5`](src_mcp/core/Gate/FindingDedup.cs)) |
| The whole repository in every prompt | The diff alone: **more** useful defects at two to three times fewer input tokens |

## What no other tool does

CodeRabbit, Greptile and Qodo review a **pull request** — after the code exists. Three things here
are different:

**1. The plan is gated before the code is written.** `review_code` is *refused* until a plan round
reached `proceed`. Skipping a stage is impossible, not discouraged:

```
open ─→ review_plan ─→ resolve ─→ (revise, repeat) ─→ PROCEED
                                                        │
   ┌────────────────────────────────────────────────────┘
   ▼
implement ─→ review_code ─→ resolve ─→ (fix, repeat) ─→ PROCEED ─→ ship
```

**2. It lives in your agent's loop, not in GitHub.** Claude Code, Cursor and Codex call it
themselves, over MCP, before a commit exists. Nothing to install into a repository, no bot on your
pull requests.

**3. It records the blind spots.** Every finding, and every accept and reject with its reason, in a
local SQLite database — grouped by category, by role and by vendor. Nobody else hands you the shape
of your own agent's blind spots.

## What the measurements say

Numbers from this repository's own campaigns, with their sample sizes, because a benchmark without
one is an advertisement:

**A second vendor is not a second opinion — it is different findings.** Fourteen judged runs, three
vendors, two cases: the overlap between vendors is **5–9 %**. Three reviewers reading the same diff
almost never name the same defect
(the "vendor overlap 2026-09-06" measurement).

| provider | findings written | distinct | found by it alone (% of distinct) | of those, worth having |
|---|---|---|---|---|
| codex | 75 | 60 | 55 (92 %) | 22 |
| gemini | 52 | 43 | 39 (91 %) | 19 |
| local | 118 | 59 | 56 (95 %) | 5 |

**The diff alone beats the whole checkout.** Useful findings, and input tokens, on one commit with
three hosted models (the "findings that are worth something" measurement):

| model | with the checkout | diff only |
|---|---|---|
| Gemini 3.7 Flash | 4 · 610k tokens | **8** · 266k |
| GPT-5.6-Luna | 6 · 515k | **10** · 300k |
| Claude Sonnet 5 | 6 · 1 952k | **7** · 579k |

*One commit, three models, 19 findings — a single commit's worth of evidence, and it is why Fast is
the default rather than the only mode.*

**A local model earns its place per stage, not per repository.** The same judged campaign: `local`
was 19 % useful on a plan and **3 %** on code — it writes more than codex and gemini together, and
two of its seventy code-stage findings were worth having.

## Reviewers you can use

![Reviewers: codex, gemini and a local model, each with its model, price and CLI path](assets/reviewers-three-vendors.png)

- **Codex CLI**, **Antigravity** (Gemini / Claude) — signed in as themselves, no API key.
- **Mistral Vibe** — Mistral's own CLI on your Mistral subscription, signed in as itself; added from
  the panel's *Add a model*, whose ⤓ runs Mistral's own installer for the side it is on. coai-mcp
  runs it on Windows only until Linux, WSL and macOS are measured, and needs coai-mcp 0.53.0.
- **Kimi Code** — Kimi's own CLI on your Kimi Code plan, signed in as itself (`kimi login`). coai-mcp runs it
  on Windows only, in a home of its own that reaches your sign-in by a link (your `~/.kimi-code` is never
  copied, edited or loaded for configuration), one review launch at a time. Added from the panel's *Add a model*,
  whose ⤓ runs Moonshot's own installer for the side it is on (on Windows it first installs Git, ripgrep and fd
  through winget when they are missing); needs coai-mcp 0.57.0.
- **A model on your own machine** — Ollama, vLLM, or **any OpenAI-compatible endpoint (DeepSeek,
  vLLM, Ollama)**. Called directly with a strict `json_schema`, not through a vendor CLI that spends
  20k tokens on a system prompt before it reads your diff.
- The model list is what *your* machine and *your* subscription actually have, asked for rather than
  shipped as a constant.

## <a id="no-ports-nothing-listening"></a>No ports, nothing listening

The server is a Native-AOT binary speaking MCP over **stdio**. State is atomic
files in a local state directory (v2 has no escalation cards: the gate never waits for a person). No daemon, no localhost port, no network listener on your machine.
(A company-wide *team server* is a separate, opt-in deployment — that one is an HTTP service behind
your own sign-in.)

## Quickstart

```bash
code --install-extension remsoftdev.connect-other-ais
```

1. **Install the server.** Command Palette → **ConnectOtherAIs: Install the MCP Server…** — it
   downloads the Native-AOT binary for your platform into the extension's own storage and copies a
   config block to your clipboard.
2. **Paste the block** into `~/.claude.json`, `.mcp.json` or `.vscode/mcp.json`:

   ```json
   {
     "mcpServers": {
       "coai": { "command": "/path/from/the/clipboard/coai-mcp", "args": [] }
     }
   }
   ```
3. **Tell your agent the gate exists.** Command Palette → **Copy the coai snippet**, paste it into
   `AGENTS.md`, and add the line `@AGENTS.md` to `CLAUDE.md` so Claude Code reads it too. That short block is
   what makes the agent call the gate on its own, and it points the agent at coai's copy of the shared conventions.
4. **Pick your reviewers** in the Settings tab — the gear in the panel's title bar — and set what happens
   when the rounds run out.

![The Settings tab: one tab for each thing you set up once, with the text size and tone beside its title](assets/the-settings-tab.png)

The sidebar keeps only what is happening now: the gates running, the consultations being had, where each
plan's consultation cadence stands, your phrases and the bug corpus.

![The sidebar: Notifications, Active gates, Active consultations, Consultation cadence, Phrases and Bugz](assets/the-sidebar.png)

![The gate: what happens when the rounds run out, and the three orders it hands back](assets/the-gate-and-its-orders.png)

Everything has a `?` beside it, and the help is a page of its own — in English, Russian, Ukrainian,
German and Spanish.

![The help page: articles by groups, a search box and the choice of the language](src_vs_code/media/help/the-help-page/index.webp)

## The band in Claude Code (v2)

The Claude Code mod `coai-band` draws a band above the prompt of every interactive Claude Code session. It shows three things,
and it shows nothing when there is nothing to show:

- **Your phrases** as buttons (the VS Code setting `coai.phrases`). A press puts the exact text into the prompt box. It does not send it.
- **The consultations that run now**: one row for each `consask`, and one for each model a `cons` is asking — a call that asks two models of one caller is two rows, each with its own model, turn and cost.
- **The failures that are open** (the last 24 hours), in red.

Every 5 seconds the mod starts `coai-mcp --band-json` by its full path, and kills the call (the whole process group) after 3 seconds. When the session ends, or the mod is unloaded, a call that still runs is
ended at once with its whole process group (a call that has no pid file, because the mod's data folder could not be worked out, ends by its own 3 second limit). A phrase with a control or format character (the zero-width, invisible and bidirectional ones among them), a Unicode tag character, or half of a surrogate pair standing alone is left out; tabs, line feeds and a carriage return followed by a line feed are allowed.
If the server is too old, missing, or too slow, the band shows one short line one time and keeps what it showed.

**Install.** `coai-mcp --setup-clients` carries the mod inside the binary. It writes the files to `<claude config dir>/mods/coai-band`
in one transaction (an upgrade moves the old folder aside, and a failed or stopped run is put right by the next run). It adds the folder to
`env.CLAUDE_CODE_PLUGIN_DIRS` of `settings.json` with the delimiter of the platform (the entries that were there stay), and writes the path of
`coai-mcp` to `pluginConfigs["coai-band"].options.coaiPath`, with `dataDir` and `dataSide` beside it when you chose a data folder of your own. A second run changes nothing. `--setup-clients --remove` takes out our entry and our folder only.
It works beside agent-models, in either install order. A value that you keep in the shell variable `CLAUDE_CODE_PLUGIN_DIRS` is replaced by the
value in `settings.json` for sessions that read this file: when `settings.json` has no value yet, the installer writes the entries of your shell value first and its own after them;
a value that `settings.json` already has is never merged with the shell value. A folder `mods/coai-band` that the installer did not make is never replaced or deleted.

Two notes for a test machine. (1) An install made at commit `afec5f77` (never released) has no `.coai-installed` marker, so a later run refuses that folder and cannot move the old top-level `coaiPath` key: delete `<claude config dir>/mods/coai-band` once by hand, then run `--setup-clients`. (2) When the `env` block of `settings.json` has no `CLAUDE_CODE_PLUGIN_DIRS`, a value that was only in the shell of the installer is written into `settings.json` and stays there, also a value that was meant for one session: check the shell before you run the install.

**Turn it off.** Set `COAI_BAND=0` in the environment of the session (no band, no timer), or run `--setup-clients --remove`. A `claude -p` run never
shows the band. Linux and WSL are the platforms that were run; native Windows was not run.

## Roles that run as jobs (v2)

Beside the review tools, `coai-mcp` can run a role on another model as a **detached job** that outlives the call, the server and your session:

- `start_role(role, repoPath, taskFile | brief)` starts it and answers at once with a `jobId`. Today: `ba` (plans an epic that has no stories into stories — a story is the last level of a plan), `coder` (does one story in its own git worktree, below), `scout` and `judge` (read-only, below), `resolver` (decides the findings of a work run, below) and `probe` (a diagnostic), and `work` (started only by `start_work`).
- `role_status(jobId, maxSeconds?)` shows the state, the attempts (which model, why one stopped) and the result; `role_cancel(jobId)` stops the job.
- If a model hits a limit, refuses or crashes, the job moves to the next model of the role's list (`COAI_ROLES_MODELS`) at once, with one log line and one notice per switch.
- For an ordinary coder task, `COAI_ROLES_MODELS` is an order of models, not an allow-list. A model the caller names goes first; with none, the model of the task's complexity band goes first, so a coder list that names only one model does not stop a run from launching the band model. A caller that must keep a coder run to one model has to refuse before `start_role`, not after. An important task (`security: true`, kind `security` or complexity 10) and every judge job are different: they run only on the `important` list, and a named model that is not on it is refused.
- `review_plan(…, featureFolder, workItem?)` reviews a COMMITTED work-plan folder: the server reads it from git at the branch tip, validates it with this device's limits (an invalid one is refused with its first 10 errors before any round), packs the scope `workItem` names (the whole feature when none) in topological order, and records an approval id over everything the reviewers read; a coder job started under it is bound only when its story is inside the scope and nothing the reviewers read has changed since. The pack is at most 256 KiB (one file at most 64 KiB, the folder at most 2000 entries). Over a limit the round is refused with the size and the largest sections; nothing is cut.
- A role job runs claude on a **pool of keys**, never on your own sign-in: add each token from `claude setup-token` with `coai-mcp --keys add --label <name>` (the token is ONE line on stdin, never an argument). Jobs take the keys in turn; after a limit the same model runs again on the next key; with no usable key a job does not wait (another vendor runs, or it fails `limit`). A device with no key yet can set `COAI_ROLE_CLAUDE_PERSON_SIGN_IN=1`. The consultants and the gate reviewers do not use the pool.
- `validate_work(repoPath, featureFolder)` (or `coai-mcp --validate-work <dir>`) checks a work-plan tree (a story is the last level; old `tasks/` folders are read and folded into their story, with a note); `coai-mcp --role-delta <jobId> --at <commit>` measures how much of a BA's story files the orchestrator changed (the plan passes below 20 %).

**The scout and the judge** (`start_role role: "scout"` or `"judge"`; no new tool) answer a question. They need `brief`, the question, and may add `taskFile`, the file it is about. Both are read-only (Read, Glob, Grep; no shell, no write tool) and answer ONE JSON object. The scout (the `scout` list of `COAI_ROLES_MODELS`) gives `facts`, each with `evidence` `{file, line, text}`, the `files` a reader needs, and what it did not find (`unknown`). The judge gives a `verdict` (`approve`, `revise`, `reject`), a `summary`, `findings` with the gate's four severity words and, when the brief asks to choose, a `decision`; it runs on the `important` list only (a `model` outside that list is refused) and writes no file. coai checks every evidence item against the file itself and says `verified` or not in the result; a blank evidence text and a path that leaves the repository are errors that go back to the model (two repair turns at most). The shapes are `shared/scout-output.schema.json` and `shared/judge-output.schema.json`.

**The coder** (`start_role role: "coder"`, `taskFile:` a `story.yaml` of a valid work plan — a story is the unit of work, and an old `task.yaml` is refused with the name of its story; there is no `start_coder` tool) works on a model of claude, codex or agy in a git worktree `coder/<jobId>`. The coder edits files; coai commits, builds and tests. The checks are the repository's own. With a `.coai/toolchain.yaml` they are what the file says (per project: `path`, `adapter`, `build` and `test` as an argv one item to a line, `memoryMb`; `restore`, `format`, `testFor` and `testFiles`; `skip`; `timeouts`). With no file, coai detects them from the manifests of the base and of the head commit (.NET with a solution or project file; Node with a `package.json` and an npm lock file) and makes these steps for each project: `restore` (`dotnet restore`, `npm ci --ignore-scripts`; the only step with the network of the host), the formatter turn, `build`, `typecheck` and `test` (each with only a loopback device, in its own `systemd-run --user` unit). The order is one rule for every case: the state of the toolchain file at the HEAD wins, and a head that adds, changes or deletes the file is not refused, it is reported (`definitionsChanged`, `definitionSummary`, `toolchain.lostSteps`, `toolchain.changedTestCommands`: a green check means the head's own definitions passed). A repository that detection refuses (a manifest of php, rust, python or java, no lock file or a pnpm, yarn or bun one, two solutions in a folder) ends `toolchain-refused`, and one with nothing to check ends `not-configured`; neither is ever green. `COAI_TOOLCHAIN_DETECT=off` turns detection off. `coai-mcp --validate-toolchain <repo> [--base <sha>] [--head <sha>]` prints what a job would run, as one JSON object, and runs nothing. After each turn coai runs the formatter on the files of the turn and commits the result as `style: format (coai)`; a file that names `testFor` runs the tests of the changed files first and the full test after a green selected run (green is only the full run's word). A red check goes back to the SAME session of the same vendor (claude `--resume`, codex `exec resume`, agy `--conversation`) as a short failure digest, at most `COAI_FIX_ROUNDS` times (default 3, from 0 to 10); two repeats of the same failure end the job `no-progress`; a failed full test run is re-run once when at most 5 tests failed and the reader named them all, and a test that then passes is listed as `flaky` and not sent to the coder (`COAI_FLAKY_RERUNS`, 0 or 1, default 1). The result names the branch, the commit, the files that changed (from git, not from the coder's word), the toolchain it used and whether the checks are green.

The coder can write its worktree and nothing else: fixed launch flags, and the CLI process and every build and test step run in a `systemd-run --user` unit. For claude the unit binds the main checkout read-only, and that layer stops writes, not reads. For codex and agy the unit HIDES the main checkout, the coder root and the folders of other jobs, and the job gets a COPY of the sign-in (codex: with a placeholder in place of the refresh token; agy: the access token only). It exists on Linux and WSL only: a coder job is refused on native Windows and on macOS before anything starts.

**What the boundary of codex and of agy is, and is not.** Which vendors can be a coder is decided by one file, `shared/coder-boundary-releases.json`: a verdict (`ship` or `refuse`), the mark `launchable`, and the history of the measures ("measured on which release, when"). Both vendors ship. **codex** was measured on `codex-cli 0.171.0` (2026-11-25 and 2026-11-26): the commands of the model run in the vendor's own sandbox, which is the one layer between a command and the sign-in copy. The codex process itself has the whole network, and the JavaScript the model writes runs outside that sandbox. **agy** was measured on `agy 1.5.18` (2026-11-26): the OS layer does not keep a command from the sign-in copy (an access token of about one hour). Only the agent file (three tools, no command tool), the guard (a hook that allows a write only inside the worktree) and the mode `accept-edits` keep a command from existing, and they rest on the behaviour of agy. The agy process has the whole network. An agy coder cannot edit `.git`, `.agents` or `.codex` of its worktree.

No version of the CLI of claude, codex or agy refuses or stops anything, and none asks for a new measure (the owner's decision of 2026-11-26): an older or a newer release runs like the measured one, and the result names the installed release beside the last measured one (`cli` in the result, `cliVersion` and `lastMeasuredVersion` in an attempt). What still refuses a coder asks the CLI what it does: the verdict, a flag that the help of the installed CLI does not declare, a preflight row (a probe with no model, in the exact launch unit), a launch check and a turn check on the stream of the CLI.

**The instruction step.** A repository can declare one command in the key `instructions` of `.coai/toolchain.yaml`. coai runs it once, before any model, and puts its output (at most 64 KiB) at the end of the prompt of every vendor under "Run by coai before your turn". A step that cannot run ends the job `instructions-failed` with no model launched. With no step, a codex or agy coder is told that nothing was run.

**The work scheduler** runs the stories of a plan by itself, with no main AI present. `start_work(repoPath, scopeFile, maxParallel?, timeoutMinutes?)` starts a **run** (a detached job of the role `work`) over the stories of the `epoch.yaml`, `epic.yaml` or `story.yaml` you name, and answers at once with a `workId`; `work_status(workId, maxSeconds?)` shows the outcome (`running`, `done`, `partial`, `cancelled`, `timeout`, `failed`, `lost`), each story's state and reason (the field is still called `tasks`), the pending resolutions and the slots held; `work_cancel(workId)` stops it. The run reads the order from the YAML files, runs two stories at the same time only when both say `parallel: true` and the host has room (**heavy slots** in one **slot folder** for the whole host: `COAI_SLOTS_DIR`, `COAI_HEAVY_SLOTS`, 2 at most on WSL, each with a memory reservation), starts a coder job for each, starts the code gate itself, and merges each green story into the **integration branch** `work/<feature id>/<epoch id>` only after the checks of the merge candidate. A story that cannot be merged blocks only the stories that wait for it, and the run ends `partial`. With no main AI to resolve the findings, the **resolver** (role `resolver`, the `orchestrator` list) does; after three failed attempts or ten minutes (`COAI_WORK_RESOLVE_GRACE_SECONDS`, `COAI_WORK_RESOLVER_SECONDS`) the story goes on as `good_enough` with a notice. A start commit whose own checks are red ends the run `base-red` before any coder starts. Tested with FakeCli as every model; no real model ran. Known limit: a merge-candidate round waits up to 30 minutes for a heavy slot, with no fairness rule.

The design is in [ARCHITECTURE.md](ARCHITECTURE.md#role-jobs-and-the-ba-v2-epoch-3), [the coder](ARCHITECTURE.md#the-coder-v2-epoch-3), [the work scheduler](ARCHITECTURE.md#the-work-scheduler-v2-epoch-3) and [the key pool](ARCHITECTURE.md#the-claude-key-pool-v2-epoch-3).

## Questions your AI asks you (v2, the ask hook)

Claude Code can ask you a question with a widget (the tool `AskUserQuestion`). `coai-mcp --setup-clients` (or `--install`) can register a hook for it. Then the **first question of a session is answered by your consultants** (the rows of `COAI_CONSASK_ROWS`) as if you gave the answer, and the AI goes on. For the **next 30 minutes of that session** the hook answers nothing, so the next question reaches **you** in the normal widget.

- **It fails open.** The hook always exits 0 and prints one JSON object or nothing. If the rows do not agree (a strict majority of the launched rows must give the same labels, for every question), all fail, give a label that was not offered, the time is over (105 s), or the input is not the measured shape, Claude Code shows its own widget. A hook that cannot start, runs too long or fails does the same: the widget is shown.
- **What the AI gets.** A normal answer of a person, made only of the labels that were offered (for several choices: the labels joined by a comma and one space, as the widget does). A model cannot put free text into it.
- **Where you see the answers.** On the notifications page: `ask-hook-answered` (the questions, the labels, the models that agreed; no toast), `ask-hook-not-settled` and `ask-hook-failed`. The consask record of the call is marked as asked by the hook.
- **The switch.** `COAI_ASK_HOOK=0` turns the hook off with no new install. It is read like every other setting.
- **The data folder.** Claude Code starts a hook without the environment of the MCP entry, so the installer writes your data folder into the handler: `args: ["--ask-hook", "--data-dir", "<folder>"]`, with `"--data-side", "<side>"` after it when the folder has a side, and `["--ask-hook"]` when no folder is chosen. It takes `COAI_DATA_DIR` and `COAI_DATA_SIDE` of its own environment (the extension puts the folder of its settings there), else those of the `coai` entry in Claude's user file, when that path is a full one. Every start of the extension brings the handler up to date, so after you move the folder, reload the window. A new MCP entry gets the same folder; an entry that exists keeps its own.
- **When the consultants could not be asked,** the notice names the one cause (consask is off, no row is on, the questions of the session are used up, the rows cannot be read, there is no git repository) and the data folder that was read. A question outside a git repository always comes to you: the consultants read the committed files of a repository.
- **The install.** The group in `hooks.PreToolUse` (matcher `AskUserQuestion`, `args: ["--ask-hook"]`, `timeout: 120`) is written only when the capability record `claude.askHook` in `shared/install-clients.json` says `measured`: the answer skips the widget, and an empty output, a timeout and a failure still show it, in every permission mode of the record (`default`, `plan`, `acceptEdits`, `auto`). A group of yours is never touched. The Claude Code version is history and gates nothing.
- Codex and agy have no hook of this kind. The window of 30 minutes is not a setting.

The design is in [ARCHITECTURE.md](ARCHITECTURE.md#the-askuserquestion-hook-v2-epoch-4) and the measures are in `v2/epoch-4/e1-ask-hook/RESULTS_s1_spike.md`.

## The Prompts and Commands page (v2, epoch 4)

One tab lists every text that coai gives to a model, so that you can read it and change it in one place. It is the **Prompts & Commands** tab of the Settings page (the gear in the title bar of the coai panel). The command "ConnectOtherAIs: Prompts and Commands" (`coai.openPromptsPage`) opens Settings on that tab, so a keybinding or the palette keep working; the panel's title bar has no separate button for it. Nothing of the tab is loaded until the first time you press it, and what you had typed in it and not yet saved is kept when the Settings page is redrawn.

- **Two tabs.** *Prompts* are the texts the server sends to reviewers, consultants and role jobs, plus your chat presets. *Commands* are what coai gives the main AI itself: the server instructions, the description of each tool, the `cons` prompt, the text of the roles hook. The Commands tab is read-only.
- **What a facet is.** The group a text belongs to: gates, review, documents, cons, consask, chat, roles or coder. The chips above the table show each group with its count; the chip *overridden* shows the prompts you changed. Chips of different groups narrow each other (a prompt must match all of them), chips of the same group add up, and the search box narrows what the chips leave. The count on a chip is what you would see if you pressed it.
- **The size columns.** *Bytes* is the size of the text that is in force now (UTF-8). *Tokens (estimate)* is the bytes divided by 4, and is marked with `~` because it is an estimate and not what any model counts. A text over 3000 bytes carries the mark *long*. The table opens sorted by size, largest first.
- **How an override is saved.** Open a row, change the text, press Save. The page writes one file, `<data directory>/prompts/<prompt id>.md`, and the server uses it from the next call. An empty text is a restore. The server stays the one that reads: after every write the page asks it again and shows what it now uses, and under an override it keeps showing the shipped text. The server reads an override file only up to 64 KiB, and its list tells the page that number (`overrideCapBytes`): a longer text is refused with its size and the limit BEFORE anything is written, so the override the server uses now stays. A file put there by hand that is larger, a link or not a regular file is not read, and the page shows why beside the prompt.
- **How it is restored.** Restore deletes that file; the shipped text is in force again. A command row, a chat preset and a prompt the server calls not editable have no Save and no Restore, and the page shows the server's reason. The chat presets keep their own setting: the button *Open the setting* opens it.

## Plans page and the status of a plan (v2, epoch 4)

The **Plans** tab of the Settings page (the command "ConnectOtherAIs: Show the plans", `coai.showPlans`, opens Settings on it) shows every plan (a folder with `feature.yaml`) of your open workspace as a tree: feature, epoch, epic, story (a story is the last level; an old plan's task folders are folded into their story). Each row has a status, the complexity and the security mark, and a row with children has its progress (done of total; a story row shows no count). While no chip is on, a row with children folds by click, Enter or Space. The two chips filter by status and by level; with a filter on, the page lists the matching rows flat, with no fold buttons, and the folds come back when the filters are off. Click a title and the report of that item opens: gates run and rounds, `cons` and `consask` counts, role jobs, the execution time in hours and minutes, the sizes in and out when they are known, the definition-of-done items and the errors of the validator. A number that nobody recorded is a dash, and a number of a parent that is not complete says `partial`. If the search for plans stopped at a limit (3 levels deep, 20 plans) the page says so, and "Open a plan by path" is always there. The command is `coai.showPlans`; the page reads nothing until it is opened.

The tab watches the plan folders and reads the plans again every 30 seconds only while it is the shown tab of a visible Settings page; on another tab, or with the page hidden, nothing is watched and no server is started.

**coai computes the status and writes no file.** The status is worked out each time the tree is read, from the story file, the coder jobs and the gate rounds in the database. The server has two readers, `coai-mcp --plan-tree <feature-dir> --json` (the tree, the status and the report of every item) and `coai-mcp --plan-report <feature-dir> --json` (the numbers). Neither writes anything; no plan of another device is shown (that needs the hub, epoch 2).

| A story is | When |
|---|---|
| `done` | it is green (its latest coder job ended `succeeded`, or, with no coder job, its file says `status: done`) and its deciding gate covers it, ended with `proceed`, `good_enough` or `not_reviewed`, and was resolved. The deciding gate is the latest code-gate round of the nearest item that has one: the story, else its epic. So while the story has a gate of its own, a later gate of its epic does not count. The gate covers the story only when it was resolved after the story's last coder job ended and after every other event of the story ended (a job, a consultation, a question, a round of another stage) |
| `in-progress`, marked "not gated" | it is green and no gate covers it yet: there is no code gate, the deciding gate was resolved before the last work on the story ended, or work on the story (a job, a consultation, a question) has started and not ended |
| `in-progress` | it is green and its deciding gate covers it but ended with a verdict that does not advance (`revise`) or is not resolved yet; or it has any round, consultation or job, or its file says `in-progress` |
| `open` | every other case |

Only what was recorded in this repository counts: a checkout of it, or a removed one whose commit is in it, and the answer says how many events it left out. Another repository with the same plan path does not change your status, with one exception: a removed checkout is placed only by its commit, so a removed checkout of another clone that holds the same commits (a second clone or a fork) counts here too. The latest one decides: a later failed job, or a later round that does not advance, takes `done` away and the row says why. A gate that ended `not_reviewed` counts, and the report says "not reviewed". An epic or epoch is `done` only when every story below it is done. When the file declares one status and the rule gives another, the answer holds both and the page shows both. The design is in [v2/architecture/server.md](v2/architecture/server.md) (section 28).

## Backing up your data folder

In **Settings > MCP** the **Backup** block chooses where a backup of your data folder goes and how often (`coai.backupDirectory`, `coai.backupSchedule`: off, daily (the default) or every 12 hours; each side of a WSL or remote window keeps its own folder). **Choose…** takes a folder on a drive other than the one holding your data; a folder that is the data folder, inside it or above it is refused, and a folder on the same disk is offered only with **Use it anyway**. It makes a backup series in `<folder>/coai-backups/<name>` and starts the first backup. A folder that already holds a series of another installation is not overwritten: **Continue this series here** takes it over, or you choose another folder. The block shows the time of the last complete backup (UTC), its files and size, a run in progress and, when the last attempt failed, the server's sentence and what to do. **Back up now** starts one; **Restore a backup…** lists the restore points, asks for an EMPTY folder and writes into it (never into your live data folder; the steps below say how to start using it). When a window starts and a backup is due, the installed server starts it in the background; an older server without backup support says so on the block. After **Change where your data lives…** moves your data, its last notice offers **Back up to the old drive**, and **Delete the old data folder** refuses while a backup is inside that folder.

## Restoring a backup of your data folder

coai backs up its data folder to a folder you choose, as the newest seven restore points (a dated folder each, with a `manifest.json` that names every file and its SHA-256). A restore never writes into a data folder in place: it makes a NEW one.

```
coai-mcp --backup-restore --list --from <backup home>
coai-mcp --backup-restore --verify-only --from <backup home> [--id <restore point>]
coai-mcp --backup-restore --from <backup home> [--id <restore point>] --to <new or empty folder>
```

The backup home is the folder that holds `coai-backup.json` (`<your backup folder>/coai-backups/<name>`). Without `--id` the newest restore point is used. The restore reads every file by a no-follow open (a link in the backup is refused), checks every hash, unpacks the database and checks it, writes into a staging folder (beside a target that is new, inside one that exists and is empty, so a folder picker, a drive root or a mount point works and the target itself is never renamed or removed) and puts the files in place only when every file passed; a failed restore leaves the target as it was and can be tried again. `keys/` and `servers/` are never in a backup and never written. Then point coai at the new folder (**Change where your data lives…**) and press **Continue this series here**. Exit codes: 0 done, 65 a wrong argument, 74 refused or failed (the sentence on stderr names the file or the folder).

From the extension (**Restore a backup…**) the restore runs as background work (`--backup-restore … --detach --status-file <file>`): it goes on if the window is closed, the Backup block and a notification show how far it is and how it ended, and a restore that was killed leaves nothing that blocks the next try into the same folder.

**By hand, without coai.** `scripts/backup/restore-by-hand.sh <backup home> <restore point> <new or empty folder>` (needs `sh`, `jq`, `gzip`, `sha256sum`; it says so first if `jq` is missing) or `scripts/backup/restore-by-hand.ps1 -BackupHome <backup home> -Id <restore point> -To <new or empty folder>` (PowerShell 7) read the chosen `manifest.json` and copy exactly the files it names, each from `<home>/<in>/data/<path>`, check every SHA-256, unpack `coai.db.gz` and put the result in place. They refuse a path or a dated-folder name the manifest rules refuse, a link anywhere on the way to a source file, a target that is a link, a destination outside their staging folder, `keys/` or `servers/` in any letter case, a folder that is not empty and the data folder in use (`COAI_DATA_DIR`, with `COAI_DATA_SIDE`, else your default folder), a folder inside it or one around it (real paths are compared, and nothing is made), and they stop a database that unpacks to more than the size its manifest declares. They make their own staging folder, so a folder that was already there is never touched, and say how far they are on stderr every thousand files or ten seconds, and every ten seconds while one big file (4 MiB or more) is being copied, hashed or unpacked. A file deleted before that backup is in no restore. The backup takes its database snapshot before it copies the session files, so a restored session file can hold a round the restored database does not: `coai-mcp --backup-restore --repair-rounds <the restored folder>` writes those rounds (the same pass the command makes; safe to run twice). The scripts run it when `coai-mcp` is on the path, and otherwise print the line. Then the same two steps: point coai at the folder and press **Continue this series here**. The steps are exactly these: read `manifest.json`; for each entry copy `<in>/data/<path>` (`<path>.gz` for the database, then gunzip it); compare the hashes; nothing else; then run the repair line above.

## Security lane

The optional **Security lane** adds reviewer/prompt pairs beside ordinary code and feature reviews.
Every prompt is a card on Settings → Security lane, paired with a reviewer by a checkbox on the card:
`redteam-general` comes first and runs on every code change while it is paired, and the conditional presets —
authorization, SQL, concurrency, auth tokens, SSRF, webhooks, files, commands, deserialization, secrets,
prompt injection and XSS — run when changed code matches their conditions. A shipped card is green, one you
changed is orange with **Restore default**, and **+ New custom prompt** adds a purple one of your own.
Prompts are versioned under `src_mcp/src/prompts/redteam-*.md`; settings select when each runs
and how much committed source it receives. Findings keep reproduction evidence and their reviewer
identity in history. Missing lane answers are recorded explicitly.

## When the rounds run out

v2 has four outcomes and no choice to make. A round ends as `proceed`, `revise`, `good_enough` or
`not_reviewed`. The gate never holds, never waits for a person and never writes a card: a round nobody
answered proceeds as `not_reviewed` (never a pass; a feature review's first round is retried first), and
spent rounds proceed as `good_enough` — the agent applies what is true, rejects the rest *with reasons*,
and proceeds — each logged and noted on the round. Your AI may still ask you a question its consultants
could not settle, but it asks in its own chat: the `ask_human` tool only points it back there. The old
policies (**ask a human**, **continue anyway**, **escalate**) and the `COAI_ON_EXHAUSTED` setting are gone;
a data folder from an older build is converted by the first v2 start (`coai-mcp --migrate-v2` shows what
it would do). A rejection needs a reason, and a reasoned rejection is discounted in later rounds unless a
reviewer re-raises it with a genuinely new argument.

## Deeper

**Want the protocol as it is enforced, the prompt-shape measurements, the local-model path and the
token accounting? → [ARCHITECTURE.md](ARCHITECTURE.md).**

- [Issues](https://github.com/oleksandrdubyna88/dew_flow_connect_other_ais/issues) — what is planned and not yet built

## License

MIT.

## Developing the extension

```sh
NODE_AUTH_TOKEN="$(gh auth token)" npm ci --prefix src_vs_code
npm test --prefix src_vs_code
```

### The UI kit package (a private-scope install from GitHub Packages)

The extension's pages are built on `@oleksandrdubyna88/vscode-webview-kit` (a devDependency at the exact version 0.2.0; the extension has no runtime dependency).
The package is on GitHub Packages, and GitHub Packages answers a reader that has no access with 401 even for a public package. `src_vs_code/.npmrc` is committed and
sends only the scope `@oleksandrdubyna88` to `https://npm.pkg.github.com`; it reads the access value from the environment variable `NODE_AUTH_TOKEN` and holds none.

An authorised developer gives the value to the ONE install command, from the GitHub CLI session of that developer, and to nothing else:

```sh
gh auth refresh --scopes read:packages   # once, if `gh auth status` does not list read:packages (or write:packages, which includes it)
NODE_AUTH_TOKEN="$(gh auth token)" npm ci --prefix src_vs_code
```

The value never goes into `.npmrc`, a shell profile (`export NODE_AUTH_TOKEN=...`) or a script, and is never printed (no `echo`, no `set -x`, no log of the command with the value expanded).
Every other `npm` command (`npm test`, `npm run lint`) works without it once the packages are installed. **Without the access** `npm ci` fails with the registry's refusal:
`npm error code E401`, `401 Unauthorized - GET https://npm.pkg.github.com/download/@oleksandrdubyna88/vscode-webview-kit/0.2.0/... - unauthenticated`. The cure is the command above
with a session that holds the read right for packages (`gh auth login`, or `gh auth refresh --scopes read:packages`). In CI each job that installs the extension has
`permissions: packages: read` and gives `NODE_AUTH_TOKEN: ${{ secrets.GITHUB_TOKEN }}` to its install step only; a job that cannot read the package is red, never skipped.
If the package refuses the repository's own job, the owner grants this repository read access in the package's "Manage Actions access".

Node 22 is used in CI. Claude Code and Codex enter through AGENTS.md; project policy is in
`.agents/PROJECT.md` and local rules in `.agents/rules`. The gate text the extension hands to other
repositories is `shared/gate-rules/`; its delivery is generated from those files before
compile/typecheck/bundle, and a missing or malformed source stops the build. Generated delivery is
ignored and never edited.
