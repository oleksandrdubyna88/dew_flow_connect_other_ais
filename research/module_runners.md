# module: runners — spawn, isolate, survive

> `src_mcp/runners/CoaiMcp.Runners` — the impure ring around [module_core.md](module_core.md):
> processes, worktrees, the scheduler. It carries data to and from the core and adds no rules.

## Purpose

Turn "run six reviewers" into something that survives a moving checkout, a killed session, a hung
CLI and a rate limit — with every failure mode named.

## Flow

```mermaid
sequenceDiagram
  participant S as server (epic 04)
  participant W as WorktreeManager
  participant C as ContextAssembler
  participant B as BoundedScheduler
  participant E as ReviewerExecutor
  participant V as vendor CLI
  S->>W: ResolveShaAsync(branch) → AddAsync(sha) [one lease per ROUND]
  S->>C: CollectAsync(base, sha)
  C->>C: merge-base(base, sha) → the COMMIT this round is a diff of
  alt no common ancestor found
    C->>C: is-shallow-repository? — a truncated clone, or genuinely unrelated
    C->>C: rev-parse the base to a commit — pinned, so three git calls read ONE snapshot
  end
  C-->>S: CollectedDiff(files, comparedAgainst, kind) — numstat, per-file diffs, exclusions
  S->>B: RunAllAsync(work[], executor)
  B->>E: per job, under global(3) + per-provider(2) semaphores
  E->>V: launch (read-only, ephemeral); timeout kills the TREE
  V-->>E: -o file (codex) / stdout envelope (gemini) / NDJSON result (antigravity)
  E-->>B: Ok | NonZeroExit | TimedOut | Unparseable | RateLimited
  B-->>S: outcomes → ReviewerSummaryFactory → "N of M answered"
  S->>W: lease.DisposeAsync() — the finally
```

## Core entities

| Type | File | Role |
|---|---|---|
| `IProcessLauncher` / `ProcessLauncher` | `Processes/ProcessLauncher.cs` | the ONE process seam; one deadline over the write, the read and the wait, and it kills the entire tree; `StdIn` carries every long or multi-line input, BOM-less UTF-8, and a child that exits before reading is not an exception; each stream is kept up to `MaxOutputChars` and says so when it is cut; a request with `InheritsEnvironment = false` starts the child from `ProcessEnvironment.Passthrough` instead of this process's whole environment, the request's own names on top either way. Its start-time read for the tracker goes through one helper (`TryStartedAt`, a seam: an `internal` second constructor `ProcessLauncher(IProcessTracker, Func<Process, DateTime>)`; the public constructor is `ProcessLauncher(IProcessTracker? = null)` and reads `Process.StartTime`): when the read throws `Win32Exception` (macOS) or `InvalidOperationException` AND the child has ended — decided by `HasEnded`, which gives the child up to 100 ms (`WaitForExit`) because one `HasExited` read at the moment of exit can still say false, and counts "no process is associated" as ended — nothing is recorded (`IProcessTracker.Record` is not called), the launch goes on to collect the child's real result, and `RunAsync`'s `finally` still calls `Forget`; the Team server's reader marker (`SlotReaderTracker`) then stays `spawning` — what it holds between `Started` and `Record` anyway — until `GaugeCapture.ReadAsync` clears it at the launch's normal end. That window **fails closed**: a `spawning` marker with no live child does NOT reconcile as "nothing to kill" — `ReaderMarkerDto.Unidentified` is true for every phase but Running and `ReaderReconcile.RunAsync` answers `Blocked(ReaderIdentityMissing)`, a slot that needs a person — so a server that crashes inside it blocks the slot until a person acts; it is the same window that exists today between `MarkReaderExpected` and `Record`, not a new one. A child still ALIVE when the read fails is killed, waited for, and the exception rethrown, as before (2026-10-19, C2: an instant reviewer on macOS was reported `NotStarted`) |
| `ProcessEnvironment` | `Processes/ProcessEnvironment.cs` | the allowlist a confined launch starts from — an allowlist because what is being kept out is not a known name; compared the platform's way (`Path` is `PATH` on Windows and is not on Linux); `HOME` is on it for a measured reason, below |
| `ExecutableResolver` | `Processes/ExecutableResolver.cs` | npm Windows shims: the PATHEXT resolution `Process.Start` does not do |
| `WorktreeManager`, `WorktreeLease` | `Worktrees/WorktreeManager.cs` | one detached tree per round, `coai-wt-` prefix under OUR storage (`%LOCALAPPDATA%\coai-mcp\round-worktrees`, or `COAI_ROUND_WORKTREES` — a LOCAL path; a shorter root is also the way to more path ceiling on a git that ignores `core.longpaths`; review trees move with `COAI_REVIEW_ROOT` instead, never with this one); prune-on-open; disposal = finally; never touches a human's worktree |
| `RealPath` (`Entry`, `EntryReader`, `RealPathResult`) | `Files/RealPath.cs` | the ONE place a path is resolved through links: `realpath(3)`-like, root-down, a link's RAW text, one budget of 40 expansions, `..` after a missing name fails, a failure is a value. `DocumentReader`, `WorkspaceLookup`, `WorktreeManager.IsUnderOurRoot` (the `coai-wt-*` deletion guard: REAL path strictly under the REAL root, leaf not a link, any failure = not ours) and `WorktreePaths` all use it; `TheLinkResolverIsOneRoadTests` keeps it one (2026-11-01, `SECURITY.md`) |
| `SubmodulePopulator` | `Worktrees/SubmodulePopulator.cs` | fills the round tree's submodules from the PARENT checkout, not the remote — git populates none in a linked worktree, and in this family the project's rules ARE one; offline, pinned, never fatal, and refused when the source is reached through a reparse point |
| `TreeGit` | `Worktrees/TreeGit.cs` | how git is started in a tree coai MADE: on Windows every launch point that works in a round tree or a review tree (`WorktreeManager.Git`, `ReviewTreeRoot.GitAsync`, `SubmodulePopulator.OneAsync`) leads its argv with `-c core.longpaths=true`, so a tracked path past Windows' 259 UTF-16 units checks out, reads clean, populates in a submodule and is removed; per command, never a config write; on Linux and macOS the argv is unchanged |
| `WorktreeFailure` | `Worktrees/WorktreeFailure.cs` | what a failed round-tree `worktree add` says: reads git's own `error: unable to create file <rel>: <reason>` / `fatal: cannot create directory at '<rel>': <reason>` line and names the path, its length in UTF-16 units and git's reason, instead of only the closing `fatal: Could not reset index file` (which names the index); for `Filename too long` it adds the Windows limit of the KIND of path git could not make (`WindowsPathLimits.FileUnits` = 259 for a file, `WindowsPathLimits.FolderUnits` = 247 for a folder, read from the one shared type, Windows only) and `COAI_ROUND_WORKTREES`; a failure with no such line reads exactly as `FatalLine` always did. Round trees only — a review tree keeps its wire word `git_failed` |
| `GitModules`, `SubmoduleMount` | `Git/GitModules.cs` | `.gitmodules` as (name, path); a file inside the repository under review, so absolute/traversing paths and names that could spell another config key drop the mount |
| `DiffExclusions`, `ContextAssembler`, `CollectedDiff`, `DiffBase` | `Context/ContextAssembler.cs` | numstat → per-file diffs with `:(exclude,glob)` pathspecs; binary sizes via `cat-file -s`; every one of the three taken against the MERGE BASE, which the result names. `DiffExclusions.Excludes(path)` / `WhichExcludes` answer the same glob table for ONE path — the source resolver's question, since it has no git call to hand the pathspecs to. Each glob's matcher carries a 1000 ms match ceiling (SonarCloud S6444), and a match that hits it FAILS CLOSED — the path counts as excluded and is never served, the refusal naming that glob (`WhenMatchTimesOut`, reached by a test through the `FirstExcluding` seam) |
| `SourceResolver` | `Feature/SourceResolver.cs` | source on demand for a feature reviewer (plan §4.9, S3.1): git objects at the round's pinned head and nothing else, one read per file per round, every name check before any process, every byte through `Redaction.SafeSource`, every cap from `SourceBudget` — the section below; the per-file read deadline is a timer source on its injectable `TimeProvider` (E4 S4) |
| `CommittedFile.ReadAtAsync` | `Collecting/CommittedFile.cs` | the read without the commit check, for a caller that pinned the commit itself; `ReadAsync` is this after checking |
| `IReviewerRuntime`: `CodexRuntime`, `DeepseekRuntime`, `GeminiRuntime`, `ClaudeRuntime`, `AntigravityRuntime`, `CustomCodexRuntime` | `Reviewers/ReviewerRuntime.cs`, `ClaudeRuntime.cs`, `CustomRuntime.cs` | THE vendor adapter: `Build` (argv, pure) + `ReadAnswer` + `ReadUsage`, the last two with working defaults. Flags verified against codex 0.147.0 / gemini 0.55.1 / claude 2.1.197 / agy 1.1.22; keys ride env, never argv; DeepSeek = Codex config-shifted. **An adapter records on the invocation what it LAUNCHED** — `Model:` always, `Effort:` where it actually passed a reasoning flag (only `LocalRuntime` does) — which four of six adapters silently did not until 2026-09-12, issue #129; `EveryAdapterRecordsWhatItLaunchedTests` drives every adapter's own `Build` rather than a hand-made invocation, because the test it replaces built the value it asserted. `ReviewerSettings.Confined` ("handed everything in its prompt, may reach nothing else") makes `ClaudeRuntime` extend `--disallowedTools` to every tool that reaches past the prompt — flag re-read on claude 2.1.258; codex and antigravity take no new flag, their sandboxes are already the strongest each offers |
| `ReviewerRuntimeSelector` | same | unknown provider refuses naming the catalog |
| `ReviewerOutcome` (closed), `ReviewerExecutor`, `RateLimit`, `ReviewerLaunch` | `Reviewers/ReviewerExecutor.cs` | one launch + one repair **inside ONE deadline** (2026-09-08: the repair used to carry a whole second budget, so a reviewer could take twice its setting — measured at 668.8 s against ten minutes, reporting `ok`); SIX named outcomes incl. NotStarted; `Ok` carries the run's `Usage`, both launches counted when repaired — and a repair whose OWN launch fails carries the malformed first attempt's usage on the failure's `EarlierLaunches` (2026-09-26, the section *A failed repair still counts the malformed attempt*); `LastTurnUsage` and `TotalUsage` on the BASE are the one answer to what a turn and a conversation cost, for the ledger and the round total alike; **`Launches`** on the base (story 3.3, 2026-10-10) lists every paid launch of the last turn when it took more than one — the first and its repair or follow-up, every step of the rate-limit ladder — for the ledger's one line per launch, the sums untouched. **`LaunchAsync` is the public half**: launch → classify → the vendor's RAW answer + usage, with the parse left to the caller |
| `Usage`, `UsageParser` | `core/Findings/UsageParser.cs` | schema-less scan over any vendor envelope; MAX per key name then sum per category, so a streamed cumulative total is never summed with itself; money only when the vendor priced the run |
| `BoundedScheduler`, `ReviewerWork`, `ReviewerSummaryFactory` | `Reviewers/BoundedScheduler.cs` | global + per-provider semaphores; a rate limit climbs the ladder below; a launch is the reviewer's whole CONVERSATION (`ReviewerWork.Continue`, S3.2 — the section at the end), one terminal outcome either way |
| `IReviewerContinuation`, `TurnDecision`, `ReviewerContinuation.None`, `TurnUsage` | `Reviewers/ReviewerContinuation.cs` | the seam a stage plugs a conversation into: after each answered turn, the next turn's whole work (launch AND repair) or a stop; `None` is every stage but one |
| `TurnLoop` | `Reviewers/TurnLoop.cs` | the loop inside the held slot: the ladder per turn, each turn under its own deadline and the whole under `timeout × (1 + follow-ups)` — or under `ReviewerWork.ConversationCap` when the stage set a shorter one (the feature stage's whole-review limit for an api reviewer, `COAI_FEATURE_API_REVIEW_MINUTES`, twenty minutes by default, 2026-09-27) — every answered turn's usage on the outcome's base; its cap and its turns' elapsed read ONE injectable `TimeProvider` — the scheduler's, handed at construction (E4 S4, the section *The deadline classes read one injectable clock*) |
| `SourceTurns`, `SourceConversation` | `Feature/SourceConversation.cs` | the feature stage's continuation: serves the requests through the round's one resolver, renders the tail, stops on no request, the cap or the spent budget; immutable across turns |
| `RepairInstruction` | `Reviewers/RepairInstruction.cs` | the repair launch's closing paragraph — one text, appended to whichever prompt the launch it repairs was given |
| `VendorIdentity`, `RuntimeResolution` | `Reviewers/RuntimeResolution.cs` | the ONE answer to "what is this vendor": which runtime it drives, the adapter for it, and how it authenticates — asked by both binaries, after two incidents where a second copy of it was the one that was wrong |
| `VendorHealth`, `VendorProbe` | `Reviewers/VendorProbe.cs` | the `--version` health probe behind `providers` and the Team server's catalog; a retired runtime is answered BEFORE the probe, a local engine instead of it, and a CLI that never answers says so rather than reporting the kill's exit code; the `--version` is started BY THE ADAPTER (`IReviewerRuntime.ProbeVersionAsync`, 2026-10-13) — as it always was for every runtime but Vibe, which asks in its built environment on a home of coai's own (the section *The Vibe reviewer*) |
| `RemoteRuntime` | `Reviewers/RemoteRuntime.cs` | the adapter for a vendor whose reviews run on a **Team server**: builds `--ask-remote` against THIS binary (the `LocalRuntime` shim shape), carries no `SharedResource` because the server owns the queue, and holds the cancel-an-abandoned-job half (`Claim` / `ReadClaimAsync` / `CancelAbandonedAsync`) |
| `RemoteAsk`, `RemotePoll`, `RemoteState` | `Reviewers/RemoteAsk.cs` | the PURE half of the shim: the request body, the poll parse, every exit code and every sentence a person will see — so each failure path is tested without a server |
| `TeamServerAuth` | `Reviewers/TeamServerAuth.cs` | one canonical spelling of a server URL, the fingerprint that names its token file, and the owner-only read/write of that file. The same normalised value builds the request URLs, not just the hash |
| `RemoteProbe`, `RemoteCatalog` | `Reviewers/RemoteProbe.cs` | a remote vendor's health over `GET /api/catalog`: the server's own slot counts as the note, 401/403/426/outage told apart, a cache whose FAILURE wait is never shorter than its success wait, and a refusal that says WHICH of a row's two names was tried |
| `UsageLedger`, `UsageEntry`, `UsageKinds`, `LedgerJsonContext` | `Reviewers/UsageLedger.cs` | one JSON line per reviewer run, unindented because the reader is line-based; moved here so the server appends the same shape. Since 2026-09-09 a line also carries its **`kind`** — `review` or `chat` — because "what did the gate cost me" and "what did asking cost me" are two questions one total answers neither of. The field is trailing and defaulted, so every line already on disk stays valid and an absent kind is READ as a review, which is what all of them were. `UsageKinds` holds the two names here rather than only in the server's own `JobKind`, which this library cannot see: the dependency runs server → mcp and not back, and two vocabularies for one field is how a writer and a reader come to disagree. A test in `src_server` asserts the enum spells exactly these. **Since story 3.3 (2026-10-10) a line is one paid LAUNCH, not one turn**: `Record` writes each launch of a turn as its own line, every one carrying the turn's **`turn`** id (twelve hex characters of a GUID, minted per turn at record time) and its **`attempt`** (`first` / `repair` / `followUp` / `retry`); the failure's words are `ReviewerSummaryFactory.DescribeWhole` — the vendor's reason whole and redacted, never the summary's 160-character cut. `UsageKinds.Probe` (`probe`, local-only) is `coai-mcp --probe-api --model`'s kind. **Since story 3.4 (2026-10-11) a line also says what its launch ran with** — `cli`, `cliVersion`, `effort`/`effortFrom`, `tier`/`tierFrom` (`UsageEntry.RanWith(LaunchOptions)`, the one place the record becomes columns), and on a Team server line `job` and `slot` — see the section *Each ledger line says what its launch ran with* |
| `LaunchAttempts`, `LaunchPart`, `LaunchLines` | `Reviewers/LaunchParts.cs` | story 3.3's one rule both halves write by: the attempt vocabulary (`first`, `repair`, `followUp`, `retry`, `rotated`), one paid launch as (attempt, usage, elapsed, outcome), and `LaunchLines.Of` — one line per launch when the launches' usage adds up EXACTLY to the turn's (every count, both markers, the money to a hair), else the turn as the one line it always was; the last line takes the turn's own outcome and what is left of its seconds. `StepOf` labels a ladder step (`first`, then `retry`); `NewTurn` mints a local turn id |
| `VendorReason` | `Reviewers/VendorReason.cs` | how much of a vendor's reason the ledger and the log keep: `SafetyCap` 4 000 characters (agy's longest recorded refusal is under 300), `Capped` for `ReviewerExecutor.TailOf`'s one-line-longer-than-the-budget case, `Written` = `Redaction.SafeText` at the cap — whole, and redacted first |
| `LaunchOptions`, `OptionSources`, `SentOptions`, `OptionChoice`, `CliDefaults` | `Reviewers/LaunchOptions.cs` | story 3.4 (2026-10-11): what a launch RAN WITH, as a ledger line says it — `Cli` (the runtime), `CliVersion` (a `--version` somebody already asked, never one per launch), `Effort`/`EffortFrom`, `Tier`/`TierFrom`. `OptionSources` is the closed source vocabulary both halves write: `row`, `server`, `ignored`, `dropped`, `cli-config`, or empty. `SentOptions` is what an adapter's `Build` put on the argv (`ReviewerInvocation.Sent`; codex: the tier; claude: `--effort` and the fast-mode file as `fast`/`default`; local, api, remote: the effort); `OptionChoice.Labelled` decides a value and its source — sent, else why an asked value was not, else the CLI's own configuration, else nothing |
| `CodexConfigFile` | `Reviewers/CodexConfigFile.cs` | the one locator and reader of codex's `config.toml` under a launch's environment (`CODEX_HOME`, else `HOME`/`USERPROFILE` + `.codex`) — extracted from `NoMcpServers` (which now reads the file through it) for story 3.4's `RootValue`: a root-level `key = value` before the first table header, unsure means empty |
| `IAnsweringRuntime` | `Consultation/IAnsweringRuntime.cs` | the launch half of the consultant seam — `Vendor`, `Build`, `NeedsAnswerSchema`, `ReadAdvice` — extracted as the base of `IConsultantRuntime` for the question consultant (PLAN_question_consultant.md, S1); the conversation members stay on the derived interface and no shipped adapter changed shape |
| `LaunchConfinement`, `ConsultantLaunch.Confinement` / `.ScratchDir` | `Consultation/LaunchConfinement.cs`, `IConsultantRuntime.cs` | how a launch is confined: `AsShipped` (the default — today's argv byte for byte) or `Planned(Confinement.Planned)` — the planner's fragments, a scratch or root cwd, one shot, the minimal environment |
| `ApiConsultant`, `QuestionMaterial`, `AnsweringMemory`, `AnsweringTurn`, `IAnsweringFollowUps` | `Consultation/ApiConsultant.cs`, `AnsweringTurns.cs` | a hosted API answering a question row: composes `ApiRuntime` the way `LocalConsultant` composes `LocalRuntime`, `none` only, the key under the row's `VaultKeyName` read by the caller; its source turns serve `sourceRequests` from the pinned HEAD and hand back the same launch with a tail (A9) |
| `IWorkspaceLookup`, `LookupServed`; `AnsweringMemory.Handle` / `.Last`, `AnsweringTurn.Next.Invocation` | `Consultation/IWorkspaceLookup.cs`, `AnsweringTurns.cs` | the seam an antigravity consultant searches through (research/PLAN_agy_searches_through_coai.md): a read-only reader over granted roots, implemented in the server (`WorkspaceLookup`) because only it holds the containment and redaction code; the answering memory now carries the finished launch and its conversation, and a `Next` may hand back a READY invocation — a continuation of the same conversation — instead of asking the caller to rebuild one |
| `AntigravityConsultant` as `IAnsweringFollowUps`; `AntigravityFollowUps.LookupToolbox` / `LookupContinuation` / `LookupTurnMarker` | `Consultation/AntigravityConsultant.cs`, `AntigravityFollowUps.cs` | `With(lookup)` gives agy a reader: its `Toolbox` then teaches the `coai-lookup` block, `FollowUps` becomes 3, `AfterAsync` serves a block and continues the conversation (`AntigravityStream.Continue`), and on the cap answers with the block's prose and a note naming what was not served; a refused shell's measured follow-up gains one sentence naming the block. Without a reader every member answers as before |
| `AntigravityEnvironment` | `Reviewers/AntigravityEnvironment.cs` | the request variables of every agy launch that coai builds as a review (`AntigravityRuntime.Build`) or a consult and question row (`AntigravityConsultant`): `ANTIGRAVITY_API_KEY` when a key is set, and `SSH_CONNECTION` and `SSH_CLIENT` when coai's own environment holds them (the helper never adds `SSH_AUTH_SOCK`; a question row starts from the minimal list, so these names are what it lacked, while a review and the stuck consultant inherit coai's whole environment as before, the socket included when coai has it). agy 1.6 keeps a sign-in made in an SSH terminal in a file and reads that file only when it sees an SSH session; the confined lists dropped both names, and every agy launch waited 60 s and failed with "authentication timed out" (measured 2026-12-25 on two Linux machines; with the names, 3 to 7 s). Known limit: a coai started outside an SSH session has neither name, and agy looks in the keyring as before; start the editor or the client from the SSH session. The agy CODER unit sets its own environment and copies `antigravity-oauth-token`, which agy 1.6 no longer writes (it writes `antigravity-oauth-token-unified`): an open follow-up ([todo/PLAN_the_agy_coder_copies_the_new_sign_in_file.md](../todo/PLAN_the_agy_coder_copies_the_new_sign_in_file.md)) |
| `AntigravityReadOnly`, `HookHandler` | `Reviewers/AntigravityReadOnly.cs` | what keeps EVERY agy launch — reviewer, consult, question row — from writing inside its roots (`--mode plan` does not: research/RESULTS_agy_searches_through_coai.md §3). Two blocks, because each fails open alone (research/RESULTS_agy_write_block.md): the agent `coai-reader` whose `tools` list is `view_file` alone (`--agent coai-reader` on every argv) and a `PreToolUse` hook that allows only `view_file` and `read_file` — agy 1.5.9 offers the agent's `view_file` under that name, and a hook allowing `view_file` alone denied every read (research/RESULTS_agy_read_file.md). Both live in a folder coai owns, `<LocalApplicationData>/coai-agy/<handler hash>/.agents/` (the person's own folder, owner-only on Unix: a shared `/tmp` would let another account plant the hook script — security review) — never the operator's agy config, never a root — which is the launch's cwd; the roots are reached through `--add-dir`. `Prepare` is idempotent (fixed content per handler, rewritten when it differs, written atomically), `Home()` checks it on every launch and THROWS when it cannot be prepared, and `AntigravityConsultant.PrepareAsync` turns that into a refusal before the launch. The hook's handler is this binary in `--agy-hook` mode (`Decide`: the payload's own `toolCall.name`, never a text search; anything unreadable is denied. Since 2026-11-16 it also checks the PLACE: a reader is allowed only when its `Path`, resolved by `RealPath`, is inside a resolved granted root from `workspacePaths` and outside the coai folder `cwd`, else denied with its own reason — research/RESULTS_agy_read_file.md §6, SECURITY.md), started through a `.cmd`/`.sh` script in the folder because a quoted path broke under `cmd /c`, and named RELATIVELY (`.\coai-hook.cmd`, `sh ./coai-hook.sh`) because Claude Code sets `NoDefaultCurrentDirectoryInExePath`, agy inherits it, and a bare `coai-hook.cmd` was not found — found live, where the hook silently did nothing on Windows |
| `QuestionResolution` | `Consultation/QuestionResolution.cs` | which answering runtime a question row's vendor gets: `api` → `ApiConsultant`, the rest `ConsultantResolution.For` — `ConsultantResolution.Consulting` is NOT widened |
| `ProcessEnvironment.Minimal`, `ProcessRequest.Passthrough` | `Processes/ProcessEnvironment.cs`, `ProcessLauncher.cs` | the measured minimal list a question child starts from (S2c), chosen per request: the launcher's filter took its allowlist from the request rather than growing a second flag |
| `FeatureOutlineBuilder.BuildAtHeadAsync` | `Feature/FeatureOutlineBuilder.cs` | the outline of what EXISTS at a commit — against the repository's empty tree, no member hunks — what an api question row is shown of the code |
| `RetryLadder` | `Reviewers/RetryLadder.cs` | the waits and when to stop: four steps, jittered, bounded by the reviewer's own deadline; pure, so the jitter is a table rather than a stopwatch. `ResetOutlasts(reason, left, now)` (story 5.3c of research/PLAN_every_round_is_counted.md): a STATED reset beyond what is left of the budget — the ladder then takes no step |
| `RoundsPerPercent`, `GaugeLine`, `GaugeRatio`, `GaugeAnswer`, `GaugeReasons`, `GaugeConsumers` | `Reviewers/RoundsPerPercent.cs` | rounds per 1 % of a vendor's gauge window, computed ONCE for both halves (story 6.2, corrected by 6.2b — a plateau keeps its rounds, a barrier voids the whole span, a percentage outside [0, 100] is a missing reading, the figure is pooled Σ rounds ÷ Σ rise, of research/PLAN_every_round_is_counted.md): pure, ledger lines in, one figure per vendor × window out — or `null` with a fixed reason; a known uncounted consumer (`direct-codex-use` for the `codex` limit) hides it. The Team server answers it in `/api/usage`'s `gauges`; `coai-mcp --round-counts` answers `NotReadHere` (`local-capture-deferred`) — the section *Rounds per 1 % of a gauge window* |
| `CooldownParser` | `Reviewers/CooldownParser.cs` | the vendor's own rate-limit sentence → an instant — ONE parser for both halves since story 5.3b (moved from `src_server/src/Slots`): `Until` (always an answer; the Team server parks a slot on it, falling back to a doubling guess) and `StatedReset` (only what the vendor NAMED — a duration up to 14 days, a date, a clock time — else null; the local ledger and the ladder read this one) |
| `ClaudeCapability`, `RestrictedSupport` | `Reviewers/ClaudeCapability.cs` | what the INSTALLED claude's own `--help` says about `--restricted` — `Declared`, `NotDeclared`, `Unknown` (the help did not come back), or `Unprobed` — read through the launcher (10 s per ask, tree-killed, one retry on `Unknown`) on every launch, never cached. Carried into a pure `Build` on `ReviewerSettings.ClaudeCli` (default `Unprobed`, which the consultant's `Build` refuses); the reviewer is planned to read it too (the section *The claude consultant is confined by an allowlist*) |
| `ConsultantPreparation` (`Ready` / `Refused`) | `Consultation/IConsultantRuntime.cs` | what `IConsultantRuntime.PrepareAsync` concluded before `Build`: a launch with the confinement it will be SENT and a log note, or a classified refusal the service applies like any failure |
| `HostKind`, `HostKinds` | `Platform/HostKind.cs` | `Windows / Linux / Wsl / MacOs / Other` from `OperatingSystem` + `VendorDiagnosis.OnWsl`; the one answer to "which platform" for the limitations and the health files' `side` |
| `WindowsPathLimits` | `Platform/WindowsPathLimits.cs` | Windows' path limits without long-path support, in UTF-16 units: `FileUnits` = 259, `FolderUnits` = 247, each with its probe in its doc. The ONE place these numbers live (platform-limits §1.4, `research/PLAN_one_windows_path_limit.md`): `VibePathBudget.Windows` and `WorktreeFailure` read it, and `WindowsPathLimitsTests` pins both numbers and refuses a `259`/`247` in any other production C# code. Windows' numbers only — the caller decides the platform |
| `ConsultantLimitations`, `ConsultantLimitation`, `LimitationEvidence` | `Consultation/ConsultantLimitations.cs` | `shared/consultant-limitations.json`, embedded and read through a source-generated context; fails closed on a row without exactly one kind of evidence; `Lookup(host, runtime, capability = "")` takes a qualifier WORD (a claude overload passes `ClaudeCapability.Qualifier`) and never answers with another platform's row |
| `ReviewSnapshots`, `ReviewSnapshot`, `SnapshotSource` (`Pinned` / `Live`), `SnapshotOutcome`, `SnapshotRefresh`, `SnapshotPath`, `SnapshotRead` | `Snapshots/ReviewSnapshots.cs`, `ReviewSnapshot.cs`, `SnapshotSource.cs` | the sanitised snapshot (D6 of `todo/PLAN_vibe_and_kimi_runtimes.md`, S1, 2026-10-12): a fresh coai-owned copy of a pinned worktree or of the live tree with every project-configuration path left out, made whole-or-not inside the caller's `coai-answers-*` scratch directory; `MapBack` / `Resolve` / `Read` answer only from the manifest; `RefreshAsync` re-fills the SAME root from the live tree (a resumed Vibe session is bound to its folder); disposal deletes it and gives its bytes back — the section *The sanitised snapshot* below |
| `SnapshotOptions`, `SnapshotExclusions`, `SnapshotManifest`, `SnapshotUnavailable` | `Snapshots/SnapshotOptions.cs`, `SnapshotManifest.cs` | the ceilings (512 MB, 50 000 files, 60 s — ten-plus times this repository's 38.8 MB, 2 737 files, 5.7 s), the names left out at every depth (`.git`, `.vibe`, `.agents/skills`, `.kimi-code`, `AGENTS.md`, `agents.md` — one default set for both vendors, a parameter for more), and what a snapshot holds: copied paths, excluded paths, unavailable paths (an unpopulated submodule, an LFS pointer) and the destination's measured case rule |
| `SnapshotBudget`, `SnapshotBudget.Hold` | `Snapshots/SnapshotBudget.cs` | the aggregate cap: a process-wide count of the bytes live snapshots hold, a new one refused with both numbers past a ceiling (2 GB) or when the volume's free space would fall under a floor (5 GB); the volume reader injectable; a refresh counts the refreshed size, not old plus new |
| `SnapshotListing`, `SnapshotPlanner`, `SnapshotCopier`, `SnapshotPaths`, `DestinationCase` (internal) | `Snapshots/*.cs` | the four steps: git lists (`ls-files --stage`, descending into populated submodules; `--others --exclude-standard` for a live tree), the planner refuses everything D6 refuses before a byte moves, the copier notices a file that changed under it, and the path rules resolve a request lexically against the root and the manifest |
| `IReviewerRuntime.NeedsASanitisedSnapshot`, `IConsultantRuntime.NeedsASanitisedSnapshot` | `Reviewers/ReviewerRuntime.cs`, `Consultation/IConsultantRuntime.cs` | the capability an adapter declares to be launched in a snapshot rather than in the tree — default false; `VibeRuntime` is the first to set it (S2, 2026-10-13; the Kimi adapter is S4's); never an `if` on a vendor name |
| `IReviewerRuntime.TakeTurnAsync`, `LaunchTurn` (`Free` / `Refused` / `Holding`); `IReviewerRuntime.Disowned` | `Reviewers/ReviewerRuntime.cs`, `LaunchTurn.cs` | the ONE launch control (D8b, D17 of `todo/PLAN_vibe_and_kimi_runtimes.md`): `ReviewerExecutor.LaunchAsync` asks the adapter immediately before EVERY launch — review, retry, repair, follow-up, consultation turn, question row — with the executor's own launcher; a refusal is `NotStarted` with the adapter's sentence and nothing starts, a held turn is given back after the answer, usage and reason have been read. `Disowned`: an exit-0 run the adapter will not take as an answer (Vibe on another model than it was asked) becomes `NonZeroExit` keeping its usage. Defaults: free, nothing disowned — every other adapter launches as before |
| `ICitedPaths`, `CitedAsWritten`, `ReviewerInvocation.Citations` | `Reviewers/LaunchTurn.cs`, `ReviewerRuntime.cs` | how a reviewer's cited file becomes the repository's: `ReviewSnapshot` maps an absolute path under its root back through its manifest; `ReviewerExecutor.Cited` applies it to every finding after the parse; set by the roster, never by an adapter |
| `VibeRuntime`, `VibeLaunch`, `VibeModels`, `VibeHome`, `VibePluginStarters`, `VibeHomeManifest`, `VibeHomeTurns`, `VibeExport`, `VibeStdout` | `Vibe/*.cs` | Mistral Vibe as a reviewer (S2, 2026-10-13) — the section *The Vibe reviewer* below |

**The agy hook's own folder, local-only reads and dot rule (2026-11-18, `research/PLAN_the_agy_hook_on_windows_folds_dot_dot_as_text.md`; the `AntigravityReadOnly` row above is the state of 2026-11-16).**
- `Reviewers/HookSite.cs`: `HookSite(CoaiFolder, Read, IsLocal, FoldsDotsAsText)` is what one hook process knows by itself and never takes from
  the payload. `OfThisProcess()` never throws: its coai folder is `CoaiFolderOf(Directory.GetCurrentDirectory())`, the parent of a working
  folder named `.agents` (text only), else null; `Read` is `RealPath.Lstat`; `IsLocal` is `Junctions.IsLocal` with this OS's drive table;
  `FoldsDotsAsText` is `OperatingSystem.IsWindows()`. `AntigravityReadOnly.Decide(payload, site, log)` and `RunHook(..., site)` take it.
  The payload's `cwd` is validated and names nothing, because agy sorts `workspacePaths` and its first entry is `cwd`. A null or unresolvable
  coai folder denies every read, with one constant line to standard error.
- `Reviewers/AgyHookPlaces.cs`: the place check, moved out of `AntigravityReadOnly`. It names no file-system type. Its one
  `RealPath.Resolve` call gets `Guarded(site.Read, site.IsLocal)`, which throws an `IOException` with a constant message for a path that is
  not local before it calls the inner reader, and a resolve that is `Ok` counts only when its result is local. `HasDotSegment` is the
  Windows rule: `Path` has no segment that is exactly `.` or `..`. A `Path` that starts with two separators is denied on every OS.
- `Files/Junctions.cs`: `IsLocal(target, driveType, windows)`, the overload the hook uses; the one-argument forms pass this OS. The Unix arm is text
  only (rooted by `/`, not `//`, not under `/net/`, `/misc/`, `/Network/`).
- `Files/RealPath.cs`: a remark says its `..` rule is the Unix kernel's; Win32 folds `..` as text, so a caller that authorises a spelling for
  another program to open on Windows refuses dot segments itself. The rule is unchanged.


## The decisions a reader needs

- **Neutral shared instructions are part of the review sample.** `RuleFiles` includes
  `.agents/PROJECT.md`, nested `.agents/rules` and the common/C#/Rust/TypeScript directories
  of `.agents/conventions`. Mount research, tools and its own PROJECT/ENTRY are excluded.
  Project/local sources precede shared bodies under the existing whole-file budget and
  the mount order `Collect` is handed. A declared neutral mount without canonical rule bodies is
  reported in
  `MissingMounts`, even if a `.git` marker exists. Claude/Cursor legacy folders remain supported.
  The rule folders are enumerated once per collection; missing-mount detection reuses that
  list instead of scanning the same folders again. This collector samples review context;
  applicability belongs to the shared Node resolver.

- **The order the mount is read in is a PARAMETER, and its priority is a table rather than the
  alphabet.** `RuleOrder` (`Context/RuleOrder.cs`) is what `Collect` is given. **Nothing in it is left
  to chance any more**: `Random.Shared` left the selection path on 2026-09-15, and the code stage is
  given `ForBranch(branch)` — the tier FIXED, the rest of the mount ordered by a SHA-256 of *(branch,
  rule name)*. Two rounds of one fix therefore show identical rules, which is the defect the plan was
  opened for, while different branches order the rest of the corpus differently. **That second half
  reaches one to three rules in this repository since the operator raised the budget to 90 000 bytes
  (2026-10-16; `RuleFiles.DefaultBudgetBytes`)** — the base and the tier spend **80 023** bytes (base 17 988 + tier 62 035; 79 998 until 2026-11-05, when the E6.S1 branch merged with `main` and PROJECT.md named `--round-counts-merged` (+25; on that branch before the merge the pair was 80 049 = base 17 988 + tier 62 061, leaving 9 951); 79 944 until 2026-10-18, 79 967 until 2026-10-19, 79 986 until 2026-10-20, 80 008 until 2026-10-21, 80 024 until 2026-11-01, when the conventions pin moved to `105d53c`), which
  left **56** at the old 80 000 (the tail took nothing, so `common/test-leftovers.md` reached no
  reviewer) and leave **9 977** now (10 002 until 2026-11-05, 9 976 until 2026-11-01, 10 056 until 2026-10-18, 10 033 until 2026-10-19, when PROJECT.md named `--round-authors`, 10 014 until 2026-10-20, when it also named `--backfill-authors`, 9 992 until 2026-10-21, when it named `--host-facts`); the smallest rule outside the tier is 2 197. Over 3 000 branch
  names the tail takes one rule on 31 %, two on 61 %, three on 8 % (mean 1.77 at 9 977, measured 2026-11-05 on the merged tree; 35 / 58 / 7 % and 1.72 at 10 002; 30 / 62 / 8 % and 1.78 at 9 976), and
  `common/test-leftovers.md` (an 8 403-character core since 2026-11-01; 8 794 since 2026-11-02, pin 5863c60) is drawn on 5.1 % (153 of 3 000 at 9 977 free and 8 794 characters; 4.9 % at 10 002 with the 8 403-character core, 4.7 % at 8 794 with 10 002 free) (it was 9.8 % at 4 706 bytes) — drawn, not owed: a rule that must reach every reviewer
  belongs in the tier. **Since 2026-11-06 the budget is 93 301 characters** (the owner's decision, after consultants, consult 53578f8a: pin `37b9aa5` grew the tier by 3 301 to
  65 336, so the base and the tier spend **83 324**, which would have left 6 676 at 90 000 and put `common/test-leftovers.md` on no branch). That leaves **9 977** again, the
  figure before the pin; the tail takes one rule on 36.7 % of 3 000 branch names (1 102), two on 55.2 % (1 655), three on 8.1 % (243), mean 1.71; `common/test-leftovers.md`
  (8 794 characters) is drawn on 5.1 % (153 of 3 000; 7 of the 100 fixed names, the same seven). The figures above are the 90 000-byte history. Numbers: `research/RESULTS_rules_selection_budget.md` (last section).
  **Since 2026-12-01 (conventions pin `a7a08b5`, the shared rules cleaned up) the budget is still 93 301 but the tier is 24 486 and the base and the tier spend 42 555, leaving 50 746.** The tail now takes 7 to 19 rules on the hundred fixed names (11 on the canary branch) and `common/test-leftovers.md` (a 2 784-character core) is drawn on 42 of the 100 (1 194 of 3 000); the figures above are history. Whether the budget should fall is the owner's decision.

  **That number is the same on every platform only since 2026-09-18.** Until then `RuleFiles.Read`
  handed the collector whatever the disk held, so a CRLF checkout measured **78 855** — one character
  per line, about a kilobyte across the tier — and nothing fitted in the 1 145 bytes left. A Windows
  machine’s reviewers therefore received SEVEN tier rules where a Linux machine’s received eight, for
  the same commit. The one check that can see it is `TheRotatedTail`, and every job in `ci.yml` runs
  on `ubuntu-latest`: the Windows legs live only in the release matrix, so it ran on a tag and nowhere
  else, and the release of `mcp-v0.29.0` is where it surfaced. `Read` normalises to `\n` now — for the
  measurement AND for what is sent, since the text goes into a prompt where a carriage return is noise
  somebody pays for. `ACrlfCheckout_ReachesTheSameRulesAsAnLfOne` is the guard, and it runs everywhere
  because it writes both corpora itself rather than depending on the checkout it finds.

  The 1 145 / 77 562 / 78 855 figures in this paragraph are the 2026-09-18 measurements at 80 000 bytes
  and stay as the history of the CRLF defect. The rotation has room since 2026-10-16;
  `StageRulesTests.AtTheDefaultBudget_TheBaseAndTheTier_SpendExactlyTheirPinnedBytes` (the measuring test and drift
  guard: 18 069 + 24 486 = 42 555 of 93 301 since 2026-12-01 (the conventions pin at `a7a08b5`: the shared rules were cleaned up and the tier fell by 40 850; free tail 50 746); 17 988 + 65 336 = 83 324 of 93 301 from 2026-11-06 (the conventions pin at 37b9aa5, `common/testing.md` +3 301, and the owner's raise of the budget; 17 988 + 62 035 = 80 023 of 90 000 before); 17 963 + 62 035 since 2026-11-01 (the conventions pin at 105d53c), re-measured and unchanged on 2026-11-02 (the pin at 5863c60: free tail still 10 002, `common/test-leftovers.md` an 8 794-character core, 8 403 before; the new `common/test-leftovers-baseline.md` is 9 123 characters and a tail rule outside the tier; the same 7 of 100 fixed names draw the core, 142 of 3 000 (4.7 %) against 147); 17 963 + 62 061 before that; 17 947 + 62 061 before E1.S2's --host-facts; 17 925 + 62 061 from 2026-10-19; 17 906 + 62 061 before `.agents/PROJECT.md` named `--round-authors`),
  `AtTheDefaultBudget_TheRotatedTail_IsExactlyTheMeasuredRules` (the exact tail rules on the canary branch — three until 2026-12-01, eleven at pin `a7a08b5` — and the measured maximum elsewhere, 19),
  `AtTheDefaultBudget_EveryBranchReachesTheMeasuredTailFloor` (at least the measured minimum, 7; it was "at least one") and
  `AtTheDefaultBudget_TheTestLeftoversRule_IsShownOnTheBranchesThatDrawIt` pin the facts and fail the day they change;
  `RuleFilesTests.TheDefaultBudget_IsTheOperatorsNumber` pins the number itself.
  `string.GetHashCode` is unusable here: .NET randomises it per process,
  so it would differ between two rounds on one machine. Measured basis:
  [RESULTS_rules_selection_budget.md](RESULTS_rules_selection_budget.md).
  **The tier is public, as a table and as a predicate**: `RuleOrder.TierRules` and
  `RuleOrder.IsTier(withinMount)`. Anything that must tell tier from tail asks the predicate rather
  than keeping its own list — a code round found the canary classifying against a tier assembled by
  hand from `StageRules.Plan`, which is a DIFFERENT stage's tier, so a reachable tail rule was read
  as tier and never counted. `Walk` is `ForBranch("")` — the language doctrines, then
  `security.md`, `testing.md`, `reuse-first.md`, `coding-style.md`, `knowledge-base.md`, then ordinal
  path. The corpus is larger than the budget and selection is whole-file, so whatever sorts first is
  what a reviewer is judged against: plain alphabetical order let `development-workflow.md` (14 KB)
  and `http-contracts.md` (11 KB) take a quarter of the budget and pushed `testing.md` out entirely,
  which is the starvation the draw was installed against. An unmatched name falls through to ordinal
  order rather than being dropped. The instruction files and the repository's own rules are outside the
  order — they lead and are never dropped, though they are NOT free: they are collected under the same
  budget, so a large one leaves less for the mount.
  Plan: [PLAN_the_rules_a_round_shows_are_drawn_at_random.md](PLAN_the_rules_a_round_shows_are_drawn_at_random.md).

- **A tier entry names ONE rule, by its mount-relative path.** `RuleCandidate` carries both the
  repository-relative path and the path within the mount, and the prefix is stripped in `RuleFiles`,
  where the mounts are known. Suffix matching was tried first and is wrong: a
  `.agents/conventions/common/legacy/common/security.md` also ends with `/common/security.md`, so one
  entry would pull in a file nobody meant and spend the budget of the rule it was impersonating —
  caught by a red test rather than in production.

- **Tier coverage counts what a reviewer was SHOWN, not what the tree contains.** Each `RuleFile`
  carries its mount-relative name (`common/security.md`), set where the mounts are known, and
  `RuleBundle.MatchedCount` / `TierCoverage` count and phrase the tier against `Files` — the rendered
  ones. A rule discovered and then dropped by the byte budget, or found and unreadable, is a rule
  nobody saw; counting it would let a prompt claim "all seven are below" over a section showing two,
  and a reviewer's silence about the other five would read as compliance. A code round caught exactly
  that, and `ATierRuleTheBudgetDropped_IsNotCountedAsShown` reproduces it — 7 reported against 2 shown.
  The wording lives beside `Render()` because both are prompt text.

- **The tiers a gate with NO diff is judged against, wired into both stages.**
  `StageRules.Plan` and `StageRules.Document` (`Context/StageRules.cs`) are ordered lists, and
  `RuleOrder.Staged(tier)` is the one order that FILTERS — a plan or document round has no change to
  select from, so the mount's other rules are not lower priority, they are not what the stage is judged
  against. The CODE stage is untouched: it still collects every rule in `RuleOrder`'s default order, and
  `Drawn()` remains that default until epic 3. When a tier matches nothing the mount contributes
  nothing, deliberately and without a fallback — falling back to `Walk` would hand a plan reviewer the
  code rules the tier exists to exclude — and the reviewer still sees this repository's own rules,
  which are outside every order. Every entry is checked against the corpus this repository PINS by
  `StageRulesTests.EveryTierEntry_ResolvesInThePinnedConventionsMount`, which reads the real mount:
  a fixture that writes every name it then asserts proves only that the fixture and the table agree.

- **One worktree per round, by SHA** — six read-only reviewers share one tree; six checkouts of a
  moving branch would be six different inputs to one comparison.
- **A worktree's submodules come from the parent checkout, never from their remote.** `git worktree
  add` populates none (and has no `--recurse-submodules` in git 2.55), so the project's rules were
  simply absent from every round in a repository that keeps them in one. The parent's object store
  already holds every commit the reviewed SHA pins, so cloning from it is offline and faster —
  measured 1.49 s against 2.45 s — and the source is refused unless it resolves inside the parent
  with no reparse point on the way, because `protocol.file.allow` is lifted for that call.
- **Populating is never fatal, and never silent.** A parent that never initialised the submodule
  leaves the mount empty and the round runs; `RuleBundle.MissingMounts` is what tells the reviewer,
  in the prompt, that rules it was not shown exist. Failing the round instead would turn an
  infrastructure hiccup into an outage — a code-round finding that was rejected on exactly that
  ground, with the visibility half accepted.
- **The launch and the parse are two things, and the seam between them is public.**
  `LaunchAsync` answers what the PROCESS said — the terminal outcome when there is one, otherwise the
  vendor's raw answer, its usage, and the transcript as evidence when the envelope came back empty.
  `RunOnceAsync` is that plus `ParseAnswer`, which is pure and takes exactly what it reads: the text
  and the provider that stamps each finding's origin. The seam exists because a second binary needs
  the first half without the second — the planned Team server runs the same CLIs through the same
  adapters and hands the raw answer back over HTTP, while parsing, the repair launch and
  de-duplication stay with the client that asked. A copy of this classification over there is how the
  vendor-set drift in this repository happened twice.
  **`Terminal == null` means the process ran and exited zero — never that there is an answer**: an
  adapter whose output file never appeared says so with a null answer, and what that means is the
  caller's judgement. An EMPTY answer takes the same path as a missing one, so an envelope that came
  back blank still leaves its transcript as evidence.
- **"What is this vendor" is answered once, in the library.** `RuntimeResolution.NameOf` / `.For` /
  `.AuthOf` take a `VendorIdentity` — three strings, because three is what the answers read — and
  every caller asks them rather than repeating the arms. The order inside is the load-bearing part:
  `local` before the base-URL arm (a local vendor IS a vendor with a base url), an explicit runtime
  before the id (`my-claude` is a claude, not a codex). Both of those orders are fixes for defects
  that shipped, and the reason this lives here rather than in one binary is the third: the question
  had two copies twice, and the copy that was missed was the one that was wrong — a local reviewer
  silently became a codex one, and then was dropped from every round while the panel showed it as
  configured.
- **Provider cap beside the global cap** — a rate limit is per vendor; a global cap alone puts all
  its slots on one provider.
- **A rate limit gets a LADDER, not one retry** — 5 s, 30 s, 60 s, 120 s (`COAI_RETRY_BACKOFF`),
  each spread by up to a fifth either way. One interval was the wrong single number for the two
  things it had to serve: a plain `429`/`503 high demand` clears in seconds, while a usage window
  does not clear inside a round at all. The jitter is not decoration — a code round launches nine
  reviewers at once, so nine meet the limit in the same instant and a fixed interval would send them
  all back into it in the same instant too.
  Three things end the climb: the ladder is spent, the limit is **hopeless** (a daily allowance —
  still not retried at all, ladder or no ladder), or the next wait would outrun the reviewer's own
  deadline. That last budget counts WALL CLOCK from the first launch, not the sum of the waits: the
  failed launches are most of the time spent, and 5 s + 30 s of waiting fits a 60-second deadline
  that the two attempts producing them have already blown.
  **`COAI_RATE_LIMIT_BACKOFF_SECONDS` still means what it meant** — set alone, it is a one-step
  ladder at that number. A deployment that deliberately chose 45 seconds must not silently become
  four retries, and nothing would have said so; an unreadable `COAI_RETRY_BACKOFF` falls back and is
  reported through `PanelSettings.Unrecognised` rather than half-applied.
  The round's summary carries the attempts it actually took (`RateLimited.Attempts`), because
  "after one retry" was a true sentence with one step and a confident wrong number with four.
  **A retry gets what is LEFT of the deadline**, never the whole of it again: a first launch that
  spends nine minutes of a ten-minute budget and comes back rate limited would otherwise be followed
  by a second carrying ten more, and a reviewer would run for nineteen minutes against a deadline of
  ten. And the wait is **said out loud** — the ladder can hold a reviewer for over three minutes,
  where "running" reads exactly like a model that is thinking, so each wait reports the attempt and
  how long it will be. Both found by codex reviewing this very change.
  **A cancellation that lands during a WAIT ends the turn as the refusal it last saw** — the ladder's own ending
  when its budget runs out — and never throws (`BoundedScheduler.WaitedOut`): no launch was killed, and the launches
  the turn had already paid for live only in the ladder's locals, so a throw dropped them from the ledger (the
  epic-3 code round of `research/PLAN_every_round_is_counted.md`; `ACancelDuringTheLaddersWait_KeepsTheLaunchesAlreadyPaid`).
- **Antigravity (`agy`) is the closest fit to this product's contract**: `--json-schema` puts the
  finding schema straight into the `result` event (see the next point for which field), the same envelope carries `usage`, and the model
  ids carry their own reasoning effort. Its prompt rides `--input-format stream-json` on stdin as
  one NDJSON line (`{"event":"user","message":{"role":"user","content":"..."}}`) because `--print`
  takes its prompt as a flag VALUE and a review prompt is ~33 KB — past the Windows command line.
  It exists because Google retired Gemini Code Assist for individuals mid-2026-08-31: the Gemini
  CLI now fails in `_doSetupUser` with "migrate to the Antigravity suite", before any model is
  reached, which was mistaken in turn for a quota, a timeout and an untrusted folder.
- **The answer is `result.structured_output` when the CLI gives one, else `result.response`.** agy 1.5.8 with
  `--json-schema` runs a second, CLI-injected "reminder" turn, and `response` then concatenates every turn's text —
  `{"findings":[]}` twice locally in 4 of 4 runs (gemini-4-hydrogen-low and gemini-3.8-flash-low) and four times on
  the Team server's canary (2026-11-13). `GeminiPayload.Extract` took the FIRST copy, the model's un-reminded attempt,
  while the CLI's own schema-validated object sat in `structured_output`. `AntigravityRuntime.ReadAnswer` now returns
  that object's raw JSON when it is a JSON object, and `response` exactly as before when it is absent, `null` or not an
  object — older agy, and the consultant's launches, which pass no schema (measured 2026-11-13: agy 1.5.8 without
  `--json-schema` emits no `structured_output` field at all, one turn). The extra turn itself is the CLI's and still
  costs a second model call per review (`AntigravityStructuredOutputTests`).
- **The default model is one agy offers.** A row with `runtime: antigravity` and no model of its own launches
  `--model gemini-3.8-flash-low` (`AntigravityRuntime.DefaultModel`, since 2026-10-21; the extension's
  `ANTIGRAVITY_DEFAULT_MODEL` and the `coai.vendors` manifest default are the same id, and
  `antigravityDefaultModel.test.ts` reads the C# to prove it). It was `gemini-3.7-flash-high`, which agy 1.4.4 refuses
  before any model call (`invalid model selection ... not recognized`). **The default assumes agy 1.4.4 or later**, where
  `agy models` lists the 3.8 Flash ids; on an older agy a row must name its model. A saved row that names a 3.7 id is
  not rewritten — agy refuses it with its own sentence. The new default has no typed price (prices are looked up in
  OpenRouter / LiteLLM, never typed): until a list carries `gemini-3.8-flash` it prices as "no list price", like any
  unknown model (`modelPrices.test.ts`). Live check 2026-10-21 on agy 1.4.4: `--model gemini-3.8-flash-low` was accepted,
  exit 0, one output token. Design record: `research/PLAN_the_agy_default_is_a_model_agy_offers.md`.

- **Codex reads from `-o`, Gemini from stdout, Claude from its JSON envelope's `result`** — each
  through its OWN adapter, because where an answer lands is vendor knowledge; exit-0-with-no-output
  is `Unparseable`, never `Ok`.
- **Adding a vendor is one class, not an edit to the executor** — `IReviewerRuntime` carries launch,
  answer and usage; the executor asks the adapter and knows no vendor's name.
- **Tokens come from the vendor, money only when the vendor prices it** — claude reports
  `total_cost_usd`, codex, gemini and antigravity report tokens alone. A price table of our own would be wrong
  within a month, and a wrong number is worse than an absent one, so `costUsd` stays null and the
  UI says "no cost reported" rather than "$0.00".
- **Subset counts are never added** — codex's `cached_input_tokens` and `reasoning_output_tokens`
  are inside the totals beside them (measured: 14149 in / 9984 cached for one call), while claude's
  `cache_creation_input_tokens` and `cache_read_input_tokens` are additional and billed.
- **The fake CLI** (`src_mcp/tests_fakecli`) is the whole vendor surface in tests: emit / emit-to /
  stderr-exit / sleep / busy (start/end ticks for overlap measurement) / flip (first-launch
  failure), with launch counting. CI never touches a vendor.

## What a code round is a diff OF (2026-09-10)

The merge base of the branch and the base ref — not the tip of the base ref. `ContextAssembler`
resolves it once with `git merge-base` and uses it for all three git calls, and `CollectedDiff` carries
it out so the round can say which commit it compared against.

**Why, measured.** On 2026-09-08 a code round produced three Blocking findings from two different
vendors saying the branch had deleted `chatPrompt.ts`, `processLauncher.ts` and `sessionKey.ts` and
reverted the extension a version. None of it was true: the branch had been cut from `origin/main`, and
while the work was in progress another session merged its own pull request. `A..B` diffs two
ENDPOINTS, so the commits the base has and the branch does not arrive INVERTED — as deletions the
branch performed. On that branch at that moment, `origin/main..HEAD` was 17 files and 1616 deletions
where `origin/main...HEAD` was 9 files and 12. It happened three times before it was fixed, and it
gets likelier the busier the repository is: several agents work here at once, so a base that moves
during a review is the normal case rather than the exception. A reviewer cannot tell a phantom
deletion from a real one — the diff says the line was removed — and whether the change matches its
SCOPE is the one question this gate exists to ask.

**Why an explicit merge base rather than `A...B`.** The three-dot form is the same diff, but it leaves
the resolved commit inside git where nothing can name it, and there is no three-dot form of
`cat-file -s`, which is how a BINARY's old side is sized — that third call site would have gone on
reading a blob from somebody else's commit. One resolution answers all three and gives the round its
audit line.

**What happens when there is no merge base.** The two-dot form, as before, and a sentence saying so:
a review taken against the wrong base is worth more than no review, provided nobody has to guess which
one they are reading. Two cases, deliberately told apart — histories that genuinely share no ancestor,
and a checkout that is SHALLOW, where an ancestor exists but has not been fetched. The second is a
clone somebody can deepen; the first is a fact about the commits. `git merge-base` cannot distinguish
them, so `rev-parse --is-shallow-repository` is asked on the failing path only.

**The resolved commit is named to the reviewer too**, in the diff's own header. Two reviewers of the
plan asked for it independently and the reason is theirs: a reviewer that checks the branch against
the tip of `main` sees a diff that does not match, and that discrepancy is indistinguishable from the
phantom deletions this change exists to stop.

### And it is a diff of files git NAMED, not of a column that looks like a name (2026-09-10)

The same section, one layer down, and the same class of defect: a diff that reaches the reviewer
looking complete and is not. Found by the product audit of 2026-09-09 (finding 4).

`git diff --numstat`'s third column is not a path. Two shapes it takes are sentences ABOUT paths:

| the change | what the human-readable column says |
|---|---|
| `src/old.cs` renamed to `src/new.cs` | `src/{old.cs => new.cs}` |
| any name with a byte outside ASCII, a quote, a backslash, a tab or a newline | `"src/\321\204\320\260\320\271\320\273.cs"`, quotes included, under the default `core.quotePath` |

Handed back to git as a pathspec neither matches anything, so the per-file diff came back empty and
the file reached the reviewer **named, with nothing under it, and no error anywhere**. In Fast mode
there is nothing else to read: the reviewer then judged a change it could not see. Measured on a
fixture repository — three changed files, and the collected paths were `src/dead.cs`,
`src/{old.cs => new.cs}` and `"src/\321\204\320\260\320\271\320\273.cs"`.

A refactor renames files, so this is the ordinary case rather than the exotic one, and it is the same
failure as the merge-base bug above wearing different clothes: the reviewer's confidence is unchanged
and its input is wrong.

**`-z` fixes both at once rather than one at a time**, which is why there is no unescaper here — an
unescaper would be a second parser to get wrong. Fields are NUL-separated, paths are never quoted, and
a rename carries its two names as two further fields instead of being joined into a sentence:

```
2\t1\tsrc/file.cs\0                       an ordinary change
-\t-\tsrc/logo.png\0                      a binary one, counts absent
1\t0\t\0src/old.cs\0src/new.cs\0          a RENAME: the path column is EMPTY, two fields follow
```

`NumstatReader` is that parser, pure and separate from `ContextAssembler`, so every shape is tested
without a repository — including a path with a newline in it, which is legal on Linux and cannot be
created on Windows at all. Its fixtures are copied from real `git diff --numstat -z` output rather
than written from the manual.

**A renamed file is diffed with BOTH names** (`git diff base..sha -- old new`). One name alone makes
git print a whole-file add or a whole-file delete; the pair makes it print the similarity, the rename
header and the edit underneath, which is the only form in which a refactor's change is readable.

Two things the plan got wrong and the work corrected. `BlobSize` needed no separate fix — it already
tries the new side first, and `{sha}:{newPath}` resolves once the path is a real one. And `FileDiff`
gained no `RenamedFrom` field: nothing downstream needs it, because the diff text carries the rename
header itself, and a field on a core record used in a dozen places is not worth adding for nothing.

## Two delivery rules the first real run wrote

Both cost a whole run each; see [RESULTS_first_real_run.md](RESULTS_first_real_run.md).

- **No argument may ever contain a newline.** On Windows the vendor CLIs are npm `.cmd` shims, so
  cmd.exe parses our argv and truncates an argument at its first newline — silently, so the model
  answers as if it had been handed nothing. The prompt therefore travels on **stdin**: `codex … -`
  (its documented "instructions from stdin"), and a one-line `-p` pointer for gemini, which appends
  `-p` to stdin. A test asserts the rule for all three runtimes.
- **A bare command name is not startable.** `Process.Start` does not read `PATHEXT`, so it finds
  npm's extensionless shell script and fails. `ExecutableResolver` tries the executable extensions
  first and the bare name last, and never rewrites an explicit path.

## A consultation is a conversation, so it is a second adapter family (2026-09-12)

`IReviewerRuntime` describes ONE review: a findings schema, a role, an answer read once. A
consultation is a conversation with the same CLIs — different argv per TURN, a handle carried between
turns, prose instead of findings. `IConsultantRuntime` (`runners/Consultation/`) is that seam, the C#
twin of the extension's `ChatAdapter`.

**Composed from a reviewer adapter, not replacing it.** `CodexConsultant` holds a `CodexRuntime` and
hands it to the launch as `ReviewerInvocation.Adapter`, so the answer envelope and the token
arithmetic keep their single copy — `module_runners`' own rule about a second copy being a silent
factor of two. Only the argv is the consultant's own, and the launch then goes through
`ReviewerExecutor.LaunchAsync` **unchanged**: since roles became strings, `Role = "consult"` is legal,
`TrackAs` becomes `codex/consult`, and the outcome classification, the evidence and the usage reading
come for free.

**Deliberately NOT through `BoundedScheduler`.** Its caps bound a ROUND; queueing a consultation
behind nine reviewers would stall it at the one moment the agent is stuck. The cost, stated: a consult
during a round is one more process on the machine, bounded by the per-session call cap.

**Two flags differ from the review argv, both measured on 2026-09-12** (`research/PLAN_consultant.md`,
phase 0b):

| | review | consult | why |
|---|---|---|---|
| `--ephemeral` | yes | **no** | with it the thread cannot be resumed — `thread/resume failed: no rollout found`, in 0.7 s. The price is real and is said out loud: a consultation LEAVES a codex thread, holding this repository's uncommitted diff, in the person's own codex store. We cannot delete it. |
| `--output-schema` | yes | no | a consultant answers prose. All three CLIs do so with no schema flag at all. |

A RESUMED codex turn is a third shape again: `exec resume <id>` accepts neither `-s` nor `-C`, so the
sandbox rides `-c sandbox_mode="read-only"` and the process must run in the directory the thread was
started in — which is the repository, for every turn.

**`Build` is pure on three routes and not on the fourth, and that is worth saying plainly.** The three
CLI consultants take their prompt on stdin, so `Build` describes a process and touches no disk. The
LOCAL one's shim reads a prompt FILE — the way a prompt reaches a shim without crossing a Windows
argv — and `LocalRuntime.Build` has written that file since the review path shipped. The consultant
reuses that builder rather than forking it, so the write is inherited rather than introduced. Story
2's second code round caught the claim that every route was pure, and it was right: the test meant to
hold it had been watching a different directory. The trigger to move the write to the execution
boundary is the first caller that wants to BUILD a local launch without running it — a dry run, a
preview, a flag inspection — and there is none today.

**What the composition costs, and what would end it.** A consultant adapter returns a
`ReviewerInvocation`, so it must HOLD a reviewer adapter to delegate its answer and usage reading to.
Every vendor this product can consult has one — codex, claude, antigravity and the local engine are
reviewers first — so the constraint costs nothing today, and what it prevents is four copies of a
token arithmetic that is wrong by a factor of two the moment they drift. It becomes wrong the day a
CONSULT-ONLY vendor appears, with no findings schema and no reason to be a reviewer: that is the
trigger to split a `ConsultantInvocation` out of the seam, and it is a change to one interface rather
than to the adapters. Named by the gate's architecture reviewer on story 1 and deliberately not built
ahead of the vendor that needs it.

**`ReviewerLaunch` now carries its `ProcessResult`.** A reviewer's answer is the whole story; a
consultation's is not. The vendor's conversation id has to be read off the stream even when the launch
ended in a TIMEOUT or a kill, because the vendor may have accepted the turn before the kill and that
handle is what stops the caller paying for it twice. Trailing and defaulted, so no existing caller
changes.

## A question row is launched through a plan, one shot, from a directory of its own (2026-10-01, PLAN_question_consultant.md S1)

The question consultant (the plan's §4) launches the same adapters a consultation does, confined
differently: by a plan the core's `ConfinementPlanner` made for the row's runtime × grant
([module_core.md](module_core.md), *The question consultant's confinement*), never by the stuck
consultant's deny lists (F5: on this machine those are offered the user environment's whole tool set
and leaked the canary 6 of 6 through PowerShell). S1 is everything below the fan-out; the fan-out, the
record and the tool are S2.

```mermaid
sequenceDiagram
  participant F as fan-out (S2)
  participant R as QuestionResolution.For
  participant P as ConfinementPlanner (core)
  participant A as adapter (IAnsweringRuntime)
  participant L as ProcessLauncher
  F->>R: VendorIdentity → ApiConsultant | the shipped CLI / local adapter
  F->>P: Plan(runtime, grant) → Planned(Leading, Flags, Cwd, AddDirs, Flag) | Refused
  F->>A: Build(ConsultantLaunch { Confinement = Planned(plan), ScratchDir })
  A->>A: base argv + plan.Leading/plan.Flags, cwd = plan's, role = question, ONE shot
  A->>A: ConsultantLaunches.ForQuestion: InheritsEnvironment = false, Passthrough = Minimal
  A-->>F: ReviewerInvocation
  F->>L: RunAsync — the child sees the minimal list, plus the vendor key joined last
```

| runtime | `none` | `disk` | `web` |
|---|---|---|---|
| claude | `-p --output-format json --permission-mode plan --tools "" --strict-mcp-config [--model]`, scratch cwd | `… --permission-mode plan --restricted --tools Read,Glob,Grep --add-dir <root>… --strict-mcp-config`, cwd = root 0 | `… --permission-mode plan --tools WebSearch,WebFetch --strict-mcp-config`, scratch cwd, no `--add-dir` |
| codex | `exec -s read-only --ephemeral --skip-git-repo-check --color never --json -o <answers/…-question-…> [-m] [-c mcp_servers.x.enabled=false] -`, scratch cwd — flagged unconfined | `exec -s read-only --ephemeral -C <root 0> …`, cwd = root 0 — flagged unconfined | `--search exec -s read-only --ephemeral …`, scratch cwd — flagged unconfined |
| agy | `--print= --input-format stream-json --output-format stream-json --mode plan [--model]`, scratch cwd — flagged default-deny | `… --mode plan --add-dir <root>…`, cwd = root 0 — flagged default-deny | refused by the matrix |
| local | the `--ask-local` shim from the scratch directory, bound to the schema file the launch names | refused | refused |
| api | the `--ask-api` shim from the scratch directory, bound to `question-answer-schema.json` | refused | refused (unmeasured) |

- **The default is byte for byte what shipped.** `ConsultantLaunch.Confinement` is
  `LaunchConfinement.AsShipped` unless set, and `ConfinementPlannerTests.TheShippedConsultants_StillBuildTodaysArgv_ByteForByte`
  pins the three CLI consultants' argv as whole lists, the checkout as their cwd and `consult` as their
  role. A closed union rather than the plan's "defaulted `CapabilityGrant`": a grant whose default meant
  "not a capability — the adapter's own argv" would have made `none` mean two things.
- **One shot, somewhere else.** A planned launch with a handle is a contract violation (`MustBeLaunchable`),
  and a plan standing in `Scratch` without a `ScratchDir` is one too — the fallback would have been the
  checkout, the very directory a none row must not see. Codex's `--ephemeral` is the plan's for the same
  reason the stuck consultant drops it: nothing ever resumes a question. Every planned launch is filed
  under the role `question` (`ConsultantRoles.Question`), so its ledger kind, its track label and its
  artefact name (`codex-question-<guid>.txt`, recognised by `ConsultantArtefacts.Ours`) say what it was.
- **The minimal environment is one road.** `ConsultantLaunches.ForQuestion` is the only place a question
  request is made non-inheriting, with `ProcessRequest.Passthrough = ProcessEnvironment.Minimal`; the
  launcher's filter now takes its allowlist from the request (widened, not copied — the Team server's
  launches keep `ProcessEnvironment.Passthrough` by default). The Windows list is the benchmark's S2c
  list verbatim (every CLI started and answered on it on 2026-10-01); the Unix list is NOT the benchmark's
  — it had no Linux subject — and is the launcher's own measured requirement (`HOME`, or every Node CLI
  fails in initialisation) plus the locale and temporary-directory names and `DOTNET_ROOT` (macOS CI: a
  framework-dependent child whose runtime is outside the default place cannot start without it; Windows
  finds the runtime through the registry). `ChildEnvironmentTests` observes
  it on a real child (`FakeCli env-names`): a `COAI_*` canary and a `*_SECRET_TOKEN_*` canary in the parent
  are absent, and nothing outside the list arrives; and asserts every planned adapter launch asks for it
  while every AsShipped one still inherits.
- **The api row answers from an outline and asks for source (A9).** `FeatureOutlineBuilder.BuildAtHeadAsync`
  outlines what EXISTS at a commit against the repository's own empty tree (`git hash-object -t tree`
  over no bytes, so SHA-256 repositories get theirs) — decomposed out of `BuildAsync` rather than copied,
  and WITHOUT the member hunks: the feature pack attaches an added file's whole members as hunks, and
  against the empty tree every file is added, so the pack's road would have handed a hosted model the
  bodies of everything under a heading that says "signatures, no bodies" (found by the first test of the
  row). `ApiConsultant.AfterAsync` then serves `sourceRequests` through the round's `SourceResolver` — the
  committed HEAD, redacted, capped, never the working tree (the stated limit: uncommitted work reaches an
  api row only through the context) — and hands back the same planned launch with the base prompt plus a
  `QuestionTail` (D25). The loop, the deadline and the record are the fan-out's (S2); the seam is
  `IAnsweringFollowUps`. It is not `SourceConversation`/`TurnLoop`, which are findings-shaped (the parser
  requires `findings`); what IS shared is the request validation and every rendering of a served slice.
- **Resolution does not widen the stuck consultant.** `QuestionResolution.Answering` is `Consulting` plus
  `api`; `ConsultantResolution.Consulting` is unchanged and still refuses an api row by name
  (`ApiConsultantTests`). The OpenRouter row (`x-ai/grok-4.7`, key name `openrouter`, A11) resolves to an
  `ApiConsultant` whose `VaultKeyName` is `openrouter` — the caller reads the vault; this library never does.

## The launcher's two ceilings, and why the write is a task (2026-09-10)

Found by the product audit of 2026-09-09 (finding 3), and both halves are the same mistake in two
places: a bound applied one step after the thing it was meant to bound.

**One deadline, over the whole operation.** `RunToCompletionAsync` used to write the prompt to the
child's stdin and only THEN create its timeout. A pipe holds about 4 KiB on Windows and 64 KiB on
Linux, and a shaped diff is up to 192 KiB, so every reviewer launch writes past the buffer and blocks
until the child reads. A child that never reads — a sign-in prompt, a TTY check, a CLI that died
before its first read — therefore held the launch for as long as it lived, with the clock not started
and the caller's token unconsulted. On the Team server that is an account's lock held past the job's
own budget by a review the sweep cannot end, because the runner is inside the launcher.

Measured, with a ten-second child, a 300 ms budget and a 1 MiB prompt: **10 s 070 ms, `TimedOut =
false`** — the write blocked until the child exited on its own, and by the time the clock existed
there was nothing left to time out. The same test returns in well under a second now.

The linked, timed token is created before a byte is written, and the three concurrent halves —
writing, reading, waiting — are all ended by it. The tree kill is what actually frees a blocked
write: it closes the child's end of the pipe, so a write that ignored its token (an anonymous pipe on
Windows does) fails at once with the `IOException` this launcher has always read as the child's
decision. `WriteStdInAsync` closes stdin in a `finally`, because a child waiting for EOF is waiting
for exactly that, and a deadline that skipped the close would hang the NEXT launch instead of this one.

**A ceiling on output, enforced while the stream is read.** `BeginOutputReadLine` delivers a LINE, so
a child writing two hundred megabytes without a newline had already been buffered by the framework
before any callback could count it — a ceiling checked per line fires after the allocation it exists
to prevent. The reader is a character drain into `BoundedText` now, capped by
`ProcessRequest.MaxOutputChars` (8 Mi characters — 16 MiB, since a .NET char is two bytes). Past the
cap the stream is still READ and no longer kept, so a runaway cannot block on a pipe nobody drains,
and the kept text ends with `[coai: output truncated after N characters]`: a silently cut answer is
one a parser fails on for a reason nobody can find.

Two things came free with the raw reader, and one of them is a defect nobody had reported. The line
reader `AppendLine`d every line, so **every vendor answer this product has ever read came back with a
line ending the vendor did not write** — invisible to JSON parsing, which is why it survived. And the
drain has a grace (`ProcessRequest.DrainGrace`, five seconds) after the child is gone: a pipe stays
open while any process holds its write end, a grandchild inherits both, and a handle that outlived the
tree kill would hang the launcher rather than the process it belongs to.

### What the code round added

Twelve reviewers of twelve answered; thirty-five findings, and these are the ones that changed the code.

- **The grace CANCELS the drain rather than walking away from it.** Abandoning a suspended read leaves
  a task that faults against the disposed process later, and one that can still be appending to text
  the caller is already reading. It is a token now, caught inside `DrainAsync`, and the stream says
  which of the two things cut it — the ceiling, or a handle nobody could close.
- **Our end of stdin is closed on the cancellation path, before the kill.** A write blocked on a full
  pipe does not honour its token on every platform, and a descendant that survives the tree kill still
  holding the read end would leave that write blocked for ever, with the launcher awaiting it. And the
  close has to be of the HANDLE: `StreamWriter.Close()` refuses outright while an async write is in
  flight (`InvalidOperationException: The stream is currently in use`), which is the only state it is
  ever called in — measured on the first run of the test that asked for it.
- **`ProcessResult` gained `Cancelled` and `Truncated`.** A budget that ran out and a caller that
  withdrew arrive as the same `OperationCanceledException` and mean opposite things: one is a vendor
  too slow for its budget and belongs in the retry ladder, the other is a job nobody is waiting for and
  must never be retried. The token's STATE decides, never the exception's type. `Truncated` lets a
  caller tell a cut answer from a bad one without parsing an English sentence.
  **And the executor reads it, since story 3.2 of `research/PLAN_every_round_is_counted.md` (2026-10-11).**
  `ReviewerExecutor.LaunchAsync` checked only `TimedOut` for a year, so a kill by the caller's token — which
  sets BOTH flags — was filed as the vendor's timeout: the deployed Team server's own line for a review its
  client withdrew after 8.4 s says `TimedOut` (`src_server/tests/fixtures/usage/timed-out-withdrawal.jsonl`).
  `Cancelled` is read FIRST now and is its own ending, `ReviewerOutcome.Cancelled` (the sixth sealed subtype:
  `Usage = Usage.Unknown`, like `TimedOut`'s), with `AbandonAsync` kept on that branch — it is what DELETEs a
  withdrawn Team-server job, and an early return without it would leave the job running on the company's
  subscription. A kill with only `TimedOut` set is still `TimedOut`. Every switch over the endings has a word for
  it: `ReviewerSummaryFactory.Describe` says `cancelled`, `ReviewerNotices.ByType` maps it to a new
  `reviewer-cancelled` code (the reflection census in `TheReviewerFailuresAreWrittenDownTests` went red on the day
  the type was added, as it was built to), `ConsultFailures.Ended` reads it as a killed launch exactly like
  `TimedOut` (the consultation decides from the TOKENS what killed it, and hands that in), and the ledger writes it
  as one line saying `cancelled` with `usageNote: usage not captured`, a billed first launch kept beside it on its
  own line (`AfterTheRepair` folds a terminal second launch the same way for every failure). WHY the token fired is
  not the executor's to know — see `EndCauses`, the Team server's `JobRecord.EndCause`
  ([module_team_server.md](module_team_server.md)), and, for a LOCAL round, the engine's own reading of its three tokens
  (*A local cancellation says which token fired*, below). The question row is the one caller whose word changes: a row
  killed by the caller's cancellation now ends `failed` / `cancelled` rather than `timed_out` "ran past its budget",
  which was never true of it; a row past its OWN budget is still `timed_out`, because its launch's timeout fires
  before the row's token (`ConsultationDeadline.For` is the budget plus a grace).
- **The truncation sentence carries the count.** "Cut at 8 Mi characters" says nothing about whether
  one character was lost or two hundred megabytes; it is composed when the stream ends, which is the
  first moment that number exists.
- **A ceiling of zero is refused rather than obeyed.** `0` and `-1` are both ordinary spellings of
  "unlimited" elsewhere, and either would have made every launch answer with an empty stream — which
  reads exactly like a vendor that said nothing.

Three findings were rejected with reasons, and one is worth recording because it was confidently wrong
in a way a reader might repeat: a Blocking finding said the immutability rule forbids `BoundedText`
mutating its own builder. That rule governs data containers crossing layers; applied to a private
single-owner accumulator it would mean copying up to 16 MiB per 8 KiB chunk.

The whole `src_mcp` suite — 1148 tests — passed unedited across this change.

## The launcher's two environments, and why `HOME` is in the short one (2026-09-10)

Finding 1 of the product audit of 2026-09-09, and the half of it that costs nothing to close
([PLAN_a_reviewer_on_the_team_server_is_confined_to_its_prompt.md](PLAN_a_reviewer_on_the_team_server_is_confined_to_its_prompt.md)).
A job on the Team server is one authorised employee's arbitrary prompt, run through a third-party
agentic CLI on a box that holds every shared vendor account, as root. The job needs nothing but that
prompt — the diff was shaped on the client and is inside the prompt text, and the working directory
is an empty temporary one — yet the launch ADDED the request's variables to the server's own
inherited environment, so whatever `/etc/coai-server.env` held was in every reviewer's process, and
for claude the reviewer kept `Read`, `Glob`, `Grep` and `Bash`, which reach the other slots' sign-ins
on the same disk. The finding text goes back to the employee who wrote the prompt, verbatim.

**`ProcessRequest.InheritsEnvironment`, default `true`.** The launcher is the one process seam both
binaries share, and its default did not move: the local `coai-mcp` runs the developer's own CLIs in
the developer's own environment — sign-ins, proxies, PATH — and that is correct there. When a caller
sets it `false`, `ProcessLauncher` clears the environment .NET pre-filled from this process and copies
back only the names in `ProcessEnvironment.Passthrough`; the request's own `Environment` is applied on
top, last, exactly as before, so a caller that hands over `HOME` or a token on the request gets it in
the child whichever mode it chose. It is an allowlist rather than a list of names to strip because the
thing being kept out is not a known name — it is whatever the server's configuration file holds this
month.

The list, and why each name is on it: `PATH` (the CLI is found through it and starts its own children
through it); `LANG`, `LC_ALL`, `LC_CTYPE`, `TERM`, `TZ`, `NO_COLOR` (encoding and colour); `TMPDIR`,
`TMP`, `TEMP`; the six proxy spellings, `SSL_CERT_FILE`, `SSL_CERT_DIR`, `NODE_EXTRA_CA_CERTS` (a box
behind a corporate proxy reaches its vendor through them, and a reviewer that cannot reach its vendor
is a review that never happens); `XDG_RUNTIME_DIR`. (`TMPDIR`, `TMP` and `TEMP` are also how a TEST run's per-run temp folder reaches every child: `CoaiMcp.Tests`' module initializer points all three at
`testsToDelete-coai-run-<6>`, so the answers/repair/no-workspace folders and the loose prompt files a round makes land inside it — `research/module_tests.md`, "epic E2". Do not drop one of the three from either list without reading that section.) *[2026-11-03, E5 S3: in all four C# suites the run folder is now `testsToDelete-<owner>-coai-run-<id>`, claimed first, and a run without it is refused (exit 78, before discovery); the extension's stays `testsToDelete-coai-run-<6>` until S4. The three variables still reach every child the same way.]* *[2026-11-03, E5 S2-B: the extension runner's start of run is now the MOUNTED reference sweep with the token `coai` over the real temp root (`scripts/run-tests.mjs` `startOfRunSweep`, behind `shared/leftovers-sweep.json`; it LISTS E2's legacy `testsToDelete-coai-run-*` folders with their `rm` command and collects an owner-form folder only on its two keys), then the `coai-*` count line, then its own folder — still legacy-named until S4, so the NEXT run's sweep lists a killed runner's folder as `legacy:`. `scripts/run-lib-tests.mjs` fronts the `scripts/lib` tests with the same sweep. See `research/module_tests.md` § E5 S2-B.]* On Windows also `SystemRoot`, `SystemDrive`,
`windir`, `ComSpec`, `PATHEXT` (every vendor CLI is an npm `.cmd` shim there), the profile and program
directories, `NUMBER_OF_PROCESSORS` and `PROCESSOR_ARCHITECTURE`. Names are compared the way the
platform compares them — case-insensitive on Windows, where `Path` and `PATH` are one variable, and
case-sensitive everywhere else, where a `path` must not pass for the one the CLI is found through.

**Why `HOME` is in it.** It was not, in the first draft: the list carried the Windows profile names
and none of the Unix ones, and the gate's plan round returned that as Blocking (gemini — the best
finding of the round). Every vendor CLI here is a Node program, and a Node runtime with no `HOME`
fails in initialisation, before it reads a prompt, so a confined launch on Linux would have started
every reviewer into an immediate failure. On the Team server it would have been masked, because
`SlotEnvironment.For` sets `HOME` per slot on the request and the request's variables are applied
last — which is exactly why it deserved to be caught in a plan rather than in a deployment: the
masking is a property of one caller, and the launcher's contract is for all of them. `HOME`, `USER`,
`LOGNAME` and `SHELL` are on the list for every non-Windows platform.

**`ReviewerSettings.Confined`, default `false`** — "this reviewer was handed everything in its prompt
and may reach nothing else". `ClaudeRuntime.Build` reads it and extends the `--disallowedTools` it
already sends (`Edit`, `Write`, `NotebookEdit`) with `Bash`, `Read`, `Glob`, `Grep`, `WebFetch`,
`WebSearch`, `Task` and `Agent`. The flag was read off the installed CLI's `--help` before the names
were written — `--disallowedTools, --disallowed-tools <tools...>`, on claude 2.1.34 when this story
was briefed and on 2.1.258 where it was implemented, the same line — and both sub-agent names are
listed because the tool has carried both, and an unknown name in that list is inert. This is what is
SENT: whether `claude -p --permission-mode plan` would execute `Bash` in a non-interactive run at all
was not measured, and the denial costs nothing either way. The box runs the CLI it has installed, not
this one, so whether that binary accepts this argv is observable only there; the plan's deviation
section hands that check to `POST_DEPLOY.md`. Codex and antigravity take no new flag: `-s read-only`
and `--mode plan` are already the strongest sandboxes those CLIs offer, and what they leave open —
reads — is the operating system's to bound (`PLAN_team_server_unprivileged.md`).

**What is observed, and by what.** `ProcessLauncherTests` launches the REAL `FakeCli` with its
`env-names` verb, which prints every variable name the child was actually started with — a dictionary
asserted in-process would have been a test of the dictionary. A canary set in the test process is
absent from a confined child while `PATH`, the handed-over variable and (off Windows) `HOME` are
present; the positive companion shows an unconfined child still inheriting the canary, because a
launcher that passed nothing at all would pass the negative test. `ClaudeRuntimeTests` asserts the
argv both ways — the confined list, and that an unconfined reviewer's list is still exactly the three
write tools, since the local code round reads its worktree. Watched fail first: the confined child
printed the canary, and the confined adapter sent only the three write names. The class joined the
`fakecli-env` collection in the same change: the fake reads its verb only while `FAKECLI_MODE` is
unset, and a test whose whole evidence is the child's output prints nothing when it loses that race.

**Who asks for it.** The Team server, for every job, since story 2.2 landed on 2026-09-11 — and it
asks through ONE value rather than by setting two fields: `CoaiServer.Confinement` has a single
`Confined` and two `Apply` views, one producing the settings the adapter reads and one the request
this launcher reads. The two flags live on types that never meet (the adapter composes argv before a
request exists; the launcher reads the request after), so nothing made them agree, and a server edit
that set one and missed the other would have produced an isolated environment with a shell, or the
reverse. Both look like a confined launch from every angle except the one that matters.

The LOCAL gate asks for neither, and that is not an omission: its reviewers are given a read-only
worktree pinned to a SHA and are expected to read it — `Read`, `Glob` and `Grep` are how a reviewer
checks a diff against the code around it. Confinement is correct only where the prompt already
carries everything, which is the Team server and nowhere else.

## External dependencies

`git` on PATH (worktrees, diffs); the vendor CLIs only at real runtime, never in tests.

## Token accounting is per vendor, because a shared rule is wrong for one of them

| Vendor | Cache tokens | Reads |
|---|---|---|
| codex | `cached_input_tokens` is a SUBSET of `input_tokens` — adding it double-bills | the generic scan over `--json` events |
| claude | `cache_creation_input_tokens` / `cache_read_input_tokens` sit BESIDE the input count and are both billed | `modelUsage`, not `usage` — see below |
| antigravity | `thinking_tokens` inside `output_tokens`, `cache_read_tokens` inside `input_tokens`; its own `total_tokens` = in + out proves it | `result.usage` on the stream's result event |

Claude reports the SAME run twice and the two disagree: measured on a real call, `usage` said 10
input / 44 output while `modelUsage` said 532 / 57. `usage` is the last message's usage;
`modelUsage` is the aggregate across every turn, which is what a multi-turn review actually
consumed. Five tests pin all of this to envelopes captured from real calls.

## Evidence is kept, never summarised away

Three failures cost hours because the reason was discarded at the last step:

- a non-zero exit reported as `exit 1` while the executor held the stderr → the reason travels with
  the code now, chosen by CONTENT (the first line that announces an error), because "the last line"
  picks node's version banner on exactly the vendor CLIs this product drives;
- a rate limit reported without saying WHICH limit → a daily quota and a per-minute throttle read
  identically and only one is worth retrying, so the vendor's words travel and a hopeless limit
  skips its retry;
- an unparseable answer whose text was thrown away → kept under `<dataDir>/unparseable/` now, with
  the outcome naming the file. The one replayed by hand afterwards succeeded, which is precisely
  the case where the raw text is the whole story.

### A reviewer that found NOTHING is evidence too (2026-09-08)

The fifth, and the one that hid behind a success. A review that parses to an empty findings array is
an `ok` outcome by every measure a round can take — its tokens counted, its seconds recorded — and
the raw text was dropped, because only a PARSE failure reached `unparseable/`.

**Measured, 16:12 UTC.** Eight remote reviewers answered `{"findings": []}` on a diff the local
reviewer found eleven things in:

| reviewer | input | output | seconds | findings |
|---|---|---|---|---|
| codex × 4 | 33.4k–33.6k | 44–94 | 4.5–24.8 | **0** |
| gemini × 4 | 34k–42k | 38–1033 | 8.7–10.5 | **0** |
| local × 4 | 21.6k | 600–911 | 21–45 | 3 / 2 / 3 / 3 |

Dateable and not the build: across every code round since 2026-09-01 codex had produced an empty
answer **once in ~400 runs**, four of them are in that one round, and seven minutes later the same
process gave it 62.5k input and 2289–2533 output over 51–66 seconds on another branch. Whether those
eight had SEEN the change could only be guessed at by subtracting a rules byte count from a token
total, and why they said nothing could not be asked at all.

So:

- **A zero-finding review keeps its answer**, under `<dataDir>/empty/` — its own directory, because
  "it said nothing" and "it said something I could not read" are different questions and a person
  chasing one must not wade through the other. A review WITH findings keeps nothing; a directory
  that also collected the healthy case would be a directory whose name lies.
- **The outcome carries the path** (`ReviewerOutcome.Ok.Evidence`) and the reviewer's own audit line
  names it. Not the round's reply: every clean round would carry that sentence, and a sentence on
  every clean round is one nobody reads on the round that matters.
- **The round says what it SENT**: `context for review: diff N bytes over M file(s), E elided; plan
  N bytes; rules N bytes` — every number already computed and previously thrown away. `elided`
  earns its place because a partial view is exactly the state in which a reviewer's silence means
  nothing.
- **And what each reviewer RECEIVED.** The opening line carries every reviewer's prompt size, because
  the context is assembled once and composed per reviewer: anything between the two leaves a round
  log confidently naming a diff nobody was sent.
- The file is written to a sibling and renamed. `File.WriteAllText` truncates first and writes
  second, so a killed process leaves a file that exists and holds nothing — which, in THIS
  directory, reads exactly like a vendor that answered with nothing.

Neither directory has a retention policy yet; `unparseable/` has not had one either. That is its own
change, and it should cover both with one rule.

### A progress note is never a reason (2026-09-07)

The fourth of those, and the one that shows the limit of "choose by content". The remote shim writes
its PROGRESS and its VERDICT to one stderr, so a failed Team-server reviewer was reported as

```
exit 70: [coai-mcp] claude: running on the Team server at https://coai.remsoft.dev
```

— described as RUNNING in the sentence announcing that it had stopped. The verdict was directly
underneath, discarded: it announced nothing the vocabulary knew, so the picker fell back to the first
line that was not scaffolding, and a progress note is the first line there is.

**The fix is not a bigger vocabulary.** Teaching it the word `failed` was tried and broken by three
reviewers on the same round: `0 failed, 3 passed` and `3 tests failed` are tallies that announce
nothing, while `Step 3 failed` and `Job 12 failed` are real verdicts with a digit in front — no rule
over that one word can have it both ways, and each variant traded one wrong answer for another.

So the question changed from "does this announce a failure" to "is this one of OUR progress notes".
There are exactly two, `RemoteAsk.IsProgress` owns both sentences beside the verdicts they compete
with (`AskRemote` used to build them inline, which is how the recognition would have drifted), and
`IsScaffolding` excludes them. The announcement vocabulary is untouched.

### The same thing, one shim over — and a reason is never half a line (2026-09-08)

The LOCAL shim had the identical defect, and nobody looked for it there because the sentence it
produced was worse rather than merely wrong:

```
local/Conventions FAILED after 290.0s: exit 69: l Qwen3.5-35B-A3B-Q5_vk128:latest, pid 52068)
```

It begins mid-word. Nothing crashed: the reviewer waited its whole five-minute deadline for the local
engine and never got the card — three sibling local reviewers in the same round answered in 1.9 min,
34 s and 35 s. Exit 69 is `EX_UNAVAILABLE`, which the shim writes for exactly that, and
`LocalAsk.QueuedOutMessage` says what to do about it: more time, fewer local roles per round, or a
second engine. The cure was written, printed, and lost to forty-five characters of an unrelated line.

**Three links, and the third is what made it a fragment.** The shim writes its waiting note to the
same stderr as its verdict; `ReviewerExecutor` kept the last 400 CHARACTERS, so the cut landed
wherever it landed; and `Because` takes the first line that is not scaffolding — which was now half
of a progress note, recognised as neither progress nor a runtime frame.

The local note is `LocalAsk.WaitingMessage` now, beside `LocalAsk.IsProgress`, exactly as the remote
pair are — `Program.cs` composed it inline, which is why there was nothing to name in the excluded
set. And the tail is built out of **whole lines**: `ReviewerExecutor.TailOf` keeps as many complete
trailing lines as the budget holds and never half of one.

**Whole lines by construction, not by a flag.** The plan proposed telling `Because` that the tail had
been truncated so it could drop the first line, and all three plan reviewers found the same two holes
in that from three directions: a 400-character cut can land exactly on a newline, and dropping the
first line then discards a complete diagnostic; and a stderr with no newline inside the budget has no
first line to drop, so dropping it reports a real failure as blank. Trimming where the whole stderr
is in hand costs the picker no new parameter and leaves it no case to get wrong. The one thing it
cannot do is fit a line longer than the entire budget — that line's OPENING is kept, which is the
half `Because` shows anyway. (Measured: `QueuedOutMessage` is 340–359 characters against the 400
budget, so it fits today and an endpoint longer than about 85 characters would not.)

One more fallback moved. `Because` ended at "the last line" when every line was scaffolding, and for
a reviewer killed while it was still queuing that is a progress note again — the same defect wearing
the other shoe. A tail carrying *any* progress note now says *it was still waiting for its engine
when it stopped*; a tail that is nothing but stack frames keeps the old behaviour, because its last
line is at least something a person can search for. (It was "every line is a progress note" first,
which sent a reviewer that waited and then crashed straight back to quoting a stack frame.)

**The tag is a fact about the stream, so it stopped being a private constant.** `ShimNotes` holds the
name this program calls itself, the `[coai-mcp] ` prefix `Note` puts in front of every line it
writes, and the two questions that prefix answers: *did we write this line*, and *what is the
sentence without the tag*. It was `private const string AppName` inside the shim's own `Program`,
which the code that READS the stream cannot reach — and both halves of the code round's real findings
needed it:

- **A progress recogniser must be ANCHORED, not searched.** `LocalAsk.IsProgress` matched the stem
  anywhere in the line, so a wrapper reporting `error: waiting for the local engine at …: connection
  refused` would have been classified as progress and hidden — the picker suppressing the only line
  that said anything. Three findings, two vendors. It is anchored to the tag now.
- **A reason is capped at 160 characters, and that cap is for a VENDOR's line.** Ours are written to
  be read and are already bounded by the 400-character tail. Cutting them cost the whole point of
  one: measured on the code round, a queued-out local reviewer reported
  `…so its question was never asked. One caller uses t.` — 160 characters of a 340-character verdict,
  ending mid-word, with every cure it names past the cut. The plan's own Definition of Done said
  *reports `QueuedOutMessage`, whole*, and until this it did not.

`StdErrTail` stays at 400. Measured, `QueuedOutMessage` is 340–359 characters, so it fits and an
endpoint longer than about 85 characters would not — a capacity question, recorded rather than
solved, because raising the budget puts more vendor noise into every other failure.

Design record:
[PLAN_a_progress_note_is_never_a_reason_the_local_half.md](PLAN_a_progress_note_is_never_a_reason_the_local_half.md).

### The Gemini retirement (2026-09-01)

Google closed Gemini Code Assist for individual accounts. The CLI now fails inside `_doSetupUser`,
BEFORE it reaches a model, so every symptom it produces belongs to something else — three
observers read the same failure as a daily quota, a timeout and an untrusted directory.

`AntigravityRuntime` shipped on 2026-08-31 and **nothing used it for a day**: no preset offered it,
every default still named `gemini`, and a reviewer list saved before the retirement went on naming
the closed door. Supporting a vendor and DEFAULTING to it are different changes, and only the first
had been made. What changed on 2026-09-01:

| Where | Was | Is |
|---|---|---|
| `PanelSettings.Providers` | codex, gemini, deepseek(off) | codex, **antigravity**, deepseek(off) |
| `COAI_PROVIDERS` fallback | `codex, gemini` | `codex, antigravity` |
| `PanelSettings.Translator` | `gemini` / `gemini-flash-latest` | `antigravity`, model unset |
| extension `DEFAULT_VENDORS` | codex, gemini | codex, **antigravity** (`gemini-3.8-flash-low`; was `gemini-3.7-flash-high` until 2026-10-21) |
| extension presets | no Antigravity entry at all | Antigravity first-class; Gemini kept, marked retired |
| a SAVED `runtime: "gemini"` | run as-is | migrated to `antigravity` (id kept — it names the row, the usage history and the vault key) |
| `providers` health | `--version` exits 0 ⇒ "own auth" | `VendorDiagnosis.ForRuntime` answers **before** the probe |

That last row is the one worth remembering: `gemini --version` exits 0 because it prints a version
without ever reaching Google, so a probe built on `--version` is *structurally* incapable of seeing
the retirement. Green health on a dead vendor is worse than no health at all — it is why a round
was still being spent on it a day later.

A vendor with its own `baseUrl` is never migrated: that is not Google's CLI at all.

### WSL, measured (2026-09-01)

Three separate blockers, each of which alone made a WSL round impossible, and none of which the
earlier "WSL works" reports had actually tested:

1. **A vendor's executable path could not be set.** `COAI_EXE_<VENDOR>` was read in ONE branch of the
   settings — the `COAI_PROVIDERS` fallback — and the panel always writes `COAI_VENDORS`. So the
   moment anybody opened the panel, the only way to say WHERE a CLI lives stopped working. In WSL
   that is fatal: `codex` and `gemini` resolve there to the **Windows npm shims** through the interop
   PATH, which run Linux node against a Windows install and die on a missing native dependency. The
   native Linux codex sits in `~/.npm-global/bin` and nothing could point at it. `VendorDto` carries
   `executablePath` now, the env variable answers when the list does not, and the panel shows the
   field for every vendor.
2. **`npm install -g` fails as the ordinary user.** `npm prefix -g` is `/usr`, owned by root. The fix
   is a user prefix (`npm config set prefix ~/.npm-global`), not sudo.
3. **An installed CLI is not a signed-in CLI.** A fresh codex answers a review with five reconnect
   attempts and two 401s, and nothing in that wall says to run its login. Three doors added to
   `VendorDiagnosis`: the missing bearer, the bare 401, and the untrusted-directory refusal — that
   last one matters because a review runs in a FRESH worktree every round, which is a directory
   nobody has ever accepted a dialog for.

**What works on Linux — and on WSL — today:** `claude` is native and answers (exit 0, measured).
`codex` installs from its official npm package and needs one `codex login`. That is two independent
reviewers, which is the minimum the product is built around.

**Antigravity DOES have a Linux CLI, published by Google — and this document said the opposite for
a day.** The claim was built from two true observations: `npm install -g antigravity` is a 404, and
`agy` ships as a Go binary with the Antigravity app. What was never checked is whether Google
publishes an installer of its own, and it does:

```
curl -fsSL https://antigravity.google/cli/install.sh | bash     # Linux and macOS
irm https://antigravity.google/cli/install.ps1 | iex            # Windows
```

Verified 2026-09-01: both URLs serve, `install.sh` branches on Darwin AND Linux, and the resulting
`~/.local/bin/agy` answered nine review rounds of the pre-delivery campaign in WSL. The third-party
`antigravity-cli` snap stays excluded — **official sources only**, an operator decision pinned by a
test over `OFFICIAL_SOURCES`, because a button that installs software gets pressed without reading.

**Two defects came out of believing it.** `VendorDiagnosis.ForRuntime` had a blanket Linux door for
this runtime, and a door there fires BEFORE the probe — so `providers` answered `cliFound: false`,
`auth: unavailable` for a machine whose `agy` was sitting at the path the vendor row named, an hour
after it had reviewed nine rounds. And a test pinned the sentence, which is why it survived: written
from the same wrong belief as the code, it could only ever confirm it. A test is evidence about
behaviour and never about the world.

`ForRuntime` now answers one question — is this runtime CLOSED whatever its binary says, which Gemini
is and Antigravity is not — and a CLI that is merely absent is reported by the probe, with
`VendorDiagnosis.InstallCure` naming the vendor's own install command.

**On WSL, two routes were measured. One works and one does not, and the one that does not is the
one I recommended first.**

*The Windows `agy.exe` as a reviewer's CLI path: NO — and unnecessary now that the Linux CLI installs
from Google's own script.* It launches — `--help` exits 0 through interop,
and a real plan round confirmed the launcher reaches it, which is the `executablePath` fix verified
in anger. Then it runs for 60 seconds and exits 1 with `Error: authentication timed out`. Its
sign-in lives in the Windows user profile and it cannot complete the flow started from a Linux
parent. Reading had predicted a different failure (every path the server hands a reviewer is a Linux
path, and `--json-schema /home/…` means nothing to a Windows process) — the real failure arrives
earlier, at authentication, which is why this was run rather than concluded.

*The Windows `coai-mcp.exe` as the MCP server for a WSL client: YES.* `initialize` and `providers`
both answered over stdio through interop. That makes the already-signed-in Windows CLIs available to
a WSL session with no Linux install at all. Its limit is paths: a Windows server needs Windows paths
for the repository, so the calling AI must pass `D:\rsd\...` rather than `/mnt/d/rsd/...`.

**One unexplained observation, recorded rather than concluded:** in that interop run, the vendor whose
runtime is `antigravity` reported `codex-cli` as its version, while `agy --version` on the same
machine returns 1.1.23 and the same probe on Windows had reported 1.1.23 for it. Either the probe
resolved the wrong executable or the reading was wrong; it has not been reproduced and is not yet a
bug report.

### Reviewers outlive their server unless something collects them (2026-09-02)

`ProcessLauncher` kills an overrunning reviewer with its whole tree — but the kill is performed by
the PARENT, so it cannot happen when the parent is what went away. An MCP client restarting is the
ordinary case, not the rare one, and every reviewer in flight is then orphaned with nothing left to
stop it. Reported from a macOS checkout: an Antigravity child started at 00:03 was still running at
10:00, hours after its round, its vendor removed from the configuration, its server long gone.

Worktrees already had this shape — written on the way in, swept on the next `open` — and processes
did not, although a leaked reviewer costs more than a leaked directory: it holds a vendor's rate
limit, a GPU, or a paid token budget. So `ProcessTracking` writes one small file per reviewer under
`<dataDir>/running/`, and `PanelService` sweeps at startup beside the existing orphaned-round sweep.

**The design is shaped entirely by what must NOT be killed.** The vendor CLIs are programs a person
also runs by hand, so "kill every codex" would be a product that terminates its user's terminal
session. `OrphanSweep` is pure and kills only when all three hold: this product recorded starting the
process, its recorded start time still matches (so the PID cannot have been reused by a stranger),
and the owning server is provably gone. A record whose child has exited is forgotten rather than
acted on; a child of a DIFFERENT live server is left alone, because two servers over one data
directory is ordinary; a child of the sweeping process itself is never touched, since the sweep runs
while rounds are in flight.

Both guards were checked by removing them: without the start-time comparison the sweep kills a
stranger holding a reused PID, and without the sweep the orphan survives — each named by the test
that fails.

### A local model is a direct call, not a CLI (2026-09-02)

`LocalRuntime` is the fifth vendor adapter and the only one whose "CLI" is this binary:
`coai-mcp --ask-local` reads a prompt file, POSTs one completion to an OpenAI-compatible endpoint
with the finding schema, and prints the answer where the executor already looks.

**Why not `CustomCodexRuntime`.** That adapter points the Codex CLI at any OpenAI-compatible base and
it does reach a local Ollama — verified, it answered `LOCAL_OK`. But codex's own system prompt is
**21k tokens** before any review content, so a model with an 8k window is refused outright and a
larger one pays for a prompt that has nothing to do with the review. A direct call pays none of it.

**Why a process at all.** `IReviewerRuntime.Build` returns a `ProcessRequest` and the executor runs
it; letting an adapter answer in-process would reach `BoundedScheduler`, the concurrency accounting,
the usage parser and the failure classification. The process boundary also buys a hard deadline —
and the shim is given one DERIVED from the reviewer timeout and deliberately shorter, so reaching it
produces a sentence rather than the silence of being killed.

**What killing it actually stops, measured.** A long generation was started, the shim killed with
force, and GPU compute was 0% six seconds later. The mechanism is the SOCKET closing on process
death, which Ollama reads as a client disconnect — not process-tree termination, which an earlier
version of this comment claimed and which would not have stopped a daemon outside the tree. Verified
for Ollama; unmeasured for vLLM, where a non-streaming handler may not notice (see
[PLAN_local_trust_and_vllm.md](../todo/PLAN_local_trust_and_vllm.md) §3).

**Routing.** `RuntimeFor` sends any vendor with a base URL to the Codex CLI, and a local vendor IS a
vendor with a base URL — so `runtime == "local"` is checked BEFORE that arm. `providers` answers for
it without a `--version` probe, there being no binary to version. `DefaultExecutable` resolves the
dotnet-host case: `Environment.ProcessPath` is the app in a Native AOT release and `dotnet.exe` when
the same code runs framework-dependent, so the invocation carries the dll ahead of its own flags.

### An unreachable local engine is told what to do about it (2026-09-03)

`VendorDiagnosis.For` now answers for this product's OWN failure sentence, not only for vendor CLIs.
The observation: one machine, coai 12.1 on both sides, settings byte-identical, and from WSL ten
consecutive local rounds of zero seconds —

```
exit 69: [coai-mcp] the local engine at http://127.0.0.1:11434/v1 could not be reached:
 Connection refused (127.0.0.1:11434)
```

— against a Windows Ollama holding fifteen models. Every word true, none of it actionable. The panel
had the cure since 2026-09-02; the ROUND, which is the surface somebody actually watches during a
review, had nothing.

- **The marker is our own sentence**, `the local engine at … could not be reached`, never the word
  "refused" — which appears in every vendor's stack traces. The endpoint is carried through into the
  cure, because `BoundedScheduler.Because` REPLACES the message with what comes back from here and
  the address was the useful half.
- **WSL, not Linux.** `NamesWsl` reads `/proc/version` once. A native Linux box told to edit
  `%USERPROFILE%\.wslconfig` and run `wsl --shutdown` has been handed instructions for a machine it
  is not — raised by Gemini 3.7 Flash on the plan, before the code existed.
- **A timeout is not a refusal.** The shim already distinguishes them, and one cure for both would
  send somebody to reconfigure a network because their model is slow. `UnreachableLocalEngineTests`
  holds all four cases; the two that matter were watched fail with *"Expected cure not to be null"*.

The cure names mirrored networking first (`[wsl2] networkingMode=mirrored`, then `wsl --shutdown`)
and `OLLAMA_HOST=0.0.0.0` second: the first needs no firewall rule and no address that WSL
re-allocates on the next boot. Verified end to end on 2026-09-03 — after mirrored,
`coai-mcp --ask-local` from Ubuntu against the Windows engine returned `exit 0`, 249/142 tokens and
a valid findings object in 31 s. Plan: [PLAN_wsl_local_engine.md](PLAN_wsl_local_engine.md).

### A setting value this build cannot read is said out loud (2026-09-02)

`PanelSettings.Unrecognised` carries a sentence per setting whose VALUE this build does not
understand, written to the log at startup and returned by `providers`.

It exists because of a bug report that was not one: *"I set this and it still keeps asking me —
settings are not applied without a restart again."* They were applied. The file said
`COAI_ON_EXHAUSTED: good_enough`, nothing in the environment overrode it, and the reload watcher
worked — the running server was a build from the day before `good_enough` existed, so it read the
value, did not recognise it, and fell through to `Human`. Three hypotheses and twenty minutes went
into the settings file, the env precedence and the watcher, and one line of output would have ended
it immediately.

The fallback stays, because refusing to start over a value from a future panel would be worse. What
changed is that it is audible, and that the message names the likely cure — the panel and the server
version separately, so "the panel is newer than this server" is the first thing to check.

### The local runtime declares the card it needs (2026-09-03)

`LocalRuntime.Build` sets `ReviewerInvocation.SharedResource` to `EngineKey(endpoint)`, and that is
the whole of this half: the runtime knows which engine it is about to call, and the scheduler knows
how many reviewers one engine may have. `EngineKey` lower-cases the scheme, host and port and trims
the path, so one card cannot end up with two keys through two spellings of its address.

Nothing here opens a socket to decide it. A key is an identity, not a health check — the same
distinction the WSL work drew when it refused to probe for an engine
([PLAN_wsl_local_engine.md](PLAN_wsl_local_engine.md)).

Why it is measured rather than argued: three reviewers on one Ollama, one answered in 30.6 s and two
were cancelled at 590 s. See *One local engine serves one reviewer* in
[module_server.md](module_server.md).

### A Team server is a vendor like any other (2026-09-06)

`remote` is the second runtime that is not a CLI, and it is deliberately built on the shape `local`
already proved: the adapter emits a command line that launches **this binary** in a shim mode
(`--ask-remote`), and the shim does the HTTP. Nothing above the adapter learns that a reviewer ran on
somebody else's machine — the round, the scheduler, the ledger and the panel all see an ordinary
vendor. `LocalRuntime.SelfInvocation` answers the dotnet-host case for both and is reused, not copied.

Four things about it are not obvious from the shape:

- **Two clocks, and they are not the same one.** `--timeout-seconds` is how long the shim waits before
  it cancels and reports; `--vendor-timeout-seconds` is how long the VENDOR may take, which is what the
  server is told. The shim's is deliberately the shorter, so reaching it produces a sentence instead of
  the executor killing the process. Sending the first as the second asked the server for an
  eight-second review and got a `400` naming its allowed range — found by running it against a real
  server, not by a test.
- **A killed shim can still cancel its job — and something actually does it.** The executor kills an
  abandoned child, and a killed process runs no cleanup, so the polite `DELETE` on the way out never
  happens and the review runs to completion on the team's subscription for an answer nobody will
  collect. The shim writes a claim to a job file the moment the server accepts, and the executor calls
  `IReviewerRuntime.AbandonAsync` on **every** kill path — its own timeout, a cancellation the launcher
  reports (`ProcessResult.Cancelled`, its own `Cancelled` ending since story 3.2 of
  `research/PLAN_every_round_is_counted.md`), and a cancellation a launcher throws — which is where
  `RemoteRuntime` reads that claim and sends the `DELETE`. `AWithdrawnRemoteReviewer_StillSendsTheDelete`
  pins the reported branch: the one a withdrawal actually takes, and the one an early return would skip.

  The seam is on the interface with a `Task.CompletedTask` default, so no CLI adapter changed: a
  vendor process dies with its tree and has nothing to clean up. `ReviewerExecutor.LaunchAsync` is the
  one place every launch passes through, which is the only reason this could be wired once instead of
  in each adapter.

  Three details are load-bearing, and each is a mistake this made first:

  - **The claim is self-contained** — server, job id, and the path to the token that authenticates the
    cancellation. The parent resolves the adapter from a vendor row, which has no data directory in
    it, so a claim that could not authenticate itself would need something its only reader lacks.
  - **The claim is KEPT when the cancellation fails**, and forgotten only on success or a `404`. It
    was first deleted in a `finally`, so a laptop briefly offline at the wrong moment lost the job id
    for ever and the review ran to completion anyway — precisely the outcome the mechanism exists to
    prevent.
  - **A claim another process holds for an instant is still READ** (2026-09-24, issue #462).
    `ReadClaim` answered every `IOException` with `None`, so a scanner or indexer opening the claim just
    after it was renamed into place — the refusal `Replace` has always retried on the write side — made
    a claim that names its job read as one that names nothing, and `CancelAbandonedAsync` gave up. It is
    now `ReadClaimAsync(jobFile, ct)`: it retries that refusal (eight attempts, 10–30 ms × attempt,
    jittered — well under a second) with `Task.Delay` on the caller's token rather than blocking a pool
    thread, and still answers `None` at once for a missing file or one that is not a claim. "Missing" is
    the READ's `FileNotFoundException`, no longer `File.Exists`, which answers `false` for a file it was
    refused a look at — the very refusal being waited out. (The code round.)
  - **The cancellation carries `X-Coai-Contract`.** The server judges that header before it looks at
    the token and answers `426` without it, so the first version would have been refused by every
    server it was ever sent to: wired, and working on nothing.

- **The vendor budget is clamped to what the server accepts.** `POST /api/reviews` refuses anything
  outside 30..1800 seconds, so a person who set an eight-second reviewer timeout would have had every
  remote review answered `400` before it started — a configuration mistake rendered as a server error.
  Clamping beats refusing because the shim's own deadline still honours the shorter setting: the
  review is still abandoned when the person said, and only what the SERVER is told changes.
- **No `SharedResource`.** The server has its own queue and its own per-account exclusion, so a
  client-side semaphore would serialise reviews the server can run at once. The global and per-provider
  caps still apply, because those are about what this machine is willing to have in flight.
- **The long poll never asks for longer than what is left**, and every request is bounded by the
  review's own deadline rather than only by a fixed client timeout. Asking for the full 25 seconds
  with 6 to go meant a 6-second deadline took 26 seconds to notice; and a stalled server held each
  request for the client's 40 seconds, so a 10-second review could sit for 40 — long enough for the
  executor to kill it first, which is the case where the person sees nothing at all. The courtesy
  `DELETE` gets its own short budget for the same reason: it runs while somebody waits for the
  sentence after it.
- **A dropped poll is a blip; three in a row is an outage.** A long poll held open across a proxy or
  a laptop's wifi drops for reasons that have nothing to do with the review, and aborting on the first
  one abandoned reviews that were running perfectly.
- **A status this client cannot read stops the review instead of being waited out.** An unrecognised
  status used to fall through to "queued", so a terminal state from a newer server was read as "still
  waiting" and the shim polled a finished review until its own deadline, then reported it as too slow
  — a wrong sentence about the wrong thing.
- **Giving up has its own exit code.** It used to return the one for "unreachable" while printing
  "did not finish within 90s", so anybody reading the code rather than the text went to check their
  network for a problem whose cure is a longer timeout or more accounts.
- **The queue position is said while it still matters.** The shim used to say nothing at all until it
  finished or gave up, so the position was first mentioned in the sentence announcing the
  cancellation. It is now reported when it CHANGES — a line every second is the same silence with
  more scrolling.

### A failing server must not be polled harder than a healthy one (2026-09-06)

`RemoteProbe` caches a vendor's health for 60 s. The first draft cached a FAILURE for 15 s — which
inverts backoff: a server that is down gets asked four times as often as one that is up, and the
moment it comes under load is the moment every client starts polling it hardest. Raised twice on the
plan round, and the fix is that a failure now waits at least as long as a success and then doubles,
60 s → 10 min, cleared by one good answer.

Two details make the cache honest rather than merely cheap:

- **"Not signed in" is never cached.** It is a fact about a file on this machine, and it changes the
  instant somebody signs in. A cached one would leave the panel telling a person to sign in for a
  minute after they just did.
- **The token is part of the cache key**, as a hash. Otherwise the cure for a `401` appears not to
  work — a person signs in again and the panel keeps showing the rejection for up to ten minutes,
  so they sign in a third time.

The note a person reads comes from the server's own slot counts, which it had already computed for its
queue: *2 of 3 accounts ready* rather than "healthy", and — the distinction that decides who acts —
*all signed out* (the operator must do something) told apart from *all rate-limited* (they come back by
themselves). `401`, `403`, `426` and an outage are four different sentences for the same reason: one is
fixed by signing in again, one cannot be fixed by that person at all, one needs an update, and only the
last means the server is down.

### A token that could not be protected must not report success (2026-09-06)

`TeamServerAuth.WriteToken` sets the file owner-only and then **verifies** it, returning a sentence
when it is not. It first set the mode inside a swallowed `try`, so on a filesystem that ignores modes
— a CIFS mount, a container volume owned by another uid — sign-in reported success over a
world-readable bearer token, and anybody with an account on that machine could sign in as that person.
Three reviewers raised it, two of them as blocking.

Signing in still SUCCEEDS there, and that part is deliberate: refusing would strand anybody whose home
directory is on such a mount, over a machine they already share with the people who could read it.
What changed is that it can no longer happen silently. Windows reports owner-only — the Unix mode API
does not apply, the profile directory is already ACL-protected, and answering "no" would print a
warning on every Windows machine that nobody could act on.

A remote vendor never reaches the `--version` probe, and that arm is load-bearing rather than tidy: the
executable a remote vendor names is `coai-mcp` **itself**, so without it the probe would have run this
binary against itself and reported whatever it printed as a vendor's health.

### What counts as hopeless, and why it is only what was observed (2026-09-16, issue #165)

`Hopeless` was two words — *daily* and *exhausted* — taken from the one answer that had been measured
when it was written. On 2026-09-09 codex answered something else:

```
{"type":"error","message":"You’ve hit your usage limit. Upgrade to Pro … to purchase more."}
```

It contains neither word, so the scheduler waited it out. **Four reviewers of one code round failed
after 204.4, 212.6, 209.9 and 240.8 seconds — five attempts each, the whole ladder — and a plan round
spent 213 of its 213 seconds on a single reviewer.** The sentence was already known to `Phrases`,
whose own remark says codex *"says You’ve hit your usage limit — never rate limit, never 429"*: the
HIT list knew it and the HOPELESS list did not, which is the whole of the gap.

`Spent` is now `["daily", "exhausted", "hit your usage limit"]`, and **nothing goes in it that has not
been read off a real vendor answer.** The first draft also had *weekly limit*, *upgrade*, *purchase*,
*resets at* and *try again at*; the plan round removed all five and was right twice over. A bare
*upgrade* or *purchase* turns *"rate limit reached; upgrade to the paid plan for higher throughput"* —
a sales footer on a throttle that clears — into a reviewer nobody waits for; and *try again at 15:45*
is thirty seconds away at 15:44:30, inside the first rung. Both are guarded by negative tests.

**And the reason is now the terminal line rather than the first marked one.** A vendor that prints
`429 Too Many Requests` and then says the allowance is gone had the first line read as its reason, so
the scheduler was told a limit that cannot clear was worth waiting for. `Reason` makes two passes over
the marked lines, the hopeless one first. Only MARKED lines are considered, which a reviewer asked to
widen and which was declined: every phrase in `Spent` is itself matched by `Phrases`, so an unmarked
spent line cannot occur for anything observed, and scanning unmarked lines is exactly what would let
that sales footer reach the decision.

**What this deliberately does not do** is parse a stated wait and compare it against the deadline —
*retry after 20 seconds* against *retry after 3 hours*. That is the general form of the rule and it
would subsume the vocabulary; no sample of the string has been observed from a vendor this product
runs, and this file already records what writing a rule against an imagined string cost once.
*(Superseded in part 2026-10-11 — the next section: a stated RESET is now read and compared, on the observed agy line.)*

### A stated reset is never waited out locally (2026-10-11, stories 5.3b and 5.3c of `research/PLAN_every_round_is_counted.md`)

agy's verbatim refusal — *"Individual quota reached. Please upgrade your subscription to increase your limits. Resets in
88h49m9s."* — says none of `Spent`'s words, so a local agy row climbed the whole ladder, four launches each refused,
into a reset almost four days away (measured RED: `AgysResetDaysAway_IsNotRetried_OneLaunchAndTheRefusal`, *"Expected
launcher.Launched to be 1 … but found 4"*). Now the observed string IS a sample, and the rule above is taken in the
form it named:

```mermaid
flowchart LR
  R["RateLimited(reason)"] --> H{"RateLimit.Hopeless<br/>(Spent words)"}
  H -->|yes| X["no retry — Attempts = 1"]
  H -->|no| S{"RetryLadder.ResetOutlasts<br/>StatedReset(reason) − now<br/>beyond Remaining(elapsed, budget)?"}
  S -->|yes| X
  S -->|"no / nothing stated"| L["the ladder's next step<br/>(5 s, 30 s, 60 s, 120 s, jittered)"]
```

- **One parser.** `CooldownParser` moved from `src_server/src/Slots` to `Reviewers/CooldownParser.cs` (namespace
  `CoaiMcp.Runners.Reviewers`); the Team server parks a slot on `Until` from here, and the local half reads
  `StatedReset` — the same reading, minus the guess (`Until` falls back to a doubling 30 minutes, *weekly* to a day, a
  wait it cannot read to 5 h; `StatedReset` answers null for all of those). The #754 boundary rules come with it: a
  duration is read whole or not at all (`2h 30 minutes`, `2h, 30m`, `2h; 30m` err long), at most 14 days.
- **Only the ladder's decision changes.** `BoundedScheduler.Hopeless(limited, elapsed, budget)` =
  `RateLimit.Hopeless(reason) || RetryLadder.ResetOutlasts(reason, Remaining(elapsed, budget), clock.GetUtcNow())`.
  A stated reset inside the budget (`Resets in 2s` with a minute left) is still waited out by the ladder's own steps;
  a refusal that states no reset climbs exactly as before. The clock is `BoundedScheduler`'s new optional
  `TimeProvider` (a duration needs none; a clock-time form does).
- **Nothing is persisted.** No local park across rounds (E5's plan round): a local CLI's account can change under it
  (a re-login), and a parked row would then refuse a working account; what a park saves is one refusal launch per
  round. What-must-be-true item 7 reads *parked on the SERVER; locally never waited out, and shown*.
- **Shown.** `UsageLedger.Record` writes the reset on the LAST line of a turn that ended `RateLimited` — the trailing,
  defaulted `UsageEntry.ResetsUtc` (`O`, UTC), empty on every other line and on a refusal that stated no time — and
  the extension turns it into *quota out — resets in 89 h (Wed 04:49)* (`statedReset.ts`, module_extension.md).
  **Every local refusal carries it** (epic 5's code round): a consultation, a consultant check and a question row write
  through `RecordJob`'s LOCAL overload, which takes `resetsUtc` — `UsageLedger.StatedResetOf(final.Terminal, now)`,
  the one helper the reviewer path uses, reached through `ConsultantTurnBooks.StatedResetOf(final)`
  (`ConsultationFailed.ResetsUtc` carries it from the failed consultation turn to its row). An answer, an interrupted
  turn and a refusal that named no time write none. The Team server writes no `resetsUtc` on its own lines: its
  overload of `RecordJob` has no such parameter (both build their line through one `JobEntry`), because the server
  keeps the reset on the slot and says it in `/api/catalog` (module_team_server.md), so `UsageEntryDto` / `UsageLine`
  are not widened.
- **Seen from the shim.** `RemoteStatus` / `RemotePoll` read the server's new optional `waiting` field, and
  `RemoteAsk.QueuedMessage(server, position, waiting)` appends it to the queued progress line — *queued on the Team
  server at …, 0 ahead of it — every account is rate-limited; the first comes back at …* — whose stem `IsProgress`
  still recognises; an older server sends no field and the line is unchanged.

**A finding on the way, not acted on:** agy's SECOND stderr line, `AGY_ERROR: {"short_error":"RESOURCE_EXHAUSTED …`,
contains *exhausted*, so when it is present `RateLimit.Reason` picks it and `Hopeless` already answered true — the
ladder climbed only on the plain line. The consult fixture (`Resets in 33m52s`, `RESOURCE_EXHAUSTED`) is therefore
hopeless by words even though 34 minutes may lie inside a long budget; `ResetOutlasts` does not change that direction.

## A reviewer whose command was auto-denied is asked again, in the same conversation (2026-09-24, issue #504)

`agy` in headless `--mode plan` cannot ask a person whether `run_command` may run, so a reviewer that
decides to run one (`git diff … --stat`, `python3 -c …`) has it auto-denied — the stream's
`denied_actions`, stderr's *"no output produced — a tool required the "command" permission …"* — and the CLI
ENDS the turn with `status: SUCCESS` and an empty response. Measured on agy 1.2.10: `--sandbox` changes
nothing; a `settings.json` with `permissions.allow` in the workspace (`.agents/`, `.gemini/`, `.antigravity/`,
`.agy/`, `.jetski/`) is ignored; only the person's GLOBAL settings could allow a command, which this product
will not write, and `--dangerously-skip-permissions` would let a reviewer run anything. The ordinary repair —
a fresh launch — met the same denial.

`IReviewerRuntime.FollowUp(first, transcript)` (default null) is a second launch that CONTINUES the first.
`AntigravityRuntime.FollowUp` answers it when `AntigravityStream.WasDenied` and the `init` event names a
`conversation_id`: the first launch's arguments unchanged (read-only mode, schema, model, workspace) plus
`--conversation <id>`, with one NDJSON message on stdin (`NoCommands`: commands are unavailable, do not call
`run_command`, answer now). `ReviewerExecutor.RunAsync` makes its ONE second launch
`first.Adapter?.FollowUp(first, transcript) ?? repair`, inside the same remaining deadline, billed like any
repair; its answer is parsed like any repair's. On the real CLI the continued conversation answered with the
schema's JSON in turn 2. A Team-server reviewer is not covered — its conversation lives on the server (#515).

## A CONSULTANT whose permission was denied is continued once too (2026-10-02)

The #504 fix above never reached a consultation: `ConsultationTurnRunner.RunAsync` called
`ReviewerExecutor.LaunchAsync`, which makes exactly one launch, so an antigravity consultant that reached for
`run_command` ended EMPTY and the caller was told to sharpen its problem (twice, on 2026-10-02, with the
transcripts kept). Reusing the reviewer's `FollowUp` as it was would have been wrong twice: its `NoCommands`
asks for the schema's JSON, and it APPENDED `--conversation`, which a resumed consultation turn already
carries.

- **`AntigravityStream.Continue(first, conversation, message)`** is the one way to continue a conversation:
  it REPLACES an existing `--conversation` value or appends the flag, and swaps stdin. It checks what it
  writes where it writes it: the id must pass `ConsultantHandle.IsWellFormed` (a `--x` would read as a flag)
  and the argv it returns must pass `ConsultantLaunches.MustCarryNoLineBreak`; a violation throws
  `ArgumentException` — a contract violation, as `MustBeLaunchable` treats a handle. The reviewer's
  `FollowUp` calls it with its unchanged `NoCommands` after asking `IsWellFormed` itself (an id that check
  refuses gets no follow-up, so no exception reaches the executor's failure path) — its argv has no
  `--conversation`, so its bytes did not move (`ADeniedCommandIsAskedAgainTests` unchanged).
- **`AntigravityStream.DeniedActions(stdout, stderr)`** reads the permission ACTION words out of
  `result.denied_actions` (parsed as JSON; only `^[a-z][a-z_]{0,39}$` words, since the word is put into text
  the model reads) and out of the stderr `auto-denied` sentence — stderr only, because stdout carries the
  model's own tool parameters. A step's `state` is never a signal: a denied step reported `DONE` in the
  measurements. `WasDenied` is untouched, for the reviewer.
- **`IConsultantRuntime`** gained defaulted `FollowUp(first, launched)`, `DeniedActions(launched)` and
  `Toolbox`. `AntigravityConsultant` offers a follow-up only when a permission on the ALLOWLIST was denied
  and its own `ReadHandle` names the conversation; whether the launch answered is `ConsultantTurn`'s
  question alone. The allowlist is `AntigravityFollowUps.For`: `command` gets the measured text —
  *"…run_command was denied and will stay denied. Do not call it again, and do not plan, schedule or
  delegate the work. Read the files you need with view_file, then answer now, in plain prose…"* — and
  `read_file` / `read_url` the same shape naming the permission (not measured). ANY other word
  (`write_file`, `mcp`, …) gets no follow-up and the turn ends on its empty answer: a word earns a follow-up
  by being measured, not by being seen.
- **`ConsultantTurn.RunAsync`** makes one launch or two, never three. The second only when the first
  answered nothing AND a follow-up is offered AND the launch budget has time left AND the tree is still
  clean (the service's `changesSoFar` re-snapshots through the filesystem invariant) AND time STILL remains
  once that snapshot is done — the remainder is measured again after it, and a zero remainder spawns
  nothing (`ReviewerExecutor.NoRepairToRun`'s rule for the repair). The follow-up's timeout is
  `RetryLadder.Lesser(left, next)` — the lesser of what remains and its own, the ONE copy of that arithmetic,
  which the reviewer's repair now calls too — so the LAUNCHER kills a hung follow-up before the turn's own
  `ConsultationDeadline` (T + T/4) does, and the turn stays resumable. `ConsultantTurnResult` is
  `Launches` (one or two — the same shape the service's failure path collects through `landed`, read by the
  same `SurvivingHandle` / `UsageOf`; `Final` and `FollowedUp` derive from it), `ChangesBeforeFollowUp`
  (`Breached` is that list being non-empty — the service reports a breach from THESE changes and takes no
  second snapshot; any other turn gets the final comparison), `SurvivingHandle` (the last launch that named
  one — a killed follow-up does not lose the conversation) and `TurnUsage`.
- **Three callers since 2026-10-07**: the stuck consultation, the consultant card's ✓ Check, and a question row
  (`QuestionRowLaunch.TurnAsync`, `research/PLAN_a_question_row_on_agy_is_continued_once.md`) — whose `changesSoFar` is the
  question fan-out's comparison over its watched disk roots, and which writes ONE ledger line per turn (not per launch;
  kind `question`, role `question`, stage `Question`) at `UsageOf` over the launches `landed` handed back, its whole
  `Usage` (cached count and markers included), `interrupted` when the turn threw. `QuestionResolution.For` and
  `RowAdmission.Admitted.Runtime` are typed `IConsultantRuntime`, which every arm already returned, so a row has no other
  road. Before that a question row launched once, so an antigravity `question-disk` row whose
  `run_command` was denied ended "answered nothing" (empty 11 of 11 measured; continued, it answered on Windows 6 of 6 in the follow-up runs (a scratch harness and the probe) and 3 of 3 through the product, in WSL 0 of 3 by the probe and 1 of 3 through the product —
  [RESULTS_agy_question_row_follow_up.md](RESULTS_agy_question_row_follow_up.md)). `ConsultFailures.EmptyOf` is the
  silent launch's sentence WITHOUT the adapter's refusal reading, for a turn that was never continued.
- **Billing.** `ConsultationUsage.OfTwoLaunches(cumulative, first, second)`: antigravity reports usage per
  CONVERSATION, so a two-launch turn is the field-wise MAXIMUM of the two reports (a timed-out follow-up
  reports `Usage.None` and must not erase the first launch's tokens); any other vendor, the sum. The
  service's `ThisTurnsShare` — which subtracts the conversation's earlier turns, now
  `ConsultationBilling.ThisTurnsShare` — runs on EVERY path that records usage (tree-changed, empty,
  terminal, deadline, success), not only on success; and the caller's answer reports that same share
  (`ConsultationBilling.ReplyCost`), where it used to report the turn's whole usage — invisible through any
  shipped vendor, since antigravity reports no money, so it is a unit test (`ConsultationBillingTests`).
- **The prompt.** `ConsultantPromptInput.Toolbox`, under "## What you have", from the adapter of the
  record's frozen runtime: for antigravity, that `view_file` is its only read tool (agy 1.5.9 offers it as `read_file`; the wording was kept — research/RESULTS_agy_read_file.md) and shell commands are
  refused automatically. Measured: in `--mode plan` the model does NOT have `grep_search`, `find_by_name` or
  `list_dir`, although `init` declares them ([RESULTS_agy_consult_follow_up.md](RESULTS_agy_consult_follow_up.md)).
  `ConsultationTurn.FollowedUp` records a turn that needed the second launch.

Measured before it was built (agy 1.2.15, Windows and WSL): the prose follow-up answered **6 of 6** without
reaching for the shell again. What the turn's FAILURES are called, and what the caller and the panel are told,
is the section below — epic 2 of [PLAN_the_consultant_works_on_every_vendor.md](PLAN_the_consultant_works_on_every_vendor.md).

## A failed consultation turn is classified, and its evidence is bounded (2026-10-02, epic 2)

Epic 2 of [PLAN_the_consultant_works_on_every_vendor.md](PLAN_the_consultant_works_on_every_vendor.md).
The runners' half: the classification and the evidence. The record, the database, the health files and the
give-back are the server's half ([module_server.md](module_server.md)).

- **`ConsultFailure`** (`runners/Consultation/ConsultFailure.cs`) is a closed record hierarchy, one case per
  thing a person would do differently: `command-denied`, `read-denied`, `empty`, `quota`, `rate-limited`,
  `vendor-refused`, `cli-not-found`, `timeout`, `deadline`, `exit`, `tree-changed`, `conversation-dropped`,
  `record-failed`, `cancelled`. Each carries its `What(vendor)` and its `Cure`, so the sentence and the remedy
  cannot be written apart again; `GivesTheCallBack` (every kind but `cancelled` and `tree-changed`) and
  `DoNotRetry` (`command-denied`, `empty`) are properties of the case. `ConsultFailureKinds` holds the words;
  `shared/consult-failure-kinds.json` is the vocabulary both halves of the product hold, and
  `ConsultFailureTests` compares it with the cases and the constants BY REFLECTION.
- **`ConsultFailures.Classify(consultant, final, runtime)`** reads the launch the turn stands on with what
  already reads a vendor's words: the executor's `ReviewerOutcome` (`NotStarted` → `cli-not-found` with
  `VendorDiagnosis.InstallCure`; `TimedOut` → `timeout`, or `cancelled` when the launch's new `Cancelled` flag —
  `ProcessResult.Cancelled`, read off `ReviewerLaunch.Process` — says the caller's token killed it (since epic
  2's review the SERVICE decides that from the tokens' state and passes it in as `killedAs`: the launcher flags
  `Cancelled` for the linked turn token, so the launch alone cannot tell caller from deadline);
  `RateLimited` → `quota` / `rate-limited` by `RateLimit.Hopeless`; `NonZeroExit` → the diagnosis), the
  ADAPTER's own reading of a clean empty exit (`IConsultantRuntime.SilentFailure(launched, unexplained)`, since the
  whole-branch review of 2026-10-03, F — it read agy's words for every vendor before): antigravity maps `command` →
  `command-denied` and `read_file`/`read_url` → `read-denied` (`AntigravityFollowUps.Failure`, the same allowlist its
  follow-up answers from); claude maps a refused `Read`/`Glob`/`Grep` in its envelope's `permission_denials` →
  `read-denied` naming the tool (never `command-denied`: it is offered no shell, and that kind's sentence describes agy's
  follow-up); every other vendor says nothing, and the answer is `empty` with `ReviewerExecutor.Complaint` — read from
  the kept transcript, or from the process's own stderr when there is none), and `DroppedTheConversation`. An ending that is no exit
  (`Unparseable`, `StoodDown`) is `empty` with its description, never an invented "exit 0". Every word taken
  from the vendor goes through `Redaction.SafeText` (`ConsultFailures.Safe`) before it is part of a failure.
  `Transient` (`timeout`, `rate-limited`, `deadline`, `record-failed`) is what may be resumed, and `DoNotRetry`
  is every kind that is neither transient nor `tree-changed` / `cancelled`. `InvitesAReframedAsk` (`command-denied`,
  `empty`) marks the two whose cure is to ask differently, so the caller is told a NEW consult naming the files is the
  move instead of "do not retry" (the whole-branch review, M); the timeout's cure names *Reviewer timeout, minutes* on
  the Limits tab, where the panel shows it. `ConsultFailures.InstallCureFor(runtime)` is public now, for the claude
  refusal below.
  The agy quota stream (`AGY_ERROR … RESOURCE_EXHAUSTED (code 429): Individual quota reached`, exit 3) reads as
  `quota`.
- **`VendorDiagnosis`** gained a `DiagnosisKind` column and `Classify(text)` returning `Diagnosis(Kind, Cure)`;
  `For(text)` is now `Classify(text)?.Cure` — the same table in the same order, so a cure and a classification
  cannot drift. One row was added: `unknown option` (claude 2.1.197 refusing `--restricted`, measured
  2026-10-02) → `UnknownOption`, "update the CLI" — which a reviewer meeting that sentence now reads too.
  `NotOnPath` classifies as `cli-not-found`; every other kind as `vendor-refused`.
- **`EvidenceFile.Keep(directory, fileName, text, failed)`** (`runners/Files/EvidenceFile.cs`) is the reviewers'
  `KeepIn`/`Bounded`/`Discard`, extracted: written through `AtomicFile` (a GUID temp moved over the name, the
  temp removed when the move fails — `AtomicFile` gained that cleanup and an optional sharing retry), capped at
  64 KB, never fatal, and answering `string.Empty` rather than null when nothing was kept. `ReviewerExecutor.KeepIn` calls it with the same name and note as before; the consultation's
  `KeepEvidence` — which wrote unbounded and non-atomically — calls it too, now for every failed launch with a
  transcript, not only an empty answer.
- **`AtomicFile` after E3 S4 (C18's product side, 2026-10-20).** The move's retry covers the refusal Windows really gives: a move over a file another handle holds open
  throws `UnauthorizedAccessException` (HResult 0x80070005, measured for EVERY share mode of the holder), not `IOException`, so the old
  `catch (IOException)` never retried the case its own remark documented. It now retries `IOException or UnauthorizedAccessException` inside the window
  `AtomicFile.SharingRetry` (500 ms, the ONE constant; `ConsultHealthPaths.SharingRetry` points at it), measured on the **monotonic clock**
  (`TimeProvider.GetTimestamp`/`GetElapsedTime`), not `DateTime.UtcNow`: a stepped wall clock cannot stretch or cut it. The window is a tolerance, not a guarantee —
  a holder that never lets go fails the write after it, the ORIGINAL bytes survive and the temp file is removed; a persistent ACL denial is thrown, not worked
  round. The three callers that pass a window (`ConsultantsFile`, `ConsultCheckState`, `ConsultHealth`) gain the retry; the callers with window zero still try once.
  The seam is `internal sealed record AtomicSeams` (`Clock`, `Pause`, `LivenessOf`, `WriteText`, `AfterTemp`) on an `internal` `Write` overload.
  **The temp name carries the writer's pid** — `<record>.<pid>.<guid>.tmp` — and **a write first removes the orphans of ITS OWN record**: temp files named exactly
  so, older than one hour (`OrphanAge`, by the clock's UTC) AND whose writer is PROVEN gone: **a file is removed only when `ProcessLiveness.Check(pid) is Liveness.Gone`**
  (`ProcessLiveness` moved here from `CoaiMcp.Server` because this layer cannot reference the server — moved, never copied). `Check` is a three-answer check:
  `ArgumentException` (no process has that id) or an exited process = `Gone`; `Win32Exception` (not ours to open), `NotSupportedException` and a pid of 0 or less =
  `Unknown`; a running process = `Alive`. `Alive` and `Unknown` keep the file. Never another record's, never a fresh one, never one without a pid in its name, never a live
  writer's (a writer suspended after its temp file keeps it, and its move still lands); best effort, a failure to remove is ignored and tried again on the next write.
  `ProcessLiveness.IsAlive` is `Check(pid) is Alive` — the sweeps' two-state answer is unchanged, one class, one place. **The narrow limit (decided, no behaviour change):**
  a pid in ANOTHER pid namespace is not `Unknown` — on Linux that process is invisible, `GetProcessById` throws `ArgumentException` and the answer is `Gone` — so two pid
  namespaces sharing one data folder (a container and its host) can see a live writer's aged temp file removed by the other; that writer's move then fails loudly and the
  record it was replacing stays whole. A reused pid on the same machine keeps the file: a leak, never a deletion.
  `AtomicJson.WriteUnderTurn` (`Escalations.cs`) writes through it, so `AtomicFile`'s list of open-coded copies is three now
  (`ConsultSchemaFile`, `RemoteRuntime`, `ArtifactStore`); `SessionStore.Write` writes through it too since E3 S5 (its ten-attempt `MoveOverExisting` loop was removed, not extracted), and the seam gained `WriteText` (fail the temp write half way).
  **A new caller since E6.S1:** `RoundCountsSnapshot.TryWrite` (`src_mcp/src/Store/RoundCountsSnapshot.cs`) writes `round-counts-snapshot.json` through it with `SharingRetry`, after every
  round — the file the OTHER side's counter reads across the WSL boundary, which is why a reader must never see half of it (`todo/PLAN_the_round_counter_tail_E6.md` §4.1–4.3). The caller
  reaches the seams through an `Action<string,string>` of its own (as `SessionStore` does), because `AtomicSeams` is internal to this assembly; `RoundCountsSnapshotTests.TheDefaultWriter_IsTheAtomicOne`
  pins that the default writer IS this class (only it removes a dead writer's orphan temp).
  `MoveOver` catches `IOException` and `UnauthorizedAccessException` explicitly. Tests: `AMoveOverAHeldFileIsRetriedTests`, `AnOrphanTempFileIsRemovedByItsRecordsNextWriteTests`.
- **`FilesystemInvariant.SnapshotAsync`** throws `OperationCanceledException` for a cancelled token. The
  launcher never throws on cancellation (it reports `TimedOut: true, Cancelled: true`), so a `git status` killed
  by the turn's deadline surfaced as a `ContextException` and the turn said "the answer could not be recorded";
  and a token already cancelled still ran git. Now the service's arms decide by the token's state: the
  caller's cancellation → `cancelled`, the turn's own deadline → `deadline`.

## The claude consultant is confined by an allowlist, and every limitation says where it was measured (2026-10-03, epic 3)

Epic 3 of [PLAN_the_consultant_works_on_every_vendor.md](PLAN_the_consultant_works_on_every_vendor.md),
E3.2 and E3.3; E3.1 is the measurement, [RESULTS_claude_consultant_confinement.md](RESULTS_claude_consultant_confinement.md).

**The claude consultant's argv, chosen by the installed CLI.** The deny-list (`--disallowedTools Edit Write
NotebookEdit Bash WebFetch WebSearch Task Agent`) is gone: it never named PowerShell, and on Windows it leaked a
canary outside the repository 6 of 6 while offering the user's whole tool set (2026-10-01,
`RESULTS_question_consultant_capabilities.md` on branch `feat/question-consultant`). `ClaudeConsultant.Build` now
sends exactly

```
-p --output-format json --permission-mode plan [--restricted] --tools Read,Glob,Grep --strict-mcp-config --add-dir <repo> [--resume <h>] [--model <m>]
```

`--tools` takes ONE argument, `Read,Glob,Grep` — an allowlist, so a shell, an edit tool, the network or a
sub-agent is absent rather than denied. `--restricted` (it confines the file tools to the working directories
and `--add-dir`) is sent only when the installed CLI declares it: Windows 2.1.258 was confined 9 of 9 with it,
fresh and resumed, sign-in intact; WSL 2.1.197 refuses any launch carrying it (`error: unknown option
'--restricted'`, exit 1). Without it the allowlist held 9 of 9 in WSL but leaked on Windows on 2026-10-01, so it is
never called confinement. The golden argv tests (`ClaudeConsultantArgvTests`, supported/unsupported × fresh,
resumed, model) assert what is SENT; the evidence of effect is the committed probe,
`scripts/probe-claude-consultant-confinement.mjs`. The claude REVIEWER (`ClaudeRuntime`) did not change — its own
allowlist is [PLAN_the_claude_reviewer_is_confined_by_an_allowlist.md](../todo/PLAN_the_claude_reviewer_is_confined_by_an_allowlist.md).

- **`ClaudeCapability`** (`runners/Reviewers/ClaudeCapability.cs`, a record `(RestrictedSupport Support, string
  Reason, bool CouldNotStart = false)`). Since the whole-branch review (L): a help the launcher cut short (`Truncated`)
  is `Unknown` before anything is read from it — fail closed, a `--restricted` line further down is simply not in the
  head — and an executable that could not be STARTED is `Unknown` with `CouldNotStart`, which
  `ClaudeConsultant.PrepareAsync` refuses as `cli-not-found` with the install cure rather than `vendor-refused`. `ProbeAsync(launcher, executable, workingDirectory, ct)` — the one public probe — runs `<claude> --help`
  through the shared `ProcessLauncher` under a 10 s `ProbeTimeout` (the launcher kills the tree past it) and keeps
  **three answers apart** (epic 3's code round, security): `Declared` (the help came back and lists the flag),
  `NotDeclared` (it came back without it), `Unknown` (a timeout, a non-zero exit, an empty help, or a CLI that
  could not be started — `Win32Exception`, `IOException`, `InvalidOperationException`, as `VendorProbe`). The first
  build read every failure as "no", which LAUNCHED the consultant without `--restricted` — so a hung help on a
  claude that has the flag ran an unconfined consultant. `Unknown` is asked ONCE more; a second `Unknown` refuses
  the turn (below). The caller's cancellation is rethrown, never read as an answer. `Unprobed` is the fourth state:
  nobody asked. `RestrictedIn(helpText)` is the pure parse: ANSI colour is stripped first (a CLI forced into colour
  prints `\e[36m--restricted\e[39m`); a line counts only in the option column format — option tokens and value
  placeholders, then two or more spaces before the description, or nothing after them (a header whose description
  wraps below) — at an option's indentation (under column 8: commander wraps descriptions at column 40, and
  2.1.258's own table has a continuation line BEGINNING `--tools names them, …`); EVERY long name on the line is read
  (`--sandbox, --restricted`); and a declaration with a REQUIRED value (`--restricted <mode>`,
  `--restricted=<mode>`) is NOT support — sent bare before `--tools`, it would swallow `--tools` as its value. So prose,
  `--restricted-mode` and a value-taking flag all read as not declared. **Asked on every turn, never cached** (risk
  consultation 264fbcf2, 2026-10-03): a long-lived server's remembered answer survives an in-place upgrade of the
  CLI; measured cost 0.26–0.86 s on Windows and 0.35–0.49 s in WSL. In `Reviewers` rather than `Consultation`
  because the reviewer plan reuses it. The two real help texts are fixtures
  (`tests/fixtures/claude/help-2.1.258-windows.txt`, `help-2.1.197-wsl.txt`); the coloured cases colour those.
- **The seam.** `ReviewerSettings.ClaudeCli` carries the fact into `Build`, which stays pure — a field on the shared
  settings rather than on `ConsultantLaunch`, because the reviewer's `ClaudeRuntime.Build` takes `ReviewerSettings`
  and will read the same field; `Dialect` and `Price` are the precedent for vendor-specific launch data there. It
  defaults to `Unprobed`, which `ClaudeConsultant.Build` REFUSES with an `ArgumentException` (as
  `MustBeLaunchable` refuses a malformed handle), and so does `Unknown`: a call site that builds a claude consultant
  without preparing it fails in its first test instead of shipping an unconfined argv — the guard caught two test
  call sites on the day it landed. `IConsultantRuntime.PrepareAsync(launch, launcher, ct)` is a defaulted member
  returning `ConsultantPreparation.Ready(launch, "", "")`; `ClaudeConsultant` overrides it to probe its CLI (the same
  `Executable(settings)` the launch uses, so the two cannot be different programs) and answers
  `Ready(launch, qualifier, "qualifier: reason")` for `Declared`/`NotDeclared` and
  `Refused(VendorRefused(reason, NoAnswerCure))` for `Unknown`. The service calls `PrepareAsync` for EVERY consultant
  just before `Build` (`ConsultationTurnRunner.RunAsync`) — no branch on the vendor in a file already past the
  ceiling, and E4's Check reuses the same seam.
- **A refusal before the launch.** `RefusedBeforeTheLaunch` applies `ConsultationFailing.BeforeTheLaunch` (a
  non-transient `vendor-refused`, so the consultation ENDS, as every non-transient failure does since epic 2) through
  the ordinary failure path — record, give-back, ledger, health file, answer — with the cure *"claude --help did not
  answer, so coai cannot tell whether --restricted is supported and will not launch it unconfined — check the CLI
  (`claude --help`) or choose another consultant"*, logged at Warning. Nothing is launched and nothing is billed.
- **What was SENT is recorded.** `Ready.Confinement` (`restricted` / `no-restricted` for claude, empty for every
  other vendor) is put on the `asking` record as `ConsultationRecord.Confinement`, so every ending derived from it
  carries it; an answered turn copies it into `ConsultationTurn.Confinement`, and both health files
  (`ConsultHealthAnswer`, `ConsultHealthFailure`) carry it. A refusal records it empty — nothing was sent. E4 shows
  this word rather than its own fresh probe, because a claude upgraded since the turn would otherwise be credited
  with a confinement that turn never had. Every turn's `qualifier: reason` is logged at Information.
- **A claude that still refuses** — a shim resolving to another install, a downgrade between the probe and the
  launch — fails with `unknown option`, which epic 2's `VendorDiagnosis` row already classifies `vendor-refused`
  with "update the CLI" (`ConsultOnClaudeScenarioTests`).

**The limitations, as data.** `shared/consultant-limitations.json`, embedded in `CoaiMcp.Runners`
(`CoaiMcp.Runners.consultant-limitations.json`) and read through a source-generated context
(`ConsultantLimitationsJson`) — no reflection for the AOT trimmer. One row per runtime × platform
(`windows|linux|wsl|macos`), for claude also per capability (`restricted` / `no-restricted`), each with a
`standing` (`confined|unconfined|default-deny|unmeasured`), an English `text`, and EXACTLY one of `measured`
{date, cliVersion, cells, document} or `source` (why we believe a row nobody measured here). Antigravity rows
carry `settingsPath` (`%USERPROFILE%\.gemini\antigravity-cli\settings.json` on Windows,
`~/.gemini/antigravity-cli/settings.json` on Linux/WSL), and the Linux and WSL rows alone carry `snippet` — the
`command(git grep)` prefix rule measured to work there, with the warning that a prefix rule is not read-only
([RESULTS_agy_allow_rule.md](RESULTS_agy_allow_rule.md)); on Windows agy honoured only exact command lines.
`ConsultantLimitations` (`runners/Consultation/ConsultantLimitations.cs`) fails CLOSED: a missing resource, an
unknown platform/standing/capability or a row with neither or both kinds of evidence throws on first use, naming
the row and what is legal. `Lookup(host, runtime, capability = "")` is pure over the table and takes a qualifier
WORD, decoupled from `ClaudeCapability` (epic 3's code round) so no other runtime's caller has to invent a claude
value and a caller holding a turn's RECORDED confinement passes that word; a claude overload passes
`ClaudeCapability.Qualifier`. It answers the row for that runtime ON THAT PLATFORM whose capability is empty or
matches — so a claude without `--restricted` gets the not-confined row on Windows too, never the 9-of-9 row measured
with the flag — else a synthesized `unmeasured` row; an empty word (a claude nobody could probe) matches no claude
row. No platform inherits another's row; `HostKind.Other` and an unknown runtime are `unmeasured`. The rows the
plan named are all there: codex unconfined (Windows measured, Linux/WSL from openai/codex#7657, macOS
unmeasured), claude by capability — the Windows `restricted` row saying it was measured on 2.1.258 with its default
model, the Windows `no-restricted` row a `source` (an inference from 2.1.258 run without the flag, not a measurement
of a claude that lacks it) — antigravity default-deny (Linux measured in WSL2 Ubuntu, said in its cells), local and
api confined by construction. E4's `--consultants` is the first reader.

**`HostKind`** (`runners/Platform/HostKind.cs`, namespace `CoaiMcp.Runners.Platform` — moved out of `Reviewers`
in the code round): `Windows | Linux | Wsl | MacOs | Other`, from
`OperatingSystem` and `VendorDiagnosis.OnWsl` through the pure `HostKinds.Of(windows, linux, macOs, wsl)`;
`HostKinds.Word` is the spelling. `ConsultHealth.Side()` now delegates to it, so a health file and the limitation
beside it name one platform; a platform that is none of the four reads `other` (it used to fall through to
`linux`).

**The Linux agy path.** `AntigravityStream.InstalledExecutable` delegates to the pure
`InstalledExecutableFor(host, localAppData, home, pathVariable, exists)`: `%LOCALAPPDATA%\agy\bin\agy.exe` on
Windows (as before); on Linux and WSL an `agy` the PATH already has WINS (bare `agy`, found by the new
`ExecutableResolver.OnPosixPath(command, path, exists)` — `:`/`/`-separated whatever the host, empty entries
skipped), and only a PATH with none falls back to `$HOME/.local/bin/agy` when it exists — where `install.sh` puts
it, and the binary every WSL measurement ran; so a server whose PATH lacks `~/.local/bin` no longer fails to start
an `agy` that is right there, and the person's own install is never overridden by a stale one — and bare `agy`
otherwise, macOS included (nothing here has run agy on a Mac).

## The consultant's health is read and checked — the runners' half (2026-10-03, epic 4)

Epic 4 of [PLAN_the_consultant_works_on_every_vendor.md](PLAN_the_consultant_works_on_every_vendor.md)
built two one-shot modes in the server, `--consultants` and `--check-consultant` ([module_server.md](module_server.md),
*The consultant's health, read and checked*). What they needed from this library:

- **`ClaudeConsultant.DeniedActions` and `Denials`** — the claude twin of the antigravity adapter's: each entry of the
  JSON envelope's top-level `permission_denials`, its `tool_name` (`Read`, `Glob`…) kept as claude spells it and — new
  in epic 4's code round, `IConsultantRuntime.Denials` returning `DeniedAction(Action, Target)` — what the refused tool
  was asked for (`tool_input.file_path`, `path` or `pattern`), so the check counts a refusal as the canary's only when it
  names the canary. Read from that field and nowhere else — the `result` is the model speaking, and a model quoting the
  field name has refused nothing; a torn envelope (a killed turn) and stderr are no record. The default `Denials` wraps
  `DeniedActions` with empty targets, which is agy's case (its `denied_actions` carry no input) and the check's
  `denied-by-cli-unattributed`. Since the whole-branch review (F) an empty claude turn whose envelope refused a read
  tool classifies `read-denied` (`ClaudeConsultant.SilentFailure`); one that refused nothing is `empty` as before
  (`ClaudeConsultantDeniedActionsTests`). `ClaudeConsultant.CapabilityExecutable` is the one copy of the executable its
  `--help` is asked of — the survey asks the adapter instead of keeping its own.
- **`HeldFile`** (`runners/Files/HeldFile.cs`) — the cross-process lock primitive, EXTRACTED: a file held open with
  `FileShare.None`. `Take` answers a closed `Hold` — `Taken(stream)`, `Busy` (somebody holds it), `Unusable(cause)` (no
  access, a directory in its place, no directory) — because "busy" and "cannot open" are different facts: the check
  answered `already-checking` for a lock it could never take until epic 4's code round. `TryHold` keeps the old
  null-for-both for its three older callers, which treat both as "not now"; `IsHeld` is unchanged; `Probe` answers
  `Free` / `Held` / `Unknown` for a reader that must not read "cannot open" as "held"; `TakeWithin` waits out a reader's
  momentary probe while the file is merely busy. `EngineLease`, `SessionTurn` and the server's `RepositoryLock` each held
  their own copy of that open and its two catches; they now call this, and the consultant check's lock is built on it
  rather than as a fourth copy. Its header states the residual: on Unix .NET implements `FileShare.None` as an advisory
  `flock` — honoured between .NET processes, not across the WSL/Windows 9P boundary.
- **`FolderLock`** (`runners/Files/FolderLock.cs`) — the sweep's keep-test for a folder whose owner holds a lock file in it, EXTRACTED
  from `VibeHomes.SweepOneShot` when a question row's scratch needed the same (D8 of `research/PLAN_vibe_reads_a_folder_of_repositories.md`):
  `RemoveIfFree(folder, lockName, delete)` — or, with a step to ask under the lock, `RemoveIfFree(folder, lockName, delete, ready)` (two
  overloads; the step is never a nullable callback) — takes the lock or answers false with nothing touched, empties the folder around the
  lock, lets go, removes the folder. The caller asks its own age first, because taking the lock creates the file and moves the
  folder's time. Used by the one-shot Vibe homes (`VibeHomes`, the age being the newest write below the folder) and by
  `PanelService.DeleteIfDue` for `coai-question-*` (the age being the folder's last write). `GitScratch.DeleteEntry` is public for it:
  it takes a FILE as well as a folder, which `DeleteEvenIfReadOnly` (a directory's deleter) refuses. **Known limit:** `HomeIo.Real.Delete`
  (the deleter `VibeHomes.SweepOneShot` hands to `FolderLock`) is still `DeleteEvenIfReadOnly`, so a FILE at the top level of a one-shot
  Vibe home would make that sweep fail on it; today a one-shot home holds only folders, and nothing observable depends on it.
- **`GitScratch.DeleteEvenIfReadOnly`** (`runners/Files/GitScratch.cs`) — moved out of `PanelService` (git marks
  object files read-only, and `Directory.Delete` refuses them); the check deletes and sweeps its scratch repositories
  with it.
- **Junctions and link-safe disposal** (`runners/Files/Junctions.cs`, `LinkTargetLostException.cs`; E4.1 of
  `todo/PLAN_vibe_and_kimi_runtimes_E4.md`). `Junctions.Make(host, link, target)` makes a directory junction from an owned
  home to the person's folder by `DeviceIoControl(FSCTL_SET_REPARSE_POINT)` over a hand-laid `REPARSE_DATA_BUFFER` (the
  `CreateFileW` import is `HandleRead`'s, shared) — no `cmd.exe`, no quoting of the person's profile path, no privilege; its
  bytes equal `mklink /J`'s (`fsutil reparsepoint query`, compared by a test). `Refusal` answers first, and `Make` then reads
  the link back (`Target`, one level, never chased; `SameFolder` ignores case and a trailing separator) and removes a link that
  reads back as anything else. Refused before anything is made: any host but Windows (the D18 sentence), a target that is not a
  local `X:/` path on a non-network drive (UNC, `wsl$`, device paths, relative, a mapped drive), longer than the reparse
  buffer can hold (about 4 090 characters — the 16 KiB bound, checked by arithmetic before any disk access), missing or a file,
  itself a link, or a link path that already exists. A failed call removes the empty folder it made, and says so when it cannot.
  `GitScratch.DeleteEvenIfReadOnly` deletes a folder's links first, reads the entry names of a link's target through its own
  reparse data before and after the unlink — **only when `Junctions.IsLocal` says the target is on a local drive** (reading a
  share connects out, and Windows sends NTLM; reading a mapped drive waits out the SMB timeout) — and a name still gone after
  one re-listing 200 ms later (a Kimi refresh rotates a file by temp file and rename) throws `LinkTargetLostException` (an
  `IOException`) naming it: the walk stops there and nothing more is deleted. A link pointing at its own parent does not count
  its own name. Callers: the six-hour sweep (`PanelService.PruneOldScratchDirs`, new `warn`; `SweepOne`) and the question row's
  scratch (`QuestionRowLaunch.RemoveScratch`) now say it; D20's consultant home sweep already warns on any `IOException` and
  now deletes a conversation folder's files last, so a stopped deletion leaves the folder still its own; the tests' `TempDir`
  re-throws it (a re-throw inside an unwinding `using` hides the original failure). This check is the SECOND belt:
  `KimiHome.Dispose` (E4.2) unlinks `credentials` first where the caller knows it holds a Kimi home. **Stated limit** (risk
  consultation 7de9430b, 2026-10-15): the deleter's link checks are path checks at one moment — a directory swapped for a
  junction between `IsLink(dir)` and the enumeration can still be entered; closing it needs handle-based deletion
  (`FILE_FLAG_OPEN_REPARSE_POINT`), out of this story, and a same-user process able to swap folders in coai's scratch could
  equally touch the credentials directly.
  **Shell and decisions are two files (PR #817's Sonar round, 2026-10-16; the method of `PrivateFolder`'s `IFolderShell`).** `Junctions.cs`
  holds every decision and every sentence; what only Windows can answer sits behind `IJunctionShell` (`Files/JunctionShell.cs`): the
  handle's final path (`HandleRead.FinalDirectory`), the drive's type, and the one kernel call that turns the empty folder into a mount
  point. The one implementation is `JunctionsNative` (`Files/JunctionsNative.cs`, `[LibraryImport]` for `DeviceIoControl` — excluded from
  Sonar's coverage list, where `.github/workflows/sonarcloud.yml` says why); `Junctions.Shell` is it, unless a test says otherwise for its async
  flow (`Junctions.StandIn`). The reparse buffer's layout (`ReparseSize`, `ReparseBuffer`) and the 16 KiB arithmetic stay in
  `Junctions` and are pinned on every OS. `IsLocal(target, driveType)` is the Windows drive rule on Windows and the Unix rule elsewhere
  (`IsLocalDrivePath` is now judged by its spelling alone — a letter, a colon and a separator — where it used to ask
  `Path.IsPathFullyQualified`, which says no to `C:\` off Windows and is implied by that spelling on Windows).
  **`HostProcessList`** (`Kimi/`) is split the same way: the `PROCESSENTRY32W` layout, `Applies` and `Parsed` stay, and run on any OS;
  `HostProcessListNative` is the toolhelp snapshot. `KimiCredentialsLock.HoldTree` is `TakeTreeThrough(…, take)` with the INHERITABLE take
  as its one product argument, so the key, the busy/unusable answers and the first-file-given-back rule run in the test host with the
  non-inheriting take. `KimiShimHold.Held` is `internal` and tested for each of the lock's answers.
- **`ConsultantRoles.Check`** = `consult-check`, the LEDGER role of a check; the launch itself still carries `consult`
  — it is the same turn a consultation makes.
- **`ConsultantLimitation.SnippetWarning`** — the agy allow-rule snippet's warning (a prefix rule is not read-only)
  as a FIELD of the row, so `--consultants` hands the panel both rather than prose to mine. The loader now refuses a
  row with one of `snippet` / `snippetWarning` and not the other, and a snippet on any platform but linux/wsl
  (requirement 13), naming the row.

## A failed repair still counts the malformed attempt (2026-09-26)

Found by the epic 3 risk consultation (159f0397) and verified against the code. `RunAsync` returned the
repair's terminal outcome — `TimedOut`, `NonZeroExit`, `RateLimited`, `NotStarted` — exactly as the launch
produced it, and the FIRST attempt's usage went nowhere: a process that ran to completion and reported what it
consumed, whose only fault was an answer that would not parse, was filed as free on the outcome, in the ledger
and in the round's total. A repaired reviewer had counted both launches since 2026-09-01 and a second
unparseable answer since the same day; the repair that failed on its own launch was the third ending and the
one nobody had billed. Every stage repairs the same way, and the turn loop repairs each turn the same way, so
a turn whose repair timed out lost that turn's first attempt too.

`ReviewerOutcome` carries **`EarlierLaunches`** on the base (`Usage`, `None` by default): what this turn's
earlier launches consumed before the ending the outcome describes. `RunAsync`'s tail is `AfterTheRepair`, and
its failure arm returns `failed with { EarlierLaunches = first.Usage }` — the first attempt's; whatever the
repair's own launch reported before it failed is the failure's OWN usage already. (It read
`first.Usage.Add(second.Usage)` until story 3.3, 2026-10-10: a `NonZeroExit` carries its launch's usage as its own,
so a repair billed and then refused — the api shim's exit 70 — was counted twice in the turn, the line and the round
total; splitting the turn into one line per launch is what made the two sums disagree.) **`LastTurnUsage`** on the base is
`EarlierLaunches + OwnUsage` (the latter a protected virtual: `Ok`'s and `Unparseable`'s `Usage`, nothing for a
run that never finished) and **`TotalUsage`** is `EarlierUsage + LastTurnUsage`; both moved off `Ok` and
replaced the two switches that used to answer the same question in `UsageLedger.Record` and
`LiveRound.Finish` — one member, so the next ending cannot be missed by one of them. The rate-limit ladder
carries it forward too: a step whose repair was rate limited is left behind with its malformed first launch
on `LastTurnUsage`, and the next step's outcome takes it onto its own `EarlierLaunches`, so a reviewer that
climbed three steps and was refused three times reports three attempts' worth. What is NOT covered: a
cancellation that lands during the repair — the launcher throws, there is no outcome to carry it on, and the
scheduler's abandoned `NotStarted` keeps only the earlier TURNS.

## Every paid launch is its own ledger line (story 3.3, 2026-10-10)

`research/PLAN_every_round_is_counted.md`, story 3.3, closing the paid-path census of
`research/RESULTS_vendor_quota_gauges.md` §5. A ledger line was one terminal TURN: a repair, a follow-up and every
step of the rate-limit ladder were folded into their turn's line, so a week's retries, repairs and follow-ups could
only be inferred from sums. Now each paid launch writes its own line, and the turn's sums — `LastTurnUsage`,
`TotalUsage`, the round total, the audit line — are exactly what they were.

```mermaid
flowchart LR
  E["ReviewerExecutor.RunAsync<br/>first + repair/follow-up"] -->|"outcome.Launches = [first, repair|followUp]"| L["BoundedScheduler.LadderAsync<br/>each step: StepOf(first|retry)"]
  L -->|"outcome.Launches = every step's launches"| T["TurnLoop<br/>TurnUsage.Launches per earlier turn"]
  T --> R["UsageLedger.Record<br/>one turn id per turn"]
  R --> O{"LaunchLines.Of:<br/>parts add up to the turn?"}
  O -->|yes| P["one line per launch<br/>turn + attempt + own usage"]
  O -->|no| F["the turn as one line, as before"]
```

- **Who builds the parts.** The executor, for a turn that took a second launch: `first` (its own usage, the seconds
  until the second launch started, `unparseable: …`) and `repair` or `followUp` (`SecondLaunch` says which; the
  second launch's own usage — a failure's `LastTurnUsage`, so a kill reads *not captured*). The ladder, once a step is
  retried: every step's launches, the first step's opening `first`, each later step's `retry`
  (`LaunchLines.StepOf`). The turn loop keeps each answered turn's launches on its `TurnUsage`. The security answer
  limit keeps them when it turns an answer into a refusal.
- **What a line says.** `turn` — twelve hex characters, minted per turn when the reviewer is recorded; `attempt`;
  the launch's own usage and seconds (the last line takes what is left of the turn's, so the seconds add up too);
  its outcome — `ok`, `unparseable: …`, `rate limited (after 1 attempt): …`, and on the last line the turn's own
  ending.
- **The round, on a Team-server line (story 4.2, 2026-10-11).** `UsageEntry` gains two trailing, defaulted fields after
  `EndCause`: `Round` (the client's 32-hex round id) and `ClientAttempt` (the client's word for the request — `first`,
  `retry`, `repair`, `followUp`), written by the Team server through `RecordJob`'s two new trailing parameters, the
  client's word BESIDE the server's own `attempt` (`first` / `rotated` / `followUp` inside the job), never over it. A
  local line leaves `ClientAttempt` empty — its own `attempt` already is the client's word.
- **The round, on a LOCAL review line (2026-10-19).** The plan's Definition of Done says every new ledger line carries
  its round; the local ones did not — `ReviewerInvocation.Round` (the key `RoundEngine` mints once per round and
  `RoundWork.InRound` stamps, carried to later turns by `TurnLoop`) reached only the remote argv, the plan's deviation
  row having deferred the local line "until the column exists". `UsageLedger.Entry` now writes `Round:
  invocation.Round`, under the field name the server's lines use, so a local line joins `rounds.round_key`. Every line of
  one `Record` call shares it (the first launch, a repair, a follow-up, each earlier turn — one invocation feeds them
  all). A launch outside a round has an empty key and the line says none; `RecordJob` (consultation, question row,
  probe, chat) still writes no round. The extension's `parseUsageLine` was already source-agnostic (an empty round is
  absent, a non-empty one kept), and nothing there groups by round, so no figure moves: the Spending tab still shows
  *reviewers per round* from `coai.db` and claims no per-launch figure.
- **The guard.** `LaunchLines.Of` writes the parts only when their usage adds up to the turn's exactly; otherwise the
  turn is the one line it always was. A ledger whose lines summed to something the round total did not would be a
  second answer to "what did this cost".
- **Reasons whole.** The ledger's outcome and `RoundAudit`'s FAILED line read `ReviewerSummaryFactory.DescribeWhole`
  — the vendor's line uncut to `VendorReason.SafetyCap` and passed through `Redaction.SafeText` — where they read the
  summary's 160-character `Describe`. That cut is how agy's weekly refusal reached the ledger as `…Resets in 110h12m4…`.
  The question row's and the consultation's ledger outcome take the same road (both had written the cut, unredacted:
  a bearer token on a CLI's stderr reached `usage.jsonl` though the record had lost it). `ReviewerExecutor.TailOf`
  keeps a single stderr line longer than its 400-character budget whole to the cap instead of its opening 400. The
  summary, the notices and the table cells still show `Describe`.
- **Probes.** `coai-mcp --probe-api --model` (`ProbeApiMode`) writes one line per completion sent with the real key —
  kind `probe`, stage `Probe`, the variant as its role, the probed model, `ok` with what the endpoint reported,
  `HTTP 400 (refused <field>)` with nought, `no answer` with *usage not captured*. The wrong-key request bills nobody
  and writes nothing; a probe has no turn and no attempt.
- **Not here.** The cumulative difference for an agy follow-up (each line carries what ITS launch reported) is
  `todo/PLAN_the_reviewer_follow_up_is_billed_once.md`'s to measure first. A consultation's and a question row's
  continued turns still fold into one line per turn (census rows 2 and 4); a cancellation landing during a repair
  still leaves no outcome to carry its parts on (story 3.2's).

## Each ledger line says what its launch ran with (story 3.4, 2026-10-11)

`research/PLAN_every_round_is_counted.md`, story 3.4 — the plan's symptom 6: a codex row's effort is kept and never sent
(`RosterBuilder.EffortFor`), so every local codex launch ran at whatever `~/.codex/config.toml` said (`high` on the
operator's machine) and its tier came from the same file until fast mode; the ledger named neither, nor the CLI. Eight
trailing, defaulted `UsageEntry` fields now say it: `cli`, `cliVersion`, `effort`, `effortFrom`, `tier`, `tierFrom`, and
on a Team server line `job` and `slot` (module_team_server.md).

```mermaid
flowchart LR
  B["adapter Build<br/>argv + Sent(effort, tier)"] --> L["RowLaunchOptions.Labelled<br/>(the roster, the security lane)"]
  Row["the row: CliEffort, Fast, model"] --> L
  Cfg["CodexConfigFile.TextIn(env)<br/>model_reasoning_effort, service_tier"] -->|"label only"| L
  Ver["CodexTierSupport.Printed<br/>(the tier probe's answer)"] --> L
  L -->|"invocation.RanWith"| U["UsageLedger.Record<br/>UsageEntry.RanWith(...)"]
```

- **What was sent** is the adapter's own record, taken from the very values it put on the argv
  (`ReviewerInvocation.Sent`, beside #129's display `Effort`): codex sends a tier (`-c service_tier=default|fast`, or
  none) and never an effort; claude sends `--effort` and a one-key fast-mode file (`fast` for `fastMode:true`,
  `default` for `false` — codex's words, so one column compares across vendors); local and api send their
  `--reasoning-effort`; a Team server row sends contract 2's `--effort` (what the server then applied is the SERVER's
  line's to say). gemini and agy send neither.
- **The label** (`OptionChoice.Labelled`, in this order): a value on the argv is `row` (or `server`); a value nothing
  sent is what the CLI's own configuration names, labelled `cli-config` (codex's `config.toml` only, a root key — so an
  inference, not the CLI's resolved configuration; on somebody else's endpoint its `service_tier` is not read); else
  empty. **Whether the row's own setting reached the launch is a separate field** (`effortNotSent` / `tierNotSent`):
  `ignored` for a value the row set and the path did not send — a codex row's effort, or an Off/On tier a codex release
  in 0.110–0.130 or a claude launch with no data folder could not be told — and `dropped` for one the Team server
  refused. Split on the consultation of 2026-10-11: as one field, an ignored codex effort made `effort` empty and so hid
  the inherited `config.toml` effort that actually ran — the likely cost driver this plan exists to see — and the same
  config read differently depending on an inert row setting. **The configuration is read to label, never to change the
  launch**: `RowLaunchOptions` runs after the argv is built and touches nothing on it.
- **The version** is the codex tier probe's answer for this round (`CodexTierSupport.Printed`, `codex-cli 0.160.0`) — the
  one `--version` a local launch already asks, and only for an Off codex row on codex's own service. Every other local
  line's `cliVersion` is empty: a spawn per launch for one field is not paid.
- **Where it is labelled.** `RowLaunchOptions.Labelled` (`src_mcp/src/Server/Rounds/RowLaunchOptions.cs`), called by
  `RosterBuilder`'s turn builder (the launch and its repair) and `SecurityRoster.Build`; the ledger records the round's
  first invocation, so every launch line of one reviewer carries the same options.
- **Labelled since E3.S1 (2026-10-20, `todo/PLAN_the_round_counter_tail_E3.md`)**: a consultation turn (answered or failed),
  a consultant check, a question row and an api probe line now say what they ran with. The local `UsageLedger.RecordJob`
  overload takes a REQUIRED `LaunchOptions ranWith` (after `stage`; `consultation` then `resetsUtc` stay defaulted, in that order in `RecordJob`, `ConsultantTurnBooks.Billed` and
  `ConsultationFailedTurns.Billed` alike, so two adjacent strings cannot be swapped silently) — a caller with
  nothing to say passes `LaunchOptions.None` on purpose (a check or a consultation refused before its launch). A check that ends by an
  exception AFTER a launch landed (cancelled by its caller, a snapshot that threw) is billed for that launch and carries its labels too:
  `ConsultantCheckTurn` keeps the built launch's `RanWith` where `RunAsync` can read it, and versions it by the last landed launch. The labeller is the
  review's own: `RowLaunchOptions.Of` takes a nullable `IReviewerRuntime`, and `RowLaunchOptions.Answering(built, row, launch)`
  labels a consultant invocation from the reviewer adapter every consultant carries (`built.Adapter`). The release rule moved to
  `LaunchOptions.VersionedBy(asked)` — the tier probe's `Printed`, else the final launch's `CliVersion` (Vibe's launch control),
  else empty — and `UsageLedger.VersionedBy` calls it, so a review line is byte-identical. A claude consultation and an api probe
  ask no version: nothing is spawned for a label. The probe's effort (`--probe-api` sends `variant.Effort`) is labelled `row`,
  `cli: api`. **The code contradicted the brief on one point:** `ClaudeConsultant` does send an effort (`--effort`) and a fast-mode
  file, and never set `Sent`, so its lines would have read `effortNotSent: ignored` for a value that WAS sent — it sets `Sent` now
  (as `ClaudeRuntime.Build` does); `CodexConsultant.Build` sets the tier `Sent` as the codex reviewer's does. Claude's own settings
  (`fastMode`, `effortLevel`) are not read for a label; only codex's configuration is. A chat turn is the extension's line and is
  labelled there.

## A local cancellation says which token fired (E3.S2, 2026-10-20)

`todo/PLAN_the_round_counter_tail_E3.md` S2. A local review line that ends `Cancelled` now carries `endCause`, on the turn's **last**
line only (like `resetsUtc`), decided by `RoundEngine` where the tokens are held — never inferred below the executor
(`ProcessLauncher.ResultOf` and `ReviewerExecutor.KilledAsync` are unchanged) and never read from the outcome's sentence.

- **The cause is the FIRST source to END the round, recorded when it fires** (code round of 2026-10-21, tightened by the review of 94deb725c; `RoundCancellation` in
  `src_mcp/src/Server/Rounds/`). The first version sampled `IsCancellationRequested` of the host, the call and the clock when the line was
  written, which says what had fired by then, not what ended the turn: a reviewer that ended `Cancelled` for its own reason could be filed
  `roundClock` because the clock fired before the line was classified, and a host that cancelled the request it was serving as well could
  make the call look like the cause. Now a callback on each token that **cancels the round** sets the first cause once (`Interlocked.CompareExchange`) with its
  `Stopwatch` timestamp, and `CauseAt(landedAt)` names it only when it fired at or before the moment the outcome landed
  (`ReviewerProgress.LandedAt`) — an outcome that landed before anything fired is `unknown`, whatever fires afterwards. The round's own
  token is cancelled BY those callbacks, after the record, instead of being a linked source, so no reviewer can see the round cancelled
  before the cause is written down. **What each source does:** the call's token cancels the round and records `withdrawn`, or `hostStopped`
  when the host's token is already cancelled (a stopping host takes its in-flight requests' tokens down with it); the round's clock cancels the
  round and records `roundClock` always; the host's token is only OBSERVED, it cancels nothing and records nothing itself, so a host stop that
  ends no round is never a cause (before the review it was registered too and could win "first" with the round still running, filing a later
  clock kill as `hostStopped`). Tokens already fired when the round began: the call's callback runs at once and sees the host's token, so that
  tie resolves **`hostStopped` over `withdrawn`**; `unknown` is a `Cancelled` turn when none fired (a Team-server
  row whose server ended it) — never empty. `EndCauses.OfLocal` is gone: the decision lives where the tokens are.
- `EndCauses.RoundClock` and `Unknown` are **local-only words** (`EndCauses.LocalOnly`, the `UsageKinds.LocalOnly` shape);
  `Known` names all seven. The Team server writes neither and is unchanged (`HowAJobEndedIsSaidTests` pins its four words, not `Known`).
- `UsageLedger.Record(..., endCause = "")` writes it on the last line of the last turn; the engine passes it only when the finished
  outcome `is ReviewerOutcome.Cancelled`. Consultation and question-row endings write no cause (a withdrawn consultation writes no
  line; a cut question row is `Interrupted`).
- **The host token:** `Program.StartedAsync` hands its `stop` to `PanelServiceHost` (a REQUIRED constructor parameter, so the production
  road cannot forget it), which hands it to every `PanelService` it builds — the rebuilds on a settings change included — and
  `PanelService(…, CancellationToken hostStopping = default)` hands it to `RoundEngine`. `default` never fires: a service built
  directly (every test) belongs to no host that stops. The token is read, not linked: it does not cancel a round by itself.
- **The deadline sentence is read from the same record.** `RoundEngine.WhatEndedIt` asks `RoundCancellation.CauseNow()` and says "the round
  reached its N minute limit" only when the recorded first cause is `roundClock` (the word the ledger files), instead of the flags "the
  clock fired and the caller did not", which went silent when a person cancelled AFTER the clock had struck while the ledger said `roundClock`.
- `UsageLedger.AppendTurn`'s cause parameter is `lastLineEndCause`: written on the turn's last line only.
- The fast-mode arguments and the record of what was sent are computed once per build (`ClaudeConsultant.Options`, `ClaudeRuntime.Build`);
  `AFastModeReachesEveryClaudeLaunchTests.TheTierRecordedAsSent_IsTheTierOfTheFileTheArgvNames` reads the file the argv names and compares it with
  `Sent.Tier`, with no timing.

## The local reviewer stands down after a quiet cloud (2026-09-24, issue #485)

Behind `COAI_STOP_LOCAL_WHEN_QUIET` (off by default). `BoundedScheduler.RunAllAsync(..., StandDown? standDown)`:
`StandDown.For(work)` counts the round's cloud (non-engine) rows; each cloud lane's outcome is `Record`ed as it
finishes — inside its own progress callback (`Recording`), BEFORE the `done`/`failed` report goes out, so a
local row that report wakes never finds the count one short (a race the code round's own reviewer found); `Quiet` = at least one cloud row, every one finished, every one `Ok`, and their findings
— any severity, before de-duplication — sum to at most `StandDown.MostRemarks` (1). `EngineLaneAsync` asks
before it waits for the card and again once it holds it: a launch already on the card always finishes; a row
that would start afterwards returns `ReviewerOutcome.StoodDown(reason)` and reports progress status
`stood down` with the reason and NO outcome (nothing ran, so nothing reaches the spending ledger or the
notices page). `ReviewerSummaryFactory` counts a stood-down row as neither asked-and-failed nor answered: it
joins `NotAsked` as a `SkippedRole("provider/role", reason)`, rendered "… was not asked: …". Findings from
local rows that did run stay in the verdict. A stood-down row does not spend its plan/code lens: `PanelService.SpentPrompts` pairs
the work with its results and skips `StoodDown`, so a dealt lens it never used stays in the unspent pool. The outcome census (`TheReviewerFailuresAreWrittenDownTests`,
`shared/refusal-sites.json`) knows it as the third kind of ending: a decision, not a failure.

## A reviewer and a consultant start no MCP servers (2026-09-25, issue #514)

Each vendor CLI loads the person's own MCP servers unless told not to — for Claude that list held `coai`
itself, so every Claude reviewer started a serving coai-mcp of its own (and a `creds` server) and killed it
on the way out; for Codex it held `azure-devops`, an `npx` package started per reviewer. The user's decision:
reviewers and the consultant need NONE. `NoMcpServers` (runners/Reviewers) holds the one rule per vendor:

- **Claude** (`ClaudeRuntime`, `ClaudeConsultant`): `--strict-mcp-config` and no `--mcp-config` — servers only
  from a config it is never given.
- **Codex** (`CodexRuntime` and its `DeepseekRuntime`, `CodexConsultant` first turn and resume): one
  `-c mcp_servers.<key>.enabled=false` per server `$CODEX_HOME/config.toml` declares
  (`ReviewerSettings.McpServersToSwitchOff`, filled where settings are composed — `PanelService`,
  `ConsultationService`, the Team server's `ReviewLauncher` — so the runtimes stay pure). The key is bare,
  `'literal'`, or `"basic"` when the name holds a single quote; a name with a character cmd.exe reads as
  its own (`&`, `|`, `%`, `^`) is not passed. **A name it is not sure of is never reported**: measured on
  codex-cli 0.156.1, an override for a server config.toml does not declare stops codex from starting at all
  ("failed to load bootstrap configuration"), so `CodexServerNames` reads only `[mcp_servers.x]` tables (and
  their sub-tables), inline tables under `[mcp_servers]`, and dotted keys at the ROOT — and an array table
  `[[…]]` or an unreadable header ends what it knows until the next header. `CodexConfigured(env)` reads the
  config the LAUNCH will read: `CODEX_HOME`, else `HOME`/`USERPROFILE` + `.codex`, through the environment it
  is given — on the Team server that is the SLOT's (`ReviewLauncher`), not the server's (since story 3.4 the file
  is located and read by `CodexConfigFile.TextIn`, which the ledger's labels read too). Not
  `--ignore-user-config`: that would also drop the model, service tier and the Windows sandbox mode.
- **agy / gemini**: no per-launch switch exists; a server named in `~/.gemini/config/mcp_config.json` or
  `~/.gemini/settings.json` is reported once per start as a log warning (`GeminiFamilyConfigured`).

## A hosted API is a direct call with a vault key — the `api` runtime (2026-09-25, PLAN_feature_review S1.2)

`ApiRuntime` (`runners/Reviewers/ApiRuntime.cs`) is the seventh adapter and the second whose "CLI" is this
binary: `coai-mcp --ask-api` (`src/Api/AskApiMode.cs`) POSTs one completion to a hosted OpenAI-compatible
endpoint — xAI, DashScope, any `/v1` — with `Authorization: Bearer <key>`, and writes the answer where the
executor looks. Not `CustomCodexRuntime`, for the reason the local runtime is not: codex's own system prompt
is 21k tokens before any review content, and it sends fields a hosted reasoning model refuses.

- **The key travels in the child's ENVIRONMENT and nowhere else.** `ApiRuntime.Build` puts
  `ReviewerSettings.ApiKey` (composed by `RosterBuilder` from the vault under the row's KEY NAME —
  `ProviderSettings.KeyName`, its id unless the row names another, S3.6) into
  `ProcessRequest.Environment["COAI_API_KEY"]`; argv carries the vendor, the endpoint (`OpenAiBaseOf`),
  the model, the dialect, the prompt/schema/answer files, the derived deadline (`ShimDeadlineSeconds`),
  the token ceiling and the effort — never the key. `ApiRuntimeTests` asserts no argv element carries it;
  `ApiShimScenarioTests` launches the REAL binary with the adapter's argv and environment against a real
  `HttpListener` and asserts the bearer the child sent is the key the adapter placed, and that it is on
  neither stream. Teeth: with the key moved to argv the environment test went red
  (`Expected … Environment {empty} to contain key "COAI_API_KEY"`).
- **No shared resource.** `SharedResource` is empty, so an api reviewer takes the machine lane and its
  per-provider cap, never `EngineLease`, never the GPU stand-down: a vendor's fleet is bounded by its rate
  limit, not by a card on this machine.
- **Dialects are data.** `shared/api-dialects.json` is embedded in `CoaiMcp.Core`
  (`core/Api/ApiDialects.cs`, `ApiDialect.cs`) and `ChatRequest.Body(dialect, …)` (`core/Api/ChatRequest.cs`)
  spells the request from a row: which of `temperature` / `seed` / `frequency_penalty` travel, the name of
  the token ceiling, `json_schema` vs `json_object`, `strict`, whether the finding schema's free text is
  bounded (`maxLength` — local engines honour it through grammar-constrained decoding; OpenAI's strict mode
  refuses it with a 400), where the effort travels and how it is translated. `LocalAsk.RequestBody` now
  delegates to `ChatRequest.Body(ApiDialects.Local, …)` and is **pinned byte for byte** by
  `LocalRequestBodyIsPinnedTests` — the golden was captured from the pre-refactor writer and the pin was
  green before a line moved. Rows ship only from measurement (§6 S0.5 of the plan; the reviewer-models
  measurement of 2026-09-26, [RESULTS_feature_reviewer_models.md](RESULTS_feature_reviewer_models.md)),
  never from documentation: `local` (the measured Ollama body), `openai` (generic: no sampling fields,
  `max_completion_tokens`, unbounded strict schema, `none` → no effort field), `xai` (the probe answered
  400 to `frequency_penalty` and 200 to strict `json_schema`, `seed`, `temperature` and every
  `reasoning_effort`; `cacheKeyHeader: x-grok-conv-id`), and `dashscope` — named for the ENDPOINT family,
  the Alibaba Model Studio compatible-mode host the Token Plan key answers on (the probe accepted every
  field, but the raw answers showed the schema is not enforced there in thinking mode — a GLM-5.3 answer
  without the required `fix` — so the row asks for `json_object` and the parser and the repair hold the
  shape; `max_tokens` floored at 65,536 because on that route it bounds reasoning PLUS the answer; no
  thinking switch, each model at its vendor's default depth; no cache header, the implicit cache is
  content-addressed from a 1,024-token common prefix). Three fields came with that measurement, each
  data on the row: **`cacheKeyHeader`** — the request header that routes a conversation to the server
  holding its prompt cache (xAI stores cache entries per server; three turns of a byte-identical 64 KB
  prefix cached 1,152 tokens each without it, 34,944 of 41,803 with it); **`extraBody`** — vendor fields
  sent verbatim at the top level (the OpenAI SDK's `extra_body`: the Alibaba route's `enable_thinking` /
  `thinking_budget`, which no standard field spells); **`maxTokensFloor`** — the least ceiling the family is
  ever sent (`ApiDialect.CeilingFor` raises a configured ceiling below it: every api row inherits the LOCAL
  engine's `COAI_LOCAL_MAX_TOKENS` of 8,192, and on the Alibaba route the ceiling bounds reasoning plus the
  answer). The conversation key itself is `ConversationKey.Of(provider, role, base prompt)` — SHA-256, 32
  hex — set by `RosterBuilder` on `ReviewerSettings.Conversation` once per reviewer, so every launch of one
  conversation (its turns and their repairs) carries the same `--conversation` and the shim puts it in the
  header the dialect names. `ApiDialectsTests` pins each row value by value.
- **Resolution.** `RuntimeResolution.NameOf` answers `api` BEFORE the base-URL arm — an api row has a base
  URL by definition, and the arm means "ride the Codex CLI". `AuthOf` → `ApiAuthOf`: no key → `unavailable`
  naming the vault entry; no URL → `unavailable`; both → `vault key`. `VendorProbe`'s `api` arm contacts
  nothing: key present, URL well-formed, model named, note "endpoint not contacted (`coai-mcp --probe-api
  --vendor <id>` asks it)". `ConsultantResolution.Consulting` is unchanged, so an api consultant is refused
  by its own name. `ReviewerRuntimeSelector.MachineOnlyRuntimes = {local, api}`, and the Team server derives
  `VendorConfig.KnownRuntimes = RuntimeNames − MachineOnlyRuntimes` (it used to subtract the literal
  `"local"`).
- **The shim's exit codes are the contract.** 0 answered; 65 refused before sending (missing arguments,
  no `COAI_API_KEY`, an unknown dialect, an unreadable schema — never 64, the mode is known); 69 unreachable
  or out of time; 70 not a review — an empty content (a reasoning-only completion, named with its
  reasoning tokens), or one the vendor CUT at the ceiling: `finish_reason: "length"` is read
  (`LocalAsk.ReadAnswer`, 2026-09-26) and the fragment is NOT written, whatever it holds — `{"findings":[]}`
  cut before its findings is a clean review nobody gave — the sentence being "cut at the token limit
  (max_completion_tokens N): T tokens generated (R reasoning tokens), C characters of content arrived";
  75 on 429/503 with `HTTP 429 Too Many Requests from <endpoint> — try
  again in Ns: …`, the shape `RateLimit.Hit` reads off the TEXT with a non-zero exit (teeth: reworded to
  "answered 429" the matcher went `False`); 77 on 401/403 — "the API refused the key for vendor '<id>'",
  and the body is NOT quoted. Every other vendor text on stderr passes `Redaction.SafeText` and a
  300-character cap first. **The usage line goes to stdout BEFORE the content is judged**, so a 200 the
  shim then refuses is still a billed call the parent can price: `ReviewerExecutor.LaunchAsync` reads
  usage through the adapter before it looks at the exit code, `NonZeroExit` carries it, and the ledger and
  `LiveRound` count it (2026-09-26; a reasoning-only answer of 53,092 prompt tokens used to be recorded
  as free, on turn 1 and on turn 2 alike).
- **`--probe-api`** (`src/Api/ProbeApiMode.cs`) is the S0.5 instrument: it reads the vault exactly as
  `KeyVault.ReadAsync` does (`creds config`, the only child it starts), runs `GET /models` and then the
  matrix — `json_schema`, `json_object`, `temperature`, `seed`, `frequency_penalty`,
  `reasoning_effort=low|medium|high`, a second turn with the same prefix (cached tokens), a wrong key on
  purpose (the 401 shape) — each call under its own `CancellationTokenSource`, and prints an ALLOWLIST:
  status codes, model ids, the request field a refusal names (`KnownFields`), token and cached-token
  counts, `cost: null`; vendor text only redacted and capped. Exit 0 ran, 65 bad arguments, 78 no vault
  or no key under the vendor. Teeth: with the redaction removed the stub's echoed `Authorization` reached
  stdout and two tests went red. Run against both real endpoints on 2026-09-26 (the vault reached through
  the CredsForDevs extension's CLI, §9.10): the xAI and Alibaba rows of §6 S0.5 and the `xai` dialect are
  written from what it answered.

## An api turn is priced in the parent, from the row's rates (2026-09-26, PLAN_feature_review S3.7; epic 3's code round #23, #5)

An OpenAI-compatible response reports tokens and no money, and an `api` row is billed per token by its
key's vendor — so its cost is worked out here, from the rates the row carried.

- **The price rides with the row, then with the invocation — never with the command line.**
  `ProviderSettings.Price` (a `TokenPrice`, core `core/Findings/TokenPrice.cs`: in / cached / out per
  million, plus an optional long-context tier) reaches `ReviewerSettings.Price` in `RosterBuilder`, and
  `ApiRuntime.Build` puts it on `ReviewerInvocation.Price`. It first shipped as `--price-*` flags the shim
  read back and priced in the CHILD; epic 3's code round (#23) moved the arithmetic to the parent, so one
  place prices an answered launch and a failed one alike and no rate travels on argv.
- **The shim reports raw tokens.** `AskApiMode.UsageLine` prints `tokensIn`, `tokensOut` (everything
  generated — reasoning included, wherever the vendor filed it: xAI reports it OUTSIDE `completion_tokens`
  and bills it as output, so `LocalAsk.ReadUsage` takes `total_tokens − prompt_tokens` when that exceeds
  the completion; the Alibaba route counts it inside), `tokensCached` and `tokensReasoning` (the reasoning
  share, for the record — `Usage.TokensReasoning`, and a `tokensReasoning` column on the ledger line).
  Measured 2026-09-26: grok-4.7's `completion 1,557 · reasoning 27,728` priced by the old rule at $0.047
  against the vendor's own $0.213; with the rule the ledger's $0.6577 for a three-turn review equalled xAI's
  `cost_in_usd_ticks` to the sixth decimal.
- **Per turn, in `ApiRuntime.ReadUsage`.** `TokenPrice.CostOf(usage)` — `fresh·pIn + cached·pCached +
  out·pOut`, at the tier's rates once THAT request's prompt reaches the threshold (xAI doubles every rate
  from 200K); `cached` is clamped to the prompt and `fresh = max(0, in − cached)`, so a vendor reporting
  more cached tokens than prompt tokens prices every prompt token at the cached rate and refunds nothing
  (#5). A feature reviewer's conversation is priced turn by turn and never on its sum. A row with no cached
  rate prices cached tokens at the input rate — the list did not say, and zero would under-report.
- **No price is "no price set", never $0.** `ReadUsage` marks `Usage.NoPriceSet` when the invocation's price
  is `None` (a metered run whose money is unknown; false for every CLI, which was never going to report
  money). `UsageLedger` writes `costNote: "no price set"` beside `costUsd: null`; `RoundAudit` writes it
  through `CostText.Of`; `LiveRound` puts it on `RoundRecord.CostNote`, which `status` returns
  ([module_server.md](module_server.md#configuration-and-keys)).
- **A call that ended before its vendor reported usage is "usage not captured", never 0 tokens or $0**
  (2026-09-27, the plan round's accepted finding on the calibration branch). `Usage.NotCaptured` — the flag
  beside `NoPriceSet`, OR-ed by `Usage.Add`, so a total that folds one in is a FLOOR and says so;
  `Usage.Unknown` is the value. Three sources set it: `ReviewerOutcome.TimedOut` (a launch killed on its
  own deadline) carries `Usage = Usage.Unknown` — `Usage.None` only for the turn `TurnLoop` never launched
  because the conversation's cap was spent; `ReviewerOutcome.Cancelled` (a launch the caller's token killed,
  its own ending since story 3.2 of `research/PLAN_every_round_is_counted.md`) carries it too, and the
  executor's `ReviewerLaunch.Usage` for that branch is `Unknown` as well, so the Team server's attempt —
  which reads the LAUNCH's usage, not the outcome's — says *usage not captured* where the deployed server
  wrote a free 0/0; and
  `ApiRuntime.ReadUsage` answers `Usage.Unknown` for an exit `ApiRuntime.EndedBeforeAnAnswerExit` (69 — a
  dropped connection, an unreachable endpoint or the shim's own deadline; `AskApiMode.Unavailable` is that
  constant) with no usage line. Every other lineless exit (65 never sent, 70/75/77 a refusal the vendor
  answered with) stays zero. `UsageLedger` writes `usageNote: "usage not captured"` (`CostText.UsageNotCaptured`)
  beside `costUsd: null` and whatever tokens were counted before the kill (a repair's malformed first
  attempt); `LiveRound` puts it on `RoundRecord.UsageNote`, which `status` returns; `RoundAudit` appends
  `; usage not captured` to the failed reviewer's line and `; usage not captured for a reviewer, so the total is
  a floor` to the round's (`CostText.Uncaptured`). A connection refused before anything was sent also exits
  69 and reads as unknown — the parent cannot tell it from a dropped one, and unknown is never false where
  zero could be. Tests: `AUsageTheVendorNeverReportedIsUnknownTests` (the ledger line, a killed repair's
  floor, exit 69 against 65 and 0, the REAL shim past a one-second deadline, `Usage.Add`, the round record,
  `status`'s JSON, both audit lines).
  *And a 200 that carries no `usage` object* (the code round's own review): `CompletionReader` reads it as
  `Usage.Unknown` (so does `ChatAnswer.Nothing`), the shim's usage line then carries `"notCaptured":true`, and
  `ReadUsage` records it unknown and never prices it — a gateway that drops `usage` is not a $0 call.
- **A malformed completion never throws out of the reader** (the calibration branch's code round, codex).
  `CompletionReader` reads a choice only when it is an object, a message only when it is an object, and a count
  only when it is a number — `TryGetProperty` / `TryGetInt64` on anything else throw `InvalidOperationException`,
  which the `JsonException` catch did not see, and the shim died before printing the usage of a billed call.
  `AMalformedCompletionStillReportsItsUsageTests` (`choices: [null]`, a scalar choice, a string message, a string
  count, and the REAL shim answering 70 with its usage line).
- **Tests.** `AnApiReviewerIsPricedAndKeyedTests` — the arithmetic (cached rate, the tier on both sides of
  200K, no cached rate, no price, the clamp), the price on the invocation and off argv, a failed call's raw
  line priced like an answered one's, and two turns through the REAL `coai-mcp --ask-api` binary with the
  adapter's argv and environment: a priced row writes `costUsd` 0.17 to the ledger for 100 000 in / 60 000
  cached / 10 000 out at xAI's 2.00 / 0.50 / 6.00, with no `costUsd` on the shim's stdout; an unpriced row
  writes `costUsd: null` and `costNote: "no price set"`. `ApiRuntimeTests.UsageIsPricedInTheParent_FromTheInvocationsPrice`
  and `AskApiModeTests.ReasoningTokensReportedOutsideTheCompletion_AreBilledAsOutput` pin the two halves.

## A 400 that says the key is wrong is a key refusal (2026-09-26, PLAN_feature_review §9.11)

xAI answers a wrong key with **400**, not 401 — `{"code":"Client specified an invalid argument","error":
"Incorrect API key provided: …"}`, observed by the S0.5 probe's `wrong_key` case — so `AskApiMode` reported
a revoked Grok key as a malformed request (exit 70, the body quoted). `AskApiMode.SaysTheKeyIsWrong` now
sends a 400 down the 401/403 arm — exit **77**, "the API refused the key for vendor '<id>'", the body NOT
quoted — when the body's own ERROR field (`error` as a string, or `error.message` / `error.code`) says
*incorrect api key*, *invalid api key* or `invalid_api_key`. General rather than xAI-only because the test is
narrow enough to be safe for every dialect: the phrase is never searched in the whole body, so a 400 that
echoes the request back — and a review of this very file carries the phrase — stays a failed request
(`A400_about_anything_else_stays_a_failed_request_even_when_it_quotes_the_phrase_elsewhere`). RED first:
`Expected code to be 77 … but found 70`, stderr `answered HTTP 400: {… "Incorrect API key provided: Bearer
[redacted] …}`.

## Each API vendor is a module behind one interface (2026-09-27, the operator's architecture rule)

The shim used to switch on a dialect row; now it asks a MODULE. `IApiVendor` (`core/Api/IApiVendor.cs`) owns
everything that differs per vendor — the request it spells, the headers it needs, how its answer is read, what
its refusals mean, what it can be told (its **capabilities**) and what calibration settled (its **defaults**) —
and there is one class per vendor: `OpenAiCompatibleVendor` (generic, over any measured row),
`XaiVendor`, `QwenVendor`, `DeepSeekVendor`, `GlmVendor`. **No branch on a vendor name lives anywhere
else**: `ApiVendors.Resolve(dialectOrName, model)` is the ONE place a name becomes a type, and it accepts
both a module name and the dialect row a settings file was written with before the modules existed —
`dashscope` resolves to the module measured on that EXACT model (`qwen3.8-max`, `deepseek-v4-pro`, `glm-5.3`),
so every calibrated row runs exactly as it did, and `dashscope` with any other model — a sibling included —
runs generically on the same row with nothing declared. Exact and never a family prefix, the GLM
consultation's catch: the vendor documents `glm-5.2` with a thinking switch and a `medium` level that
`glm-5.3` has not, so a prefix match would have refused settings the sibling accepts. The same through the
other entrance (the consultation's second turn): a row that NAMES a module with a model it was not measured
on (`dialect: glm`, `model: glm-5.2`; `dialect: xai`, `model: grok-4.6`) is **set aside** to the generic module
over the module's own row — the measured transport kept (xAI's routing header stays), nothing declared about
the model — and `ApiVendors.SetAside` gives `providers` the sentence (`ApiRowReport.Note`), so the downgrade is
never silent. Each module names its `MeasuredModel`; the generic module names none and speaks for any. A row that
names a module and NO model is set aside the same way (the consultation's third turn): the endpoint then picks a
model this build cannot name, and a module's declarations would be claims about a model nobody measured.

```mermaid
classDiagram
    class IApiVendor {
        <<interface>>
        +Name
        +Dialect : ApiDialect
        +Capabilities : ApiCapabilities
        +Defaults : ApiDefaults
        +PriceRoute
        +RequestBody(ApiTurn) string
        +Headers(conversation) map
        +ReadAnswer(response) ChatAnswer
        +Classify(status, body) ApiOutcome
        +Refusal(ApiRowSettings) string
    }
    class OpenAiCompatibleTransport {
        row : ApiDialect
        Body(turn) / Body(turn, spelledAs)
        Headers(conversation)
        Read → CompletionReader
        Classify → ApiClassification
    }
    class DashScopeTransport {
        <<static>>
        Row, Shared, MaxTokens
        WithThinkingOff()
        WithEffortVerbatim()
    }
    class ApiVendors {
        <<registry>>
        Resolve(dialectOrName, model)
        Names
    }
    IApiVendor <|.. OpenAiCompatibleVendor : openai / any row
    IApiVendor <|.. XaiVendor : xai
    IApiVendor <|.. QwenVendor : qwen
    IApiVendor <|.. DeepSeekVendor : deepseek
    IApiVendor <|.. GlmVendor : glm
    OpenAiCompatibleVendor o-- OpenAiCompatibleTransport
    XaiVendor o-- OpenAiCompatibleTransport
    QwenVendor o-- DashScopeTransport
    DeepSeekVendor o-- DashScopeTransport
    GlmVendor o-- DashScopeTransport
    DashScopeTransport o-- OpenAiCompatibleTransport : the dashscope row
    ApiVendors ..> IApiVendor : the only name→type map
```

- **The rows stay data.** A module's `Dialect` is still a row of `shared/api-dialects.json` — what a vendor
  ANSWERED to the probe, copied into a file the extension mirrors by name and a test on each side is held to.
  The module owns what a JSON file cannot: the spelling of a thinking switch (`QwenVendor` sends the vendor's
  `none` level verbatim, which the row's map would omit; `DeepSeekVendor` sends `enable_thinking: false` as a
  top-level field; `GlmVendor` and `XaiVendor` have no switch and say so), its capabilities and its defaults.
  The three Alibaba families compose ONE `DashScopeTransport` (the `dashscope` row through the one
  `OpenAiCompatibleTransport`) — shared by composition, never by a branch.
- **The reader and the classification are one each.** `CompletionReader` (moved from `LocalAsk.ReadAnswer`,
  behaviour intact: reasoning outside `completion_tokens` on xAI is `total − prompt`; the cached subset; the
  finish reason) and `ApiClassification` (401/403 and xAI's 400-with-*incorrect api key* → `KeyRefused`;
  429/503 → `RateLimited`; 2xx → `Answered`; else `Failed`) are composed into every module; `AskApiMode`
  switches on the OUTCOME the module returns, never on a vendor.
- **Capabilities are data the panel renders** (`ApiCapabilities`): whether thinking has a switch, the effort
  levels in the vendor's own names (xai `low medium high xhigh`; qwen `low medium xhigh` with `none` as the
  off switch; deepseek `low medium high`; glm `low high max`; generic: nothing declared, everything sent
  verbatim), and whether effort and a thinking budget exclude each other. **Defaults are what calibration
  settled** (`ApiDefaults`: effort, thinking on, ceiling, follow-ups, the twenty-minute review) — qwen
  `medium`, deepseek `high`, glm `high`, at the row's 65,536 floor; xai at the vendor's default until the
  twenty-minute level is measured. Every value is cited on the module to the reference or the run.
- **A row's own settings override the defaults, and the module validates them** (`ApiRowSettings`:
  `effort`, `thinking`, `reviewMinutes` on the vendor row; `ApiEffective.Of(module, row, overrides)` = the
  row over the environment (`ApiOverrides`: `COAI_LOCAL_REASONING_EFFORT`, `COAI_LOCAL_MAX_TOKENS`,
  `COAI_FEATURE_API_REVIEW_MINUTES`, which every calibration run set explicitly and which keep meaning what
  they meant when SET) over the module's default). `RosterBuilder` asks `ApiRowView.Of(row, overrides)`
  before a launch: a refused row — an effort the vendor does not take, a thinking switch it does not have — is
  EXCLUDED with the module's sentence (`qwen does not take reasoning effort 'ultra' — it accepts low, medium,
  xhigh (and 'none' switches thinking off)`), never launched to be answered 400 after a round trip; an
  accepted row's effective effort, ceiling and switch ride on `ReviewerSettings`, and `ApiRuntime` spells the
  switch as `--thinking off` only when it is off. The whole-review cap is the effective `reviewMinutes`.
  *The environment's effort keeps its old meaning* (the calibration branch's code round, 2026-09-28): a word the
  row's dialect makes nothing of (`none` on every dialect row, `engine`) sends NO effort — the vendor's own
  depth, thinking on — rather than becoming qwen's thinking-off switch (the calibration harness ran qwen with
  `COAI_LOCAL_REASONING_EFFORT=none`); any other word is sent as every calibration run sent it, and when it is
  not one of the module's declared levels `ApiEffective.Unlisted` puts a sentence on the report's `note`.
  `effective.thinkingOn` says what the wire does: a row's own `none` on qwen reports thinking off.
- **`providers` reports the module's view per api row** (`ProviderStatus.Api` → `ApiRowReport`: module,
  price route, capabilities, defaults, effective settings, refusal) — names and values only, never a key;
  absent for every CLI row, whose JSON reads exactly as it did.
- **Nothing measured changed.** `ApiVendorGoldensTests` pinned, BEFORE the modules, the exact request body
  and headers of a sample turn per measured row (recorded goldens in `tests/fixtures/api-goldens`), the usage
  line and exit code a recorded xAI / Alibaba answer is read into, and the classification of every refusal —
  and passed unchanged after. The grok-4.7 and qwen3.8-max measurements of 2026-09-26/27 therefore stand.
  `ApiVendorModulesTests` covers the registry, the capabilities, the refusals, the effective settings and
  the two switch spellings; `AnApiRowIsSettableTests` the row's settings through the roster, the adapter, the
  shim and `providers` (RED first: nine of eleven red before the wiring — no effort applied, no exclusion,
  no `api` in `providers`).

## A vendor's transient 500 is retried like a 429 (2026-09-27, PLAN_feature_review §9.29)

Measured in phase 2 of the reviewer-models measurement: xAI answered 8 of 20 grok-4.7 reviews' calls with HTTP 500
`{"code":"internal","error":"Auth context expired."}` — on first calls and later ones, 74–262 s into the generation,
with the same conversation key, request body and concurrency as the calls that succeeded before and after it (the
recorder's tap: the same key served three turns half an hour before a first-call failure on it; a key's first use
failed once; the Alibaba models were 24 of 24 valid in the same window). A vendor-side transient with an `internal`
code, and the product lost the review: `AskApiMode` reported every 500 as a failed request (exit 70, the body quoted)
and `BoundedScheduler`'s ladder retries only what `RateLimit.Hit` recognises — 429/503 by status, or an OBSERVED phrase.

- **The classification is the module's** (`ApiClassification.Of`): 429 and 503 always; any other 5xx only when its own
  error field (`error` as a string, or `error.message` / `error.code` — the same narrow read as the wrong-key rule) carries
  an observed transient phrase (`TransientPhrases`, today `auth context expired`) → `ApiOutcome.RateLimited` → the shim
  exits **75** with `HTTP 500 Internal Server Error from <endpoint>: <body, redacted and capped>`. A 500 with any other
  body stays a failed request (70), as before — nothing is retried on a guess.
- **The ladder reads it** because `RateLimit.Phrases` gained the observed phrase: the retry is the existing one — 5 s,
  30 s, 60 s, 120 s, jittered, within what is left of the launch's deadline — and it wraps EACH TURN's launch
  (`TurnLoop` calls `RunWithLadderAsync` per turn), and `TurnLoop` trims every turn to what is left of the twenty-minute
  conversation cap, so a retried later turn is bounded by the cap too.
- RED first (`ApiVendorGoldensTests.A_transient_500_whose_body_says_the_auth_context_expired_is_retryable_and_any_other_500_is_not`
  and three rows of `ARefusal_IsClassifiedTheSameWay_OnEveryRow`): `Expected transient to be 75 … but found 70` on every
  row; green after; the plain-500 row still 70 and not `Hit`.

## The feature outline is built from git objects, bounded before a byte is read (2026-09-26, PLAN_feature_review S2.2a)

`FeatureOutlineBuilder` (`runners/Feature/FeatureOutlineBuilder.cs`) turns `base..head` into the
`FeatureOutline` the feature reviewer is sent; what it shows and how it is cut is pure and lives in the
core ([module_core.md](module_core.md), *The feature pack*). Nothing calls it yet — the tool, the session
and the round are S2.2b.

```mermaid
sequenceDiagram
  participant S as caller (S2.2b's stage)
  participant F as FeatureOutlineBuilder
  participant C as ContextAssembler
  participant G as git (ProcessLauncher, 60 s, tree kill)
  participant O as ISourceOutliner (in-process)
  S->>F: BuildAsync(repo, baseRef, headSha, limits?)
  F->>C: ComparisonBase(base, head) — the one merge-base road
  F->>G: diff --numstat -z -M against..head (DiffExclusions)
  F->>G: cat-file --batch-check — head:path AND base:path per file
  Note over F: ReadPlan: deleted, binary, unsupported, over 1 MiB,<br/>past the file cap or the read ceiling → NAMED with size, never read;<br/>a submodule → NAMED with its commit id (no size known here), never read
  F->>G: ONE cat-file --batch — the chosen blob ids only
  F->>O: Outline(language, text) per blob
  F->>G: diff -U0 -M (the * marks), diff -U3 -M (the member hunks)
  F->>F: OutlineComposer.Compose(outlined, OutlineBytes)
  F-->>S: FeatureOutline(base, head, files, section, omissions)
```

| Type | File | Role |
|---|---|---|
| `FeatureOutlineBuilder`, `FeatureOutlineLimits` | `Feature/FeatureOutlineBuilder.cs` | the git half; `Shipped` limits by default, smaller ones in a test |
| `ReadPlan` | `Feature/ReadPlan.cs` | pure: which files are read, decided from their sizes; every other file's reason |
| `CatFile`, `GitObject`, `BlobText` | `Feature/CatFile.cs` | pure parses of `--batch-check` and `--batch` output; a found object is three fields, a SUBMODULE git's two (`<oid> submodule`) — a `commit` of unknown size |
| `NumstatReader.ReadCounted`, `CountedChange` | `Context/NumstatReader.cs` | the same parser, projected WITH the line counts; `Read` is now the projection without them, so existing readers compare changes as before |
| `ContextAssembler.ComparisonBase` | `Context/ContextAssembler.cs` | now public: the builder compares against the commit a code round would — under the builder's own deadline (an optional `timeout`; every other caller keeps the launcher's default) |

- **Sizes first, content second.** One `cat-file --batch-check` asks two names per file — `head:path` and
  `base:path` (the old name for a rename) — so the builder learns every size, whether a path is a blob or a
  submodule, and A/D without a second diff: absent at head is a deletion, absent at the base an addition.
  `ReadPlan` then names, in change-size order and without reading: a deletion; a path with a line break
  (cat-file's input is one name per line); a submodule (named *a submodule at commit `<oid>`; not read*) or
  other non-blob; a binary (numstat's dash); an
  unsupported language; a file over `OutlineLimits.MaxInputBytes`; anything past `MaxOutlinedFiles` or
  past `ReadCeilingBytes` (16 MiB — 2.5× the widest measured range's source, and about five outline
  budgets of it). A file past the cap or ceiling is skipped, not a stop: a smaller file behind it may fit.
- **A submodule is a submodule at a commit, never a deletion** (§9.31 of the feature-review plan, found by
  the D26 live run). `--batch-check` answers a gitlink with TWO fields, `<oid> submodule` — the commit lives
  in another repository, so git prints no type or size — and `CatFile` used to take only three, so every
  submodule read as missing at head and `Changed` classified it `Deleted`: the live pack told its reviewers
  coai had deleted `.agents/conventions`, and `ReadPlan`'s submodule reason was unreachable. The two-field
  shape (and only it: a hex id and exactly the word `submodule`) is a `commit` of size -1, so a moved pin is
  `M`, an added submodule `A`, a removed one still `D`, and the first two are named *a submodule at commit
  `<oid>`; not read* — like a binary or an oversized file, what it is, where it stands, that it was not read.
  Its commit never reaches `cat-file --batch` (`ASubmoduleInTheRangeIsNamedNotDeletedTests`, three real
  submodules on a real repository: RED `Expected outline.Files to be equal to M … but found D`).
- **One batch, parsed by the header it asked for.** The launcher returns stdout as UTF-8 text and git
  declares sizes in BYTES; a valid UTF-8 blob re-encodes to exactly its size and ends where git's newline
  is. A blob that is not UTF-8 no longer measures true, so `CatFile.ParseBatch` resyncs on the NEXT
  expected `"<oid> blob <size>"` header and reports that blob not aligned — named "not valid UTF-8 text",
  never mis-slicing the blobs after it. The batch's stdout ceiling is set from the chosen sizes, so it
  cannot be cut short.
- **Head, never the tree.** Every read is a git object at `headSha`; an uncommitted edit on top of head is
  invisible (`TheOutlineIsOfTheHeadCommit_NotOfTheDirtyWorkingTree`, whose teeth were a mutation reading
  the working tree: the dirty signature appeared).
- **Every git process** runs through `ProcessLauncher` with `GitDeadline` (60 s; the whole batch read
  measured 58–95 ms in S0.2), whose timeout kills the tree — the merge-base and the shallow-history
  fallback of `ComparisonBase` included: until the code review of 2026-09-26 those two ran under the
  launcher's ten-minute default, and the test that promised "every git process" filtered for `diff` and
  `cat-file` and could not see them. A failed or timed-out git throws `ContextException` naming the
  command; a diff cut at its 16 Mi-character ceiling drops the piece the cut landed in and says, in
  `FeatureOmissions.Notes`, what that costs. **The cut piece is found by where the launcher's sentence
  stands** — the LAST line of a cut stream, so only the last piece, and only when the launcher says the
  stream was cut — never by the sentence appearing inside a piece: a changed line that quotes
  `[coai: output truncated` (this builder's own source, the launcher's, a test of either) used to lose its
  file's `*` marks and hunks silently, with nothing named as cut (the same code review). No diff line
  begins with `[`, which is what makes the last-line reading exact. The diffs pass `--no-color
  --no-ext-diff --no-textconv --src-prefix=a/ --dst-prefix=b/`, so a user's diff configuration cannot
  change what `DiffSplitter` reads.
- **Tests** (`FeatureOutlineBuilderTests`) run on a REAL temporary repository with the real
  `TreeSitterOutliner` and a watching launcher (`WatchedLauncher`, shared with the end-to-end scenario):
  A/M/D/R letters, the binary and the unsupported file named with their size at head, a 1 MiB+ file named
  with its size and its blob id absent from the batch's stdin (the positive: an ordinary file's id
  present), `*` on the changed method and not its sibling, the hunk under the method and not the class, a
  changed line quoting the launcher's cut sentence keeping its marks and its hunk, the file cap, the
  deadline on EVERY recorded git process (the fallback road too, on an orphan base), the same bytes twice,
  and the budget property across six budgets (0 to 168 KB): never exceeded, every file outlined or named,
  every cut hunk named by its file AND its outline span, omissions inside the reserve.

## Source on demand — git objects at head, nothing else, never a credential (2026-09-26, PLAN_feature_review S3.1)

`SourceResolver` (`runners/Feature/SourceResolver.cs`) is what a feature reviewer's `sourceRequests`
(plan D4) are answered by. It is a **security boundary**: what it serves goes to another vendor's model,
so every decision below is a refusal first and a service second. Built per round for the round's pinned
`headSha`, shared by every reviewer of that round; the turn loop (S3.2) calls
`ServeAsync(requests, spent)` once per turn and carries the returned `Spent` to the next.

```mermaid
flowchart TD
  R[SourceRequest file · symbol · lines] --> N{index ≥ 8? head not a commit id?}
  N -- yes --> X[refused, no process]
  N -- no --> P{RepoPaths.WhyNotRelative / CredentialFiles / DiffExclusions.WhichExcludes}
  P -- named --> X
  P -- clean --> C{read once per file per round}
  C --> G[git show head:path\nGitHistory.FileAtAsync — the one guarded road]
  G -- not in commit / git failed --> X2[refused, naming the commit]
  G -- text --> B{NUL in the first 8000 chars?}
  B -- yes --> X3[refused: binary]
  B -- no --> D[Redaction.SafeSource — layout kept, nothing cut]
  D --> S{symbol? lines? neither?}
  S -- symbol --> O[outline once per file → SymbolLookup.Find\nqualified names, ≤3 overloads, or the names the file declares]
  S -- lines --> L[clamped to the file and to 400]
  S -- neither --> W[whole file ≤16 KB, else its head + ask for lines]
  O --> K{turn ≤ 64 KB · reviewer ≤ 128 KB}
  L --> K
  W --> K
  K -- fits --> V[ServedSlice — fenced with path, lines, sha]
  K -- over --> X4[not served: budget spent, naming what was dropped]
```

**What is decided before git is asked anything.** The ninth request of a turn, a head that is not a
forty-hex commit id, a path that is not repository-relative (`RepoPaths` — the parser already refused
these, and the resolver refuses them again on its own road), a credential-looking NAME
(`CredentialFiles`, the fixed shapes only) and a lock file or build output (`DiffExclusions` — the same
table the diff is taken with, answered for one path by a glob matcher over `/`-separated paths; a
matcher that reaches its match ceiling withholds the path rather than serving it). A
recording launcher in `ASourceRequestIsServedOrRefusedTests` asserts that none of these starts a
process; `GitHistory.FileAtAsync` guards the path a second time, so the resolver's own check is what
supplies the SENTENCE, not the only thing keeping the read inside the object database.

**Never the working tree.** The read is `CommittedFile.ReadAtAsync` — `git show head:path` through the
one launcher — so an edit not yet committed is not served, and a path through a committed symlink is
a path git answers nothing for (measured: a `120000` tree entry written through the index, a directory
of the same name created on disk beside it, and the file on disk never reached the reviewer). A
non-zero `show` is told apart by `cat-file -e`: *not in the repository at `<sha>`* against *git could
not read it just now; ask again next turn* — and only the second is forgotten by the cache, so a
timeout does not become the round's answer for that file.

**One read per file per round.** A `ConcurrentDictionary<path, Lazy<Task<CachedFile>>>`: two symbols
of one file in one turn, and the whole file in the next, cost one `git show` (asserted by counting the
launcher's `show` requests across two turns). The outline is computed lazily, once, over the REDACTED
text — line counts are unchanged by redaction, and it means no unredacted copy is held for the round.

**What the redaction costs.** File content goes through `Redaction.SafeSource` at the one place text
enters the cache, so no slice can skip it: a vendor-key shape inside a served file arrives as
`sk-[redacted]`, and a value assigned to an identifier the credential words recognise arrives as
`[redacted]` — including when that value is code (`const credentials = load()` → `const credentials =
[redacted]`). That is the operator's decision of 2026-09-26 (content through the existing pass, names
only through the fixed shapes) and it is recorded here rather than softened.

**The caps, and the sentence.** Every number is `SourceBudget`'s, and the trial changed one of them: 48
KB a turn refused more requests than anything else, so a turn is **64 KB**; a reviewer's total stays
128 KB, eight requests a turn, 400 lines a slice, 16 KB for a whole file. A slice that does not fit is
refused whole rather than trimmed — *budget spent: a turn carries at most 64 KB and a reviewer 128 KB
in all; dropped lines 1-400 of src/B.cs (36 KB)* — so the reviewer knows which of its requests it was
about, which the trial's reviewers did not.

**Teeth, watched on 2026-09-26** (twelve plants, two builds): the credential arm removed → git was
asked for `.env` (*Expected launcher.Launched to be empty … found at least one item*); the cache
bypassed → *Expected watching.Reads to be 1 … found 6*; `SafeSource` skipped → the key served whole;
the request cap doubled → *contain 8 item(s), but found 9*; the byte caps quadrupled → the second 36 KB
slice served; the line clamp removed → `(1, 500)` against `(1, 400)`; `**/` untranslated → every
derived glob example red; the suffix match made case-sensitive → `CERTS/SERVER.PEM` served; layout
dropped from `SafeSource` → the tab and newline gone; the qualified match reduced to bare names → every
`Cart.Add` spelling empty; the file-scoped namespace not carried → `App\Billing\…` empty; the outermost
fold removed → class `Cart` served twice; the git read replaced by a working-tree read → the
uncommitted edit and the on-disk file behind the symlink served.

## The pack withholds credential files and redacts content (2026-09-26, PLAN_feature_review S2.2b)

The outline builder is the one place a file's text enters the feature pack, so the source resolver's
two protections (S3.1) are applied there as well — the pack goes to the same third-party models.

- **A credential-shaped name is withheld before it is read.** `ReadPlan`'s first reason is
  `CredentialFiles.WhichPattern` (the fixed D15 shapes, never the credential words): the file is named
  under "Files not outlined" with its size and `withheld — looks like a credential file (<shape>); never
  read`, its blob id never reaches `cat-file --batch`, and so neither its outline nor its hunks exist.
  Before this, `.env.production.ts` was outlined like any TypeScript file and a default argument
  carrying a secret reached the reviewer (`ThePackWithholdsCredentialsTests`, red with the secret in the
  pack).
- **Content passes `Redaction.SafeSource`.** A blob's text is redacted BEFORE it is outlined, so a
  secret in a default argument or an initialiser never reaches a signature; the placed hunk lines are
  redacted after their markers, so the `+`/`-`/` ` and the head line number are kept. The redaction keeps
  every line break, so the outline's spans and the hunks' `@@ +N @@` are still the file's. A file whose
  redaction gave up (it fails closed with `[redacted]` for the whole text) is named as withheld rather
  than outlined as the placeholder.
  **The hunk lines go through it TOGETHER, and then against the file's own redaction**
  (`FeatureOutlineBuilder.SafeHunks`, 2026-09-27, epic 3's code round): a private-key block spans lines
  and its body lines carry no header of their own, so redacted one line at a time a hunk showing a whole
  block lost only the header's first word — and a three-line hunk in the MIDDLE of a nine-line body shows
  no marker at all, nothing a pass over the hunk can see. The file's redaction knows where the block is: a
  hunk line standing at a head line the file's redaction withheld whole is withheld here too, in the file's
  own placeholder (a deleted line sits at the head line that follows it and takes that line's fate). No
  pass crosses a line break, so the count comes back as it went; a redaction that could not finish
  withholds every hunk line rather than serving any.
  (`APrivateKeyBlockIsNeverServedTests.AHunkInsideAKeyBody_WithNoMarkerInView_IsWithheldFromThePack`.)
- **`StageRules.Feature`** (`runners/Context/StageRules.cs`) — the feature stage's rules tier, collected
  at the full `RuleFiles.DefaultBudgetBytes` (D18; 90 000 bytes since 2026-10-16, 93 301 since 2026-11-06): the code review's order (the language doctrines,
  security, testing, reuse, style, the knowledge base) and then the rules a feature breaks ACROSS
  epics — reliability, scenario tests, planning docs, HTTP contracts, platform limits.
  `StageRulesTests.EveryTierEntry_ResolvesInThePinnedConventionsMount` covers the new tier.
- **The composer's hunk reserve** (`FeatureBudget.HunkReserveBytes`, the core's half — see
  [module_core.md](module_core.md)) changes what the builder's section holds on a wide range: the
  consultant 41 → 278 hunks, the S8 notices 0 → 302, every section still under 168 KB.

## One reviewer, one conversation, one terminal outcome — the turn loop (2026-09-26, PLAN_feature_review S3.2)

A feature reviewer that asks for source is served it and asked again, inside the slot it already holds.
The scheduler owns the LOOP and knows nothing about source or prompts; the stage owns what a turn IS.

```mermaid
sequenceDiagram
  participant B as BoundedScheduler (slot held)
  participant L as TurnLoop
  participant E as ReviewerExecutor (ladder per turn)
  participant C as IReviewerContinuation
  participant R as SourceResolver (one per round)
  B->>L: RunAsync(work) — cap = timeout × (1 + FollowUps), read on the scheduler's _clock
  loop turn k
    L->>E: RunWithLadderAsync(work bounded by min(own timeout, cap left))
    E-->>L: Ok | TimedOut | NonZeroExit | …
    alt not Ok
      L-->>B: outcome with EarlierTurns — one terminal failure
    else Ok
      L->>L: EarlierTurns += (k, usage, elapsed) — before anything else can fail
      L->>C: AfterAsync(k, ok)
      C->>R: ServeAsync(requests, spent)
      R-->>C: ServedTurn (served, refused, spent)
      C-->>L: Next(work: base + tail, its repair, a new continuation) | Stop(why)
      alt Stop
        L-->>B: Ok with Turns, Served, EarlierTurns (the last turn taken back off)
      else Next
        L->>B: progress "running" — "turn k answered; asking turn k+1 — served …"
      end
    end
  end
```

- **`IReviewerContinuation`** (`Reviewers/ReviewerContinuation.cs`) is the seam: `FollowUps`, and
  `AfterAsync(turn, ok, ct)` → `TurnDecision.Next(work, note)` or `Stop(why)`. `ReviewerWork.Continue`
  defaults to `ReviewerContinuation.None` (a single turn — every stage but the feature review, and the
  feature review under `COAI_FEATURE_SOURCE_FOLLOWUPS=0`). It answers a whole `ReviewerWork` — launch AND
  repair — because the repair of turn N must be composed from turn N's own prompt. Nothing about it needs
  the scheduler: a caller holding no slot could ask the same question after each launch, which is the
  shape the plan-round consultation asked about, and the reason the loop is its own class.
- **`TurnLoop`** (`Reviewers/TurnLoop.cs`) runs inside `LaunchAsync`, so the slot is held for every
  turn, the rate-limit ladder runs per turn (a 429 on turn 2 retries turn 2), the per-provider peak never
  rises for a second turn, and the stand-down count — which reads the ONE `Outcome`-carrying progress
  report — moves once. Each turn runs under its own deadline (the invocation's, set by the roster to the
  reviewer timeout) and the conversation under `timeout × (1 + FollowUps)`; a turn that times out or a
  cap that is reached is one terminal `TimedOut`: every turn's usage on it, the earlier turns' findings
  discarded (a failed later turn is a failed reviewer — standing on findings made while waiting for
  source could give a false proceed), the slot released by the scheduler's `finally`. No new outcome
  subtype: `ReviewerNotices.ByType` and its census are untouched.
- **Usage survives a failed later turn.** `ReviewerOutcome.EarlierTurns` (`IReadOnlyList<TurnUsage>`,
  on the BASE) carries every answered turn out on whatever ends the reviewer — a timeout, an exit, an
  unparseable answer, the round's cancellation (the scheduler's catch reads `loop.Earlier`). An answered
  turn is added BEFORE the continuation serves anything, so a cancellation while serving keeps it —
  and what is added is the turn's `LastTurnUsage`, every launch of it, not `Usage` (the answering
  launch's alone): a turn whose first launch answered junk and whose repair was rate limited carries
  that billed first launch forward on the ladder's retry as `EarlierLaunches`, and recording `Usage`
  dropped it from the turn's ledger line and the round total whenever the turn CONTINUED (found by
  epic 3's code round, 2026-09-27; `AContinuingTurnsEarlierLaunches_AreOnItsLedgerLine_AndInTheRoundTotal_Once`,
  red with `1000L` where 1700 was owed). `Ok`
  gained `Turns`, `Served` (one line per follow-up: `turn 2: served src/Shop.cs Sell (17-21 of 22); not
  served …`); its `Usage` stays the LAST turn's. `TotalUsage` lives on the BASE since 2026-09-26, beside
  `LastTurnUsage` and `EarlierLaunches` (a failed repair's malformed first attempt — *A failed repair still
  counts the malformed attempt* above). `UsageLedger.Record` writes one line per turn from these — the
  terminal line with the last turn's own seconds and `LastTurnUsage` — and `LiveRound.Finish` adds each
  reviewer's `TotalUsage` into the round's total. The reviewer's note on the round record reads `N turns; source: …` when
  there was more than one turn, and is what it always was otherwise.
- **`SourceConversation`** (`Feature/SourceConversation.cs`) is the feature stage's continuation:
  immutable across turns (each `Next` carries a NEW instance with the spend, every slice served so far,
  and whether the tail said FINAL — two reviewers of one round share the resolver and never a spend).
  It stops on no request (valid or refused), after a FINAL turn (the cap: `turn ≥ 1 + FollowUps`), and
  marks the next turn FINAL when `ServedTurn.Exhausted` — the budget. The tail is `TurnTail.Render`
  ([module_core.md](module_core.md)); `buildTurn(tail)` is the roster's composer, `base + tail` for the
  launch and `repairBase + tail + RepairInstruction.Text` for the repair, so the base is byte-identical
  across turns (D25) and the repair is that turn's. `SourceTurns` (`Off` | `On(resolver, followUps)`) is
  how the stage hands it in. **`RepairInstruction.Text`** moved out of the roster for this: one text,
  used by both composers.
- **A resolver failure is a refusal, never an exception out of the turn.** `SourceResolver` reads each
  file under its own `ReadDeadline` (30 s; a constructor argument for tests): a read the deadline ends is
  `not served: path — timed out: git did not answer within 30 s; ask again next turn`, a launcher that
  throws is `git could not read it just now; ask again next turn`, and both are transient — not kept in
  the round's cache, so the next turn asks git again. The round's own cancellation still propagates. A
  slice refused for the REVIEWER's cap carries `OverReviewerCap`, which is what makes the budget a stop.
- **Cached tokens per turn.** `ApiRuntime.ReadUsage` reads `tokensCached` off the shim's line,
  `LocalAsk.ReadResponse` reads `prompt_tokens_details.cached_tokens` for it, `ClaudeRuntime` names
  `cacheReadInputTokens` as the cached subset beside counting it as billed input, `UsageParser` reads
  codex's `cached_input_tokens`; `RoundAudit`'s answered line says `over N turns`, `(N cached)` and
  `source: …`. That number, per turn, is what decides whether C3 gets its own plan (D25).

## The deadline classes read one injectable clock — the ACP client, the turn loop, the source resolver (2026-10-21, E4 of `todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp_E4.md`)

Three classes in this module decide an outcome by a deadline, and tests that raced those deadlines against wall time lost on a loaded machine (C5, C23, C13 — the cold start of a process was paid out of the budget under test). Each now owns ONE optional
`TimeProvider` (`TimeProvider? clock = null`, `_clock = clock ?? TimeProvider.System`) that every budget deciding the outcome reads; the product runs on the system clock and a test hands a `ManualClock`. The contract, the inventory with line numbers, the
structural scan that guards it and the REDs per story are in [module_tests.md](module_tests.md) (*The suite is deterministic — E4 S1…S5*); the class-side facts are here. **Nothing is threaded through `PanelService` or `RoundEngine`** (plan D3).

```mermaid
flowchart TD
  subgraph acp["AcpClient (runners/Acp) — one _clock"]
    turn["TurnAsync: turnTimer = CancellationTokenSource(ask.Deadline, _clock)<br/>deadline = linked(ct, turnTimer.Token)"]
    usage["UsageAsync: session/prompt WaitAsync(usageBound, _clock)"]
    graces["SettledAsync DrainGrace · AcpTransport.EndAsync · AcpSession graces<br/>SYSTEM clock — teardown, bound a real pipe"]
  end
  subgraph sched["BoundedScheduler (runners/Reviewers) — _clock"]
    loop["TurnLoop(runTurn, onProgress, _clock)<br/>cap = timeout x (1 + follow-ups) · each turn's elapsed"]
    stopwatches["queue and conversation Stopwatches (reports)<br/>429 ladder Stopwatch + Task.Delay<br/>SYSTEM clock — named in the scan's allow-list"]
  end
  subgraph resolver["SourceResolver (runners/Feature) — one _clock"]
    read["ReadWithinDeadlineAsync: readTimer = CancellationTokenSource(_readDeadline, _clock)<br/>deadline = linked(ct, readTimer.Token)"]
  end
  turn -->|"ends Deadline; a caller's cancellation still reads Cancelled"| out1["AcpOutcome"]
  usage -->|"never changes the first prompt's end"| out1
  loop -->|"left = cap - elapsed; launch while anything is left"| out2["ReviewerOutcome.Ok / TimedOut"]
  read -->|"deadline struck: not served - timed out"| out3["Reading refused, transient"]
```

**The ACP client (S2).** `AcpClient` (`runners/Acp/AcpClient.cs`; the clock is the last constructor parameter, `:31`, field `:34`). The turn's deadline is its own timer source on the clock, declared BEFORE the linked source (`:126-127`) so the link is disposed first and a timer
firing between the two disposals meets a disposed link; the old `CreateLinkedTokenSource(ct)` + `CancelAfter(ask.Deadline)` is gone. `ct.IsCancellationRequested` still separates a caller's cancellation (`Failed(e, true, …)`, end `Cancelled`) from the deadline (`Deadline`). The timer
now starts a few microseconds before the session exists (before `new AcpSession`); a preemption between the two can observe it, so nothing claims otherwise — the tests assert only that the TIMER decides the turn's end. The `/usage` bound is `.WaitAsync(usageBound, _clock)` (`:223`) and still
never changes the first prompt's end, answer or exit. A deadline of zero or less (or past the one-day `MaxDeadline`) is refused before any start, so no zero reaches the new source. **On the SYSTEM clock, on purpose** — the teardown: `SettledAsync`'s `DrainGrace` (`:267`), `AcpTransport.EndAsync`'s `_draining.CancelAfter(DrainGrace)`
(`AcpTransport.cs:234`), `AcpSession.NotifyAsync`'s `GraceWait` source (`:175`), `WaitUntilQuietAsync` (`:186-197`) and `WatchExitAsync`'s `Task.Delay(ExitGrace, ct)` (`:265`) each bound how long a REAL pipe may still deliver bytes after the end — `WatchExitAsync`'s 300 ms lets a buffered
answer through before the pending requests are broken, so it is a grace on real pipe progress, not "after the outcome is decided". On a manual clock nobody advances they would turn a bounded wait on a real pipe into a hang; the structural scan allows `SettledAsync`'s site by name and a remark there says why.
A test therefore does not advance anything for the teardown: after the last advance the assertions run in real time, bounded by `GraceWait` + `DrainGrace` (3.5 s), and still find the received answer kept and the agent gone.

**`TurnLoop` (S4)** (`runners/Reviewers/TurnLoop.cs`; clock last constructor parameter, `:29-32`, `_clock` `:34`). The conversation's elapsed and each turn's elapsed are `_clock.GetTimestamp()` / `GetElapsedTime(…)` (`:50`, `:79`, `:86`, `:89`) — the old single `Stopwatch` and its five reads. The
per-turn TIMER is not here: it is the launcher's (or the test's stand-in), so the loop's arithmetic is the only thing the clock moves. **A turn is launched whenever ANYTHING is left** (`left <= TimeSpan.Zero` is the only no-launch case, which answers `TimedOut` with `Usage.None`), bounded to what is left
(`Within`/`Bounded`) — so `timeout × (1 + follow-ups)` made of exact turns gives a final launch bounded to the remainder unless the remainder is exactly zero. That is what makes the counts exact on a manual clock: 400 ms turns under a 700 ms timeout and one follow-up (cap 1.4 s) are four launches
(timeouts 700, 700, 600, 200 ms) and three earlier turns; 300 ms turns under a 900 ms `ConversationCap` are three launches and three earlier turns. The same arithmetic is what S5 pins for the round (`RoundDeadline.For`, `src/Server/Rounds/RoundDeadline.cs`).

**`BoundedScheduler`'s one-clock rule (S4).** The scheduler already owned `_clock` (`BoundedScheduler.cs:103`, the reading a stated rate-limit reset is judged against — *Only the ladder's decision changes* above). It now also hands that clock to the loop it builds: `new TurnLoop((turn, token) => RunWithLadderAsync(…), onProgress, _clock)`
(`:463`). The rule is "a loop inside a scheduler on clock X is on clock X": one clock per scheduler, not a new parameter anywhere above it (`PanelService` still constructs the scheduler with the default). **What it does not claim:** the scheduler's own five `Stopwatch`/`Task.Delay` sites stay on the system clock and are
named in the scan's allow-list — the two queue `Stopwatch`es (`:291`, `:366`) and the conversation's reported `Stopwatch watch` (`:462`) only REPORT; the 429 ladder's `Stopwatch` (`:617`, judged against the ladder's budget beside a `_clock.GetUtcNow()` reset reading at `:675`) and its `Task.Delay(wait, ct)` (`:686`) decide
and are DEFERRED — named, not moved, until a 429-ladder failure is kept (decision D5; plan Q4). The ladder therefore still mixes a `Stopwatch` elapsed with an injectable reset clock; the plan records that as the pattern it names and defers, not as sound.

**`SourceResolver` (S4)** (`runners/Feature/SourceResolver.cs`; `clock` after `readDeadline`, `:45`, `_clock` `:48`). One file's read deadline is its own timer source on the clock, declared before the link (`:203-204`); `deadline.IsCancellationRequested && !ct.IsCancellationRequested` still names OUR deadline, so a read the deadline ends is
`not served: path — timed out: git did not answer within 30 s; ask again next turn`, transient, and the turn goes on with what was served. A zero `readDeadline` (a test's value only: the three product construction sites pass none and get `SourceBudget.ReadDeadline`, 30 s) is out synchronously and refuses the read the same way. The launcher's own per-process timer
(`GitHistory.RunAsync`, `Timeout = Budget`) is a callee and is not seamed here (it is the gated story S6, C4).

**Not seamed on purpose.** `ReviewSnapshots`' `MaxElapsed` (60 s) is a host safety ceiling that protects a person's machine from one copy that never ends; a seam without a RED is refused (D3) and a ceiling on a manual clock nobody advances would turn a runaway copy into a hang — it stays on the system clock ([module_server.md](module_server.md), *the conversation's place*).
`ProcessLauncher`'s timers and `ReviewerExecutor`'s `Stopwatch spent` are callees none of the E4 REDs races; `ProcessLauncher` is the subject of the gated S6 (`AReaderIsEndedWithItsTreeTests`, C4 — opens only when a failure of it is kept).

## A codex row on an endpoint with no model is refused (2026-10-03, PLAN_refuse_an_endpoint_row_without_a_model)

`RuntimeResolution.ReadinessOf(vendor, hasVaultKey, hasServerToken, model)` refuses a `codex` row that has a base URL, a key,
and an empty (or whitespace) model. It answers `unavailable` with a note that names the row and the endpoint, and says
to pick a model that endpoint lists (≡ on its card). With no `-m` (`ReviewerRuntime.ModelArgs`), the Codex CLI sends
its own default model id to that endpoint, which does not serve it, so every review on the row failed there. The
failure read as the endpoint's, not as the empty choice it was.

- **It is the one predicate, read from both directions.** The round's roster (`PanelService.CanRun` → `AuthFor` →
  `PanelService.AuthOf` → `ReadinessOf`, with `ProviderSettings.Model`) drops the row before launch, and `providers`
  (`VendorProbe`'s CLI path, which now takes the model as its api path already did) reports the same note. The
  extension's existing card badge then reads "openrouter cannot review: …", with no extension change.
- **`AuthOf` is unchanged and answers credentials only.** `ReadinessOf` is the separate question: auth first (a row
  with neither a key nor a model is told about the key), then the model. The first version put a nullable `model`
  parameter on `AuthOf`. The code round rejected that: doctrine §4 allows no such nullable, and `ExclusionReason` had
  to reach around it.
- **Null is no model.** An omitted settings field can arrive null under the source generator (doctrine §4a).
  `ParseVendors` already coalesces `Model` and `BaseUrl` to empty (`PanelSettings.cs:1182-1183`), and the rule treats
  null, empty and whitespace alike anyway. The plan round's first answer claimed the model was never null, and that is
  corrected here.
- **The model stays out of `VendorIdentity`**, by that type's own rule: a model belongs to a launch. It travels as a
  parameter, as `hasServerToken` does.
- **The round's model-facing sentence** (the `ExclusionReason` overload that takes the model) is "no model is chosen for its endpoint", written by this
  side, never the row's text.
- **Unchanged:** a plain codex row (no base URL) still runs on the CLI's default. `api`, `local` and `remote` rows
  have their own checks.

Tests: `RuntimeResolutionTests` (+7), `LocalReviewerRunsTests` (+1, the round's predicate), `VendorProbeTests` (+1,
`providers`). All were RED first. Teeth on the source, rebuilt each time:
- the round not passing the model → 1 red;
- the probe not passing it → 1 red;
- the rule removed → 5 red.

## A row is run by its runtime — never by its id (2026-10-04, PLAN_one_model_catalog.md E2.1)

The catalog makes several rows on one runtime ordinary (`claude`, `claude-2`), so three places that read the row id
as if it were a program or a runtime were corrected:

- **The probe runs the runtime's CLI.** `ClaudeRuntime`, `CodexRuntime` and `GeminiRuntime` declare
  `DefaultExecutable` (`claude`/`codex`/`gemini`); the interface default was the row id, so `providers` started a
  program called `claude-2`. Launch and probe read the one property (`ARowIdIsNotAProgramTests`).
- **What a reviewer is told it holds is decided per reviewer.** `IReviewerRuntime.ReadsTheCheckout` (default true;
  false for `ApiRuntime`, `LocalRuntime`, `RemoteRuntime`, which get the change in the prompt and nothing else) and
  `Server/Rounds/ReviewerMaterial.For(hasCheckout, runtime, stageReads)`, called per item in `RosterBuilder`. A code
  round with a worktree had told an api row, a local model and a Team server "you have the checkout read-only".
- **An unknown runtime is refused by name.** `PanelSettings.RuntimeOf` keeps a name it does not know (it was coerced
  to `codex`, which ran the Codex CLI on the person's account for a row set to something else); `NameOf` answers it
  before the base-URL arm; `For` falls back to the row id only when the row names NO runtime. The probe and the
  round's exclusion both say `RuntimeResolution.NoAdapterFor(vendor)`: the runtime by name and every runtime this
  build runs (`AnUnknownRuntimeIsRefusedByNameTests`).

```mermaid
flowchart LR
  R["row: id, runtime, baseUrl"] --> N{NameOf}
  N -->|local / remote / api| A[that adapter]
  N -->|"named, unknown"| X["no adapter → NoAdapterFor: 'llama.cpp' is not one this build runs"]
  N -->|baseUrl| C[CustomCodexRuntime]
  N -->|named runtime| B[Named runtime, row id travels with it]
  N -->|"no runtime"| I["the id decides (Named ?? Default.Find)"]
  A & C & B & I --> M{"ReadsTheCheckout?"}
  M -->|yes, worktree mounted| K[told: checkout]
  M -->|no| S["told: what the stage gives (change / outline)"]
```

## A prompt file does not outlive its launch (2026-10-05, PLAN_one_model_catalog.md E2)

An api, local or Team server reviewer reads its prompt from a `.prompt` file its runtime writes into the round's
answers directory, which was swept only after six hours — with the change under review in it, and from epic 2 the
person's system prompt for the row. `ReviewerInvocation.TempFiles` names what a launch wrote for its child (the three
runtimes set it; a CLI reviewer, fed on stdin, has none), and `BoundedScheduler.RunWithLadderAsync` deletes them in a
`finally` when the turn ends — answered, failed, timed out or cancelled; every retry of the ladder reads the same file,
and a later turn of a conversation builds its own. A file that cannot be deleted then is left to the sweep rather than
failing a finished review (`APromptFileDoesNotOutliveItsLaunchTests`, `ARuntimeNamesThePromptFileItWroteTests`, RED first).

## Two answers a runtime gives about a row's system prompt (2026-10-05, PLAN_one_model_catalog.md E2.2)

- `IReviewerRuntime.CarriesTheRowsPrompt` (default true; `RemoteRuntime` false — on a Team server the operator decides).
- `ReviewerInvocation.Redact`: texts the launch was given that must not come back out of it. `ReviewerExecutor`
  replaces each in the process result (stdout and stderr) with `[the row's system prompt]` right after the launcher
  returns, so every tail, transcript and reason is cut from redacted streams.

## A consultant on an api row, or on somebody else's endpoint (2026-10-05, PLAN_one_model_catalog.md D9 / E2.3)

- **Codex CLI on an endpoint** (OpenRouter, DeepSeek): `CodexConsultant` used to build its own argv without the
  endpoint runtime's provider, so such a row would have reached OpenAI's service with the endpoint's key — which is why
  `ConsultantResolution` refused it. `CodexRuntime.ProviderArgs` / `KeyEnvironmentVariable` now expose the four `-c
  model_provider…` overrides and the key variable the reviewer has always used, and the consultant carries them on
  EVERY turn — `exec` and `exec resume` alike — with the key in the endpoint's variable, never `OPENAI_API_KEY`
  (`AnEndpointConsultantKeepsItsProviderTests`). A plain codex consultant is unchanged.
- **An api row**: `ApiConsultant`, which answered question rows only, is widened to `IConsultantRuntime`. A stuck
  turn is one completion through `--ask-api` (the reviewer adapter builds the whole shim invocation, bound to the
  consultation's answer schema), and the vendor keeping no conversation it is `ConsultantMemory.WeRemember` with a
  32 KB carry budget — twice the local route's (`AnApiRowConsultsTests`).
- `ConsultantResolution.For` resolves both; `shared/feature-availability.json` lists `api` among the consulting runtimes.

## A Team server row sends contract 2 (2026-10-05, PLAN_one_model_catalog.md E2.5)

- **`RemoteAsk.ContractVersion` is 2**, as is the extension's `CONTRACT_VERSION` (each half pins it in a test).
- **The roster** gives a remote row its own `CliEffort` (`RosterBuilder.EffortFor`) and its system prompt as
  `ReviewerSettings.SystemPrompt` (`FieldPromptFor` — exactly where `InstructionFor` leaves it out of the body).
  `shared/feature-availability.json` marks remote's effort `probe`: the server judges it per vendor.
- **`RemoteRuntime.Build`** adds `--effort <level>` and `--system-prompt-file <path>` only when set — the prompt in a
  `.system` file beside the prompt file, never argv — and both files are `TempFiles`.
- **`--ask-remote`** reads the file, sends both fields (`RequestBody`, left out when empty), and turns the answer into
  ONE sentence (`RemoteAsk.NotAppliedMessage`): each field a contract-2 server dropped or lowered, with its reason;
  against a server that says contract 1 (or nothing), every field sent. The sentence rides the usage line
  (`notApplied`) on stdout.
- **The reviewer's note.** `IReviewerRuntime.NotApplied(invocation, result)` (empty by default; `RemoteRuntime` reads
  the usage line) reaches `ReviewerLaunch.NotApplied` and `ReviewerOutcome.Ok.NotApplied`, and `TurnLoop.Note` puts it
  in the reviewer's progress note — "sent" is never shown as "applied".

Tests: `ATeamServerRowSendsContractTwoTests`, and the real-binary scenario
`RemoteShimScenarioTests.ContractTwosFields_GoOut_AndWhatTheServerDidNotApply_ComesBackForTheReviewersNote`.

```mermaid
sequenceDiagram
  participant R as RosterBuilder
  participant A as RemoteRuntime
  participant S as --ask-remote shim
  participant T as Team server
  R->>A: ReviewerSettings (ReasoningEffort, SystemPrompt)
  A->>S: --effort, --system-prompt-file (a file, not argv)
  S->>T: POST /api/reviews {effort, systemPrompt}
  T-->>S: 202 {dropped, clamped} + X-Coai-Contract
  S-->>A: usage line {tokensIn, tokensOut, notApplied}
  A-->>R: Ok.NotApplied → the reviewer's note
```

### Epic 2 code round fixes (2026-10-05, coai session 589a145b)

- `IReviewerRuntime.TakesItsOwnTimeout` (false for `ApiRuntime`) replaces the roster's `is not ApiRuntime` check.
- `RosterBuilder.EffortFor` gives a runtime outside claude/remote/local NO effort — the panel's local-engine setting was
  handed to every other runtime. The row's instruction is computed once for the body and the redaction list.
- `CodexConsultant` takes a `CodexRuntime` (no cast that could fall back to OpenAI's service with an endpoint's key);
  `ConsultantResolution` refuses a codex row whose runtime resolves to anything else.
- `PersonInstruction.PlacedIn` returns the prompt unchanged when it has no contract heading; `HasContract` asks first.

### PR #686 review threads (2026-10-05)

- **A launch made once owns its files.** `ReviewerExecutor.LaunchOnceAsync` deletes the invocation's `TempFiles` in a
  `finally`; a consultation turn (`ConsultantTurn`) and a question row (`QuestionRowLaunch`) launch through it, because
  the scheduler's cleanup never ran for them and an api consultant's prompt file outlived its turn. A review keeps
  its cleanup in `BoundedScheduler` (a retry launches the same invocation again). One `LaunchFiles.Forget` for both.
- `ConsultantCheckMode.IsModelCheck` holds the mode predicate; a real-binary test pins the `--check-model` dispatch.

## An api row's stream switch reaches every api launch (2026-10-06, research/PLAN_api_streaming.md)

`ReviewerSettings.Stream`, and ONE helper, `ReviewerSettings.WithApi(ApiEffective)`, that carries an api row's effort,
ceiling, thinking switch and stream into launch settings. The roster (`RosterBuilder`), the consultant and the model
card's ✓ Check (`ConsultantTurnInputs`) and the question consultant (`QuestionFanOut`) all call it; a test keeps any
of them from carrying the fields by hand again. `ApiRuntime.Build` adds `--stream on` only when the row's switch is
on, so every launch before the switch is spelled as it was.

## A row's fast mode reaches every codex and claude launch (2026-10-07, research/PLAN_fast_mode.md, Story A)

`ReviewerSettings.Fast` (`Core.Catalog.FastMode`: `Off` — the default —, `On`, `Cli`) is set from the row at all three
places a row becomes a launch (`RosterBuilder.SettingsFor`, `ConsultantTurnInputs.Plain`, `QuestionFanOut.SettingsFor`)
and read by the runtime that has a tier:

- **codex** — `CodexRuntime.TierArgs`: `-c service_tier=default` for Off, `=fast` for On, nothing for Cli; nothing at all
  on somebody else's endpoint (a provider override — `CustomCodexRuntime`, `DeepseekRuntime` — has no codex tier). The
  reviewer argv and all three consultant branches (stuck, resumed, question row) take it from the one method. Unquoted,
  as `sandbox_mode=read-only`. Measured (`research/RESULTS_fast_mode_measured_2026-10-07.md`): codex reads and checks the
  key per model and DROPS an unadvertised value with a warning — never a refusal.
- **claude** — `ClaudeFastMode.Args`: `--settings <file>`, the file holding exactly one key, `fastMode` (documented
  headless spelling), as a path because an inline JSON argument's quotes are re-tokenised by an npm `.cmd` shim. The
  files (`fast-mode/fast-on.json`, `fast-off.json` under the data folder) are written only when missing or different,
  through a temp file of the write's OWN (a GUID name) moved into place, one writer at a time in the process — 32
  parallel launches on one shared temp name made one fail (`ManyLaunchesAtOnce_AllGetTheFile_NoneFails`, the code
  round). A launch with no data folder sends no flag rather than read a file from a shared temp folder another local
  user could plant first. `fast-mode/` is in `shared/data-inventory.json` as written again by itself (not moved). Only a model `shared/feature-availability.json` lists has the tier (the Opus family, alias and
  `[1m]` suffix included); any other, and an empty model, is sent nothing in either state.

Which runtime and model has a tier is data: the `fastMode` block of `shared/feature-availability.json`
(`FeatureAvailability.FastMode` / `HasFastTier`, one row per runtime, refused whole when a runtime has none or two, or
when a row's `models` does not match its source — a `models` source lists its models and every other lists none —
the extension's generator checks the same, `FAST_RULES`).

### The codex floor: a release that refuses Off is not told Off (2026-10-07, research/PLAN_codex_tier_floor.md)

Measured (`research/RESULTS_codex_service_tier_versions_2026-10-07.md`): codex **0.110.0 through 0.130.0** take only
`fast` or `flex` for `service_tier`, and refuse `-c service_tier=default` at config load — exit 1, before any request,
naming a `config.toml` the person never edited. 0.107.0 and older ignore the key; 0.131.0 and newer accept it. So from
coai-mcp 0.44.0 every Off codex launch on those releases failed. Three parts make it not happen:

- **The range is data.** The codex row of `fastMode` carries `"refusesStandard": { "from": "0.110.0", "through":
  "0.130.0" }`, read onto `FastModeRow.RefusesStandard` (a `ReleaseRange`, compared as NUMBERS — `0.12.0` is below
  `0.110.0`; `ReleaseRange.None` on every other row). A range that is not `X.Y.Z` at both ends, ends before it starts,
  or sits on a row other than codex refuses the whole seed — in `FeatureAvailability.RangeOf` and in the extension
  generator's `FAST_RULES` alike (the TS side checks it, and neither generates nor uses it).
- **The installed release is asked, every launch path, never cached.** `CodexTierSupport.ProbeAsync` runs
  `codex --version` through the shared `IProcessLauncher` (10 s ceiling; the launcher kills the whole tree at it —
  `ProcessLauncher.EndItAsync`), reads `codex-cli X.Y.Z` and answers `Accepts`, `RefusesStandard` or `Unknown` (did not
  start, timed out, exited non-zero, named no release). The answer is `ReviewerSettings.CodexTier`, default `Unprobed`.
  It is asked only where it can change the argv — `CodexRuntime.TierDependsOnRelease`: an Off row on codex's own
  service — and per site:
  - a review round (plan, code, document, feature): `RosterBuilder.CodexTiersAsync` asks each distinct runnable codex
    executable once, the stage passes the `CodexTiers` into `BuildWork`, and `SettingsFor` copies it onto every codex
    row — the security lane's too, through `Security(tiers)`;
  - a consultation turn and the consultant check: `CodexConsultant.PrepareAsync` (the `IConsultantRuntime` hook claude
    already used; it never refuses, and the answer rides the preparation's note into the log);
  - a codex question row: `QuestionRowLaunch.TierProbedAsync`, through that same `PrepareAsync`, inside the row's
    deadline. Claude question rows are untouched (`todo/PLAN_a_question_row_on_an_old_claude.md`).
- **`TierArgs` reads it.** Off on `RefusesStandard` sends NO tier (the release has no way to say "standard"); On sends
  `fast` on every release; Cli sends nothing; `Unprobed`, `Unknown` and `Accepts` send `default` exactly as before.

**Why `Unknown` still sends `default`** (the plan round's finding 4): omitting the tier on a version nobody could read
would let a person's own `service_tier = "priority"` make every review fast at 2–2.5× the cost, unasked — the reason
Off exists. `Unknown` arises when `--version` cannot run (then the launch cannot either) or prints a shape no release has
printed (only a future one could, and those accept `default`) — or names TWO releases, as a wrapper's banner before the
CLI's own line would (the code round: neither is believed). If the refusal is met anyway, `VendorDiagnosis` names it —
``unknown variant `default`, expected `fast` or `flex` `` → "update codex to 0.131 or newer. Or set this row's fast mode
to 'As the CLI is set', which then runs on whatever tier your codex config asks for", kind `UnknownOption`. Updating
comes first because the other way out follows the person's config, which may ask for the dearer tier.

`RosterBuilder.BuildWork` takes `codexTiers` as a REQUIRED argument, beside `stage` and for the same reason: a stage that
forgot to ask would otherwise have compiled and failed every launch on 0.110–0.130. A caller that does not ask —
every test that builds a roster by hand — passes `CodexTiers.None` and says so.

```mermaid
sequenceDiagram
    participant Site as Round / consult / question row
    participant Probe as CodexTierSupport
    participant CLI as codex --version
    participant Args as CodexRuntime.TierArgs
    Site->>Probe: ProbeAsync (Off row on codex's own service only)
    Probe->>CLI: --version (10 s, tree killed past it)
    CLI-->>Probe: codex-cli X.Y.Z
    Probe-->>Site: Accepts / RefusesStandard / Unknown
    Site->>Args: ReviewerSettings.CodexTier
    Args-->>Site: Off+RefusesStandard: no tier, else as before
```

## A round has an identity on the wire, and every launch says what it is and how long it can wait (2026-10-11, story 4.1 of `research/PLAN_every_round_is_counted.md`)

The client half of epic 4. One `POST /api/reviews` was one role for one vendor and carried nothing that tied launches
together (symptom 3 of the plan), and the shim's own waiting deadline was fixed when the invocation was BUILT, so a
repair with forty seconds left still told the Team server it could wait six hundred (the risk consultation for epic 4).

- **The key.** `RoundEngine.RunStageAsync` mints `RoundKeys.Mint()` — 128 random bits as 32 lower-case hex characters
  (`RandomNumberGenerator.GetHexString`) — beside the round's number, once per round that RUNS; `again`, the escalation
  ladder and a person's Continue/Fix come through the engine again and so get a new one. Random, not a hash: `sessionId`
  is eight hex characters and the number restarts with the budget counter. It is kept on `RoundRecord.Key` (the session
  file, from the running record's first save — `LiveRound`) and projected to `rounds.round_key` (schema step 21,
  `Schema.TheRoundsKey` — [module_server.md](module_server.md)). Not the `(session, stage, number)` triple the log calls a
  round key (`RoundKeyDto`): that names a place in a journal.
- **Every launch carries it.** The engine stamps `ReviewerInvocation.Round` on every piece of the work the stage built —
  each reviewer's first launch and its repair, the security lane's included (`RoundWork.InRound`) — so a retry (the same
  invocation launched again) and a follow-up (`IReviewerRuntime.FollowUp` derives it from the first with `with`) carry it
  by construction, and a conversation's later turn, which the feature stage builds fresh, is handed its first turn's by
  `TurnLoop` (`InRound`). A launch outside a round — a consultation, a question row, a probe — has none.
- **What a launch IS.** `ReviewerInvocation.Attempt` (default `first`) is stamped where the decision is taken: `retry` by
  `BoundedScheduler.LadderAsync` on the launch after a wait, `repair` / `followUp` by `ReviewerExecutor.RunAsync` on its
  second launch — the same word the ledger's `LaunchPart.Attempt` writes for that line. The wire never carries `rotated`:
  that is the Team server's own word for a job that took two accounts, and the server drops any other word with a note.
- **`IReviewerRuntime.ForLaunch(invocation)`** — a new seam with an identity default, called once per launch by
  `ReviewerExecutor.LaunchAsync` immediately before the process starts: the launch AS IT WILL START, given what was
  decided after `Build`. Only `RemoteRuntime` overrides it: `--timeout-seconds` (`LocalAsk.ShimDeadlineSeconds`) and
  `--vendor-timeout-seconds` (`VendorBudgetSeconds`) are re-derived from the launch's EFFECTIVE `Request.Timeout` —
  what `RetryLadder.WithinRemaining` / `Lesser` and the turn loop's `Bounded` shortened — and `--attempt` and `--round`
  are set from the invocation (`WithFlag`: in place where the flag is there, else appended, so a launch rebuilt twice is
  the same launch). The invocation as BUILT still says what the reviewer was given; the launch says what it has left.
- **The body.** `RemoteAsk.RequestBody` adds `round`, `attempt` and `remainingSeconds`, each left out when empty — and
  `remainingSeconds` never 0 — exactly as contract 2 added `effort`. **`ContractVersion` stays 2**: the fields are
  additive and optional; the deployed server's `ServerJsonContext` sets no `UnmappedMemberHandling`
  (`src_server/src/ServerJsonContext.cs:252`), so it skips them at binding — measured live by the probe below — and a
  version the old server does not serve would refuse every review.
- **`remainingSeconds` is the shim's own clock.** `--ask-remote` computes it at submit from what is left of its own
  deadline (`RemoteAsk.RemainingSeconds(deadline − elapsed)`, whole seconds, rounded down): RELATIVE, never an instant,
  so neither side's clock can enter (the plan round of 2026-10-09). The submit's own HTTP budget is that remainder too.
  **An exhausted budget is never sent**: `remaining == 0` is refused BEFORE the wire — exit 78 with
  `RemoteAsk.BudgetSpentMessage` — because a 0 the server dropped would switch its budget refusal (story 4.3) off for
  exactly the launch it exists for, a request without the field being an old client's. Only a shim run by hand with
  `--timeout-seconds 0` reaches it today: the adapter floors a derived deadline at five seconds.
- **The zero-spend live probe** (`src_vs_code/src/test/reviewBody.contract.ts`, `npm run test:contract`): the new body
  with one deliberately unknown member and `"kind":"probe-no-such-kind"` is answered 400 *"'probe-no-such-kind' is not
  a kind of job"* by the real server — binding came first and skipped the members, and no job was ever created; the
  control sends `timeoutSeconds: "x"` and gets the binding error instead. It never posts a valid job. "POST then DELETE"
  was refused at the plan round: the runner can claim and launch between the two.

Not done here: the LOCAL ledger line does not carry the round (story 4.2 adds the server line's `Round`; the local
writer can take it from `ReviewerInvocation.Round` once the field is there); the server's reading of the three fields
(4.2) and its refusal of a job whose caller can no longer wait (4.3) are the server stories' — the shim's half of the
refusal is the next section.

```mermaid
sequenceDiagram
  participant E as RoundEngine
  participant S as BoundedScheduler / ReviewerExecutor
  participant A as RemoteRuntime.ForLaunch
  participant H as --ask-remote shim
  participant T as Team server
  E->>E: key = RoundKeys.Mint(), RoundWork.InRound(key), RoundRecord.Key
  E->>S: work (Round = key on every launch and repair)
  S->>S: Attempt = retry (the ladder) or repair / followUp (the executor)
  S->>A: ForLaunch(invocation with its effective Request.Timeout)
  A-->>S: argv with --timeout-seconds and --vendor-timeout-seconds re-derived, --attempt, --round
  S->>H: launch
  H->>H: remaining = deadline - elapsed (0 means exit 78, nothing sent)
  H->>T: POST /api/reviews (round, attempt, remainingSeconds) under contract 2
  T-->>H: 202
```

Tests: `ARoundHasAnIdOnTheWireTests`, `ARoundIsMintedAKeyTests`, `TheRoundKeyIsStepTwentyOneTests`,
`RemoteShimScenarioTests.TheRoundTheAttemptAndTheSecondsLeft_GoOut_WithTheRealBinary`, `reviewBody.contract.ts` —
listed in [module_tests.md](module_tests.md).

## The shim reads a refusal by name — exit 79 (2026-10-11, story 4.3 of `research/PLAN_every_round_is_counted.md`)

The Team server now ends a job whose caller can no longer wait for a launch's start-up — at claim, nothing launched,
counted in its ledger ([module_team_server.md](module_team_server.md), *No start without budget*) — and says so with a
failure NAME of its own on `GET /api/reviews/{id}`: `failure: "no_budget"`. The shim's half:

- **Read by name, never by sentence.** `AskRemote.Ended` compares `failure` with `RemoteAsk.NoBudgetFailure` by ordinal
  equality and answers **`RemoteAsk.NoBudget` (79)** with `RemoteAsk.NoBudgetMessage` — *the Team server at … did not
  start this codex review: by the time an account was free, this reviewer could no longer wait for a launch (…). Nothing
  was spent. Raise COAI_REVIEWER_TIMEOUT_MINUTES, or ask the operator for more accounts on that vendor.* The server's
  sentence under any other name is the vendor's failure (70) as before, and the name under any sentence is 79. Its own
  code rather than `VendorFailed`, because the vendor was never asked: the cure is `TooSlow`'s, not a look at the vendor;
  one past the end of sysexits, where no system meaning can be mistaken for it. The job is already terminal, so no DELETE.
- **An older shim** — one built before the name — takes the road every unknown name takes: `RemotePoll.Failure` holds
  it, `Decide` finishes, `FailedMessage` renders *(no_budget)* inside its sentence, exit 70. Nothing throws; the person
  reads the server's reason. The extension's `remoteAsk.ts` (remote CHAT) renders any `failure` string inside a sentence
  the same way, and was not changed.
- **Above the shim** the executor sees a `NonZeroExit(79, …)`; no `ReviewerOutcome` case was added — every switch over
  outcomes would widen for one server ending. What matters above is that the ladder does NOT retry it: neither the new
  shim's sentence nor the old one's, nor the server's reason inside either, matches a phrase `RateLimit.Hit` reads
  (`TheNoBudgetReason_MatchesNoRateLimitPhrase` on the server side, `NeitherShimsSentence_IsReadAsARateLimit` here), so a
  refusal that cannot clear is never waited out into the same refusal.

```mermaid
sequenceDiagram
  participant H as --ask-remote shim
  participant T as Team server
  H->>T: POST /api/reviews (remainingSeconds)
  T-->>H: 202
  loop poll
    H->>T: GET /api/reviews/{id}?wait=25
    T-->>H: queued …
  end
  Note over T: an account comes free; the caller cannot wait MinStart more — ended at claim, nothing launched
  T-->>H: failed, failure "no_budget", reason
  H->>H: Ended: the NAME equals no_budget → exit 79 (an older shim: 70, the name in its sentence)
```

Tests: `TheServerRefusesForBudgetByNameTests` (mcp) — listed in [module_tests.md](module_tests.md).

## A request that ends its child on an answer owns the tree it ends (2026-10-11, story 6.1a of `research/PLAN_every_round_is_counted.md`)

The Team server's gauge reader is a child that is a SERVER: `codex app-server` answers one request and then serves
until it is told to stop, and the way this product stops a child is the tree kill. Three things were widened on the
one launcher both halves share, and nothing a reviewer launch does changed:

- **`ProcessRequest.EndsWhen`** — a predicate over the stdout so far, asked after every chunk; when it says yes the
  child is ended and the launch returns with **`ProcessResult.Ended`** set (`TimedOut` stays false). The default is
  `ProcessRequest.Never`, and `EndsEarly` says whether a request set it. A predicate that throws is "not answered yet".
- **The tree discipline, for such a request only** (`EndAndConfirmAsync` with `EndsEarly`): the child's descendants are listed
  BEFORE the kill — a killed parent's children are reparented and cannot be found afterwards — and handed to the
  tracker as identities (pid AND start time), so a crash in the middle of the kill leaves every member named on disk;
  then stdin is closed, the tree killed and the root waited for, as before; then each member is checked by identity for
  up to `ProcessTree.ConfirmationBound` (2 s), re-killed meanwhile, and the ones still there come back as
  **`ProcessResult.Survivors`**. The deadline path of such a request takes the same discipline. A request without a
  predicate is killed on its deadline exactly as it always was, and lists nothing. It ends the child through the launcher's one tree kill, `EndItAsync` (stdin closed, tree killed, root waited for), which the ACP transport shares.
- **The tree is listed WHILE the child runs, for every `EndsWhen` request** (`Processes/TreeWatch.cs`, CodeRabbit on PR #790): a
  root that EXITS BY ITSELF can no longer name its children — they are reparented the moment it goes — and the one listing
  the launcher had ran only just before it killed an answered or timed-out root. `TreeWatch` is a `PeriodicTimer` leg
  beside the reading/writing/waiting halves (step `ProcessTree.ListingStep` = 200 ms, first tick after one step; an
  `internal ProcessRequest.ListingStep` is the knob a test turns): every identity not yet seen is added to its `seen` set
  and, when tracked, recorded as it appears — a record (or listing) failure is HELD in `Unrecorded`, never thrown mid-run.
  `Observe` / `ConfirmAsync` serve both ends: on `Answered`/`Deadline` the final listing is unioned with `seen` before the kill;
  on `Exited` there is no root to kill, but `ExitedByItselfAsync` confirms `seen` (re-killing through `ProcessTree.Terminate`,
  the 2 s bound) and survivors come back in `ProcessResult.Survivors`. **The evidence-gated partial**: when the root exited by
  itself, the request is tracked, and a stream was still open when the drain grace cut it (`BoundedText.HeldOpen`, its own flag,
  distinct from the size ceiling), something never listed holds the inherited stdio — the launch raises
  `ProcessTreeNotRecordedException` with the inner **`ProcessTreeUnlistedException`** (`Processes/ProcessTreeUnlistedException.cs`;
  its own type because the server logs only the inner type's name). Untracked: no exception, `Truncated` says it. An exit with
  closed streams and nothing seen is an ordinary result (`Ended=false`, no grace wait). **Residual limit**: a descendant spawned
  within the last listing step before the root's self-exit AND holding none of the inherited stdio is neither seen nor detected.
  CodeRabbit's proposal — fail every early exit of a tracked request — was rejected: it kills nothing, and a benign early exit
  of any codex version would block every codex slot for a human. `BoundedText` moved to its own file (`ProcessLauncher.cs` was over the size limit).
- **A child that cannot be recorded is ended before the failure travels** (`RecordedAsync`): `ProcessTracking.Record`
  never throws, but a tracker that writes a slot's marker can, and a child alive with its identity on nobody's disk is
  the one state the containment has no answer to.
- **A DESCENDANT that cannot be recorded does not stop the end** (epic 6's code round): the descendants' records were
  written in a loop BEFORE stdin was closed and the tree killed, so a tracker throwing on one left the loop with nothing
  ended. `RecordEach` now holds the failure, the end runs exactly as above (no member forgotten — the identity on disk
  is partial), and once the drain has settled the launch throws **`ProcessTreeNotRecordedException`**
  (`Processes/ProcessTreeNotRecordedException.cs`: the survivors, the tracker's own error inside) for the caller to
  stay fail-closed on.
- **A server is spoken to, not fed**: for an `EndsWhen` request our end of stdin stays OPEN after the request lines are
  written (flushed, not closed — `WriteStdInAsync(closeAfter: false)`), until the launcher ends the child, which
  closes it before the kill as always. A stdio server exits on the end of its input, and an exit that outran its own
  answer would skip the tree discipline the answer path takes — its descendants reparented and unlisted. Every other
  request still has its stdin closed after the write, which is what a child waiting for EOF is waiting for.

**`ProcessTree`** (`Processes/ProcessTree.cs`) lists a process's descendants with their start times — Linux reads
`/proc/<pid>/stat` for each process's parent, Windows takes a Toolhelp32 snapshot through four blittable `DllImport`s
(no unsafe code, nothing for the AOT analyser) — and answers `IsAlive`, `Terminate` and `ConfirmGoneAsync` on
`ProcessIdentity`, the one identity record (`OrphanSweep.Same`'s slack). **macOS is not supported, and fails closed**:
`Supported` is false there, `Descendants` answers none, and a caller that needs the confirmation refuses to spawn
rather than inheriting an unprobed answer (the platform-limits rule). The production host is Linux.
**An exited process is not alive even while its table entry stays**: on Linux a killed process keeps its `/proc` entry
and start time until its parent reaps it — under a parent that never reaps, for ever — so `IsAlive` also reads the state
field of `/proc/<pid>/stat` and answers false for a zombie (`Z`) or a dying entry (`X`) — but only when
`/proc/<pid>/task` lists no thread but the leader, since a leader whose own thread exited reads `Z` while the group's
other threads run on; found by PR #790's Linux CI. `DescendantsOf(identity)` lists the descendants only of a process
that is still the one recorded — a reused number's children are nobody's to kill — and the walk accepts a child only
when it started no earlier than its parent (`OrphanSweep.Same`'s slack): a table records a parent NUMBER, and a process
whose parent died is otherwise listed under whoever holds that number now. **Known limit:** a child spawned between the
listing and the kill is ended by `Kill(entireProcessTree: true)` but not in the confirmed set, and a child already
reparented before the listing cannot be found at all.

The fake CLI gained the server shape: `serve <pidFile> <afterEofMs> grandchild|alone <answer>` answers the request
whose line carries `"id":2`, writes its own pid and its sleeping grandchild's, and lives on after stdin closes for as
long as told (for ever when negative); `app-server` is the same, steered by `fakecli-appserver.json` in the temp
directory, because a confined launch is handed no `FAKECLI_*` variable (`tests_fakecli/Serving.cs`).

Tests: `AReaderIsEndedWithItsTreeTests` (mcp) — listed in [module_tests.md](module_tests.md).

## Rounds per 1 % of a gauge window (2026-10-12, story 6.2 of `research/PLAN_every_round_is_counted.md`)

`RoundsPerPercent.Derive(lines)` (`Reviewers/RoundsPerPercent.cs`) is the formula E6's plan round fixed, in the library
both halves compile against so it exists once. Pure: `GaugeLine`s in — when the line was written, its vendor, its
account (the Team server's slot), its round id, whether it is a review, and the reading taken right after its launch
(`GaugeOnLine`, story 6.1a) — and one `GaugeRatio` per vendor × window out.

1. **A window is its limit identity plus its length** — every window of every limit a reading carries
   (`GaugeOnLine.Windows`, a list since epic 6's code round, so a second limit reaches the derivation) is named by
   `(limitId, mins)`, never by where the vendor filed it; a window with no stated length cannot be identified, and a
   reading that does not report a window is a missing reading for it.
2. **A reading belongs to the launch whose line carries it.** The server reads the gauge after a job and writes it on
   that job's lines, so the rounds of a reading are the rounds of the lines carrying it. Readings are per account and
   never paired across accounts; every line carrying one instant is one reading.
3. **An interval opens at a BASELINE and closes at the first reading whose percentage RISES (story 6.2b, owner
   2026-10-16).** A plateau — readings whose percentage did not rise — keeps the baseline and keeps its rounds: each
   reading after the baseline adds its own rounds (`RoundsIn`), and the interval closes at the first reading above the
   baseline's percentage — rounds = the accumulated rounds, rise = closing − baseline. The closing reading is the next
   baseline, so intervals never overlap and a round is counted in exactly one. `AccountIntervals` walks the readings
   (`Advance` → `Begin` / `Extend`); a plateau still waiting for a rise at the end is no interval and reports
   `percent-did-not-rise`.
   **A reading's percentage outside [0, 100] is a MISSING reading for the derivation** (`InRange`; the display of the
   vendor's own number is unchanged).
   **A barrier voids the WHOLE span** (`BarrierOf`, checked per reading after the baseline up to and including the
   closing one, in time order — the first one names the reason): a launch before the reading has no reading of its own,
   or the reading does not report the window (`missing-reading`); the reading is older than its line by more than
   `StaleAfter` (5 min — `stale-reading`); its `resetsAt` is unstated (`missing-reading`) or differs from the
   baseline's — the window reset (`window-reset`); it carries a review launch with no round id (`run-without-round`).
   The next GOOD reading — the barrier reading itself when it is good (a reset, a round-less launch, a reading after a
   reading-less launch), otherwise the first good one after it — opens the next span.
   **A FALL** (the percentage BELOW the baseline within one window instance, no reset) voids the span with
   `percent-did-not-rise` and the lower reading, a true state of the account, is the next baseline (50, 20, 30, 51 →
   intervals 20→30 and 30→51). **A reading that cannot open a span** (missing, stale, no `resetsAt`, out of range), on an
   account with more than one reading, is an unusable interval of its own with ITS reason (`WhyItCannotOpen`), so a
   window nobody could baseline reports `missing-reading` / `stale-reading`, not `too-few-readings`; one reading on
   the account is still too few. A plateau still open at the end reports `percent-did-not-rise` — or `missing-reading` when
   a launch with no reading of its own came AFTER the account's last reading (`Account.BareAfter`); a figure that has usable
   intervals is unchanged.
   **A launch the vendor refused ran no review** — server side (`UsageGauges`): a line whose outcome is `RateLimited`
   (a requeue line, or a job that failed because every account was rate-limited) is handed to the derivation with
   `IsReview = false`: still spend, still a bare launch on its account, but not one of the round's launches, so the launch
   that ran carries the whole round (a round refused on account a and run on b is 1 round, not 0.5).
4. **A round's share.** A round that ran several launches on the vendor counts in each interval by its share of those
   launches — a code round's four reviewers, each followed by its own reading, are one round over four intervals, not
   four rounds. A non-review launch (a consultation, a canary) spends — its rise is in the interval — and counts no round.
5. **The figure is POOLED** (story 6.2b): `Σ rounds ÷ Σ rise` over the last `LastIntervals` (10) usable intervals of the
   vendor's accounts, oldest end first — what one percent actually bought, not the rounds-weighted mean of per-interval
   ratios (3 rounds over 1 % and 1 round over 2 % is 4 / 3, not 2.375); with no interval at all, `too-few-readings`; with
   none usable, the LATEST voided span's reason (`percent-did-not-rise` when a plateau is only waiting for a rise); with
   usable ones that held no round, `no-rounds`.
6. **Then the consumer rule:** `GaugeConsumers.UncountedFor(vendor, limitIds)` names the known consumers coai cannot
   count — `direct-codex-use` for a codex account (RESULTS_vendor_quota_gauges.md §2.4, §6.3): the vendor row called
   `codex`, or any vendor reporting codex's own limit id `codex`. Every window of such a vendor has its figure hidden
   (review round 2026-10-18 — it used to be only the limit called `codex`, while the protocol reads every entry of
   `rateLimitsByLimitId`): `null`, `consumer-not-counted`, the consumer named. The window is still named, so the gauge
   beside it is still shown.

`NotReadHere` is what a machine that reads no gauge answers — `{ratios: [], unavailable: "local-capture-deferred"}` —
and is what `coai-mcp --round-counts` carries as its trailing `gauge` (story 6.1b, local capture, is deferred).
`GaugeAnswer.Ratios` defaults to `[]` and is normalised (`?? []`), so an answer read or built without its list is no
ratios, never null (epic 6's code round).

**Cost.** Each account is read ONCE per vendor (`AccountOf`: its readings, and for each interval whether a reading-less
launch lies in `(before, after]`, found by a pointer over the reading-less lines' instants that only moves forward) and
the result is shared by every window — linear in the lines after the sort. The first version rescanned every line for
every interval of every window; epic 6's code round measured 4 000 lines on one account at 11.4 s before and 0.26 s
after, the two answers byte-identical.

**The bias this once recorded is fixed (story 6.2b).** With whole-number percentages, consecutive one-job readings rise
by 0 or 1; pairing only ADJACENT readings voided the 0-rise pairs and took their rounds with them, so the figure leaned
LOW. The baseline now carries through the plateau, so no round is dropped and none is counted twice.

Tests: `RoundsPerPercentTests` (49, mcp), `RoundCountsTests` (+1, mcp) — listed in [module_tests.md](module_tests.md).

## The sanitised snapshot — a CLI that reads only its working folder is given a copy without the branch's configuration (2026-10-12, S1 of `todo/PLAN_vibe_and_kimi_runtimes.md`)

Vibe's reads are bounded to its working folder (M-V11: a `read_file` outside it, `tool_denied` 3 of 3), and the checkout
carries whatever `.vibe/`, `.agents/skills/` and `AGENTS.md` the reviewed branch wrote — which Vibe loads from its
working folder. So the working folder is neither the checkout nor an empty directory: it is a fresh coai-owned COPY of
the tree with every project-configuration path left out (M-V14: a copy deliberately trusted still fired no hook from the
source tree or the copy's parent, 3 of 3; research/RESULTS_vibe_confinement.md §1–§2). Kimi gets the same copy with its
own names added (D15). The snapshot closes the path by which the reviewed BRANCH supplies configuration; the person's
own configuration is closed by the owned home of D17, which is a different block and not this unit's. S1 builds the unit
and its seams; S2–S5 wire it into the round's launch directory, the consultant's launch and the question row. The
capability is the adapter's (`NeedsASanitisedSnapshot`, default false on both interfaces), never a vendor name at the
seam.

```mermaid
flowchart TD
  A["MakeAsync(source, scratch)"] --> B["probe the destination's case rule"]
  B --> C["git ls-files --stage, into each populated submodule; a live tree adds --others --exclude-standard"]
  C --> D{"plan, before a byte moves"}
  D -->|excluded at any depth| D1["named in the manifest"]
  D -->|a 120000 entry, a reparse point on the file or on a directory on the way, a path leaving the root, two names one under the case rule| R["refused, nothing published"]
  D -->|unpopulated gitlink, LFS pointer header| D2["listed unavailable"]
  D -->|over 50 000 files or 512 MB| R
  D --> E["reserve the bytes: the sum over 2 GB or free space under 5 GB refuses with both numbers"]
  E --> F["copy file by file into snapshot-id.partial; a stamp before and after; a change retries once over a fresh listing, then refuses; 60 s or a long path refuses"]
  F --> G["rename .partial to snapshot-id"]
  G --> H["ReviewSnapshot: Root, Manifest, MapBack, Resolve, Read, RefreshAsync, Dispose"]
  H -->|RefreshAsync of the live tree| F2["the same build beside the root, then two renames under the SAME path; a refusal leaves the previous copy and manifest whole"]
  H -->|Dispose| X["the directory deleted, the bytes given back"]
```

- **Two sources, one copy.** `SnapshotSource.Pinned(worktree)` copies what `git ls-files --stage` lists in the round's
  pinned tree, descending into every populated submodule (`GitMarker.HasGit` in `Worktrees/GitMarker.cs`, shared with the populator, the caller-transcript `CheckoutRoots` and `GrantedPaths`' work-tree walk (moved there from `ConsultantPlaces` by #887), answers "populated"); never
  `git archive`, whose `export-ignore` / `export-subst` attributes would drop or rewrite reviewed bytes
  (`AnExportIgnoredOrSubstitutedFile_KeepsItsReviewedBytes`). `SnapshotSource.Live(checkout)` adds the untracked-not-
  ignored files, copies the bytes as they are now, and leaves a deleted path absent; an untracked NESTED REPOSITORY,
  which git lists as `dir/` and nothing beneath, is named unavailable ("add it as a submodule") rather than copied or
  refused; a file that changes between its stamp and its copy (size, last write, copied length) — or between the PLAN
  and its stamp (finding A of the risk consultations, 2026-10-12: a later file grown from an earlier file's copy was
  copied whole while the reservation and the manifest carried the size the plan saw, so the budget understated; the
  pre-copy stamp must now equal the planned one) — makes the whole copy retry once over a fresh listing, then refuse: a
  snapshot of a moving tree is a snapshot of nothing. The detection is by length and last-write time — best effort
  against an editor at work, not a guarantee against a deliberate writer who restores both. **And the whole
  inventory is checked, not only each file** (D6 as amended by the plan gate, codex, 2026-10-12): per-file stamps let a
  copy publish a MIX of times — a file copied early stays unchanged while a later one changes before its own copy, or a
  file is added or removed while the copy runs — so after the last file the live tree is listed and planned AGAIN and
  compared whole with what was copied (`SnapshotCopier.Settled`): every copied file's stamp at its own copy against its
  stamp now, every path that appeared or went, the excluded and the unavailable included; any movement retries the whole
  copy once, then refuses (`a.txt changed / added-2.txt was added / b.txt was removed while the tree was being copied,
  on the retry as well`). Only a tree that CAN move pays the second listing — `SnapshotSource.MovesUnderTheCopy`, true
  for a live checkout and false for a round's pinned worktree, which is coai's own detached checkout under its own root,
  populated before the lease is handed out and read by nobody but read-only reviewers; its per-file stamp still stands,
  and a second git listing plus a stat per file of a tree that cannot move would be paid for nothing on every round.
  **The link walk
  runs again immediately before each copy** (`SnapshotLinks`, shared with `Resolve` and `Read`): a directory that became
  a junction between the plan and the copy would hand `File.Copy` its target's bytes under the planned name with the
  same length and time, which the stamp cannot see; the walk fails CLOSED — a component that cannot be inspected counts
  as a link — and asks about the ROOT itself first (finding D: a snapshot root renamed aside and replaced by a junction
  served the junction's target under every manifest name; `ARootSwappedForALink_RefusesResolveAndRead`). **Only the
  unnamed stream is copied** (finding B): `File.Copy` is `CopyFileEx`, which copies every NTFS alternate data stream, so
  a one-byte file with a large `:payload` stream passed the ceilings — which count the unnamed stream — and landed whole;
  the bytes now go through a stream opened on the source into a NEW destination file, the last-write time carried over
  (`AnAlternateDataStream_IsNotCopied_AndCannotPassTheByteCeiling`, Windows only).
- **Nothing partial is ever visible.** The copy goes into `snapshot-<id>.partial` inside the caller's scratch directory
  and is renamed over at the end; every refusal deletes the partial directory. The scratch directory is the launch's own
  `coai-answers-*`, so the snapshot goes with it when the launch ends and with the six-hour scratch sweep after a crash —
  which now also runs on the consultation beat ([module_server.md](module_server.md), *The beat is the scratch sweep's
  second caller*).
- **What is refused, before a byte moves.** A name Windows would open as ANOTHER name — a component ending in a dot
  or a space (`.vibe./config.toml` is `.vibe/config.toml` on the way to the disk, under the excluded name; the
  review of S1 found this, and git admits such an index entry with `core.protectNTFS=false`) or a device name (`nul`,
  `CON.txt`, `com1`, `LPT9.log`, `aux` with any extension) — refused on every platform, before the exclusions are even
  asked, so it is never quietly excluded either; the exclusions themselves match each component as Windows opens it.
  A symbolic link declared by the index (mode `120000`, on every platform,
  even one whose git checked it out as a plain file), a reparse point on the file or on any directory between it and
  the root (git on Windows lists the files under a junction as ordinary files; each directory is asked once), a path
  that would leave the root, two names that are one under the destination's case rule (probed on the destination, not
  assumed from the OS: `DestinationCase`), and the three ceilings — with the number. A link git lists nothing under is
  not copied through and is not refused: what is refused is a byte from outside, not a name. A link git lists AS an
  entry is judged a link BEFORE its existence is asked, on every platform (CI on Linux and macOS, 2026-10-12): on Unix
  `git ls-files --others` lists a symlink to a directory as one path, `FileInfo.Exists` is false for it, and the live
  planner had skipped it as a deleted file — the snapshot was made where Windows refused. The entry's own link target or
  reparse bit decides, so a dangling link is refused too; an entry that cannot be inspected counts as a link.
- **What is named, not copied.** An excluded path goes into `Manifest.Excluded`; an unpopulated submodule and a file
  whose first bytes are the git-LFS pointer header (`version https://git-lfs.github.com/spec/v1`, read only for files
  of 1024 bytes or less, the spec's cap) go into `Manifest.Unavailable` with a sentence the prompt can show.
- **The aggregate cap** (`SnapshotBudget`, plan gate 2026-10-12). Before a copy, the bytes it will take — known from the
  listing — are reserved against a ceiling on what the process's live snapshots hold (2 GB) and a floor the temp volume's
  free space may not fall under (5 GB); a refusal names both numbers; disposal gives the bytes back exactly once. The
  volume reader is injected (`Func<string, long>`; the real one asks `DriveInfo` for the drive on Windows and the path on
  Unix), and a reader that cannot answer refuses rather than guessing. "Live" means not yet disposed, whichever source
  made the snapshot — a pinned copy holds disk the same way.
- **The manifest decides, not the disk.** Every path is snapshot-relative with forward slashes, and therefore also the
  repository-relative path. `MapBack(absolute)` answers that path only when the manifest holds it, else empty.
  `Resolve(requested)` — what S4's ACP shim serves `fs/read_text_file` through — normalises lexically (components, `.`
  and `..` by hand; the filesystem is asked nothing), requires the root's components as a prefix (the destination's
  case rule for the root, ordinal for the rest) and a manifest entry, and answers the manifest's STORED path, never the
  supplied spelling. Refused outright: an empty or relative path, a drive-relative `C:foo`, a root-relative `\foo`, a UNC
  or device prefix (`\\?\`, `\\.\`, `\\server\`), a `:` in a component (an alternate data stream — refused on every
  platform, so a Unix file so named is unservable, said plainly), a component ending in a dot or a space (Windows strips
  them), and anything not in the manifest — which also refuses an unmatched 8.3 short name and a case variant.
  `Resolve` also refuses when any component from the root down is a reparse point, or cannot be inspected, at that
  moment — and its doc says a caller that will read must still read through `Read`, which asks again at the open
  (`Resolve_RefusesAPathUnderALinkSwappedInAfterTheSnapshot`, `ALinkSwappedInAfterTheSnapshot_IsNotFollowedByRead`).
  `Manifest.Holds` is an ordinal set, and a manifest compares by value. **The read is by handle, not by path**
  (finding F, the one shared helper `Files/HandleRead` both confined readers use — this one and the ACP boundary): the
  walk and the open were two operations, and a link swapped in between them was followed. Now the file is opened
  first; the OPENED handle is asked what it names (Windows `GetFinalPathNameByHandleW`, the root's own canonical form by
  the same call on a directory handle so a CI runner's `RUNNER~1` temp spelling compares equal; Linux
  `readlink /proc/self/fd/N`) and that must be the manifest entry under the root's real path, component by component;
  and the bytes are read FROM THAT HANDLE against a 4 MiB cap — at most one byte over is ever read, and it is a
  refusal, so there is no size check a growing file can outrun. **macOS cannot name a handle** (`F_GETPATH` is a
  variadic `fcntl`, unsafe to P/Invoke on arm64; `/dev/fd/N` is not a readable link), so there the path is walked for
  links once more AFTER the open, the root included, and then the opened file's IDENTITY is compared with the path's —
  device and inode, `fstat` of the handle against `lstat` of the path (`Files/MacFileIdentity`): a link swapped in for
  the open and removed again before the walk names a different inode and is refused (the cadence consultation of
  epics 4-5, 2026-10-12, found the walk alone passed it). **The root is fixed when the reader is made**
  (`ReadRoot`, from `HandleRead.Trust` in the snapshot's constructor and the ACP boundary's): its canonical path used
  to be asked for AFTER the open, so a root renamed aside and replaced by a link in between named the outside folder
  too, the outside handle matched it, and its bytes were served — red on Windows before the fix
  (`ALinkSwappedInBetweenTheWalkAndTheOpen_IsNotFollowedByRead`, `ARootSwappedForALink_BetweenTheWalkAndTheOpen_IsNotFollowedByRead`,
  `AFileThatGrowsPastTheCap_BeforeTheOpen_IsRefused`).
- **One stable path per conversation** (D6 as amended the same day; §22 of the RESULTS file). A resumed Vibe session is
  bound to the folder it was created in — a read in a new `--workdir` was `tool_denied`, and the model re-asked turn 1's
  absolute path — while the same path re-filled in place was read afresh 3 of 3. So `ReviewSnapshot.RefreshAsync(live)`
  builds the new tree beside the root exactly as a first copy is built (exclusions, links, ceilings, the retry, the
  budget with the replaced bytes counted once), then swaps it under the SAME root by two renames — the old copy aside,
  the new one in, the old one back if the second rename fails — and replaces the manifest and the hold. A refused refresh
  leaves the previous copy readable and its manifest the same object. A disposed or swept snapshot refuses a refresh; a
  second refresh while one runs is refused rather than queued. **A disposal arriving during a refresh waits for it**
  (the two take the same turn; the review of S1 found the other order deleting the root under the copy and disposing a
  semaphore the refresh still held) and then deletes whatever landed; the turn is never disposed, so a later refresh is
  refused, never thrown at. The budget's `Held` transiently counts old + new during a refresh — the truth about the
  disk — and settles to the refreshed size at the swap; the ceiling check counts the replaced bytes once.
- **Known limits, said plainly.** A HARD LINK in a live tree imports an outside file's bytes: git records no hard
  links, the walk sees an ordinary file, and the copy reads it — it needs a locally prepared tree (nothing a branch can
  commit), and no check here sees it. Mixed-time detection — per file and across the inventory — is by length and
  last-write time, which an editor at work changes and a deliberate writer can restore; it is best effort, not a
  guarantee. On macOS the handle is not named but its identity is checked against the path's (above); a hard link is
  the same inode by definition, so this check does not see one either.
- **Measured on this repository** (the defaults' origin): 2 737 files, a 38.8 MB tar, 5.7 s to copy. The ceilings are
  50 000 files, 512 MB and 60 s; a refusal says the number it met.

Tests: `ReviewSnapshotTests`, `ReviewSnapshotResolveTests`, `ReviewSnapshotRefreshTests`, `SnapshotBudgetTests`,
`OnlyARuntimeThatAsksGetsASanitisedSnapshotTests` (S1's `NoRuntimeAsksForASanitisedSnapshotYetTests`, renamed when
`VibeRuntime` became the first to ask), `AScratchSweepRunsOnTheConsultationBeatTests` — listed in
[module_tests.md](module_tests.md). **Wired at the round's launch directory in S2** (the section *The Vibe reviewer*);
the consultant's launch and the question row are S3's.

## The Vibe reviewer — `VibeRuntime` (2026-10-13, S2 of `todo/PLAN_vibe_and_kimi_runtimes.md`)

Mistral Vibe (`vibe`, the Python CLI, on the person's own Mistral subscription — its sign-in is in the OS keyring,
research/RESULTS_vibe_confinement.md §12) reviews plans and code as a CLI row, runtime `vibe`. Every flag and every check
cites the RESULTS cell it rests on — Windows 3 of 3, Vibe 2.26.1 — and, since E2 of `research/PLAN_kimi_and_vibe_on_linux.md`
(2026-10-16), WSL2 (the scout's cells, n = 1, RESULTS §30): a launch on a Windows host or a **WSL2** host starts; a native Linux
host, a WSL1 host, macOS and a Windows row naming `wsl.exe` are refused (D18, DL1). Machine-only (D12: `MachineOnlyRuntimes`, so the Team server
refuses a `vibe` row by name); not in any default vendor list (D11).

```mermaid
sequenceDiagram
  participant R as RosterBuilder (round)
  participant E as ReviewerExecutor
  participant V as VibeRuntime / VibeLaunch
  participant P as ProcessLauncher
  participant C as vibe (Python CLI)
  R->>R: ScratchAsync: the round's scratch path, and ONE snapshot of the pinned tree when a runnable row asks and the stage mounts a checkout
  R->>V: Build(role, prompt, snapshot root, …, OwnedScratch) — argv, built env, home vh-HASH in the round's scratch
  E->>V: ForLaunch: --time-limit from THIS launch's timeout, a fresh export folder vx-HASH
  E->>V: TakeTurnAsync (before EVERY launch)
  V->>V: host is Windows or WSL2 (D18, DL1) · env is the built one (D17) · model on the curated list (D10) · home made, not a link
  V->>V: take the home's turn (serialised) · the home's SHAPE (no hooks.toml, config.toml, agents/, tools/, no link but the one admitted .env, trust entry)
  V->>V: a host that links the sign-in (WSL2): VibeSignInLink makes HOME/.env -> the person's ~/.vibe/.env (DL2)
  V->>P: vibe --version (same built env, same home)
  V->>V: a measured version: its plugin files by SHA-256, a mismatch refused · an unmeasured version: run, with a warning
  V-->>E: Refused(sentence) → NotStarted, nothing started  |  Holding(turn + export folder, warning)
  E->>P: vibe -p --output json --agent plan --enabled-tools read_file --workdir SNAPSHOT --time-limit N --output-dir EXPORT, prompt on stdin
  P->>C: MinimalWindows + VIBE_HOME, VIBE_CLI=python, VIBE_ACTIVE_MODEL — nothing inherited
  C-->>E: stdout array · export.json · exit 0 / 1 / 2 / 3
  E->>V: ReadUsage (export, unknown when null) · exit≠0: WhyItFailed (outcome, error) · exit 0: Disowned (active_model ≠ asked) · ReadAnswer (last assistant message)
  E->>E: citations mapped back through the snapshot's manifest
  E->>V: turn disposed — the export folder deleted, the home's turn given back
  R->>R: the round ends — RoundScratch disposed: snapshot and homes deleted
```

- **The argv** (D2, D3, D7, D8; the same flag set `scripts/lib/vibe.mjs` measured): `-p --output json --agent plan
  --enabled-tools read_file --workdir <dir> --time-limit <s> --output-dir <export>`, the prompt on stdin (a 33 KB prompt
  arrived whole 3 of 3, §13), never `--trust` or `--add-dir` (a trusted folder's hook runs, §5; `--add-dir` trusts its
  folder). Both read-only flags, always: together they denied 9 of 9 write attempts (§4) and every write under forced
  remote experiment variants (§23); they share one failure mode — Vibe's own tool handling — so the independent second
  block is the snapshot. `--time-limit` is `LimitMargin` (10 s) under the launch's own timeout, at least 1, and
  `ForLaunch` sets it again from the timeout a retry or a repair actually has.
- **The working folder** (D6): the round's sanitised snapshot when the stage mounts a checkout (the code round with
  `COAI_CODE_WORKSPACE=worktree`); the stage's own empty folder otherwise (a plan round's scratch, the `none` workspace,
  the repair's folder), where nothing of the branch's is to be kept away. `RosterBuilder.PlaceFor` decides from the
  adapter's capability; without a snapshot — none was made, or it was refused — the row is LEFT OUT of the round with the
  reason (`ExcludedRole`), never started in the checkout. The snapshot is made ONCE per round by `ScratchAsync` (the
  roster's `BuildWork` is synchronous) and shared by every Vibe reviewer of it.
- **The built environment and the owned home** (D17): `ProcessRequest.InheritsEnvironment = false`, `Passthrough =
  ProcessEnvironment.Minimal` (what M-V12 measured Vibe signed in under, §17), plus exactly `VIBE_HOME`,
  `VIBE_CLI=python` (§3: a remote flag switched this account to the Rust CLI between two launches; the Rust CLI refuses
  `--time-limit` and is unmeasured) and `VIBE_ACTIVE_MODEL` (a row with no model gets the curated default,
  `mistral-medium-3.5`, Vibe's own default in an empty home). No `VIBE_*` of this process reaches the child (§22 A: an MCP
  server given only through `VIBE_MCP_SERVERS` starts under an empty home). The home is `vh-<10 hex of provider/role>` —
  short, because a deep home broke on a >260-character path — inside `ReviewerSettings.OwnedScratch`, the round's own
  scratch folder (`RoundScratch`), so one home per reviewer of the round, and a repair or a retry of that reviewer starts
  on the home its first launch left. Without an owned scratch (a caller that set none) the home falls back to the
  launch's own `coai-answers-*` folder, which the six-hour sweep removes.
- **The launch control** (`VibeLaunch.TakeAsync(VibeHost, …)`, through `IReviewerRuntime.TakeTurnAsync`), in this order: the host
  (`HostRefusal(host, executable, wsl)`: Windows and WSL2 admitted; WSL1 refused with the WSL1 sentence, a native Linux host with the
  WSL2-only sentence (DL1), macOS and `Other` with D18's; a Windows row naming a WSL bridge, `wsl.exe` or `\\wsl$\…`, still D18's); the environment is the
  built one; the model is on `VibeModels.Curated` (`mistral-medium-3.5`, `glm-5-3` — the two seen as `active_model`,
  §11/§17/§24 — because Vibe exits 0 on an alias it does not know, §11); the home is made when absent and is not a link;
  the home's TURN is taken (`VibeHomeTurns`, in-process, keyed by the full path, dropped when its last holder leaves);
  the home's SHAPE is checked (`VibeHome.Refusal(home, manifest)`) BEFORE anything of Vibe's starts on it; `vibe
  --version` runs in the same environment on the same home (a bare start writes `vibehistory`, §24); the SHAPE is
  checked AGAIN after it on both branches, because `--version` is Vibe's own process on that home and what it leaves
  must not reach the review (the risk consultation 6b4726a6 of 2026-10-13 found the unmeasured branch launched without
  this re-check); for a version WITH an entry in `shared/vibe-home-manifest.json` the home is then checked with the
  plugin files' hashes — a mismatch is tampered bytes of a measured version, and refused. Every refusal is `NotStarted` with the path and its cure (delete the
  home; the next launch starts from an empty one). **The manifest is per platform** (DL3): `VibeHomeEntry.Platform` (`win32` | `linux`,
  as node spells it; an entry with no `platform` reads as `win32`), `VibeHomeManifest.For(version, platform)`, and the verdict still needs
  exactly ONE entry — for the HOST's platform (`VibeHost.Platform`: Windows `win32`, WSL and Linux `linux`; in the product the process's own).
  The Linux entry of 2.26.1 (L-V7, written by the script in WSL2: two fresh homes agreed on all 12 hashes, 11 differ from `win32`) waited
  under `staged` until this change and was moved with `node scripts/vibe-home-manifest.mjs --unstage linux` in the same commit that made
  the C# read the field (moved earlier, four `*Vibe*` tests went red, a tampered Windows plugin file among them). A version measured on
  ANOTHER platform only is an unmeasured version here: run with the shared warning, which names every measured version with its platform
  (`Known`: `2.26.1 (win32), 2.26.1 (linux)`). `logs/session/unified/.session-index.json` joined `varying` on every platform (session data).
- **The sign-in is LINKED, never copied** (DL2; A1 spec; the cornerstone area): on a host that links one (`VibeSignIn.Links` — WSL2; never
  Windows, where the sign-in is the keyring) the launch control makes `HOME/.env` → the person's `<VIBE_HOME or ~/.vibe>/.env` between the
  first shape check and `--version` (`VibeSignInLink.Make`). In order: something at the name that is not the right link is refused and
  never deleted; then the target is judged on EVERY turn, the same home's second included (this corrects the A1 spec §3.2 step 2, which
  answered `Linked` for the right link without looking: the person's file can change between turns — a `VIBE_*` appended, `chmod 666`, a FIFO —
  and the turn would run un-judged; an admitted file on a second turn is `Linked` without remaking the link, and a rotated key stays
  admitted): the target is read through ONE descriptor (`RegularFiles.ReadOwned`,
  ported from wsl_care's Linux leg: `open(O_NOFOLLOW|O_NONBLOCK|O_CLOEXEC)`, then `statx` of THAT descriptor for type, owner = `geteuid`,
  no group/other write bit, then at most 64 KiB, one byte more refused; a link, FIFO, socket or device is refused, never waited on) — missing →
  `NoSignIn` (no link, Vibe runs signed out); then its variable NAMES are scanned (`DotenvNames.Judge`: python-dotenv's name grammar over BYTES,
  a line break is CRLF, LF or a bare CR; four refusal kinds `NotText`/`NoBinding`/`OtherName`/`ByteOrderMark`, each refused by LINE NUMBER only —
  never a name or a byte of any value; the buffer is zeroed after the scan); only `MISTRAL_API_KEY` is admitted, and a value python-dotenv
  cannot parse is admitted (it binds nothing). The link is made at a path that does not exist and read back RAW (`FileInfo.LinkTarget`, never
  resolved); a failed step removes what it made by its own name and the launch goes on signed out (`NotMade`) — never a copy; a leftover coai
  cannot remove refuses the launch. `VibeHome.Judge` admits exactly that link (`AdmittedLink`: name `.env` at the top level, its raw target
  string-equal to the expected absolute path); every other link, a `.env` file, a link below the top level, a link to a folder, and any link on
  Windows is refused as before. The reason a link was not made rides as the launch's WARNING (`LaunchTurn.Warning`; the cure is keyed on Vibe's
  own text and cannot see the launch control — a recorded deviation from the plan gate's F3). The `providers` probe makes no link (`--version`
  needs no key). **The residual**, stated on `ReadOwned`: coai's judgement and Vibe's read are two opens; the mode rule leaves only the person's
  own account (or root) able to swap the file between them. L-V8 (recorded, RESULTS §30.8): Vibe does not load a `.env` from its working
  folder, so none joins the snapshot exclusions. **Deleters** (S-V10): the existing ones already unlink a file link by its own name; a Linux
  test pins that the person's file keeps bytes, mode and mtime on every route.
- **Three hardenings of the same link** (the E2 security review): `VIBE_HOME` is the person's Vibe home only when it is ABSOLUTE (a relative
  or unexpanded value would resolve against coai-mcp's cwd — often the reviewed repository — and link ITS `.vibe/.env`); `RegularFiles.Capped`
  zeroes the array it reads into after a success, an oversized file and a read that throws (the copy handed out is the caller's to zero); and a
  libc without `statx` (glibc before 2.28: `EntryPointNotFoundException`, `DllNotFoundException`) is a refusal with a reason, not an exception.
  Stated residual: `VibeSignInLink.LeftOver` removes by name what is at the link path after a failed step, so something the person's own
  account puts there between the check and the link is removed with it.
- **Where the host comes from.** `VibeHost(Kind, Wsl, SignIn)`: the product's adapter takes `VibeHost.Current` (this process: `HostKinds.Current`,
  `WslGenerations.Current` — `NamesWsl2`: the banner holds `WSL2` or `microsoft-standard`; WSL1 is `NamesWsl` but not that — and
  `VibeSignIn.ForThisProcess`). The constructor that takes a bare `HostKind` is INTERNAL (a test's: it carries NO sign-in and, unset, this
  machine's WSL generation — a product caller on it would run Vibe signed out on WSL2 without a word); the public ways in are the id alone
  and a `VibeHost`. **One banner rule for both halves:** `shared/wsl-banner-vectors.json` (banner → none | wsl1 | wsl2, a WSL2 kernel with no
  marker reads as none — stated in the file) is read by the server's `WslGenerations` tests and, in E3's branch, by the extension's. A manifest
  entry's `Platform` is normalised in its setter (null or blank → `win32`). The legacy `Classify(text, bool? wsl)` flag means WSL-or-not:
  `false` is this process's own host kind (a WSL process asked as not-WSL is plain Linux), never Windows (`VendorDiagnosis.HostFor`). A failed
  `open` is named by what a person can do — no read permission (`EACCES`/`EPERM`), path too long (`ENAMETOOLONG`), the link text (`ELOOP`),
  each with its errno. A per-flow `AsyncLocal` seam (`VibeHost.Using`, the shape of `VibePathBudget.Using`) lets a scenario give the host
  the real service's own `new VibeRuntime(id)` takes.
- **The CLI is found where uv puts it** (DL5): the row's own path first; then, on WSL, the folders `uv tool install` uses, in uv's own order —
  `$UV_TOOL_BIN_DIR`, `$XDG_BIN_HOME`, `$XDG_DATA_HOME/../bin`, `~/.local/bin` (read from `uv tool dir --bin`, uv 0.13.0), each only when
  `vibe` is there and executable; then bare `vibe` (the `PATH` walk); a failed start carries the install cure.
- **A version nobody measured is RUN, with a warning** (the owner's decision of 2026-10-13: "Vibe must WARN, not refuse —
  set it up once and it must work if it can"; it replaced the refusal S2 first shipped). Its home's shape is still
  checked before its `--version` starts, so a forbidden name, a link, a trust entry, a `config.toml`, `hooks.toml`,
  `agents/` or `tools/` still refuse; only its plugin files are admitted by name — except a cached plugin package file
  that would START something (below). The turn carries the warning
  (`LaunchTurn.Holding(…, warning)` → `ReviewerLaunch.Warning` → `ReviewerOutcome.Warning`, the FIRST launch's, on the
  base so a failed reviewer carries it too) — one generic, runtime-neutral field Kimi's control can set as well. It
  names the running version, the measured one, that the confinement measurements and the plugin hashes are the measured
  version's, and to re-run `scripts/vibe-home-manifest.mjs --write` and `scripts/probe-vibe-confinement.mjs`
  (`VibeLaunch.VersionWarning`, one sentence for the launch and the card). Where it reaches: the round's reviewer line
  (`; warned — vibe/PlanCritique: …`, `RoundWarnings.Clause`, what the calling AI reads), the reviewer's state
  (`reviewerStates[].warning` in the session and `status`, `LiveRound`), the round's log (a WARNING line from
  `RoundAudit`), and the row's card through `providers` (`IReviewerRuntime.VersionWarning` → `VendorHealth.Warning` →
  `ProviderStatus.warning`, absent for every row without one). The extension does not read either new field yet.
- **The home check** (`VibeHome`): files under the manifest's `pinnedPrefix` (`logs/session/plugins/`) only when their
  path and SHA-256 are in the INSTALLED version's entry (12 content-addressed files for 2.26.1, §24); the manifest's
  `varying` names by name (`vibehistory`, the caches, `.connector_bootstrap_cache.json.lock`, `logs/vibe.log`, the
  session registry, `logs/session/unified/<id>/…`); `trusted_folders.toml` only when both lists are empty; a folder only
  on the way to an admitted file; anything else — `hooks.toml`, ANY `config.toml` (Vibe writes none, §22/§24, so one
  declaring hooks, MCP servers or agents is refused with every other one), `agents/`, `tools/`, `.env`, a link anywhere
  (the walk never follows one; `SnapshotLinks.IsLink`, fails closed) — refuses, naming the first offending path.
- **A cached plugin package that would start something** (`VibePluginStarters`, the shape check; risk consultation
  6b4726a6, 2026-10-13, confirmed by reading Vibe 2.26.1's installed code and then by M-V16: a planted `mcp.json` server started 3 of 3 under the shipped flags, control 0 of 1 — RESULTS_vibe_confinement.md §25). Vibe's store hands back an
  existing `packages/<ab>/<digest>/` folder without re-digesting it (`mistralai_vibe_local_harness/vibe/plugins/_store.py:265-266`),
  every session checks every pinned package out that way (`_session.py:359-368`), the checkouts are resolved as the
  plugin folders (`vibe/app_server/_plugins.py:421-423`, `:541-560`) and their declared MCP servers are connected before
  the session runs (`_plugins.py:204-213`) — before `--enabled-tools` filters anything (RESULTS_vibe_confinement.md
  §6, §7; this reading is §25). A measured version's package files are admitted by hash only, so this decides the UNMEASURED branch: a
  declaration (`mcp.json` — `vibe/core/plugins/_native.py:1661` — `.mcp.json`, the Claude/Codex/Kimi manifests) with a
  non-empty `mcpServers`, `hooks`, `lspServers` or `sessionStart`, or one that is not JSON, and every hook file
  (`ai.mistral.vibe/hooks.toml`, `hooks/hooks.json`, `hooks.json`) refuse — names compared without case, since Windows
  answers `MCP.json` to `mcp.json` — unless a measured version pins that exact path with those bytes. Not covered: a
  package's `ai.mistral.vibe/agents/`, `connectors.json`, `libraries.json` and `knowledge/` (`_native.py:1334`, `:1559`,
  `:1450`, `:1246`) — read by Vibe, not examined here for what they can start or override; Vibe 2.26.1's built-in
  package carries none of them, and an unmeasured version's could.
- **Reading the run** (D7, D8, D9, D10): the answer is the LAST `role: assistant` message of the stdout array; usage is
  the export's `usage` — tokens as reported, cost NEVER carried (`cost_usd` is Vibe's list price even on a subscription),
  `Usage.Unknown` when the block is null (§18: 2 of 3 deadline exports) or the export is missing; a non-zero exit is a
  failure whose reason is the export's `outcome` and `error.message` (`deadline` said as Vibe's own time limit — exit 3 is
  a failure even with an answer); an exit 0 whose export's `active_model` is absent, empty or not the alias asked is
  DISOWNED (`NonZeroExit`, its usage kept). The per-attempt export folder is deleted when the launch's turn is given
  back, after every read; a crash leaves it in the launch's `coai-answers-*` folder for the sweep.
- **What it does not do.** No effort, no thinking switch, no fast mode is sent (`shared/feature-availability.json`:
  `unmeasured`, `unmeasured`, `none`). The consultant and the question row are S3's — *The Vibe consultant*, below.
- **The `providers` probe leaves the person's home alone** (D17; follow-up of the same story). A bare `vibe --version`
  writes `vibehistory` into whatever `VIBE_HOME` it is given — the person's own `~/.vibe` when it is given none (§24) — so
  `VendorProbe` no longer starts the CLI itself: it asks the adapter (`IReviewerRuntime.ProbeVersionAsync`, by default the
  `--version` every runtime always had, in this process's environment). `VibeRuntime` overrides it: the probe runs in the
  launch control's BUILT environment (`VibeLaunch.Built` — the one builder `Build` uses too, so the two cannot drift) on a
  fresh `coai-answers-*` folder as its home, deleted after the probe (a crash leaves it to the six-hour sweep). A
  capability of the adapter, never an `if` on a vendor name in the probe.
- **Diagnosis** (`VendorDiagnosis`): Vibe's not-signed-in sentence (`Missing MISTRAL_API_KEY environment variable`, §11
  arm a2) → `vibe --setup`, kind `Refused` — and its cure is per HOST (`Classify(text, HostKind)`; the `bool?` spelling routes through it): the
  keyring on Windows; off Windows `~/.vibe/.env` (which coai links and never copies) and the case that a sign-in kept in a desktop keyring is
  invisible to coai's launches (no D-Bus session in the built environment); the Rust CLI's `unexpected argument '--time-limit'` (§3) → named as the
  unmeasured CLI, kind `UnknownOption`. The install cure is Mistral's own README's (D16): `uv tool install
  mistral-vibe` (with uv's own installer when uv is missing) where `linux` is false, Mistral's script
  `curl -LsSf https://mistral.ai/vibe/install.sh | bash` on Linux.

Tests: `VibeRuntimeTests`, `VibeLaunchRulesTests`, `VibeHomeTests`, `VibeHomeManifestTests`, `VibeLaunchControlTests`,
`AVibeRowReviewsInTheRoundsSnapshotTests`, `AVibeReviewerRunsThroughAFakeVibeTests`, `VibeIsDiagnosedInItsOwnWordsTests`,
`TheVibeProbeLeavesThePersonsHomeAloneTests`, `DotenvNamesTests`, `RegularFilesTests`, `VibeSignInLinkTests`,
`AVibeLaunchOnWslLinksTheSignInTests`, `ADeleterLeavesTheVibeSignInUntouchedTests`
— listed in [module_tests.md](module_tests.md).

## The Vibe consultant — `VibeConsultant` (2026-10-13, S3 of `todo/PLAN_vibe_and_kimi_runtimes.md`)

Vibe answers `consult`, a question-consultant row and the consultant check through ONE adapter,
`runners/Vibe/VibeConsultant.cs`, composed from the reviewer's (`IConsultantRuntime` over `VibeRuntime`, the family's
shape since PLAN_consultant): the invocation carries `VibeRuntime` as its adapter, so `ReviewerExecutor.LaunchAsync` asks
the ONE launch control before every launch — the host (D18), the built environment (D17), the curated model (D10), the
owned home and its turn, the version and its warning — and reads the answer, the export's usage and the model after-check
with the reviewer's own code. Nothing about a Vibe launch is decided twice.

- **Where it stands (D6).** Never the checkout: Vibe reads only its working folder (M-V11) and loads its configuration
  from it. The stuck consultant stands in `ConsultantLaunch.Workdir` — the conversation's ONE snapshot of the live tree,
  refreshed in place before each turn (§22 B/D/E: a resumed session is bound to the folder it was created in); a question
  row in its plan's cwd (`CwdKind.Scratch`: an empty folder; `CwdKind.Snapshot`: the copy of its roots). A launch with no
  `Workdir` is a contract violation (`ArgumentException`), never a fall-back to the checkout.
- **Its home (D17).** The caller hands a coai-owned folder in `ReviewerSettings.OwnedScratch` — the conversation's
  `coai-vibe/<id>`, the row's `coai-question-*`, the check's `own` — and the home is `VibeRuntime.HomeFor` inside it: the
  same short name every turn, so `--resume` finds the session it stored there. The per-attempt export folder lives in the
  same folder. No `OwnedScratch` is a contract violation: never the person's own `~/.vibe`.
- **The argv** is the reviewer's (`VibeRuntime.Arguments`, the read-only pair from the plan for a question row and
  `ConfinementPlanner.VibeReadOnly` otherwise), plus `--resume <handle>` on a follow-up; never `--trust`, `--add-dir` or the
  prompt. A question row's request also goes through `ConsultantLaunches.ForQuestion`, which keeps the built environment's
  three variables (M-V12: `VIBE_ACTIVE_MODEL` AND `VIBE_CLI=python` must both ride the explicit environment of a minimal
  child).
- **The conversation.** `Memory` is `VendorRemembers`; the handle is the first well-formed `sessionId` (or `session_id`)
  on an element of the `--output json` array (the first probe: every element carries it); `UsageIsCumulative` is false
  (M-V5, 3 of 3: a resumed export's input is turn one's plus the history, not the sum). `DroppedTheConversation`
  recognises nothing: what Vibe says to a resume it cannot honour was never measured, so such a turn fails as its exit.
- **Declared, never decided by a name.** `NeedsASanitisedSnapshot` (true) and the new `IConsultantRuntime.HomesFolder`
  (`ConsultantHomes.Vibe`, `coai-vibe`) are what the service, the question row and the check read; `ConsultantHomes`
  (`runners/Consultation/ConsultantHomes.cs`) lists both homes folders — `coai-vibe` and `coai-kimi` — for the sweep.
- **Registered** in `ConsultantResolution.OnACli` (`vibe` → `VibeOn`, on the `VibeRuntime` the row resolves to — another
  adapter there is refused by name) and in `shared/feature-availability.json` `features.consultant`, which
  `ConsultantResolution.Consulting` IS — and so in `QuestionResolution.Answering` too. `shared/consultant-limitations.json`
  carries a row per side: Windows `confined` on M-V6/M-V11/M-V1/M-V5, Linux, WSL and macOS `unmeasured` (D18 refuses them).

**`GitScratch.DeleteEvenIfReadOnly` never enters a link** (same story, landed with the home sweep — D19/D20's deleter
rule). The walk was `EnumerateFiles(…, AllDirectories)`, which ENTERS a directory reparse point: on a tree holding a
junction to somebody else's folder it cleared the read-only attribute of the target's files and then failed on the
junction ("Access to the path 'credentials' is denied"). It walks by hand now: an entry that is a link — or cannot be
inspected, which `SnapshotLinks.IsLink` counts as one — is unlinked by its own name (a directory link by a
non-recursive delete, told apart by the LINK's attributes, so a dangling one goes too), and only a real directory is
descended. Every caller benefits: the snapshot's root, the six-hour scratch sweep, the question row's folder, the
consultant home sweep.

**`ReviewSnapshots.MakeAtAsync(source, root)`** — a snapshot published AT a path its owner fixed, the conversation's
`coai-vibe/<id>/tree`: built complete beside the root under every snapshot rule, then one rename when nothing is there,
or the refresh's two renames when a tree a previous server left is (the old aside, the new in, the old back if the second
fails); a refusal leaves whatever was at the root as it was. That is what keeps ONE path across a server restart, when the
object that refreshed it in place is gone.
Hardened before the S3 gate (2026-10-13): `MakeAtAsync` refuses a parent that is a LINK (`Files.OwnedPaths.IsLinkIfThere`,
failing closed; a check by path at one moment, which narrows a swap race and does not close it). Every rename that
publishes, refreshes or replaces a snapshot goes through `TakePlace` (and an internal `Mover` seam): the old tree aside,
the new one in, the old one back if that fails — and when even the rollback fails the refusal says **there is no snapshot
at the root** and that nothing is launched against it (R3; it used to say "the previous snapshot stands", with an empty
reason, over an empty root). The next `MakeAtAsync` at that path publishes a fresh copy.

**`VibeHomeTurns.TryTake(home, out turn)`** — the home's turn with no wait: the home sweep's question (a live launch is
judged by the lock, never by a stamp). Vendor-free, like the rest of the class.

Tests: `VibeConsultantTests`, `ConfinementPlannerTests` (the Vibe question launch), `DeletingAnOwnedTreeNeverEntersALinkTests`,
`ReviewSnapshotRefreshTests` (`MakeAt…`) — listed in [module_tests.md](module_tests.md).

## A Vibe disk row expands a parent folder into its repositories (2026-10-18, PLAN_vibe_reads_a_folder_of_repositories.md)

> **Live, Windows, 2026-10-20 (coai-mcp 0.62.0):** the expansion works — `d:\rsd` was copied in ~30 s with 411 linked worktrees
> skipped — but the row answered nothing on a broad question: exit 3 at `VibeLimits.ConsultantTurns` (20). The prompt lists the copy
> roots and nothing in them, and `read_file` cannot list a folder. Open: M-V19 of `todo/PLAN_a_vibe_row_is_told_what_its_folders_hold.md`.

The owner's disk row ("projects on this disk") is granted PARENT folders — a drive's project folder on Windows, `~/git` on WSL — not
repositories. Before this plan `ConsultantPlaces.OneShotAsync` refused any granted root that git did not call a work tree. Now a root that
is not a work tree is EXPANDED into the Git repositories beneath it, and each one goes through the one copy method a directly granted work
tree uses (`RepositoryCopier.CopyAsync`: link chain, git's answer again, then `SnapshotSource.Live` minus `SnapshotExclusions.Default`).
The confinement is D6's, unchanged: Vibe reads only copies coai made, in a folder coai owns, gone after the turn. Nothing else reads the
parent folder and Vibe never sees a path of it.

**The walk — `RepositoryWalk` (D2, D3, D7; pure, no git).** It reads through two seams: `FolderListings.Read` (a listing: folder, file or
link entries, or `Unreadable`) for the root and its children, and `FolderListings.GitEntryOf` (one lookup of one name) for the deepest
level.
- Depth counts levels below the root: children are depth 1, their children depth 2; the walk goes no deeper. The root is never a candidate.
- A **candidate** is a folder holding `.git` as a real folder or as a regular FILE (a worktree's or a submodule's top). A `.git` that is a
  link does not make a candidate. A candidate is added and never entered, so nested repositories and submodules are the repository's own.
- Skipped without a word: hidden folders — a dot name, and on Windows a folder with the Hidden or System attribute (`$RECYCLE.BIN`,
  `System Volume Information` when a drive root is granted; `FolderEntry.Hidden`, set by `FolderListings.Read` on Windows only) —
  `node_modules`, `bin`, `obj`, links to files. A link to a FOLDER is never followed and is named in ONE note per root (its count and
  first five names). A depth-2 folder is only probed for `.git`, never listed.
- **A listing is bounded and streamed.** `FolderListings.Read` reads at most `RepositoryWalk.MaxEntries` (100,000) entries of the root or
  of a depth-1 folder as they stream, and keeps only what the walk needs — a folder, a link to a folder, a `.git` file; a plain file is
  counted and let go, so a folder of a million files costs time up to the bound and no memory. Past the bound the listing is
  `FolderListing.TooMany` and the walk refuses the ROW by name ("the folder X holds more than 100000 entries — grant the project
  folders themselves"), keeping the notes.
- A child that cannot be listed is skipped with a note; a ROOT that cannot be listed is refused by name. More than 10,000 folders within two
  levels: refused. No candidate at all: refused with "holds no Git repository within two levels". Every refusal keeps the notes made
  before it. Candidates are sorted by ordinal relative path, so order, notes and refusal sentences are the same on every run.

**What git says — `RepositoryFacts` (D2 R1, D9).** ONE call per candidate: `git rev-parse --is-inside-work-tree --show-cdup
--absolute-git-dir --path-format=absolute --git-common-dir`. A candidate must be the TOP of a work tree (inside AND an empty cdup), or it
is skipped with a note. The facts carry WHY (`RepositoryFacts.Said`, a closed enum `GitSaid`), so the note names the real cause: git failed
or gave no answer — "{path} was skipped: git did not confirm it (git failed or gave no answer)" (or "…git says it is not inside a work
tree"); or git ran and the folder is inside ANOTHER repository's work tree (an empty or broken `.git` folder) — "{path} was skipped: it is
inside another repository's work tree, not the top of its own". A **linked worktree** is a checkout whose git dir
differs from its common dir, both compared as identity keys (`RepositoryIdentity.KeyOf`, case-blind on Windows only). A **main checkout**
(`IsMain`) is a top whose git dir is KNOWN and equals its common dir — a common dir alone, with no git dir, is no identity and never makes
a main. The text of a `.git`
file is never the authority: a submodule's top holds the same kind of file, and a submodule inside a linked worktree writes a gitdir that
merely contains `/worktrees/`.

**Selection, bound, copy — `ParentExpansion` (D3, D4, D9).** The order is the contract: every candidate of every parent is validated, THEN
a linked worktree whose confirmed main checkout (same common dir) is copied in the same row is left out (`LinkedWorktrees.Select`), THEN
the 50-repository bound counts what is left, THEN the copies are made — so the bound is the row's, the budget's "of" is the real total,
and every refusal comes before anything is made. A worktree granted DIRECTLY is always copied, once; one with no main in the row, or
whose main git could not confirm, stays. The left-out ones are ONE note on the row, and the same sentence goes into the prompt that names
the copies (`ConsultantPlace.Limitations`), so the model knows its copies hold no other branches and no uncommitted files of those
worktrees. Validation stops early when the bound is certainly passed by repositories no selection can remove; that never changes
Owned versus refused, but it can change WHICH refusal sentence and which notes appear (parent 1 with 51 repositories and parent 2 a junction
says "more than 50", not parent 2's link sentence; later skip notes and the worktree summary are not made) — accepted behaviour (D9).
The per-candidate step (`ConfirmOneAsync`) returns a small `Step` — a refusal, the candidate confirmed, or both empty for a skip — so
the loop stays simple.

**The budget, by phase.** The row's one budget covers the walks, git's confirmations and the copies. When it runs out BEFORE the first
copy the refusal says what was going on — "copying the granted folders took longer than the row's budget (N s): the budget ran out while
confirming K candidates with git, before anything was copied — grant fewer or smaller folders, or give the row more time
(COAI_QCONSULT_ROW_MINUTES)" (or "…while reading the granted folders…" when no candidate was reached yet), never "0 of 0 copied", which
reads as "nothing found"; from the first copy on it names "k of n copied" as before (`OneShotTally.Candidates`, `OneShotTally.Copying`).

**The two sides of D4 (the boundary that must not blur).** *Discovery skips, with a note:* a candidate git does not confirm as a top,
a folder the walk cannot list — one broken checkout never costs the others. *Copy refuses the whole row:* once a confirmed repository is
handed to `RepositoryCopier`, any refusal (a link, a snapshot ceiling, a path too long) refuses the row and disposes every copy made.
Nothing catches around the copy. The place carries the notes (`ConsultantPlace.Notes`) and says them to the log's sink. Every note takes
ONE road, `OneShotTally.Say`, which redacts it once with `Redaction.SafeText` — a note names folders on the person's disk, and a folder
may be named like a token — so the log and the place's list read the same redacted text; the row writes them into its `note` on the
answered, refused, timed-out and failed arms (`QuestionRowLaunch.PlaceNotes`, which only joins and cuts them to one detail's limit).

**The link rule (D5).** The granted root is link-checked BEFORE the walk (a junction at the root would otherwise be walked through). Each
found repository's folders from the repository up to and including the granted root (`GrantedPaths.LinkUpTo`) are checked before git
runs in them and again right before the copy, so a grouping folder that became a link between the walk and the copy refuses the row. The
remaining check-to-open race is the one `SnapshotCopier` documents; nothing here claims more.

**Layout (D6).** One subfolder per repository: `<row>/tree/<grant index>/<relative path>/snapshot-<id>/…`. The grant index keeps two
grants' `group/repo` apart; the `snapshot-<id>` leaf makes a collision impossible. De-duplication is by full path across the whole row
(a directly granted work tree always wins, wherever it stands in the list, then the first parent to find it; `OneShotTally.Planned`). The layout adds `<n>/<group>/<repo>/` to every copied path: a
path that grows too long is a refusal with a sentence ("the path is too long") and so refuses the row, never a silent miss — and Vibe's
own interpreter is not long-path aware (`VibePathBudget`), so a copy .NET writes can still be a file Vibe cannot open. Empty
`<n>/<segments>` folders stay until the row's scratch goes.

**A killed server (D8).** The row's copies live in `coai-question-<id>`; `PanelService.ScratchPrefixes` now sweeps that prefix after six
hours, and the sweep keeps a folder whose `.coai-question.lock` it cannot take (a live row holds it for its whole life) — see
[module_server.md](module_server.md).

**Measured, read-only, 2026-10-18 and 2026-10-19 on the owner's real root (counts only; no path of the owner's disk is written down).**
405 candidates, all confirmed by git, 392 linked worktrees left out and 13 selected on the 18th (394 left out on the 19th — agents keep
making worktrees); the 405 git calls took about 34 s one after another (the walk itself 46 ms). What the 13 would copy
(`git ls-files --cached --others --exclude-standard` minus the default exclusions): 10,734 files, 504.5 MiB in total, the largest
repository 376.2 MiB in 1,606 files, the most files in one repository 2,517. That is far under the shared 2 GiB budget and 50,000 files,
and the largest repository is under its own 512 MiB ceiling; `C:` held 920 GiB free against the 5 GiB floor. **Not measured:** the copy's
wall time (the per-repository ceiling is 60 s and the row's budget 5 minutes, of which about 34 s go to git's confirmations before the
first copy). **Measured live, Windows, 2026-10-20 (coai-mcp 0.62.0):** the whole of `d:\rsd` was walked, confirmed and copied in
~30 s (server log 13:30:20 → 13:30:50), with 411 linked worktrees skipped — the git confirmations and the copies together, not the copy
alone, which was not timed separately; no repository came near the 60 s ceiling. That row then answered nothing (the 20-turn cap; see the
note at the top of this section). The WSL row (`~/git`) is still unmeasured.

```mermaid
flowchart TD
  grant["granted root"] --> exists{"the folder exists?"}
  exists -->|no| refuseMissing["refused: the folder does not exist"]
  exists -->|yes| git0{"git, asked first (GrantedAsync): inside a work tree?"}
  git0 -->|"yes (work tree)"| direct["counted at once, before any parent is walked"]
  git0 -->|"no (a parent)"| link{"root is a link? (DiscoverAsync)"}
  link -->|yes| refuseLink["refused: grant the folder it points at"]
  link -->|no| walk["RepositoryWalk: depth 1 and 2, candidates = .git folder or file"]
  walk -->|"unreadable root, over 10000 folders, over 100000 entries, none found"| refuseWalk["refused, notes kept"]
  walk -->|candidates| confirm["links up to the root, then one git call per candidate: top of a work tree?"]
  confirm -->|no| skip["skipped with a note that names the cause (D4 discovery)"]
  confirm -->|yes| select["linked worktree whose main is copied: left out, one summary note"]
  select --> bound{"more than 50 repositories in the row?"}
  bound -->|yes| refuseBound["refused before any copy"]
  bound -->|no| copy["each repository in order: links up to the root, git again, then the snapshot of the live tree"]
  direct --> copyDirect["a direct work tree: links up to its top (RepositoryCopier), git again, then the snapshot"]
  copyDirect --> copy
  copy -->|"a copy refused: link, ceiling, path too long"| refuseRow["row refused, every copy disposed (D4 copy)"]
  copy -->|"budget ran out"| refuseBudget["refused: says if it ended while confirming or while copying"]
  copy -->|all made| owned["Owned: tree/n/group/repo/snapshot-id, notes on the row, limitation in the prompt"]
```

Tests: `RepositoryWalkTests`, `RepositoryFactsTests`, `AVibeDiskRowExpandsAParentFolderTests`, `AVibeDiskRowSaysWhatItSkippedTests`,
`AQuestionRowKeepsWhatItsPlaceSkippedWhateverEndsItTests`, `AVibeDiskRowReadsAParentFolderThroughTheServiceTests` (S15),
`AScratchSweepRunsOnTheConsultationBeatTests`, `AQuestionRowHoldsItsScratchLockWhileItRunsTests` — listed in [module_tests.md](module_tests.md).

## Kimi over ACP — the `--ask-acp` shim (2026-10-12, S4 of `todo/PLAN_vibe_and_kimi_runtimes.md`, D15)

Kimi Code is driven over `kimi acp` — the Agent Client Protocol, JSON-RPC 2.0 over newline-delimited stdio — because
prompt mode cannot carry a review prompt (`-p` takes it only as an argument, over Windows' command line;
[RESULTS_kimi_confinement.md](RESULTS_kimi_confinement.md) §1). Over ACP the prompt rides on stdin and coai is the
CLIENT, so the approvals are coai's. The client half is the unit `src_mcp/runners/Acp/` behind one profile interface
(`IAcpProfile`, one module per vendor; `KimiAcpProfile` the only one today); the process half is the one-shot mode
`coai-mcp --ask-acp` (`src_mcp/src/Acp/AskAcpMode.cs`), the third self-invocation shim after `--ask-local` and
`--ask-api`. `KimiRuntime` above it (E4.4, *The Kimi reviewer* below) builds its request and reads its report; the extension's row (E4.5) is in [module_extension.md](module_extension.md), *Kimi Code on the panel's side*.

**The profile.** Executable `%USERPROFILE%\.kimi-code\bin\kimi.exe` when present, else bare `kimi` for
`ExecutableResolver` (Windows only when this was written, so no path was guessed elsewhere — the `agy` rule; WSL2 and Linux paths have been found since E6, DL5 under *Kimi on WSL2*);
arguments `["acp"]`; the model through config option `model`; the names declined at any depth: `AGENTS.md`,
`agents.md`, `.kimi-code`, `.vibe`, `.agents/skills`, `.agents/agents` and `.mcp.json` (the last two joined with M-K9 (e), RESULTS §21 — a sub-agent root Kimi loads from disk and the MCP file it starts servers from when the folder is trusted; `.mcp.json` is a NAME, so refused at every depth, the stricter reading of "project-root"; `SnapshotExclusions.Default` carries the same eight, and `TheBoundaryRefusesExactlyWhatTheSnapshotLeavesOut` pins the pair), `.git`; the known sentences — **seven rows, first match wins** (`KimiAcpProfile.Failures`, public; `AcpDiagnosis.Of`). Kimi puts the same `Authentication required:` prefix on a 401, on a
spent 5-hour quota (429) and on a spent balance, so the prefix says nothing: the words after it decide, and only a bare prefix is a lost sign-in
(story 1 of `todo/PLAN_a_spent_kimi_quota_is_not_a_lost_sign_in.md`):

| # | Phrase (case-blind substring) | Name | Kind → shim exit | Cure |
|---|---|---|---|---|
| 1 | `Your current subscription does not have access to` | `subscription_model` | Refused → 77 | pick a model the plan has, or upgrade |
| 2 | `reached your 5-hour usage limit` | `kimi_quota_spent` | Spent → 75 | `KimiQuotaWords.Fixed`: "the Kimi plan quota is used up — signing in again will not help" |
| 2b | `reached your monthly usage limit` (story 5, D8 — Kimi 2.3.0, 2026-10-21; seen in prompt mode, the ACP form is unmeasured) | `kimi_quota_spent` | Spent → 75 | the same `KimiQuotaWords.Fixed` |
| 3 | `insufficient balance` (D14) | `balance_spent` | Spent → 75 | "the Kimi allowance is spent (D14) — waiting does not clear it; top up or wait for the plan's reset" |
| 4 | `Authentication required: 401` | `not_signed_in` | Refused → 77 | run `kimi login` in a terminal and try again |
| 5 | `Authentication required:` (the colon is the discriminator) | `provider_error` | **Failed → 70** (`AcpFailureKind.Failed`) | none — the vendor's words stand: the shim writes `provider_error: <reason>` and nothing after it |
| 6 | `Authentication required` (bare — the one form measured, RESULTS §2) | `not_signed_in` | Refused → 77 | run `kimi login` in a terminal and try again |

Row 1 stands before 4–6 because the measured 401 subscription line contains them all; rows 2 and 3 stand before 4–6 so a quota or a balance wrapped in the sign-in prefix
reaches its own row; 4 before 5 because its phrase contains 5's. Row 2's phrase names the window, so it is in neither codex's "hit your usage limit" nor the sales footer
"rate limit reached; upgrade". Row 2b is its MONTHLY twin (the line: "provider.api_error: 429 You've reached your monthly usage limit for this billing cycle. Your quota will be refreshed in the next cycle. To continue now, purchase extra usage or upgrade your plan: …"): the row fires when the sentence is in the agent's REASON, or in its stderr when the reason names no other row (K4: a reason that names a row wins — `Authentication required` plus the monthly sentence in stderr stays `not_signed_in`), so a monthly answer that carries Kimi's measured sentence reads as a spent quota; that ACP delivers the sentence at all is still unmeasured (RESULTS §31). The profile's table is thus seven rows (two share the name `kimi_quota_spent`; `SpentNames` stays two names). The marker is Kimi-specific (`kimi_quota_spent`, not `quota_spent`): `VendorDiagnosis`
matches a marker in every vendor's stderr. The names of the Spent rows are DERIVED from the table (`KimiAcpProfile.SpentNames`, `SpentPhrasesOf`), never a second list.

**The three blocks the shim owns** (each measured in RESULTS §2 before it was written):

- **Permission requests.** Every `session/request_permission` is answered with the option whose kind is
  `reject_once`, else any `reject_*`, else `outcome: cancelled` — the client never looks at which tool asked. A kind
  that is not a non-empty string is no option; and the reject option is selected ONLY when its id is non-empty and no
  other option shares it — an agent resolving a shared id may land on the allow, so a duplicate ends `cancelled`
  (finding 1 of the 2026-10-12 security review). Each is recorded for the trace (tool title, kind, the kind of the
  option actually chosen or `cancelled`).
- **`fs/read_text_file`.** `initialize` offers exactly `fs.readTextFile: true`, `fs.writeTextFile: false`,
  `terminal: false` — the offer is what routes every `Read`, Kimi's own instruction-file search included, through the
  client (§2.2). `IAcpReadBoundary` is the seam; `FolderReadBoundary` serves only an absolute path lexically inside the
  working folder by components and never an excluded name, declining by SHAPE before normalisation can tidy them (UNC
  and device prefixes, drive-relative, root-relative, relative, a `:` beyond the drive letter, a component ending in a
  dot or a space, and on Windows any component with a `~` followed by a digit — the shape of every 8.3 alias such as
  `VIBE~1`, which the long-name exclusions would never match; finding 2 of the review) and declining any step from
  the root down that is a reparse point. The agent sees JSON-RPC `-32602` with a sentence that quotes nothing; a path
  the filesystem cannot even normalise (40 000 characters, a refused character) is declined the same way, never
  thrown (finding 3). The read itself goes through `Files/HandleRead`, shared with the snapshot (finding F of the
  risk consultations, 2026-10-12): the file is opened FIRST, the opened handle is asked what it names and that must be
  the entry under the root's canonical path, and the bytes come from that handle against the 4 MiB ceiling — a link
  swapped in between the check and the open is not followed, and a file that grows after its size would have been
  looked at is refused at the read (`ALinkSwappedInBetweenTheCheckAndTheOpen_IsRefused_AndNeverQuoted`,
  `AFileThatGrowsPastTheCeiling_AfterItsSizeWasChecked_IsRefused`; on macOS a walk after the open plus the opened
  file's device and inode against the path's, `ALinkSwappedInForTheOpen_AndRemovedBeforeTheCheck_IsRefused`). The
  working folder's canonical path is fixed when the boundary is made, so a root swapped for a link between the check
  and the open is refused (`ARootSwappedForALink_BetweenTheCheckAndTheOpen_IsRefused_AndNeverQuoted`; the cadence
  consultation of epics 4-5 found it served). The snapshot's manifest-based resolve (D6) replaces this class behind
  the same interface.
- **Everything else.** `fs/write_text_file`, `terminal/*` and any unknown request are answered `-32601`. A handler
  that throws what it did not foresee answers THAT request with an error (`-32602` for a read, `-32603` otherwise)
  and the pump reads on — it used to fault and leave the agent waiting until the deadline (finding 3).
  `session/new` sends `cwd` and `mcpServers: []` (the #514 rule, D8b); an answer without a `sessionId` is a protocol
  end and nothing more is sent (finding 6); `session/set_config_option {configId: "model"}` goes BEFORE
  `session/prompt` — a session comes up on Kimi's own default, which on this plan was a model the plan lacks, and the
  prompt failed `401` (§2).

**Not covered, and said so (RESULTS §2.3).** `Grep` and `Glob` do not go through the client, so a Kimi read in general
has the codex standing; the boundary covers `Read` and the instruction-file search, the sanitised snapshot (D6) covers
what the branch could supply, and the question-consultant `disk` standing for `kimi` will be `unconfined` (S5). ACP
`mode: plan` changes nothing here (§2.4). Kimi's session store under `~/.kimi-code/sessions` is a permitted vendor write.

**What E4.3 adds (2026-10-15, `todo/PLAN_vibe_and_kimi_runtimes_E4.md`).** A profile that `NeedsAHome` (Kimi) runs only on an owned home, and the shim is the
one place where `KimiPlaces`, `KimiEnvironment` and `KimiCredentialsLock` meet the agent:

- **The three place flags.** `--home <owned root>` (must exist), `--persons-bin <folder>`, `--locks <folder>`: a Kimi turn without one is 65 naming it,
  before anything is read or started. They arrive on the argv because inside this process `USERPROFILE` IS the owned `os/` — the shim reads no
  location from any environment (`KimiPlaces.ForShim`; `AKimiShimScenarioTests.TheShimReadsNoEnvironment_InAChildWithARedirectedProfile` proves it in a CHILD
  whose `USERPROFILE`, `HOME`, `APPDATA`, `LOCALAPPDATA`, `KIMI_CODE_HOME` and `KIMI_INSTALL_DIR` all name a decoy folder: the hold is still taken at the keys of
  the owned junction's target under `--locks`, and the decoy stays empty). `--executable` is still the caller's to pass absolute — without it the
  profile's default reads `SpecialFolder.UserProfile`, which is what the redirected shim must never be left to do: `KimiRuntime` (E4.4) always passes it.
- **The agent's environment is built, never inherited.** `IAcpProfile.AgentRequest(ask)` (default: the inherited request, so a stand-in works) is, for Kimi,
  `KimiEnvironment.Built` on `ForShim(--home, --persons-bin)`: the minimal names plus the seven; `AgentRefusal` is `KimiEnvironment.Refusal` on that request, asked
  before the hold (65, report `not_started`) and again by `AcpClient` (a request its profile refuses never starts a process). `AcpTransport.Start` takes the
  `ProcessRequest`, nothing else.
- **The tree hold GATES** (E4.2 decision 10). `AskAcpMode` points `KimiCredentialsLock.RootFor` at `--locks` for the whole turn, takes `profile.Hold` — for
  Kimi `KimiShimHold`: the target read from the junction's own reparse data, then `HoldTree` — IMMEDIATELY before `AcpClient.AskAsync` (no `await` between;
  the wait is synchronous and bounded by the turn's deadline, which then shrinks by what it cost) and disposes it once `AskAsync` has returned, by which time
  the client's `finally` has ended the agent. `AcpHolding` is a closed union: `Held`, `Busy` (exit **69**, "another Kimi started on this sign-in is still running (<path> is
  held) — it ends when its agent does; the turn is given up", report `not_started`, the agent never started) and `Unusable` (exit **65**). There is no warning-only fallback, and a profile that
  needs no home takes no hold — so no test host ever holds an inheritable handle. **A hold taken late** (the E4.3 review's minor 1): when the wait left the turn under a second
  (`AskAcpMode.MinimumTurn` — the client refuses "a deadline of 0s" outright, and a turn that short answers nothing) the hold is given back at once and the end is the one a
  still-running tree gives: exit 69, report `not_started`, a sentence. A hold answer the shim has no word for (the union is closed, so only a defective profile) is 65 — it fails CLOSED, never `Ok`.
- **The model is checked in the session** (D10, `AcpMessages.AnnouncedValues`): after `session/new` the `model` option's announced values must contain the asked
  model, else the turn ends `model_not_offered` (65) with the list — before `set_config_option` and before any prompt is spent. A session that announces no `model`
  option at all is the same refusal ("offers no 'model' option").
- **`/usage` after an answer** (D15, M-K2: ~2 s, no model call). Only after `end_turn`: the answer's length is marked, `/usage` is sent as a second `session/prompt`
  on the same session under its own bound (`AcpClient.DefaultUsageBound`, 15 s, linked to the turn's token so never longer than what is left of it), the answer is
  what came BEFORE the mark and `AcpUsageLine.Parse` reads `Session total: N input, M output` out of what came after (thousands commas, culture-invariant; a number no
  `long` holds, `no LLM calls yet` and silence are all "not captured", 0 and `notCaptured: true`). A failure, a hang or a deadline during the second prompt never
  changes the first one's end, answer or exit.
- **The shim's words** (E4.5, the E4.4 review's M3). The flags on the shim's argv (`--home`, `--persons-bin`, `--model`, `--executable`, `--locks`), the three end words
  (`answered`, `not_started`, `model_not_offered`) and the spent exit (75) are `AcpWords` (`src_mcp/runners/Acp/AcpWords.cs`): `AskAcpMode` writes them for ANY profile and a profile's
  runtime (`KimiRuntime`) reads them from the same place, where they used to be imported from `KimiEnvironment` and `KimiReport`. No value changed. `KimiAcpProfile.BalanceSpent`
  stays with the profile: it is the failure NAME that profile defines for a known sentence. Still Kimi-named inside the generic shim: `KimiCredentialsLock.RootFor` (the lock-folder
  naming, ruling 2) and the `Kimi*` hold in `KimiShimHold` — reached only through the profile's `Hold` member.
- **The person's own Kimi is looked for before the hold** (decision 74 of the E4 plan; the epic 4 code gate). The sign-in locks serialise coai's launches only; a `kimi` the person runs beside a coai review
  that starts near the token's expiry would refresh the rotating token at the same time and sign them out. `KimiShimHold.Taken` therefore first asks `ForeignKimiWatch` — over the `IProcessList` seam
  (`HostProcessList`, Windows' toolhelp snapshot: read-only, no elevated rights, nothing opened or ended) — for a `kimi` that is not coai's own, **waits for it within the deadline** (polling every second; the
  hold gets what is left) and, past the deadline, answers `AcpHolding.Busy` — the shim's exit **69**, report `not_started`, no hold taken, no agent started — with "your own Kimi Code is running (pid N); coai does
  not start a second Kimi on the same sign-in while it runs, so two refreshes never race — close it or wait". **Coai's own is told apart by the parent chain**: a `kimi` whose parents (one listing, bounded,
  cycle-safe) reach this shim's pid or a process named `coai-mcp`. Why not the environment (`KIMI_CODE_HOME`) or the command line: both need the process's PEB (`OpenProcess` + `PROCESS_VM_READ`, refused for protected
  or elevated processes, so "unreadable" must be guessed one way) or WMI (`System.Management` is not Native-AOT safe); the executable path is the same for both. An orphan (parent gone) counts as the person's — it
  can still refresh; a server named `dotnet` is not recognised by name, so its other shims' trees count as foreign (wait, then busy: safe) while this shim's own is recognised by pid. **Not covered:** a person
  who STARTS `kimi` after coai's agent is already running, and one that refreshes in the seconds between the last poll and the agent's start. The profile takes the watch in its constructor (a test hands in a fake list);
  the tests that start the real shim skip while a real `kimi` runs on the machine (`TheOwnersKimi`).
- **What a Kimi launch leaves in the records** (decision 75). The ledger line's `model` is the model that RAN, by one rule — `ModelRan.Of(launch's, row's)` — used by `UsageLedger.Record` (a reviewer's line), the consultation turn (billed after `Build`), the question row and the check: the adapter's resolved default (Kimi's `kimi-code/k3-256k`, Vibe's) over the row's, which is empty for a row that names none; other adapters copy the row's, so nothing changes for them. And one Debug line per launch — `Kimi launch <provider>/<role> on <model>: exit N, end <end>[, failure <name>], usage captured|not captured` (or `no report`) — is written by `KimiRuntime.RateLimited`, the one per-launch read the executor makes before judging the exit: the only trace of a success's exit code and `end`. No answer, prompt or reason in it.

```mermaid
sequenceDiagram
  participant R as KimiRuntime (E4.4)
  participant S as coai-mcp --ask-acp
  participant L as KimiCredentialsLock
  participant A as kimi acp
  R->>S: argv --home --persons-bin --locks ... , prompt on stdin
  S->>S: refuse a missing flag (65), then AgentRefusal of the built request (65)
  S->>L: RootFor(--locks) for the whole turn
  S->>L: HoldTree(target of home/credentials, root) - Busy past the deadline: 69, Unusable: 65
  S->>A: start in the BUILT environment (inherits both hold files)
  A-->>S: session/new: configOptions model values
  Note over S: asked model not among them: model_not_offered (65), nothing set or spent
  S->>A: set_config_option, prompt
  A-->>S: end_turn
  S->>A: /usage (own bound, on the client's clock)
  A-->>S: Session total: N input, M output
  Note over S,A: tree kill by pid, then the hold disposed, then the report
```

**Lifecycle.** The shim reads its stdin to EOF — `ProcessLauncher` closes stdin after writing the prompt, so EOF means
"complete", never cancel — and only then starts the agent, whose own stdin stays open for the replies; stdout and
stderr are drained concurrently. The client has its own deadline (`--deadline-seconds`, under the row's timeout).
Everything after the agent's start — the clock, the pump, the four requests — runs inside the one `try` whose
`finally` ends it, and a deadline the clock cannot hold is refused BEFORE the start (the client's ceiling is a day,
`AcpClient.MaxDeadline`; the shim refuses `--deadline-seconds` outside 1..86400 with 65) — it used to throw past a
running child (finding 4). **Every exit path ends the same way** — normal end, deadline, a protocol failure, the
agent's early EOF, the caller's cancellation: `session/cancel` when a session exists and at most 1.5 s for the agent
to answer what is still pending, then the tree kill by this process's own handle through
`ProcessLauncher.EndTreeFirstAsync` (the launcher's parts in the other order, never copied) WHILE THE AGENT IS STILL
ALIVE, then stdin closed, then the wait. The kill comes BEFORE the close (finding G of the risk consultations,
2026-10-12 — `EndItAsync` closed stdin first, the launcher's right order for a child handed one prompt): closing stdin
is the EOF a well-behaved agent exits on, and a process that has exited can no longer name its children — on Linux
they are reparented to init the moment it goes, and the kill that follows finds an empty tree. **Not observable on
Windows, and said so:** the `Process` object keeps the exited parent's handle and .NET's tree kill still finds the
children by their stale parent pid, so `APrematureEofIsAProtocolEnd_AndTheGrandchildIsGoneToo` — the parent definitely
gone before the cleanup, the grandchild's pid recorded at its spawn — passed under the old order too; the fix is by
the finding's reasoning. **Known limit:** a parent that exits BEFORE the kill (its own early EOF, a crash) loses its
tree on Linux and macOS — shown by CI on both on 2026-10-12, where the test now reports itself skipped with the limit named; the follow-up is a Windows Job Object / a Unix process group owned by the transport, proposed and not
built here — recorded in `todo/PLAN_vibe_and_kimi_runtimes.md` §4 as a condition before the shim launches Kimi on any
host but Windows (the code gate of epic 4, 2026-10-12). The agent is STARTED by `ProcessLauncher.Started`, the one
place a child is built (the same gate: the transport's own copy had the resolver and the encodings but not the
environment rule; `OnlyTheLauncherStartsAProcessTests` scans `src_mcp/runners` and `src_mcp/src` and keeps it the
only one). The agent's optional `line`/`limit` window on a read is cut by scanning for its newlines, never by
splitting the file (`AcpSessionWindowTests`: a two-line window of two million lines allocated 80 MB before). Earlier: green on the first run only by the order of two timers (finding 8; `AnAnsweredTurnsGrandchild_IsGoneToo`). The agent's EXIT is watched beside its output: a grandchild inherits the
stdout pipe's write end, so an agent that exits mid-turn leaving one behind never delivers EOF — the fake agent's
heartbeat grandchild held the pipe until the deadline on the first run
(`APrematureEofIsAProtocolEnd_AndTheGrandchildIsGoneToo`, red: *Expected Protocol … but found Deadline*). Memory is
bounded on every path: a line past 16 Mi characters is not read further (a protocol end, the agent killed), the
answer past 8 Mi characters likewise, and the three trace lists keep at most 1000 entries each with the rest COUNTED
(`droppedTraceEntries`), tool calls found by id rather than by a scan (finding 5). **And the trace is bounded in
SIZE, not only in count** (the code round, two reviewers, 2026-10-12): a thousand entries each carrying fields near the
line cap — a read path, a permission title, a tool-call id — would have had the session retain gigabytes, so every
string a trace entry keeps is cut to 512 characters with an ellipsis (`AcpSession.MaxTraceFieldChars`;
`truncatedTraceFields` counts the cuts), and all three lists share a 1 Mi-character budget
(`AcpSession.MaxTraceChars`) past which an entry is dropped and counted with the ones the entry cap drops; a tool-call
update that would pass the budget leaves the kept entry standing, and the tool-call index is keyed by the bounded id.
The report on stdout carries the same bounded lists and both counts; the answer keeps its own 8 Mi cap
(`AReadPathOfAMillionCharacters_IsRetainedTruncated`, `AThousandPermissionRequestsWithHugeTitles_StayUnderTheTraceBudget`,
`TheAggregateTraceBudget_DropsEntriesPastIt_AndCountsThem`, `ANormalShortTrace_IsRetainedWhole`).

**Exit codes** (never 64 — `.agents/PROJECT.md`): **0** answered (`stopReason: end_turn`); **65** declined before the
agent starts (no or unknown `--profile`, no `--model`, no or missing `--cwd`, a `--deadline-seconds` outside 1..86400,
an empty prompt; for Kimi no `--home` / `--persons-bin` / `--locks`, an agent request that is not coai's own environment, a hold that cannot be
taken, a model the session does not offer); **69** ended before an
answer — not started, another Kimi holds the sign-in past the deadline, the deadline, or cancelled (read by the parent as "usage not captured"); **70** the agent's own
failure — a JSON-RPC error to a client request, or a `stopReason` other than `end_turn`; **75** a known spent sentence;
**76** (EX_PROTOCOL) the stream broke — output closed or the process gone before answering, not listening, over the
answer ceiling; **77** a known sign-in or plan sentence.

**The stdout shape**, one JSON object on EVERY exit (`KimiReport` — Kimi's own reader, because the usage is nested — is what `KimiRuntime.ReadAnswer`/`ReadUsage`/`RateLimited`/`WhyItFailed` read it with): `answer`, `end` (`answered` | `not_started` | `agent_failed` | `deadline` |
`protocol` | `cancelled` | `model_not_offered`), `stopReason`, `reason`, `sessionId`, `failure` (only when a known sentence matched), `usage`
in the api shim's field names — `tokensIn`/`tokensOut` the session's totals from `/usage` asked after an answered turn (E4.3, M-K2; `notCaptured: true` and 0 when
it could not be had — never a guessed number; cost `null`, D9) — plus `contextUsed`/`contextSize` from the last `usage_update` when one came, and
the trace: `refusals` (`tool`, `kind`, `option`), `toolCalls` (`id`, `title`, `kind`, `status`), `reads` (`path`,
`served`, `reason`), and `droppedTraceEntries` — how many entries the three caps dropped, 0 when none.

```mermaid
sequenceDiagram
  participant P as ReviewerExecutor (KimiRuntime's request)
  participant S as coai-mcp --ask-acp
  participant A as kimi acp
  P->>S: prompt on stdin, then EOF (= complete)
  S->>A: initialize {fs.readTextFile:true, writeTextFile:false, terminal:false}
  A-->>S: agentInfo, authMethods
  S->>A: session/new {cwd, mcpServers: []}
  A-->>S: sessionId, configOptions
  S->>A: session/set_config_option {configId: model, value}
  A-->>S: ok (an error here: 70/77, no prompt spent)
  S->>A: session/prompt [{type: text, text}]
  loop while the prompt is awaited
    A-->>S: session/update agent_message_chunk · tool_call · usage_update
    A->>S: session/request_permission
    S-->>A: outcome selected reject_once (else any reject_*, else cancelled)
    A->>S: fs/read_text_file {path}
    S-->>A: content, or -32602 from the boundary
    A->>S: any other request
    S-->>A: -32601 not offered by this client
  end
  A-->>S: stopReason
  Note over S,A: every way out: session/cancel → ≤1.5 s for its answer → tree kill by pid, the agent still alive → wait
  S-->>P: one JSON object on stdout; exit 0 / 65 / 69 / 70 / 75 / 76 / 77 — never 64
```

Tests: `AcpClientTests`, `AcpClientUsageTests`, `AcpUsageLineTests`, `AcpReadBoundaryTests`, `KimiAcpProfileTests`, `AskAcpModeTests`, `AskAcpModelAndUsageTests`, `AskAcpShimScenarioTests`
(the REAL binary through the real launcher) and `AKimiShimScenarioTests` (the real binary on an owned home: the built environment, the hold seen from inside the agent, busy, unusable, no environment read) — listed in [module_tests.md](module_tests.md). The scripted agent is the
fake CLI's `acp-agent <script>` verb (`src_mcp/tests_fakecli/AcpAgent.cs`).

### The first live round's two defects, fixed (2026-10-13 — research/RESULTS_vibe_confinement.md §26)

- **UTF-8 on every path.** `VibeLaunch.Built` adds `PYTHONUTF8=1` to the built environment and `EnvironmentRefusal`
  admits exactly that set — four names, `VIBE_CLI=python` and `PYTHONUTF8=1` pinned. Without it CPython 3.14 on Windows
  wrote `--output json` in cp1252 and a `→` killed a paid review with exit 2. Every Vibe launch goes through the one builder:
  the reviewer and its retry and repair (`ForLaunch` changes argv only), `consult`, a question row, the consultant check and
  the `providers` probe; `scripts/lib/vibe.mjs` exports the probes' `BUILT_FIXED` and `builtEnv`, held to the product's.
  `PYTHONIOENCODING` is not added (narrower, unmeasured, subsumed). A non-zero exit is still never read as an answer, even
  with an export: the variable prevents the crash, a real exit 2 must stay a failure, and the export's message shape is
  unmeasured; `VendorDiagnosis` names the crash ("codec can't encode character", kind `BrokenInstall`, cure: update
  coai-mcp).
- **Read-only FOLDERS.** Vibe unpacks its plugin package with the ReadOnly attribute on folders; `GitScratch.DeleteEvenIfReadOnly`
  cleared files only, so a round's `vh-*` home failed its delete and the six-hour sweep (the same deleter) failed on it for
  ever. Each real folder's ReadOnly is now cleared before its entries go — links still unlinked by name, never entered.
  Every deleter that meets a Vibe home goes through it: the round's scratch (`RoundScratch`), the six-hour sweep
  (`PanelService.PruneOldScratchDirs`), D20's home sweep and `close_consult` (`ConsultantHomeSweep`), a question row's
  `finally`, the consultant check's scratch, the snapshot's root, the export folder and the probe home — and the test
  suite's own `TempDir`, which now calls it instead of a copy.
- **The ledger names the release.** `LaunchTurn.CliVersion` carries what the launch control ASKED (`vibe --version`
  before every launch) as `vibe 2.26.1` — never Vibe's raw line, which begins with the interpreter's path under the
  person's profile — through `ReviewerLaunch` and `ReviewerOutcome.CliVersion` to the line's `cliVersion`, when the row's
  own options carry none (`UsageLedger.VersionedBy`).

## A Vibe home stays under MAX_PATH, is private to the person, and a consultant launch is capped (2026-10-15, `research/PLAN_vibe_live_round_fixes.md`)

Four defects of the first live runs (RESULTS §27, §28), fixed together:

```mermaid
flowchart TD
  L[VibeLaunch.TakeAsync] --> H[host D18] --> E[built environment D17] --> B[VibePathBudget.Refusal home]
  B -->|over 102 characters on Windows| R[launch-refused: sentence names the number and COAI_CONSULTANT_HOMES]
  B -->|fits| M[model D10] --> P[HomeMade: parent must exist] --> T[home turn] --> V[vibe --version] --> C[VibeHome.Refusal shape then hashes]
  subgraph sites [every home is under one root]
    RR[round: RoundScratch.Reserve] --> OS[VibeHomes.ReserveOneShot] --> PF[PrivateFolder.Open root coai-vh]
    QR[question row / check] --> OS
    CV[conversation: ConsultantPlaces.OwnedAsync] --> PF2[PrivateFolder.Open root coai-vibe]
  end
```

- **`VibePathBudget`** (`Vibe/VibePathBudget.cs`) is the one adapter for the path numbers: Windows `FileLimit 259` (read from `WindowsPathLimits.FileUnits`), `DeepestChild 156`
  (Vibe writes `logs\session\unified\<36>\chunks\.<64 hex>.json.<16 hex>.tmp` below its home: 134 persisted plus 22 for the atomic
  write), counted in UTF-16 units. There is no budget off Windows (D18 refuses Vibe there first) and no long-paths exemption (the
  registry flag is not proof that Vibe's interpreter is long-path aware; M-V18 measures it). It is resolved once in `VibeRuntime`'s
  constructor from the PROCESS's platform (`ForThisProcess`), with `VibePathBudget.None` for a test and an `AsyncLocal` seam (`Using`)
  for a scenario that drives the real service. It is checked in `VibeLaunch.TakeAsync` right after the environment, before the home
  is made or `--version` runs. Home lengths at the default root: round `47 + u` (fits a 55-character profile name), row and check
  `42 + u` (60), conversation `68 + u` (34).
- **`VibeHomes`** (`Vibe/VibeHomes.cs`) makes `<root>\coai-vh\<8 hex>` (the pinned `coai-vh` handle is released on EVERY way out of `ReserveOneShot` that does not move it into the home: a refused lock, a throw while the folder is made; `OneShotSteps` / `HomeIo` are the seams a test uses for a folder that cannot be made, listed or removed). `ReserveOneShot` returns an `OneShotReservation` (`None` for an
  empty root, so settings built by hand keep their old scratch home; `Refused(sentence)`; `Reserved(OneShotHome)`). The `OneShotHome`
  holds the folder's `coai-turn.lock` and the private folder's handle for its life and, on every way out, empties the folder UNDER the lock (its Kimi homes junction-first — a stop keeps it, said) and deletes the lock file and the folder after the release (E5.3, *The owned Kimi homes* below).
  `SweepOneShot` (called from `PanelService.PruneOldAnswerDirs(homesRoot)`, at most every ten minutes) removes a folder older than six
  hours under its lock; the lock, not the age, protects a live home across two servers on one root, and a link is never entered.
  `coai-vh` is a sibling of `coai-vibe` OUTSIDE `ConsultantHomes.All`, so the D20 conversation sweep never judges it. Home names: round
  `<8>\<6 hex of provider/role>`, row and check `<8>\h`, conversation `<id>\h`. A Vibe export lives beside the home in the same owned
  folder (`VibeRuntime.OwnedOr`), outside `VibeHome.Refusal`'s walk.
- **`PrivateFolder`** (`Files/PrivateFolder.cs`, D7 per the security review) is the ONE entry into `<root>\coai-*`. Its Windows half is three files by what they do, so the rules run on every OS: **`PrivateAcl`** (`Files/PrivateAcl.cs`) holds every rule as a pure function of `AclFacts` (owner, protected, entries as `AceFact`s with SIDs as text): the wanted DACL, `IsExactlyOurs`, the owner rule, `NeedsReset` / `Inherited` for descendants, `Exposure` (who could read or modify a wide folder) and every refusal sentence. **`PrivateFolderWindows`** (`Files/PrivateFolderWindows.cs`) is the flow over an `IFolderShell` (create, open, final path, read, replace, walk the children, reset); the Linux suite drives it through a fake shell. **`PrivateFolderWindowsNative`** (`Files/PrivateFolderWindowsNative.cs`) is the shell: `[LibraryImport]` declarations and handles only, no `unsafe` code (the wanted descriptor is a pinned managed array), reading a real descriptor with `RawSecurityDescriptor` into facts. `RawSecurityDescriptor` and `SecurityIdentifier` throw `PlatformNotSupportedException` on .NET 10 Linux (measured), which is why the facts are plain records. The shell is the one file in `sonar.coverage.exclusions` for this work (SonarCloud analyses on Linux; `PrivateFolderWindowsTests` run it in the `windows-latest` job). A structural test
  (`PrivateFolderTests.EveryEntryIntoACoaiFolderUnderTheHomesRoot_GoesThroughPrivateFolder`) fails on any other `Path.Combine` with the
  root or a `coai-*` name. The root must be absolute, local and EXIST (coai never creates it). On Windows a missing folder is created
  atomically with a protected DACL of the person, SYSTEM and Administrators (SIDs). Every folder is then verified BY HANDLE: ONE handle is opened (read-control, attributes, list-directory, a data right because a handle of attributes alone records no share mode, measured by E7, and WRITE_DAC when the person may; shared read and write, never delete), and through that handle its final path must equal `<canonical root>/<name>` component by component (a link or a swap is refused), its owner must be the person or Administrators (another owner is refused, naming it) and its DACL exactly the three Allow entries. A wrong DACL on the person's own folder is re-ACLed through the same handle with one log line saying who could read or modify it until now, and then EVERY DESCENDANT is walked (a link is never entered or touched) and reset to inherit when it holds an explicit entry or a protected DACL: propagation replaces only inherited entries, so without the walk an explicit `Everyone: Read` on a transcript survived 'made private'; a child that cannot be reset refuses the folder by name. The walk runs only when the parent itself needed the re-ACL (a stated limit). The handle that was verified is the handle that is HELD (E10: a folder renamed away and replaced during the re-ACL cannot be handed back; a folder somebody holds open for delete cannot be opened at all). On Unix the folder is created `0700` and must not be a symlink; a pre-existing one with a group or other bit is MIGRATED as on Windows (a wrong DACL of the person's own folder is re-ACLed): `chmod 0700` only succeeds for its owner or root, so success is the owner check, the mode is read back, and one line says what it was; a chmod that fails refuses the folder naming its mode (`PrivateFolder.UnixVerdict`, a pure function over a mode and what chmod does). There is no walk of the children on Unix: a 0700 parent stops anyone else traversing it, and a normal user has no bypass-traverse privilege. Limits: a local administrator and SYSTEM are outside the threat model;
  re-ACLing does not undo contents planted while the folder was wide (the per-launch home check judges those), and the walk checks every child's OWNER: one that is not the person or Administrators refuses the folder by name, because an owner holds an implicit WRITE_DAC and could widen the DACL again right after the reset; a `coai-*` folder
  another user made first on a shared root cannot be deleted by the person, so the cure is another folder. `VibeLaunch.HomeMade` makes
  only the home, never the chain above it.
- **A launch-control refusal is `launch-refused`.** `ReviewerOutcome.NotStarted.ByLaunchControl` is set from `LaunchTurn`, whose
  `CliMissing` marks the one refusal that IS a missing CLI (`Win32Exception` 2 or 3 from `--version`). `ConsultFailure.LaunchRefused`
  (`shared/consult-failure-kinds.json`, the extension's label map) keeps the whole sentence under `Redaction.TitleLimit`, so its cure
  ("delete {home}", "set COAI_CONSULTANT_HOMES") reaches the person. A `--version` that started and printed no release is
  `launch-refused` with both cures.
- **A second turn starts on the home its first left.** In the manifest (`shared/vibe-home-manifest.json`, generated by
  `scripts/vibe-home-manifest.mjs`), `logs/session/plugins/tmp/**` joins `varying` (Vibe's re-digested staging folder, judged before
  the pinned prefix, starters still refused) and the new `varyingFolders` admits `logs/session/plugins/data/**` as EMPTY folders (a file directly under `data/` is refused too)
  only; Vibe adopts a plugin's runtime code from there unchecked, so any file is refused. `deepestChild` is recorded per version (156
  for 2.26.1, by hand once, from run 2's failing path).
- **`VibeLimits.ConsultantTurns = 20`.** `VibeConsultant.Build` adds `--max-turns 20` after `--time-limit` (question row, conversation
  turn, consultant check); a review (`VibeRuntime.Build`, retry, repair) never carries it. `WhyItFailed` says `turn_limit` and
  `token_limit` as coai's neutral sentence (only that coai's cap stopped the launch before it answered: a conversation turn or a check may not be a file question at all, and a productive investigation can use its budget up too; the file-search guidance "if the question names files, name them exactly, Vibe cannot list a folder" is `IConsultantRuntime.QuestionRowAdvice`, which only the QUESTION ROW's report appends), and `ConsultFailures` follows the scheduler's precedence: a stderr line that announces a failure first (`ReviewerSummaryFactory.StderrAnnouncesAFailure`, the rule `Because` uses), then the adapter's reading, then a stderr label that announces nothing. The cause (no listing) is
  [PLAN_a_vibe_row_is_told_what_its_folders_hold.md](../todo/PLAN_a_vibe_row_is_told_what_its_folders_hold.md).
- **M-V18 note (2026-10-15, the judge).** `VibePathBudget` measures `Path.GetFullPath`, which keeps 8.3 short names as written. If Vibe's interpreter resolves the real path, a folder named `RUNNER~1` is longer than the budget counted. M-V18 must measure that before the budget is relaxed or trusted at its edge.
- **`LaunchTurn.Refused` states its cause** (code gate 2026-10-15): `RefusalCause { LaunchControl, CliMissing }` is REQUIRED, so an adapter's refusal never reads as coai's own launch check by default (Kimi's launch will call it too); `ReviewerExecutor` maps only `LaunchControl` to `NotStarted.ByLaunchControl`.
- **Install cure is per OS** (`VendorDiagnosis.InstallCure`: `uv tool install mistral-vibe` on Windows, Mistral's script on Linux), so `VibeLaunchControlTests.TheKind_…` compares with the platform's own cure instead of spelling the Windows one. Fixed after: the default was `OperatingSystem.IsLinux()`, which gave macOS the Windows commands (uv, and Google's PowerShell line) although the vendors' scripts serve Linux and macOS; `InstallCure(runtime, HostKind)` is the seam, and only Windows gets the uv and PowerShell forms (`EveryHostButWindows_GetsTheVendorsShellScript`, first red: the `MacOs` case got `install it with uv…`).

## The owned Kimi homes — a conversation's kept across turns, every one-shot disposed junction-first (2026-10-16, E5.3 of `todo/PLAN_vibe_and_kimi_runtimes_E5.md`)

Built on Fable by the plan gate's command (authentication: the home holds a junction to the person's ROTATING sign-in). Two shapes, one disposal:

```mermaid
flowchart TD
  subgraph conversation [a conversation: coai-kimi/id — ConsultantPlaces.ForConversationAsync]
    F[folder: tree/, the stamp, coai-turn.lock] --> K["kh-&lt;10 hex&gt; — KimiHome.HomeFor(OwnedScratch = the folder)"]
    K --> J[home/credentials → the person's folder, config.toml, os/]
  end
  subgraph oneshot [a question row, a check: coai-vh/8 — VibeHomes.ReserveOneShot]
    O[OneShotHome: coai-turn.lock held for its life] --> K2[kh-* made by KimiLaunch]
  end
  T[a turn: KimiRuntime.TakeTurnAsync] -->|A folder turn, B folder lock, C kh turn, D sign-in gate| K
  D1[OneShotHome.Dispose / SweepOneShot] -->|under the lock: KimiHome.DisposeAllUnder, then every entry| E[release, then the lock file and the folder]
  D1 -->|a Stopped: a live tree, a lost name| KEEP[kept with its lock file, said; the sweep takes it later]
```

- **The conversation's root is `<folder>\kh-<10 hex>`, never the folder itself** (decision a, R1). The place holds the FOLDER's in-process turn until the launch has
  been read (`ConsultantPlaces.cs`), and `KimiLaunch.TakeAsync` takes the ROOT's turn; both are one non-re-entrant `SemaphoreSlim(1, 1)` per path (`VibeHomeTurns`),
  so a root that were the folder would wait for its own caller until the token cancels. `KimiRuntime.Build` already roots at `KimiHome.HomeFor(OwnedScratch, …)`; E5.3 pins it
  (`AConversationsKimiHomeTests.AConversationTurn_StartsOnItsKhRoot_AndNeverWaitsForItself`, red against the folder-as-root in 5 s). The home is made at the first turn
  (`KimiHome.Made`, fresh only) and written by nobody after; a junction retargeted or a re-login between turns is refused before any process starts, the home kept as it is.
- **The lock order** (decision d, R2): a turn takes (A) the folder's in-process turn → (B) `coai-turn.lock` → (C) the `kh` root's turn → (D) the sign-in GATE → in the shim (E) the
  foreign-`kimi` wait → (F) the sign-in's tree hold → (G) the per-home `coai-tree.lock`. **Every disposer takes with NO wait** (`HeldFile.Take`, `VibeHomeTurns.TryTake`, one
  probe of G) and never D, E or F; so the sweep's reversed order B → A is safe, and a new wait may only ever be added on the acquirer's side, on something no disposer holds.
- **Where the sign-in really is, re-asked before every turn** (decision j, R8): `Junctions.ResolvedRefusal(target)` — the make-time `Resolved` check made public, one sentence,
  two callers — runs twice per turn, both BEFORE any lock: on the person's HOME as the last check of `KimiLaunch.Prepare`'s pre-read list, before their
  `config.toml` is read from it (the review's M1 — a swapped ancestor gets no read from the share, not one; asked only of a folder that exists, so a
  sign-out keeps its own sentence), and on the `credentials` folder in `KimiLaunch.Rendered` right after its existence check. An ancestor swapped for a
  link to a share since the home was made refuses the turn ("resolves to … not a local drive path … (D19)") and leaves no file under `kimi-locks`.
- **Every coai Kimi launch on one sign-in passes the one gate** (decision k): two conversations' turns started together peak at one live launch, the second starting after the
  first's end; a gate held by another process is waited for in one-second slices and the launch starts within two seconds of its release (`AConversationsKimiHomeTests`, S5.3.16).
- **A one-shot home ends junction-first, UNDER its lock** (decision g, R5 — the judgement overruled step 3 of the brief): `VibeHomes.EmptiedUnderItsLock(folder, kept, io)` is
  the ONE helper the owner (`OneShotHome.Dispose`) and the sweep (`SweepOneShot` → `RemovedUnderItsLock`) share: `KimiHome.DisposeAllUnder` first; on any `Stopped` → false, nothing
  more deleted, the folder KEPT with its lock file and the stop said in its own words (the owner: `the Kimi home in {folder} is kept: {reason}; the scratch sweep takes it once
  its tree has ended`; the sweep: `one-shot Vibe homes: {folder} is kept this pass: {said}`); otherwise every entry but the lock file, under the lock. Then the lock (and the pin)
  given back, then `RemovedAfterItsLock`: the lock file and the folder — "already gone" (a sweep took it in the window) is silent. `HomeIo.Delete` is `GitScratch.DeleteEntry`
  (public since E5.3: a link by its own name, a folder whole, a FILE as a file — the old `DeleteEvenIfReadOnly(entry)` threw on a file beside the home), and `OneShotHome.Io`
  replaces the old whole-folder `Remove` seam so a test can see the lock's state at the moment each entry goes.
- **The root-less fallbacks** (R6): `QuestionRowLaunch.RemoveScratch` disposes the scratch's `kh-*` homes before the bare deleter; `ConsultCheckScratch.Delete` disposes
  `<root>\own` (`ConsultantCheck.OwnName` — the check's home is one level DOWN) and the root. A stop keeps the scratch for the six-hour scratch sweep, which asks the same probe.
- **No path budget for Kimi** (J3, S5.3.11): coai's walk reads and disposes a home whose `sessions\wd_…\session_…\agents\main\wire.jsonl` passes 300 characters.

Tests: `AConversationsKimiHomeTests`, `AOneShotKimiHomeIsDisposedJunctionFirstTests`, the E5.3 rows of `ConsultantHomeSweepTests`, `KimiHomeTests.AHomeWhoseDataPathPasses260_…`,
`PrivateFolderWindowsTests.AReAclOfCoaiKimi_NeverCrossesTheJunction_IntoTheSignIn` — [module_tests.md](module_tests.md).

## The Kimi home, its sign-in locks and its launch control — `src_mcp/runners/Kimi/` (2026-10-15, E4.2 of `todo/PLAN_vibe_and_kimi_runtimes_E4.md`)

Kimi runs on the person's LIVE sign-in: a coai-owned `KIMI_CODE_HOME` whose `credentials` is a junction to the person's own folder
(D19). Kimi's refresh token ROTATES, so two refreshers sign the person out, and a deleter that walks the junction deletes the sign-in.
This unit is the library the shim (E4.3) and `KimiRuntime` (E4.4) call. Nothing here starts `kimi acp`; it checks, builds and holds.

```mermaid
flowchart LR
  P[KimiPlaces.Resolve<br/>real profile, once, in the parent] --> L[KimiLaunch.TakeAsync]
  L --> A[before the turn: host, tools, model, environment,<br/>person's slot, credentials folder, model block, render, KimiHome.Made]
  A --> T[VibeHomeTurns.TakeAsync root] --> G[KimiCredentialsLock.TakeAsync gate]
  G --> V[KimiHome.Refusal -> kimi --version in the BUILT environment -> KimiHome.Refusal]
  V --> H[LaunchTurn.Holding: warning when the version is unmeasured]
  S[shim, E4.3] -->|HoldTree, inheritable| K[(kimi inherits the hold)]
  D[KimiHome.Dispose] -->|HomeProbe free?| U[unlink junction -> verify the person's names -> GitScratch]
```

- **`KimiPlaces`** resolves every path ONCE, in the unredirected parent, from an injected `env`, the REAL profile and a file test:
  `PersonsHome` (`KIMI_CODE_HOME` else `~/.kimi-code`), `PersonsBin` (`KIMI_INSTALL_DIR` else the same, plus `/bin`), the tool
  folders, the absolute `kimi`. `ForShim(root, personsBin)` reads NO environment — inside the shim `USERPROFILE` IS the owned `os/`.
  The shim's three place flags are `--home <owned root>`, `--persons-bin` and (new) `--locks <KimiCredentialsLock.Root>`.
- **Tools.** `KimiTools`: `rg` and `fd` must each be found in the person's `bin` or on the parent's `PATH` (the name, then each `PATHEXT`
  suffix — `ExecutableResolver.In`, shared), else the launch is refused before any process with the two winget commands. They are
  NEVER admitted into the home by hash (the owned home holds no code); the built `PATH` begins with the person's `bin`, then the folder of
  each tool found elsewhere, then the parent's entries (`KimiEnvironment.BuiltPath`, idempotent).
- **The config is RENDERED, never copied** (`KimiConfig`, byte for byte the probe's rung 3; LF, no BOM; a value needing an escape is a
  refusal naming the KEY). The slot is READ (`KimiPersonsConfig`: type must be `kimi`, storage must be `file`), the model block is the
  person's own `[models."id"]` when whole and on `managed:kimi-code` (`CodexConfigFile.TableValue/TableStrings/HasTable`, the one
  reader) else the pinned entry of `shared/kimi-model-blocks.json` (embedded; `KimiModels.Curated` IS its ids, the first is the default).
- **The home check** (`KimiHome.Refusal`, before AND after `--version`) is an allowlist: `home/` holds only the `credentials` junction
  (must point at the person's folder, never descended), the one `config.toml` (compared as BYTES), Kimi's own data folders and files
  (RESULTS §18), the `device_id` file Kimi writes when a launch's token refresh rotates the sign-in (RESULTS §27) — a regular file of at most 64 bytes, pinned by size and never by a format and an EMPTY `workspace-trust`; `bin/`, `mcp.json`, `skills/`, `AGENTS.md`, any link and any unlisted name refuse by name.
  `os/` must exist and be empty. The root may hold more (S5's `tree/`, `coai-turn.lock`, `coai-tree.lock`): it is judged only for being a link.
- **Two locks per sign-in** (`KimiCredentialsLock`, under `<LocalApplicationData>/coai-mcp/kimi-locks/`, never under `coai-kimi/` where the D20
  sweep walks, never in temp). The key is SHA-256 of the UPPER-cased FINAL PATH of the opened folder handle (`HandleRead.FinalDirectory`):
  one sign-in, one key, whatever the spelling (case, 8.3, `..`, an ancestor junction). A folder the kernel cannot name has NO key and
  takes no lock — never the spelling. The GATE (`<key>.lock`, the server's, non-inheritable) serialises launchers, waited for in one-second
  slices inside the row's timeout, held by the `LaunchTurn` until the launch is read (the home's turn first, the gate second, released in
  reverse). The TREE HOLD (`<key>.tree.lock` + `<root>/coai-tree.lock`, the SHIM's, `FileShare.Inheritable`) is taken immediately before
  the agent starts: `kimi` inherits it, so the sign-in stays held while EITHER lives — a coai-mcp killed over a still-refreshing `kimi`
  must not let a second refresher in. MEASURED by E4.3 (M-K15, RESULTS §27): both files are Held while `kimi` lives and Free in the poll it is gone in, 6 of 6 cut launches, three with an `rg` running — nothing of Kimi's outlived it, so the hold GATES.
  The per-home file is waited for 500 ms (`HomeWait`): a disposal's `HomeProbe` opens it exclusively for an instant. The residual: every turn ends in a tree kill, so a `kimi` between its refresh request and the write of the rotated pair loses the
  rotation, exactly as the person's own `kimi` would; `kimi login` cures it (M-K14 decides whether a grace is needed).
  **M-K14 note, 2026-10-20 (`PLAN_a_spent_kimi_quota_is_not_a_lost_sign_in.md` D6).** Every Kimi exit 77 recorded since 2026-10-16 is **unclassifiable**: coai kept only
  the cure, never the vendor's text, and no `kimi-code.log` survives (the homes are removed after each round). On 2026-10-18/19 they coincided with a 100 %-used 5-hour quota,
  and over ACP a quota answer may have been filed as `not_signed_in`. So a quota cause existed and cannot be excluded; the refresh-rotation suspicion is neither confirmed nor
  cleared by these exits. From the first coai-mcp release after 0.62.0 that carries story 2 (`the vendor said:`), the vendor's sentence is kept, and a new exit 77 can be read.
- **Disposal** (`KimiHome.Dispose`; refused through a link — a root or `home/` that is itself a link answers `Stopped` from `Dispose` and is skipped by `DisposeAllUnder`, left to the deleter that removes the link by its own name): (1) the per-HOME hold probed (`Held` or `Unknown` stop with nothing unlinked and nothing outside coai's tree
  opened), (2) `credentials` unlinked by its own name, (3) the person's folder's entry names verified (200 ms settle, `GitScratch.StillMissing`),
  (4) only then `GitScratch.DeleteEvenIfReadOnly`. A `Stopped` deletes nothing more and every caller LOGS it. `DisposeAllUnder` does steps
  1–3 on a folder's own home and every `kh-*` child and leaves the rest to the caller's deleter; the D20 sweep calls it under its locks
  (a stop keeps the folder this beat), the round's scratch does (E4.4, *The Kimi reviewer* below: a stop keeps the scratch), and since E5.3 so do the
  one-shot owner and sweep (`VibeHomes.EmptiedUnderItsLock`) and the row's and the check's root-less fallbacks (*The owned Kimi homes* above). **Stated limit:** the deleter's link checks are path checks at one
  moment; closing the swap needs handle-based deletion, and a same-user process able to swap folders in coai's tree could touch the
  credentials directly.
- **An ancestor of the credentials target may be a link** (a relocated profile); the target itself may not. `Junctions.Refusal` asks the
  kernel where the target really is and refuses only a resolution that leaves the local drives.
- **The built environment** (`KimiEnvironment.Built`, its own unit; `KimiLaunch` is the checks and the launch): not inherited, `ProcessEnvironment.Minimal`, exactly seven names — `KIMI_CODE_HOME`,
  `KIMI_CODE_NO_AUTO_UPDATE=1`, `USERPROFILE`, `HOME`, `HOMEDRIVE`, `HOMEPATH` (all into the owned `os/`) and `PATH`; `EnvironmentRefusal` admits
  exactly what `Built` makes. The version probe is built from the LAUNCH request's own PATH (`KimiEnvironment.PathOf`), so one PATH source feeds both, and a person's home that is not on a local drive is refused by its spelling before any read, so a UNC home is never connected to. An unmeasured Kimi (`KimiAcpProfile.MeasuredVersions` = `2.1.1`) is run; it is WARNED about only when its MAJOR was never
  measured (`VersionWarnings.MajorWasMeasured`, the owner's order of 2026-10-27, E5.4 deviation 38: 2.3.3 says nothing, 3.x warns; Vibe the
  same, against the versions measured on its own platform, `VibeHomeManifest.MeasuredOn`); a version-less or unstartable one is refused.
- **Nothing of the sign-in is ever written by coai:** it reads only the slot's NAME and `type`/`base_url`/`storage`/`oauth_host` and the credentials
  folder's entry NAMES, and never opens a credentials file. `KimiCanaryTests` pins that no string coai composes contains a canary from the
  sign-in or from the `moonshot-ai` row's `api_key`; the agent's own stderr and error text are vendor text, outside the pin.

## Linux building blocks for Kimi — the Kimi-independent half of E5 (2026-10-16, `research/PLAN_kimi_and_vibe_on_linux.md` DL6–DL10; A2 and A3 specs)

Mechanical pieces, built before the Kimi launch is opened on Linux (when this was written `KimiLaunch.HostRefusal` was not yet lifted; E6 lifted it for WSL2 on 2026-10-17, see *Kimi on WSL2* below), **the pieces were built first and wired into nothing; A2 (below) wires the lock, the listing and the junction shell, A3 (below) built the teardown and the survivor marker, and the integration step joins them to A2’s seam**: before A2 no `KimiCredentialsLock`, `KimiLaunch`, `AcpTransport`,
`AskAcpMode`, `ForeignKimi` or `HostProcessList` code calls them. Each file that comes from wsl_care (MIT, the same owner) says so in a header; what was not ported is named there too.

| Piece | File (`src_mcp/runners/…`) | What it is | Tests |
|---|---|---|---|
| Mount table | `Files/MountTable.cs` | Ported: `Parse`, `Holding`, `MountEntry.IsDrvfs` over `/proc/self/mountinfo` (octal escapes decoded, super-options raw). `IsWholeDrive` is not ported. Judge fix (2026-10-16): `MountEntry.Id` (field 0, the mount id) and `Find(mounts, path, MountIdentity)` → closed `MountHolder` (`Found` / `NoMount` / `Unproven`). The TEXT rule (longest mount point) is wrong under an over-mount (a drvfs mounted later over `/data` hides an ext4 at `/data/linux`), so the kernel's answer wins: `Mounted(id, major, minor)` finds the mount BY ID; `Device(major, minor)` (no mount id, kernel before 5.8) keeps the text rule but refuses on a device mismatch; `Unreadable` refuses. `Holding` stays as a thin wrapper (text rule). | `MountTableTests` (written fresh — wsl_care has none) |
| Mount locality | `Files/MountLocality.cs` | DL6's rule: `Refusal(target, realPath, mountInfo)` — a drvfs mount (`9p` + `aname=drvfs`, `drvfs`, `virtiofs`) is refused wherever it is mounted; an unreadable table, one no mount of which holds the path, or a mount that cannot be PROVEN is refused too. The 3-argument overload asks the kernel (`Identify` = `statx` with `STATX_MNT_ID`, retried without it for the device alone); the 4-argument overload takes the answer as a seam (tests hand a `MountIdentity`). | `MountLocalityTests` (S-K12, everywhere; the real-kernel arm on Linux) |
| File status | `Files/FileStatus.cs`, `Files/LinuxStatx.cs` | `FileStatus` + `SameFileAs` verbatim (plus the init-only `MountId`, `stx_mnt_id` u64 at 144, asked with `STATX_MNT_ID` 0x1000); `LinuxStatx` is the one `statx` import (`"libc"`): `OfPath`, `OfHandle`, the offsets decoder, a closed `StatxRead`. An answer without ANY trusted field it was asked for (type, owner, inode, mount id) is `Failed(0)` — a zero is never a value. `FolderIdentity`/`KeyFor` are the spec-driven half. | `FileStatusTests` |
| `/proc` stat | `Processes/ProcStat.cs`, `Processes/ProcReads.cs` | The one `stat` reader: `ProcStat.Parse/ReadFor` → `Read` / `Gone` (ENOENT) / `Unreadable`, over the `IProcReads` seam (`ProcReads.Real`). `ProcStatLine` carries `StartTicks` (field 22) from the same line; `Parse` refuses a line whose leading pid is not the one asked for. `ProcessTree`'s parent walk and exited-entry rule read through it. | `ProcStatTests`, `TheTreeIsReadByIdentityTests` (unchanged) |
| Liveness | `Processes/Liveness.cs` | `Alive` / `Gone(why)` / `Unknown(reason)`; only a PROVEN `Gone` is evidence that a process left: ENOENT on `/proc/<pid>` (same pid namespace, no `hidepid=invisible`), another start time, or an exited entry. An unreadable start time re-reads the `stat` and is `Unknown("start time unreadable")` unless that proves it gone; off Linux it is `Unknown` unless absence is provable. The start time is read ONCE. `Of(identity, startTicks)` compares EXACT ticks from one read of the line. `CoaiMcp.Runners.Processes.ProcessLiveness` (two-state, for the sweeps; moved down from `CoaiMcp.Server` in E3 S4) is untouched. | `LivenessCheckTests` |
| pidfd layer | `Processes/LinuxPidfd.cs` | `IPidfdCalls`; `LibcPidfdCalls` (ported); `RawSyscallPidfdCalls` (`syscall(434)` / `syscall(424)`, new); `PidfdLayer.Current` → `Wrapper` / `Raw` / `Missing`, resolved once, with a per-flow `Using(...)` test seam (S-K21). The probe must PROVE the road: a descriptor for coai's own pid AND `signal 0` through it answering 0; ENOSYS keeps the plan's sentence, any other errno (a seccomp EPERM on either call) is `Missing` with `RefusalFor(call, errno)` naming it. **This widens DL9** (it refused only ENOSYS, so a filtered `EPERM` kept the road open and every kill then failed after Kimi was launched). | `PidfdLayerTests` |
| By-identity signal | `Processes/TreeSignals.cs` | `Kill(members, calls)`: pin (`pidfd_open`) → check liveness on the pin → `SIGKILL` through the descriptor → close; `Sent` / `Gone` / `Unknown` / `Failed`. Never a signal by number. `Kill(IReadOnlyList<PinnedMember>, calls)` checks EXACT start ticks (`PinnedMember(identity, startTicks)`, `PinnedMember.Of(identity, reads)`) from the same `stat` line as the state — no 1 s slack; the `ProcessIdentity` overload keeps the slack (its start is a clock estimate). | `PidfdLayerTests` |

```mermaid
flowchart LR
  subgraph built["built, wired into nothing"]
    MT[MountTable] --> ML[MountLocality]
    LS[LinuxStatx] --> FS[FileStatus]
    PR[ProcReads / IProcReads] --> PS[ProcStat]
    PS --> LC[LivenessCheck]
    PL[PidfdLayer] --> TS[TreeSignals]
    LC --> TS
  end
  PS --> PT[ProcessTree - uses it]
  LS --> PR
```

**L-N1 (`HeldFileInheritableOnLinuxTests`, `FakeCli hold-file`).** Four Linux-only tests (the fourth, `L_N1a_ProcLocks_NamesTheKindOfFlockTheInheritableHoldTook`, reads the kernel's own `/proc/locks`: it listed `READ` for .NET's take and must list `WRITE` for the native one), one per premise of DL8: (a) a non-inheritable take beside an inheritable hold is Busy; (a) a second inheritable take is Busy;
(b) the hold outlives its opener's `SIGKILL` while a child started after the take lives. **Observed on Linux (CI run 38923199105, job `build · test · family checks`): arm (a, second inheritable take) RED** — `Expected string to be "busy" … because a second take of an inheritable hold succeeded — the lock is shared, not exclusive (S-K4), but "taken"` — so .NET's `None | Inheritable` IS a shared `flock` on Linux, as predicted from `SafeFileHandle.Unix.cs` (v10.0.11: `LOCK_EX` only when `share == FileShare.None` exactly). The other two arms were green. A2 §3.3 therefore ships the native take (`LinuxHeldFile`, below); the record is RESULTS_kimi_confinement.md §30.


### A2 — one owner for the sign-in, for the tree's whole life (2026-10-16, built on the pieces above; `KimiLaunch.HostRefusal` was lifted for WSL2 by E6, 2026-10-17 — see *Kimi on WSL2* at the end of this file)

A2 wires the pieces above into the Kimi lock, the shim's hold, the junction maker and the foreign-Kimi wait. On a Linux or WSL host every path below is reached only by tests until E6 opens the host door of the launch.

```mermaid
flowchart TD
  T[KimiLaunch.TakeAsync] -->|gate: TakeVerified| G[KimiCredentialsLock.TakeAsync<br/>writes KimiLockRecord once]
  G -->|gate held| S1[IKimiSurvivors.BlockedAsync<br/>seam 1 - ReconcilingSurvivors]
  SH[KimiShimHold.Taken] --> W[ForeignKimiWatch.Wait<br/>Clear / Running / Unreadable]
  W -->|Clear| H[HoldTree: sign-in file + home file<br/>inheritable, TakeVerified]
  H -->|both held| S2[IKimiSurvivors.BlockedAsync<br/>seam 2]
  D[KimiHome.Alive] --> S3[IKimiSurvivors.KeepsHome<br/>seam 3]
  K[FolderIdentity.Of -> KeyFor] --> G
  K --> H
  SW[KimiLockRetirement.Sweep<br/>start + every beat, Linux only] -->|takes both files, reads the record| R[unlink the key's files]
  SW --> S4[IKimiSurvivors.BlockedAsync<br/>a standing marker keeps all three files]
  J[Junctions.Refusal] --> HA[HostAdmitted: windows, linux, wsl]
  J --> M[MountLocality over /proc/self/mountinfo<br/>for a Linux or WSL host]
  J --> MK[IJunctionShell.MakeLink<br/>JunctionsNative or JunctionsUnix]
```

| Piece | File (`src_mcp/runners/…`) | What it is |
|---|---|---|
| Identity | `Files/FolderIdentity.cs`, `Kimi/KimiCredentialsLock.cs` | `KeyFor` hashes `FolderIdentity.Of`: Windows the upper-cased final path of the opened handle; Linux `dev_major:dev_minor:ino` from `statx(STATX_TYPE\|STATX_INO)` and only for a DIRECTORY (a symlink in the path is followed). A file, a missing path or a failed call is empty, and an empty identity has no key, so the lock is `Unusable`, never keyed by the spelling. `MarkerPathFor` names A3's `<key>.survivors.json` with the same key. |
| Two-holders guard | `Files/HeldFile.cs` | `TakeVerified`: on Linux the file taken is checked to still BE the file at the path (`fstat` of the descriptor against `statx` of the path); a mismatch means a sweep unlinked it under the taker, so it releases and takes again, at most `MostRetakes` (3), then `Unusable`. Every Kimi lock take (gate, sign-in tree file, home file) goes through it. |
| Native inheritable take | `Files/LinuxHeldFile.cs` | **L-N1 decided it** (RESULTS §30): .NET's `FileShare.None \| Inheritable` is a SHARED `flock` on Linux, so `HeldFile.Take(path, inheritable: true)` on Linux is `open` + `flock(LOCK_EX\|LOCK_NB)` through `LibraryImport("libc")`, behind the unchanged `Hold` union (EWOULDBLOCK is `Busy`). The descriptor is opened WITH `O_CLOEXEC` and made inheritable (`fcntl(F_SETFD, 0)`) only after the stream over it was made — a process started meanwhile by another thread must not keep the `flock` of a take that failed (2026-11-25). Every other take is .NET's. |
| Gate record | `Kimi/KimiLockJson.cs`, `KimiCredentialsLock.TakeAsync` | On the first take (file empty) the gate writes `{identity, folder, writtenUtc}` through the held stream. A failed write never refuses a launch. |
| Retirement | `Kimi/KimiLockRetirement.cs`, `PanelService.SweepKimiLocks`, `ConsultationSweeper` | Linux only. For each `<16 hex>.lock`: take the gate and the tree file without waiting, read the record, and unlink the key's files (and its marker) while both are held when the recorded folder is gone or has another identity now. A key that is held, has no readable record, or has a standing marker is left and said. Never throws. Runs at server start and on every beat. |
| Survivor seam | `Kimi/KimiSurvivors.cs`, `Kimi/KimiSurvivorSeam.cs` | `IKimiSurvivors` (`BlockedAsync(markerPath)` and `KeepsHome(ownedRoot)`, both a sentence or empty) is the A2-A3 seam; `KimiSurvivors.Gate` is `ReconcilingSurvivors.Real` (the fail-closed `MarkerPresence` stand-in is gone). `BlockedAsync` is A3's reconcile: a marker whose every member is confirmed gone is CLEARED (file deleted, empty answer, the launch goes on); otherwise `KimiSurvivorGate.Sentence`. `KeepsHome` is `KimiSurvivorMarker.StandingFor(lock root, home)`: only a marker that NAMES the home keeps it, and asking never reconciles. Asked in `KimiLaunch.TakeAsync` (after the gate), `KimiShimHold.Taken` (after both tree files, hold given back on a block) and `KimiHome.Alive`, and by the retirement sweep. |
| Listing | `Kimi/ProcessListing.cs`, `LinuxProcessListing.cs`, `HostProcessList.cs` | `ProcessListing { Listed \| Unreadable }`; `ProcessEntry` gains `Comm`. Linux: this account's processes only, exited entries and processes that left skipped, name = `exe` basename with ONE trailing ` (deleted)` stripped; an unreadable `stat`, an unreadable same-uid `exe`, an unlistable `/proc` or a listing without the shim's own pid makes the whole listing `Unreadable`. Windows: a failed snapshot or a walk that ended on a real error is `Unreadable`; macOS and 32-bit say "no process listing on this host". **A hidden `exe` (DL10 re-decided 2026-10-17):** a same-account process can hide `/proc/<pid>/exe` (`systemd --user`, `(sd-pam)`), so the name is the `exe` basename, else the `argv[0]` basename from `cmdline` (`IProcReads.Cmdline`; ` (deleted)` is stripped from `exe` only); `comm` is read beside it; only a process whose `exe` AND `cmdline` are both unreadable makes the listing `Unreadable`, naming the pid. A process that left mid-read is skipped. |
| Foreign Kimi | `Kimi/ForeignKimi.cs`, `KimiShimHold.cs` | `Wait` returns `ForeignKimiAnswer { Clear \| Running \| Unreadable }`; `Unreadable` ends the wait at once and the shim's hold is `Busy` with `UnreadableSentence`. A Kimi is `kimi` by its exe name, or by `comm` `kimi` (the TUI). |
| Junction shell | `Files/JunctionShell.cs`, `JunctionsNative.cs`, `JunctionsUnix.cs`, `Junctions.cs` | `SetReparsePoint` became `MakeLink(link, target)` at a path that does not exist (Windows: the shell makes the empty folder itself; Unix: `Directory.CreateSymbolicLink`, atomic). `HostAdmitted` admits Windows, Linux and WSL; macOS and Other keep the D18 sentence. After `Resolved`, a Linux or WSL host asks `MountLocality` about the real path's filesystem. The mount rule is asked of the HOST the launch is for (not the OS running the code), so a test that plays a Windows host never reads a Unix table. |

Retirement, `TakeVerified` and the native take are Linux behaviours; the same code is inert (or .NET's own) on Windows, where the key is path-stable and an open `FileShare.None` file cannot be unlinked.

## The verified teardown, and what a survivor does to the next launch — A3 of E5 (2026-10-16, `research/PLAN_kimi_and_vibe_on_linux.md` DL9, S-K6, S-K14–S-K16, S-K18, S-K21, S-K22)

The Linux end of a Kimi tree, and the marker that makes a survivor change the next launch's ELIGIBILITY. **Built and tested; the three call sites that consult the marker (`KimiLaunch.TakeAsync`,
`KimiShimHold.Taken`, `KimiHome.Alive`) are wired in the integration step with A2's work — until then a Kimi tree is still ended by today's `UnsupervisedTree`, and `KimiLaunch.HostRefusal` still refuses Linux (E6). Historical: the integration step wired all of it and E6 lifted the refusal for WSL2 — see *Kimi on WSL2* below.**

| Piece | File (`src_mcp/…`) | What it is |
|---|---|---|
| Subreaper | `runners/Processes/LinuxSubreaper.cs` | `prctl(PR_SET_CHILD_SUBREAPER, 1)`, `"libc"` source-generated: `Became` / `Failed(errno)` / `NotLinux`. The FIRST statement of `AskAcpMode.RunAsync` (the overload the product calls, `Program` passes `LinuxSubreaper.Become`); `Failed` → exit 65 with the written sentence, nothing started. An in-process test calls the overload without a reaper — a test host must never become a subreaper. |
| Supervisor seam | `runners/Processes/ITreeSupervisor.cs` | `ITreeSupervisor { Started(identity); EndAsync(process) → TreeEnd(Survivors) }`; `UnsupervisedTree` = today's `ProcessLauncher.EndTreeFirstAsync`, byte for byte (Windows; a profile without a home). Threaded `AcpHolding.Held(Hold, Supervisor)` → `AcpClient` → `AcpTransport`; `AcpOutcome.Survivors` → the shim report's `"survivors"`. `Held` keeps a one-argument constructor, so A2's `KimiShimHold` compiles unchanged and is unsupervised until it passes the Kimi one. |
| The teardown | `runners/Processes/SupervisedTeardown.cs` | Order is the contract: list `Descendants(shim)` while the agent lives, exited entries dropped → `onListed` (the marker is written BEFORE any signal) → `SIGKILL` through a pidfd per member (`TreeSignals`, by identity) → every 100 ms re-list, reap, re-signal, up to `ProcessTree.ConfirmationBound` → stdin closed, the agent's exit awaited with no token → `TreeEnd(aliveAtTheBound)`. The kill set is EVERY live descendant, the agent and the children `Process.Start` made (`startedByUs`) included — `startedByUs` only decides whose STATUS the drain may not take (a zombie among them is left for .NET to reap), so a managed child that exited by itself keeps its own exit code and one alive at the first listing ends with 137 (pinned both ways by `SupervisedTeardownLinuxTests`, 2026-10-19). |
| Reaping | `runners/Processes/ProcessReaping.cs`, `ReapSelection` | `waitid(P_PID, pid, …, WEXITED \| WNOHANG)` per pid — never `waitpid(-1)`; only LISTED descendants in state `Z` that this process did not start (`startedByUs`: .NET reaps those itself, a status taken from under it can end in the runtime's FailFast). A zombie is never a survivor (`ProcessTree.IsAlive` drops it — the one rule). |
| Signals into the token | `runners/Processes/StopSignals.cs` | `StopSignals.Into(cts)`: `SIGTERM` + `SIGINT` → cancel (S-K16). In the runners rather than `src/Server/` so the fake CLI's shim uses the very registration; the two older copies (`RefusingServeAsync`, `ConsultantCheckMode`) are NOT replaced — plan Q7, asked. |
| Marker | `runners/Kimi/KimiSurvivorMarker.cs` | `<lock root>/<key>.survivors.json`, `AtomicFile`, `KimiSurvivorMarkerDto(ReaderMarkerDto Marker, OwnedRoot, SignInFolder)` — the moved `ReaderMarkerDto` reused. `Read` → `Absent` / `Read` / `Unreadable`; `StandingFor(root, ownedRoot)` for the home disposal; source-generated JSON, camelCase. |
| Kimi supervisor | `runners/Kimi/KimiTreeSupervisor.cs` | The phases: `Begin` writes `spawning` (a failed write → `Refused`, the shim answers 65 and starts nothing); `Started` → `running [agent]` (what a SIGKILLed shim leaves); `onListed` → `running [members]`; no survivors → delete; survivors → kept, now naming the late-born ones too, and the Busy sentence on stderr. A failed write during the teardown never skips the kill. |
| Gate | `runners/Kimi/KimiSurvivorGate.cs`, `KimiPresence.cs` | `ReconcileAsync(markerPath, IProcessList)` → `None` / `Cleared` / `Blocked(marker, path, code, detail)`: `ReaderReconcile` over the marker with this host's seams (a pidfd, by identity, on Linux), the tri-state on every member afterwards. A `spawning` marker is cleared only over a READABLE listing with no `kimi` in it (a recorded deviation: the vendor-slot precedent blocks a nameless marker for ever). `Sentence(blocked)`: the three Busy sentences, the marker's full path, the pids and "safe to delete once …" FIRST, the card's button as an addition. `KimiPresence.Of(IProcessList)` is the ONE place that reads the listing's shape — an EMPTY list is "cannot tell", never "nobody". |
| `ReaderReconcile` | `runners/Processes/ReaderMarker.cs` (MOVED from `src_server/src/Slots/`) | `BlockedReasons`, `ReaderPhases`, `ReaderMarkerDto`, `Reconciled`, `ReaderReconcile` — namespace `CoaiMcp.Runners.Processes`. A fifth parameter `Func<ProcessIdentity, Liveness>`; after an empty confirmation every member is asked `Alive` / `Gone` / `Unknown`, and one `Unknown` keeps the marker (`reader-member-unverifiable`, the errno in `Blocked.Detail`, which the server ignores). `ProcessTracking.StartedAt` keeps its two-state answer. |
| The button's mode | `src/Acp/KimiClearMarkerMode.cs` | `--kimi-clear-marker <path>`: deletes ONE `^[0-9a-f]{16}\.survivors\.json$` file directly under the Kimi lock root, only when every member is `Gone`; never signals. **0** cleared or absent · **65** no path / not a marker under the root · **75** a member alive (beats unknown) · **74** a member or the file cannot be checked. One JSON object on stdout. Listed in `.agents/PROJECT.md`. |
| Kernel refusal | `runners/Acp/KimiAcpProfile.cs` | `AgentRefusal` also asks `PidfdLayer.Refusal()` (S-K21): a kernel with no pidfd refuses before anything is held or started. `PidfdLayer.Calls` answers `ENOSYS` to everything on such a kernel — never a kill by number. |

```mermaid
sequenceDiagram
  participant Shim as shim (subreaper)
  participant TD as SupervisedTeardown
  participant M as survivor marker
  participant K as kernel (pidfd)
  Shim->>M: spawning (before the agent starts)
  Shim->>M: running [agent] (right after Process.Start)
  Note over Shim: turn ends — answer, deadline, SIGTERM, premature EOF
  Shim->>TD: EndAsync
  TD->>TD: list Descendants(shim) while the agent lives
  TD->>M: running [members] (BEFORE any signal)
  TD->>K: pidfd_open, check identity, SIGKILL through the fd
  loop every 100 ms up to ConfirmationBound
    TD->>TD: re-list, reap Z (not startedByUs), re-signal what is alive
  end
  alt nobody alive
    TD->>M: delete
  else survivors
    TD->>M: keep, naming them; Busy sentence on stderr
  end
  Note over Shim,M: next launch: KimiSurvivorGate.ReconcileAsync (gate, shim hold, home disposal)
```

**The calls the integration step makes (the callee is built here):** `KimiLaunch.TakeAsync` — after the gate file is held — `await KimiSurvivorGate.ReconcileAsync(KimiCredentialsLock.MarkerPathFor(target), HostProcessList.Current)`;
`Blocked` → `Given(attempt, KimiSurvivorGate.Sentence(blocked))`. `KimiShimHold.Taken` — after BOTH tree files are held → the same reconcile (`GetAwaiter().GetResult()`, nothing may yield); `Blocked` → dispose the hold →
`AcpHolding.Busy(Sentence(blocked))`; else `KimiTreeSupervisor.Begin(markerPath, places.OwnedRoot, target)` → `Ready(s)` → `new AcpHolding.Held(hold, s)` on Linux (`UnsupervisedTree.Instance` elsewhere), `Refused(sentence)` → dispose the hold →
`AcpHolding.Unusable(sentence)`. `KimiHome.Alive(root)` — `KimiSurvivorMarker.StandingFor(KimiCredentialsLock.Root, root)` non-empty → the home is kept. `KimiLaunch.Prepare`'s `FirstOf` — `PidfdLayer.Refusal()` after `HostRefusal`.

**The integration, built (E5, 2026-10-17).** A2's seam and A3's teardown are joined at one class, `ReconcilingSurvivors` (`Kimi/KimiSurvivorSeam.cs`), and one shim method, `KimiShimHold.WithNoSurvivors`. The order once both tree files are held is fixed and never yields: reconcile the previous turn's marker (`GetAwaiter().GetResult()`) → on Linux `KimiTreeSupervisor.Begin` writes this turn's own `spawning` marker → `Held(hold, supervisor)`; a standing marker gives the hold back as `Busy` (exit 69), a marker that cannot be written gives it back as `Unusable` (exit 65). Off Linux the hold is `Held(hold)` with `UnsupervisedTree`, byte for byte as before (`Taken(…, supervised)` is the seam the tests use; the product passes `OperatingSystem.IsLinux()`). `KimiPresence.Of` reads `ProcessListing` (`Listed` with entries, else cannot-tell: `Unreadable` and an EMPTY `Listed` are both fail-closed) and uses `ForeignKimiWatch.IsKimi`, the one rule shared with the foreign-Kimi wait. `KimiLaunch.Prepare` refuses a kernel without a proven pidfd road (`PidfdLayer.Refusal`) right after `HostRefusal`. The teardown signals each member through `TreeSignals.Kill(PinnedMember…)` with the exact start ticks of its own `/proc` line (`SupervisedTeardown.Ended`); a marker's members carry no ticks, so a RECONCILE still pins by the identity's start time within the slack. **The marker's owner is asked first (E5 security judge, 2026-10-17):** `KimiSurvivorGate.ReconcileAsync` (named and nameless markers) and `--kimi-clear-marker` ask the shim that WROTE the marker (`OwnerPid` + start time) before anything it names is touched. Alive → Blocked with `reader-owner-alive` and a wait sentence ("a Kimi turn is still running under coai shim pid N — it ends when its agent does; the turn is given up"; exit 75 in the button) — nothing is signalled; not checkable → `reader-member-unverifiable` (74); gone → the orphan fail-safe (today's reconcile). So the reconcile that `KimiLaunch.TakeAsync` runs under the gate alone can no longer end another live turn's agent. **Also:** the exact-ticks pin (`LivenessCheck.Linux(identity, ticks, reads, startedAt)`) requires the listing's start time to agree as well, so a pid reused between the listing and the pin is not signalled; a marker path that is empty (the folder could not be keyed after the gate was taken) is refused with the key sentence in the launch and the shim and read as unreadable by `KimiSurvivorMarker.Read`, never thrown at; `HeldFile.Take(inheritable: true)` on a host that is neither Windows nor Linux is `Hold.Unusable(PlatformNotSupportedException)`, never .NET's shared flock; `LinuxHeldFile` closes its descriptor when the stream over it cannot be made. **Three fail-open gaps closed (the epic-5 risk consultant, 2026-10-17):** (1) the Linux listing judges a process by the uids of its own `/proc/<pid>/status` (`ProcStatus.RunsAs`: real OR effective uid ours), never by the owner of its `/proc/<pid>` directory — a non-dumpable same-account process has a root-owned directory, so the old test skipped exactly the processes whose `exe` is hidden; another account's process is skipped, a `status` that cannot be read (or has no `Uid:` line) is an `Unreadable` listing, a process that left is skipped. (2) A start time is never invented: `KimiTreeSupervisor.Begin` REFUSES the turn when the shim's own start time cannot be read (an invented `UtcNow` disagrees with every later read, so a live owner would read as Gone and the next launch would end an active turn's agent); an agent whose start time cannot be read is told to the supervisor as a bare pid (`ITreeSupervisor.StartedUnidentified`: the drain never reaps it, the marker stays `spawning`, which blocks while a kimi runs) and is not a listed member (its exit is awaited, unbounded). (3) The confirmation is `TeardownRounds`, three-state: only `Gone` drops a member, a member that was listed and cannot be read this round (the listing omits what it cannot identify) is kept — `Unknown` at the bound is a survivor, so the marker stays and blocks. **The code gate's findings (E5, 2026-10-17):** ONE predicate for the host family (`HostKinds.HasKimiLockFamily`: Windows, Linux, WSL — `Junctions.HostAdmitted` and `HeldFile.InheritableSupported` both ask it) and ONE supervision decision (`KimiTreeSupervisor.IsSupervisedHost`, `[SupportedOSPlatformGuard("linux")]`, asked by the shim's hold and by the teardown); `IJunctionShell.MakeLink` creates the link's parent (the interface says so; both shells are tested); `LinuxHeldFile` names its constants after libc (`O_RDWR`, `O_CREAT`, `O_NOCTTY`, `S_IRUSR | S_IWUSR`, `LOCK_EX | LOCK_NB`, `EWOULDBLOCK`…). A marker and a gate record are read through `BoundedFile`: a link is never followed (`lstat` before the open and, on Linux, the opened descriptor compared with the un-followed path after it — .NET has no `O_NOFOLLOW` and its value differs by architecture), more than 64 KiB is refused rather than truncated, and a failure is said by its type and code, never by a message that carries a resolved path â and, since E6 gate fix 12 (2026-10-19), by the path the CALLER gave: `BoundedRead.Refused(Failure, Path)`, whose `Why` reads `{path}: {type} (code 0xâ¦)`; a caller that already names the file in its own sentence (the survivor gate, `--kimi-clear-marker`) uses `Failure`, so no sentence names the path twice. **`StandingFor` is fail-closed:** it answers `StandingMarkers { Found | Unverifiable }`, and an unreadable candidate marker (or an unlistable lock root) makes `KimiHome.Alive` KEEP the home — this replaces an earlier remark that skipping it was the safe direction, which the gate's refusal of the sign-in does not make true for a home cleanup; a marker that does name the home keeps it whatever else is unreadable. The foreign-Kimi wait says ONE line on the shim's stderr when it is about to wait (the pid and the bound), and the Linux listing stops at the first process it cannot judge. **Left for the owner / a follow-up:** a sign-in or lock folder on a network filesystem (finding 3) and `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` (finding 9).

**What this does not prove.** A fake agent starts the processes a test names; the real `kimi`'s sub-agents, its background shell and its MCP servers (`research/RESULTS_kimi_confinement.md` §29.8) are other processes in other places of the tree, and a `Grep`'s `rg` in its own
session is only the one shape measured (L-K4). Nothing here ends a process by name, and `SIGKILL` is the only signal: a survivor means a process the kernel would not let this uid kill (an `EPERM`, a different uid), which is why it blocks the sign-in.

## The Kimi reviewer — `KimiRuntime` (2026-10-15, E4.4 of `todo/PLAN_vibe_and_kimi_runtimes_E4.md`)

Kimi Code (`kimi`, on the person's own Kimi Code plan, signed in as itself) as a machine-only reviewer runtime, `kimi`. The adapter BUILDS the shim's request,
READS the shim's report and CLASSIFIES from it; whether a launch may start at all is the launch control's (`KimiLaunch`, E4.2), unchanged.

```mermaid
flowchart LR
  B[KimiRuntime.Build<br/>places resolved ONCE in the parent] --> R["coai-mcp --ask-acp --profile kimi<br/>--home root --persons-bin --locks --executable abs --deadline-seconds<br/>prompt on stdin · BUILT environment"]
  X[ReviewerExecutor] -->|before EVERY launch| T[KimiRuntime.TakeTurnAsync → KimiLaunch.TakeAsync]
  T -->|Holding: warning, cliVersion| X
  X --> R
  R -->|exit + one JSON report| C{KimiRuntime reads}
  C -->|end = answered| A[ReadAnswer / ReadUsage<br/>usage.tokensIn / tokensOut]
  C -->|exit 75 AND failure is a Spent row: balance_spent or kimi_quota_spent| L[RateLimited — hopeless, usage kept]
  C -->|anything else| N[NonZeroExit + WhyItFailed<br/>failure: reason + the cure]
  S[BoundedScheduler] -->|LaunchesOneAtATime: cap 1| X
  D[RoundScratch.Dispose] -->|KimiHome.DisposeAllUnder, junction first| G[GitScratch]
```

- **The request.** `Build` resolves `KimiPlaces` ONCE (`KimiSeams.PlacesFor`: the real profile, the real environment, `File.Exists`; a test hands in a fake
  person's) and returns a `ProcessRequest` for THIS binary (`LocalRuntime.SelfInvocation`, the framework-dependent host's dll first): `--ask-acp --profile kimi
  --model <id> --cwd <the round's snapshot> --home <owned ROOT> --persons-bin <bin> --locks <KimiCredentialsLock.Root> --deadline-seconds <n> --executable <absolute
  kimi>`, the prompt on stdin and never on the argv, then `KimiEnvironment.Built` — the shim itself is started in the built environment (D19: "on both hops"),
  because inside it `USERPROFILE` is the owned `os/` and the four places above are the only way it can find the person's. The owned root is
  `<OwnedScratch>/kh-<10 hex of sha256(provider/role)>` (`KimiHome.HomeFor`): one home per reviewer of the round, so a retry or a repair starts on the home its
  first launch left. A row's configured `ExecutablePath` is the KIMI the shim starts (`--executable`), never the shim; the model is the row's or
  `KimiModels.Default`; no effort and no tier are sent (neither is measured, `shared/feature-availability.json`). `ForLaunch` rewrites `--deadline-seconds`
  from the timeout THIS launch has (a retry's and a repair's are shorter), so the shim's report arrives before the executor's kill.
- **The launch control** is `TakeTurnAsync` → `KimiLaunch.TakeAsync(host, request, places, launcher, ct)`, the places rebuilt from the argv's `--home`
  and `--executable` (the executor holds only the invocation). It is the same control for the first launch, a retry, a repair; a refusal is `NotStarted`
  with the sentence and nothing starts, a held turn (the home's in-process turn and the sign-in's gate) is given back after the answer, usage and reason were read.
  The version warning reaches `ReviewerOutcome.Warning` and the card (`VersionWarning` is `KimiLaunch.VersionWarning`: one sentence, two places).
  Every refusal states its cause (`LaunchTurn.Refused(reason, RefusalCause)`, required since #823): `LaunchControl` for all of Kimi's own, `CliMissing` when the OS cannot start `kimi` at the version
  ask — cli-not-found with `InstallCure("kimi", host)`: Moonshot's script on Linux, WSL and macOS, the PowerShell line (with Git, ripgrep and fd) on Windows.
- **The probe.** `ProbeVersionAsync` asks `kimi --version` in `KimiEnvironment.Built` on a THROWAWAY owned folder (`coai-answers-*` in temp, `home/` and `os/`
  made, NO junction and NO config — `kimi --version` writes nothing and needs no sign-in, RESULTS §18), deleted in a `finally`: `providers` never starts Kimi
  in the inherited environment and never touches the person's home. `DefaultExecutable` is the `kimi` CLI (`KimiPlaces.Resolve`'s rule), not the shim.
- **The report is Kimi's own reader** (`KimiReport.Parse`): `end`, `failure`, `reason`, `answer` and `usage.tokensIn/tokensOut` (nested — `ApiRuntime.ReadUsage`
  reads the root, so it is not reused). `ReadAnswer` is the report's answer when `end` is `answered`, else null; `ReadUsage` is the session's totals, `Usage.Unknown`
  when `usage.notCaptured` or the stdout is no report, and `Usage.None` for an `end` that never reached the model (`not_started`, `model_not_offered`) — a fact, not
  an unknown; never a cost (D9). `WhyItFailed` is the shim's word and reason, led by the cure when the word is one `VendorDiagnosis` knows
  (`not_signed_in`, `subscription_model`, `balance_spent`, `kimi_quota_spent`, and the end word `model_not_offered`). For a quota the lead cure is `KimiQuotaWords.Said(text)`, produced by `VendorDiagnosis.CureOn` for the `kimi_quota_spent:` marker (K1 of the code gate, so EVERY reader of the diagnosis — this road, the round summary, the ledger, the log — leads with the clause):
  the fixed sentence with Kimi's own reset clause QUOTED between its opening and its closing — "the Kimi plan quota is used up — "Your quota will reset at 14:00 UTC."; signing in
  again will not help (the shim said: kimi_quota_spent: …)", or "the vendor named no reset" when it said none. The clause runs from the earliest of `KimiQuotaWords.ResetOpenings` (`Your quota will reset`, `Your quota will be refreshed` — the monthly form, "Your quota will be refreshed in the next cycle.", D10: ONE list, `ClauseOf` takes the earliest) to the first period
  followed by any whitespace — a space, a newline, a tab (a decimal point does not end it), through `Redaction.SafeText`, capped at 160; it is never parsed into a time. This lead cure is what `WhyItFailed` returns
  (the executor's `saidElsewhere`, read only when stderr is silent). The `RateLimited` road below does NOT lead with a cure of its own: its reason is the vendor's words, and `Because` puts this same cure (clause included) in front.
- **Classification is by the report's FIELDS, never by text** (the risk consultation `ba5f661a`). `IReviewerRuntime.RateLimited(invocation, result)` — a new
  default member whose body is exactly today's (`RateLimitVerdict.ByText`: `RateLimit.Hit` over the text, no usage) — is asked by `ReviewerExecutor.Classified` before
  the exit is judged. Kimi's override is limited ONLY for exit **75** AND a `failure` named by a Spent row of the table (`KimiAcpProfile.SpentNames`: `balance_spent` (D14) or
  `kimi_quota_spent`); the reason is the shim's OWN words, `<name>: <reason>`, with NO cure in front (`SpentReason`, S7, 2026-10-20: the summary, the ledger and the log put the table's cure in front of the vendor's line themselves in `Because`, and a reason that already led with it said the cure twice on every line) — `RateLimit.Hopeless` stops the ladder because the vendor's words ride in it
  (`RateLimit.Spent` holds `insufficient balance`, `reached your 5-hour usage limit` and `reached your monthly usage limit` (D9), each with its observed sample), and whenever the report carries a MATCHED LINE (the sentence reached the shim on stderr only) it is quoted FIRST, as `(Kimi said: …)`, BEFORE the reason is asked whether it is hopeless (feature gate F2, 2026-10-22: a reason such as `Internal error: daily worker failed` holds the hopeless word `daily`, and the old order returned it bare and dropped the monthly sentence the shim had matched; the non-spent path `KimiRuntime.Said` already quoted the line unconditionally, so it never had the defect) —
  the shim's report carries it as `failureLine` (`AcpDiagnosis.Line`: the one stderr line that held the row's phrase — found with one `IndexOf` and isolated at the nearest `\r` or `\n` so CR-only and CRLF lines never join or leak a control character; the ORDER is the contract (feature gate F1 and the risk consult 722eeb66, 2026-10-22): **redact the WHOLE captured stderr (`Redaction.SafeSource`: layout kept, nothing cut), THEN find the phrase in the redacted text, isolate its line, trim, and cut a window of at most 400 characters (`LineCap`) that starts `WindowLeadIn` (60) characters before the phrase** — a window cut first can start exactly at a credential's value and take its label (`Authorization: Bearer `) away, so the bare token survives; and a line isolated first is cut from its block: a PEM private-key block spans lines, the one redaction shape that does, and its body line quoted beside the phrase had no `BEGIN` above it (a label on the PREVIOUS line of a value on the next one is NOT masked even by a whole-text pass, because `SafeSource`'s labelled rule stops at each line's end by design; that is the redactor's contract, shared with the extension, and unchanged here). LAST, the window is made one line of a notice by `Redaction.SafeText(window, LineCap)` (CodeRabbit on PR #917): `SafeSource` keeps a tab, the layout of a source, and the quoted line holds no control character at all — a second pass over at most `LineCap` characters of already-redacted text, which can only take more out. One whole-text redaction pass over at most 64 Ki characters, on a failure path. A redaction that fails closed (`Redaction.WhenRedactionTimesOut`: a 2 s per-pattern and about 4 s whole-call ceiling) answers the marker `[redacted]` for the whole text, which holds no phrase: the line is empty and nothing of the raw text is quoted. The window keeps surrogate pairs whole (`WholeStart`/`WholeEnd`). **What bounds the text:** the agent's stderr capture, `AcpTransport.StdErrChars` = 64 Ki characters (`AcpTransport.cs:45`; a `BoundedText` at `:52`, appended at `:255`), which keeps the HEAD and drops the rest — so a CUT capture ends in a line the boundary broke, possibly inside a credential shorter than the redactor's minimum (`Bearer ` + 5 characters; the rule wants 8), and its DISPLAY (`BoundedText.ToString()`, never `Kept`) then adds a sentence (`\n[coai: output truncated at N characters; M more were dropped]\n`, or `… — the stream was still open when the drain grace ran out]\n` when the pipe was held open). **Truncation is STATE carried from the capture, never parsed out of its rendered text** (code gate cf1948aa): `BoundedText.Kept` is the text without the sentence and `BoundedText.Truncated` its own flag (dropped output, or the pipe held open); `AcpTransport.StdErr` / `StdErrTruncated` carry both, `AcpClient` copies them to `AcpOutcome.StdErr` (the kept head, no sentence of ours in it) and `AcpOutcome.StdErrTruncated`, and `AskAcpMode.Diagnose` hands both to `AcpDiagnosis.Of(reason, stderr, known, stderrTruncated)`. The sentence exists for display (`BoundedText.ToString()`) only: a vendor line that merely begins `[coai: output truncated` is vendor text and names its row. The ROW is read from the whole kept head (the phrase is intact whenever it matches, and the sentence is not in the text at all) and only the QUOTE from complete lines: `CompleteLines(stderr, truncated)` is everything up to the last line break when the capture was cut and all of it otherwise, so the last (incomplete) line of a cut capture is never quoted. A phrase only on that line still names its row, the line is empty, and the reason falls back to the table's phrases, which are hopeless (an unclassified spent quota would be retried by the 429 ladder). A truncated capture with no line break at all quotes nothing: a single unbroken truncated line is never quoted, by design. A text without the phrase never reaches the redactor (`RedactionNeverTouchesAnyPhraseOfTheTable`: redaction neither creates nor destroys a table phrase). An untruncated stderr keeps its last line, newline or not. Absent when the reason itself matched; `KimiReport.FailureLine`, absent = empty for an older shim) —
  and whatever was quoted, the reason must STOP THE LADDER: the scheduler climbs while its `Hopeless` is false (the loop at `BoundedScheduler.cs:624`; `Hopeless` at `:673-675` is `RateLimit.Hopeless(limited.Reason)` or a stated reset that outlasts the budget), so a quoted line the redactor reduced to its marker, or one that holds no spent word, gets the table's phrases appended (risk consult R3) — the reason with no line at all, whose words are not already hopeless, falls back to the same phrases for the name (`KimiAcpProfile.SpentPhrasesOf`, every window of the name joined by " or ") — and carries the report's usage; no ladder step is taken for a quota, whatever its clause says; `ReviewerOutcome.RateLimited` gained `Usage` for it (default `None`). Everything else —
  exit 77 with a trace that names `src/quota.cs` and a tool titled `check rate limit` included — is an ordinary `NonZeroExit`, one launch. Exit **69** is also "another
  Kimi holds the sign-in past the deadline" (report `not_started`, the sentence on stderr and in `reason`); exit **65** also covers `model_not_offered` and an
  unusable hold. The exit and end words are shared with the shim (`AcpWords.SpentExit`, `AnsweredWord`, `NotStartedWord`, `ModelNotOfferedWord`), declared in a profile-neutral unit both read, as
  `ApiRuntime.EndedBeforeAnAnswerExit` is (they sat in `KimiReport` until E4.5 moved them — see *The shim's words* below).
- **One Kimi launch at a time, in one lane.** `IReviewerRuntime.LaunchesOneAtATime` (default false; Kimi true — D19, until M-K14) makes
  `BoundedScheduler.CapFor(work, perProviderCap)` give the limiter a cap of ONE, and `LaneOf(work)` key that limiter by the ADAPTER's kind, not by the provider id: what it protects is the
  machine's one rotating sign-in, so two Kimi rows with different ids (or a settings reload that builds a new adapter) share the lane (E4.4 review M1). Every other vendor keeps its
  limiter per provider id. The limiter is created once per lane for the scheduler's life, so the first run's cap sticks. The cross-process half is the sign-in's gate (E4.2).
- **The round's scratch** (`RoundScratch`, `src/Server/Rounds/`): `Dispose` calls `KimiHome.DisposeAllUnder(Directory, …)` — every `kh-*` home has its `credentials` junction
  removed by its own name, the person's folder verified, under no live tree — BEFORE the shared deleter, which then meets no link. A `Stopped` home is noted and the
  scratch is KEPT whole (the D20 sweep's rule): deleting "the rest" would unlink the junction under a `kimi` that is still running (an orphan of a crashed server, which
  holds the per-home file) and its next refresh would sign the person out (E4.2 decision 11). The six-hour scratch sweep (`PanelService.PruneOldScratchDirs`) finishes it once the tree has ended: it calls `KimiHome.DisposeAllUnder` on each due `coai-answers-*` folder BEFORE the deleter, asks the same per-home hold, and on any `Stopped` skips the folder for that beat (warned) — a folder's last-write time cannot say a `kimi` is still running, because writes deep inside a home never move it (E4.4 review B1).
- **Registered** in `ReviewerRuntimeSelector.Default`, `RuntimeNames` and `Named("kimi", vendorId)`, and in `MachineOnlyRuntimes` (D12: the Team server derives its accepted set as
  `RuntimeNames` minus that one, so it refuses a `kimi` row by name). `shared/feature-availability.json` names it: effort and thinking `unmeasured` (the k3 models announce
  `low`/`high`/`max`, M-K7; nothing showed one taking effect), fast mode `none`; at S4 NOT a consultant and NOT in `runtime-capabilities.json` (a runtime may not enter it without its
  own `ConfinementPlanner` arm) — S5 made it both: a consultant since E5.4, and a question-consultant runtime with its own planner arm since E5.6 (below). The extension's `RUNTIMES` and the two manifest enums name it too (the seed's `runtimes` must equal them); its preset, models, colour, terminal, install and update are E4.5's and are
  described in [module_extension.md](module_extension.md).
- **The vendor's words after the cure (story 2, 2026-10-20; D4).** `Diagnosis` carries the table's `Marker` that matched (empty for the unreachable-engine cure). `ReviewerSummaryFactory.Because` writes a diagnosed failure as `{cure} — the vendor said: {line}`: the FIRST stderr line that holds the marker, our `[coai-mcp] ` tag removed, redacted through `VendorReason.Written` FIRST and cut SECOND with a plain cut (not `Quote`, which never cuts a tagged line) — 160 characters in the summary `Describe`, `VendorReason.SafetyCap` (4,000) in `DescribeWhole`, which is what the ledger and the log write. The cure is always whole. Moonshot account ids (`org-…`, `ak-…`: 8–128 letters and digits with at least one digit) are taken out by the redactor's `moonshot-id` pattern. Tests: `TheVendorsWordsSurviveTheCureTests`.
- **The cure once, the id never (story 3 follow-ups, 2026-10-20).** Two rules hold on EVERY road a vendor's line takes into the summary, the ledger and the log. (1) The cure is said once: the shim's note is `<name>: <reason> — <cure>` (`AcpDiagnosis.Note`, the one place that shape is written), and `Because` puts the table's own cure in front, so it quotes the note WITHOUT the shim's tail (`AcpDiagnosis.WithoutCure` over `KimiAcpProfile.Failures`; the vendor's reason stays whole). (2) Redact BEFORE any cut: `Quote` — the road of every undiagnosed line (the shim's tagged `provider_error`, a plain stderr line) — now runs `VendorReason.Written` first and `Cut` second, and a line we wrote (tagged) is redacted whole; before this a tagged line reached the summary whole and unredacted, and a cut line could show the head of an id (`org-0a1b`) that no pattern matches. Tests: `TheCureIsSaidOnceAndTheIdIsHiddenOnEveryRoadTests`. Not covered: the reasons of `NotStarted`, `StoodDown` and `Unparseable` outcomes, which are adapter-composed and not cut.
- **Code gate and judge fixes (2026-10-20; K1–K7 of the plan's "Code gate and judge" record).** K1: the reset clause reaches the summary — `VendorDiagnosis.CureOn` returns `KimiQuotaWords.Said(text)` for the quota marker, so the cure (never cut) carries the whole clause and the 160-character cut of the vendor's line no longer decides it; `KimiRuntime.Cured` is gone. K2: the reviewers layer strips the shim's cure through the profile CATALOG (`AcpProfiles.WithoutCure`) and never names `KimiAcpProfile`; a second profile needs a row in the catalog and nothing in `BoundedScheduler`. K3: a shim-tagged note whose row has NO cure (`provider_error`) is the vendor's text — `AcpDiagnosis.CurelessReason` takes our tag and the failure-name prefix off, and it is redacted and cut at 160 in the summary like any vendor's line (the ledger and the log keep 4,000); our own tagged sentences (the cures) stay whole. K4: `AcpDiagnosis.Of(reason, stderr, known)` matches the agent's REASON first and its stderr only when the reason names no row (`AskAcpMode.Diagnose`). K5: a JSON-RPC error's `data` member is kept in the reason (`AcpMessages.ErrorText`: `message (data: …)`, a string as it is, other JSON compact, redacted, capped at 2,000), so a bare `Authentication required` that carries the 429 in `data` is a quota, not S9. K6: the `moonshot-id` shape also refuses a consultant context (`SecretCheck`, class `moonshot-id`) — pinned by a test. K7: a comment path. Tests: `ASpentKimiQuotaReadsAsAQuotaTests`, `TheCureIsSaidOnceAndTheIdIsHiddenOnEveryRoadTests`, `AskAcpModeTests`, `SecretCheckTests`, `KimiQuotaIsNotASignInTests`.
- **One round proves it (story 3, 2026-10-20; S7, S5 inside it).** `ASpentKimiQuotaReadsAsAQuotaTests` drives ONE round with a Kimi reviewer whose agent answers `session/prompt` with a JSON-RPC error
  carrying the 5-hour quota sentence behind the sign-in prefix, through the REAL shim (`AskAcpMode` with `KimiAcpProfile.KnownFailures`), `KimiRuntime`, `ReviewerExecutor`, `BoundedScheduler`, `UsageLedger.Record`
  and `RoundAudit.Moved`; nothing the product writes is typed by hand. The summary line, the ledger line and the log line each say `the Kimi plan quota is used up` exactly once, carry `Your quota will reset`, and say neither
  `kimi login` nor `exit 77`; the outcome is `RateLimited`, hopeless, one attempt, one shim launch; an `org-…`/`ak-…` id in the agent's sentence reaches none of the three lines. The summary's copy of the clause is the vendor's
  line cut at 160 characters, so it survives only while the vendor's sentence is short; the ledger and the log hold it whole (4,000). **The plan's capture step** (the real ACP sentence is NOT yet measured — the envelope of the fixture
  is constructed) is written in `todo/PLAN_a_spent_kimi_quota_is_not_a_lost_sign_in.md` §5 and `RESULTS_kimi_confinement.md` §31: it is a procedure, not a run, and it is checked against the `moonshot-id` pattern before any fixture is replaced.
- **The evidence tails (feature gate round 2, 2026-10-22, T1–T3 of `todo/PLAN_a_spent_kimi_quota_is_not_a_lost_sign_in.md`; code gate G-A…G-C).** T1: `AskAcpMode.DiagnosedNote` hands `diagnosis.Note` the reason AND the matched line — `AcpDiagnosis.Said(reason)` is `<reason>; the agent's stderr: <line>` when `Line` is non-empty, the reason alone when the reason itself held the phrase. The line is passed through `Redaction.SafeText(Line, LineCap)` once more inside `Said` (idempotent, bounded: the record is public, and a caller can construct one whose line never saw `LineWith`). The cure is still LAST in `Note`, so `WithoutCure` and `CurelessReason` read the note back; the note — which `BoundedScheduler.Because` prefers over the adapter's recovered text — now carries the provider's sentence for a `provider_error` (`Internal error` + stderr `Authentication required: 503 Service Unavailable`) and for a `not_signed_in` found only on stderr, on the round summary, the ledger and the log. `KimiRuntime` reads the REPORT (`Said`, `SpentReason`), never the note, so a line is quoted once per road. **No parenthesis of ours around the vendor's line (code gate G-A):** `KimiRuntime.Quoted` is `<said>; Kimi said: <line>` and `SpentReason` appends the table's phrases BEFORE the quoted line (`<said>; <phrases>; Kimi said: <line>`), so the vendor's line is always the LAST thing in the reason and nothing of ours closes after its last character. The separator is `; `, not the cure's ` — ` (`AcpDiagnosis.CureSeparator`, which `WithoutCure`/`CurelessReason` and `BoundedScheduler.VendorSaid` parse by) and not a bracket (a vendor line may open or close its own). T2: `KimiQuotaWords.ClauseOf` is back to the original rule — a clause ends at a period followed by whitespace or at the end of the text, with NO parenthesis counting (the first fix of this round counted depth and broke on a vendor line `(Your quota will reset at 14:00 UTC.)`, which lost its own `)`, and on nested vendor parentheses). **Deviation from the plan's preferred wording, unchanged:** the clause is not taken from unwrapped vendor words, because it is computed in `VendorDiagnosis.CureOn` from composed strings (the scheduler's reason and the shim's stderr tail), where no unwrapped text exists; removing our brackets at the source makes the plain rule exact. Open edge: a line quoted WITHOUT a final period and followed by our cure (the shim's stderr note, ` — <cure>`) runs the clause on to the 160-character cap; the reason road (the one the summary reads) has the line last and is unaffected. T3 (a security finding of the plan round, ac5234cb; code gate G-C): the Moonshot id rule masks `org-`/`ak-` plus the WHOLE run of `[A-Za-z0-9_-]` (8–4096, one digit in its first 128 characters) — see [module_core.md](module_core.md); the capture step writes the vendor's first real line to the ledger and the log before anyone reads it.
- **Diagnosis.** `VendorDiagnosis.Known` carries the five NAMES the shim writes (`not_signed_in:`, `subscription_model:`, `balance_spent:`, `kimi_quota_spent:`, `model_not_offered`; `provider_error` has none, so the vendor's words stand downstream) — the shim files a
  known failure as `<name>: <reason> — <cure>` on stderr (`<name>: <reason>` alone for a row with no cure) — never a phrase of Kimi's trace. `InstallCure("kimi")` is Moonshot's own: `irm https://code.kimi.com/kimi-code/install.ps1 | iex`
  (Git for Windows first, `winget install Git.Git`) on Windows, `curl -fsSL https://code.kimi.com/kimi-code/install.sh | bash` on Linux and macOS (read 2026-10-14).

Tests: `KimiRuntimeTests`, `KimiIsClassifiedFromItsReportTests`, `OneKimiLaunchAtATimeTests`, `KimiIsDiagnosedInItsOwnWordsTests`, `AKimiReviewerRunsThroughTheShimTests`,
`TheRoundsScratchDisposesItsKimiHomeJunctionFirstTests`, and the S2.45 canary re-run through the round's records in `KimiCanaryTests` — listed in [module_tests.md](module_tests.md).

## Kimi on WSL2 — the host admission, the places, the cache, network storage and the marker report (2026-10-17, E6 server half of `research/PLAN_kimi_and_vibe_on_linux.md`)

**Shipped 2026-10-19 in coai-mcp 0.61.0** (PR #879; Vibe on WSL2 since 0.59.0) and checked live on a WSL2 machine: the providers answer shows kimi 2.2.0 enabled on its own sign-in, and a plan round got Kimi's answer. **Not proven yet:** the install button pressed live on a machine without `rg`; a native Linux run (native Linux stays refused); the Kimi 2.2.0 confinement re-measurement. The M-K14 question (the person's own `kimi` open) is the follow-up plan `PLAN_a_spent_kimi_quota_is_not_a_lost_sign_in.md`. E5 built Kimi's Linux mechanisms behind a closed door; E6 opens it, for WSL2 only. The extension's half (hints, install line, the *Clear the stuck Kimi marker* button, `KIMI_ON_LINUX_SINCE`) is `module_extension.md`'s.

```mermaid
flowchart TD
  L["KimiLaunch.TakeAsync: host = KimiHost (kind + WSL generation)"] --> H{"HostAdmission.Refusal for Kimi"}
  H -->|"Windows, a Windows kimi"| P
  H -->|"WSL, generation WSL2"| P
  H -->|"WSL1"| R1["refused: this is WSL1 - wsl --set-version distro 2, from Windows"]
  H -->|"native Linux"| S{"Kimi in HostAdmission.MeasuredOnNativeLinux? (the set is EMPTY: E3 adds Kimi)"}
  S -->|"no - asked first, so every answer is today's"| R2["refused: Kimi runs on WSL2 only for now"]
  S -->|"yes"| B{"kernel banner read? (WslGeneration)"}
  B -->|"Unreadable"| R6["refused: the kernel banner /proc/version could not be read"]
  B -->|"read, not WSL"| P
  H -->|"wsl.exe bridge on Windows, macOS, other"| R3["refused: D18"]
  P["places: ~/.kimi-code/bin/kimi; rg and fd in bin, then PATH, then ~/.local/bin"] --> E["built environment: HOME to os/, XDG_CACHE_HOME to cache/ beside it"]
  E --> M{"MountLocality.Judge of the sign-in's real path, on EVERY launch before any process starts"}
  M -->|"drvfs, 9p aname=drvfs, virtiofs"| R4["refused: Windows filesystem"]
  M -->|"nfs, nfs4, cifs, smb3, fuse.sshfs, ceph, glusterfs"| N{"coai.kimiAllowNetworkSignIn"}
  N -->|"off (the default)"| R5["refused, with the cure: a local KIMI_CODE_HOME and a separate kimi login"]
  N -->|"on"| W["admitted; one-line warning on the launch and the card"]
  M -->|"ext4 and the rest"| OK["admitted silently"]
```

- **DL1 — one admission for two runtimes.** `HostAdmission.Refusal(runtime, host, executable, wsl)` (`runners/Platform/`) is the single home of the host sentences; `VibeLaunch.HostRefusal` and `KimiLaunch.HostRefusal`
  are one-line calls with the runtime's name, so the two cannot word the same refusal two ways. Admitted: a Windows host starting a Windows CLI, and `HostKind.Wsl` whose kernel is WSL2 (`WslGenerations.NamesWsl2`, the
  shared `shared/wsl-banner-vectors.json`). Refused: WSL1 (the WSL1 sentence and its cure, run from Windows), native Linux (*Kimi runs on WSL2 only for now — it is measured on WSL2 and not yet on a native Linux host*), a
  Windows host that would start `wsl.exe` or a `\\wsl$` path, macOS and every other host. `KimiHost` (kind + generation, with the `AsyncLocal` flow seam `KimiHost.Using` that `VibeHost` has) reaches
  `KimiLaunch.TakeAsync` and `KimiRuntime`; the bare-`HostKind` constructors are `internal` test doors. `KimiSeams.Using` is the same kind of seam for the person's places and the shim's binary.
- **Native Linux, E1.S2 of `todo/PLAN_kimi_and_vibe_on_native_linux_E1.md` (2026-10-21) — the shared plumbing, with BOTH runtimes still refused.** The `HostKind.Linux` arm of `HostAdmission.Refusal` asks a per-runtime
  set, `HostAdmission.MeasuredOnNativeLinux` (a public read-only set, **EMPTY**; names compared case-insensitively), and an `internal` overload takes the set so a test can inject one. **Membership is asked FIRST**: a runtime
  not in the set gets the sentence above unchanged whatever the banner says, so with the empty set no answer of any host changed (the pins in `KimiLaunchChecksTests` and `VibeLaunchRulesTests` stand). A runtime IN
  the set is admitted only on a banner that was READ; `WslGeneration.Unreadable` gets its own sentence, written once beside the others (*{runtime} is refused on this Linux host — the kernel banner /proc/version could not
  be read, so coai cannot tell a native Linux host from WSL1 (DN6 of todo/PLAN_kimi_and_vibe_on_native_linux.md)*) — reachable today only through an injected set. `Unreadable` is produced ONLY by
  `WslGenerations.Of(onLinux, BannerReading)` — Linux with a `/proc/version` that is absent, throws or is empty (`ProcVersion.ReadFrom` over a seam; `ProcVersion.Reading` is the one read, `Text` unchanged for
  `VendorDiagnosis`); `WslGenerations.Of(string)` never answers it, so `shared/wsl-banner-vectors.json` and the extension's parity test do not move. `WslGenerations.ForHost(kind)` is now the ONE place `VibeHost`,
  `KimiHost` and `VibeRuntime`'s test door decide whether to read the kernel: WSL **and native Linux** (it was WSL only, three copies). `KeyringSessionFacts.Of(environment, isSocket, listing, uid)` (`runners/Platform/`) reads
  the three keyring-session facts of DN10 — `DBUS_SESSION_BUS_ADDRESS` set, a socket at `$XDG_RUNTIME_DIR/bus` (else `/run/user/<uid>/bus`), a `gnome-keyring-daemon` / `kwalletd*` / `keepassxc` in the listing (what counts as a daemon is ONE file, `shared/keyring-daemon-vectors.json`, which this class's test and the facts script's own independent reading both read; `keepassxc-proxy` is not one) — each its own
  value, an unreadable listing `cannot tell`; **no admission reads them** (coai closes the keyring road itself in E2). **`coai-mcp --host-facts`** (`src/HostFactsMode.cs`, `Startup.HostFacts`, listed in `.agents/PROJECT.md`)
  prints ONE line — `{"server","hostKind","banner":{"read","text","generation"},"admission":{"Vibe","Kimi"},"keyringSession":{"busAddressSet","busSocket","daemons","listing"},"decides"}` — and exits 0, never 64; it is
  read-only (no home, lock, network or data folder), NOT a writer mode, and classified in `EveryModeIsClassifiedForAMissingNamedRootTests` as a mode that never reaches the data directory. It is the product's own
  reading, set beside the facts script's raw one (two readings, on purpose). The report is `HostFactsReport` (`runners/Platform/HostFactsReport.cs`); the mode only serialises it (source-generated JSON, Native AOT).
- **DL5 — the CLI and the tools are found where the installers put them.** `KimiAcpProfile.InstalledExecutableFor` and `KimiPlaces` find `<KIMI_INSTALL_DIR or ~/.kimi-code>/bin/kimi` on Linux and WSL
  (spelled with `/` by the HOST, never `Path.Combine`); macOS still guesses nothing. `KimiTools` searches the person's bin, then `PATH`, then `~/.local/bin` (a third place — where DL12's `fd` link goes), and the
  directory each of `rg` and `fd` was found in joins the built `PATH` through `ToolFolders`, so a `~/.local/bin/fd` is found though the editor's `PATH` lacks it. A candidate counts only when it is an executable file
  (`ExecutableResolver.IsInstalledFile`, extracted from `VibeRuntime` rather than copied). **The refusal names the cure of the host (S-K9, S-K17):** on Windows the two `winget` lines as before; elsewhere the
  `sudo apt-get install -y ripgrep` / `fd-find` line when `apt-get` resolves on `PATH` (with the `fdfind` link, because Debian and Ubuntu name fd's program `fdfind`), else the `dnf` line, else *install ripgrep and fd with
  your distribution's package manager, or place them on PATH or in ~/.local/bin* — never `winget`; `KimiHome`'s `bin/` sentence says the same.
- **DL11 and S-K8 — the environment.** `KimiEnvironment.Built(request, places, parentPath, windows)` is seven names on Windows and five on Linux and WSL: `KIMI_CODE_HOME`, `KIMI_CODE_NO_AUTO_UPDATE`, `HOME` → `os/`,
  `XDG_CACHE_HOME` → `<owned root>/cache` and `PATH`; no `USERPROFILE`, `HOMEDRIVE` or `HOMEPATH`. The platform is a stated parameter (the short overloads ask the machine), so both shapes are unit tests on any
  machine. `cache/` sits beside `os/` and NOT inside `home/` (whose shape `KimiHome` judges), is made `0700` by `KimiHome.Made` (and by the version probe's throwaway root), is refused if it is a link, and goes with the
  owned root. Kimi's native-file extraction (about 2 MB per launch, L-K3) lands there; `os/` stays empty and `KimiHome.OsProblem` is unchanged. The refusal checks `HOME` and the cache on Unix.
- **DL6 — network storage (decided by the owner 2026-10-19, Q7 option A: refused by default, admitted with a warning by `coai.kimiAllowNetworkSignIn`).** `MountEntry.IsNetwork` (`nfs`, `nfs4`, `cifs`, `smb3`, `fuse.sshfs`, `ceph`, `glusterfs`); `MountLocality.Judge(...)` answers a `MountVerdict`
  (`Refusal`, `Warning`): a sign-in folder there is refused with the plan's sentence — *your Kimi sign-in folder is on network storage (type); a Kimi on another machine that shares this home can refresh the same
  sign-in and sign you out, and coai cannot see it. Point `KIMI_CODE_HOME` at a folder on this machine's own disk … and sign in there once with `kimi login`, or set `coai.kimiAllowNetworkSignIn` …* — unless the
  default-off override is on, when it is admitted and the launch (and the providers row) carries one line. A Windows filesystem and an unreadable table are refused whatever the override says; a local disk is admitted
  silently. **How the setting travels:** the extension writes `COAI_KIMI_ALLOW_NETWORK_SIGNIN` into the data directory's `settings.json` like every other `COAI_*` setting (an environment variable in the client's config wins);
  `PanelSettings.KimiAllowNetworkSignIn` reads it through `Flag` (an unreadable value stays OFF); the roster and the question fan-out put it on `ReviewerSettings.KimiAllowNetworkSignIn`; `KimiRuntime.Build` binds
  the invocation to an adapter that carries it (immutable, per launch — no global), and `KimiLaunch.TakeAsync(…, allowNetworkSignIn)` hands it to `KimiHome.Made` → `Junctions.Make`.
- **The review of 2026-10-18 — the override is judged on every launch, and the spelling check follows it (B, C).** `KimiHome.Made` ran the only mount check (`Junctions.Make` → `Refusal`) when the home was FRESH, so a
  home made under `coai.kimiAllowNetworkSignIn` stayed usable after the person switched it off, and a folder that moved from a local mount to a network one between two launches was never looked at again.
  `Junctions.Locality(host, target, allowNetwork)` is now asked by `KimiLaunch.Rendered` on EVERY launch, after the credentials folder is known to exist and before the home, the lock or `--version`: the three checks of
  `Refusal` that are about WHERE the folder is — `LocalDrive` (the spelling), `Resolved` (where its ancestors really lead) and `Mounted` (the filesystem) — as one call, so the two cannot say different things (the
  link's own checks keep their order). `KimiLaunch.LocalHome` and `Junctions.LocalDrive`/`Resolved` ask one spelling rule, `Junctions.IsLocalSpelling(host, path, driveType, allowNetwork)`: `IsLocal`, and — on a Linux or
  WSL host with the override on — also the automount spellings `/net/`, `/misc/` and `/Network/` that a network home has (a Windows host never gets the extra, so a UNC home stays refused whatever the setting says;
  `//server/share` is never admitted). With the override on, the mount table still judges the filesystem and says the warning; with it off the D19 sentence stands as before. **E6 code-gate fix 11 (2026-10-19):** that D19 sentence â and the `Resolved` one â now ends with the cure the mount refusal carries when a Linux or WSL host is refused for an automount spelling (`Junctions.Cure`): point `KIMI_CODE_HOME` at a folder on this machine's own disk and sign in there once with `kimi login`, or set `coai.kimiAllowNetworkSignIn` if Kimi never runs on another machine. Before, a home under `/net/` was refused by its spelling first and never reached the mount refusal, so the person never saw the cure. A Windows host keeps its own sentence (it has no override to offer); a spelling that is no automount folder has no network cure to give. The D18 refusal for a host that does not admit Kimi no longer keeps its own list of hosts: it says "a host that admits Kimi" and names the refused host, and `HostKinds.HasKimiLockFamily` is the only place the hosts are listed.
- **`--kimi-clear-marker` reads, checks and deletes under the sign-in's gate (D).** The mode took the marker, asked the liveness seam and deleted, with nothing between a turn that started in that window and the delete.
  It now takes `KimiCredentialsLock.TakeAsync(marker.SignInFolder)` (waited `GateWait`, 20 s) around the whole of read → check → delete, re-reads the marker UNDER the gate, and deletes only when
  `KimiSurvivorMarker.Holds(path, judged)` — the file still serialises to the marker that was judged. A gate that cannot be taken in time (a launch holds it while it asks `--version`), or cannot be opened, keeps the marker
  and exits 74 (*cannot verify*), as does a marker that changed while it was judged; a sign-in folder with no key (it is gone) has no gate to take — nothing can be launching on it — and is judged without one.
- **The Linux cure for `fd` and the closing check follow the server (F, H).** `KimiTools`' cure sentence says `ln -sfn` and *unless ~/.local/bin/fd is already your own file* (never `ln -sf`, which follows a planted link
  to a folder and writes inside it — the install line has always used `-sfn`). The install line's closing check looks Kimi's `bin`, then `PATH`, then `~/.local/bin` — the order of `KimiTools.Directories` — and DL12 of the
  plan says so now (DL5 always did).
- **DL9's report for the panel button.** The Kimi row of `coai-mcp --providers` carries `survivorMarker = { "path": <marker file>, "pids": [<int>…] }` when a marker of THIS sign-in stands
  (`KimiRuntime.StandingMarker` → `KimiSurvivorMarker.StandingReportFor(KimiCredentialsLock.MarkerPathFor(credentials), …)`): ABSENT otherwise; `pids` empty for a `spawning` marker or one that cannot be read (it still
  blocks the sign-in); never another sign-in's marker (the path is keyed by this folder); not reported while the shim that wrote it still runs (a turn in progress, the gate's own first question). The path is exactly what
  `--kimi-clear-marker` accepts (sixteen hex digits and `.survivors.json`, directly under the lock root; a test runs the mode on the reported path).

**Not built here, by the plan's own scope:** a Kimi consultant and a Kimi question row (`RuntimeCapabilities.Runtimes` and `ConsultantResolution` do not list Kimi; that is `feat/kimi-consultant`'s), so the harness
has a plan round and a code round and no consult or question flow for Kimi. Tests: `KimiLaunchChecksTests` (S-K20), `KimiToolsOnLinuxTests`, `KimiPlacesOnLinuxTests`, `KimiEnvironmentOnLinuxTests`, `MountLocalityNetworkTests`,
`KimiNetworkSignInSettingTests`, `KimiSurvivorMarkerReportTests`, `AKimiRowRunsThroughTheServiceOnWsl2Tests` — listed in [module_tests.md](module_tests.md).

## The probe instruments measure the product's road — E1.S3 of the native-Linux plan (2026-10-21, `todo/PLAN_kimi_and_vibe_on_native_linux_E1.md`; DN4, DN5)

Scripts only (`scripts/`); no product code changed and no answer of any runner changed. What the probes now do that they did not, and where it lives:

- **Vibe's M-V7 measures the closed keyring road** (`scripts/lib/vibe.mjs` `keyringArm` / `keyringSetup` / `writeProbeKeyring`, wired in `scripts/probe-vibe-confinement.mjs`). On Linux arms a and a2 carry
  `PYTHON_KEYRING_BACKEND=keyring.backends.fail.Keyring` — the environment the launch E2 ships; arm a3 carries it AND a `HOME` whose `.config/python_keyring/keyringrc.cfg` names the probe's own AVAILABLE backend
  (`keyring-backend/probe_marker.py`, `MarkerKeyring`: appends the SERVICE name to a marker file, returns `None`, so no key exists); a3c is the same fake HOME without the variable. The row's `keyringMarker`
  flag says whether the backend was reached: a3 must NOT (the forced backend wins), a3c MUST (else a3 proved nothing). Everything is written inside the arm's scratch. On Windows nothing changes and a3/a3c do not run.
  `--arms a3,a3c` (`armWanted`) runs just those two, so the free live check never reaches the paid arm b. The precedence claim stays "to be proven" until a3/a3c are run (the lead's WSL check, then N-V1).
- **One Kimi rule for every probe** (`scripts/lib/proc.mjs`). `linuxProcesses` returns `{ pid, ppid, comm, name }` with `name` read as `LinuxProcessListing` reads it, and `isKimi` is a port of
  `ForeignKimiWatch.IsKimi`, so a running `kimi acp` (comm `MainThread`) is seen. The "no other kimi" wait is `waitForNoOtherKimi`, shared: `probe-kimi-tree-hold.mjs` runs it before every run and
  `probe-kimi-confinement.mjs` now runs it before every launch (a kimi that does not end in 10 minutes stops the run). Parity with the product is pinned by `proc.test.mjs`, whose cases are the product's own, and — since the code gate on E1 (G22) — by ONE shared file, `shared/kimi-identity-vectors.json` (process by `exe` / hidden-exe `argv[0]` and `comm` → listed name → `isKimi`),
  read by `proc.test.mjs` AND by the C# `KimiIdentityVectorTests` over `ForeignKimiWatch.IsKimi`: changing the product's identities forces the probe's. `lockState` names every flock ending (75 Held, any other exit by its number, a signal or a spawn error by its name).
- **An owned launch of the confinement probe reads no credential** (`scripts/lib/kimi.mjs` `manifest`, `credentialShape`, `CredentialWatch`). Its record of the person's `~/.kimi-code` around each launch hashes every file except `credentials/`, which is recorded by
  `lstat` only (names with the slot's hex redacted, size, mode, mtime); the hash function is injected so a test proves it is never called for those paths. M-K3's and M-K6's arms moved to `scripts/lib/kimi-arms.mjs`
  and now run on an owned root (shim arms) / an owned home with `owned: true` (the `-p` controls); `lib/kimi-home.mjs` `unixBuiltEnv` names `XDG_CACHE_HOME` beside `os/` as `KimiEnvironment` does (DL11), and
  `ownedRoot` makes the 0700 `cache/` folder on a Linux host. `XDG_CACHE_HOME` is named whenever `home` is an owned `<root>/home`, with or without the OS-home redirect (J2 of the Opus judge: M-K12 arm (a) and its `-p` control keep the real `HOME`
  but no longer extract into the person's `~/.cache`), or outright by a `cacheDir` option. **The sentence this bullet used to open with, "never reads a credential", was false until 2026-10-21**: the probe built `CredentialGuard(REAL_HOME)` at
  start (its constructor parses every `credentials/*.json` and hashes the `refresh_token`) and re-read after every owned launch. Now every launch is watched by `CredentialWatch` through an `lstat` SHAPE (name, inode, size, mtime;
  rotation is `null` = unknown); the content-reading `CredentialGuard` is built lazily, only for the legacy cells that COPY the sign-in into a scratch home (M-K8, M-K9's user-hook and trust arms, M-K10 — NOT M-K7: its empty home and its `credentials: false` copy carry none), and those are
  refused (`copiedHome()` throws before any byte is copied) unless `--allow-copied-credentials` is passed — the native series template never passes it (`native-run.mjs` `RESERVED_FLAGS`). A launch counts as a copied-credentials one only when its home is in `filledHomes`, the set of homes
  `copiedHome` actually filled (`launchesOnCopiedCredentials`); before the re-check of 2026-10-21 it was "has a home, not shared, not owned", so M-K7's arms built the content guard without the flag and every later launch re-read the sign-in. S-N2's twin injects the reader and proves it is never called for an owned-only run or for M-K7's launches.
  The probe's own `kimi --version` (before any cell) now runs after the no-other-kimi wait, in `versionEnv(<scratch>/version)` — the built environment of an owned root, its cache named — and after `homeBefore` is recorded; it used to inherit the real `HOME` and `~/.kimi-code`.
  Off Windows the default `--cells` is the OWNED set (`OWNED_CELLS` in `lib/kimi-d19.mjs`: M-K3–M-K6, M-K11, M-K11c, M-K12, M-K13, M-K9e, M-K7b, M-K5b); a requested cell that launches on the real home (M-K1, M-K2, M-K7, M-K8, M-K8b, M-K9, M-K10, M-K11b) is refused unless `--allow-real-home` is passed, which the series template can never pass.
- **Judge and gate fixes of the Kimi probes (2026-10-21)** (details in `todo/PLAN_kimi_and_vibe_on_native_linux_E1.md`, *Code gate and judge fixes*): `makeAgentsCanary` creates both `~/.agents` files exclusively (`wx`) and takes its own skill back if `AGENTS.md` appeared; the survivor's start time is
  read when it is first listed and must match at the kill (`survivorsOf`); the D19 cells build their specs through `ownedSpecFor` like the 2.2.0 window's, so `requireOwned` covers them; `armWanted` accepts a missing filter; one `redactSlot` (exported from `lib/kimi.mjs`) replaces the three copies of the slot-hex redaction.
- **N-K2 sees an abrupt death and the next launch** (`scripts/lib/kimi-schedule.mjs`, `scripts/probe-kimi-tree-hold.mjs`). A new arm `killed-hard` ends the shim with SIGKILL (the shim handles SIGTERM and ends the agent's
  tree itself, so TERM proves nothing about an abandoned survivor marker); it counts only when a `*.survivors.json` existed in the lock folder at the kill. Every killed arm's repetition is a PAIR — `<arm>-<n>`, then at
  once `<arm>-<n>-next`, a normal launch recording the marker before it, the shim's report and the marker after it — repeat-outer; each survivor of a kill is recorded with its NEW parent (pid, comm, exe basename).
- **The live-survivor arm** (`killed-hard-live`, `scripts/probe-kimi-tree-hold.mjs`; N-K2 / cornerstone C2): SIGKILL, then a `-next` launch started WHILE the killed arm's own kimi runs — the probe's "no other kimi"
  wait is bypassed for exactly that process, by pid and start time (`waitForNoOtherKimi({ except })`), every other kimi still blocking — then an `-after` launch once it has ended. It records the marker before and after,
  the refusal text, the survivor's new parent and a verdict against `KimiSurvivorGate`'s promise (Busy naming the survivor, nothing started, the marker stands). Runs only with `--allow-live-survivor`, on a host
  where the owner allowed the window: a failure of the gate would put two refreshers on one sign-in. (The gate's reconcile may also END an orphan by identity when the writing shim is gone; the verdict reports that as `UNEXPECTED`.)
- **The 2.2.0 window's cells run on owned roots** (`scripts/lib/kimi-arms.mjs`: M-K3, M-K4, M-K6, M-K12). Every arm carries `requireOwned` and the launch refuses one with no `<root>/home` beside `<root>/os`
  (`ownedRefusal`). M-K12's `~/.agents` canary still lives in the person's real `~/.agents`, written and removed by exact paths only.

Tests: `proc.test.mjs`, `kimi.test.mjs`, `kimi-home.test.mjs`, `kimi-arms.test.mjs`, `vibe.test.mjs`, `kimi-schedule.test.mjs` — listed in [module_tests.md](module_tests.md) (section *E1.S3*). No paid or live run was made.

## The shim continues a session — `--ask-acp … --session <id>` (2026-10-16, E5.1–E5.2 of `todo/PLAN_vibe_and_kimi_runtimes_E5.md`)

The second turn of a Kimi conversation is a `session/load` of the session the first turn's report named, run by the same shim, under the same three
blocks (every permission refused, reads served only from the cwd, the tree hold) and in the same built environment. What the load does was measured
first (M-K16, `research/RESULTS_kimi_confinement.md` §33, Kimi 2.1.1): the load's RESULT announces the `model` option like `session/new`'s; Kimi REPLAYS
the history as `session/update` (the earlier user and agent chunks, verbatim) BEFORE it answers the load; an id it does not hold is JSON-RPC `-32602`
`Invalid params: Unknown sessionId: <id>`; and `/usage` stays cumulative over three turns, the output delta equal to that turn's own output tokens.

```mermaid
sequenceDiagram
  participant H as host (E5.4)
  participant S as coai-mcp --ask-acp --session id
  participant A as kimi acp
  H->>S: argv: --session id, the SAME --cwd · prompt on stdin
  Note over S: id not a vendor handle (ConsultantHandle.IsWellFormed),<br/>or --session with no value → 65, nothing started
  S->>A: initialize
  S->>A: session/load {sessionId, cwd, mcpServers: []}
  A-->>S: session/update × n (the replayed history — dropped)
  alt the load answered with an error
    A-->>S: error (code, message)
    S-->>H: end session_lost, exit 70 — or the known failure (not_signed_in 77, end agent_failed)
  else the load answered
    A-->>S: result {configOptions: model …}
    Note over S: model not among the LOAD's values → model_not_offered, 65
    S->>A: session/set_config_option model → session/prompt → /usage
    A-->>S: the turn's chunks (the answer) · Session total (cumulative)
    S-->>H: report: answer, end answered, sessionId = id, usage = the SESSION's totals
  end
```

- **The flag.** `AcpWords.SessionFlag` (`--session`) is the shim's own (parsed apart from `--findings`'s by `Program.Flags` from the mode on). `AcpAsk.Session`
  carries it (empty = a new session, byte for byte what the shim did before — S5.2.8 pins the client's lines). `AskAcpMode.SessionRefusal` refuses, 65 and before
  any process, an id that `ConsultantHandle.IsWellFormed` refuses (its pattern ends `\z`, not `$`: .NET's `$` also matches before a final newline, so `abc\n` passed), and `WithBareSession` keeps a `--session` with no value as an EMPTY id so it is refused too —
  `Program.Flags` drops a flag whose value is missing, and a continuation that lost its id must never quietly become a new session. The refused value is not echoed.
- **The load.** `AcpClient.OpenedAsync` chooses `CreatedAsync` (`session/new`, unchanged) or `LoadedAsync`: `session.SessionId = ask.Session` first (the result
  need not repeat it, and the teardown's `session/cancel` names it), then `session/load` through `AcpSession.ReplayedAsync`, whose window drops every
  `session/update` that arrives while the request is open — not the answer, not the trace, not the usage. The pump handles messages in order, so every replayed
  update is handled before the load's response completes the request; nothing of the turn's own can arrive before its prompt is sent. The model check
  (`NotOffered`, D10) then runs on the LOAD's announcement, exactly as on a new session's (E5.1 (a), the first branch).
- **The lost session.** Any `AcpAgentException` on `session/load` becomes `AcpSessionLostException` → `AcpEnd.SessionLost`, word `AcpWords.SessionLostWord`
  (`session_lost`), exit 70 — never keyed on the code (a bad `cwd` is the same `-32602`). Its reason is `AcpClient.LostLead` (the id in coai's words), then the
  agent's code and message, with only Kimi's own echo `Unknown sessionId: <the id>` rewritten `Unknown sessionId: <id>` — a short id written over every
  occurrence would garble the agent's words. The diagnosis reads the reason WITHOUT that lead (`AskAcpMode.Diagnosable`), so an id can never spell a known failure
  and turn a lost session into a refusal or a spent allowance; it still reads the agent's message: `AskAcpMode.Named` turns a `SessionLost` that a known failure names into
  `AgentFailed` with that failure (a load refused with `Authentication required` is `not_signed_in`, 77, end `agent_failed`), because the host reads `session_lost` as
  "the conversation is gone" and a sign-in failure is not that. Nothing is prompted after a refused load.
- **Every end has its own arms** (decision 9). `EndWord` and `EndExit` (now `internal`) name every `AcpEnd` explicitly — `Answered` → 0, `SessionLost` → 70,
  `NotStarted`/`Deadline`/`Cancelled` → 69 — and keep a default arm only for a value nobody named; `EveryEnd_HasItsOwnWordAndExit_NoneFallsToADefaultArm` fails
  when a new value falls to it (the default prints `cancelled` and exits 69). `KimiReport.End`'s remark lists `session_lost`.
- **What the report carries for E5.4.** `sessionId` is the asked id on EVERY exit of a `--session` turn that prints a report — an agent refusal (65), a hold busy past
  the deadline or taken too late (69), an executable that cannot start (69), a failure before or during the load, `session_lost`, a known failure — through
  `AcpOutcome.NotStarted(why, session)` and the client's `Named` (the id the agent minted or loaded, else the asked one); a refusal of the argv (65 before any report)
  prints none. `usage.tokensIn/tokensOut` are
  the SESSION's totals from `/usage`, cumulative over every turn so far (the per-turn share is the host's, `ConsultationUsage.Less`); `end` is `session_lost` only when no
  known failure named the refused load. `KimiReport` has no `SessionId` field yet — E5.4 decision 3 widens it.
- **The probe's client** (`scripts/lib/kimi.mjs`, `acpTurn`) gained the two features M-K16 needed, after the measurement ran on a scratch driver: `loadUpdates`
  (every `session/update` between the load request and its response — its kind, and for a text chunk the first 120 characters) and `endLikeTheShim`
  (`session/cancel`, a quiet of 250 ms with no output and at most 1 s, the tree kill while the agent lives, and only then stdin closed). Its tree kill is by pid on
  every host (`taskkill /T /F` on Windows; the pid's `SIGKILL` on POSIX, where only the unit tests' fake agent runs), and only while `stillRunning(child)` — neither
  exited nor killed — so a late kill never reaches a pid another process holds now. `args` (default `['acp']`) lets a test start a node fake agent.
- **A replayed tool call stays history.** While the replay window is open, `AcpSession` keeps only the tool-call ids it hears; a later `tool_call` or
  `tool_call_update` of one of those ids is dropped, never merged into the turn's trace as an entry with an empty title and kind.

Not covered by a test: a live load through the released binary (owed after the code, RESULTS §35), and the probe's M-K16 cell as a `--cells` arm (it ran on a
scratch driver outside the repository, so it cannot be re-run from the repository yet). Tests: `AskAcpSessionTests`,
`AKimiShimScenarioTests.TheTreeHold_IsTakenForALoadTurnToo`, and `scripts/lib/kimi.test.mjs` (S5.1.1–S5.1.2) — listed in [module_tests.md](module_tests.md).

## The Kimi consultant — `KimiConsultant` (2026-10-16, E5.4 of `todo/PLAN_vibe_and_kimi_runtimes_E5.md`)

A `kimi` row answers `consult`. `ConsultantResolution.OnACli` gains `"kimi" => KimiOn(vendor)` — `VibeOn`'s shape: the `KimiRuntime` the row resolves to, else a
new one, never another runtime — and `features.consultant` names `kimi`, so `Consulting` and `QuestionResolution.Answering` hold it (a question row on Kimi is
refused by the capability matrix until E5.6 — *The Kimi question row and the consultant check* below).

```mermaid
flowchart LR
  L[ConsultantLaunch<br/>Workdir = coai-kimi/id/tree<br/>OwnedScratch = coai-kimi/id<br/>Handle = sessionId or empty] --> B[KimiConsultant.Build]
  B -->|MustBeLaunchable · model = row's or KimiModels.Default| R[KimiRuntime.Build<br/>role consult · cwd = the snapshot]
  R --> Q["--ask-acp --profile kimi --model m --cwd tree --home coai-kimi/id/kh-&lt;10 hex&gt; … [--session id]"]
  Q -->|adapter = KimiRuntime| X[executor → KimiLaunch.TakeAsync → the shim]
  X --> P[report] -->|sessionId| H[ReadHandle]
  P -->|end = session_lost| D[DroppedTheConversation]
  P -->|usage = the SESSION's totals| U[UsageIsCumulative → ConsultationUsage.Less]
```

- **Composed, never a second builder** (decision 1). `Build` validates the launch (`ConsultantLaunches.MustBeLaunchable`), resolves the model (the row's, else
  `KimiModels.Default`, so the shim, the invocation's `Model` and the ledger name the same one — E4 decision 75), calls `inner.Build(RoleOf(launch), prompt, cwd, "",
  OutputDir, settings)` and appends `AcpWords.SessionFlag <handle>` LAST when the launch carries a handle. The invocation's adapter is `inner`, so the executor asks
  `KimiLaunch` (the host, the tools, the model, the built environment, the sign-in, the home's shape, the gate) exactly as for a reviewer. A planned launch goes through
  `ConsultantLaunches.ForQuestion` (idempotent on Kimi's built environment) and stands where its plan says — E5.6's business.
- **The cwd and the home are both required** (decision 2). The cwd is `Workdir` — the conversation's ONE stable snapshot (D6; a loaded session resolves paths against the
  folder it was made in, M-K5) — and the home is `KimiHome.HomeFor(OwnedScratch, …)` = `<folder>\kh-<10 hex>`, never the folder itself (E5.3 decision a). A missing
  `Workdir` or `OwnedScratch` is an `ArgumentException` naming it: never the checkout, never TEMP or the answers folder (D19).
- **Memory, handle, usage, drop** (decisions 3–5). `Memory = VendorRemembers`; `ReadHandle` is `KimiReport.SessionId` — the report's `sessionId`, which `KimiReport`
  now reads (a trailing, defaulted field: widened, not copied) — when `ConsultantHandle.IsWellFormed`, else empty. `UsageIsCumulative = true` (M-K5b): the service bills
  each turn `ConsultationUsage.Less` of the session's total. `DroppedTheConversation` is the report's END word `AcpWords.SessionLostWord` — never its `reason`, never the
  agent's text, so a reason that SAYS `session_lost` is not a drop.
- **Declared, not decided by name** (decisions 6–7): `NeedsASanitisedSnapshot = true`, `HomesFolder = ConsultantHomes.Kimi`; `Toolbox` names `Read` inside the copy and
  `Grep`/`Glob`, says writes and shell commands are refused, and never calls `Grep` or `Glob` bounded (M-K6: they read the disk directly).
- **A test's seam for a runtime built BY NAME** — `KimiSeams.Using(host, seams)`, per async flow (the `VibePathBudget.Using` precedent): `new KimiRuntime(id)` reads
  `KimiSeams.ForThisFlow` (this machine's host and seams unless a test stood in), so a scenario that drives the real `ConsultationService` runs the real launch control
  over a fake person on any OS. `null` in the product; nothing else reads it.
- **The limitation rows** (decision 8, `shared/consultant-limitations.json`): Windows `unconfined` — `Read` bounded to coai's copy, `Grep`/`Glob` read any file this user
  can, every write and shell command refused — `measured` 2026-10-13 on kimi 2.1.1 (M-K6, M-K3, M-K4, M-K5, M-K5b); Linux, WSL and macOS `unmeasured` with a `source`
  naming D18, as Vibe's rows do.

Tests: `KimiConsultantTests` (S5.4.1–S5.4.6 and the declarations), `ConfinementPlannerTests` (S5.4.13), `ConsultantLimitationsTests` (S5.4.11), `FeatureAvailabilityTests`
(S5.4.12), `CumulativeUsageTests` (S5.4.14, pure) and the service arms in `AKimiConsultationScenarioTests` — listed in [module_tests.md](module_tests.md).

## The Kimi question row and the consultant check (2026-10-27, E5.5–E5.6 of `todo/PLAN_vibe_and_kimi_runtimes_E5.md`)

Both are ONE-SHOT Kimi launches through the same `KimiConsultant`, and neither needed a new branch in the server: the question row and the check
already reserve a one-shot home for a runtime that declares `HomesFolder` (`VibeHomes.ReserveOneShot`) and make a copy for one that declares
`NeedsASanitisedSnapshot`, and E5.3 decision g already disposes every one-shot folder junction-first. What E5.6 added is the planner arm and the table rows
(the core's half, [module_core.md](module_core.md)) and one guard here.

```mermaid
flowchart LR
  R[question row kimi × none / disk] --> M[CapabilityMatrix: unconfined → admitted FLAGGED]
  R2[kimi × web] --> M2[unmeasured → refused, naming RESULTS_kimi_confinement.md]
  M --> P["ConfinementPlanner.Kimi: no flags · none → Scratch · disk → Snapshot of the roots"]
  P --> B["KimiConsultant.Build (planned)<br/>MustBeLaunchable (no handle) · MustCarryNoFlags<br/>cwd = row's empty cwd / its copy · home = OwnedScratch\kh-&lt;10 hex&gt;"]
  C["coai-mcp --check-consultant"] --> B2["KimiConsultant.Build (consult role)<br/>cwd = &lt;scratch&gt;\own\tree\&lt;copy&gt; · home = coai-vh\&lt;8&gt;\kh-&lt;10 hex&gt;"]
  B --> S[the shim, through KimiLaunch]
  B2 --> S
  S --> D["finally: OneShotHome.Dispose / ConsultCheckScratch.Delete / QuestionRowLaunch.RemoveScratch — junction-first (E5.3 g)"]
```

- **A planned Kimi launch** (E5.6 decision 3): the cwd is the plan's (`Scratch` → the row's EMPTY `cwd` folder beside its home; `Snapshot` → the copy of the
  roots), the home is `KimiHome.HomeFor(OwnedScratch, …)` in the row's one-shot folder (`<root>\coai-vh\<8>\kh-<10 hex>`, or the row's own `coai-question-*`
  folder with no homes root), there is never a `--session` (`MustBeLaunchable` refuses a handle on a planned launch: one shot), and the request goes through
  `ConsultantLaunches.ForQuestion` (the minimal environment — a no-op for Kimi, whose `KimiEnvironment.Built` already makes the request minimal and not
  inherited). **New: `MustCarryNoFlags`** — a plan whose `Flags`, `Leading` or `AddDirs` is not empty is an `ArgumentException` ("a Kimi row's confinement is
  the shim's; a plan with flags is not one coai made for kimi"): the planner never gives Kimi a flag or a flag-spelled root (a disk row's roots are its copy's
  `SnapshotSources`), so such a plan was made for another runtime, and splicing it would hand the CLI an argument nobody measured. `SnapshotSources` is not
  checked: the adapter never reads it — the copy is made by `QuestionRowLaunch` and only its path (`Workdir`) reaches the launch. `QuestionRowLaunch` turns that exception into a
  `failed` row with the sentence.
- **The consultant check** (E5.5): `ConsultantCheck` gives Kimi a copy of the scratch repository (`<scratch>\own\tree\<copy>`) and a one-shot home under
  `<root>\coai-vh\<8>` — or, with no homes root (settings built by hand), at `<scratch>\own\kh-*`, which `ConsultCheckScratch.Delete` disposes by name
  (`ConsultantCheck.OwnName`, R6) before the root. The confinement recorded on the check is empty: Kimi's does not depend on its CLI's version.
- **What the rows mean for the person.** `none` and `disk` are admitted FLAGGED `unconfined`: `Read` is bounded by the shim, `Grep` and `Glob` are not (M-K6),
  so the row's **Can read this machine** tick is on and cannot be taken off. `web` is refused until a cell measures `WebSearch`/`FetchURL` (M-K17 would only
  say whether they ASK; admitting `web` needs its own cell).

Tests: `CapabilityMatrixTests` (S5.6.1, S5.6.2, S5.6.4), `ConfinementPlannerTests` (S5.6.3, S5.6.5, S5.6.6), `AKimiQuestionRowTests` (S5.6.7 and the service arm),
`AKimiConsultantCheckTests` (S5.5.1–S5.5.4), `capabilityAdmission.test.ts` (S5.6.8) — listed in [module_tests.md](module_tests.md).

*[2026-11-04, E5 S4: the extension runners' run folder, file arguments and refusal.]* `scripts/run-tests.mjs` and `scripts/run-lib-tests.mjs` now make ONE owned run folder through the wrap (`src_vs_code/scripts/owned.mjs`, `beginOwnedRun`: the folder `testsToDelete-<owner>-coai-run-<id>`, claimed first by the runner, TEMP, TMP, TMPDIR and `COAI_TEST_RUN_FOLDER` pointed at it, the runner's own record exported as `TESTSTODELETE_RUN`) and pass a gate before any `node --test` is spawned: a folder or claim that cannot be made, or temp variables that disagree with it, is ONE stderr line starting `coai tests: no test ran — ` and exit **78** (the old "the tests share the machine's temp as before" fallback and the legacy `testsToDelete-coai-run-<6>` name are gone, which supersedes the note on the run folder's name above). Both runners take optional file arguments: `node scripts/run-tests.mjs src/test/x.test.mjs out/test/y.test.js` (in `src_vs_code`) and `node scripts/run-lib-tests.mjs scripts/lib/x.test.mjs` (repository root) run exactly those files, validated before the sweep (a missing or non-test path is exit 2 and nothing is made). A test file started directly (`node --test x`, `node x`) refuses at its first import. `run-contract`, `run-seam`, `run-parity`, `run-host`, the `live-*`, `measure-*` and `render-page` scripts each start their own run folder (`startOwnedRun`). Detail, the entry table and the counts: `research/module_tests.md` § E5 S4.

## `GitWorkFolder` — a work-plan folder of a commit (2026-11-25, v2 epoch 3 E3 s3 t1)

`runners/Collecting/GitWorkFolder.cs` is an `IListedWorkFolder` over a commit, never over the working tree. `OpenAsync(git, repoPath, sha, folder)` asks `GitHistory.TreeUnderAsync` (`ls-tree -r -l -z --full-tree`, literal pathspecs, the listing capped at 2 MiB) once, refuses a folder with more than 2 000 entries (a link and a submodule count) BEFORE any blob is read, and then reads the `.yaml` files in batches through `GitHistory.BlobsAsync` (`cat-file --batch`, ids on stdin) — only files of 64 KiB or less, by the size the listing gave, so a larger one is `WorkFile.TooLarge` and is never fetched. Each blob is cut by its declared size and proved against its id (`BlobId.Sha1Of` over the bytes git sent); a capture that differs is a refusal naming the file ("differs from the blob"). `PreloadAsync` reads the other files the pack needs by name (the `plan` and `spec` files). A link is neither a folder nor a file; a submodule is an empty folder; nothing inside either is read. `GitHistory.FolderStatusAsync` (`status --porcelain=v1 -z --untracked-files=all`) feeds the working-tree guard of the server.

## What a check unit sees (epoch 3 E3 s7 t5, on top of the E2 follow-ups)

`BoundaryUnit.Properties` is the one property list of a check unit and of the unit of the instruction step (`CoderInstructions`). It sees: the worktree (writable), the main checkout and the worktree's `.git` entry (read-only), the submodule mounts (read-only), an EMPTY read-only tmpfs over the folder that holds the job folders (`BoundaryJob.JobCover` — so another job's folders and this job's coder folder are not there, wherever `COAI_CODER_JOBS` puts them) with only the check's own folders (`BoundaryJob.CheckFolders`: its `HOME`, the NuGet, npm and dotnet folders) bound writable on top, its own `/tmp` and `/var/tmp`, the read-only caches of the real home, no key folder or keys file (`InaccessiblePaths=-` at their real paths), no sign-in file of the real home, no bus, no WSL interop; the network is its step's (none for a test step and for the instruction step). It never sees the coder's folder (its home, its config, its sign-in copy, its guard folder): a folder made under the job folder later is hidden unless the check's own list names it. The preflight asks the OS for each of these: `coder-folder-hidden` (K1), `other-job-folder-hidden` (K2: a canary the preflight plants in a stand-in folder beside the job's own, only when the holding folder can be covered), `keys-folder-hidden`, `sign-in-not-in-unit`; each goes red when its property is dropped through the test seam (`ACheckBoundaryPreflightTests`, `ACheckUnitHidesTheCoderFolderTests`, which also holds a control unit with the old bind that reads the stand-in). Not stopped by a private network: a socket FILE outside the hidden folders (the system bus, a container daemon's socket) — see the story todo of s7.

## The coder's unit for another vendor (2026-11-26, epoch 3 E3 s8 t1)

`CoderBoundary.For(vendor)` bounds a launch with that vendor's seam (`ICoderVendor`: properties, working directory, environment, home, program). `HostFor` makes the host of a launch keyless — `BindSignIn = false`, the key pool hidden, the preflight's `sign-in-not-in-unit` and `keys-folder-hidden` asked from inside — for a launch with a pool key AND for every vendor whose id is not claude's, so the person's claude sign-in file can never reach another vendor's unit whatever that vendor's own property list says. Between two vendors `CoderOsLayer.LeaveVendor` (module_server.md) deletes what the left vendor's sign-in left in the job's home before the next unit's preflight asks about it. Every unit of the family has `TimeoutStopSec=10` and a unit that is not gone after coai's stop wait is `CoderTurnOutcome.UnitNotStopped`. Tests: `ACoderFailsOverAcrossVendorsTests`, `ACoderUnitThatCannotBeStoppedTests`, `ACheckUnitHidesTheCoderFolderTests`.

The agy coder's runner types (epoch 3 E3 s6): `AgyWriteCapability` (`Reviewers/`; the help's flags, the release a record), `AntigravityCoderGuard` (`Reviewers/`; the guard folder, the handler's decision and its records), `AgyCoderUnit` and `AgyCoderPreflight` (`Toolchain/`; the unit that hides the main checkout and the coder root, and its own rows), `AgyTurnCheck` and `AgyCoderVendor` (`Consultation/`). `ICoderVendor` has four members with a default for the vendors that need none: `CheckTurn(…, job)`, `PrepareLaunch(job)`, `BeforeStart(job)` and `PreflightPlan(…)` (and `NotProvedByPreflight`); `CoderTurns` asks `PrepareLaunch` before the preflight and `BeforeStart` after it. Tests: `AAgyWriteCapabilityTests`, `AAgyCoderGuardTests`, `AAgyCoderLaunchTests`, `AAgyCoderPreflightTests`, `AAgyCoderFixTurnsTests` (FakeCli as agy: `tests_fakecli/AgyCoder.cs`).

## What a coder's unit can write, the host reads by one road (E3, passes 8 to 10, 2026-11-27)

A command in a coder's unit — or in a check unit, which also writes the worktree — can replace a file the host will read by a FIFO (a plain open waits for ever), a link, or a file of any size. `runners/Files/UnitWrittenFile.cs` (with `RegularFiles.OpenNoFollow` / `ReadNoFollow` in `RegularFiles.UnitWritten.cs`) is the ONE road for those reads:

- `O_NONBLOCK | O_NOFOLLOW | O_CLOEXEC`; the type is asked of the OPEN descriptor (`statx`), and the same descriptor is read, so no swap between the look and the read matters; only a regular file is read; the bytes are counted against a limit (`MostCopyBytes` 256 KiB, `MostRecordsBytes` 16 MiB, a rollout 512 MiB as a stream with a line limit of 4 Mi characters); every read is bounded in time (`Bound` 20 s). What cannot be read is a sentence, never a wait and never an exception. `ReadFollowing` is the same without `O_NOFOLLOW`, for the person's OWN sign-in file, which may be a link.
- `UnitWrittenFile.Walk` lists a folder without following a link and without opening anything, counting every entry it sees; `Bounded` is the time bound.
- Users: `SignInCopy.TokensOf` and `ExpiryOfFile`, `AgyGuardRecords.Read`, `CodexTurnCheck` (rollouts), `CodexSessions.Clear`, `CodexCoderVendor.CollectLaunch` (`report.txt`), `DiskWorkFolder.Read` (the worktree's toolchain file; the new `WorkFile.NotRegular` case).
- `ICoderVendor.HostReadEntries(job)` names the entries (with a size limit) in the folders the vendor's unit can write and the host reads after a turn (the sign-in copy; for codex also the report file). `CoderTurnCheck.Stop` asks them after the vendor's own check of the stream: a FIFO, a link or a file that is too big is `coder-boundary`. The whole check runs under one fixed limit, `CoderTurnCheck.CheckBudget` (30 s), and a check that does not finish is `coder-boundary`.
- The worktree's toolchain file is asked in `CoderChecks` twice per round, before (the coder's turn left it) and after (a check of this round left it); a non-regular entry, or one the disk refuses, makes the round `tree_changed`: the job ends `checks-changed-tree`.

*[2026-11-27, epoch 3 E3: the model a claude launch is told, in ONE place — the port of PR #1065 to the v2 branch.]* `Reviewers/ClaudeModels.cs` (static) is where every claude `--model` is built, and every road calls it:
`ClaudeRuntime.Build` (the reviewer), `ClaudeConsultant.Options` (the stuck consultant and the question consultant, so also the read-only role jobs — scout, judge, BA, which launch through `ClaudeConsultant`) and
`ClaudeCoderVendor.Model` in `CoderVendors.cs` (the claude coder's fresh and resumed argv; `ClaudeConsultant.Coder` takes its argv from that seam). Why: the scout, judge, BA, reviewer and consultants run
`--permission-mode plan`, and claude CLI 2.1.332 maps the bare alias `haiku` to Sonnet in plan mode (a full id is not mapped), so a route entry `haiku` ran and was billed as Sonnet (the v2 paid proof s8 t3 of 2026-11-27).
`ClaudeModels.Sent` rewrites exactly that alias (case-insensitive, trimmed) to `HaikuId = "claude-haiku-5-5"` and sends every other value as written (`opusplan` too: in plan mode it runs Opus, as its name says). The coder runs in
`acceptEdits`, where the alias was not measured to be mapped; it is rewritten too, for one rule. The id is the model the alias runs OUTSIDE plan mode (the session file of the v2 coder job r20261126012559-2183e184) and the newest Haiku in
`shared/model-display-vectors.json` (a test fails when a newer one is listed there). It is also in `claude.verifiedIds` of `shared/role-model-names.json` (source: `research/RESULTS_haiku_alias_in_plan_mode.md` and that session),
so the router accepts it. The measurement is `research/RESULTS_haiku_alias_in_plan_mode.md`; the correction of the cause in the paid proof is the "Cause found" part of `v2/epoch-3/e3-roles-complete/RESULTS_roles_proof.md`.

- **What answered is kept.** `ClaudeRuntime.AnsweredModel` (new on `IReviewerRuntime`, default empty) is the keys of the CLI result's `modelUsage`, comma-joined in the order the CLI wrote them — the keys `Aggregate` sums over and used to drop.
  `ReviewerExecutor` puts it on `ReviewerLaunch.AnsweredModel` for an answered launch and a failed one (a run billed and then refused names its models too). A role job keeps it as `answeredModel` in the attempt record of `job.json`
  (`RoleAttempt.AnsweredModel`, each id once over the attempt's turns) and on the usage ledger line (`UsageEntry.AnsweredModel`, trailing and defaulted: an older line has none); the ledger's `model` stays what was asked. A coder's fix turns
  write their own ledger lines through the same `RoleFailover.RecordLedger`, so they carry it too.
- **The family-mismatch warning.** `ClaudeRuntime.NotApplied` calls `ClaudeModels.Mismatch(asked, stdOut)`: one sentence only when the asked value is a known family (`ModelFamily.OfRequested`, so `opusplan`, an empty model and a non-claude id
  say nothing) AND every answering model's family is known AND none is the asked family — so a gateway's own id beside a known helper says nothing, unless the asked family is among the answers. It never throws. A role job keeps the sentence on its
  attempt (`RoleAttempt.Mismatch`) and, when that attempt is the one that ends the job, `RoleWarnings.Added` (in `RoleRunner.RunWorkAsync`, one place for every role) puts it in the result envelope as
  `"warnings":[{"code":"model-mismatch","text":"…"}]` — the key is absent when there is nothing to warn about, the job still succeeds (the answer was valid and paid for), and a failed job that leaves a result (a coder's evidence) carries it too.
  A mismatch of an attempt that failed over stays on that attempt's record and is not on the next model's envelope. A fix turn's mismatch is not in the envelope (its answered model is on its ledger line).
- **A structural scan keeps it the one place.** `AClaudeModelIsBuiltOnlyInClaudeModelsTests` reads every non-test `.cs` under `src_mcp` that is claude launch code (file name starts with `Claude`, or names `"--permission-mode"`) and fails when
  one other than `ClaudeModels.cs` holds `"--model"`; a companion finds the sanctioned construction, one writes a violating file in a temp folder and sees it flagged. `src_bench/CoaiBench/Judging/Judge.cs` builds its own plan-mode
  `--model` (a separate project, no reference to the runners): the one named exception, held to the file by a test, and a follow-up. `ModelFamily` moved from `src_mcp/src/Store/` to `src_mcp/core/Authors/` for this.
- Tests: `AClaudePlanLaunchNeverSendsTheHaikuAliasTests` (argv for the reviewer, both consultant shapes and the question consultant; the list test; the mismatch cases through `NotApplied` and `ReviewerExecutor`),
  `AClaudeRoleJobNeverRunsTheHaikuAliasTests` (a scout, a judge and the BA's failover road through FakeCli: argv, `answeredModel` in the attempt and the ledger, the `model-mismatch` warning, the gateway case; the claude coder's fresh and
  resumed argv), `AClaudeModelIsBuiltOnlyInClaudeModelsTests`.

## `ChecksAtBase.ResolveCommitsAsync` — the toolchain of two commits, with nothing run (2026-12-01, epoch 3 E4 s7 t1)

`runners/Toolchain/ChecksAtBase.cs` gets one public method for `coai-mcp --validate-toolchain`: `ResolveCommitsAsync(repository, baseSha, headSha)` reads the toolchain file at both commits and the manifests of both (`ManifestsAtCommit`) from the objects of `repository` through the hardened reads of `GitHistory.ForChecks()`, decides with `ToolchainResolve`, and answers the resolution and what the head did to the file (`ToolchainChange`). It is the same resolving a coder job's round does — `RunCoderJobCoreAsync`, `ResolveForFormatAsync` and this method share one private `ResolveAsync(file, baseFile, mainCheckout, baseSha, headSha)` — and it starts no step, makes no worktree and needs no `BoundaryJob`. A file or a commit that cannot be read is a refusal that names the trouble, never "no file". `src/ValidateToolchainMode.cs` (internal, a reader; `Program.Startup.ValidateToolchain`) parses the arguments, checks the folder, the repository and both commits (forty hex characters; an id that is not one never reaches git), asks `StepPlan.Of` for the steps and writes ONE JSON object; the only processes it starts are read-only `git` (`rev-parse`, `cat-file -e`, `ls-tree`, `show`, `diff-tree`). Exit 0 resolved, 1 `not_configured` or `toolchain_refused`, 65 a wrong argument, a folder that is not a repository or a commit that is not in it, 74 git did not answer; never 64. Tests: `TheValidateToolchainModeTests` (real git, a launcher that writes down every process, the working tree changed behind the mode's back), `AReaderModeNeverMakesTheDataDirectoryTests` (a row), `StageRulesTests` (`.agents/PROJECT.md` names the mode).

## What runs now: the slot folder, the broker and the candidate's git (2026-12-02, v2 epoch 3 E5 — `v2/epoch-3/e5-work-scheduler/SPEC.md` sections C and E)

- **`runners/Slots/`.** `SlotDirectory` finds and judges the one folder of the host (`COAI_SLOTS_DIR`, else `/var/lib/coai/slots` when it is there, else the user's `$XDG_STATE_HOME/coai/slots`, made 0700). It holds `heavy-0` to `heavy-2`, `slots.lock` and `reservations.json`, and nothing else is made. Nothing in it is trusted: a link is never followed, each file is opened with no-follow and must be a regular file with a link count of 1, a mode that others may not write, and the right owner. `SlotLedger` is the strict reader of the ledger (64 KiB at most, no member that is not named, no path or command taken from it; a text it cannot decode is a refusal and never an exception). `SlotBroker` takes a slot and its reservation in one step under `slots.lock` (drop the entries of dead holders, take a free slot file, test the memory, write the entry by a temporary file and a rename); a holder is alive only when its `flock` is held, so a killed holder frees its slot at once. `MemInfo` is `MemAvailable` behind a seam. A coder job holds a slot from before its worktree is made to its end (`HeavyRoles`); a round of checks of a run holds one for the round.
- **`runners/Worktrees/Candidate*.cs`.** `CandidateGit` is coai's git on the object store of the main repository: the candidate (`merge-tree --write-tree`, then `commit-tree`, with coai's identity and the trailers `Coai-Task`, `Coai-Job`, `Coai-Work`), the list of merged tasks from the first-parent trailers, and `AdvanceAsync`, the ONE function that writes a ref (`update-ref --no-deref <ref> <new> <old>`, only `refs/heads/work/` and `refs/heads/coder/`, the old value always named, never a force; a work ref only forward; a branch that a worktree has checked out is refused; a ref that moved is `Stale`). No hook, no merge driver, no filter, no attribute of the head and no lazy fetch takes part (the flags and the environment are in `CandidateTreeGit`); a merge driver the configuration defines refuses the merge. `CandidateWorktree` makes and removes the tree a round of checks runs in (a live mark held with `flock`, so the sweep leaves the tree of a run that is alive). `CandidateTreeGit` is the door of git INSIDE a candidate's tree and the walk that must come before it (no `.git` entry below the root, a gitlink no mount covers is refused).
- **Where the scans are.** `TheWorkCodeStartsNothingItselfTests` holds that these files, and `src/Server/Work`, start no process by themselves, spell `update-ref` once (inside `AdvanceAsync`) and read the environment only through the settings road.
