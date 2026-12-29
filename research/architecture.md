# ConnectOtherAIs — architecture

> The system **as it is**. All six epics shipped on 2026-08-31: the server runs the loop from any MCP client and the
> extension installs it. **From 2026-11-22 (v2, epoch 1 E1) the gate has four outcomes and never waits for a person** —
> `proceed`, `revise`, `good_enough`, `not_reviewed`; there is no held gate, no escalation card and no `ask_human` wait
> (`ask_human` stays registered and answers `ask_in_conversation`) — and a data folder an older build wrote is migrated
> by `coai-mcp --migrate-v2` and by the first start of a v2 server. See *v2: four outcomes, and the migration* below and
> [module_server.md](module_server.md). Sections that describe the escalation loopback, cards, `call_human` or
> `ask_human` waiting are marked *Superseded in v2* and kept as history.

## What this is

A multi-model review gate. The main AI writes the plan and the code; secondary vendor CLIs review
both in rounds until the de-duplicated count of blocking+major findings drops under a threshold, or the rounds are
spent and the agent takes what is true (`good_enough`; v1 escalated to a person here). Design record: [PLAN_connect_other_ais.md](PLAN_connect_other_ais.md)
until implemented, then promoted here.

## Containers

The optional [security lane](module_security_lane.md) adds provider/prompt pairs to existing code
and feature rounds. It reuses runtime scheduling and committed source resolution, applies a
reproduction cap before deduplication, and carries security evidence through the session, SQLite
and extension. It introduces no separate stage or ordinary-role flag. Local coverage is explicitly
unverified, and a lane answer cannot substitute for a failed ordinary reviewer.

```mermaid
C4Container
  title ConnectOtherAIs — containers
  Person(dev, "Developer")
  System_Boundary(coai, "ConnectOtherAIs") {
    Container(ext, "VS Code extension", "TypeScript", "Settings, rounds view, install button (its escalation modal has no card to show since v2)")
    Container(mcp, "coai-mcp", "C# Native AOT, stdio", "Round state machine, CLI fan-out, finding normalisation, verdict")
    Container(srv, "coai-server", "C# Native AOT, HTTPS", "The Team server: company sign-in, sessions, the vendor allowlist, the account slots and the review queue on one VM")
  }
  System_Ext(main, "Main AI (Claude Code or Codex)", "Writes the plan and the code")
  System_Ext(codex, "codex exec", "Reviewer CLI")
  System_Ext(gem, "agy (Antigravity)", "Reviewer CLI")
  System_Ext(creds, "CredsForDevs", "config entry holding vendor keys")
  System_Ext(api, "OpenAI-compatible API", "a hosted model with no CLI — xAI, Qwen, any /v1 endpoint")
  System_Ext(kimi, "kimi acp (Kimi Code)", "Reviewer, consultant and question-row CLI over ACP on stdio — Windows and WSL2, the person's own Kimi Code sign-in, reached by a junction (Windows) or a symlink (WSL2) from a coai-owned home")
  System_Ext(vibe, "vibe (Mistral Vibe)", "Reviewer and consultant CLI — the Python CLI, on Windows and on a WSL2 host (E2, 2026-10-16; a native Linux host is refused), the person's own Mistral sign-in (the OS keyring on Windows; on WSL2 a link from the owned home into ~/.vibe/.env)")
  Rel(main, mcp, "MCP tools over stdio")
  Rel(mcp, api, "--ask-api child: POST /chat/completions (one JSON, or SSE when the row streams), Bearer key from the vault via ENV")
  Rel(mcp, kimi, "--ask-acp child (started by KimiRuntime in a built environment) runs it as the ACP CLIENT: every permission refused, reads served only inside the working folder, in a coai-owned home under the sign-in's tree hold")
  Rel(mcp, codex, "spawn, read-only sandbox")
  Rel(mcp, vibe, "spawn in a sanitised snapshot (the round's, the conversation's, a question row's), a built environment and a coai-owned home checked before every launch")
  Rel(mcp, codex, "consult — one turn in the LIVE checkout, read-only, resumable")
  Rel(mcp, gem, "spawn as the coai-reader agent (tools: view_file), plan mode, from the read-only folder")
  Rel(gem, mcp, "--agy-hook child before every tool call: allow view_file or read_file only inside the granted roots and outside the coai folder (agy 1.5.9), deny the rest")
  Rel(mcp, creds, "creds --help probe, then creds config - with the key on stdin, once per start, in the background")
  Rel(mcp, ext, "files the extension watches: settings, round events, consultations, server notices")
  Rel(dev, ext, "configures")
  Rel(ext, srv, "Microsoft sign-in, then a session token; and a CHAT turn, as a job with no role")
  Rel(ext, codex, "spawn — a CHAT, in an empty directory of its own")
  Rel(ext, gem, "spawn — a CHAT, in an empty directory of its own")
  Rel(ext, mcp, "writes the Team server token file the shim reads")
  Rel(ext, mcp, "one-shot spawns: --providers, --log, --round-counts, --round-counts-merged (the other store's snapshot file, never its database), --backfill-authors (an operator's verified, one-time writer, never the extension), --findings, --findings-many, --pairs-json, --real-method, --file-at, --tree-at, --trees, --tree-remove, --close-consult, --cadence, --consultants and --check-consultant (served since epic 4, spawned by the Consultant tab from epic 5)")
  Rel(mcp, srv, "a review, when the reviewer is a Team server's")
  Rel(mcp, srv, "and first: which review roles do you run?")
  Rel(ext, srv, "the same question, for the panel's own picture")
  Rel(ext, srv, "an admin's company usage per window, and who has signed in — only while the Team server tab is in front")
  Rel(srv, codex, "spawn, one signed-in account per slot — and, after each codex job inside that slot's lease, a contained app-server read of the account's own gauge (story 6.1a)")
  Rel(gem, srv, "--agy-hook child, for an agy reviewer the server started: a reader is allowed only inside the job's granted roots")
```

### A Team server says which roles it runs, and both clients ask (2026-09-13)

`/api/catalog` carries `roles` and `allowAnyRole` — the roles that server accepts, which is the five
it ships with plus whatever its operator put in `Coai:ExtraRoles`. Both clients read it
INDEPENDENTLY: `RemoteRoles` in coai-mcp and `serverRoles.ts` in the extension. That duplication is
deliberate and is the same argument `RemoteCatalog` already carries — these are binaries that ship
separately, and a client that could only parse the catalog it was compiled beside would need
updating in lockstep with every server.

**The answer has THREE states, not two**, and that is the part worth knowing at this level: a server
that ANSWERED without the field, and one that could not be REACHED, both leave a client without a
list. The fallback is identical — the five that ship, which every Team server has always run — but
only one of them can honestly say why a role was left out, so a network blip never masquerades as an
out-of-date server. An empty list means the same as an absent one: a server that has the field always
accepts at least five, so `[]` can only be a bug.

**coai-mcp asks before it assembles a round**, because assembling one is synchronous and cannot. The
panel probes constantly while it is open, but the panel is the EXTENSION and coai-mcp is a separate
process with a separate cache — nothing guarantees the one building the round has ever asked.

### An admin sees who spent what (2026-10-10, [../todo/PLAN_team_usage_by_person.md](../todo/PLAN_team_usage_by_person.md))

Two crossings changed between the extension and the Team server, both read-only and both admin-only:

- `GET /api/usage?scope=company` was already on the wire and nothing asked for it (the spending tab's
  *Company* toggle was dead). The Review rounds page's **Team server** tab now asks for it per window,
  and the answer gained two additive fields — `models[]` under every vendor total (both scopes) and,
  for company only, a dense 30-day `daily` series read in the same ledger scan. An older client ignores
  both; an older server lacks `daily`, which is how the tab knows to say *needs Team server ≥ 0.11.0*.
- `GET /api/people` is new: email, display name and last-used time of everyone with an unexpired
  session in an allowed domain — three fields, never a token or an expiry. The admin decision is the
  same one `/api/usage` makes for company scope.
- **The server counts rounds (2026-10-11, stories 5.1–5.2 of
  [PLAN_every_round_is_counted.md](PLAN_every_round_is_counted.md)).** Every vendor total gains the
  round counts (additive), and a company request from the tab also sends `windows=5h,24h,week`, answered as a trailing
  `windows[]` from the same scan. An older server ignores the parameter and answers 200 without the key — the tab reads
  that SHAPE as *count unavailable*, never 0. The seam suite reads the real server through the extension's own parser.

**Who asks, and when, is the extension's decision and it is deliberately narrow.** One host-side cache
(`teamUsageCache.ts`, keyed by server, scope and window) is the only requester; a page model
(`teamTabHost.ts`) lets it ask for company figures only while a Review rounds page is in FRONT and
showing that server's tab — a closed or hidden page stops it — because every company request makes the
server parse its whole ledger. A refusal (401/403), a demotion, a sign-out or a removal evicts that
server's company figures and repaints the page, so an ex-admin keeps no colleague's spending on screen.

On the server, sessions became a listed thing, so the hourly `SessionSweeper` now retires expired
session files — and deletes only what it has READ and judged, keeping a file it could not read this
time, because a stress test showed the old startup-only sweep's logic deleting a live session on a
transient read failure.

## A reviewer with no CLI, and an outline of code nobody sends (2026-09-25)

Epic 1 of [../todo/PLAN_feature_review.md](../todo/PLAN_feature_review.md) — the groundwork for a
fourth gate that reviews a whole FEATURE — changed three things that cross the containers:

- **A sixth runtime, `api`.** A reviewer row whose runtime is `api` runs as a child of coai-mcp itself
  (`--ask-api`), POSTing to an OpenAI-compatible `/chat/completions` with a `Bearer` key the vault
  holds under the row's id. The key reaches the child only through its ENVIRONMENT (`COAI_API_KEY`),
  never argv, and the answer is streamed against an 8 MiB ceiling. Request shapes are data
  (`shared/api-dialects.json`, read by both halves); vendor dialects are added only from a measured
  answer (`--probe-api`, which prints an allowlist and redacts vendor text). It is a MACHINE-ONLY
  runtime, like `local`: `MachineOnlyRuntimes` is subtracted from what the Team server accepts, so a
  Team server never takes a key it has nowhere to keep.
  *Since S3.6/S3.7 (2026-09-26):* a row may read a key filed under ANOTHER name (`key` on the wire, so
  `qwen-2` reads `qwen`); `--providers` reports the vault's key NAMES (`vaultKeyNames`, `vaultRead` —
  never a value), which the panel offers as `!name` reviewers; and an `api` row carries its price
  (`price` on the wire, from the panel's lookup, a typed rate winning), which rides on the reviewer's
  invocation so the PARENT prices each turn from the shim's raw token line — `costUsd` in the ledger, or
  `no price set`, never $0 (it first travelled to the child as `--price-*` flags; epic 3's code round moved
  the arithmetic up). `KeyVault` also finds `creds` in the CredsForDevs extension's folder after PATH.
  A call that ended before its vendor reported usage — killed, cancelled, a dropped `api` connection — is
  `usage not captured` on the ledger line, the round record `status` returns, the audit and the rounds log,
  never 0 tokens or $0 (`Usage.NotCaptured`, 2026-09-27).
  *Since the reviewer-models measurement (2026-09-26, [RESULTS_feature_reviewer_models.md](RESULTS_feature_reviewer_models.md)):*
  a dialect row also names a cache-routing header (`x-grok-conv-id` — each reviewer's conversation key
  travels on every turn, and xAI then serves turn 2 from turn 1's cache), vendor fields no standard name
  spells (`extraBody`), and a ceiling floor; the shim reads `finish_reason` and never hands the executor a
  fragment; a billed call that failed keeps its tokens through executor and ledger; and xAI's reasoning
  tokens are billed as the output they are.
  *Since S3.8 (2026-09-27):* each vendor is a module behind `IApiVendor` that declares what it can be told
  and what calibration settled; `--providers` reports it per `api` row (`api`: capabilities, defaults,
  effective, refusal, note), the panel draws the row's thinking switch, effort dropdown and review limit
  from that report alone, and the row carries `effort` / `thinking` / `reviewMinutes` on the wire only when
  they differ from the default — held back for a server known to be older than 0.40.0, which ignores them
  ([module_extension.md](module_extension.md), *An api reviewer's own settings on its card*).
  *Since [PLAN_api_streaming.md](PLAN_api_streaming.md) (2026-10-06):* an `api` row may ask for its answer
  as a STREAM. The switch is drawn only on the NEW Settings page's model card; the row's `stream` crosses
  `COAI_VENDORS` only to a binary whose `--features` lists `apiStream`, reaches all three launch places (review,
  consult, question consult) through `ReviewerSettings.WithApi`, and becomes the child's `--stream on`. The child
  then asks for `stream_options.include_usage`, reads a `text/event-stream` answer event by event (a gateway that
  answers one JSON is read whole, as before), keeps every ceiling (the assembled answer, one line, one event), and
  prints the usage line FIRST however the stream ended — the last usage seen, or `notCaptured`. The line carries
  `"streamed":true` only when a stream was read, so a ✓ Check of the row records `streamed` / `not-streamed` and the
  card says when the switch did nothing (a gateway that ignored it, or an older coai-mcp reached through
  `executablePath`).
  *Since [PLAN_fast_mode.md](PLAN_fast_mode.md) (2026-10-07, PR #693):* a CLI row has a three-state **fast mode**
  — Off (the default: the standard tier, whatever the CLI's own config says), On, or As the CLI is set — drawn only
  on the new page's model card, and only for a row whose runtime and model have a tier. Which do is DATA, read by
  both halves: the `fastMode` block of `shared/feature-availability.json` (codex: every model; claude: the Opus
  family), generated into `fastMode.generated.ts` for the extension; a seam leg asks both halves the same rows. The
  row's `fast` crosses `COAI_VENDORS` only to a binary listing `fastMode`, and reaches every launch of the row —
  reviewer, consultant, question row — as codex's `-c service_tier=default|fast` or claude's one-key `--settings`
  file; the chat applies the same rule with its own file. `--providers` reports the REQUESTED state; what the
  vendor grants is the vendor's (a claude account without usage credits holds On off).
  *Since [PLAN_codex_tier_floor.md](PLAN_codex_tier_floor.md) (2026-10-07):* what codex is told also depends on
  the INSTALLED release — codex 0.110–0.130 refuse `service_tier=default` at config load
  ([measured](RESULTS_codex_service_tier_versions_2026-10-07.md)), so an Off row there is sent no tier. The refusing
  range is data (the codex `fastMode` row's `refusesStandard`, checked by both halves). Every launch path asks the
  installed codex first (`CodexTierSupport.ProbeAsync`, `codex --version`, never cached): a review round once per
  codex executable before `RosterBuilder.BuildWork`, whose `codexTiers` is a REQUIRED argument so no stage can skip it;
  a consultation and the consultant check through `CodexConsultant.PrepareAsync`; a codex question row in its own
  turn. `--providers` says beside the row when its release cannot be told the standard tier.
- **The settings file now depends on the installed server's version.** An older coai-mcp turns a
  runtime it does not know into `codex` WITH the row's base URL — a Grok row would ride the Codex CLI
  against xAI's endpoint under its own name. So the extension threads the installed server version
  into the writer and SUPPRESSES `api` rows from `COAI_VENDORS` below `API_RUNTIME_SINCE`
  (`apiRuntime.ts`); disabling them in the card alone would not reach a server that reads the file.
- **An outline, not code.** `ISourceOutliner` (core) and `TreeSitterOutliner` (normalizer) turn a C#,
  TS, TSX, JS, Rust, PHP or Python file into signatures without bodies — for a reviewer that is sent
  no checkout and asks for source by name through the `sourceRequests` field of
  `FindingSchema.FeatureJson`. It is deliberately a second language set beside the defect corpus's
  `SourceLanguage`, which is a trust boundary `coai-bugs` parses; widening that one would have changed
  what the collector uploads.

Also in force from this epic: every stage answers by name from one table (`core/Rounds/Stages.cs`),
and a round's number comes from the journal, so a later round no longer overwrites an earlier one's
row in the log. See [module_core.md](module_core.md), [module_runners.md](module_runners.md),
[module_server.md](module_server.md) and [module_extension.md](module_extension.md).

**Epic 2, story 1 (2026-09-26): the fourth stage exists, and no tool reaches it yet.**
`Stage.FeatureReview` has its row, its bucket (`feature:code`), its shipped role in the seed and its
own session — keyed by the PLAN under the branch `:feature`, which no git ref can spell — and it is
the first stage whose round with nobody to ask is RECORDED as `skipped` with its reason rather than
refused (D1): the gate is opt-in per vendor, so nobody ticked is the ordinary state, and a skip does
not block. Three things cross the containers here. The seed's new role does NOT enter the Team
server's catalog: `AcceptedRoles` seeds the built-ins by stage and refuses the feature role by name,
even under `AllowAny`, because the box runs no feature review in this version (D10). Schema step 16
(`rounds.note`) is read by `--log` through the `pragma_table_info` ladder, and the released binary
was measured over a migrated database rather than argued about (`module_server.md`, the plan's
§4.13). And the panel took only what the seed forces — a fourth group, a fourth tab, the code roles
counted by bucket; the tool (S2.2, below), the vendor tick and the log's rendering of a skipped round
(S3.3, *Four gates, not three*) came later.

**Epic 2, story 2 (2026-09-26): `review_feature` — the eleventh tool reaches the fourth stage.** A
caller at the end of a plan of three or more epics sends the plan's path, the base before the first
epic, the epics and its own lessons; `FeatureStage` refuses what it can before any I/O, resolves the
checkout's HEAD once, and runs ONE round through the same engine: the plan, the epics and lessons fenced
as claims, the gate's history of the work, the rules at the full budget, and an outline of every changed
file with the changed members' hunks — which now get a third of the 168 KB first, so a wide feature is no
longer reviewed from its outline alone (the S8 notices: 0 → 302 hunks). Credential-shaped files are
withheld from the pack and every file's content is redacted, as the source resolver already did. A plan
of fewer epics, or nobody ticked, is a recorded skip that does not block; every reviewer failing
ends as `good_enough` after one retry (`not_reviewed` when nobody answered). `resolve` and `status` find the review by its plan (`feature`). Nothing
crosses a new container: no Team server, no extension surface (the vendor tick, the log's skipped row and
the snippet came in S3.3 — *Four gates, not three*, below). See [module_server.md](module_server.md), [module_core.md](module_core.md),
[module_runners.md](module_runners.md) and [module_tests.md](module_tests.md).

**Epic 3, story 2 (2026-09-26): a feature reviewer that asks for source is served it and asked again.**
One reviewer, one conversation, one terminal outcome: the scheduler holds the reviewer's slot across its
turns and asks a continuation seam (`IReviewerContinuation`, `ReviewerWork.Continue`) after each answered
turn whether there is a next one; the feature stage's continuation serves the `sourceRequests` through
the round's ONE `SourceResolver` (S3.1, now wired) and hands back the next turn — the base prompt byte
for byte with a tail appended (D25: previous findings compact, the requests, the served code fenced with
its path, lines and commit, the refusals, FINAL on the last turn) and a repair composed from that turn's
own prompt. Up to three follow-ups (`COAI_FEATURE_SOURCE_FOLLOWUPS`; 0 is single-turn, the requests
recorded on the note), each turn under its own reviewer timeout and the conversation under
`timeout × (1 + follow-ups)`, which is also what the round's deadline is derived from. Only the last
turn's answer counts; a failed later turn is a failed reviewer; every turn's usage is kept on the
outcome's base and written as one ledger line per turn, with the vendor's cached-token count so the
first live run measures whether the resent prefix is cached. What crosses containers: the mcp binary's
`--ask-api` line gained `tokensCached`, the ledger line gained `tokensCached` (trailing; the extension's
reader coerces an absent number to zero), and the extension's help mirror of `feature-review.md` was
regenerated. The tool description's source sentence changed; its round wording did not (S3.4).

## Four gates, not three (2026-09-26)

The fourth gate is `review_feature`, and it is the only one that looks at a WHOLE piece of work.
Every other round sees a slice: a plan, one epic's diff, one document. A plan of three or more epics
was therefore released having only ever been reviewed epic by epic, and nobody asked whether the
seams between the epics held, or whether what shipped is what the plan asked for. The feature gate is
called ONCE, at the very end — every epic built, their pull requests possibly merged already — and
before the release. It is additional to the per-epic gates, never instead of them.

```mermaid
flowchart LR
  plan["review_plan<br/>the plan, once"] --> code["review_code<br/>per epic, per branch"]
  code -->|"the next epic"| code
  code -->|"every epic built,<br/>plan of 3+ epics"| feature["review_feature<br/>the whole feature, once"]
  feature -->|"proceed, or skipped"| release["release"]
  document["review_document<br/>a document; beside the others"]
```

**Where it sits, and what it is not.** It is not a bigger code round: the reviewer is sent no
checkout. It gets the plan, the implementer's epics and lessons (fenced as claims), the gate's own
history of this work, the project's rules, and an OUTLINE of every changed file at HEAD — signatures,
no bodies, changed members marked, with the changed members' hunks. Its session is keyed by the
PLAN's repository-relative path under the branch `:feature`, so it needs no `open`, and the head it
reviews moves as fix pull requests land. A plan of fewer epics, nobody ticked for features, or the
stage switched off is a recorded `skipped` round that does NOT block; a reviewer failing buys one retry, then `good_enough` (`not_reviewed` when nobody answered).

What crosses the containers:

- **`coai-mcp`** has `Stage.FeatureReview`, `FeatureStage` behind the eleventh tool, schema step 16
  (`rounds.note`, which is where a skip's reason is written) and the feature finding schema, whose
  `sourceRequests` a reviewer may fill — served from git at the pinned head in up to three follow-up turns (S3.2).
  See [module_server.md](module_server.md), [module_core.md](module_core.md) and
  [module_runners.md](module_runners.md).
- **The settings file** carries one new field, `"feature": true` on a vendor row of `COAI_VENDORS`.
  Absent is NO, unlike the plan and code ticks: the gate is opt-in per vendor, and a file written
  before the stage existed ticks nobody.
- **The extension** writes that field from a fourth switch on each vendor card, *reviews features*.
  It holds the tick OUT of the file for an installed server older than `FEATURE_SINCE` (the row still
  crosses, so the vendor keeps reviewing plans and code) and never writes it on a Team-server row. The
  rounds log draws a skip as its own neutral state, *skipped — did not block*, with the reason; the
  snippet gained a fifth half (`coai-feature` v1, artefact v13) that tells an AI when to call the tool. On
  2026-10-09 that half moved into the shared conventions as `coai-feature` v3 (#730), and a sixth arrived beside
  it, `coai-question` v1 (ask the consultants before the person): every half is a mounted rule now
  (artefact v17).
  See [module_extension.md](module_extension.md).
- **The Team server runs no feature review** in this version (D10 of the plan). `AcceptedRoles`
  refuses the feature role by name, even under `AllowAny`, and the client never sends one to a remote
  row, so that refusal is the second line rather than the first.

**Both halves were measured against the RELEASED other half**, because a person updates one half at a
time (`.agents/PROJECT.md`). Against the released `coai-mcp` 0.38.0, which has no feature stage: it
reads a vendor list carrying the tick whole — through the settings file, the client's env block and
over MCP — and ignores the field. Against the released extension 0.56.3: it keeps every vendor row
this build stored and drops the tick on its next save (so a rollback forgets the ticks; the old code
cannot be changed), parses the session file and `--log` this server writes, and its rounds-log page,
bundled and run, draws a skipped feature round under its raw stage name with the `done` badge. The
snippet is read as behind on exactly the feature half by this build, and as NEWER by the released
one, which says keep it. The checks are `src_vs_code/scripts/live-feature-schema-compat.mjs` and
`live-feature-vendor-compat.mjs` ([module_tests.md](module_tests.md)); the rows, dated, are in the
plan's §4.13 and §6.

## Three gates, not two (2026-09-13)

The gate had two stages, both about code: `review_plan` over a plan document and `review_code` over a
branch diff. It has three. `review_document` reviews a DOCUMENT — a specification, a policy, a
proposal — and it is what the fifth plan of the role series was built towards: the person who asked
for a person-defined review role is a manager whose work product is not a diff.

What changed across the containers:

- **`coai-mcp`** gained `Stage.DocumentReview`, a round roster selected by BUCKET
  (`stage × programmingTask`) rather than by stage, and a session keyed by the DOCUMENT rather than
  by the branch — `SessionKey` has a third segment, absent for every code session, so nothing
  already on disk moved. See [module_server.md](module_server.md) and
  [module_core.md](module_core.md).
- **The wire** gained four categories a document finding can use — `clarity`, `completeness`,
  `consistency`, `feasibility` — and `notes`, one non-gating prose field per reviewer, which is where
  a summary comes back. One schema, one enum: a document round may still answer `security`, and a
  code round may still answer `clarity`.
- **The extension** groups roles by bucket in three places that used to discriminate by "plan and
  everything else", and counts the five-active limit per bucket, which is what the server had always
  done.
- **The Team server took documents in plan 5** (2026-09-14,
  [PLAN_team_server_reviews_documents.md](PLAN_team_server_reviews_documents.md)) — and needed no
  code to ACCEPT one. `AcceptedRoles` seeds itself from the shipped catalog, so the box accepts both
  document roles the next time it is compiled, and the document travels inside the prompt exactly as
  a plan does: no new wire field, no upload, no artefact store there. What plan 5 built is the
  CONSENT — a third vendor switch whose absent value is the plan tick for a reviewer on this machine
  and NO for a Team server — a bound on the prompt at the server rather than only at the client, and
  a clause on a document round naming the servers that received it.

**Where a document may go.** It is read from inside the repository the session was opened for and
nowhere else: `DocumentReader.Canonical` walks the path root-down, re-resolving after every step, and
refuses anything outside. That confinement is a security boundary rather than a tidiness one — the
tool reads a file and ships its contents to other vendors' models, so an unrestricted path would have
been an exfiltration primitive with a friendly name. It bounds which FILE may be reviewed and says
nothing about where the review runs; plan 5 is the decision about that, and it is a person's to make
per vendor rather than one this product takes for them.

## Many servers on one machine: the start and the idle beat cost nothing the client waits for (2026-10-06)

Every editor session starts its own stdio `coai-mcp`, so a machine runs several at once — seven in WSL on
2026-10-06, all on one data directory. Two things that were cheap for one server were not for seven
([RESULTS_idle_cpu_and_slow_start.md](RESULTS_idle_cpu_and_slow_start.md)): the one-minute beat re-read every session
file per question card (20–54 % of a core per idle server), and the start read the vault and ran every startup sweep
before answering `initialize` (19–32 s in the logs, 30–62 s reproduced on a copy of the data, against Claude Code's 30 s connect budget — a restart storm). Since then the
transport starts first and the slow half runs in the background (`StartingHost`), the beat reads nothing when nothing
is due, and the consultants survey that every start wrote for the other side is taken once per window per identity —
build, side, settings and client environment — for every server on the data directory (`ConsultantsSurveyClaim`). No wire or file a client reads changed; a `.claim` file is new in
`consultations/health/` and the extension does not read it. Details: [module_server.md](module_server.md), *A start
answers `initialize` at once*.

## v2: four outcomes, and the migration of what v1 left (2026-11-22, epoch 1 E1)

**The gate never waits for a person.** A round ends as `proceed`, `revise`, `good_enough` or `not_reviewed`; the round machine has no hold, `ask_human` is a stub that
answers `ask_in_conversation`, no card is written, and the settings that chose a policy (`COAI_ON_EXHAUSTED`, `COAI_ESCALATION_MINUTES`, `COAI_ESCALATION_SECONDS`) are removed.
Where v1 called a person, v2 ends the round: nobody answered is `not_reviewed`, rounds spent is `good_enough` ([module_core.md](module_core.md), *v2: four outcomes*; [module_server.md](module_server.md),
*v2: the gate has four outcomes and never waits*).

**The migration of an older data folder** crosses the containers only through files, as every other seam here does:

```mermaid
flowchart LR
  v1["data folder of a v1 build<br/>held sessions · open cards · qphase/ cadence/ · settings keys"] --> mig["coai-mcp<br/>--migrate-v2 [--apply]<br/>or the first start of a v2 build"]
  mig --> sess["sessions/: hold left, note 'good_enough — converted…'"]
  mig --> cards["escalations/archive/: open cards withdrawn_v2"]
  mig --> arch["migrations/v1-archive/: qphase, cadence"]
  mig --> set["settings.v1-removed.json: the removed keys"]
  mig --> notice["server-notices.jsonl: v2-converted-answered-hold"]
  mig --> marker["migrations/v2.done + v2.journal"]
  notice --> ext["VS Code extension: shows the server notice"]
  load["a load of a still-held session"] --> sess
```

- **Three doors, one conversion.** The one-shot `--migrate-v2` (dry run by default, `--apply` writes), the automatic run at the start of a v2 server (major version ≥ 2, marker absent or made by other
  tables) with a sweep of late v1 cards at every v2 start, and the convert-on-load of a session that is still held when it is read. All three call the same functions, so a session converted by a
  client request and one converted by the migration are the same bytes.
- **Restart-safe by construction.** Every step is decided from the object, never from the journal; a kill at any boundary is resumed by reading the objects; the marker is written only when nothing was
  deferred and nothing was unreadable; one lease file (`claims/migrate-v2.lease`, an OS lock the kernel releases on a kill) keeps two migrations apart.
- **A person's unapplied answer is announced first.** A held session whose card a person had answered becomes `good_enough` — and a durable notice (`server-notices.jsonl`, `v2-converted-answered-hold`,
  one per card id) is written and read back from the file BEFORE the session is converted.
- **What moves with the data folder.** `migrations/v1-archive/` is the only copy of the archived stores and moves (`shared/data-inventory.json`, the extension's `DATA_TO_MOVE`); the marker, the journal and
  the lease are about THIS folder and stay.
- **The extension (until its own v2 epoch) is unchanged:** its escalation modal and watcher remain, find no card (v2 writes none, the migration archives the open ones), and its settings page may still
  write the removed keys at every activation — the server ignores them, and the next migration run moves them again.

The contract and the numbered scenarios: `v2/epoch-1/e1-gate-simplify/stories/s4-migrate-v2/SPEC.md`; the live proof on copies of real data: [RESULTS_v2_gate_core.md](RESULTS_v2_gate_core.md); the module detail:
[module_server.md](module_server.md), *The v2 data migration*.

## Module map

| Module | Doc | Status |
|---|---|---|
| Repository foundation (build, logging, CI) | [PLAN_epic_01_foundation.md](PLAN_epic_01_foundation.md) | **shipped 2026-08-31** |
| Pure core (findings, sanitizer, counting, rounds) | [module_core.md](module_core.md) | **shipped 2026-08-31** |
| Reviewer runners (worktrees, scheduler, vendors) | [module_runners.md](module_runners.md) | **shipped 2026-08-31** |
| `coai-mcp` server | [module_server.md](module_server.md) | **shipped 2026-08-31** |
| VS Code extension | [module_extension.md](module_extension.md) | **shipped 2026-08-31** (escalation loopback deferred) |
| The terminal panel's AI accounts list and its hosts (`remoteHosts.ts`, `remoteHostsSaid.ts`, `remoteRefusals.ts`, `remoteRefusalsDisk.ts`, `remoteKeeper.ts`, `remoteAccountsScript.ts`, `remoteFraming.ts`, `remoteAccountsReply.ts`, `remoteAccountsUsage.ts`, `remoteAccountsRound.ts`, `remoteAccountsHost.ts`, `remoteAccountsRows.ts`, `usageWords.ts`) | [module_extension.md](module_extension.md) · [PLAN_the_terminal_panel_shows_the_accounts_and_their_usage.md](PLAN_the_terminal_panel_shows_the_accounts_and_their_usage.md) | **IMPLEMENTED 2026-12-02 (E1–E5, epochs 6.2, 6.3 and 7.1; released up to 2.2.0; E6 parked).** An icon in the terminal panel's title bar opens a list of the Claude Code, Codex and Antigravity accounts signed in on the hosts of the open `Creds: <host> / <session>` terminals, and of their usage; a round every 10 minutes from the end of the last starts by itself and calls each host that is not refused over `ssh`, one at a time, with one fixed read-only script. A "no" for a host is kept in a file of each side of the machine and always wins. E1 shipped the Claude usage read OFF; E3 turned it on. Codex's account, plan and limits come from `codex app-server`, Antigravity's quota from `agy`. The new outward edge is in *And one arrow OUT of the machine* above. |
| The panel ASKS which models exist | [module_extension.md](module_extension.md) · [PLAN_the_models_are_asked_rather_than_listed.md](PLAN_the_models_are_asked_rather_than_listed.md) | **shipped 2026-09-16** (issue #301). The panel now has a fifth discovery, and the first one whose peer is a CLI rather than a file or an HTTP catalogue: `panelProvider` → `claudeCli` (which binary, from reviewer rows AND consultant definitions) → `claudeProbe` → `versionProbe.capture` → the Claude CLI, with the answer kept in `<dataDir>/claude-models.json` for a week and keyed to that CLI's `--version`. It crosses into the CHAT as well: the discovery snapshot under `coai.chatDiscoveredModels` carries the probe, so a conversation's Claude list says what the panel's says. **The boundary is two-sided and the CLI ships on its own clock** — a family this build does not list is not offered, a candidate the CLI has never heard of stays UNVERIFIED rather than absent, and a version it no longer matches is withheld rather than presented as confirmed. The table is in the plan |
| Team server (`coai-server`) | [module_team_server.md](module_team_server.md) · [PLAN_team_server.md](PLAN_team_server.md) | **epics 1–3 complete, 2026-09-06** — the host, company sign-in, sessions, the vendor catalog, the account slots, `login`, the job queue with the review endpoints, and per-person usage with the admin company view; every route has an `http/` contract. The client runtime (`remote`, `--ask-remote`) and the *Team servers* settings (a tab of the Settings editor tab since 2026-09-28), add-a-reviewer and spending block are in; a sign-in belongs to a SIDE of the machine, and the *MCP server* tab shows the address read-only with the server's version beside it. The container, the host edge and the release are epic 4 — and since 2026-09-08 a `server-v*` tag publishes six Native AOT binaries on a GitHub Release beside the image, with [deploy-server.yml](../.github/workflows/deploy-server.yml) driving `deploy/systemd-release.sh` on the host; the per-PERSON spending view — the admin-only **Team server** tab, `GET /api/people`, `models[]` and `daily` — is being built by [../todo/PLAN_team_usage_by_person.md](../todo/PLAN_team_usage_by_person.md) (epics 1–2 done, 2026-10-10) |
| Measurement bench (`coai-bench`) | [module_bench.md](module_bench.md) · [../src_bench/README.md](../src_bench/README.md) | **shipped 2026-09-04** — drives the published server over stdio, records whole, judges separately |
| The v2 gate and the data migration | [module_server.md](module_server.md) · [module_core.md](module_core.md) · [../v2/epoch-1/e1-gate-simplify/stories/s4-migrate-v2/SPEC.md](../v2/epoch-1/e1-gate-simplify/stories/s4-migrate-v2/SPEC.md) | **epoch 1 E1, 2026-11-22** — four outcomes and no hold (E1.S1); `--migrate-v2`, the automatic run, convert-on-load, the late-card sweep, the journal, the marker and the answered-hold notices (E1.S4); measured on copies of real data in [RESULTS_v2_gate_core.md](RESULTS_v2_gate_core.md) |
| v2 roles: scout, judge, the plan folder, the coder's vendor seam | [module_server.md](module_server.md) · [module_core.md](module_core.md) · [module_runners.md](module_runners.md) · [../v2/epoch-3/e3-roles-complete/SPEC.md](../v2/epoch-3/e3-roles-complete/SPEC.md) | **epoch 3 E3, built, in its final gate 2026-12-02** — scout and judge, `review_plan(featureFolder)` and its binding, the vendor seam and table, the instruction step and failover across vendors run. The coder runs on three vendors: claude, and the real `CodexCoderVendor` and `AgyCoderVendor`, each with the sign-in COPY a job makes (`SignInCopy`); `shared/coder-boundary-releases.json` holds both with verdict `ship` and `launchable: true`. The table's history says what was measured: codex on `codex-cli 0.171.0` (2026-11-25 and 2026-11-26), agy on `agy 1.5.18` (2026-11-26). One real coder job of each vendor ran through `start_role` on 2026-11-30 ([RESULTS_roles_proof.md](../v2/epoch-3/e3-roles-complete/RESULTS_roles_proof.md), t4). The tests of failover ACROSS vendors still use test vendors; the real vendor types have their own test classes with FakeCli and real runs that only run on request — see the flow catalogue in [module_tests.md](module_tests.md) |
| Tests: the harness, its flows, its gaps | [module_tests.md](module_tests.md) | **recorded 2026-09-06** — three suites in-repo, the flow catalogue derived from the tool registry, and the two gaps named (no extension host, no real vendor in CI) |
| One migration runner for both databases (`CoaiMcp.Storage`) | [module_server.md](module_server.md) · [PLAN_who_holds_a_key.md](PLAN_who_holds_a_key.md) | **story 1 shipped 2026-09-17.** `SqliteMigrator` — ordered steps, `user_version`, one transaction per step, WAL and a busy timeout — moved out of `RoundsDb` into a project BOTH binaries reference, because `coai-bugs.db` reached a host at `user_version = 0` and the gate ruled against a second copy. **2026-11-05:** `busy_timeout` is now set BEFORE `journal_mode=WAL`, not after — the switch to WAL needs the EXCLUSIVE lock, and with no busy handler any other connection's SHARED lock made it fail at once, after which Microsoft.Data.Sqlite released every lock, slept a fixed 150 ms and ran it again; openers that began together met again every 150 ms until the 5 s budget was gone and both failed with `database is locked` (CI runs 39661513211 and 41895449249; reproduced with hot readers on the file: 28 of 30 rounds before, 0 of 30 after). The budget, the step order and the transactions are unchanged. Deliberately not in `CoaiMcp.Core`, which is declared pure and holds no filesystem. `coai-bugs` gained `CorpusSchema.Steps` with step 1 frozen against the released SQL, `last_seen_month` and `admin_audit`, a per-KEY rate limit that is a setting, and one-server-per-directory enforced by a lock file; the promise it makes about contributors is now scoped and rewritten in `module_server.md` and `deploy/bugs/README.md` |
| The rounds log leaves as a file | [module_extension.md](module_extension.md) · [module_server.md](module_server.md) · [PLAN_a_round_leaves_as_a_file.md](PLAN_a_round_leaves_as_a_file.md) | **all six stories shipped, 2026-09-14.** An **Export** button on every round and tick boxes for a bulk one, writing a CSV with the table's own columns plus every finding and its accept/decline mark; the **Took** column showing how long the DECIDING took beside how long the reviewers ran; and a bulk export that is ONE process rather than one per round, through a new one-shot server mode `--findings-many`. Phase 0 fixed a latent defect it found while tracing: `RecordDecisions` bound the ordinal to the loop index, so an out-of-order or partial `resolve` wrote its marks onto the wrong findings — exactly the data the export publishes |
| The consultant (`consult`, the ninth tool) | [module_server.md](module_server.md) · [module_extension.md](module_extension.md) · [module_core.md](module_core.md) · [PLAN_consultant.md](PLAN_consultant.md) | **all six stories shipped, 2026-09-12 to 2026-09-13.** Story 1: the tool, the consultation record and its sweep, the filesystem invariant, the per-repository lock, the caps, the ledger kind. Story 2: all four routes — codex, claude, antigravity and a local engine — each resolved from a configured vendor row, each measured live for two turns. Story 3: the *Consultant* section — a row per caller kind, the caps, the switch and the prompt override. Story 4: the third live region, the `consultations` table and the log page's fourth tab. Story 5: the five triggers in the pasted snippet (v6, from a rule this repository owns rather than the shared store) and a `consult` MCP prompt. Story 6: `consult_missed` — how often the gate hands back a finding the caller had already ACCEPTED, measured on every round and calling nothing, which is what phase 2's decision waits on. The one open tail is the operator's own measurement, [../todo/PLAN_consultant_defaults_from_phase_0.md](../todo/PLAN_consultant_defaults_from_phase_0.md) |
| The sanitised snapshot (`runners/Snapshots/`) | [module_runners.md](module_runners.md) · [../todo/PLAN_vibe_and_kimi_runtimes.md](../todo/PLAN_vibe_and_kimi_runtimes.md) | **built 2026-10-12 (S1, D6); wired at the round's launch directory 2026-10-13 (S2), at the consultant's launch, the question row and the consultant check the same day (S3).** A coai-owned copy of a round's pinned worktree or of the live tree with no project configuration in it (`.git`, `.vibe`, `.agents/skills`, `.kimi-code`, `AGENTS.md`), refusing links, escapes, collisions and over-ceiling trees, transactional refresh in place, an aggregate cap, reads contained by the opened handle (`runners/Files/HandleRead`). A runtime asks for it through `NeedsASanitisedSnapshot` on `IReviewerRuntime` / `IConsultantRuntime`; Vibe sets it on both (`VibeRuntime`, `VibeConsultant`), and it is made at the round's launch directory (S2), the consultant's launch — one stable copy per conversation, refreshed in place — the question row (a copy per granted root — and, for a granted PARENT folder, a copy per repository found beneath it: `ParentExpansion` walks two levels down, asks git once per candidate through `RepositoryFacts`, leaves out linked worktrees whose main is copied, bounds the row at 50 repositories, and copies each through the one `RepositoryCopier`; the row's scratch holds a lock so the sweep never takes a live row) and the consultant check (S3). The consultation beat now also runs the scratch sweep that removes a crashed launch's snapshot |
| Mistral Vibe as a reviewer (`runners/Vibe/`, runtime `vibe`) | [module_runners.md](module_runners.md) · [module_server.md](module_server.md) · [../todo/PLAN_vibe_and_kimi_runtimes.md](../todo/PLAN_vibe_and_kimi_runtimes.md) · [RESULTS_vibe_confinement.md](RESULTS_vibe_confinement.md) | **server side built 2026-10-13 (S2); the consultant and the question row 2026-10-13 (S3) — a conversation keeps ONE snapshot under `<local data>/coai-vibe/<id>` with its home, refreshed in place each turn, swept with the conversation (D20: over, unknown or idle past `ConsultIdle`, on the consultation beat and at start); a question row copies its granted roots into its own folder; the live rounds and the live consult are owed.** A machine-only CLI runtime on the person's own Mistral sign-in: `--agent plan --enabled-tools read_file`, never `--trust`/`--add-dir`, the prompt on stdin, the answer and usage read from `--output json` and the export. Every launch — review, repair, retry — passes ONE launch control the executor asks first (`IReviewerRuntime.TakeTurnAsync`): Windows or a WSL2 host (D18, DL1 — a native Linux host and WSL1 are refused; on WSL2 the person's `~/.vibe/.env` is LINKED into the owned home, the one link a home may hold — module_runners.md), a BUILT environment (the minimal set plus `VIBE_HOME`, `VIBE_CLI=python`, `VIBE_ACTIVE_MODEL`), a curated model, and a coai-owned home checked against `shared/vibe-home-manifest.json` for the installed version (D17) with one turn at a time. A code round with a checkout gives it the round's sanitised snapshot, disposed with the round, and maps its citations back |
| Kimi over ACP (`runners/Acp/`, `coai-mcp --ask-acp`) | [module_runners.md](module_runners.md) · [../todo/PLAN_vibe_and_kimi_runtimes.md](../todo/PLAN_vibe_and_kimi_runtimes.md) | **built 2026-10-12, infrastructure only (S4 part, D15).** A one-shot shim that runs `kimi acp` as its child and is the CLIENT of the Agent Client Protocol: every permission request refused, `fs/read_text_file` served only inside the working folder, no write or terminal capability, `mcpServers: []`, the model set before the prompt, the child tree ended on every path. **E4.3 (2026-10-15):** it runs only on a coai-owned home (`--home`, `--persons-bin`, `--locks`), starts the agent in an environment built from scratch, holds the sign-in with an inheritable tree hold taken immediately before the start (a second Kimi on it waits, then exits 69 — the hold gates, measured with the real Kimi in RESULTS §27), checks the asked model against the session's own list (65 with the list) and reports the session's tokens from `/usage`. `KimiRuntime` (below) is its caller |
| Kimi as a reviewer (`runners/Kimi/`, runtime `kimi`) | [module_runners.md](module_runners.md) · [module_server.md](module_server.md) · [../todo/PLAN_vibe_and_kimi_runtimes.md](../todo/PLAN_vibe_and_kimi_runtimes.md) · [../todo/PLAN_vibe_and_kimi_runtimes_E4.md](../todo/PLAN_vibe_and_kimi_runtimes_E4.md) · [RESULTS_kimi_confinement.md](RESULTS_kimi_confinement.md) | **server side built 2026-10-15 (E4.1–E4.4); the extension's row (preset, curated models, colour, ▶, install and update per OS, the `crossesTo` gate at 0.57.0 — [module_extension.md](module_extension.md)) built the same day (E4.5); the live rounds and the buttons' real installs are open.** A machine-only CLI runtime on the person's own Kimi Code sign-in. The adapter (`KimiRuntime`) builds the `--ask-acp` shim's request in a built environment (`--home` the owned root, `--persons-bin`, `--locks`, `--executable` absolute), asks ONE launch control before every launch (`KimiLaunch`: Windows — and WSL2 since E6, see the next row — tools, a curated `kimi-code/*` model, the owned home — a junction to the person's `credentials` plus one coai-written `config.toml` — checked before and after `kimi --version`, the sign-in's gate), and classifies from the shim's REPORT, never from text: a rate limit only for exit 75 with `failure: balance_spent` (hopeless, usage kept). One Kimi launch of a round at a time (`IReviewerRuntime.LaunchesOneAtATime`, until M-K14); the round's scratch disposes its `kh-*` homes junction-first and is kept whole when one is still under a live tree |
| Kimi as a consultant, a consultant check and a question-consultant row (`runners/Kimi/KimiConsultant.cs`) | [module_runners.md](module_runners.md) · [module_server.md](module_server.md) · [module_core.md](module_core.md) · [../todo/PLAN_vibe_and_kimi_runtimes_E5.md](../todo/PLAN_vibe_and_kimi_runtimes_E5.md) | **server side built 2026-10-16 (E5.1–E5.4: the shim's `--session` load, the conversation's owned home kept across turns, junction-first one-shot disposal, `KimiConsultant`) and 2026-10-27 (E5.5–E5.6); the extension's half 2026-10-16 (E5.7); the live runs are owed.** One more crossing between the containers, through a file neither owns: `shared/runtime-capabilities.json` gained three `kimi` rows — `none` and `disk` **unconfined** (Kimi's Grep and Glob read any file by its full path, M-K6), `web` **unmeasured** — so the panel (`runtimeCapabilities.generated.ts`, `capabilityAdmission.ts`) and the server (`RuntimeCapabilities`, `CapabilityMatrix`) admit a Kimi row FLAGGED "can read this machine" and both refuse `web`, held level by `shared/capability-matrix-vectors.json`. Inside `coai-mcp` the planner's `kimi` arm gives a `disk` row a copy of its roots and a `none` row an empty folder, never a flag; `--check-consultant` and a question row each run Kimi on a one-shot home under `<root>\coai-vh\<8>`, disposed junction-first however the launch ended |
| Kimi on Windows and WSL2 — the lock family (written for Linux, and it works there; the host door still refuses native Linux, DL1), the verified teardown and the survivor marker (`runners/Kimi/`, `runners/Processes/`, `runners/Files/`) | [module_runners.md](module_runners.md) · [module_server.md](module_server.md) · [RESULTS_kimi_confinement.md](RESULTS_kimi_confinement.md) | **shipped in coai-mcp 0.61.0, 2026-10-19, and checked live on WSL2 (built 2026-10-16/17: E5 of `research/PLAN_kimi_and_vibe_on_linux.md`, PR #879; the install button is not yet pressed live without `rg`); the host door (`KimiLaunch.HostRefusal`) was opened for WSL2 only by E6's server half (2026-10-17): one `HostAdmission` shared with Vibe (WSL1 and native Linux refused with their own sentences), Kimi's CLI and `rg`/`fd` found where Linux installers put them (`~/.kimi-code/bin`, `~/.local/bin`) with the host's own install cure, a five-name Linux environment with `XDG_CACHE_HOME` beside `os/`, a sign-in on network storage refused unless `coai.kimiAllowNetworkSignIn` (written by the extension as `COAI_KIMI_ALLOW_NETWORK_SIGNIN` into `settings.json`), and `survivorMarker` on the Kimi row of `--providers` for the panel's button — [module_runners.md](module_runners.md).** One sign-in, one owner for the tree's whole life: an identity key from the folder (`dev:ino` on Linux), an exclusive inheritable hold (the native `flock`, because .NET's is shared — L-N1), a sign-in link judged by its mount type, a process listing read from `/proc` as a closed union (a hidden `exe` falls back to `argv[0]`; an unreadable list is Busy), and, on Linux, a shim that is a child subreaper and ends its own descendants by identity through a pidfd, writing a survivor marker that the next launch, the shim's hold and the home disposal all consult. **Cross-module change:** `ReaderMarker` / `ReaderReconcile` (the reconcile of a marker that names processes that may still live — terminate by identity, confirm, ask each member alive / gone / unknown, clear only on a confirmed-empty tree) MOVED out of `src_server` into `runners/Processes/`, with the tri-state; `SlotRegistry` and the gauge reader in the Team server now call it from there, unchanged in behaviour (`ReaderBarrierTests` and `GaugeReaderCrashHarnessTests` are the proof), and the Kimi survivor marker is its second user. Its answers are fail-closed everywhere: an owner shim that is alive is waited for, never reconciled; a marker, a status, a start time or a lock root that cannot be read keeps the sign-in blocked and the home kept |

## The gate has an opposite: the agent asking, rather than being judged (2026-09-12)

Every arrow before this one points the same way — the main AI submits work and other vendors judge
it. `consult` is the first that points the other way: the calling AI, stuck, asks one of those vendors
a question and gets ADVICE it must verify, rather than a verdict it must resolve.

Three properties make it a different shape from a round rather than a variation on one, each recorded
in [module_server.md](module_server.md):

- **No session and no state machine.** The round machine refuses a round in precisely the states an
  agent is stuck in — a human gate set, a round awaiting `resolve` — and half the triggers happen
  before `open` exists. So a consultation is keyed by the CALLER and requires no session at all.
- **It runs in the LIVE working tree**, read-only, where every other vendor launch in this product is
  pinned to a SHA in a throwaway worktree. A deliberate trade: the consultant must see what the person
  actually has, including what is uncommitted, and the agent's own account of it is written through
  the blind spot that got it stuck. It is also why the filesystem invariant exists — three read-only
  flags are the VENDOR's promise, and the invariant is ours. It never deletes and never reverts; it
  names every changed path and withholds the advice.
- **It leaves a trace in a vendor's own store.** Dropping `--ephemeral` is what makes a conversation
  resumable, and the price is a codex thread holding this repository's uncommitted diff on disk
  outside our control. Said in the tool description rather than hidden.

### Every route is a conversation, and one of them is ours to remember (2026-09-12)

The four consultants differ in one thing that reaches across modules, so it belongs here rather than
only in [module_server.md](module_server.md): **who holds the conversation.** `codex`, `claude` and
`agy` each keep their own and are resumed by an id read off the first turn's output — so a follow-up
sends a handle and no diff. The LOCAL engine keeps nothing: it is one HTTP completion per turn, so
the transcript travels in the prompt, bounded and frozen on the consultation's record.

That single difference is `ConsultantMemory`, a closed union in the core, and it is why the record
freezes the memory mode along with the vendor and the model: a server upgrade that changed an
adapter's mode would otherwise make an open conversation stop carrying its transcript, or start
carrying one to a vendor that already holds it.

The consultant adapters COMPOSE the reviewer adapters rather than replacing them — each holds one and
delegates the answer envelope and the token arithmetic to it, so that arithmetic has one copy. The
constraint that buys: a vendor must be a reviewer before it can be a consultant. Every vendor here is.
The first CONSULT-ONLY vendor is the trigger to split the seam, and it is named in
[module_runners.md](module_runners.md) rather than built ahead of the vendor that needs it.

### coai looks for a consultant that cannot (2026-10-08)

An antigravity consultant in `--mode plan` can open a file it names and nothing else, so coai lists and searches FOR it
([PLAN_agy_searches_through_coai.md](PLAN_agy_searches_through_coai.md)). That adds one seam that points from the
runners to the server: the runners' `IWorkspaceLookup` (asked by `AntigravityConsultant` when its answer ends with a
`coai-lookup` block) is implemented by the server's `WorkspaceLookup`, which reuses the server's link-resolving
containment (`DocumentReader`) — the same inversion the api rows' `QuestionMaterial` carries a source resolver through.
The server attaches it at launch, when the roots are known: a question row's granted roots (`QuestionFanOut`) or a
consultation's checkout (`ConsultationService`). No process, wire or file changes: the reader runs in `coai-mcp`, and the
continuation is the same agy conversation (`--conversation <id>`). Live, the seam's model was found able to WRITE in its
roots despite plan mode — a defect of every agy launch, fixed by
[PLAN_agy_cannot_write_its_roots.md](PLAN_agy_cannot_write_its_roots.md) (the next section).

### agy calls BACK into coai, once per tool (2026-10-09)

The write block adds the one arrow that points the other way: **agy starts coai's own binary**. Every agy launch —
from `coai-mcp` (reviewer, consult, question row) and from the Team server (reviewer) — runs as the `coai-reader` agent
(`tools: [view_file]`) from a folder coai owns, whose `.agents/hooks.json` makes agy run `coai-mcp --agy-hook` (or
`coai-server --agy-hook`) before every tool call, through a script in that folder; the handler reads the call on stdin and
answers `allow` for a reader (`view_file`, and `read_file` on agy 1.5.9) and `deny` for everything else (`AntigravityReadOnly`,
[RESULTS_agy_write_block.md](RESULTS_agy_write_block.md)). Both binaries therefore carry the hook mode, and both answer it
before anything else starts — no settings, vault, log or web host. Nothing crosses a network; nothing is written into the
operator's agy configuration or into a root. The folder is in the person's own application-data folder (owner-only on Unix — a shared `/tmp` would let another account plant the hook script), one per handler binary.

**It checks the place too (2026-11-16).** Until then the hook allowed a reader by name alone, and agy let a reader reach `/tmp` outside its roots
([RESULTS_agy_read_file.md](RESULTS_agy_read_file.md) §3 and §6). The hook now reads `toolCall.args.Path`, `cwd` and `workspacePaths` from the same
payload. It allows a reader only when the path, resolved by `RealPath` (links and `..` followed), is inside a resolved granted root and outside
the coai folder (`cwd`). A relative path, a missing field or any failure to resolve denies, with its own reason that does not echo the path.
On the Team server this keeps one job's reviewer out of another job's folder. A link swapped after the check, hard links and bind mounts are
not closed; `SECURITY.md` lists the limits.

**It knows its own folder, and looks only at local paths (2026-11-18, `research/PLAN_the_agy_hook_on_windows_folds_dot_dot_as_text.md`).** Three
corrections to the paragraph above, which stays as written.
- *The coai folder is where the hook runs, not the payload's `cwd`.* agy sorts `workspacePaths` and sends its first entry as `cwd`, so a
  granted root that sorts before the coai folder was taken for the coai folder and every read in it was denied
  ([RESULTS_agy_read_file.md](RESULTS_agy_read_file.md) §7). The coai folder is now the parent of the hook process's own working folder,
  the `.agents` folder its relative command starts in (`HookSite.CoaiFolderOf`). The environment plays no part, because the Team server
  and a question row give the hook another environment than the launcher's. A hook that does not run from `.agents` denies every read.
  The payload's `cwd` is still validated and names nothing.
- *The guarded reader (D9).* Every look the hook takes at the disk goes through one reader, `AgyHookPlaces.Guarded`, that refuses a path that
  is not local before any I/O, and every resolved path must be local (`HookSite.IsLocal`, over `Junctions.IsLocal`). A UNC, device or
  mapped-network path is never looked up, so no credentials are offered to a share. A network checkout is therefore not supported.
- *The dot rule (D10).* Where the OS folds `.` and `..` as text, which is Windows (`HookSite.FoldsDotsAsText`), a `Path` with a segment
  that is exactly `.` or `..` is denied before it is resolved, because `RealPath`'s `..` rule is the Unix one. `RealPath` itself is unchanged.

The hook's decision is `AntigravityReadOnly.Decide(payload, HookSite)`; `HookSite` holds what one hook process knows by itself, and the
place check is `AgyHookPlaces`.

### And it is SEEN across the seam, twice (2026-09-13)

Story 4 gave the consultation two readers on the other side, and neither is a new channel — both are
paths this product already had, which is why the container diagram gains no arrow.

**While it runs: a FILE the extension watches.** `<dataDir>/consultations/<id>.json` is published
atomically by the server and polled by `ConsultationWatcher` on the extension side, exactly as
`escalations/*.json` was until v2 removed the cards. One difference, and it was deliberate: an
escalation BLOCKS a round, so it gets a modal and a status-bar item; a consultation blocks nothing, so
it appears in the sidebar where a person is already looking and nowhere else.

**After it ends: the rounds DATABASE, read through `--log`.** The server projects each consultation
into a `consultations` table as it advances — one row, upserted, totals summed from the turns — and
the extension never opens SQLite: it runs the binary and parses the answer, which is how it reads the
rounds too. That keeps the schema owned by the half that writes it, and it is why an older binary
answering no list at all has to read as an empty one rather than an error.

**The projection is never allowed to matter.** The record file is the source of truth; the table is a
view of it. A database that is locked, full or corrupt is a line in the log, never a consultation that
refuses somebody who is stuck — and because a terminal record is never written again,
`ConsultationService.Reproject` lets the view catch up at startup with the one write that could have
been lost.

### And it ENDS across the seam too, through a door that is not MCP (2026-09-17)

Issue #309 added the tenth tool, `close_consult`, and with it the first thing on this surface a
PERSON can do to a consultation — which is where the seam gets interesting, because the extension
does not speak MCP to `coai-mcp` and never has. It drives one-shot modes selected from `args[0]`
before any transport opens, so the log's `record…` control reaches the server through
**`--close-consult`** and through nothing else. The container diagram gains no arrow: this is the
same process door `--log` has always used.

What is new is that the door now carries a WRITE, and that makes its exit codes part of the
architecture rather than a detail of one mode:

| code | means | what the panel does |
|---|---|---|
| 0 | recorded | repaint |
| 64 | **this binary has never heard of that mode** | tell the person their server is too old, and name the cure |
| 65 | refused or malformed — the sentence is on stdout | show the server's own sentence |

64 is reserved by [.agents/PROJECT.md](../.agents/PROJECT.md) for exactly one meaning, and this is
the first place anything acts on it. A mode the binary HAS must therefore answer 65 however wrong the
request was: the two halves of this product update on separate clocks, so an extension newer than its
server is an ordinary Tuesday, and a malformed request wearing 64 would send somebody to update
something that works. The live boundary check observes the previous release answering 64 for real.

**Three things now exist in both halves, so one of them is a file neither half owns.** The four
outcome words, which of them is somebody's verdict, and who may have supplied one: the server
validates against them before writing, and the panel turns them into the sentence a person reads and
the choices a person is offered. `shared/consultation-outcomes.json` holds them and each half
asserts its OWN catalogue against it — the shape
[module_tests.md](module_tests.md) records as the alternative to a suite reading the other program's
source, which goes quiet on a reformat instead of going red.

**And a schema change is a two-sided event.** The reader opens the database read-only, so the steps
that add a column never run for it: a data directory last written by an older release has the table
and not the columns, and the page asks `pragma_table_info` which shape it is looking at rather than
assuming the newest. The other direction — the older BINARY reading a database this build has
migrated — is checked against the real released artefact rather than argued, because a migration is
one-way and getting it wrong strands a person until they update.

### The consultant's health crosses the seam as two modes and four files (2026-10-03)

Epic 4 of [PLAN_the_consultant_works_on_every_vendor.md](PLAN_the_consultant_works_on_every_vendor.md) added
two more doors of the same kind, for the Consultant tab: **`--consultants`** (per caller kind, the consultant it
resolves to, its CLI's version and auth source, what it can be kept from reading on this platform, the last answer,
failure and check — no model called) and **`--check-consultant --caller <kind>`** (ONE real, paid turn in a scratch
repository with a marker inside and a canary outside, and one JSON document at the end). Both answer 0 for every
classified outcome, 65 for a bad request, 74 for a data directory they cannot use, and never 64. Details:
[module_server.md](module_server.md), *The consultant's health, read and checked*.

What the other side can READ without running this side's binary lives in `<dataDir>/consultations/health/`: the two
outcome files per caller kind (epic 2), **`consultants.json`** — the `--consultants` answer with its time and side,
written by the mode and once in the background at every stdio-server start, and since the whole-branch review (A1) one
row's outcome fields rewritten by every recorded outcome, so a failure reaches the other side at once — and
**`<kind>.check.json`** beside a
`<kind>.check.lock` the running check HOLDS open. On its own side a reader decides whether a check is alive by trying
that lock. Across the seam it cannot — on Linux the lock is an advisory `flock`, invisible through 9P — so a plain
Windows window reading a WSL store judges a `checking` state by its heartbeat instead — by how long THIS window has
seen the heartbeat stand still, on its own clock, against the published four-beat margin, because a WSL clock drifts from
its Windows host's (the whole-branch review, O; a server one-shot mode cannot see a beat move and keeps the clock
comparison as its residual) — and a sweep never settles another side's record. ONE data directory shared by both sides (a WSL server
writing a `/mnt/c` path) is not supported for checks — the two sides' locks cannot see each other; a check only refuses
to start beside a fresh `checking` the other side wrote.

Epic 5 put the Consultant tab on top of it: each caller's row shows this side's facts from `--consultants` (spawned by a
render, never awaited by one), a Check button that runs `--check-consultant` after a paid-call confirmation, and every
other side named in `coai.alsoWatchDataDirectories` READ-ONLY from its `consultants.json` and `<kind>.check.json`. The
staleness that other side judges a heartbeat by is PUBLISHED by the server in those files (`heartbeatStaleAfterSeconds`),
never a constant in the extension. The server is the ONE source of truth for whether a failure is current — decided per
consultant (`ConsultHealth.Current`), shown by the panel as `failureCurrent` without a second rule — and the check's
vocabulary is a shared catalogue like the failure kinds (`shared/consult-check-words.json`). Details:
[module_extension.md](module_extension.md), *The Consultant tab says whether each consultant works*.

## The panel is two surfaces: the sidebar and a Settings tab (2026-09-28)

> **Superseded in part (2026-11-23, v2 E2/E4):** the sidebar's first paint is now the shell's native menu, and this panel provider takes the view only after `menuReady`; see *Activation and module interaction in the extension* below.

The sidebar `coai.panel` shows what is happening now — the open question, **Notifications**, **Active
rounds** (running rounds and the consultations being had), **Phrases**, **Bugz** — and everything
configured once moved into a **Settings** editor tab, opened by a `$(gear)` beside the help button
(`coai.openSettings`): Reviewers, Chat other AIs, Consultant, Prompts per round, The gate, Limits, Vendor
keys, Team servers, This side, MCP server. Plan: [PLAN_settings_page.md](PLAN_settings_page.md).

**Since catalog epic 5 the tab draws ONE page** (E5.1 removed the page above and the preview switch beside it; E5.2 made
the help say so — [PLAN_one_model_catalog.md](PLAN_one_model_catalog.md)). Its places are `CATALOG_TABS`
(`catalogPlaces.ts`): **Models** (every model once, one card each, ticked for what it is used for); **Reviews** ›
Stages / Roles & prompts / Prompts per round / The gate / Commands / Limits; **Consultants** › Consultant / Question
consultant; **Security lane**; **Chat**; **Setup** › Vendor keys / Team servers / MCP server / This side. An old place
id opens the place that holds it now (`OLD_TAB_PLACES`). Nothing crosses a container that did not before: the page
writes the same settings through the same queue, and the server messages that name **ConnectOtherAIs > Consultant**,
**> Question consultant**, **> Team servers** and **> MCP server** still name a sub-tab that exists.

```mermaid
flowchart LR
  P["PanelProvider<br/>one state, one write queue,<br/>numbered renders, side by side"] --> S["SurfaceSlot sidebar<br/>WebviewView coai.panel"]
  P --> T["SurfaceSlot settings<br/>WebviewPanel coaiSettings"]
  R["PANEL_SECTIONS<br/>id · title · surface · body"] --> P
  S -->|setting · command · focus · ready| P
  T -->|setting · command · focus · tab · ready| P
  P -->|settled · busy| S
  P -->|settled · busy| T
```

**A posted setting, prompt or command is numbered, and the host settles the number** (2026-10-02,
[PLAN_model_search_and_busy_marks.md](PLAN_model_search_and_busy_marks.md)). The page's `send()` stamps a `seq` and
its document's id; `PanelProvider` keeps the operation in an `InFlight` record until its work and a render that started
after it are done, posts `settled` to the page that asked and `busy {count, oldestMs}` to both, writes the same
snapshot into every document it paints (never into the paint key), and answers a fresh document's `ready`. Renders are
counted by a `RenderTracker` and still run side by side, so a render stalled on a slow fetch never holds up the next
paint. All of it is inside the extension: nothing new crosses to coai-mcp or the Team server.

**Nothing crosses a container that did not before**, and that is the point worth stating at this level:
both webviews are painted by the SAME provider from the same state and write through the same queue, so
the server sees the same settings file, the same `env` block and the same one-shot spawns whichever
surface a person edited. The one thing that crossed was WORDING: coai-mcp and coai-server messages that
sent a person to "the panel's Team servers section" now say **ConnectOtherAIs > Team servers** (and
> Consultant, > MCP server) — plain ASCII on purpose: a real child's stderr carried a `→` as nothing at
all, the same console path that already turns an em dash into `-`. That is deliberate phrasing rather than a new name, because the two halves
ship on their own clocks: a new server paired with an extension that still draws a sidebar section, and
an old server paired with one that draws a tab, both send the person somewhere that exists. The stale
*Server* section those messages named has been called *MCP server* since 2026-09-07, and the old
*Server-section Team-server block* the module-map row above describes was removed the same day.

## Activation and module interaction in the extension (2026-11-23, v2 epoch 1, E2 and E4)

> What runs now. The Containers section and the panel sections above describe the extension as one activation; the code they describe still runs, as the `legacy` module below. Detail and tests: [module_extension.md](module_extension.md) (*The shell and its modules*); design: [../v2/architecture/extension.md](../v2/architecture/extension.md).

The extension host calls `activate` in a 16 KiB entry that only registers (commands, the `coai.panel` view provider, the `coaiChat` serializer, the URI handler). Every registration is a thunk that loads a module on first use. There are six bundles and one rule between them: a module reaches another module or shared state only through the loader's handle, never by importing it.

```mermaid
flowchart LR
  Host[Extension host] -->|activate: register only| Entry[entry: shell/entry.ts]
  Entry -->|view resolved| Sidebar[sidebar: native menu]
  Entry -->|chat command, coaiChat restore| Chat[chat]
  Entry -->|coai.installServer| Install[install]
  Entry -->|every other command, URI, fallback view| Legacy[legacy: old activate]
  Sidebar -->|after menuReady: same view + opened sections| Legacy
  Sidebar -->|after menuReady| Chat
  Sidebar -->|after menuReady| Install
  Entry -->|after the first command| Install
  Chat -->|250 ms after a restore| Install
  Chat -.state.-> Runtime[runtime: once per host]
  Legacy -.state.-> Runtime
  Legacy -->|bug Chat button via loader handle| Chat
```

**Order in time.** A person opens the sidebar: the entry loads `sidebar` only, which paints the real menu and waits for the page's `menuReady` (the end of the cold start, limit 2 s on Linux, 3 s on Windows). After that, off the critical path, it loads `legacy` and gives it the same view (live data replaces "loading..."), starts `chat` (so its context keys exist) and starts `install` (binary check, `--setup-clients`, update offer). A command loads its owner module; the first command to answer also asks for `install`. A window restored with only a chat tab loads `chat` through the serializer and asks for `install` 250 ms after the restore settled. `install.start` is once per activation, so any two askers are one run.

**Failure paths.** A sidebar module that cannot load: `legacy` resolves the view alone, as before. A failed hand-over: the view shows a failed page and the console says why. A module load that throws is not remembered, so the next call retries; a chat or install start that rejects is reported on the console with its context by whoever asked, and never changes what the command answered.

**Shared state.** The `runtime` module holds what must exist once per host (notification suppressor and ledger gap, data root, findings board). The loader memoises it and publishes a handle on `globalThis`; `legacy`, `chat` and the others read the same object by reference. The old code registers through `src/shellBridge.ts`, which gives a registration to the module that owns the id, so VS Code sees each id once.

**Guards.** `entryPurity.test.ts`, `entry-firewall.mjs` (inputs, external imports, byte budgets, files a bundle must not contain) and the cold-start measurement (`research/RESULTS_v2_start.md`) hold this shape: a call in `activate`, a heavy import in the entry, or a second copy of the runtime fails a check.

## The extension gained two arrows of its own (2026-09-09)

Until the chat, every vendor was reached through `coai-mcp`: the extension configured reviewers and
read rounds, and the shim did the spawning. *Chat other AIs* gave the extension two edges the diagram
above now carries — it launches a vendor CLI itself, and it submits a job to the Team server itself.

**Both were deliberate, and the reason is the same one: a chat is not a review.** A review is a round
with roles, thresholds, findings and a verdict; a chat is one person asking one question about one
passage. Routing it through the round state machine would have meant inventing a role for something
that has none — and the Team server refuses exactly that, measured: `'Chat' is not a review role`.
What it accepts is a job with no role, which is also how the spending view will tell the two apart.
The rest of that separation is a server change, written up as
[PLAN_the_server_knows_a_chat_from_a_review.md](PLAN_the_server_knows_a_chat_from_a_review.md).

What the two edges share is `ChatSession` — one interface, a long-lived process behind one
implementation and a poll loop behind the other, so the panel does not know which it holds. What
they do NOT share is memory: a CLI keeps the conversation in its own process, a server keeps none,
and that difference is `memoryOf` in `chatModels.ts` — it decides whether the transcript travels with
every turn and whether the conversation is capped, and it travels with the model when the person
changes it.

### And one arrow into ANOTHER extension: back to a Claude Code session (2026-09-24, issue #314)

*CoAI: back to where this chat came from* (`chatReturnCommand.ts`) is the first place the extension
calls into Claude Code rather than only reading its tabs: when a chat no longer has the tab it was
opened from, it asks Claude Code to open the recorded session with `claude-vscode.editor.open(sessionId,
…, {programmatic: true})`. That is Claude Code's INTERNAL command, not an API, so it is the last resort:
a tab that is still open is brought forward with the editor's own recipe (the one Claude Code's own
`bringTabToFront` uses), a file source opens with `showTextDocument`, and the call to Claude Code is
itself the check — a rejection, whether the extension is missing or no longer knows the session, is a
refusal naming the session. Nothing else in this extension depends on Claude Code being installed.

A terminal comes forward through VS Code's own `Terminal.show()` (the E1 terminal road of the same command, `chatReturnCommand.ts`); no other extension is called for it.

### And one arrow OUT of the machine: the extension host → the system `ssh` → a VM the person has not refused (2026-11-11, E2.S2 of [PLAN_the_chat_opens_from_a_terminal_E2.md](PLAN_the_chat_opens_from_a_terminal_E2.md); a second kind of call 2026-11-24, E1 of [PLAN_the_terminal_panel_shows_the_accounts_and_their_usage.md](PLAN_the_terminal_panel_shows_the_accounts_and_their_usage.md))

*Asked* in a `Creds: <host> / <session>` terminal reads the Claude session that runs in that terminal's tmux session — on another machine. The extension reaches it by `ssh`: one call, `sh -s` on the VM,
the script on stdin, and a typed answer parsed here (`remoteScript.ts` the script and the operands, `remoteFrame.ts` the parser, `remoteSsh.ts` the call; the three import no `vscode`). It is the first edge of this
extension that crosses to another machine, so its shape is fixed by what can go wrong on it:

- **Read-only, and bounded.** The script reads a registry file, a transcript tail (4 MiB) and a few title rows; it writes nothing, starts nothing in the background and leaves nothing (the fixed text, one function
  read whole and called last, is a scan target of its own test). Every step has a bound, and a closed stdout ends it.
- **Which program runs.** The one `spawn` site stays `launch`: the call goes through `capture`, widened by one options object (`cwd`, a byte cap on stdout, the tree kill), with `shell` false. The executable is ONE absolute path for
  each platform (`<SystemRoot>\System32\OpenSSH\ssh.exe`, else `/usr/bin/ssh`), never the `PATH` and never the current folder, and the child's working folder is that executable's folder — the extension host's own folder
  can be the opened workspace.
- **Which host, which options.** The host is the alias in the live terminal's name, valid by one rule (`credsSession`), checked again at the one road in. The person's own `~/.ssh/config` is the authority for that alias; our options
  (`BatchMode`, no forwarding, no terminal, no `RemoteCommand`, and — plan change 2.1 — `StrictHostKeyChecking=yes`) stand first, and for each setting ssh keeps the first value it gets. We pass them; the effect on the
  configuration was seen, the refusal against a real server is owed (M-O3). Connection sharing is not pinned: it stays the person's (residual 9 of the spec), and Windows' OpenSSH has none released.
- **What comes back is input from another machine.** It is parsed by a strict frame (a data line starts with `:`, so no byte of a transcript can end a section), never run, never used as a local path, never logged and never
  part of an error's text. The log of a call holds the host, the session, how it ended and ssh's own stderr tail — nothing else.
- **No host is contacted before the person's ONE permission** (E2 of the accounts plan): the permission is a record of the side in the refusals file, given only by a person's press of *Allow reading*, and withdrawn by a file of its own that reaches every side (`remotePermission.ts`, `remoteKeeper.ts`; `SECURITY.md`). A per-host "yes" row is never an answer.
- **A host is contacted only under that permission and unless the person refused it.** One door, `HostKeeper.may(who, host)`, answers `no` (the host is refused), `damaged`, `waiting`, `no-permission`, `stopped` (the round only) or `yes`; a "no" always wins, kept in a file of each SIDE of the machine (`remoteRefusals.ts`) and read from the disk before every call; the road re-checks the terminal just before each spawn.
- **Who reaches it** (S4): the `chat` module depends on the remote reader through ONE entry, `readRemoteSession(terminal, purpose)` of `remoteSessionHost.ts` — from `chatCommand.ts` (*take / add the question* from a terminal) and from `chatHooks.ts` (*Asked* of a terminal conversation). The words of the doors are one pure module (`waitingSaid.ts`), shared with the local road. The only other caller of `ssh` is the accounts round, below.

**The timer call is under the permission.** With no permission no timer is armed and no call is made; after *Allow reading* a round starts at once and then every 10 minutes from the end of the last (`remoteAccountsDriver.ts`). The setting `coai.terminalAccountsAllowNewHosts` is gone; the tab (`remoteAccountsPanel.ts`) replaced the list.

**A second kind of call, started by a TIMER (E1 of the accounts plan).** Every 10 minutes from the END of the last round (the first one 30 s after the window has an eligible terminal), with **no press**, the window's accounts round (`remoteAccountsRound.ts`, bound by `remoteAccountsHost.ts`) calls `runAccounts` (`remoteSsh.ts`) once for each host of its open `Creds: <host> / <session>` terminals that is not refused, one host at a time, through the SAME pinned options, the same one absolute `ssh`, the same host rule and the same `launch` road as the session call; the call differs in its script (`ACCOUNTS_SCRIPT`, fixed, always on stdin; its one operand is one of two closed words), its limits (30 s, 64 KiB) and its log label (`accounts`). It is read-only: the script writes nothing, installs nothing and opens no credential file; what it prints is parsed by a closed vocabulary (`remoteAccountsReply.ts`), shown in a list only after control characters and `$(` are taken out, and kept in the window's memory and nowhere else. The timer asks nobody: before every call the round reads the Stop and the "no" from the refusals file on the disk, and a result that arrives after a Stop, a refusal or a Forget given in this window is dropped (a Forget given in another window is a known limit, `module_extension.md`). **E1 ships the Claude usage read off.**

**And a NEW edge, from a VM to a vendor.** When a build reads the usage of Claude Code (a build with `USAGE_POLICY` other than `off`; E1's does not), our script starts Claude Code on the VM, and Claude Code calls Anthropic with the VM's own login. No secret passes through our code: the script opens no credential file and gives none to any program. We PASS `--no-session-persistence`, `--strict-mcp-config` and `--setting-sources ""`; what Claude Code starts and writes on that call was seen only in part (four cache files of its own under `~/.claude`, and one rewrite of `~/.claude.json` with a backup, by whom is not proven) and is E2's W6 and W7. Every round also starts `agy` on the VM for its version flag (what else it does on a start is not measured, W8). `SECURITY.md`, *The extension's outward ssh calls*, says it in full.

Details: `module_extension.md`, *The remote reader's contract: the script, the frame and the ssh edge (E2.S2)*.

### And a ledger of its own, because it now spends on its own (2026-09-10)

Spending an edge means accounting for it. `usage.jsonl` is written by `coai-mcp` and only READ by the
extension — one line per reviewer per round — and a chat turn appeared in it nowhere, so the money the
extension's two new arrows spent was recorded by nobody.

The extension therefore writes **`chat-usage.jsonl`**, beside the server's file in the same data
directory, and the log page **merges the two in memory** (`mergedRows` in `roundsLog.ts`) into one
table with a *Kind* column. The alternative — chat rows inside `usage.jsonl` — was rejected on the
gate's plan round for the reason that decides most seams here: **its two writers release on different
days.** A format shared by two programs that ship separately is a contract nobody wrote down, and this
repository has already paid for one of those (`remoteVendor`, dropped by every component written
before it existed). Two files and one merge costs one extra read and lets either half move alone.

**And the log stopped being a screen and only a screen.** A round — or a selection of them — leaves
as a CSV carrying the table's own columns plus every finding with its accept/decline mark. The read
behind it is a **one-shot server mode**, `--findings-many`, because a bulk export used to spawn
`coai-mcp` once per round: five hundred selected rounds were five hundred processes.

That mode is the same "two writers release on different days" rule as the file split above, applied
to an EXIT CODE. It had to be its own `args[0]` rather than a flag on `--findings`, because an older
binary does not refuse a flag it has never seen — it accepts `--findings`, finds no `--session`, and
exits **69**, "no such round", which a client renders faithfully. A whole export against yesterday's
server would have recorded five hundred rounds as never-recorded. An unknown `args[0]` exits **64**,
the one code that can mean "this binary is too old". The corollary is enforced in the other
direction: a binary that KNOWS the mode never exits 64 — a malformed request is **65**, an unreadable
database **74** — so a request fault can never present as an old server and turn into a
successful-looking export.

The reviewers' other objection — that two extension hosts appending to one file tear each other's
lines — was measured rather than believed (`npm run measure:append`): eight processes × 1000 records,
116 MB with 60 KB lines among them, 8000 whole records of 8000 and nothing torn. `O_APPEND` /
`FILE_APPEND_DATA` is what `appendFile` opens with and what those guarantee.

**And a third thing under that directory, since 2026-09-12: the conversations themselves.** The two
ledgers above are append-only lines about what a turn COST; `chat-conversations/` holds what was
SAID. It exists because the transcripts used to live in VS Code's own `workspaceState` — one JSON
value under one key, rewritten whole on every change, bounded at seven days and twenty records
because a memento is a bounded thing whose overflow is silent. The feature that needed them (reopen
the conversation belonging to this tab, two days later) needs ninety days of them, which is not an
amount to keep in a store the editor writes to SQLite.

One conversation is a record and a metadata file beside it, and the seam worth knowing at this level
is that **two extension hosts share that directory**. A save is therefore a compare-and-swap on a
revision, claimed by an exclusive create — one lock per conversation. A window whose save CONFLICTS
with another's keeps its words under a new id rather than overwriting their turns or losing its own;
a window that merely met the store mid-write, or a disk that would not answer, changes nothing and
tries again on the next turn; and a window meeting its OWN earlier record — the ordinary case after
reopening a conversation — takes it over rather than forking, which is decided by comparing the
words and never the revision. The
depth is in `research/module_extension.md`; what belongs here is that the directory is shared, that
the coordination is the filesystem's rather than a server's, and that no half of this product asks
the other about a conversation.

**And that directory now has a keeper.** Nothing retired it when it was introduced — the retention
that had bounded the editor's own state went with the editor's own state — so a sweep runs once a day
from whichever window gets there first, behind a marker the others read and stand down on. What makes
it safe at this level is one fact about the shape: a conversation open in ANOTHER window is protected
by that window saying so, in a heartbeat file beside the records, rather than by anything this one
could infer. A shared directory cannot be swept on local knowledge, and the timestamps on the records
are no help, because reading a conversation back is deliberately not a use of it.

The picker reads an index built from the small metadata files, never from the transcripts; it is
published after the sweep, and in one synchronous step with no await between its two assignments, so
nothing ever renders a row for a record being removed or sees a list that disagrees with the map.

**Where the vendor-shaped knowledge lives is the other decision.** `codex` reports a token total that
counts UP across a thread; the other two price each turn. Normalising that belongs to the SESSION,
because a session's lifetime is exactly a vendor thread's lifetime — it holds the id it resumes by,
and a replacement session (a model switch, a window reload) starts a new thread whose count starts
again. So `TurnResult` always carries the cost of ONE turn whatever its vendor counts in, `ChatAdapter`
declares `cumulative` as a required field the compiler asks for, and nothing above the session knows
that vendors differ. The rule reached two layers higher in the first draft, and a gate reviewer named
what that costs: implementing `ChatAdapter` would not have been enough to be billed correctly.

## The one interface neither container owns (2026-09-06)

The Team-server **token file** is written by the extension and read by `coai-mcp`, and neither is the
other's caller — they meet only at a path. Both derive that path independently: TypeScript's `URL`
in `teamServers.ts`, .NET's `Uri` in `TeamServerAuth.cs`, hashed to
`<dataDir>/servers/<sha256(canonicalUrl)[..16]>.token`.

Isolated tests on each side cannot see a divergence, because each side is self-consistent. The
failure appears only as somebody signing in successfully and being told they are not signed in one
second later. So the vectors live in `shared/team-server-url-vectors.json`, outside both
implementations, and **both suites assert them** — 38 C# assertions and their TypeScript twins.

The same shape governs `remoteVendor`: the row id is `<serverId>-<vendor>` because it must be unique
across servers, while `--vendor` must carry the SERVER's own spelling. Two names for one thing, and
the moment either side normalises the wrong one, every review on that server is refused as a vendor
it "does not offer".

**That prediction came true before the paragraph was a week old, and in the one way it did not
cover: not a side normalising the wrong name, but a side never sending it.** The extension's
`vendorsEnv` omitted `remoteVendor` from `COAI_VENDORS` for the whole of 0.31.0–0.31.2 while the
server parsed it faithfully. Every Team-server reviewer was therefore dropped from every round —
silently, because a round did not report a reviewer it never asked. Both suites were green
throughout, which is the property this section is about: a seam neither container owns is a seam
neither container's tests reach. Recorded, with the fix, in
[PLAN_team_server_reviewer_never_called.md](PLAN_team_server_reviewer_never_called.md).

### The notification ledger is the next one, and half of it is not built yet (2026-09-17)

`server-notices.jsonl` has the same shape: `coai-mcp` writes it, the extension reads it, and neither
is the other's caller. The reading half shipped with S5 — the page merges it with the extension's own
`notifications.jsonl` and keeps a separate byte watermark for each, because an offset means nothing
without the file it indexes. The WRITING half is S8 and does not exist yet, so today the extension
reads a file nothing creates, which is an ordinary first run and renders as such.

It is recorded here before it is finished because this section's own lesson applies to it in advance:
a seam neither container owns is a seam neither container's tests reach. The record shape therefore
gets shared vectors in `shared/` and a leg in `run-seam.mjs` when S8 lands — the real `coai-mcp`
writing, the real extension parser reading back — rather than two self-consistent suites agreeing
with themselves. Plan:
[PLAN_every_message_is_written_down.md](../todo/PLAN_every_message_is_written_down.md).

**The writing half exists as of 2026-09-21** — `ServerNotices.Append`, with no production call site
yet; those are S8's story 2.2 and the live seam leg is 2.4. Building it changed something that
belongs in this document rather than in a module's: **`coai-mcp` now appends to a shared file the way
the extension does, and it did not before.** The story's plan refused to take the extension's
measured `O_APPEND` result as evidence about the C# writer, and the measurement it demanded found
that .NET's `FileMode.Append` is a positional write at a remembered offset — eight processes kept
5512 of 8000 records where eight node writers kept all 8000. Both halves now open with
`FILE_APPEND_DATA` / `O_APPEND`, which is what makes a file written by one container and read by the
other a seam rather than a race. It also fixes `usage.jsonl`, which had the same writer and the same
defect since it was built. The measurement is `npm run measure:append --dotnet=N`; the details are in
[module_server.md](module_server.md).

One project edge is new in `src_mcp`: **`Runners → ServiceDefaults`**, for one method. The append is
`CoaiMcp.ServiceDefaults.JsonlLedger.AppendLine`, extracted from `UsageLedger` rather than copied
beside it, so that "there is one append here" is a test rather than a habit.

### A member added to one round's detail: what it ORDERED (2026-09-23, issue #131)

`coai-mcp --findings` gained `orders` — the orders a round handed its caller, as sent, and the size a
split order was computed from. The same two-directional rule as the member below, with one more state:
an older server sends no member and the page draws nothing; an older extension ignores it; and a
database written before schema step 14 has no column, so the read-only reader asks the schema and the
member is ABSENT — never an empty list, which is reserved for a round that was recorded and gave no
orders.

### A field added to the round list, and what "an older half" does with it (2026-09-14)

`coai-mcp --log` is the other seam between the two containers, and it gained a member:
`LoggedRound.ResolvedUtc`, the latest `resolved_utc` over a round's findings. The extension turns it
into the second figure in the log's **Took** column — `started_utc → completed_utc` is the reviewers
running, and `completed_utc → ResolvedUtc` is how long the deciding took. The stamp itself is not
new; `resolve` has written it since the table existed, and nothing had ever read it back.

It is worth recording here because it is the ordinary case of this seam rather than a special one,
and because the two halves ship separately in both directions:

- **Older server, newer extension.** The field is absent from the JSON, `parseLog` defaults it to
  the empty string, and the page shows one time exactly as it did before. No fallback machinery, no
  probe, no version check — the default IS the compatibility.
- **Newer server, older extension.** An extra member on an object the old `Partial<DbRound>` reads
  field by field, and it is ignored.

The rule the seam imposes on the value: **empty is "nobody knows" and is the only spelling of it.**
The server sends `''` for an undecided round (`COALESCE` over `MAX()`, which is `NULL` on no rows),
the parser normalises a missing or null field to `''`, and the duration refuses `''` before parsing
anything. A second absent value — `null` alongside `''` — was proposed in the code round and
declined for that reason: two spellings of absence are two things to keep in step, and the first
place they diverge is a round reported as decided in no time at all.

**One more field, the same rule (2026-10-16): `LoggedRound.PlanSource`.** What a plan round reviewed
(`rounds.plan_source`, schema step 23, plan-gate E2) rides `--log` as an optional member `planSource`, an init property like
`Size`, read by a page-scoped reader (`RoundPlanSources`) after `RoundChangesLog`. A round from before the step, one that is not a
plan round, and a step-22 database all send NO member — never an empty one — and a value that does not parse is dropped, so a
malformed row cannot fail the page. An older extension ignores it (`parseLog` reads field by field); the extension's own
rounds-log line reads the SESSION FILE's copy, not this member (`module_extension.md`).

**And a third (2026-10-19): `LoggedRound.AuthorsState`.** The state of who wrote the code a round reviewed (`rounds.authors_state`,
schema step 24, E5) rides `--log` as an optional member `authorsState` — `observed`, `partial: <reasons>` or `unobserved: <reasons>` — an init
property read by a page-scoped reader (`RoundAuthorsLog`) after `RoundPlanSources`. A round with no recorded state, every round of a step-23
database, and a stored value the shared rule refuses (`shared/authors-state-vectors.json`, read by the server and the extension alike) all send
NO member: the words "not recorded" are never printed. An older extension ignores it (`anOlderExtensionReadsALogPageCarryingASize.test.ts`); the
extension's own round card reads the SESSION FILE's snapshot, never this member.

### The second one: the review ROLES (2026-09-12)

The same shape, arrived at the same way. `coai-mcp` held five roles and twenty-five prompts as a C#
array; the extension held the same list as TypeScript literals, because the panel is drawn before any
server has started and a settings page that must wait for a subprocess shows an empty box on first
open. What held them level was a test that parsed **C# source with a regular expression** — it broke
on a reformat, could not see a field it had not been taught, and had already let one drift through.

So `shared/builtin-roles.json` sits beside the URL vectors, owned by neither container. The two halves
consume it differently, because they can: `coai-mcp` **embeds** it as a manifest resource
(`RoleCatalog.Builtin`), and the extension **generates** `src/builtinRoles.generated.ts` from it with
`scripts/generate-builtin-roles.mjs`, deriving its `ROLES` and `PROMPTS` from that. Each half then
asserts its own LOADER against the file — `BuiltinRoleCatalogTests.cs` and
`builtinRoleCatalog.test.ts` — so a seed edit either side misses goes red on that side, for the reason
it actually happened.

Generation adds one failure the token vectors do not have: a generated file can fall behind its
GENERATOR as well as its input, and that direction is invisible — the committed file still matches
the seed and every test stays green. So each generator has a `--check` mode that renders and compares
without writing, and `generatedFilesAreCurrent.test.ts` runs them.

**And `NothingReadsAnotherProgramsSourceTests` keeps the seam from being un-made.** What this replaced
was two regular expressions, each parsing the other program's SOURCE, and the reason they had to go
is that such a test goes QUIET rather than red: it breaks on a reformat, is blind to a field it was
not taught, and returns an empty list that every assertion below passes over. The shape is tempting
and will be reached for again, so a repository-level test refuses it. Its own first draft had the
defect it guards against — it matched only single-quoted path literals, which C# cannot produce at
all — which is the argument for the rule in one sentence.

**Not every cross-program read is that defect, so the rule has a marked exemption.** The forbidden
shape DERIVES an expectation from the other program's source and compares two lists; when it stops
matching it derives an empty list and passes over nothing. A POSITIVE assertion about that source —
"this endpoint exists, and the release smoke asks for it", which `install.test.ts` makes twice — fails
loudly when the source moves, which is the opposite property. No scanner can tell the two apart, so
the read carries `reads-another-program:` and a reason, and a marker with nothing after the colon is
refused: an exemption whose reason is blank is a way of turning the rule off. Widening the guard to a
three-line window is what found those two, invisible to the single-line version.

```mermaid
flowchart LR
    seed["shared/builtin-roles.json<br/>(owned by neither)"]
    embed["coai-mcp<br/>EmbeddedResource"]
    gen["generate-builtin-roles.mjs"]
    cat["RoleCatalog.Builtin"]
    ts["builtinRoles.generated.ts<br/>-> ROLES / PROMPTS"]
    tcs["BuiltinRoleCatalogTests.cs"]
    tts["builtinRoleCatalog.test.ts"]
    chk["generatedFilesAreCurrent.test.ts<br/>--check"]

    seed --> embed --> cat
    seed --> gen --> ts
    seed -.asserted against.-> tcs --> cat
    seed -.asserted against.-> tts --> ts
    gen -.re-rendered and compared.-> chk --> ts
```

### A version that rides in both directions (2026-09-09)

The extension↔Team-server seam has a version of its own — `X-Coai-Contract`, an integer on every
request AND every response — and it is the seam's only self-describing part. The server has judged
the client's number since it shipped, refusing a client below `Coai:MinimumClientContract` with 426
rather than serving one whose expectations it can no longer meet.

Until 2026-09-09 the other direction was written but not read. `ContractVersion`'s own remarks name
the client's check as "the right place to decide" what to do about a server that is behind, and the
extension sent its number and discarded the answer. It reads it now
([PLAN_the_client_reads_the_contract_back.md](PLAN_the_client_reads_the_contract_back.md)), which
makes this the first crossing where BOTH halves can describe themselves to the other.

The asymmetry in what they do about it is deliberate and worth stating at this level: the server
REFUSES, because serving a client it cannot satisfy corrupts state; the panel REPORTS, because a
client that refused a server it merely suspects would turn a warning into an outage. Same fact, two
different powers, decided by which side can do damage by continuing.

**Contract 2 (2026-10-05, PLAN_one_model_catalog.md E2.5)** is the first number the seam has moved. A review may
carry the row's effort and its system prompt; the server decides what it takes (its operator switch, the
runtime's listed levels, a cap) and the accepted answer names what it dropped or lowered. The client turns that —
or a server that still says 1 — into the reviewer's note, so "sent" is never read as "applied". The minimum stays
1: nothing an older half reads has changed shape.

**Still contract 2 (2026-10-11, story 4.1 of research/PLAN_every_round_is_counted.md):** a review also carries the round's
identity (`round`, 32 hex characters the engine mints when the round starts — every launch of the round, retries,
repairs and follow-ups included, sends the same one), what the launch is inside its turn (`attempt`: `first`, `retry`,
`repair`, `followUp`) and the seconds left on the shim's own deadline at submit (`remainingSeconds`, relative — never
an instant, so no clock crosses the seam; never 0 — an exhausted budget is refused on the client before the wire).
Additive and optional, each left out when empty, so the number did not move: the deployed server's `ServerJsonContext`
sets no `UnmappedMemberHandling` and skips what it does not know, measured live by the contract suite's zero-spend
probe (a body with those members and `"kind":"probe-no-such-kind"` is refused by its KIND, which the server judges only
after binding — nothing queued, nothing spent). The server reads them (4.2) and, from `remainingSeconds`, ends a job
whose caller can no longer wait for a launch's start-up — at claim, nothing launched, counted in its ledger — with a
failure NAME of its own on the wire, `no_budget` (4.3). The shim reads that name, never the sentence beside it, into its
own exit (`RemoteAsk.NoBudget`, 79); a shim older than the name renders it inside its failure sentence as it renders
every name, and nothing on either side matches a sentence
([module_team_server.md](module_team_server.md), [module_runners.md](module_runners.md)).

**The same key is on the machine's own ledger (2026-10-19, `fix/local-ledger-line-carries-round`).** `coai-mcp` writes the round key
it minted onto every LOCAL review line of `usage.jsonl` — the same `round` field the Team server writes on its lines, the same on a
repair, a follow-up and every earlier turn — so a local line joins `rounds.round_key` just as a server line does. It is empty on a launch
outside a round and on consultation, question, probe and chat lines, which are not rounds; the extension reads an empty `round` as absent
(`usage.ts`). Nothing crosses a new seam: the field was already a trailing, defaulted `UsageEntry` column, and no diagram labels it
([module_runners.md](module_runners.md)).

**The ledger-field contract between `coai-mcp` and the extension (E3, 2026-10-21).** E3 added keys to `usage.jsonl` lines, all of them
trailing and defaulted so an older reader ignores them and an older line reads empty: `consultation` (the id of the consultation a consult
line belongs to; empty on a check, a refused new consultation and every non-consult line), the **S1 labels** `cli`, `cliVersion`, `effort`,
`effortFrom`, `tier` (what a consult, check, question or probe line ran with, written from the launch's own record of what it sent,
`ReviewerInvocation.Sent`, never re-derived by the reader; the extension writes the same five on its chat and probe lines), and the **local
`endCause`** words `roundClock` and `unknown` (`EndCauses.LocalOnly`) on the last line of a cancelled local turn, beside the server's
four. An empty value on disk means "not recorded" and the extension's `parseUsageLine` reads it as absent. Each side has its own suite and
each compares its side against its own idea of the names, so a key spelled differently on the two sides leaves both green while every figure
built on it reads empty: the leg `scripts/seam-ledger-fields.mjs` (`npm run test:seam`) runs the real `coai-mcp` over stdio against
`FakeCli` (a consultation that answers and a local round whose reviewer outlives the round's one-minute clock), reads the lines it wrote
through the extension's own parser, and fails both when a key does not come back equal and when no line wrote it at all. `withdrawn` and
`hostStopped` cannot be driven live (no review tool takes the request's token) and are pinned by the C# tests only. No diagram labels these fields.

### Two data directories, one count: a snapshot file and a ledger tail cross, never a database (2026-10-22, E6 of [../todo/PLAN_the_round_counter_tail_E6.md](../todo/PLAN_the_round_counter_tail_E6.md))

A person who runs rounds on Windows and inside WSL has two stores (a `coai.db` and a `usage.jsonl` each), and the Rounds block must count both. Two things cross
the `\\wsl.localhost` / drvfs boundary, and they are the only two. **The other side's `coai.db` is never opened across it**: it is WAL, and SQLite's locks are not
coordinated over that boundary.

1. **`round-counts-snapshot.json`** — written by the OWNING `coai-mcp` after each round it RECORDS (schema 1, seven days, at most 5 000 rounds, through
   `AtomicFile` so a reader sees the old file or the new one). Not written when the projection failed: a snapshot read from a database that lacks the round
   would be stamped now and read as current, so the previous one stays, visibly stale through its own `writtenUtc`.
2. **`usage.jsonl`** — the other side's append-only ledger, read from its END by the extension, each line tagged with the STORE ID it came from. A plain
   append-only file is what makes that safe.

The extension asks its own `coai-mcp` for the count: `--round-counts-merged [--now …] [<absolute snapshot path>…]`, one path per other data directory the window
was told about (`coai.alsoWatchDataDirectories`). The binary reads THIS side's database live and each path as a file, and answers one population keyed by
`round_key`: a key in several stores is one round, owned by this side first and then by the lowest store id — never by argument order — so the same set of
stores gives the same answer however the paths came. A path it cannot use is a `storesNotIncluded[]` row with a reason (`missing`, `unreadable`, `newer-schema`),
never a zero and never an exit code. The extension maps each directory to its store through the answer's `stores[].paths[]` (two spellings of one store are
read once) and sums that store's ledger tail into the row's tokens and money. A server too old for the mode exits 64 and the extension falls back to
`--round-counts` and this side alone.

```mermaid
flowchart LR
    subgraph winSide["This side (Windows or WSL)"]
        ext["Extension · roundsLoader"]
        mcpHere["coai-mcp --round-counts-merged"]
        dbHere[("coai.db · read live")]
        ledgerHere[("usage.jsonl")]
    end
    subgraph otherSide["The other side (across the boundary)"]
        mcpThere["coai-mcp · after each recorded round"]
        dbThere[("coai.db · never opened here")]
        snapThere[("round-counts-snapshot.json")]
        ledgerThere[("usage.jsonl")]
    end
    ext -->|"spawn · snapshot paths of the other stores"| mcpHere
    mcpHere --> dbHere
    mcpHere -->|"reads the file"| snapThere
    mcpHere -->|"stores[] · storesNotIncluded[]"| ext
    ext -->|"reads the tail by store id"| ledgerThere
    ext --> ledgerHere
    mcpThere --> dbThere
    mcpThere -->|"atomic write"| snapThere
```

The contract is held by two suites that each compare their side against their own idea of the names, so `scripts/seam-round-counts-merged.mjs`
(`npm run test:seam`) runs the built binary over a real round and a hand-written snapshot and reads both stdouts through the extension's `parseRoundCounts`.
Detail: [module_server.md](module_server.md) (*`--round-counts-merged` and the round-counts snapshot*) and [module_extension.md](module_extension.md).

### A setting whose ABSENCE must mean something (2026-09-08)

`COAI_ENABLED_<ROLE>` crosses the same seam and is shaped by the same lesson, pushed one step
further: it is written only when a role is switched OFF, so the absent state has to carry a meaning
rather than be a gap. Both sides therefore encode "absent means on" structurally rather than by
agreement — the server's `RoleGate.Enabled` is a positional default of `true`, and the panel's
`asRoleFlags` reads the stored record one KEY at a time so a partial object (written before the key
existed, or holding only the role somebody unticked) still answers on for everything else.

Only the four spellings of false disable a role, on both sides. The asymmetry is deliberate and it is
a property of the seam rather than of either half: a role wrongly ON costs one extra reviewer pass,
while a role wrongly OFF is a review nobody performed, with nothing on either side saying so. This is
also the first crossing where an OLD server fails BACKWARDS — it never looks for the key and runs the
role anyway — so the panel carries `ROLE_SWITCH_SINCE` and says out loud which roles the installed
server would run regardless of the boxes.

### A setting whose default lives on BOTH sides (2026-09-08)

`COAI_ROUND_TIMEOUT_MINUTES` is the newest crossing of the same seam, and it is shaped to make the
seam harmless. The extension writes the key only when it DIFFERS from its own default, so a pristine
panel sends nothing and the server's fallback is what runs — which means the two defaults are one
contract, not two numbers that happen to agree. That contract broke once already, for a day, when a
release moved the panel's gate defaults and left the server's alone: a new install read *1 round,
threshold 6* off the screen and ran three rounds at threshold 2.

The round limit avoids repeating it by making ZERO the default on both sides and meaning *derive*.
There is no number to keep in step: the server computes the budget from the round's own shape
(`RoundBudget`), and the panel shows the same arithmetic beside the box so a person can see what the
zero comes to. The panel's figure is an upper bound and says so — the server derives from the
reviewers a round actually schedules, which is fewer when a repository wrote no rules down and the
Conventions reviewers are dropped.

### The notice LINE is a contract, and the only honest check runs both halves (2026-09-21)

The path is where the file is; this is what goes in it, and it is the sharper half. **Both containers
REDACT** before anything reaches disk — the extension writing its own ledger, and `coai-mcp` writing
`server-notices.jsonl`. A difference between the two redactors is a secret written by one and removed
by the other, which no single-language test can see; that is why `run-parity.mjs` drives BOTH through
`NoticeTool` and compares `safeText` as UTF-16 code units, and why a mismatch makes `npm run
test:parity` exit 1 rather than print a warning. (The sentence here used to say such a difference
would fail nothing anywhere — true when it was written, and untrue since the harness landed with
story 1.2. CodeRabbit, 2026-09-22.)

### The server became a PRODUCER of that file (2026-09-22, S8 stories 2.2, 2.3.2 and 2.3.3)

For four days `server-notices.jsonl` was a contract with one side: the extension read it and merged
it into the panel section, the page and the derived count, and nothing wrote it. Both halves now
write the same file, and the arrow in the container diagram above runs both ways.

What the server writes, and where it is observed:

| What | Observed at | Code |
|---|---|---|
| Every refusal returned to a calling AI | `Refusal.Answer` — the one place an `ErrorAnswer` is built (story 2.1's boundary) | `refused` |
| Every reviewer that did not answer | `LiveRound.Report`, where the outcome arrives | `reviewer-timed-out`, `reviewer-cancelled` (the caller's token killed it — story 3.2 of `research/PLAN_every_round_is_counted.md`), `reviewer-rate-limited`, `reviewer-exit`, `reviewer-not-started`, `reviewer-unparseable` |
| A setting this build cannot read, and a legacy settings file adopted | `Program` at startup, AND `PanelServiceHost.Build` on every settings RELOAD — which is what a person editing the panel causes | `unrecognised-setting`, `settings-adopted` |
| What it found on the DISK | `Program` at startup only: the survey stats the data directory, and re-running it on a settings change would stat a configured NAS (issue #115) | `storage-note` |
| A run that never finished (epic 3, 2026-09-23) | the NEXT start, sweeping `runs/` — nobody else is left to say it | `unclean-exit`, carrying the DEAD run's `run` and `pid` |
| An exception nothing else caught (epic 3) | `ServeAsync`'s third `catch`, written through the CONFIRMED append as the process leaves | `crash` |

**Every server notice carries `run` and `pid` since epic 3.** Both fields were in the line the two
halves share from story 1.2, and no producer set them, so the page could not tell which run a record
came from. `Noticing` stamps them now — filling what is absent, never overwriting — which is also what
lets an `unclean-exit` join the dead run's own records. The run id has the extension's shape, twelve
hex characters, so a run reads the same whichever half wrote the record. The marker files themselves,
`runs/{run}.json`, are the server's alone; nothing in the extension reads them, and
`shared/data-inventory.json` keeps them behind when a data directory moves.

**One road, and it is owned by the host.** `ServeAsync` composes a single `Noticing` — a writer, an
environment, a log — and hands it to `PanelServiceHost`, which holds it and gives it to every service
it builds, the rebuild on a settings change included. Refusals and reviewer failures travel the same
instance, so draining or replacing it cannot split the ledger the page reads. The two one-shot CLI
modes take a silent one: a mode that answers on stdout and exits must not start a writer thread
nobody drains.

**The startup road writes to both sinks from ONE call.** The notes a run makes about ITSELF — a
setting it could not read, a database loose in a shared root, a legacy settings file it adopted —
go to the log AND to the page, because an operator reading a terminal and a person reading the
panel are different people. One enumeration writes both, rather than a log loop beside a notice
loop: a diagnostic added to one of two paths reaches one sink and not the other, and a structural
test can only prove that both paths exist.

**The settings ones are also written on a RELOAD; the disk ones are not.** The host rebuilds
whenever the panel writes the settings file, which is exactly when a person types a bad value, and
that was the one moment nothing said anything — so an unrecognised setting and an adoption go out
again there. The host's first build is silent, because startup has already said those. The STORAGE
survey stays startup-only and deliberately so: it stats the data directory, and a settings change
must not stat a configured NAS (issue #115).

**One thread writes, and nothing waits for it.** `NoticeWriter` has a bounded queue of 256 and a
single writer; a caller offers and returns. A wedged share blocks that one thread and nothing else,
the queue fills, and further offers are refused ALOUD rather than silently dropped. On a clean exit
the host drains what is queued within a two-second ceiling. What the file holds is every offer the
disk accepted — the delivery promise is written once, in `module_server.md`, and the stories that add
a population quote it instead of each making a stronger claim.

```mermaid
flowchart LR
    subgraph server["coai-mcp"]
        refusal["Refusal.Answer"]
        round["LiveRound.Report"]
        startup["StartupNotices · startup + settings reload"]
        noticing["Noticing (host-owned)"]
        writer["NoticeWriter · 1 thread, queue 256"]
        log[("Serilog")]
    end
    subgraph ext["VS Code extension"]
        own["its own ledger"]
        page["panel · page · counts"]
    end
    file[("server-notices.jsonl")]
    refusal -- "redacts on write" --> noticing
    round -- "redacts on write" --> noticing
    startup -- "redacts on write" --> noticing
    startup -- "and still says it here" --> log
    noticing --> writer --> file
    own --> page
    file --> page
```

`notifications.ts` is the contract and `CoaiMcp.Core.Notices` is the port. What is compared, and how,
was decided by running them rather than by reading them:

| | Held to | Why not more |
|---|---|---|
| The redaction (`safeText`) | **byte for byte**, as UTF-16 code units | nothing weaker would catch the case that matters |
| The line (`notificationLine`) | parses with the extension's OWN parser, agrees field by field, and is a FIXED POINT of it | byte equality is not achievable: `JSON.stringify` writes properties in the order the CALLER inserted them, so the order belongs to the call site, while C# has a fixed list |

**The check is a third executable.** `NoticeTool` is built by the solution and published nowhere —
the `FakeCli` pattern — and `npm run test:parity` drives it from the extension job. A C# test cannot
spawn node: the .NET suites run before the extension's toolchain is installed.

**And since story 2.4 there is a LIVE check beside it, which the harness structurally cannot be.**
Parity proves the two REDACTORS agree; it drives `NoticeTool`, so it never runs `coai-mcp`, and a
product that serialised past `ServerNoticeLine.Of`, wrote somewhere the extension does not look, or
wrote a line the extension's parser rejects would leave it green. The seam's sixth leg
(`npm run test:seam`) closes that: the REAL binary is driven over stdio, refuses `open` on a path
carrying a token-shaped secret, and exits by EOF; the extension's own `coaiDataDir`,
`serverNoticesPath` and `readServerNotices` then find the record, the raw bytes are checked for the
secret before any parser sees them, and `notificationLine(parseNotificationLine(line))` must give
the line back byte for byte. It runs in the build job, which installs the extension's toolchain
beside the .NET SDK it has just compiled with — so the extension job is not the only one with both
runtimes, as this paragraph used to say.

```mermaid
sequenceDiagram
    participant Seam as run-seam.mjs (leg six)
    participant Mcp as coai-mcp (real binary)
    participant Disk as server-notices.jsonl
    participant Ext as extension's own reader
    Seam->>Mcp: tools/call open, repoPath carries the secret
    Mcp-->>Seam: refusal QUOTING the path (proves the writer was handed it)
    Mcp->>Disk: ServerNoticeLine.Of, redacted
    Seam->>Mcp: close stdin (EOF, never kill)
    Mcp-->>Seam: exits cleanly
    Seam->>Disk: raw bytes: no secret, a refused line present
    Seam->>Ext: coaiDataDir, serverNoticesPath, readServerNotices
    Ext-->>Seam: the record, secret taken out
    Seam->>Ext: notificationLine(parseNotificationLine(line))
    Ext-->>Seam: the same bytes
```

**What it found, twice, before anything shipped.** The harness's own transport turned the lone
surrogate that `slice` leaves at a cut into U+FFFD, so the first run blamed the port for a defect in
the check. And the first version demanded byte equality of the line and got 4408 identical code units
in a different order, which is what established the row above.

**The largest cross-language trap in this contract** is that .NET's `\b` is Unicode-aware and
JavaScript's, without the `u` flag, is ASCII. `парольtoken abcdefghijklmnop` is a string where the
server would leave a bearer token the extension removes. The port answers it with an explicit ASCII
lookbehind, the corpus wraps every shape in Russian and German prose, and planting `\b` back turns
the harness red on exactly that pair.

### The vectors gained a third path: where the notices file is (2026-09-21)

`shared/data-side-vectors.json` already held `settingsPath` and `logsPath` per case, added on
2026-09-18 when the two halves were found to disagree about where a side's settings live. It holds a
`serverNoticesPath` now, for the same reason one step ahead of the defect rather than behind it.

The extension has DERIVED `serverNoticesPath(dataDir)` since 2026-09-17 and has had nothing to read,
because nothing writes it. The moment `coai-mcp` does, the two containers have to agree about WHERE
— and the failure of disagreeing is silent in both directions: the server writes, the extension
reads an empty directory, and every surface goes on reporting half the product exactly as it does
today, with nothing anywhere saying so.

`ServerNotices.PathFor` takes an already-resolved directory and cannot resolve one; the resolver is
`SettingsFile.DataDirFrom`, which has been the one rule since 2026-09-18.

**What the fixture does NOT prove, and it is the honest gap.** Both suites compare their own helper
to the same JSON field, so both would stay green if the field and both helpers were changed to the
same wrong location. The live check — the real binary writing and the extension's own parser reading
— needs a writer, and there is none until story 1.4; it is story 2.4's seam leg, and a reviewer
called it Blocking at this story's code round rather than letting it pass unnamed.

### A third file neither container owns: the credential words (2026-09-21)

The same shape again, and this one carries a SECURITY measure rather than a catalog.

`coai-mcp` writes `server-notices.jsonl` and the extension reads it. **Both halves redact before
anything reaches disk**, so they must redact on the same words — two redactors disagreeing about
whether `sig` names a credential is not a test failure anywhere; it is a secret in a file on one path
and not the other. `shared/credential-words.json` is therefore the third file in `shared/`, beside
the URL vectors and the role seed.

It is consumed the way the role seed is: `coai-mcp` **embeds** it as a manifest resource
(`CoaiMcp.Core.Notices.CredentialWords`), the extension **generates**
`src/credentialWords.generated.ts` from it, and each half asserts its own loader against the file.

**Neither half may read `shared/` at run time**, which is the one thing this contract adds to the
pattern. A published Native-AOT binary and an installed VSIX both run where that directory does not
exist, so a runtime read throws — and because every notice write is best-effort and swallows its
exceptions, the redactor would then run with an empty list and put raw credentials into the file, on
the one machine that matters, silently. Two reviewers found that independently on the plan round. So
**both halves fail CLOSED**: the server throws at construction, and `namesACredential` on the
extension throws rather than answering `false` for everything.

**And the file carries a CORPUS, not only the words.** The role seed is held together by each half
asserting its own loader; that is not enough here, because the two sides also have to AGREE about
what a name means. A C# splitter that disagreed with the TypeScript one about `requestSig`,
`auth-key` or `token2` would leave both suites green while the two halves redacted different
notices. So `cases` is 48 rows of `{ name, credential }` that BOTH suites answer — the same
technique `shared/data-side-vectors.json` uses for the data directory, applied to a judgement rather
than a path.

| | Role seed | URL vectors | Credential words |
|---|---|---|---|
| Server | embeds | reads in tests | embeds |
| Extension | generates a module | reads in tests | generates a module |
| Held together by | each half asserts its loader | one vector file, both suites | one vector file, both suites, **and a shared corpus of answers** |
| On a missing/broken file | broken build, throws | test failure | **both halves refuse to run** |

```mermaid
flowchart LR
    words["shared/credential-words.json<br/>words + 48 answered cases"]
    embed2["coai-mcp<br/>EmbeddedResource"]
    gen2["generate-credential-words.mjs"]
    cw["CredentialWords<br/>throws if absent"]
    tsw["credentialWords.generated.ts<br/>-> namesACredential, throws if empty"]
    notices["server-notices.jsonl"]
    words --> embed2 --> cw
    words --> gen2 --> tsw
    cw -- "redacts on write" --> notices
    tsw -- "redacts on write" --> notices
    words -. "both suites answer the same 48 cases" .-> cw
    words -. " " .-> tsw
```

### A setting that names the CALLER's models, and a file that holds three copies level (2026-09-23)

Issue #117 made the gate's model order a choice per caller kind, and it crosses the seam as
**`COAI_COMMAND_MODELS`** — one JSON key, written by the panel only for a kind whose pair differs from
the shipped one, read by `coai-mcp` per call like every other setting. The same "absent means the
shipped value" shape as `COAI_CONSULTANTS`, and for the same reason: a pristine install sends nothing.

The shipped pairs, and the words every model order opens with, live in **`shared/command-models.json`**
— and they have THREE holders, not two: the server's `CommandModels.Shipped` and
`GateCommands.ModelOrderMarker`, the extension's `SHIPPED_COMMAND_MODELS`, and the bench's own copy of
the marker in `SettingsApplied`, because the bench drives the PUBLISHED server and references none of
its code. Each asserts its own copy against the file in its own suite, the URL-vectors shape rather
than the generated one: eight short strings do not earn a generator.

**A third slot, `coder`, since 2026-10-13** — the subagent model tiers ([PLAN_the_model_order_follows_the_tiers.md](PLAN_the_model_order_follows_the_tiers.md)). Each row of `COAI_COMMAND_MODELS` may now carry `strongest`, `implementation` and `coder`; the boundary is additive in both directions — a server before 0.52.0 drops the unknown field (System.Text.Json ignores unmapped members; measured against the released 0.50.0 by `src_vs_code/scripts/live-command-models-compat.mjs`), and a row from an older panel without it resolves to the shipped coder per field. The panel says when the installed server is older than `CODER_SLOT_SINCE`.

| | Role seed | URL vectors | Credential words | Command models |
|---|---|---|---|---|
| Server | embeds | reads in tests | embeds | a constant, read against the file in tests |
| Extension | generates a module | reads in tests | generates a module | a constant, read against the file in tests |
| Bench | — | — | — | its marker copy, read against the file in tests |
| On a missing/broken file | broken build, throws | test failure | both halves refuse to run | test failure |

### A fifth file neither container owns: what each runtime may be trusted with (2026-10-01)

The question consultant (`todo/PLAN_question_consultant.md`, S1) pairs a model with a prompt that
needs a capability — `none`, `disk` or `web` — and the operator's rule A3 is that an incompatible pair is
**blocked in the UI AND refused by the server**. That is one rule only if both halves decide from one
table, so `shared/runtime-capabilities.json` sits beside the four above: per runtime × capability what
the probe run of 2026-10-01 MEASURED (`confined` · `unconfined` · `default-deny` · `unsupported` ·
`unmeasured`), every row citing its cells in `research/RESULTS_question_consultant_capabilities.md`.
It is consumed the role seed's way — `coai-mcp` embeds it (`RuntimeCapabilities.Builtin`, refused whole
if a pair is undecided) and the extension generates `src/runtimeCapabilities.generated.ts` from it with
`--check` — and held level the credential words' way: `shared/capability-matrix-vectors.json` is one
set of admit/refuse/flag answers that `CapabilityMatrixTests` and `capabilityAdmission.test.ts` both
give, so a pair the panel lets a person save is a pair the server launches, and the reverse.

| | Role seed | Credential words | Capability table |
|---|---|---|---|
| Server | embeds | embeds | embeds (`RuntimeCapabilities`), decides with `CapabilityMatrix` |
| Extension | generates a module | generates a module | generates a module, decides with `capabilityAdmission.ts` |
| Held together by | each half asserts its loader | one vector file, both suites, a shared corpus | each half asserts its loader, **and one vector file both suites answer** |
| On a missing/broken file | broken build, throws | both halves refuse to run | the server refuses to start; the panel's build has no table to generate from |

Nothing else crossed a container in S1: the confinement planner, the sanitisers and the api answering
runtime are `coai-mcp`'s alone ([module_core.md](module_core.md), [module_runners.md](module_runners.md)),
and the tool, the record and the settings that will reach the extension are S2–S4.

**A disk root of the other operating system (2026-10-09).** VS Code's settings are shared by a WSL window and a
Windows window, and each side runs its own `coai-mcp`, so `COAI_QCONSULT_ROOTS` reaches both sides carrying both
sides' folders. Which ones are the OTHER side's — spelled for the other OS and no folder here, because `/work` is a
real folder on a Windows drive — is decided twice — the server skips them (`QuestionRoots.OtherSide`),
the Settings page says so beside them (`pathFamily.ts`) — and held level the capability table's way:
`shared/path-family-vectors.json`, answered by `QuestionConsultSettingsTests` and `pathFamily.test.ts`
([module_server.md](module_server.md), [module_extension.md](module_extension.md)). Since 2026-10-10 the file also holds
the `executable` set — a reviewer's CLI path of the other OS is skipped (PATH lookup) by the extension's writer
(`pathForThisSide`) and by the server's vendor read (`ExecutablePaths.Here`) alike, checked against each other by the
seam leg `seam-cli-path-other-side.mjs` (`research/PLAN_paths_per_side.md` E1).

**A root of THIS OS that is missing is named by both halves too (2026-10-10, the same plan's E5).** coai-mcp's
`--providers` carries `settingProblems: [{key, kind, value, sentence}]` (kinds `missing-folder` / `unreadable-folder`;
the capability listed in `--features`), the extension's own bounded probes (`pathFindings.ts`, `pathProbes.ts`,
`pathWatch.ts`) find the same set and take the server's word for the settings it judges (`agreed`), the generic "did not
understand a setting" toast drops every sentence a problem covers, and the seam leg `seam-path-missing.mjs` holds the
two level. A NAMED data directory that is missing is created by neither half: the extension's directory-making
writers refuse under it (`findingsBoard.refuseUnderMissingRoot`), the notice about it is held in memory rather than
written, and the settings mirror stands aside (`no-data-root`) until the folder exists — so the server keeps reading
its previous settings file, or none ([module_extension.md](module_extension.md), [module_server.md](module_server.md)).
Since the gate's risk consultation on that story, the guard keeps its own state (an absence the disk SAID holds until a
probe confirms the root — a settings change's re-ask or a timeout never lifts it), every folder under the data
directory is made by one maker that never makes a named root (`dataDirMaker.ts`, its refusal a value), the watch
rechecks what it found absent so making the folder is enough to recover, and the modes the extension launches only to
read never make the data directory either (`RoundsDb.PresenceOf` / `OpenExisting`):

```mermaid
sequenceDiagram
    autonumber
    participant Disk as Disk (stat)
    participant Watch as PathWatch + PathProbes
    participant Board as findingsBoard
    participant Writers as Writers (ledgers, store, settings file)
    participant Mirror as Settings mirror
    participant Mcp as coai-mcp --providers
    participant UI as Notice + Settings page mark

    Watch->>Disk: probe the named data root and this side's paths (5 s deadline, one outstanding per path)
    Disk-->>Watch: absent
    Watch->>Board: noteDataRoot(root, absent) + publishFindings(missing)
    Board-->>UI: setting-path-missing once per run with Open in Settings, the value marked missing, the tab counted
    Mcp-->>Watch: settingProblems (key, kind, value) for the roots it judges
    Watch->>Board: agreed findings (the server's word replaces this window's for those settings)
    Writers->>Board: refuseUnderMissingRootOnceSettled(path)
    Board-->>Writers: refused while the absence is kept (pending or unknown never lift it)
    Writers->>Writers: makeDataDirectory: below a named root, one non-recursive mkdir per level, never the root
    Note over Writers: a root gone at the moment of the write is answered as a value, nothing is made
    Mirror->>Board: dataRootMissing()
    Board-->>Mirror: yes, so no-data-root, terminal, not retried and not reported
    loop every 5 s while a path is absent
        Watch->>Disk: recheck(path)
    end
    Disk-->>Watch: here (the folder was made, or the drive mounted)
    Watch->>Board: noteDataRoot(root, here) lifts the kept absence
    Board-->>UI: the notice resolved, the held notice released, the mark gone
    Board-->>Mirror: onDataRootBack, so the mirror writes settings.json
```

### The question card gained a status and the consultants' answers (2026-10-02, S3 of the question consultant)

> **Superseded in v2 (E1.S1, 2026-11-22) — history only.** Escalation cards were removed; nothing writes or reads them any more except the v2 migration, which archives the open ones.

`escalations/<id>.json` has been the one file neither container owns since escalation shipped: `coai-mcp`
writes it, the extension watches it, and neither is the other's caller. S3 added to it, and only to it, what
the gate in front of `ask_human` decides ([module_server.md](module_server.md), *The door to the person*; since
2026-10-03 only the GATE's own question is a card at all — a held gate, or a feature review's second-round
request — and every card says which producer wrote it, `kind: notice | question`; the AI's own questions are
answered `ask_in_conversation` and asked in its chat, *Two doors*): the
server now marks a question nobody answered in fifteen minutes `status: "expired"` in its own file — the AI is
told to ask in the chat, the card leaves the active set, the file stays for the log and the server's own
retention takes it after seven days — and, when the AI declared a production risk, attaches every consultant
row's answer to the card as it settles (`consultantAnswers`), beside `consultId`, `productionRisk` and
`riskReason`. The extension's watcher reads one predicate (`isOpenEscalation`: absent and empty are open,
which is every file written before S3) and draws nothing more yet; the card that folds the answers is S4's.

### Only an answer on the notice card releases a held gate (2026-10-22)

> **Superseded in v2 (E1.S1, 2026-11-22) — history only.** Escalation cards were removed; nothing writes or reads them any more except the v2 migration, which archives the open ones.

The same two files carry the person's decision, and the contract between the halves gained one field each way
([module_server.md](module_server.md), *Only an answer on the notice card releases the gate*; [module_extension.md](module_extension.md),
*Active questions*). **`coai-mcp` → extension:** every card lists the decisions it offers, `decisions` — the `call_human` notice
`["continue","fix","discuss","proceed"]`, an `ask_human` card the first three — and the extension offers a decision only when the
card names it, so a card written by an older server (no list) offers the three it always did. **Extension → `coai-mcp`:**
`answer.json` may now carry `decision: "proceed"` ("Proceed despite the findings"), which the server honours ONLY when the answered
question is the hold's own notice (`kind: notice`) and applies in `resolve` — the one place the stage advances. The calling AI's
`humanDecision` argument no longer decides anything: it is a claim the server refuses, with a sentence naming the card, when it
would have changed the outcome. The claim this makes is the PROTOCOL road: the answer file is writable by any process running as
the user and nothing verifies who wrote it (follow-up: `todo/PLAN_a_signed_answer_releases_the_gate.md`). At the time, `npm run test:seam`
held the two halves to each other with a real binary. That is history only: the seam leg `scripts/seam-held-gate.mjs` was deleted on 2026-11-24 (epoch 3 E1, PR #1037), because the v2 server deletes held gates and `call_human`, so no plan round can end in a held gate and no seam leg tests one any more.

Both directions of the clock are stated rather than hoped: an older extension draws an expired card until it
is answered or swept; a newer extension against an older server sees no status and draws every card, as
before. And the sixth file neither half owns gained one row rather than a sixth file: `qphase/`, the phase
records the gate counts batches into, is in `shared/data-inventory.json` and `DATA_TO_MOVE`, because a move that
left it behind would hand every plan two fresh free batches.

### The person sees the question consultant: three crossings, one new field (2026-10-02, S4 of the question consultant)

Three seams carry S4, and only one of them gained anything on the wire.

- **The settings file.** Eight `COAI_QCONSULT_*` keys cross the seam every other setting crosses — written by the
  panel only when they differ from the server's default (the defaults are read out of the C# by a test), and
  withheld whole while the installed server is known to be older than `QCONSULT_SINCE`, which the tab says in a
  banner. The rows, the custom prompts and the roots ARE the wire format. A shipped prompt's words are an override
  FILE under `<dataDir>/prompts/`, which the server already read override-first (`RolePrompts.Written`); the
  panel now writes and removes it.
- **`--log` gained `questionConsults`** — each question's projected head and its model rows, bounded (100
  questions, 4 000 characters of advice a row). The Logs page's Questions tab reads it; an older server sends none
  and the tab is empty, saying so; an older extension ignores the field. No new one-shot mode.
- **The two record files neither half owns** — `question-consults/<id>.json` and `escalations/<id>.json` — are
  now drawn by the extension's **Active questions**, which replaced the region that drew a waiting question: the
  consulting rows from the one, the person's card from the other, a record bound to a card drawn inside it, so a
  question appears once. The three watchers react to file events within 175 ms and poll only a UNC data folder.

Nothing else crossed: the decisions the tab makes (a refused pair disabled, a flagged pair waiting for its tick, a
disk root refused) are the server's own refusals said first, from the same capability table and the same rules.

### A question row's turn is the consultation's turn (2026-10-07, `research/PLAN_a_question_row_on_agy_is_continued_once.md`)

Inside `coai-mcp`, not across a container: the server's `QuestionRowLaunch` now takes each CLI turn through the
runners' `ConsultantTurn.RunAsync` — the stuck consultant's one-or-two — instead of a single `LaunchOnceAsync`, so a
silent antigravity row (its `run_command` auto-denied headless) is continued once in the same conversation. The fan-out
hands the row its own snapshot comparison as the tree check `ConsultantTurn` asks before a follow-up. Three callers of
`ConsultantTurn` now exist — the consultation, the consultant card's ✓ Check, and a question row — and a change to its
conditions changes all three ([module_runners.md](module_runners.md), [module_server.md](module_server.md)). Nothing
reaches the extension: the record, the reply and the ledger keep their shapes; a turn cut short is written `interrupted`.

### A Vibe disk row reads a PARENT folder of repositories (2026-10-19, `research/PLAN_vibe_reads_a_folder_of_repositories.md`)

Inside `coai-mcp`, across modules, not across a container: the Server's consultation flow — `QuestionRowLaunch` asks `ConsultantPlaces.OneShotAsync` for a
row's place — now EXPANDS a granted root that git does not call a work tree into the repositories beneath it (`ParentExpansion`, with `RepositoryWalk`
over `FolderListings`, `RepositoryFacts` over git, `RepositoryCopier` for every copy), where it used to refuse such a root. The Server reaches
into the Runners for four things: the snapshot copier (`ReviewSnapshots`, the one copy method), `RepositoryIdentity` (the key two git dirs are compared by,
so a linked worktree is told from its main), `HeldFile` / `FolderLock` (a question row's scratch lock: the row holds
`.coai-question.lock` for its whole life, and the consultation beat's sweep removes a `coai-question-*` folder only past six hours AND when it can take that lock),
and `Redaction` (every note a place makes is redacted once, where it is made). Nothing reaches the extension except the help sentence; the row's `note` field
keeps its shape and now also carries what the place skipped. Detail: [module_runners.md](module_runners.md), [module_server.md](module_server.md).

```mermaid
flowchart LR
  subgraph Server["Server (src/Server)"]
    QRL["QuestionRowLaunch: scratch + lock, notes onto the row"]
    CP["ConsultantPlaces.OneShotAsync"]
    PE["ParentExpansion"]
    RW["RepositoryWalk"]
    RF["RepositoryFacts"]
    RC["RepositoryCopier"]
    PS["PanelService: scratch sweep on the consultation beat"]
  end
  subgraph Runners["Runners (src_mcp/runners)"]
    SNAP["ReviewSnapshots: snapshot of the live tree"]
    RID["RepositoryIdentity: git dir and common dir keys"]
    FL["HeldFile and FolderLock: the row's scratch lock"]
  end
  GIT["git rev-parse"]
  DISK[("granted parent folder")]
  QRL --> CP
  QRL -->|"takes the lock"| FL
  CP --> PE
  CP --> RC
  PE --> RW
  PE --> RF
  PE --> RC
  RW -->|"bounded listing"| DISK
  RF --> GIT
  RF --> RID
  RC --> RF
  RC --> SNAP
  PS -->|"removes only when it can take the lock"| FL
```

### The reviewer list becomes the model catalog, and the wire does not move (2026-10-04, E1 of `research/PLAN_one_model_catalog.md`)

`coai.vendors` is now the one list of model INSTANCES: a row gains `name`, `uses` (the non-review features it may
serve), `systemPrompt`, `timeoutMinutes` and `chatStartingPrompt`, and a consultant entry or a question-consultant row
that carried its own definition is migrated — once per settings layer — into a row that reviews nothing, the entry
becoming a reference to it. What crosses the container boundary does not change at all: the extension RESOLVES a
reference to a catalog row back into the definition before writing the settings file (`resolveConsultant` rule (a),
`qconsultSettingsFrom`), and `rowsOnTheWire` keeps a row that serves only resolved features out of `COAI_VENDORS`, so a
migrated setup writes the same file byte for byte and coai-mcp 0.43.0 needs nothing new. The seam's tenth leg proves it
against the real binary. The new row fields cross nowhere yet — the wire is a field whitelist — until E2 gives coai-mcp
a reader for them.

| | Before E1 | After E1 |
|---|---|---|
| Where a consultant's model lives | its own definition in `coai.consultants` | a row of `coai.vendors`; the caller refers to it |
| What `COAI_CONSULTANTS` / `COAI_QCONSULT_ROWS` carry | the definition | the same definition, resolved by the extension |
| Who may set the model keys | any layer, workspace included | the user layer and the side overlay only (`modelKeys.ts`) |
| Which runtime serves the consultant / chat | two TS lists, one C# list, nothing comparing them | `shared/feature-availability.json` — a sixth file neither container owns; generated for the extension, compared with the C# list by `FeatureAvailabilityTests` until coai-mcp reads it (E2.1) |
| Export/import | version 1 | version 2; a v1 file is migrated on import; the setup it replaces is saved first |

**The consultant's whole row crosses — by capability (2026-10-06, finding C2 of the epics 1–3 consultation).** A
resolved definition carried only the five launch fields, so a catalog row's effort, system prompt, timeout, key name,
price and api settings reached reviews but never a consultation. Now, to a binary whose `--features` lists
`consultantRow`, the extension writes the referenced catalog row beside the entry as `row` — the SAME per-row mapper
`COAI_VENDORS` uses (`vendorsWire.rowOnTheWire`) — in `COAI_CONSULTANTS` and in `COAI_QCONSULT_ROWS`. coai-mcp reads it
with the reviewer row's own parser (`ConsultantResolver.OptionsOf`), lays the options over a launch whose identity stays
the entry's, and refuses the consultant by name when the row does not parse. A binary that does not list the capability
is written the bytes it always was; an older one would have skipped the member silently, which is why the gate is a
capability and not a version. The Models card says so when this side's binary would drop a consulting row's settings.

```mermaid
sequenceDiagram
    participant Ext as Extension (settingsShape.envBlock)
    participant File as settings.json (COAI_CONSULTANTS / COAI_QCONSULT_ROWS)
    participant Mcp as coai-mcp
    Ext->>Mcp: --features
    Mcp-->>Ext: [..., consultantRow]
    Ext->>File: {vendor, model, runtime, baseUrl, executablePath, row: rowOnTheWire(catalog row)}
    Mcp->>File: read on start and on change
    Mcp->>Mcp: OptionsOf(row) via ParseVendors, then WithOptions over the entry's identity
    Mcp->>Mcp: launch: row timeout, CLI effort, api module, system prompt frozen in the record, redacted from output
```

### A data folder a person named, and missing: both halves decide alike, and neither makes it (2026-10-12, `research/PLAN_names_and_a_missing_root.md`)

The owner's D3 (`research/PLAN_paths_per_side.md`): a data folder named with `COAI_DATA_DIR` that does not exist is said
and never created — creating it writes into a bare mount point and hides the problem. The extension kept that since
paths per side E5; this makes the SERVER keep it too, and makes the two halves one rule:

- **One decision, two spellings.** The extension's `dataDirFinding` / `findingsBoard.absentDataRoot` and the server's
  `PanelSettings.NamedRootMissing` both ask: is a NAMED root (before the side) confirmed ABSENT? An answer the disk will
  not give (a sleeping share, a refused read) is never "absent"; the default location (no `COAI_DATA_DIR`) and a side
  folder inside an existing root are made lazily on both sides. The seam leg `scripts/seam-missing-named-root.mjs`
  runs the extension's decision beside the REAL binary for the same environments and fails when they disagree.
- **Who stops what.** The extension does not start its own writing launches under a missing root (`consultantsProbe`
  for `--consultants`, `consultantCheckRun` for `--check-consultant` / `--check-model`). The server refuses every writer
  mode itself — exit 74, one stderr sentence naming the folder (the code the extension already words as "could not use
  its data directory") — so a launch from a terminal or an older extension makes nothing either. An MCP CLIENT's launch,
  which the extension cannot stop, gets a refusal-only server: the protocol answers and every tool returns an
  `McpException` naming the folder and "restore it, then restart the MCP server", with no log file, marker, sweep or
  survey.
- **The census crosses the boundary.** `everyServerModeTheExtensionLaunches.test.ts` classifies every mode the extension
  launches and requires each to be run by the server's reader test (makes nothing) or its writer test (refuses), so a
  new launch on either side is red until both halves agree on it.

```mermaid
flowchart LR
    env[COAI_DATA_DIR names a root that is confirmed absent] --> ext{extension}
    env --> srv{coai-mcp}
    ext -->|its own launches| hold[not started; the notice and the page mark say why]
    srv -->|a writer mode, any launcher| w74[exit 74, the folder named, nothing written]
    srv -->|serve, an MCP client's launch| refuse[every tool: McpException naming the folder]
    srv -->|a reader| empty[answers as for an empty store, makes nothing]
```

### A row's prompt cap crosses by capability, and the cap is decided on the server (2026-10-17, `research/PLAN_a_reviewer_is_not_sent_more_than_it_can_read.md`)

One optional field, `maxPromptKib` (whole KiB, 1 to 4096; anything else is no cap), joins a `coai.vendors` row. It
crosses the container boundary the way `timeoutMinutes` does: the model card's number input writes it into the row,
and `vendorsWire.rowOnTheWire` puts it into `COAI_VENDORS` only for a binary whose `--features` lists `maxPromptKib`
(an older binary would skip the member and launch the over-cap reviewer while the card said the row was capped; the
card names that skew instead). coai-mcp reads it into `ProviderSettings.PromptCap` (`Core.Catalog.PromptCap`, which owns
the range, the KiB-to-bytes unit and the inclusive boundary) and reports it back on `providers`, so a caller learns a cap
before it sends a round. The decision itself is the server's alone — the extension never sees a prompt: `RosterBuilder`
measures each reviewer's composed first prompt and leaves an over-cap reviewer out of the round, with the size, the cap
and the cure in the reply. Nothing else crosses: no new tool, mode or table. The same plan moved the plan-stage
`PLAN_INCOMPLETE` fold into the scheduler (`BoundedScheduler.RunAllAsync`'s `settle`), which is inside coai-mcp only.

```mermaid
sequenceDiagram
    participant Card as Model card (extension)
    participant Ext as Extension (vendorsWire)
    participant File as settings.json (COAI_VENDORS)
    participant Mcp as coai-mcp
    Ext->>Mcp: --features
    Mcp-->>Ext: [..., maxPromptKib]
    Card->>Ext: maxPromptKib typed on the row
    Ext->>File: row + maxPromptKib (only when listed)
    Mcp->>File: read on start and on change (PromptCapOf)
    Mcp->>Mcp: RosterBuilder: first prompt bytes vs cap; over the cap = left out, said in the reply
    Mcp-->>Ext: providers: maxPromptKib on a capped row
```

## How the Team server is deployed (2026-09-06)

`coai.remsoft.dev` runs as a **systemd unit on the host**, not as a container, and the reason is the
host rather than a preference: the three vendor CLIs were already installed there
(`/root/.local/bin`, symlinked into `/usr/local/bin`) and every account slot under
`/opt/coai/data/accounts/` was already signed in. An image that installs its own copies adds ~750 MB
to duplicate binaries that are present, and the credentials live on disk either way.

| | |
|---|---|
| `/opt/coai/bin/coai-server` | the Native AOT binary — **21 MB**, holding **19.7 MB** resident |
| `/opt/coai/data` | `vendors.json`, the signed-in slots, sessions, `usage.jsonl` |
| `/etc/coai-server.env` | the configuration, `0600` |
| `/etc/systemd/system/coai-server.service` | `MemoryMax=1500M`, `Restart=on-failure` |
| `/etc/nginx/sites-enabled/coai` | the host edge, TLS by host certbot, proxying `127.0.0.1:8090` |

Nothing of `dew_flow_creds_for_devs` is touched: it has its own site file and its own certificate,
and both services are reached on loopback rather than through a shared network.

**The container is kept and is correct for a fresh host** that has none of this —
`src_server/Dockerfile` installs the CLIs itself and `deploy/docker-compose.yml` runs it bound to
loopback with the same memory ceiling. Of its 1.27 GB, 750 MB is the three CLIs.

Since 2026-12-23 the server runs as its own user, **`coai`**, through the systemd drop-in
`10-own-user.conf` ([deploy/README.md](../deploy/README.md) has its text). It sees an empty `/root` that holds only
the three vendor CLIs, read-only; its home is `/var/lib/coai`. The CLIs are still installed as root, and
the slots kept their sign-ins: each start gives their files to `coai`.

Since 2026-09-11 a reviewer the server launches is **confined to its prompt on the application side**:
the child starts from an allowlisted environment rather than the server's own, so
`/etc/coai-server.env` is not in it; `claude` is additionally launched with every file and shell tool
denied; and the job's `TMPDIR` is the per-job directory the launcher already creates and deletes,
rather than the shared `/tmp` of the host. Both halves are derived from one `Confinement` value, so
a later edit cannot confine half a launch. **This is not filesystem isolation**: `codex` and
`antigravity` are bound to read-only rather than to a directory. The own user keeps them out of `/root`, but
every slot belongs to that one user, so a cross-slot READ is still possible.

## The Windows `coai-mcp` package is wired for signing, and ships unsigned until a provider is active (2026-11-03, 2026-11-04)

An `mcp-v*` release carries six packages. The four Linux and macOS ones are made and attached by their
build legs, as before. The two Windows ones are not: Smart App Control (SAC) blocks an unsigned `coai-mcp.exe`
AND the unsigned native libraries a process loads (`e_sqlite3.dll`, the tree-sitter grammars), so the
Windows package passes through a signing step before it becomes a zip. The signing is not written here: it is the
reusable workflow `dew_flow_release_signing/.github/workflows/sign-windows.yml`, called at a pinned commit (v1.1.0).

**State today: no signing provider is configured, so the Windows zips are still UNSIGNED.** The wiring is in the
workflow and tested; nothing signs until the owner activates a provider (the shared plan's E5 cutover). Until then the
Windows package behaves as it did before this change, and a person with SAC on can still be blocked by it. Do not read
this section as a statement that a released package carries a signature.

```
mcp-binaries (win legs)  builds + tests + packs the FOLDER, runs both carry checks on it,
                         uploads it as unsigned-mcp-<rid>      (7 days; no zip, no checksum, no attach)
mcp-sign                 the shared workflow: signs coai-mcp.exe (own-files) and the declared libraries
                         (extra-files) once a provider is active, keeps a vendor signature, verifies,
                         makes <pkg>.zip + .sha256, uploads them as mcp-<rid>; with no provider it
                         leaves the files unsigned and still makes the zip
mcp-sign-attach          archive-carries.sh and final-zip-layout.sh on each FINAL zip, then (tag only)
                         gh release upload --clobber
mcp-release-complete     needs [mcp-binaries, mcp-sign-attach]; verify-and-publish-release.sh is still the
                         last word on completeness
```

Facts a reader will need:

- **The switch-on period is explicit.** `mcp-sign` passes `required: ${{ startsWith(github.ref, 'refs/tags/') ||
  inputs.required }}` (a tag, or a dispatch that ticks `required`, takes the release path) and
  `allow-unsigned-release: ${{ vars.ALLOW_UNSIGNED_RELEASES == 'true' }}`. While the REPOSITORY variable
  `ALLOW_UNSIGNED_RELEASES` is `true` and none of the six signing variables is set, a tag packs the Windows zips
  unsigned, with a warning and a job-summary banner. Unset, or any other value, means enforcement, and a half
  configuration or a failing provider is red either way. At activation the variable is deleted and the input is
  removed from `mcp-sign` in code; the shared plan calls that step A6.
- **`id-token: write` is held by `mcp-sign` alone**, and the federated trust names this repository's
  `release-signing` environment, which the shared workflow selects by default; no caller passes `environment`.
  `windowsPackageIsSigned.test.ts` fails for a second holder and for a caller that passes `environment`.
- **`mcp-sign`'s `if:` is `!cancelled() && needs.mcp-binaries.result == 'success'`** (and `mcp-sign-attach`'s the same
  over `mcp-sign`), not a copy of `mcp-binaries`' own. That one reads `needs.mcp-draft.result`, which the sign job does not
  need, so the copy would be `null == 'success'` on every tag. The status function is not optional either: an `if:` with
  none gets an implicit `success()` that looks at every upstream job — including `mcp-draft`, which a dispatch skips
  (actions/runner#491) — so the bare comparison skips the dispatch trial. `!cancelled()` replaces it; a failed or cancelled
  build still stops the job. `mcp-release-complete` is tag-only and keeps its implicit `success()`.
- **The shared workflow signs only what is declared** and turns an unsigned PE that nothing declares red:
  `own-files` is `["coai-mcp.exe"]`, `extra-files` is `["e_sqlite3.dll","tree-sitter*.dll"]` — the names the Windows
  publish produces, checked by the test against `shared/kept-grammars.txt`. A library a dependency bump renames fails the
  release that carries it.
- **`archive-carries.sh` lists a `.zip` with `unzip -Z1`** as well as a `.tar.gz` with `tar tzf`; the match is the same
  (basename glob, exact by default), and `TheArchiveCheckTests` runs it on zips built to be wrong. A basename match
  cannot see depth, so `final-zip-layout.sh` also requires `coai-mcp.exe` and the SQLite library directly in the package
  folder, whose name it reads from the zip's (`coai-mcp-<v>-<rid>/`); the same test class drives it.
- **Releases cut before activation say the package is unsigned.** The first signed release is the first one cut after
  the cutover; its notes announce the signature. This change touches only `.github/**`, tests and docs, so
  release-please proposes no mcp release for it.

Plan and verification (V1 trial package, V2 on a SAC machine, V3 after the first signed release):
[../todo/PLAN_windows_code_signing.md](../todo/PLAN_windows_code_signing.md).

## Five gates: the tests gate after the code stage (2026-12-29, issue #1136)

`review_tests` runs on the code session of a branch once its code stage advanced and the tests are written. It checks that the Critical tests are really critical and enough, that the definition of done and the acceptance checks (Claude does the most; a person only what AI cannot) guarantee the change meets its requirements, and that there are as few tests as possible. The count rule (Additional never more than Critical; from six Critical on, at most half) is checked by the server before any reviewer and spends no round. The vendors that review code review tests. Detail: `research/module_server.md`, the `review_tests` section.

```mermaid
flowchart LR
  plan["review_plan"] --> code["review_code"]
  code -->|"tests written"| tests["review_tests"]
  tests -->|"resolve"| done["done"]
```

## Cross-cutting decisions already in force

- **Solution layout follows `dew_flow_creds_for_devs`**: `src_mcp/{src,tests}`, later
  `src_vs_code/`; central package versions; net10.0; `TreatWarningsAsErrors`.
- **Tests are MTP executables** (xUnit v3); `dotnet test` aborts here by design of the toolchain.
- **Logging** per the shared Serilog rule; stdio hosts log console to stderr.
- **The extension's outward `ssh` calls** are two kinds: the press (E2.S2, 2026-11-11) reads a Claude session on a VM the person has not refused, and the timer (E1 of the accounts plan, 2026-11-24) reads which AI programs are signed in there, once every 10 minutes with no press, and — in a build that turns it on — makes Claude Code on the VM call Anthropic with the VM's own login (a NEW edge from a VM to a vendor). A host is contacted unless the person refused it (a "no" is kept in a file of each side of the machine). Both kinds are read-only, bounded, started through `launch` with `shell` false from ONE absolute executable path, the host checked twice by one rule, the options we pass (including `StrictHostKeyChecking=yes`) first on the command line, what comes back parsed by a strict frame and never run, and a log line that carries the host, the session, how the call ended and ssh's own stderr tail — never stdout, an operand or a caught error. Connection sharing is the person's own configuration (residual 9). See *And one arrow OUT of the machine* above and `module_extension.md`, *The remote reader's contract*.
- **The extension appends to ONE VS Code user setting it does not own** (E3.S3, 2026-11-16): `terminal.integrated.commandsToSkipShell`, only after the person presses **Add**, only in the user layer (`ConfigurationTarget.Global`), only the missing ids at the end of a list they already have, from a fresh read taken after the press and checked by a read-back; a workspace or folder list is named once and never written. Held by `skipShellWiring.test.ts`.
- **Conventions** are the `dew_flow_conventions` submodule at `.agents/conventions`;
  `.claude/settings.json` is a byte-identical copy of its reference.
  AGENTS directs both agents to the shared ENTRY and `.agents/PROJECT.md`; CLAUDE imports
  only AGENTS. Local rules live in `.agents/rules`. The extension generates its distributable
  gate body from this pinned source before building, and reviewers sample its canonical rule
  directories. The shared resolver owns applicability; the reviewer sample is not a second selector.
- **The one-off clean-up of old `coai-*` test leftovers imports its move and identity helpers from the pinned conventions reference, not a copy** — `moveToQuarantine` from
  `.agents/conventions/tools/lib/leftovers-sweep.mjs` (which owns the exclusive move and the placeholder checks), and the owner and identity helpers it needs (`readClaimText`,
  `parseLegacyOwner`, `legacyOwnerState`, `processProbe`, `isAskablePid`, `hidepidActive`) from `.agents/conventions/tools/lib/owned.mjs` (decision 11: the pinned mount is the Node
  consumers' interface). `scripts/lib/old-coai-leftovers.mjs` carries no copy of any of them and no seam in front of them (E5 S2-A).

## One path resolver for every decision that follows a link (2026-11-01)

`src_mcp/runners/Files/RealPath.cs` is the ONE place this product resolves a path through links — `realpath(3)`-like, root-down, a link's raw
text pushed in front of the rest, one budget of 40 link expansions, `..` after a missing name or a file fails, a NUL or a path over 32 KiB
fails. It replaced four hand-written walks that took `ResolveLinkTarget(...).FullName` for a link (the target's own folders were never
resolved and a `..` in link text was folded as a string; the document reader read an outside file through it).

**The rule across modules: a resolution failure REFUSES** — refused (a document, a lookup, a consultant's root), "not ours" (a tree to delete),
or "cannot compare" (a path comparison). It is never the spelling; the one named exception is `ConsultationService.RepoIdentity`, an owner label that
is not an access decision. Containment is the caller's decision on the resolved path and the equally resolved root.
A relative request is walked from the already-resolved root (`DocumentReader.CanonicalUnder`), so the links in the root's own spelling — macOS `/var` — do not spend the request's budget of 40.

Consumers: `DocumentReader` (and through it `PanelService`, `FeaturePlan`, `AskGateDesk`), `WorkspaceLookup`, `ConsultationService`
(`RepoIdentity`, `SamePath`), `QuestionConsultSettings`, `WorktreeManager` (the `coai-wt-*` deletion guard), `ReviewTreeRoot` (the review-tree
delete), `WorktreePaths` (`Real`, `Same`), `JunctionsUnix` and `HandleRead` (the read root's canonical path; empty when nothing resolves).
`TheLinkResolverIsOneRoadTests` fails for a second `ResolveLinkTarget`, an unlisted `.LinkTarget` reader, or a new lexical containment shape.
Guarantees, limits and the lexical sites that remain: [../SECURITY.md](../SECURITY.md); the record: `module_server.md`, "Past defects 2026-11-01".

## Additions after the first real runs (2026-08-31 → 09-01)

| What | Where | Why it is here |
|---|---|---|
| Antigravity vendor adapter | `runners/Reviewers/AntigravityRuntime.cs` | Google retired Gemini Code Assist for individuals; `agy` is the migration, and it fits the contract better than anything else here |
| Per-vendor token & cost reading | each adapter's `ReadUsage` | one shared rule is wrong for at least one vendor by a factor of two, silently |
| Prompt catalog + per-round choice | `shared/builtin-roles.json` -> `core/Rounds/RoleCatalog.cs`, panel section | one prompt per role forever is the right default and the wrong ceiling |
| Settings re-read per call | `src/Server/PanelServiceHost.cs` | a setting that applies only after a client restart is a setting nobody can tell is broken |
| Spending ledger + chart | `src/Server/UsageLedger.cs`, `src_vs_code/src/usage.ts` | spending spans sessions and must outlive them |
| Audit trail per reviewer | `src/Server/RoundAudit.cs` | a gate that cannot say why a reviewer did not review cannot be trusted with a verdict |
| Evidence kept for unparseable answers | `runners/Reviewers/ReviewerExecutor.cs` | the one failure whose raw text IS the diagnosis |

## The corpus crosses both halves (2026-09-16)

The defect corpus is the first feature whose state is written by one half of this product and
displayed by the other, so it is worth naming here rather than only in the two module documents.

```
coai-mcp --collect-bugs          the extension (Bugz section)
   writes findings.collect_*            |
   writes collect_runs  <-------------- spawns, then polls
          |                             |
          +--> coai.db <--- coai-mcp --bugs-json --> { funnel, candidates, lastRun }
```

**The panel owns no SQLite.** It reaches the database only by spawning the server, which is why
`--bugs-json` grew a `lastRun` object rather than gaining a second mode: one question, one spawn.
It is also why the run state has to be *persisted* rather than held in the webview — the two sides
are separate processes and the database is the only channel between them.

**The wire field is optional in both directions.** An older server emits no `lastRun`, and a panel
reading that must show "no run has ever started" rather than "unavailable". This product has
shipped its two halves out of step before, and the rule that came out of it is that a new field is
measured against the OLD counterpart before it ships.

**A sweep runs on BOTH modes.** `--collect-bugs` sweeps before it starts, and `--bugs-json` sweeps
when it opens the database — because the panel only ever calls the second one. Without it an
abandoned run reads as `running` for ever, the Collect button stays disabled, and the only thing
that would clear it is a collect the button will not start. The sweep is safe from a reader because
staleness is decided by a heartbeat, so a run happening in another process right now is untouched.

## The boundary the corpus crosses (2026-09-16)

```mermaid
flowchart LR
    subgraph local["one machine — nothing here opens a socket"]
        findings[("gate findings<br/>coai.db")] --> collector["collector<br/>--collect-bugs"]
        collector --> pairs[("collect_pairs")]
        pairs --> page["review page<br/>a person picks keep<br/>and may write a comment"]
        page -- "keep and comment, one write" --> pairs
        pairs --> upload["coai-mcp --upload-pairs"]
    end
    subgraph public["anywhere"]
        ingest["coai-bugs<br/>POST /ingest"] --> alphabet{"alphabet check<br/>whitelist"}
        commented["coai-bugs<br/>POST /ingest/commented"] --> alphabet
        alphabet -- refused --> nowhere["stored nowhere<br/>answered with the word"]
        alphabet -- admitted --> rule{"CommentRule<br/>length, controls"}
        rule -- refused --> nowhere
        rule -- admitted --> quarantine[("quarantine<br/>+ comment")]
        quarantine --> promote["--promote<br/>a person reads it"]
        promote --> corpus[("corpus<br/>+ comment")]
    end
    upload -- "language + 2 skeletons" --> ingest
    upload -- "language + 2 skeletons + a person's comment" --> commented
```

**Everything left of the line is local.** The collector reads `coai.db` and a git history; the review
page reads pairs and writes one person's decision — and, since story 4.2, their comment, through
`--pairs-decide`. Nothing there opens a socket; `--upload-pairs` is the one thing that does.

**Four fields cross the line, and the fourth is the only one a person types** (widened once, epic 4
of `PLAN_the_review_page_can_be_read.md`). Language and the two skeletons are derived and anonymised;
the comment is written into a box that says, beside it, that it leaves the machine in public and
unanonymised — the operator's decision of 2026-09-18. A test names the four
(`OnlyFourFieldsLeaveTests`). What stays behind is not incidental: the finding id is a pointer into
somebody's database, the symbol is a name, and the severity, category and title are the reviewers'
own prose about somebody's code.

**A comment travels on its own ROUTE, which is the whole of the version negotiation.** A batch in which
any pair carries a comment goes to `/ingest/commented`; every other batch goes to `/ingest` with the
bytes it always sent. A server older than `bugs-v0.3.0` has no commented route and answers 404 with
nothing written, so no rollout order can make an old node take a comment and drop it — which a
capability probe could not have promised, because it reaches one node while the POST reaches another.
`/ingest` refuses a pair carrying one rather than dropping it. The comment is outside the pair's
identity (`PairId.Of` hashes three fields), so one skeleton pair from two people is one row, the first
comment stays, and the second is TOLD — and the same words sent again after a lost answer are held,
not lost. The two halves hold the length limit against `shared/comment-limit.json`, and a live test
checks it against the running binary.

**The page's row is wider than the send's, and they are two types** (2026-09-18). The review page
now reads the repository path, both commits, the file and line, and the reviewers' `why` and `fix`
— all of it local, none of it anonymous — through `ReviewPair`, a record `--pairs-json` answers and
`UploadRun.Wire` never sees. The send still projects `StoredPair`, and
`TheWhereAndTheWhyAreOnThePagesRecord_AndNeverOnTheSends` pins that the two do not share those
fields: a wider page never widens the line.

**Both sides validate, differently.** The client asserts a blacklist because it holds the original;
the server asserts a whitelist because it never will. Neither is redundant — a client defect is
exactly the case where the first check is the one that failed.

`coai-bugs` is a separate binary rather than a route on `coai-server` because that server sits behind
Entra and a domain allow-list, which is load-bearing there and exactly wrong here: anyone should be
able to contribute, not only people with a Team server.

## What runs now: external roles as detached jobs (2026-11-23, v2 epoch 3 E1)

Added after the v2 sections above; it does not replace them. The older `roles` answer (which model each role runs) is unchanged and is the input of the router.

- **Role jobs.** `start_role`, `role_status` and `role_cancel` run a role (today `probe` and `ba`) as a job of its own process, `coai-mcp --role-run <jobId>`, started detached (`systemd-run --user` with a memory limit, else `setsid`, on Windows a detached `CreateProcess`). It outlives the call, the server and the session. **The job folder `<dataDir>/roles/jobs/<jobId>/` is the authority**; RoundsDb `role_jobs` and `role_attempts` are only a projection. A runner holds an OS lease; each takeover raises a `generation`, and a stale holder refuses to write. `lost` means the lock is free; a stale heartbeat is `stalled`.
- **Router and failover.** A pure router (`core/Roles/RoleRouter`) turns role, caller model and task facts into an ordered model list, or a refusal; important tasks take the `important` list. The whole list is checked before the first launch. A limit, a refusal (the role's own `status: "refused"`) or a crash moves the job to the next model at once; a spent quota, missing CLI or lost sign-in also skips that vendor's other models; cancel, a changed working tree and an invalid output end the job. Each switch is one log line and one `role-model-switched` notice naming the vendor.
- **Work plan.** `validate_work` and `coai-mcp --validate-work` check a YAML feature tree against `shared/work-plan.schema.json` and the work-method rules with the device's limits; a strict YAML reader (no anchors or tags) reads it.
- **BA role.** `start_role role: "ba"` on an epic without stories: the model answers one JSON object (no paths), coai validates it over an overlay, repairs at most twice in the same session, and publishes the YAML atomically (a staging folder, one rename, `ba-manifest.json`). `coai-mcp --role-delta <jobId> --at <commit>` measures how much the orchestrator changed (pass below 0.20).
- **Model names.** claude does not refuse an unknown model name; it runs and bills its default. So `shared/role-model-names.json` allows, for claude, only the four aliases and an explicit list of verified full ids (each with its source), never an id by shape; codex and agy have their own lists. A name not listed is refused before any launch, naming its setting. Details: [module_server.md](module_server.md) and [module_core.md](module_core.md), sections *What runs now*.

### The coder job and the review gate, and the units a coder's work runs in (2026-11-26, v2 epoch 3 E2)

**Two modules now talk across a branch name.** `start_role role: "coder"` (module_server, `RoleJobs/Coder*`) makes a worktree and a branch `coder/<jobId>` of the repository, and records in its `job.json` the plan it was started under (`CoderPlanLink`: the branch the repository was on, the feature session of that branch, the plan's blob hash and commit). The review gate (module_core `Rounds/RoundMachine`, module_server `PanelService`) then meets that branch as a session of its own: when a session is opened for `coder/<jobId>` and the binding holds (the same job, the same plan blob, the plan round of the feature session that PROCEEDED), `RoundMachine.InheritPlan` moves the task session straight to its code stage with `PlanProceeded` true and records what it inherited. A session that has begun its own plan stage, a document session and a feature session never inherit; a branch that is no coder job's is judged exactly as before. Nothing here makes a session proceed without that record: the plan was judged once, on the feature, and the coder's task is its tasks.

**What the coder's work runs in.** Every process of a coder job is a named `systemd-run --user` unit made by one description (`runners/Toolchain`): the coder's unit (the claude CLI, the network of its vendor, the worktree the one writable source folder, the main checkout HIDDEN (an empty read-only tmpfs; only its `.git` is bound back, read-only, because git reads the objects through it) and the coder root read-only, `/home` and the rest of the host hidden, the person's sign-in bound read-only into its own home, or no sign-in at all and a pool key on stdin), and the units of the CHECKS (the toolchain file's build and test, run as the same user with a private network for the tests and the host's for the build). A check unit sees the worktree writable, the main checkout hidden the same way (the untracked files of the checkout — `.env`, local settings — are in no unit: the E2 code gate, finding A; only its `.git` is bound read-only), the submodules of the base commit as read-only mounts, and of the job folder only the folders the checks use — never the coder's folder, another job's folders, the key pool or the person's sign-in; each unit is proved from inside by a preflight before it is used (a measure that was only requested is a comment). The checks run on a commit coai made, in the coder's worktree, after each turn, and a red run goes back to the same coder session as a fix turn, up to a cap. Details: [module_server.md](module_server.md) (the units, the preflight rows, the retention), [module_runners.md](module_runners.md) (the property lists, the held-file take), [module_core.md](module_core.md) (the toolchain file and the report schema).

**The claude key pool.** A coder job of claude models runs on a key of a pool that lives in the data folder (`<data>/keys`, one file a key, a list file with the ids and the state; the key's text is never in argv, a log, the ledger, a notice or a record). `--keys` is the one-shot mode that manages it; a launch takes a key by a rotation, puts it on the unit's stdin, writes its id into the ledger line and the attempt, and a limit puts that key in a cooldown and the job goes on with the next. A person's own sign-in is used only when a device switch says so. Details: `v2/epoch-3/e2-coder-one-task/KEY_POOL_SPEC.md` and [module_server.md](module_server.md).

### Scout, judge, the plan folder, the coder's vendor seam and failover across vendors (2026-11-26, v2 epoch 3 E3)

Added after the E2 section above; it does not replace it. Three flows cross module boundaries. The main AI is the caller of all of them; coai-mcp is the only half that runs (the extension and the Team server are not involved).

```mermaid
flowchart LR
    AI[main AI] -->|start_role scout / judge| SVC[RoleJobService<br/>module_server]
    SVC -->|detached runner| RO[ReadOnlyRoleWork + RoleFailover]
    RO -->|read-only launch| CLI1[vendor CLI<br/>consultant adapters]
    RO -->|the answer| RD[strict readers + RoleEvidence<br/>module_core]
    RD -->|a cited file, one road| REPO[(repository at HEAD)]

    AI -->|review_plan featureFolder| FP[FeatureFolderPlan<br/>module_server]
    FP --> GW[GitWorkFolder<br/>module_runners]
    FP --> WP[WorkPlanValidator + WorkPack<br/>module_core]
    WP -->|pack text + approval id| REV[reviewers<br/>every provider]
    FP -->|PlanSource origin folder| SESS[(session store)]

    AI -->|start_role coder| CW[CoderWork + RoleFailover<br/>module_server]
    CW -->|plan bound?| FB[FolderPlanBinding]
    FB -->|pack rebuilt at the base| WP
    CW --> IS[CoderInstructions<br/>one check unit, no network]
    CW -->|per model: Resolve vendor| VS[CoderVendorSet + table<br/>shared/coder-boundary-releases.json]
    VS -->|ICoderVendor| BND[CoderBoundary.For vendor<br/>module_runners]
    BND -->|one named systemd-run unit per turn| CLI2[vendor CLI as a coder]
    CW -.->|vendor left| LV[LeaveVendor<br/>delete the left vendor's sign-in file]
```

**Scout and judge (SPEC section A).** `start_role` with `role: "scout" | "judge"` is two more cases of the detached-job road the BA already uses; the job runs `ReadOnlyRoleWork` through `RoleFailover` with two repair turns in the same session, no coder, no OS layer. The model answers ONE JSON object; the readers of module_core (`ScoutOutput`, `JudgeOutputReader`, `shared/*-output.schema.json`) judge its shape and count characters as Unicode code points, as the schemas do; `RoleEvidence` checks every `{file, line, text}` it cites against the repository at HEAD through one road (a path that may not be opened is an error of the answer, a text that is not on the line is `verified: false`). A changed working tree ends the job (`tree-changed`) and never fails over. The judge is routed as the `important` list and `JudgeRoute.Narrow` refuses a named model outside it.

**`review_plan(featureFolder)` and the coder's binding (SPEC section B).** The third plan input crosses four modules: `FeatureFolderPlan` (server) reads a COMMITTED work-plan folder through `GitWorkFolder` (runners), validates it with the device's limits, and hands it to `WorkPack` (core), which orders the scope topologically, composes the text the reviewers read and computes the approval id over every packed file by its blob id and every outside dependency by its node and title. For EVERY scope the text also names the outside dependencies, the same nodes and titles as the `D` lines of the approval. The round records `PlanSource` with origin `folder`, the approval id and the id of the text. A coder job started on that branch is bound by `FolderPlanBinding`: the task must lie inside the scope, the base must descend from the round's commit, and the pack rebuilt at the base must have the approved id; when it does not, the first path or node that differs is named.

**The coder's vendor seam, the table and the instruction step (SPEC sections C and D).** Every coder launch goes through one seam: `ICoderVendor` (module_runners, `runners/Consultation/CoderVendors.cs`) gives the probe, the argv, the unit's properties, working directory, environment, home and sign-in recipe of a vendor; `CoderVendorSet` asks the ONE table, `shared/coder-boundary-releases.json`, which vendors ship (a verdict of `ship` AND the mark `launchable`; claude is always one). A vendor is launchable only when its verdict is ship AND its row carries the mark `launchable` (the owner's condition of 2026-11-26: the mark is turned on by ONE commit after the must-changes of the judgement are built and green; it is on for codex since s5 t5 and for agy since s8 t6): the table's history of measures (the key `measured`) is information, and **no CLI release, version or hash of any vendor ever stops a job** (owner decision of 2026-11-26) — an older, a newer or an unreadable release is launched, and the job's attempt and the coder's envelope name the installed release beside the last measured one. What still refuses asks the CLI what it does (a flag its help does not declare). The table holds codex and agy with a verdict of ship and the mark on, and `CoderVendorSet.Shipped` implements both (`CodexCoderVendor`, `AgyCoderVendor`), so the product launches claude, codex and agy; `CoderRoute.Narrow` drops a vendor that is not launchable (a verdict of refuse, the mark off, or no type built) from the route with the reason, and a model the caller named on one is refused before any folder. Before any model is launched `CoderInstructions` runs the one command `.coai/toolchain.yaml` declares at the base commit (if any) in a check unit with no network; its output reaches every vendor's prompt as one block, and a step that cannot run ends the job with no launch. A credential found in the output stops nothing: the job goes on and coai records the class and the line (envelope, one `instructions-secret` notice, the log), never the value.

**Failover across vendors.** The failover loop of E1 and E2 now crosses vendors without a new rule: a limit, a refusal or a crash puts the worktree back to the last coai commit, and the next model starts from turn 0 in a new session whose handle is bound to ITS vendor, with the vendor's own prompt and the instruction block again; the fix-turn count is the job's; a spent quota skips only that vendor's other models; one log line and one `role-model-switched` notice name the vendor the repository text now goes to. Three things are specific to leaving a vendor. (1) **No unit holds another vendor's sign-in:** every launch of a vendor other than claude runs on a host with the person's claude sign-in file NOT bound and the claude key pool hidden (`CoderBoundary`, its preflight asks both from inside). (2) **What the left vendor kept is deleted before the next unit starts:** `RoleFailover.VendorLeft` calls `CoderOsLayer.LeaveVendor`, which deletes the vendor's sign-in COPY (the copy that `SignInCopy` made for codex or agy, or the empty place a bind of a real file left in the job's home), never following a link out of the home; a file that cannot be deleted ends the job `coder-boundary`, and one that is absent (the vendor never got as far as its folders) is nothing to delete. (3) **It never runs beside a live unit:** a coder unit that could not be stopped is `UnitNotStopped`, a job-ending `coder-boundary` of kind `unit-not-stopped`, so no later attempt, deletion or vendor starts while the old unit may still be writing. The failover tests across vendors use two test vendors that reuse claude's argv under another id (`ACoderFailsOverAcrossVendorsTests`); the real codex and agy coders are exercised by their own classes (`ACodexCoder*Tests`, `AAgyCoder*Tests`, `ASignInCopyTests`) and by the real runs named in [module_tests.md](module_tests.md), not by a failover between them. Details: [module_server.md](module_server.md), [module_core.md](module_core.md), [module_runners.md](module_runners.md); the scenarios are in [module_tests.md](module_tests.md), section *v2 E3*.

### The work scheduler across the modules (2026-12-02, v2 epoch 3 E5)

`start_work` (server: `Tools.cs`, `WorkService`) checks the request against git (`core/Work`: the plan loader and validator, `WorkGraph`), takes the repository-wide claim of the integration branch, makes the job of the role `work` and returns. The detached runner (`--role-run`, the role of E1) runs `WorkRunWork`: for each ready task it takes a heavy slot (`runners/Slots`: the broker over the host's slot folder) and starts a coder job through the one start road of E2 (`RoleJobService`: the worktree, the OS layer, the checks in `CheckBoundary`); a green head goes to the code gate (`TaskGate` over the same `PanelService` as `review_code`), whose findings wait in the run's folder for the main AI's `resolve` or for the resolver (a read-only role job); the lane then makes a candidate in the object store (`runners/Worktrees/CandidateGit`), checks it in the same boundary in a worktree of its own (`CandidateWorktree`, `CandidateChecks`) unless a green record stands for its check id (`IntegrationRule`), and moves `work/<feature id>/<epoch id>` with `AdvanceAsync`, inside the fence of the run's job lock. The decisions are in `v2/architecture/server.md` section 26, the module notes in `module_core.md`, `module_runners.md` and `module_server.md`, and the scenarios in `module_tests.md`.

### A caller can have several consultants (2026-12-10, E1 of `todo/PLAN_cons_asks_several_consultants.md`)

Both halves are done: the server (E1, [module_server.md](module_server.md)) and the extension (E2, [module_extension.md](module_extension.md)). The server half: the setting reader takes an `also` list per caller kind (the binary lists the feature `consultantsMany`, which the extension reads before it writes `also`); `cons` asks all of a caller's consultants
at once and returns one reply (a single consultant's reply is unchanged, byte for byte); a follow-up and a close take the call's id or a member's own id. Across the seam: health files are keyed per consultant (the kind for the
first, `also-<kind>-<name>` for a further one), `--consultants` has one row per consultant with a `consultant` member (the first row of a kind keeps its place), and `--check-consultant` takes `--consultant <name>`.
Moving the `<kind>` health files when the person changes which consultant is first is the extension's, in the same write as its settings save (E2), and the Cons tab draws one health block and one Check per consultant. The two halves spell the health key alike on every OS. Details: [module_server.md](module_server.md) and [module_extension.md](module_extension.md).

### The data folder is backed up by a detached process (2026-12-11, E1 and E2 of `research/PLAN_data_folder_backup.md`)

The serving `coai-mcp` never copies a byte and never opens the backup folder. After its start is ready and a delay it looks at local files and, when a backup is due, starts a detached `coai-mcp --backup --if-due`; that process is the supervisor, it holds the lease on this side's data folder, and it starts the worker that makes every call on the backup folder. A person's press (`--backup --start-new-series`, `--backup --detach`) enters through the same two processes.

```mermaid
flowchart LR
    S["serving coai-mcp<br/>BackupScheduler: ready, delay, every 30 min"] -->|"local files only: settings, state.json, lease probe"| D{"due?"}
    D -->|"no"| S
    D -->|"yes: DetachedLauncher, settings in the unit"| V["supervisor: coai-mcp --backup --if-due<br/>lease, state.json, limits, notice"]
    V -->|"kills on a limit"| W["worker: coai-mcp --backup --worker<br/>snapshot, hash, copy, verify, complete.json last"]
    W --> F[("backup folder: coai-backups/name/<br/>7 dated restore points")]
    V -.->|"reads local files"| L[("data folder: backup/state.json, lease, progress")]
    X["--backup-status"] -.->|"local files only"| L
    R["coai-mcp --backup-restore<br/>pin, no-follow reads, every hash, staging, move into place"] -->|"reads, and pins the series"| F
    R -->|"writes a NEW folder only"| N[("restored folder<br/>never the data folder in use")]
```

The detached run outlives its session (a `systemd-run --user` unit on Linux, `setsid` where there is none, `CreateProcess` on Windows) and finds its settings because the launcher gives them to the unit on every road (the spec's value over the caller's); the serving process does not wait for it, so a backup, a slow share or a missing folder cannot delay the start. Details: [module_server.md](module_server.md), the start-budget tests in [module_tests.md](module_tests.md).

The database is read by SQLite by path, so the worker first opens `coai.db` by the no-follow handle road and refuses `source-redirected` when SQLite's connection is not on that file (Linux; the Windows and macOS limit is in module_server.md). A folder of the data folder that is there but cannot be read fails the run `source-unreadable` and is never dropped silently.

A restore (`coai-mcp --backup-restore`) is the other direction and never writes into the data folder in use (a target that is it, inside it or around it is refused, real paths compared): it pins the series in the home, reads each file of a restore point by the no-follow road, checks every hash, and writes a staging folder, which it puts in place in one of two ways. A target that does not exist yet gets the staging folder beside it, and the staging folder is renamed into place. A target that exists and is empty (a folder picker's folder, a drive root, a mount point) gets the staging folder inside it, and the staged entries are moved in one by one, so the target itself is never renamed or removed. The extension starts it detached (`--detach --status-file <file>`, the road of `--backup --detach`), so no clock of the caller can kill a long restore; it writes how it goes into that file, whole, every five seconds and at the end, and a restore that was killed leaves a staging folder with an unlocked owner marker that the next restore into the folder removes before it judges the target. It ends with a pass that writes the rounds the database snapshot missed from the restored session files. The same road is the only way anything reads the home's markers and manifests, because the share is not trusted. Details: [module_server.md](module_server.md).

A restore by hand (`scripts/backup/restore-by-hand.sh`, `.ps1`) does the same walk with the same refusals and, when `coai-mcp` is on the path, ends with `coai-mcp --backup-restore --repair-rounds <folder>`, the pass that writes the rounds of the session files that the database snapshot lacks. The scripts refuse, before any staging folder is made, a target that is the data folder in use (`COAI_DATA_DIR` with `COAI_DATA_SIDE`, else the user's default folder), inside it or around it, comparing real paths as the command does. The staging folder (a name of its own making, made by the script so one that was already there is never removed) is inside an existing empty target and beside one that is new, so a folder picker's folder is never renamed; the scripts read the manifest once, stop a database that unpacks past the size its manifest declares and say progress on stderr (a line every 1000 files or 10 s, and, while one file of 4 MiB or more is copied, hashed or unpacked, a "still working on" line every 10 s, so a big database on a slow share is not a silent wait); a restore's pin and a prune's decisions share one lock in the home (`pins/.lock`), and a run fences the folder of an earlier run it cannot prove dead (a file at its dated name), so a late worker cannot publish.

The extension is the person's side of it (E4, [module_extension.md](module_extension.md)): two per-side settings (`coai.backupDirectory`, `coai.backupSchedule`) written into the settings file the server reads, a Backup block in Settings > MCP that shows what `--backup-status` answers and presses `--backup`, `--backup --start-new-series`, `--adopt-series` and `--backup-restore`, and one `--backup --detach --if-due` spawn from the install module at a window start, which exits at once when nothing is due. The move of the data folder offers its old drive as the backup folder, and the delete of the old folder refuses while a backup home is inside it. Across the seam the extension sends nothing but the two settings and argument lists; the server stays the only program that touches the backup folder. In the same change the Windows detach stopped handing the caller's `COAI_CLAUDE_*` key-pool variables to the program it starts (one list of the family, `ProcessEnvironment.IsPoolKey`, for every launch road).
