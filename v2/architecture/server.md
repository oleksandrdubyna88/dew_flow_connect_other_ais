# coai v2 — server half (architecture blueprint)

> Status: **blueprint, nothing built, 2026-11-22.** Written by an Opus architect from the code (read-only), report +
> addendum; key references re-checked by the main session. Consultants review it before the plan is written.

## 1. Component map

**Stays, simplified in place:** round core (`core/Rounds/RoundMachine.cs` Proceed :29, Revise :32, GoodEnough :45,
NotReviewed :48), `core/Findings/FindingSchema.cs`, Context/Feature, `runners/*` (Worktrees, Reviewers, Snapshots, Kimi,
Vibe, Acp), `SqliteMigrator`, RoundsDb, `RolePrompts.cs` (overrides first → "one prompt per role, variants are
overrides"), the agy hook (`AntigravityReadOnly.cs`). Team server stays and gains a hub mode.

**Delete:**

| What | Where |
|---|---|
| onExhausted policy + ladder | `StagePolicy`/`EscalationStep` SessionState.cs:9-37; `PanelConfig.OnExhausted/Autonomous` :87-130; `EscalationsUsed`, `HumanGate`, `HoldQuestions`, `RequestQuestions`; `PolicyOf` PanelSettings.cs:1092; `ContinueAnyway`, `CallHuman`, `Escalated`, `Ladder`, `GateHeld` in RoundMachine.cs |
| Held gates, call_human, cards | `RoundEngine.ApplyAnyHumanDecision`; `Escalations.cs` (move `AtomicJson`, `ScratchDirectory` out); `EscalationRetention.cs`; `SessionHolds.cs`; `AskHumanService.cs`; `AskUnderAuto.cs`; `EscalationBudget`; `LegacyHold.cs` kept only for the migration, deleted in 2.1 |
| consask modes, phase rule, consultId, free batches | `AskGateDesk.cs`, `QuestionPhaseStore.cs`, `StageRelease.cs`, `Mode`/`FreeBatches` in QuestionConsultSettings.cs |
| Cadence/risk orders | `Server/Cadence/*`, `core/Cadence/*`, `CadenceArgs` in Tools.cs |
| Operator commands | `CommandsSetting.cs`, `CommandModelsSetting.cs`, `core/Commands/*`, `shared/command-models.json`, flags PanelSettings.cs:1042-1045 |
| Prompts-per-round picker | `PromptsPerRound`, `DealPlan/CodeLenses` PanelSettings.cs:1068-1070 |
| Security lane (removed, not dormant; git keeps history) | `SecurityLane*.cs`, `CheckSecurityMode.cs`, `SecurityPromptTextReadMode.cs`, `PanelConfig.SecurityLane`, `core/Security/*`, `shared/security-lane.json`, `shared/security-prompt-text-vectors.json` |
| Conventions dependency | the mount `runners/Context/RuleFiles.cs:131-137` and conventions tiers in `StageRules.cs`. **Keep** `RuleFiles.InstructionFiles` and repo-local rule folders (the repository's own rules). coai enforces no change-control, epochs ledger or cadence |

**New:** `core/Work/` (WorkPlan model + validator), `core/Roles/` (RoleTable, ComplexityBands),
`core/Coder/CoderReportSchema.cs`, `core/Toolchain/`; `src/Server/Coder/`, `src/Server/Work/` (WorkRunner, WorkGraph,
SlotBroker, Integrator), `src/Hooks/AskHookMode.cs` + `QuestionWindowStore.cs`, `src/Hub/` (HubAgent, HubSettingsCache,
LogOutbox), `src/Install/` (InstallMode, UpdateMode), `runners/Toolchain/`; `src_server/src/Hub/` (HubEndpoints,
HubStore, HubTokens, HubSweeper); `shared/work-plan.schema.json`, `work-plan-vectors.json`, `work-method.md`,
`role-defaults.json`, `coder-report.schema.json`, `toolchains.json`, `toolchain.schema.json`, `hub-contract.json`.

## 2. MCP tool surface

| Tool | Parameters | Note |
|---|---|---|
| providers | — | + capability line per row (attachments) |
| open | repoPath, branch, callerModel? | unchanged |
| review_plan | repoPath, branch, planText? \| committedPlan? \| featureFolder?, expectedCommit? | cadence args removed |
| review_code | repoPath, branch, baseRef, planText, again? | cadence args removed |
| review_document | …, attachments? | |
| review_feature | repoPath, baseRef, lessons, planPath+epics or featureFolder, again?, callerModel?, head? | |
| resolve | repoPath, branch, decisions, document?, feature? | `humanDecision` removed |
| status | repoPath, branch, document?, feature? | |
| cons / cons_close | was `consult` / `close_consult` | kind/plan/epics removed |
| consask | was `ask_consultants` | answers only, no gate |
| roles | — | main AI, role→model, complexity bands, Haiku kinds, work method, settings revision |
| start_coder / coder_status / coder_cancel | taskFile, dod, baseSha?, model?, timeoutMinutes? / jobId, maxSeconds 0–50 | |
| start_work / work_status / work_cancel | featureFolder, epoch, only?, maxParallel? / workId, maxSeconds | |
| validate_work | repoPath, featureFolder | |

No `ask_human`. Old clients: in 2.0.x `consult`, `close_consult`, `ask_consultants` are hidden aliases (note "renamed");
`ask_human` answers `ask_in_conversation` + "removed in v2"; aliases removed in 2.1. The SDK drops undeclared arguments
without an error (Tools.cs:236 comment), so removed parameters do not break old callers. `COAI_CONSULT_*` /
`COAI_QCONSULT_*` read as fallbacks for `COAI_CONS_*` / `COAI_CONSASK_*`.

`roles` → `{mainAi:{vendor,cli,version}, roles:{orchestrator,coder,scout,important,ba:{model,vendor}},
complexityBands:[{min,max,model,vendor}], haikuKinds:[…], workMethod, settingsRevision}`; Claude defaults (opus,
sonnet, sonnet, fable, fable; bands 0-2 haiku, 3-6 sonnet, 7-8 opus, 9-10 fable) in `shared/role-defaults.json` per
main-AI vendor; codex/agy rows from measured model lists only.

**Coder delegation:** worktree `git worktree add -b coder/<jobId> <root>/coai-coder-<jobId> <baseSha>`; model = explicit
→ band by task complexity → coder role default; vendor routing (a Claude model always via `claude`); write access to the
worktree only; a detached `coai-mcp --coder-run <jobId>` owns the job (`systemd-run --user --collect`, else setsid
double-fork; Windows DETACHED_PROCESS) because a stdio server dies with its client; state + heartbeat in RoundsDb
`coder_jobs` (heartbeat > 2 min = lost). Envelope built by the server: jobId, state, baseSha, headSha, branch, exitCode,
logRef, schemaValid, filesChanged (from `git diff --name-status` only), checks, fixTurns, green, flaky. Report validated
against `coder-report.schema.json` (one repair turn). FilesystemSnapshot of the main checkout before/after: a change
there fails the job. Growth: worktree removed 24 h after terminal; merged `coder/*` deleted after 14 days, unmerged
kept and listed; ≤ 20 live coder worktrees per repo (refuse, never evict); logs ≤ 20 MB each, 30 days.

**One-shot modes** (PROJECT.md list must be updated; 64 = unknown mode only): `--ask-hook` (always exit 0),
`--roles [--format json|claude-hook]`, `--validate-work`, `--install [--dry-run] [--shared]`, `--self-update`,
`--hub-enroll`, `--hub-sync`, `--coder-run`, `--work-run`, `--migrate-v2 [--apply]`, `--validate-toolchain`; from the
extension half: `--setup-clients`, `--band-json`, `--prompts-json`, `--commands-json`, `--plan-tree`. Server:
`coai-server --hub-issue-owner-token`. Removed: `--cadence`, `--security-prompt-text`, `--check-security` (now answer 64).

## 3. Question interception (`--ask-hook`)

Installer writes a Claude PreToolUse hook, matcher `AskUserQuestion`, timeout 120 s; internal deadline = timeout − 15 s.
Window state `<dataDir>/ask-hook/<sha256(session_id)>.json` `{state, reservedUtc, windowEndsUtc}` under an exclusive
lock (exactly one call wins). Window open (now < reserved + 30 min) → print nothing (native widget reaches the person).
Else reserve and run all consask rows in parallel; each returns `{answers:[{index,labels[],why}]}`, labels exactly the
offered ones; strict majority per question (multiSelect: same set); no majority or all rows failed → print nothing
(fail-open). stdout = exactly one JSON object `hookSpecificOutput{hookEventName:"PreToolUse", permissionDecision:"allow",
updatedInput:{questions, answers:{<question text>:"A, B"}}}`. Each answer is also a notification pushed to the hub.
Spike first (does the widget skip; partial answer sets). Codex/agy: no documented equivalent → out of scope for 2.0.

## 4. Hub (Team server, `COAI_HUB_ENABLED=1`, on the ionos host)

Endpoints under `/api/hub`: `POST /enroll-tokens` (owner; single-use 24 h; returns bash + pwsh lines), `POST /enroll`
(UUID, hostname, os, osUser, distro, scope user|vm-shared, version → deviceToken), `GET /devices`,
`DELETE /devices/{id}`, `GET/PUT /devices/{id}/settings` (ETag `"r<N>"`, PUT needs If-Match: 428 missing, 412 stale),
`POST /devices/{id}/applied`, `POST /devices/{id}/health`, `POST /devices/{id}/logs` (gzip NDJSON ≤ 1 MiB, idempotent
on device+stream+seq, > 5 MB/h → 429), `GET /devices/{id}/logs?stream&limit&before` (keyset, opaque `nextBefore`),
`GET/PUT /releases/desired`, `POST /rollout`.
Auth: new branch in `Auth.AuthenticateAnyAsync` (Auth.cs:129): `coai_pat_…` (owner) and `coai_dev_…` (device), 256-bit,
stored as SHA-256; owner token printed once by `--hub-issue-owner-token`; hub routes accept only hub tokens; a device
token reaches only its own device. Store `hub.db` (SqliteMigrator): devices, settings (last 20 revisions), applied,
health (latest + 7 days), logs, enroll_tokens, releases. Retention: per device+stream 50 MB / 30 days (errors 90),
whole hub 2 GB oldest-first, device unseen 90 days → stale, logs dropped, settings kept. `HubSweeper` hourly
(SessionSweeper pattern), deletes only rows it read and judged.
Device side: `<dataDir>/hub/state.json` (installationId, token 0600, or 0660 group coai when shared),
`settings.cache.json`, `cursors.json`; one agent per data folder by flock lease, polls 60 s; `--hub-sync` from a systemd
user timer when no MCP session runs. Single writer: when hub-managed only the agent writes `settings.json`; a foreign
edit is put back + error notification. Offline: cache applied, revision not reported. Logs: new RoundsDb rows after
the cursor, the notification ledger, Serilog Error+ into `hub/outbox/errors.ndjson`.

## 5. VM shared instance

Shared data folder + shared binary, **no daemon** (N stdio processes already share one data folder safely: WAL with
busy_timeout before WAL, claim files, RepositoryLock). `/opt/coai/current/coai-mcp` (root 0755); `/var/lib/coai`
(group `coai`, 2770 setgid; binary sets umask 0007 so db/-wal/-shm stay group-writable); shared vendor homes
`/var/lib/coai/homes/{claude,codex,agy}` via HOME/CODEX_HOME/CLAUDE_CONFIG_DIR (one login for all users — owner's
choice). `--install --shared` (sudo once, from the pasted line) adds interactive users to `coai` and points each
user's MCP config at the shared binary with `COAI_DATA_DIR=/var/lib/coai`. Registers once as `scope: vm-shared`.

## 6. Install and update

`--install`: finds CLIs (`ExecutablePaths.cs`; claude, codex, agy); MCP config via vendor commands (`claude mcp add-json
--scope user`, `codex mcp add`; agy path to be measured); merges into `~/.claude/settings.json` the SessionStart →
`--roles --format claude-hook` hook (backup first, idempotent by command path); the PreToolUse AskUserQuestion →
`--ask-hook` hook only from epoch 3 E4 and only after its spike passed (§ 17.5); for codex/agy one line in their global
instructions ("call coai `roles` at task start").
Enrol line (amended by § 17.1 and § 17.3 — download, verify the hub-shown sha256, then run; key single-use, not in
history): originally `curl -fsSL https://<hub>/hub/install.sh | COAI_ENROLL=<token> sh -s -- [--shared]`:
download the release asset named in `releases/desired`, check sha256, unpack to `~/.local/share/coai/versions/<v>` (or
`/opt/coai/versions/<v>`), `--hub-enroll`, `--install`. Update: agent downloads, checks sha256, smoke `--version`,
swaps `current` (Linux `rename(2)`; Windows junction under the lease); keeps the last 2 versions. Windows is the only
manual step (unsigned package; SAC may block).

## 7. Migration (`--migrate-v2`, automatic at first 2.0 serve, lease + `migrations/v2.done`, idempotent, dry run)

Held sessions → hold cleared, `AwaitingResolve` + `AdvanceOnResolve`, note "good_enough — converted from a held gate by
v2" (the AI still resolves every finding). Dropped session members land in `Unknown`, scrubbed at save. Active
escalation cards → `withdrawn_v2`, moved to `escalations/archive/`; `qphase/` and cadence store archived (append-only
data); `shared/data-inventory.json` updated. Removed settings keys → `settings.v1-removed.json`; renamed keys
rewritten. Historical `call_human`/`escalated` verdicts stay readable; new schema step adds `coder_jobs`, `work_runs`,
`work_tasks`.

## 8. Work method and YAML contract

**Owner 2026-11-22: the method is configurable, per device, on the Main AI page** — a `workMethod` block in the device
document: `mvpEpics {min:1,max:2}`, `maxEpicsPerEpoch: 5`, `maxStoriesPerEpic`, `maxTasksPerStory`, `minConsultsPerEpoch`,
`minConsultsPerEpic`, complexity scale 0–10 and bands. The validator and the instructions read these values, never
constants; `shared/work-method.md` is the default text with placeholders. v2 itself is built this way.

`shared/work-method.md` (MVP in 1–2 epics first, then polish; ≤ 5 epics per epoch; more = new epoch) served as MCP
server instructions, an MCP prompt and `roles.workMethod`. `shared/work-plan.schema.json` (JSON Schema 2020-12) +
`work-plan-vectors.json` (both halves run them). Folders: `<feature>/feature.yaml`, `epoch-N/epoch.yaml`,
`<epic>/epic.yaml`, `stories/<story>/story.yaml`, `tasks/<task>/task.yaml`; free `*.md` allowed beside each.
Task: id, title, kind (enum incl. Haiku kinds), complexity 0–10, dependsOn[], parallel, files[], dod[{id,item}].
Parsed by YamlDotNet RepresentationModel (AOT-safe; spike under TreatWarningsAsErrors; JSON-in-YAML fallback).
Validator rules: folder name = id for epoch, epic, story and task nodes (the feature id is free, § 17.7); ≤ 5 epics per epoch; 1–2 `mvp:true` epics first; every dependsOn resolves, no cycles;
parallel siblings have no dependency path and no overlapping `files`; dod not empty. `review_plan(featureFolder)` reads
from git at the branch tip, validates first (invalid → refused, no round spent), packs in topological order (≤ 256 KiB).
`review_feature(featureFolder)` takes epics from the YAML. `start_coder` picks the model by the task's band.

## 9. Parallel work scheduler

Today `BoundedScheduler.cs` has a global cap (3), a per-provider cap (2), a shared-resource cap and a rate-limit retry
ladder (PanelSettings.cs:1013-1015) — per process, so N sessions start N×3 CLIs. v2: `src/Server/Work/`.
- Graph from the validated YAML; edges from dependsOn (an epic/story dependsOn expands to all its tasks); two tasks run
  together only if both `parallel` and proven independent; ready tasks by longest remaining path, then complexity.
- Host-wide slots (flock files in `<dataDir>/slots/`, cover all OS users on a shared VM): vendor slots (the existing
  caps, now cross-process; reviewers, coders, consask rows), heavy slots (coder CLIs, builds/tests;
  `COAI_HEAVY_SLOTS=auto` = clamp(1, 3, min(cores/4, (MemAvailable − 4 GB)/3 GB)), ceiling **2 on WSL**), memory
  admission (adapter `memoryMb` + 2 GB reserve; Linux heavy jobs under `systemd-run --user -p MemoryMax=<est×1.5>`),
  `{jobs}` = 4 alone, 2 when ≥ 2 heavy jobs run.
- Integration branch `work/<feature>/epoch-N`; task worktrees from its head on `coder/<jobId>`; a task is done when green
  AND its code gate ended proceed/good_enough/not_reviewed; Integrator merges `--no-ff`; a conflict → one rebase turn in
  the same coder session (counts against the cap). A failed task blocks only its dependants; the run ends `partial` +
  notification. Detached `--work-run <workId>`; RoundsDb `work_runs`, `work_tasks`.

## 10. Build and test by coai, coder session kept

Per task: coder turn → coai applies the formatter (commit `style: format (coai)`, no AI turn) → coai runs build, then
tests selected from changed files, recording argv/exit/duration/log → on failure a digest goes to the SAME CLI session
(claude `--resume <id>` ClaudeConsultant.cs:112; codex `exec resume <thread>` with `-c sandbox_mode=workspace-write`,
started in the worktree, never `--ephemeral` — CodexConsultant.cs:14-22; agy `--conversation <id>`) → when green, one
full test pass over affected projects → code gate. Digest `[{step,file,line,code,message}]` ≤ 40 items/16 KB from
machine output (JUnit/TRX, cargo JSON, MSBuild lines, tsc), raw stdout only as fallback. Caps: `COAI_FIX_ROUNDS=3`,
stop when the same failure fingerprints repeat twice, 45 min wall clock; a test failing once is re-run once, passing →
`flaky`, not sent to the AI. `checks: "not_configured"` is never green. The scheduler starts `review_code` itself
(scope from task.yaml + DoD) → `awaiting_resolve`; the main AI resolves; accepted findings → fix turn in the same coder
session → build/test → round with `again:true`.

## 11. Deterministic takeovers

Stack + affected-project detection (manifest walk at base SHA); build/test/lint/format via adapters; test selection;
diff stats (`DiffShaper`, `RoundSize`); YAML + toolchain validation; commit, branch names, PR creation (`gh pr create`,
body from task.yaml + envelope); CI wait (checks must EXIST then pass, deadline; conflicting PR = no CI; job cancelled
at ~15 min with zero steps = no runner → re-run once); coverage on changed lines (cobertura/lcov, optional); dependency
audit (JSON, only where installed); manifest/lockfile drift finding; secret scan on the diff
(`shared/credential-words.json`); `git merge-tree` dry run before integration; worktree/branch cleanup; changelog
commit collection (prose = a Haiku task); epic/size counters (validator).

## 12. Toolchain adapters

`core/Toolchain/IToolchainAdapter` (pure) + `runners/Toolchain/` (processes): `Detect(tree)`, `Commands(project)`
(restore, build, test, testFor(files), lint, format, formatCheck, audit, coverage; argv with `{jobs}` `{files}`),
`Parse(step, output|report)`, `SelectTests`, `MemoryMb`. Defaults are data in `shared/toolchains.json`; C# only for
parsers and selectors; argv, no shell unless the repo says so; minimal environment; no secret in argv.

| Stack | Detected by | Defaults | Machine output / test selection |
|---|---|---|---|
| C# | `*.slnx`/`*.sln`/`*.csproj` | `dotnet restore`; `dotnet build -c Debug -m:{jobs}`; `dotnet test` (MTP needs repo config); `dotnet format --verify-no-changes`; `dotnet list package --vulnerable --include-transitive` | MSBuild lines, TRX; reverse ProjectReference graph |
| Node/JS/TS | `package.json` (lockfile → npm/pnpm/yarn/bun) | `npm ci`; `npm run build --if-present`; `npx tsc --noEmit`; `npm test`; `npm run lint --if-present`; `prettier --check` if a devDependency; `npm audit --json` | jest/vitest JSON; `--findRelatedTests` / `vitest related` |
| PHP | `composer.json` | `composer install -n`; `php -l`; phpunit/pest `--log-junit`; phpstan if present; pint/php-cs-fixer check; `composer audit --format=json` | JUnit; `src/X.php` → `tests/**/XTest.php` |
| Rust | `Cargo.toml` (workspaces) | `cargo build -j{jobs} --message-format=json`; `cargo test`; `cargo clippy -- -D warnings`; `cargo fmt --check`; `cargo audit --json` if installed | cargo JSON; `-p <member>` |
| Python | `pyproject.toml`/`requirements*.txt`/`setup.cfg` (uv/poetry/coai-owned `.venv`, never system pip) | `pytest -q --junitxml`; `ruff check`; `ruff format --check`/black; mypy if configured; pip-audit if installed | JUnit; `pkg/mod.py` → `test_mod.py` |
| Java | `pom.xml`, `build.gradle(.kts)` (wrapper first) | `mvn -B -T{jobs} verify` / `./gradlew build`; `test`; spotless if configured | Surefire XML; `:module:test` / `-pl` |

Repo override `.coai/toolchain.yaml` (checked against `shared/toolchain.schema.json`; wins over detection; no file and
no detection = no checks = never green):

```yaml
version: 1
projects:
  - path: src_mcp
    adapter: dotnet
    build:
      - dotnet
      - build
      - app.slnx
      - -c
      - Debug
      - "-m:{jobs}"
    test:
      - ./src_mcp/tests/bin/Debug/net10.0/App.Tests
    memoryMb: 3000
  - path: src_vs_code
    adapter: node
skip:
  - audit
  - coverage
timeouts:
  build: 15m
  test: 30m
```

Block style only: the strict YAML subset reader (epoch-3 E1) refuses flow lists and flow maps except `[]`
(epoch-3 E2 s1, RESULTS_s1_toolchain.md). Every argv runs from the repository root with no shell; a coder job
reads this file at its BASE commit.

## 13. Studio attachments

`attachments[{path,mime,label}]` on review_document: ≤ 8 files, 20 MB each, 50 MB total; paths confined by
`DocumentReader.Canonical`; mime allow-list; staged into round scratch. `shared/runtime-capabilities.json` gains
`attachments.{image,video}` measured/unmeasured: claude (Read), agy (view_file), codex (`-i`, one measurement owed).
A provider that cannot read them is skipped with a `SkippedRole` note and shown in `providers`.

## 14. Build order (server half; epochs of ≤ 5 epics)

| Epic | Depends on | Done when |
|---|---|---|
| E1 Gate simplification + migration (MVP) | — | only proceed/good_enough/not_reviewed; deleted classes gone; tests green; `--migrate-v2` converts every fixture format exactly once |
| E2 Tool surface, renames, conventions removal, YAML contract | E1 | new tools + aliases; `validate_work`, `review_plan(featureFolder)`; no `.agents/conventions` read |
| E3 `--install` + `roles` + SessionStart hook | E2 | clean WSL box: one command → working Claude, Codex, agy MCP setup; `roles` in a new session |
| E4 Hub server mode | — (parallel with E1–E3) | endpoints + `http/` contracts, tokens, 412/428, sweeper caps; deployed on ionos |
| E5 Device agent + VM shared instance | E3, E4 | two VM users + WSL on the hub; settings round-trip with offline cache; logs flow |
| E6 Update | E5 | desired version moves every device; swap survives a kill; rollback works |
| E7 Toolchain adapters (MVP dotnet + node) + deterministic checks | E2 | golden detection/argv on fixture repos; parsers on recorded real output; override file |
| E8 Coder delegation + fix loop | E7 | session resume (claude/codex/agy); caps + no-progress stop; envelope `checks`; full pass before the gate |
| E9 Work scheduler | E8 | graph, host-wide slots, memory admission, integration branch, conflict rebase turn, clean `partial` |
| E10 `--ask-hook` (spike first) | E2 | real widget answered once; window passes to the person; fails open |
| E11 Attachments + php/rust/python/java adapters + git/PR/CI takeovers | E7 | each stack's fixture repo green end to end; CI wait follows "checks exist" |

## 15. Risks and their tests

1. A converted held session advances twice or never — fixtures of each released format migrated twice (reuse
   `HoldFromBeforeAutoFixture`): one advance, note present, no active card.
2. The hook corrupts stdout, exits 2 or overruns — real binary with FakeCli rows (hang, disagree, good): exit 0 always,
   empty stdout or one JSON object, wall time < timeout − 10 s; 10 parallel calls for one session → exactly one answered.
3. SQLite across OS users (WAL -shm permissions) — CI container, two users in group coai at umask 022, concurrent
   writers: both write, all files group-writable.
4. Two settings writers / lying cache — stale If-Match → 412; foreign edit put back + notification; hub down → cache
   applied, revision not reported.
5. Coder escapes its worktree or reports false results — FakeCli writes outside / edits the main checkout / claims
   `met:true`: filesChanged from git only, job fails on main-checkout change, bad report → `schemaValid:false`.
6. RAM overload — fake meminfo + fake heavy jobs, two scheduler processes on one data folder: never above the cap; an
   over-limit job killed by MemoryMax while others survive.
7. Wrong session resumed — FakeCli records argv/cwd: codex `exec resume <id>` from the worktree with the override,
   claude `--resume`, agy `--conversation`; no fix turn starts a new session.
8. Loop never ends — repeating failure stops after 2 turns `no_progress`; always red stops at `COAI_FIX_ROUNDS`; flaky
   re-run once, never reaches the AI.
9. Parallel tasks merge wrongly — two independent fixture tasks merge cleanly; a planted conflict → exactly one rebase turn.
10. Detection guesses wrong — six fixture repos + one monorepo: golden projects/commands; nothing detected →
    `not_configured`, never green.

**Open measurements:** partial answers in the hook; YamlDotNet under AOT; agy MCP config path; codex attachments;
codex/agy model names for role-defaults; `codex exec resume --output-schema`; MTP under default `dotnet test`;
`systemd-run --user` under this WSL distro.

## 16. Consultant review 1 (cons, codex gpt-6.2-astra, 2026-11-22) — decisions

Each point was checked in the code by the main session before it was decided.

| # | Finding | Checked | Decision |
|---|---|---|---|
| 1 | A coder branch has no approved plan: `review_code` loads the session by repo+branch (PanelService.cs:790) and refuses without `PlanProceeded` (RoundMachine.cs:230) | yes | **Accept.** E8: a task session binds to the approved plan revision of its feature (plan proceed is inherited by `coder/*` and `work/*` branches of that feature); test: two sibling tasks resolve findings independently |
| 2 | The hook gives the second question (and a tie / all-consultants-failed) to the person — "auto mode hands control to a person" | yes | **Reject.** The owner's explicit rule (item 7): first question answered by consask, later ones in 30 min go to the person. Auto mode means the GATE never waits for a person; the CLI's own questions after the first are the owner's chosen design. The `ask_human` alias reply stays. Keep: move the real-client spike before E3 installs the hook |
| 3 | A personal-token-only hub cannot boot: `Startup.Guard` throws with no Entra/Google/Local (Startup.cs:32, Program.cs:103); auth middleware is global | yes | **Accept.** Hub route group with its own authentication and startup condition (hub mode alone boots); tests: device token refused on Team routes and on another device; Team session refused on hub routes |
| 4 | The scheduler can merge two disjoint, each-green tasks whose combination fails; a conflict rebase changes the green SHA | — | **Accept.** Affected checks run on the candidate merge SHA before the integration branch advances |
| 5 | Detached worker: a green task strands at `awaiting_resolve` when the main AI disconnects; a paused worker can be marked lost while its child lives | — | **Accept.** Pending resolution persisted and listed by `work_status`; a job lease with a generation number is required before publishing a result or merging |
| 6 | Shared VM update: a user agent cannot rename in root-owned `/opt/coai`; existing db/WAL files keep old permissions | yes (design) | **Accept.** Binaries live in `/var/lib/coai/versions/<v>` with `current` there (group coai, setgid), no root needed after the first install; `--install --shared` repairs ownership/mode of existing db, -wal, -shm; test with a second UID |
| 7 | Slots are per data folder, and the RAM check races | — | **Accept.** One host-level slot directory (`/var/lib/coai/slots` or `~/.local/state/coai/slots`, not per data root); estimated bytes reserved atomically with the slot; test with two roots and no systemd user manager |
| 8 | The main-checkout snapshot cannot tell the coder's write from a person's edit (FilesystemInvariant.cs:19) | — | **Accept.** Write boundary enforced at launch (sandbox flags / cwd / read-only mounts) for the coder and its build commands; the snapshot stays as diagnostic evidence only |
| 9 | Detection at the base SHA misses a project the task adds; `git diff --name-status` without both SHAs is empty after a commit; this repo needs its MTP executable | — | **Accept.** Changes = `git diff --name-status <baseSha> <headSha>`; detect on both trees; this repository is an E7 fixture that must run a real test |
| 10 | Removing the conventions tier leaves `SubmodulePopulator` (populates every submodule, SubmodulePopulator.cs:29) and the missing-mount notice (RuleFiles.cs:360) | yes | **Accept.** E2 excludes the conventions mount from population and notices; ordinary submodules and repo-local rules stay |
| 11 | Acceptance wording: E1 must keep `revise`; YAML limits come from the device config; "2 GB" must say retained bytes vs file size (SQLite keeps freed pages) | — | **Accept.** E1 done-when names revise; validator reads configured limits (test: cap 3 with a 4-epic fixture); hub sweep measures retained bytes and db+WAL size (incremental vacuum) |
| 12 | Deleting the legacy-hold reader in 2.1 strands a direct v1 → 2.1 upgrade | — | **Accept.** The legacy reader stays until no supported upgrade path skips 2.0 |

Sound as written (consultant): the codex resume shape (CodexConsultant.cs:108, :26); the held-session migration fixture (LegacyHoldTests.cs:94).

## 17. Plan gate round 1 (review_plan, 2026-11-22) — accepted fixes

1. **Enrolment secret not left in history or environment.** The enrol key is single-use, consumed at `/enroll`, valid
   30 minutes, and the hub page shows it only once. The bash line starts with a space (`HISTCONTROL=ignorespace`) and
   passes the key on stdin to the verified script (`… | sh -s` reads it from a here-string, never `export`); the pwsh line
   reads it with `Read-Host -AsSecureString` prompt-free from the clipboard helper and removes the variable after use.
   The installer never writes the key to a log; after use it is worthless.
2. **Migration survives interruption.** `--migrate-v2` keeps a step journal `migrations/v2.journal` (one line per
   object: session id / card id / settings key, with state `planned → done`); every step is idempotent (a card already in
   `archive/` is skipped; a session already `AwaitingResolve` with the note is skipped). Test: kill and restart at each
   boundary before the completion marker; the end state equals one clean run.
3. **Bootstrap verified before it runs.** The pasted line downloads to a file and checks a SHA-256 printed on the hub
   page (trust anchor = the owner's authenticated session on the hub page, not the downloaded script), then runs it:
   `curl -fsSLo /tmp/coai-install.sh <url> && echo "<sha256>  /tmp/coai-install.sh" | sha256sum -c - && sh /tmp/coai-install.sh`
   (pwsh: `Invoke-WebRequest -OutFile`, `Get-FileHash` compare, then run). The script then verifies the release asset by
   its own pinned sha256 from `releases/desired`.
4. **No merge of an unreviewed SHA.** When a rebase or conflict resolution changes the reviewed content (tree diff of the
   reviewed SHA vs the candidate, restricted to the task's files, is not empty), the code gate runs again on the
   candidate (`again:true`) and the task advances only after its findings are resolved; checks also run on that SHA.
5. **AskUserQuestion hook only after its spike.** `--install` in epoch 1 writes the MCP config and the SessionStart
   `roles` hook only. The AskUserQuestion hook is written by the installer from epoch 3 E4, and only when the spike
   passed for the installed Claude Code version (a recorded capability); otherwise it stays off and the notification says
   why.
6. **Local outbox bounded.** `hub/outbox/` holds at most 20 MB per stream; on overflow the oldest lines are dropped and
   one `dropped: N` line is kept; delivered lines are removed after the hub acknowledges their seq; restart-safe
   (append + cursor file, fsync on rotate). Test: hub down, 30 MB of errors → outbox ≤ 20 MB + one dropped line;
   hub back → delivered, outbox empty.
7. **Folder-name rule scoped.** The rule "folder name = id" applies to epoch, epic, story and task nodes. The feature
   node's id is free (the folder is wherever the plan lives — here `v2/`, id `coai-v2`). The v2 folder is a validator
   acceptance fixture.

## 18. Plan gate round 2 (good_enough, 2026-11-22) — accepted fixes

1. **Enrolment line, final shape.** The pasted line holds no key: it downloads the script to a file, checks the
   hub-shown sha256, and runs it from the file; the script asks for the key with a hidden prompt read from `/dev/tty`
   (pwsh: `Read-Host -AsSecureString`). stdin stays free. Tested by running the exact pasted lines in bash and PowerShell.
2. **Detached work resolves itself.** A `--work-run` has its own resolver: the orchestrator-role model, started as a CLI
   turn by coai with the findings, the task scope and the rule "accept or reject each with a reason". Retry 2 times;
   a resolver that fails or times out (10 min) records the task `good_enough` with the open findings named and a
   notification. The main AI may still resolve first if connected. Test: the initiating AI disconnects before findings
   arrive; the run completes.
3. **Re-review on any unreviewed change.** The candidate SHA is compared with the reviewed SHA over the WHOLE tree, not
   the task's files; any content the code round did not see re-runs the gate (§ 17.4 widened).
4. **Conventions become optional, not removed.** coai v2 stops generating, shipping and enforcing the shared conventions
   (no snippet, no ledger/epoch/cadence enforcement). A repository that still mounts `.agents/conventions` keeps them
   read as its own instructions (the mount tier and `SubmodulePopulator` stay); epoch 1 E1 S5 changes from "remove the
   mount" to "stop shipping and enforcing". This repository keeps working with its current AGENTS.md until the
   conventions are reworked.
5. **Epoch 1 migration is local only.** It writes `<dataDir>/device-settings.json` with a local revision and the hash of
   what it migrated. Epoch 2 E2 defines and tests the first sync: create with `If-None-Match: *`; if a hub document
   exists (412), and the local document is unchanged since migration, take the hub copy; if both changed, keep both,
   apply the hub copy, save the local one as `device-settings.conflict-<utc>.json` and notify.
6. **Video review = frames.** coai accepts images only. The Studio extracts frames (it already cuts seam frames with
   ffmpeg) and sends them as attachments; epoch 4 proves "video review through extracted frames", with limits (≤ 8
   frames, png/jpg/webp) and the failure behaviour of an unreadable frame (skipped with a note).
7. **Old/new compatibility before 2.0.** Epoch 1 changes no Team-server wire field. Before the 2.0 release (epoch 1 E5):
   the `http/` contract suite runs live against the deployed Team server (0.16.x), new client ↔ old server and old
   client (extension 0.89.x) ↔ new mcp are checked; the hub (epoch 2) is a new route group that old clients never call.

## 19. External roles (owner, 2026-11-22)

"External roles" = roles relative to the main AI. Every role except the orchestrator is an MCP tool: **coder** (writes
code in its worktree — § 2 coder delegation + § 10 fix loop), **scout** (read-only research → strict JSON
`{facts:[{claim, evidence:[file:line]}], files:[]}`), **BA** (splits a plan into epochs/epics/stories/tasks; writes only
the feature folder; the result must pass `validate_work`), **important/judge** (Fable by default; review, design
decision, cornerstone spec; read-only; strict JSON verdict/findings). One tool family: `start_role(role, taskFile |
brief, repoPath, model?, timeoutMinutes?)` / `role_status(jobId, maxSeconds)` / `role_cancel(jobId)`; the role decides
the model (roles table / complexity band), the permissions and the output schema; `start_coder` is the coder case (no
separate tool). Placement in the epochs: decided with the Fable split review.

Claude role jobs run on the **key pool** (epoch 3 E2 s7, `v2/epoch-3/e2-coder-one-task/KEY_POOL_SPEC.md`): a round robin of `claude setup-token` tokens per device, passed to the child only as `CLAUDE_CODE_OAUTH_TOKEN`; a limit switches the key (3 per job), no usable key means no wait; the consultants and the Team server slots are unchanged.

## 20. Important / responsible role and vendor failover (owner, 2026-11-22)

- The **important** role always runs the strongest model, selectable per device (e.g. `fable`, codex `astra`). The router
  sends it every task with `complexity: 10` and every security task (`security: true` in task.yaml, or kind `security`:
  crypto, authN/authZ, secrets).
- **Per-role failover:** each role has an ordered model list (e.g. important: fable → codex astra). A run that stops with
  a refusal, a spend/rate limit or an error is re-run on the next model in the list; the switch is recorded in the job
  envelope (`attempts: [{model, vendor, stop, reason}]`), logged, and raised as a notification. The other vendor's own
  policy applies to it; nothing is hidden. A list that is exhausted ends the task `failed` with every attempt named.

## 21. Plans page and per-item reports (owner, 2026-11-22)

A separate Plans page lists every plan (feature folder) as a tree epoch → epic → story → task, with status open /
in progress / done and progress counts. Every item has a report: gates run (and rounds), `cons` and `consask` counts,
execution time. Data: an optional `workItem` argument (feature-folder path) on `review_*`, `cons`, `consask` and
`start_role`, recorded in RoundsDb from 2.0 (epoch 1 E3 s8); `--plan-report <feature-dir> --json` aggregates it; coai sets
the item status in the YAML deterministically. The page is epoch 4 E5 (was "Features page").

## 22. Spike results 2026-11-23 (v2/spikes/RESULTS_spikes_2026-11-23.md) — design rules

1. **AskUserQuestion hook (claude 2.1.330):** in an interactive session a PreToolUse hook returning `allow` +
   `updatedInput{questions, answers}` answers the tool: the model gets a normal result ("Your questions have been
   answered: …"), no widget seen. In `-p` mode the tool is not offered at all (the hook never fires there).
   **Rule: answer ALL questions or NONE.** A partial `answers` map leaves the other questions unanswered and the person
   is never asked them; an empty map yields "The user did not answer the questions." So when consask cannot settle
   every question (no majority on one), `--ask-hook` prints nothing and the native widget shows all of them. Open:
   `multiSelect` answer format, free-text "Other", hook failure/timeout behaviour, non-auto permission modes.
2. **systemd-run --user (WSL, systemd 259, Linger=yes):** works; a unit survives the launching shell; `--collect`
   removes the unit after exit (use `--wait` for the result). **Memory limits need `-p MemorySwapMax=0`** besides
   `MemoryMax` — without it the 4 GB WSL swap absorbs the excess and nothing is killed. The scheduler (epoch 3 E5) uses
   both. Open: survival when the whole client process tree is killed, across `wsl --terminate`.
3. **Detach facts (v2/spikes/RESULTS_detach.md, epoch-3 E1 s1):** a `systemd-run --user` unit survives a kill of the
   launcher's process group AND of the client's cgroup (own cgroup under app.slice); `setsid -f` survives a group/session
   kill but NOT a cgroup kill. Without a user manager, systemd-run fails in < 10 ms ("Failed to connect to user scope
   bus") → choose the road by trying. **A unit does not inherit the launcher's environment** (no ~/.local/bin, no nvm
   PATH) → env.json carries PATH explicitly. **With the default `OOMPolicy=stop` an oom-kill of the runner's child stops the
   whole unit** (job → lost, no result) → the launcher passes `-p OOMPolicy=continue`. A .NET child usually ends with an
   OutOfMemoryException before the kernel kill (heap capped at 75 % of the cgroup limit).

## 23. What epoch 3 E2 (coder, one task) decided differently from sections 2, 10 and 12 (2026-11-25)

Built and measured in `v2/epoch-3/e2-coder-one-task/` (`RESULTS_s1_toolchain.md`, `RESULTS_s2_check_boundary.md`, `BASELINE.md`). Where this section and §§ 2, 10 or 12 differ, this section is what was built.

**Section 2 (coder delegation and tools).**
- There is no `start_coder`, `coder_status` or `coder_cancel`: the coder is `start_role` with `role: "coder"` (§ 19), read with `role_status` and stopped with `role_cancel`. The detached runner is `coai-mcp --role-run <jobId>`, not `--coder-run`; the job files under `roles/jobs/<jobId>/` are the authority and RoundsDb `role_jobs` / `role_attempts` is a projection, not `coder_jobs`.
- The envelope (`result.json`) has `jobId`, `baseSha`, `headSha`, `branch`, `schemaValid`, `fixTurns`, `filesChanged`, `report`, `mainCheckout` and the checks half (`green`, `checksState`, `checksNote`, `format`, `checks`, `rounds`, `fixRounds`, `lastDigest`). The job's `state` and attempts are `role_status`'s; there is no `exitCode`, `logRef` or `flaky` at job level.
- A change of the main checkout does not fail the job. The OS layer holds it read-only, so a path in `mainCheckout.changes` is a person's edit; it is evidence for the reader of the branch (decision 8, § 16).
- Write access is three layers, not one: the measured claude flag set R11, the claude process inside a `systemd-run --user` unit, and the checks in their own units. It is Linux and WSL only; native Windows and macOS are refused before any process starts.

**Section 10 (build and test, fix loop).**
- The stop is the job's `timeoutMinutes` (default 30), not 45 minutes. `COAI_FIX_ROUNDS` is a whole number from 0 to 10; anything else is 3 with a note, never a refusal. Each round runs the whole base-toolchain build and test on the exact commit coai made.
- Built: the same-session `--resume` of claude, one coai commit per turn, the failure digest (at most 40 items and 16 KB), failover to the next claude model from the last coai commit, the stop words `not-green`, `not-configured`, `toolchain-refused`, `checks-changed-tree`, `coder-boundary` and `timeout`.
- Left to E4: the formatter turn (the `format` slot says `not_configured`; no `style: format (coai)` commit is made), tests selected from the changed files, the re-run of a test that failed once (`flaky`), the stop on a repeated failure fingerprint, `codex exec resume` and agy `--conversation`, and a `review_code` started by the scheduler (here the main AI calls it, and the coder branch inherits the feature's plan proceed).

**Section 12 (toolchain adapters).**
- Only the repository's `.coai/toolchain.yaml` path is built: its reader, the check runner and the digest of MSBuild lines and of the `CoaiMcp.Tests` executable. There is no detection, no `shared/toolchains.json` and no adapter code; the `adapter` key is read and checked against a list, and today it only adds the .NET switches (`DOTNET_NOLOGO` and the like) to a `dotnet` step. Left to E4: detection, default argv, parsers for the other stacks and the reverse-graph test selection.
- The file is the strict YAML subset: one argv item to a line; a flow list other than `[]` and every flow map are refused by name (`yaml-forbidden`). `build` and `test` cannot be skipped. `not_configured` (no file, or no command) and `toolchain_refused` (a file that is there and wrong, or a base commit that cannot be read) are never green.
- The file is read at the BASE commit and run in the worktree, so a coder cannot change its own checks; a change it makes is reported and does not run for that job.

## 24. What epoch 3 E3 (roles complete) decided differently from sections 2, 8, 10, 19, 20 and 23 (2026-11-27)

Planned in `v2/epoch-3/e3-roles-complete/` (`SPEC.md`, the changes in `SPEC_CHANGES.md`), built and measured with the files `v2/spikes/RESULTS_codex_coder.md`, `v2/spikes/RESULTS_agy_coder.md` and `v2/spikes/RESULTS_codex_agy_write_boundary_judgement.md`. Where this section and §§ 2, 8, 10, 19, 20 or 23 differ, this section is what was built.

**Section 2 (tool surface and coder delegation).**
- The role is called `judge`. Its model list is still `important`. `start_role` has these roles: `ba`, `coder`, `scout`, `judge` and `probe` (a diagnostic that asks no model). There is no tool of its own for the scout or the judge.
- `review_plan` takes `workItem` besides `featureFolder`. The scope of the round is the node that `workItem` names (an epoch, an epic or a story); with none it is the whole feature.
- A coder is launched on a vendor only when `shared/coder-boundary-releases.json` makes it launchable: the verdict is `ship` AND the row has the mark `launchable` (the owner's condition of 2026-11-26). claude is always launchable. codex and agy are launchable. A model that the caller names on a vendor that is not launchable is refused, naming the model and the vendor; the models of such a vendor are dropped from a route, with the reason.
- The coder envelope has four more members: `instructions {declared, argv, exitCode, bytes, sha256, ms}`, `prompt {id, sha256}`, `cli {vendor, installed, lastMeasured}` and, for a vendor that signs in with a file, `signIn` (hashes and times of the real file, never text). An attempt in `role_status` has `cliVersion` and `lastMeasuredVersion` when they are known.
- New stop word: `instructions-failed`. `coder-boundary` now also covers a bad preflight row, a failed launch check and a turn check of codex or agy.

**Section 8 (`review_plan(featureFolder)`).**
- The folder is read from git at the branch tip, validated first with the device limits (an invalid folder is refused with at most 10 errors; no reviewer, no round row, no worktree), and packed in topological order.
- The pack has a size limit of 256 KiB, a file limit of 64 KiB and a folder limit of 2000 entries. Over a limit the round is refused with the size and the three largest sections; nothing is cut.
- The pack of every scope (epoch, epic and story) has one line for each node outside the scope that a node of the scope depends on.
- What is approved is everything the reviewers read: the approval id is the SHA-256 of a line for the pack format, a line (blob id and path) for each packed file, and a line for each outside dependency. It is not the git tree id: a `RESULTS_*.md` is not in it. The pack format has a version in the id; an approval made under an older format binds no coder job.
- When HEAD is the commit of the round, every file of the pack is compared with the working tree before the round; a difference is a refusal that names the files.

**Section 10 (build and test, the fix loop, session kept).**
- The same-session fix turn is built for all three vendors: claude `--resume`, codex `exec resume <thread of turn 0>` and agy `--conversation <id of turn 0>`. It was left to E4 in § 23. The codex fix turn does not use `-c sandbox_mode=workspace-write`: the argv of codex is the same measured flag set on every turn, and the commands of the model run in the vendor's sandbox profile `coai`.
- A session that is lost on a fix turn is a `crash`: the next model starts from the last coai commit. No fix turn starts a new session by itself.
- The turn of a codex or an agy coder is checked after it ends, on the stream of the CLI and before anything is committed (codex: the item types and the rollout file; agy: the records of the guard and the signs of the mode). A wrong stream ends the job `coder-boundary`.
- New: the instruction step. A repository may declare one command in `.coai/toolchain.yaml` (`instructions`). coai runs it once before any model and puts its output (at most 64 KiB) after the prompt of turn 0 of every vendor. A step that cannot run ends the job `instructions-failed` with no model launched. A secret-shaped text in the output stops nothing; coai records the class and the line.

**Section 19 (external roles).**
- The evidence of the scout and of the judge is an object `{file, line, text}`, not a string `file:line`. coai checks it against the file and writes `verified` and `why`; a model's own `verified` is an error of the answer. A blank `text` and a path that leaves the repository are errors of the answer.
- The judge answers `verdict` (`approve`, `revise`, `reject`), `summary`, `findings` (the four severity words of the gate) and, only when the brief asks to choose, `decision`. A `brief` is required and at most 64 KiB. Both roles are read-only (Read, Glob, Grep), compare the tree around every attempt (`tree-changed` never fails over) and allow at most two repair turns in the same session.
- Resuming a codex or an agy coder session is built here, for one task. E4 keeps the hardening.

**Section 20 (the important role and the failover of vendors).**
- The judge runs only on the `important` list. A `model` that the caller names outside that list is refused before any folder, naming `COAI_ROLES_MODELS`.
- A coder route may cross vendors. When the job leaves a vendor, what that vendor's sign-in left in the job's home is deleted before the next vendor starts. A spent quota, a missing CLI or a lost sign-in skips the other models of that vendor. `cancelled`, `tree-changed`, `output-invalid` and the own stops of the coder (including `coder-boundary` and `instructions-failed`) never fail over.

**Section 23 (epoch 3 E2).**
- "Only `claude` models stay in a coder route" is gone. The table above decides.
- The write boundary of codex and agy is not the one of claude. In the unit of codex and of agy the main checkout and the coder root are HIDDEN (an empty tmpfs), not read-only. A sign-in reaches the unit only as a COPY made for the job: for codex with a placeholder in place of the refresh token, for agy with the access token only. For codex the commands of the model are held by the vendor's sandbox. For agy the agent file, the guard and the mode are the rest. The measured limits (the risks C1 to C7 of codex and A1 to A13 of agy) are in the judgement file, and the owner accepted them.
- No version of a CLI gates anything, for claude, codex and agy alike (the owner, 2026-11-26). The floor of claude is a record. What was measured is history in the key `measured` of the table. What still refuses a coder asks the CLI what it does: the verdict and the mark, a flag the help does not declare, a preflight row, a launch check, a turn check. A new version of a CLI is no reason to change a doc or the table.
- The coder runs on Linux and WSL only, as in § 23. Native Windows and macOS are still refused before any process starts.

## 25. What epoch 3 E4 decided differently from sections 10, 12 and 23 (2026-12-01)

Planned in `v2/epoch-3/e4-adapters-coder-hardening/` (`SPEC.md`), measured in its `RESULTS_s1_*.md` files, proved in `RESULTS_e4_proof.md`. Where this section and §§ 10, 12 or 23 differ, this section is what was built.

**One clock (§ 10 said 45 minutes and several timers).**
- The job has one wall clock, `timeoutMinutes`, and the default of a role is one number in one table: 30 for every role, 60 for a coder (the owner, 2026-11-25; the plan had proposed 45). There is no second timer, and a scan test holds this. A step has its own timeout (the file's `timeouts`; restore and typecheck take the build's; format 5 minutes), and a step that runs over it is a failed step.
- A fix turn that could not be checked is not begun: when less time is left than the last round of checks took, the job ends `timeout` at once and no paid turn starts.
- The other caps are in the envelope (`caps`): `COAI_FIX_ROUNDS` (3, from 0 to 10), repeats of the same failure (2, no setting), `COAI_FLAKY_RERUNS` (0 or 1, default 1), at most 200 files to a formatter and 50 to a selected run. A setting that is not usable is the default, and `caps.notes` says so.

**Console readers, not machine output (§ 10 and § 12 named JUnit, TRX, cargo JSON and `--findRelatedTests`).**
- The exit code is the verdict. A reader only shapes what goes to the coder. The readers are pure and read the CONSOLE of the tool, each tested on output recorded from the real tool: `dotnet test` (VSTest and the Microsoft Testing Platform), `dotnet restore`, MSBuild lines, `tsc`, the error block of `npm ci`, jest, vitest and node:test. A reader needs a marker line of its own tool first; no item means the raw tail of E2, so a digest is never empty. Every item has a fingerprint (the no-progress stop reads it), and every test reader also gives the run summary (the tool's own counts and the name of every failure), which the re-run reads and the digest does not.
- No TRX, JUnit or JSON report is parsed in E4. PHP, Rust, Python and Java have no adapter: a manifest of one of them is `toolchain_refused`, by name.

**Two levels of selection (§ 10 said "tests selected from changed files" and a reverse-graph selection for every stack).**
- Level one (which projects run) is information only in this version: every detected unit runs, and `toolchain.selection` says what would have been left out. A Node project is never left out, because coai reads manifests, not source files.
- Level two (which tests run first) exists only where the toolchain FILE names `testFor` and `testFiles`: a detected project has no selected run, so every test run of a detected project is a full run. A red selected run ends the round and the full command does not run; green is only ever the word of a full run.
- This repository's own file has `testFor` and `testFiles` for `src_mcp` (the owner's answer of 2026-11-27); `src_vs_code` is not a project of it.

**The rule of the re-run (§ 10 said a test failing once is re-run once, then `flaky`).**
- Only a failed FULL test step is re-run, once, and only from a complete run summary with at most 5 failed tests. It is never a restore, build or typecheck step; never a test of a file the job added or changed; never a third excused test of one job. A test is excused only when the re-run is itself clean and shows that the test ran and passed; a re-run in which no test ran excuses nothing. The re-run uses the file's `testFor` on the failed tests' files, else the whole step when the first run took at most 300 seconds, in a new unit with only a loopback device. The envelope lists it under `flaky` (`rerun: narrowed | whole`), with one `coder-test-flaky` notice.
- A narrowed re-run can excuse a test that fails only in the whole suite because of the job's change; it is listed, never hidden.

**The head's definitions run (§ 12 said the toolchain file is read at the base and wins).**
- For a coder job the state of `.coai/toolchain.yaml` at the HEAD wins, and nothing the head changes is refused (the owner, 2026-11-26): a head that adds, changes or deletes the file, replaces a test script or adds a project runs its own definitions, and the envelope reports it (`definitionsChanged`, `definitionSummary`, `toolchain.lostSteps`, `toolchain.changedTestCommands`, `headTestFiles`). A green check means the head's own definitions passed. A manifest of a stack with no adapter at the head still refuses the job.
- The detection data are `shared/toolchains.json`, compiled into the binary and never read from the repository at run time. `coai-mcp --validate-toolchain` prints the resolution of a commit as one JSON object and runs nothing.

**npm only.** pnpm, yarn and bun lock files are refused by name, as is a `package.json` with no lock file or with two (the owner, 2026-11-25). Another package manager is one more measure and one more line of data.

**`review_code` started by coai is E5's (§ 23 said E4).** It needs the scheduler, the pending resolutions and the resolver of E5. In E4 the main AI still calls `review_code` on `coder/<jobId>`, and the branch inherits the plan of the feature (E2 s5); the E4 acceptance proves that this still works for a job whose checks were detected.

**The paid proof (2026-12-01, `RESULTS_e4_proof.md`).** One real coder job on `claude/haiku` (answered by `claude-haiku-5-5`) on a scratch node repository with no toolchain file and a planted red test: the checks were detected (restore, format and test of a node project; the test run scope `full`), the job was green in 12.3 s with 0 fix turns and a format state `unchanged`, on the pool key `k-48f7cfb0c731`, for 0.002194 USD as the CLI reported it. The first run ran `sonnet` (a task of complexity 3 is routed to the sonnet band first) and is kept in the file; both runs together cost 0.029133 USD of the 0.30 USD the owner allowed. The fix loop and the format commit are shown by the suite with FakeCli, not by the paid run (the model was right at turn 0). The formatter turn, the re-run, the stop on a repeated failure and detection, which § 23 left to E4, are built here.

## 26. What epoch 3 E5 (the parallel work scheduler) decided differently from sections 2, 9 and 10 (2026-12-02)

Built and measured in `v2/epoch-3/e5-work-scheduler/` (`SPEC.md`, `RESULTS_s1_two_parallel.md`, `RESULTS_e5_proof.md`). Where this section and §§ 2, 9 or 10 differ, this section is what was built. The first nine points are the nine decisions of SPEC section 1. No older section is rewritten.

**Section 2 (tools) and section 9 (the scheduler).**
1. **A run is a role job.** There is no `--work-run` mode and there are no tables `work_runs` and `work_tasks`. A run is a job of the role `work`; its runner is `--role-run`, so the lease, the generation, the heartbeat, `lost`, the cancel, the notices and the retention of E1 are used as they are. The files of the job folder are the authority (§ 23); a database projection waits for a page that needs one (epoch 4).
2. **`start_work` takes one scope file.** The tools are `start_work(repoPath, scopeFile, maxParallel?, timeoutMinutes?)`, `work_status(workId, maxSeconds)` and `work_cancel(workId)`. `scopeFile` is the `epoch.yaml`, `epic.yaml`, `story.yaml` or `task.yaml` of the scope, not `featureFolder, epoch, only?`. `start_role` with the role `work` is refused with the name of `start_work`.
3. **Memory is decided by the reservation, not by the slot count.** `COAI_HEAVY_SLOTS` is `auto` or 1 to 3; `auto` is `clamp(1, 3, processors / 4)` and WSL has 2 at most. The memory part of the formula of § 9 is the reservation: `sum of the live reservations + estimate ≤ capacity` (the capacity is `MemAvailable − 4,096 MiB` read when the ledger had no live entry) and `estimate ≤ MemAvailable now − 2,048 MiB`. The estimate is the largest `memoryMb` of the projects the checks run (3,000 when none says one) plus 1,024 MiB for the CLI.
4. **Only heavy slots are host-level.** The vendor slots of § 9 are not built; the reviewer caps stay per process. The slot folder is one folder for the host (`COAI_SLOTS_DIR`, else `/var/lib/coai/slots` when it is there, else `$XDG_STATE_HOME/coai/slots`) with `heavy-0` to `heavy-2`, `slots.lock` and `reservations.json`, and nothing else. A slot is a file held with `flock`, so the kernel frees it when the holder dies. Two data folders on one slot folder share the slots (scenario S1). The folder is hidden from every unit of the coder family (`InaccessiblePaths=-/var/lib/coai/slots`, and the job's own folder).
5. **No unit property changes.** `MemoryMax = estimate × 1.5` is not built; the ceilings of E2 stay. `{jobs}` is 4 when the round's own entry is the only live one, else 2.
6. **No fix turn for a merge conflict, and none for an accepted gate finding.** Such a task is not merged. It blocks only the tasks that wait for it, and the run ends `partial`. The end states are `merged`, `failed`, `blocked`, `merge-conflict`, `candidate-red`, `findings-accepted`, `gate-refused`, `not-started` and `interrupted`; the run's outcome is `done`, `partial`, `cancelled`, `timeout`, `failed` (with the stop `base-red`, `integration-moved` or `stuck`) or `lost`. A start that is refused for want of room is not an end: the task is put back in line (the event `Requeued`).
7. **A check result belongs to a tree and to the inputs of its checks.** The check id is one hash of the commit's tree, the base tree the resolution of the checks read, the digest of the resolved step plan and the version of the id's format. The green record `<dataDir>/work/trees/<repository id>/<check id>.json` stands for the same id; a changed toolchain file, base tree, detection default or setting gives another id and the checks run.
8. **The first code round runs on the task's head; the round on the candidate runs only when the trees differ.** The first merge after a start costs no check step and no second round (the candidate's tree is the head's tree). The candidate numbers of a run start at 2 (1 is the base check).
9. **`COAI_ROLE_JOBS_MAX` no longer counts a coder.** A coder is admitted by a heavy slot and its reservation. The cap counts the live jobs that hold no slot: every role but `coder` and `work`. A `work` job holds no slot for its life.

**What else was built that §§ 9 and 10 did not say.**
- **The integration branch** is `work/<feature id>/<epoch id>`, made at `HEAD` of `repoPath`. Each merge commit is made in the object store of the main repository (`git merge-tree --write-tree`, `git commit-tree`, through the hardened git of `CandidateGit`: no worktree, no hook, no merge driver, no filter) with the trailers `Coai-Task` (the task node with a dot for each slash), `Coai-Job` and `Coai-Work`. What is merged is read from those trailers on the first-parent line (2,000 commits at most). The branch moves only to a candidate whose check id is green, by ONE function (`CandidateGit.AdvanceAsync`, `git update-ref --no-deref <ref> <new> <old>`, never a force, never a push), inside the fence below.
- **The claim of the branch is one for the repository**: `coai/work.lock` and `coai/work-claims/<branch id>.json` in the repository's git folder, whatever the data folder. A run that is killed holds its claim until the recovery (the next `start_work`, or `work_status`) stops its child jobs, writes `interrupted` for its open tasks, frees its slots and its claim. `work_status` of a dead run runs the recovery first.
- **The fence.** Each protected write of a run (a ref, a state file, a pending file, the claim) is one step under the `job.lock` of the run's job, with the compare of the generation; a run that lost its lease writes nothing.
- **The candidate's checks** run in the same check boundary as a coder job's, with the same properties (and the slot folder and the key folder hidden), in a worktree made at the candidate under the coder root and removed after green, red or a kill. A candidate that holds a gitlink no mount covers is refused before any unit. A repository whose submodule is not initialised in the main checkout can have no green candidate (the cure is `git submodule update --init`).
- **The run's own files** are `work/run.json`, one file for each task, `work/pending/`, `work/resolved/` and `work/logs/<n>/`, in the job folder; `result.json` holds the list and the notice `work-run-partial` holds the counts.

**Section 10 (the code gate) and the resolver.**
- **The code round is started by coai** (`TaskGate`), through the same service method as `review_code`, on `coder/<jobId>` against the job's base, with a scope text made from the task file at the base. The run opens the session of the branch first, as the tool's caller does (found by the acceptance of s6 t1: without it every task ended `gate-refused`). The old doors of `TaskGate` that take decisions by position for any round (`ResolveOnlyAsync` with four arguments, `ResolveAsync(…, next)`, `IsAwaitingResolve`) are FOR TESTS ONLY (E5-S43; a scan in `AWorkRunTests` holds that no product file names them).
- **A pending resolution is written before anything waits** (`work/pending/<task>.json`), and a resolution record (`work/resolved/<task>-<round>.json`) is written before the pending file goes. `work_status` lists both after a restart of the client.
- **The resolver** is a role job of the role `resolver`, routed as the `orchestrator` list, on the read-only launch of the judge. Its output is strict JSON (`{"decisions": [{"id", "decision", "reason"}]}`) and the output rule is the only thing that decides what is applied. The clock is pure: the first ask after `COAI_WORK_RESOLVE_GRACE_SECONDS` (60), three attempts, one clock of `COAI_WORK_RESOLVER_SECONDS` (600) from the first ask; three failed attempts or the end of the clock record the task `good_enough` with each open finding named, and write the notice `work-task-good-enough`.
- **Two decisions of the security verify of s4 (E5-S48)**, counted as fixes and not as plan changes. (1) **The notice `work-resolver-rejected-gating`**: when the resolver rejected a finding that gates (blocking or major), the person gets one notice with the findings and the reasons, written before the next round is asked for. A reject by the resolver can make the next round `proceed`, and nothing else tells the person. (2) **The resolver's rule for doubt**: the resolver sees only the id, the severity and the title of each finding, and its tools read the MAIN checkout, which does not hold the change. Its prompt says so, and says: reject a finding only when it is outside the scope of the task or wrong by its own words; in every other case accept. An accept ends the task `findings-accepted` (not merged, and seen by the person); a wrong reject would merge a defect.
- **`good_enough` merges with open findings**, also blocking ones, and the close is written as a reasoned reject with one fixed sentence, so the gate keeps it as a standing rejection: the same finding raised again in the candidate's round with the same argument is discounted (E5-S26). The record says "open".

**What E5 did not build (SPEC section K).**
- A fix turn for a merge conflict or for an accepted finding (decision 6); taking over the jobs of a dead run (the recovery stops them and a new run starts the tasks that are not merged).
- Vendor slots across processes (decision 4); `work_runs` and `work_tasks` in the database, and a page for runs (epoch 4 E4); a status that coai writes into `task.yaml` (epoch 4 E5).
- The shared slot folder `/var/lib/coai/slots`, its group and mode (epoch 2 E2: it is used when it is there; the group of a file in it is not judged, E5-S4).
- A pull request, a push and CI (epoch 5 E4).
- A real run with a paid model: FakeCli is the model in the measure (s1) and in the acceptance (s6 t1). No real model ran in E5.

**Known risks (SPEC section L, and what the proof found).** A candidate round waits up to 30 minutes for a heavy slot and there is no fairness rule: when the run's own coder jobs hold every slot, the lane can wait behind new coder starts (`stories/s6-proof/todo.md`, S6-R1). The estimate of a job is not its use (the unit ceilings of E2 kill it). A runner that is killed frees its slot while its units still run, until the keeper of E1 stops them. A merge driver that `git merge-tree` cannot be told to ignore makes the merge `merge-refused`.

## 27. What epoch 4 E1 (the AskUserQuestion hook) decided differently from sections 17.5 and 22 (2026-12-03)

Built and measured in `v2/epoch-4/e1-ask-hook/` (`SPEC.md`, `RESULTS_s1_spike.md`, `RESULTS_e1_proof.md`). Where this section and §§ 17.5 or 22 differ, this section is what was built.

1. **The spike passed.** In a real session `updatedInput.answers` skips the widget in the modes `default`, `plan`, `acceptEdits` and `auto`, and every road that is not a clean answer (empty output, exit 1, broken JSON, a timeout) shows the widget. The record `claude.askHook` in `shared/install-clients.json` says `measured`.
2. **The record is embedded in the binary** and read by `AskHookCapability`; a bad record turns the hook and the installer OFF. The Claude Code version is history and gates nothing.
3. **One install target.** `ClaudeAskHook` writes one `PreToolUse` group (matcher `AskUserQuestion`) and shares the splice code of `ClaudeHook` through `ClaudeSettingsHook`. It is planned only when the record is `measured`.
4. **The first question of a session is answered; the next ones for 30 minutes go to the person.** The reservation stays when the winner cannot answer.
5. **Proven in a real session (fourth attempt, 2026-12-05).** A codex consask row answered question 1 in about 5.7 s with no widget; question 2 got the native widget; a wrong binary path fails open; in `dontAsk` the client denies the tool itself. `bypassPermissions` was not run.

## 28. What epoch 4 E5 decided differently from section 21

Built in `v2/epoch-4/e5-features-page/` (`SPEC.md`), 2026-12-05: the Plans page. Where this section and § 21 differ, this section is what was built.

1. **The status is computed when the tree is read; coai writes no YAML.** § 21 says coai sets the status in the YAML. The main AI edits the same files in the same worktree, so a second writer would need a splice writer and a lock; the computed status is the same for the same inputs, which is all "deterministically" asks. `WorkStatusRule` is pure; the tables are in `shared/work-method.md`.
2. **The declared status is one input, not the answer.** A task is green by its latest coder job (`succeeded`) or, with no coder job, by `status: done` in its file; it is `done` only when the latest covering code gate also advanced (`proceed`, `good_enough`, `not_reviewed`) and was resolved. The latest event wins, so a later failure takes `done` away. When the declared status and the rule differ the answer holds both and a mark.
3. **One mode gives the page everything.** `--plan-tree <feature-dir> --json` holds the tree (from the loader of `validate_work`, no second parser), the status and the report of every item; `--plan-report` stays and gains the role jobs and the sizes. A parent is computed over the real events of itself and of everything below it; its wall time is the union of the intervals; it carries a `partial` flag when a number below is not known.
4. **A plan on another device is not shown.** It needs the hub, which is epoch 2; the part of doneWhen line 3 about "a remote-only plan through the hub" moved there.
5. **The page reads while it is visible.** A change of a YAML file reads the tree again after 2 s of quiet, a poll reads it every 30 s (a change that is only in the database), a hidden page does neither, and the page draws again only when the answer changed.
