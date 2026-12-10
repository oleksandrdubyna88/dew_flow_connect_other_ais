# module: core — findings, sanitizer, counting, rounds

> `src_mcp/core/CoaiMcp.Core` — the pure project. No Process, no HttpClient, no filesystem;
> everything is a pure function under a unit test (`ArchitectureTests` holds the process/network
> line by assembly references; filesystem stays out by review — it is not visible as a reference).

## Purpose

Everything that decides whether a round passes, isolated from everything that runs a round. The
runners (epic 03) and the server (epic 04) carry data to and from this module; they add no rules.

The optional security lane's pure classifiers and evidence contracts live in `Security/`.
`SecuritySignals` classifies bounded committed patches, including removed code. Markdown and
reStructuredText cannot alone activate an application audit; executable source in a documentation
or test folder still can. SQL routing combines database terms with bounded, non-backtracking matches
for query/execution calls and SQL statements, rather than generic prose words such as `where` or
`update`. These are routing hints, not vulnerability claims. `SecurityContext` retains supporting
material when another file activates a module, fences it as data, and reports omitted coverage.

## v2: four outcomes, and no state in which the machine waits (2026-11-22, E1.S1)

`RoundVerdict` is a closed hierarchy of four records — `Proceed`, `Revise`, `GoodEnough`, `NotReviewed` — and `RoundMachine` has no
transition that waits for a person. The held gate (`HumanGate`), hold questions, request questions, `escalationsUsed`, the per-stage policy
(`StagePolicy`, `EscalationStep`, `PanelConfig.OnExhausted`/`Autonomous`) and the verdicts `continue_anyway`, `call_human` and `escalated` are gone from the
types. Where v1 called a person, v2 ends the round (`AutoVerdicts`, below): nobody answered is `NotReviewed`, rounds spent is `GoodEnough`, and a
`resolve` is the one door the stage advances through. A session file an older build wrote still loads — the removed members land in the `Unknown`
bag of `SessionState` and `PanelConfig`, which a save writes back — and `LegacyHold` reads the bag so the v2 data migration can find held sessions.
Everything below that still says "held", "escalation", `call_human` or "person" in an older section is history of the v1 gate unless it says v2.

## Flow

```mermaid
flowchart LR
  raw[vendor answer] --> GP[GeminiPayload.Extract\nenvelope → fences → balanced braces]
  GP --> RP[ReviewParser.Parse\nnamed per-entry rejections]
  raw2[codex -o file\nschema-bound] --> RP
  RP --> DD[FindingDedup.Merge\ncategory+file+±5 lines+same remark]
  DD --> GR[GateRule.Evaluate\nblocking+major, prior rejections discounted]
  GR --> RM[RoundMachine.CompleteRound\nverdict: proceed / revise / good_enough / not_reviewed]
  RM --> RES[RoundMachine.Resolve\ndecisions with reasons → next round's memory]
  RES --> DB[(rounds database\nwhat was decided)]
  DD --> SF[StuckFindings.SurvivedAcceptance\nthis round vs earlier decisions of the same stage]
  DB -. read by the server, never by Core .-> SF
  SF -. measures, calls nothing .-> AU[audit line + consult_missed]
```

> `SurvivedAcceptance` is pure and lives here; the earlier decisions it compares against do NOT. The
> session state carries rejections forward (the discount rule needs them) and not acceptances, so the
> server reads them out of the rounds database and hands them in — which is why the call site is
> `PanelService`'s projection and not `RoundMachine.Resolve`. (gemini, story 6's second code round,
> against a first draft of this diagram that drew the arrow the wrong way round.)

## Core entities

| Type | File | Role |
|---|---|---|
| `Finding`, `NormalisedReview`, `RejectedEntry` | `Findings/Finding.cs` | the normalised remark; rejects are named, never dropped |
| `FindingSchema.Json` | `Findings/FindingSchema.cs` | THE one copy of the wire contract (codex `--output-schema`, Gemini prompt) — pinned by SHA-256 |
| `FindingSchema.FeatureJson`, `SchemaFile`, `SchemaShape` | `Findings/FindingSchema.cs`, `Findings/SchemaFile.cs` | the feature reviewer's shape: `Json` + `sourceRequests`, DERIVED; one file per shape on disk |
| `SourceRequest`, `NormalisedReview.SourceRequests` / `RejectedSourceRequests` | `Findings/Finding.cs` | a feature reviewer's request for code, validated at the parser; a bad path is a named rejection |
| `RepoPaths` | `RepoPaths.cs` | whether a path names something INSIDE a repository — lexical; moved here from `GitHistory` |
| `ISourceOutliner`, `OutlineLanguage`, `SourceOutline`, `OutlineLimits` | `Outlining/ISourceOutliner.cs` | the seam of the body-free outline (seven languages); implemented in `CoaiMcp.Normalizer` |
| `FeatureBudget` | `Feature/FeatureBudget.cs` | the feature review's byte budgets, each traced to a measurement (plan §6, S0.2) |
| `SourceBudget` | `Feature/SourceBudget.cs` | every cap of source on demand in ONE place — 8 requests a turn, 64 KB a turn, 128 KB a reviewer, 400 lines a slice, 16 KB for a whole file, 3 overloads, 20 names in a refusal; the turn cap is the feature-pack trial's correction of the plan's 48 KB |
| `SymbolLookup`, `SymbolMatch` | `Feature/SymbolLookup.cs` | a declaration by the name a reviewer WROTE — `Cart.Add`, `Point::fmt`, `App\Billing\Invoice::total`, a file-scoped namespace in front — against the outline's chains; overloads capped, a miss lists the file's names; pure |
| `CredentialFiles` | `Feature/CredentialFiles.cs` | the fixed NAME shapes source on demand never serves (`.env*`, `*.pem`, `*.key`, `*.pfx`, `*.p12`, `id_rsa*`…) — and deliberately not the credential words, which refused `Auth.cs` and `tokens.rs` in the trial |
| `ServedSlice`, `SourceRefusal`, `SourceSpend`, `ServedTurn`, `SourceFence` | `Feature/SourceSlice.cs` | what a turn of source on demand came to: slices fenced with path, lines and commit, refusals with their sentence, and the reviewer's spend carried to the next turn |
| `Redaction` Moonshot id | `Notices/Redaction.cs`, `src_vs_code/src/notifications.ts` | the `moonshot-id` pattern (story 2, 2026-10-20): `org-` or `ak-` plus 8–4096 of letters, digits, `_` and `-` (the WHOLE run is masked: the real id shape is not measured; widened 2026-10-22 from letters and digits only, so an id with an underscore or a hyphen in it is masked whole, not left readable or half-masked, and a first bound of 128 left a readable suffix on a longer id — code gate G-C) with AT LEAST ONE digit in its first 128 characters, in both halves byte for byte (`run-parity.mjs`; the new shapes are in `noticeShapes.ts`), so `org-settings-panel` and `org-settings_panel` stay; it is the fourth secret shape, in `Patterns`, `Secrets` and `Shapes`. **Where it applies (K6 of the code gate):** the vendor sentences the reviewers' summary, ledger and log write, the secret check that refuses a consultant context bound for an internet row (`SecretCheck`, class `moonshot-id`, pinned by `SecretCheckTests`) and the text a served file passes through — an account id is a personal identifier, so refusing to send it out is the conservative choice |
| `Redaction.SafeSource` | `Notices/Redaction.cs` | the notice redaction's passes over a FILE — layout kept, nothing cut, fail closed — the one road served content takes |
| `PrivateKeyBlocks` | `Notices/PrivateKeyBlocks.cs` | the pass every `Redaction` call runs FIRST (2026-09-27, epic 3's code round): a PEM private-key block taken out header to footer — every variant (`RSA`, `EC`, `DSA`, `OPENSSH`, `ENCRYPTED`, `PGP … BLOCK`, plain), across real line breaks and JSON-escaped `\n`, each line inside it one `[redacted]` after its indentation so a served file's line count survives, a header with no footer losing the run of key-looking text after it. Procedural and linear — `IndexOf` from the furthest point known to hold no footer — because a body-between-markers PATTERN searches `headers × bound` against text made of footerless headers; the contract is `src_vs_code/src/privateKeyBlocks.ts`, byte for byte, held by `run-parity.mjs` over seven key shapes crossed with every wrap. The five one-line patterns had no name for a key body: a committed `service-account.json` was served with only its `-----BEGIN` taken out by the labelled pass, and the body followed the reviewer into every later turn's "served in earlier turns" (`APrivateKeyBlockIsNeverServedTests`, `privateKeyBlocks.test.ts`) |
| `ReviewParser` | `Findings/ReviewParser.cs` | vendor JSON → review; unknown severity/category = per-entry rejection — and an answer whose EVERY finding was rejected is `Malformed` naming each (2026-09-26: the Alibaba route enforces no strict schema, and N invented severities parsed to a clean review, a `proceed` nobody gave); one survivor is still a review |
| `ApiDialect`, `ApiDialects`, `ChatRequest` | `Api/*.cs` | the embedded `shared/api-dialects.json` rows and the one request writer; a row's `cacheKeyHeader`, `extraBody` (vendor fields verbatim) and `maxTokensFloor` (`CeilingFor`) are what the 2026-09-26 measurement added — see [module_runners.md](module_runners.md), *Dialects are data* |
| `IApiVendor`, `ApiVendors`, `OpenAiCompatibleVendor`, `XaiVendor`, `QwenVendor`, `DeepSeekVendor`, `GlmVendor`, `OpenAiCompatibleTransport`, `DashScopeTransport` | `Api/*.cs` | one module per hosted vendor behind one interface (2026-09-27): the request, the headers, the reader, the classification, the **capabilities** (thinking switch, the vendor's effort levels, exclusions), the calibrated **defaults**, the price route; `ApiVendors.Resolve(dialectOrName, model)` is the only name→type map; the Alibaba three compose one transport — see [module_runners.md](module_runners.md), *Each API vendor is a module* |
| `ApiCapabilities`, `ApiDefaults`, `ApiRowSettings`, `ThinkingSetting`, `ApiOverrides`, `ApiEffective`, `ApiTurn`, `ApiOutcome` | `Api/*.cs` | the module's data and the row's: what a vendor can be told, what calibration settled, what a person set on one row (effort / thinking / review minutes), what the environment set for every row, and `ApiEffective.Of` — row over environment over default |
| `SseEvents`, `StreamAssembler`, `StreamOutcome`, `StreamEnd` | `Api/SseEvents.cs`, `Api/StreamAssembler.cs` | a streamed completion (research/PLAN_api_streaming.md): server-sent-event lines into payloads, payloads into the ONE completion shape `CompletionReader` reads — or a failure reported inside a 200, or a broken stream — see *Streamed answers* below |
| `CompletionReader`, `ChatAnswer`, `ApiClassification` | `Api/CompletionReader.cs` | the one reader of an OpenAI-compatible completion (moved from `LocalAsk.ReadAnswer`, behaviour intact: xAI's reasoning outside `completion_tokens` is `total − prompt`; the cached subset; the finish reason) and the one classification of an HTTP answer (a refused key incl. xAI's 400, a rate limit, a failure) |
| `GeminiPayload` | `Findings/GeminiPayload.cs` | `-o json` envelope → fence stripping → string-aware balanced `{…}` |
| `FindingDedup` | `Gate/FindingDedup.cs` | cross-provider merge; severity disagreement resolves toward caution |
| `GateRule`, `PriorRejection`, `GateResult` | `Gate/GateRule.cs` | the counting rule incl. the standing-rejection discount |
| `TextSimilarity` | `Gate/TextSimilarity.cs` | token Jaccard ≥ 0.5 = "same remark" — deterministic, arguable-with |
| `StuckFindings`, `EarlierDecision`, `Survivors` | `Gate/StuckFindings.cs` | how many of this round's findings the caller had already ACCEPTED — phase 2's instrument, calling nothing |
| `SessionState`, `PanelConfig`, `SessionKey` | `Rounds/SessionState.cs` | immutable session; key = normalised repo path + branch (+ a document, + a feature's plan) |
| `Stage`, `StageDescriptor`, `Stages` | `Rounds/SessionState.cs`, `Rounds/Stages.cs` | the four stages, and the ONE table of what each answers by name — bucket, phrase, kind, commands, next stage, sentences, whether it records a commit |
| `RoundMachine`, `RoundVerdict`, `Decision`, `Transition` | `Rounds/RoundMachine.cs` | ordering by refusal; **four verdicts and no more** (v2, E1.S1): `Proceed`, `Revise`, `GoodEnough`, `NotReviewed` — a closed hierarchy with a private constructor, so a fifth cannot be added outside the file; no ladder, no hold, no wait; `Resolve(state, decisions)` feeds rejections forward (REJECTIONS only: `Decision` is `Accepted` and `Rejected`) and is the ONE door a stage advances through (`AdvanceOnResolve`) |
| `AutoVerdicts` | `Rounds/AutoVerdicts.cs` | the three decisions that used to call a person, each now ending the round for good (v2): nobody answered (`NotReviewed`), a feature review at its two-round cap (`GoodEnough`, or `NotReviewed` when nobody answered), the rounds running out (`GoodEnough`); every reason begins `policy auto:` so the note and the log say who decided |
| `LegacyHold` | `Rounds/LegacyHold.cs` | read-only knowledge of a session an older build HELD: `humanGate`, `holdQuestions`, `requestQuestions` and `escalationsUsed` are no longer fields of `SessionState`, they survive in its `Unknown` bag; `Stands` is the one eligibility test and `Released` the one conversion (nothing held, `AwaitingResolve` + `AdvanceOnResolve` set together so the next `resolve` moves the stage). Used by the v2 migration and by convert-on-load (`module_server.md`, *The v2 data migration*); deleted with them
| `FeatureBases` | `Rounds/FeatureBases.cs` | the base a feature review was opened against, held to on every later call of the same plan — a different base is refused naming BOTH SHAs, and `again` is the door |
| `SecondRoundGround` | `Rounds/SecondRoundGround.cs` | why a feature review's second round may run (D23): a reviewer failure, a blocking finding (`PersonAsked` is read from old files and never written in v2) — `None` until round 1 gave one; on `SessionState.SecondRound`, read by `BeginFeatureRound` alone |
| `FeatureGate` | `Feature/FeatureGate.cs` | the feature gate's decisions that are numbers, as against `FeatureBudget`'s measurements: the three-epic floor (D17) |
| `RoleDefinition`, `RoleCatalog`, `RoleStages` | `Rounds/RoleCatalog.cs` | which roles exist and which prompt a round of one gets; `Builtin` is the embedded seed; `RoleStages.All` is the one list of stages a role may belong to |
| `CadenceMode`, `EpicGroup`, `CadenceRule` | `Cadence/CadenceRule.cs` | the consultation cadence's arithmetic: groups of `every` epics counted from the plan's OWN first epic, the risk question from `threshold` epics, nothing past `MostEpics` (14); the defaults 3 / 5 / 3 are the numbers the panel is tested to agree with |
| `EpicRef` (`None` / `Some` / `Refused`), `CadenceState`, `ClosedEpic`, `RiskItem` | `Cadence/EpicRef.cs`, `Cadence/CadenceState.cs` | where the caller says it is (`plan` + `epic: "k/N"`) — a bad declaration is a sentence, never an exception; what one plan has recorded: the epics through the code gate and the risk answer |
| `CadenceFacts`, `CadenceOrders`, `PlanOutline`, `PlanOutlineReader` | `Commands/CadenceOrders.cs`, `Commands/PlanOutline.cs` | the orders a round carries — the group due, the risky pieces due — from facts the server gathered; the plan's own Epic headings, which also size a split `Massive` (`PlanShape.ByEpics`) |
| `Capability`, `Capabilities`, `CapabilityGrant` | `QuestionConsult/Capability.cs` | what a question-consultant prompt NEEDS of its runtime (`none` / `disk` / `web`, the file's words, a parse that never guesses) and what a row is GRANTED — the capability plus, for `disk`, the roots (PLAN_question_consultant.md, A3) |
| `RuntimeCapabilities`, `RuntimeCapabilityRow`, `MeasuredWith`, `CapabilityStanding` | `QuestionConsult/RuntimeCapabilities.cs` | the embedded `shared/runtime-capabilities.json`: per runtime × capability what was MEASURED (`confined` / `unconfined` / `default-deny` / `unsupported` / `unmeasured`), every row citing its probe cells; refused whole at load when a pair is undecided (D3) |
| `CapabilityMatrix`, `Admission`, `AdmissionFlag` | `QuestionConsult/CapabilityMatrix.cs` | the one rule a row becomes a decision by: confined admits, unconfined and default-deny admit FLAGGED (D13), the rest refuse by name — the TS `capabilityAdmission.ts` is the same rule over the same file, both held to `shared/capability-matrix-vectors.json` |
| `ConfinementPlanner`, `Confinement`, `CwdKind` | `QuestionConsult/ConfinementPlanner.cs` | runtime × grant → argv fragments, a cwd kind (`Scratch`, `Root`, and since S3 of the Vibe plan `Snapshot`) and the roots — the ONE place a question row's sandbox is decided (D4); `--disallowedTools` in no plan (F3, F5); `VibeReadOnly`, D2's pair, spelled once |
| `WebQuestionSanitiser`, `WebQuestion`, `WebQuestionContext` | `QuestionConsult/WebQuestionSanitiser.cs` | a web row gets strictly the question (A2): thirteen refusal classes in order (S4b added `invisible` and `scheme`), each naming its cure, nothing ever redacted |
| `TextAsRead` | `QuestionConsult/TextAsRead.cs` | the text as a model reads it (S4b): Unicode `Cf` removed, the NFKC compatibility mappings that reach ASCII folded — what the sanitiser and the secret check read |
| `SecretCheck`, `SecretCheckResult`, `CheckedContext` | `QuestionConsult/SecretCheck.cs` | the secret half alone for a `none` row on a hosted runtime (A9, D10): refuses through the notice redaction's own passes (`Redaction.FirstSecretClass`), and the cleared text is a TYPE only the check can mint |
| `QuestionAnswer`, `QuestionAnswerSchema` | `QuestionConsult/QuestionAnswer.cs`, `QuestionAnswerSchema.cs` | the ONE reader of a consultant's answer envelope (the local route's `ConsultantAnswer.TextOf` delegates here) and the api row's schema — the consult answer with `sourceRequests`, derived by the feature schema's own step |
| `ApiQuestionPrompt`, `ApiQuestionInput`, `QuestionTail`, `QuestionTailInput` | `QuestionConsult/ApiQuestionPrompt.cs`, `QuestionTail.cs` | what an api row reads on turn 1 (instruction, what it has, the outline and the checked context fenced as material, the question LAST) and the tail a follow-up turn appends under the byte-identical base (D25) |
| `RowOutcomes` | `QuestionConsult/RowOutcome.cs` | the six words a row ends in (`answered` … `disabled`), spelled once for the writer and every reader |
| `RoleEntry`, `PromptEntry`, `RoleComposition` | `Rounds/RoleComposition.cs` | a person's `COAI_ROLES` rows composed onto the seed; every refusal is a sentence, never an exception |

### The catalog is data, and the seed belongs to neither half (2026-09-12)

The roles used to be a closed list in four places at once: a CLR `enum ReviewRole`, five
`const string`s, a 25-row `PromptChoice` array, and a hand-typed mirror of the same rows in the
extension — held level by a test that regexed this project's own C# source. A manager who wants the
gate to check a CV against their own rules cannot be served by any of that without a rebuild of both
halves.

So the built-in catalog is **one file, `shared/builtin-roles.json`**, owned by neither container:
this assembly embeds it (`CoaiMcp.Core.csproj`) and loads it once as `RoleCatalog.Builtin`, and
`BuiltinRoleCatalogTests` asserts the LOADER against the file rather than against any other
implementation — the same shape as `shared/team-server-url-vectors.json` and for the same reason:
two self-consistent implementations cannot notice that they disagree. **The extension's copy is
GENERATED from the same file** (`scripts/generate-builtin-roles.mjs` → `builtinRoles.generated.ts`,
with `prompts.ts` deriving `ROLES` and `PROMPTS` from it), and `builtinRoleCatalog.test.ts` asserts
that loader against the seed field for field. Neither half reads the other's source any more — the
two regular expressions that used to hold them level are gone, and
`NothingReadsAnotherProgramsSourceTests` refuses their return.

Four properties are worth knowing before touching it:

- **A role's first prompt is its general one.** `Universal` used to be a flag that a test had to
  check was set exactly once per role; it is now a position, so the invariant holds by construction
  and `RoleDefinition.General` is `Prompts[0]`.
- **`Prompts` is never empty in a catalogued role, and the RECORD does not enforce it.** Validation
  lives in the construction paths — `FromSeed` for the shipped seed, `Compose` for a person's roles
  — because the two must fail differently: a broken seed is a broken build and throws, while a role
  somebody typed into `COAI_ROLES` has to become a dropped row with a sentence. A type that threw on
  its way in would turn the second into an exception nobody can report.
- **A bad seed is refused whole, loudly, at load.** No roles, a role with no prompts, an unknown
  stage, two roles sharing an id case-insensitively, one prompt id under two roles — each throws
  naming the file and the offender. All five are reachable only by shipping a bad binary, which is
  why they are exceptions rather than values.

### What a person adds, and what it is refused for (2026-09-12)

`RoleComposition.Compose(entries)` puts a person's `COAI_ROLES` rows onto the seed. **Nothing in it
throws** — the mirror image of `FromSeed`, and for a reason worth keeping straight: a seed is ours
and a bad one is a bad build, while an entry is a person's and a mistake in it must not stop the
four roles that are still fine from reviewing. Every refusal is a `"<row>: why"` sentence in
`Dropped`, which `PanelSettings.Unrecognised` carries to the panel.

Five rules, in the order they apply:

1. **A row whose id matches a built-in — without case — is an OVERRIDE, never a new role.** Id, name,
   stage and kind come from the seed whatever the row says: an id keys settings, session files and
   every row of the rounds database, and a name the row could change would only disagree with the
   help. What the row may contribute is `active` and extra prompts, **each only when present** —
   which is why every field of `RoleEntry` but the id is nullable. A non-nullable `active` would read
   an omitted one as `false` and switch Architecture off for somebody who only wanted to add a
   prompt to it.
2. **Every other row is a role of the person's own.** Its id becomes the environment variable
   `COAI_ROUNDS_<ID>`, so it is latin, starts with a letter and carries **no hyphen** — a prompt id
   names a file and wears one, a role id names a variable and `COAI_ROUNDS_MY-ROLE` is not a name a
   POSIX shell can export, which would leave the role's budget settable through the settings file
   and not through the environment or the pasted block. Its stage is `plan` or `result`; it must
   carry prompts, because it has no shipped general one to fall back on. Absent `active` is on,
   absent kind is a programming task, absent name is the id.
3. **Prompt ids are slugs and they are global.** `RolePrompts` keys text files by prompt id alone,
   so two roles naming `rules` would read one file. The slug rule is also what stops an id being a
   path: `../../secrets` is refused here, not at the moment a file is read into a reviewer's prompt.
   Windows device basenames (`con`, `aux`, `com1`…) are refused too — `con.md` is the console rather
   than a file, so the text could be neither written nor read on the platform this is developed on.
4. **At most five active roles per bucket**, and the trim never reaches a built-in — they come first
   in catalog order, so a person's row can never switch a shipped role off by arriving. Beyond that
   the order is the order they were written, so which role is trimmed is predictable rather than
   whichever one the dictionary happened to yield. A trimmed role is left in the catalog switched
   off, with a sentence saying which limit it met. The consequence, said out loud: with all four
   shipped result roles on, one custom result role fits, and the way to make room is to untick a
   built-in.
5. Anything a person added is `BuiltIn = false`, which is what makes it deletable and its text
   restorable-to-nothing rather than restorable-to-shipped.

**A null inside the list is a refusal, not a crash.** Every FIELD of a row was nullable from the
start; the ROW being null was forgotten, and `[null, {…}]` — which a person can type and a
deserialiser hands over intact — aborted the whole composition, taking the four shipped roles down
with one mistyped line. A null list is no rows, a null row is one sentence, a null prompt is one
sentence, and everything else still composes. The same goes for a row with no id at all, which is
refused under `<a row with no id>` rather than under an empty string nobody can search for.

`PanelConfig` gained `Catalog` alongside `Roles`: what a role IS, beside how much it may spend. A
role with no gate of its own falls back to its stage's shipped default, which is what makes a role
somebody just created work with no further settings at all.
- **Ids are permanent.** `COAI_ROUNDS_ARCHITECTURE`, `coai.rounds`, every session file and every
  `coai.db` row is keyed by the role id, so a rename in the seed is a migration and not an edit.
  `PromptChoice.BuiltIn` marks a prompt the binary ships a text for: it can be overridden and
  restored, never deleted.

### The consultation cadence is decided here and gathered elsewhere (2026-09-26)

What a plan owes is arithmetic and lives in Core; what it has already had is on disk and lives in the
server ([PLAN_consult_on_a_cadence.md](PLAN_consult_on_a_cadence.md), [module_server.md](module_server.md)).
Core never reads a consultation record or a round: the server's `CadenceDesk` builds the
`CadenceFacts`, `CadenceGate.WithEvidence` adds what the store holds, and Core answers with orders and a
refusal sentence.

```mermaid
flowchart LR
  decl[caller: plan + epic k/N] --> ER[EpicRef.Parse\nNone / Some / Refused sentence]
  text[plan text] --> PO[PlanOutlineReader.Of\nEpic headings]
  ER --> CR[CadenceRule\nGroupOf / GroupsOwed / AsksForRisk / RefuseIfTooMany]
  PO --> CR
  store[(consultations + closed epics)] -. gathered by the server, never by Core .-> CF[CadenceFacts]
  CR --> CF
  CF --> CO[CadenceOrders\nGroupDue / RiskDue → the orders]
```

## The decisions a reader needs

- **A role can be absent from a round for two different reasons, and they are not interchangeable.**
  Its budget is spent — it reviewed and has no round left, a fact about THIS round — or the operator
  switched it off, a fact about the whole stage. `RoleGate.Enabled` carries the second, defaulted to
  `true` positionally so every construction site that predates it keeps meaning what it meant and
  "absent means on" holds by construction rather than by a rule somebody has to remember.
  `EnabledRolesOf(stage)` is the member both `RolesForRound` and `For(Stage)` read, so a switched-off
  role lends the stage neither its round budget nor its threshold — leaving either in would keep a
  stage running rounds nobody reviews, or hold the gate open against a number no reviewer can bring
  down. With every code role off it answers empty and `For(Stage)` is `NoEnabledRoles` — `(0, 0)` —
  rather than an exception out of `Max`, because the caller that must refuse the round needs a value
  to read, not a throw to catch.
- **Verdict at completion, stage advance at resolve.** `CompleteRound` computes the verdict and sets
  `AdvanceOnResolve`; only `Resolve` moves the stage. So findings are never left undecided: even a
  passing round's minors must be accepted/rejected before the next stage opens. **v2 (E1.S1):** there is
  no person's Proceed, no `HumanDecision`, no `Decision.ProceededOver` and no claim to judge — `Resolve(state,
  decisions)` takes the caller's decisions and nothing else, and a held gate (`HumanGate`) is not a field
  any more, so the machine has no state in which it waits.
- **No ladder, no escalation.** `ReviewerEffortUp`, `ReviewerModelUp`, `ArbiterModelUp` and `CallHuman` are
  gone with `StagePolicy`/`EscalationStep` and `PanelConfig.OnExhausted`: rounds that run out are
  `GoodEnough` (`AutoVerdicts.ExhaustedReason`), always.
- **A rejection without a reason refuses the whole resolve** — the reason is what the discount rule
  compares future `why`s against.
- **"Stuck" is a finding the caller ACCEPTED and was handed back, and it is not `re_raised`.** That one
  is a reviewer pressing a standing REJECTION — a disagreement the caller is defending, and the more
  interesting of the two for reading an argument. `StuckFindings.SurvivedAcceptance` counts the
  opposite and the more expensive one: the caller agreed, changed the plan or the code, and the same
  defect came back. The matching is `FindingDedup.SameDefect`, because a second similarity rule would
  be a second answer to a question this module has already answered; the LATEST decision about a
  defect decides (accepted, then rejected, then raised again is the disagreement, not this), and the
  round NAMED is the latest ACCEPTANCE — the one that was in force when the defect returned.
- **It measures and calls nothing, deliberately.** The operator's question is whether an automatic
  consultation should fire when a finding survives two rounds, and that cannot be answered by an
  impression of how often it happens. So the number lands on the round (`rounds.consult_missed`,
  `-1` until something counted it) and one sentence goes into the audit — *"an automatic consultation
  could have fired here"*, never *"consult now"*. A trigger that fired before anybody had read the
  number would be the same guess with a cost attached.

## Tests

`CoaiMcp.Tests`: ReviewParserTests, GeminiPayloadTests, FindingDedupTests, GateRuleTests,
RoundMachineTests, ArchitectureTests, BuiltinRoleCatalogTests, StuckFindingsTests, StagesTests,
AFeatureSessionIsKeptApartTests. Teeth
proven red for: the balanced-brace scan (naive first-to-last), the standing-rejection discount
(disabled), the ladder order (reversed), the catalog loader (written before `RoleCatalog` existed,
watched failing to compile, then watched failing on the prompt COUNT — the plan said 26 and the seed
has 25, which is why the number is pinned rather than the shape), the stage table (a `FeatureReview`
member planted in the enum with no row: six tests red, in this module and the server's — first as the
guard's own rehearsal, then for real on 2026-09-26 when the member was added ahead of its row), and the
feature session's key (the fourth argument ignored: the feature key equalled the branch key, and one
plan's session equalled another's).

## Round attribution — who wrote the code a round reviewed (2026-10-19, E4 of the round-authors plan)

`src_mcp/core/Authors/`, namespace `CoaiMcp.Core.Authors`: PURE — no clock, no disk, no process, no environment, no working directory (`TheAttributionCoreTouchesNoClockAndNoDiskTests` scans the folder).
Every method of the folder and of `AttributionMapping.cs` stays within cyclomatic complexity 4: CA1502 is a build error for those files (`.editorconfig`, as for the security lane).
It turns ONE caller session's observation (`CallerObservation`, filled by the one mapping `src/Store/AttributionMapping.cs` from E3's `ObservedSession`) and the gate
sessions' journals (`GateTimeline`) into, per round: `RoundAttribution.Assign(AttributionInput) → WindowAssignment` (placements, launches, writes, unobserved launches,
agent associations, window states, `ReadFrom`, `PeerGates`), `RoundAuthorsBuilder.Build → RoundAuthors` (rows, ambiguous / elsewhere / claimed-by-peer totals, the state
per window and rolled up) and `Contributors.Of / FixersOf`. Nothing is stored here; E5 stores, E6 reads, E7 backfills.

- **Windows** (`Windows.Of`): a recorded round (plan or code, not skipped, not interrupted) owns `[previous recorded round's START, own start)`; the first also owns `before-open`,
  from the end of the other gate sessions' SETTLED PREFIX (`PriorEnd`, a READ bound — the owned set is the same without it) to the open. A round with no start, and the next one, are
  BLIND: `unobserved`, nothing placed. A completion ranks only on a `done` round.
- **The ladder** (`AssociationLadder`): the agent's own writes in the window (`wrote here` / `wrote elsewhere` / `ambiguous · two repositories`), then a SUBAGENT parent that wrote here
  or is a child of one in the same window (`child of`; main never propagates), then the window's destinations (`same-session` only for exactly this repository, else
  `ambiguous · no evidence`). Only evidence: a name, a request, a launch time or a working directory is read by no rung. A write is evidence for a round only when its result
  was written before that round completed, live and backfilled alike.
- **Ownership** (`Ownership`): contested activity goes to the SETTLED window that completed first (ties by gate id); the other labels it `claimed by peer`. A window overlapped by a
  not-settled same-caller peer is `partial: peer running` — provisional until E7's backfill recomputes it (`RoundAttribution.PeerStillRuns` is that same overlap test).
- **States**: `observed < partial < unobserved`, the worst wins, reasons distinct in first-seen order; an unobserved window's totals are `ActivityTotals.Unknown` and its unobserved-launch
  count is −1, never 0. The round's totals are the sum of its windows, except the unobserved-launch count: a launch with no instant marks every window and
  is counted ONCE for the round. `RoundAttribution.Version` is bumped by any change to a rule here.
- **Contributors** come only from rows, are keyed (caller session, agent), and name the rounds they were not seen in (`NotSeen`).
- **`AuthorsSnapshot`** (E5.S1, `AuthorsSnapshot.cs`) is what a round STORES of a `RoundAuthors`: every text-free member of it by name — never `WritesOutsideTheGateCheckout`, whose checkout roots must not reach
  a file — plus E5's own five (`IdSource`, `Reader`, `Attribution`, `SubmoduleWrites`, `UncoveredWrites`). `From(authors, …)` is the one constructor from E4's result and `Unknown(…)` the one for a snapshot built
  WITHOUT E4 (no row, `-1` in every unmeasured member, `Reader`/`Attribution` `0` for the component that did not run). `Render()` and `IsWellFormed(string)` are the state as text and the one rule for a stored state
  (`shared/authors-state-vectors.json`, read by the extension too). `ActivityTotals.IsUnknown` is `[JsonIgnore]`, so a session file carries exactly the four members. The reflection fact fails when E4 adds a member the snapshot lacks.

Design record: `research/PLAN_a_round_records_who_wrote_the_code_and_how_much_E4.md` (S2 is the cornerstone). Tests: `tests/Attribution*`, the `A…Tests` classes named in that plan, and the twenty recorded
sessions of `tests/fixtures/caller-transcripts` through `AttributionHoldsOnTheRecordedSessionsTests`.

## Every stage answers by name — `Stages` (2026-09-25)

`Rounds/Stages.cs` is one exhaustive table, a `StageDescriptor` row per `Stage`, and the only place
these facts about a stage live:

| column | read by | what it answers |
|---|---|---|
| `Bucket` | `PanelConfig.BucketFor` | which roles review it (the bridge to the persisted role string, below) |
| `Phrase` | `Stages.PhraseOf` → `RoundSubject.StageName` | "plan review" / "code review" / "document review" / "done" — a notice, a log line |
| `Kind` | `RoundRefusals.ReviewKindOf` (server) | the adjective in "every code-review role is switched off" |
| `Commands` | `PanelService.CommandStageOf` (server) | which of a person's custom commands a round of it is given |
| `AdvancesTo` | `RoundMachine.Resolve` | where `resolve` moves the session once a round passed |
| `CompletedSentence` | `PanelService.Finish` (server) | what `resolve` says at that moment |
| `ReviseInstruction` | `PanelService.AnswerFor` (server) | what a `revise` verdict tells the caller to do with accepted findings |
| `RecordsSha` | the `Sha` write on the finished round (server) | whether the round keeps the commit it reviewed, for `again` |

**The fourth row, 2026-09-26 (S2.1 of the feature-review plan).** `Stage.FeatureReview`, appended
last: bucket `feature:code`, phrase *feature review*, kind `feature`, `CommandStage.Any`, advances to
`Done`, and the first stage to write its OWN revise instruction — *fix the accepted ones as new pull
requests, then run this review again with the new head* — because its fixes land elsewhere: the
epics have merged. It `RecordsSha`, like the code stage, so a later `again` can be refused when the
head has not moved (D14). Adding it was exactly the compile-time question the table was built to ask:
the enum member alone turned six tests red across two suites, and the row turned them green.

`Stages.Of(stage)` throws for a value outside the enum ("map it here"), and `StagesTests` walks
`Enum.GetValues<Stage>()` so a member without a row is a red test rather than a silent default.
`PhraseOf` takes the stage as it was WRITTEN DOWN — a round record's string — and answers the text
itself when this build has no row for it: never "done", because a round written by a newer build is
not a finished one.

**Why a table.** §9 of the feature-review plan counted the switches: two were exhaustive
(`BucketFor`, `ProviderSettings.Reviews` in the server) and four swallowed an unknown stage with a
discard — `StageName` said "done" (so a document review's held-gate notice, which v2 no longer has, read "The **done** gate
needs your decision"), `ReviewKindOf` said "code", `CommandStageOf` said `Any`, and `Finish` said
"The code stage is complete" for any session that reached `Done`, a document review included. A
fourth stage would have inherited all four without a compile error. Every existing bucket, phrase and
sentence is pinned by LITERAL in `StagesTests`, so the table changed nothing on disk or on the wire;
only the document review's two sentences are new, because they were wrong. `Stage.Done` is a row
rather than an exception (`status` reads a finished session's budget through its bucket), and its
other columns are what the discards used to answer. Only the columns the existing stages READ are
there — a field nothing reads is a claim nothing checks; the fourth stage adds its own with the
reader that needs them. `ProviderSettings.Reviews` stays a throwing switch in the server, by the plan.

## Which roles a round runs — the BUCKET

`RoleCatalog.InBucket(bucket)` is what selects a round's roster, and `PanelConfig.BucketFor(Stage)`
— reading the stage's row in `Stages` — is the ONE place the orchestration `Stage` meets the string a
role is persisted with:

| `Stage` | bucket | what it reads |
|---|---|---|
| `PlanReview` | `plan:code` | the plan document |
| `CodeReview` | `result:code` | the branch diff |
| `DocumentReview` | `result:document` | a document |
| `FeatureReview` | `feature:code` | a whole plan's worth of code, OUTLINED, once every epic landed (the feature-review plan; the round itself is S2.2's) |
| *(none)* | `plan:document`, `feature:document` | nothing yet — stored, composed, counted, run by no stage |

`RoleStages.All` — `plan`, `result`, `feature` — is the one list a role's stage is checked against.
The seed loader and a person's `COAI_ROLES` composition each spelled the pair by hand until the third
stage arrived; a stage added to one and not the other would have been a shipped role the seed accepts
and a person's row composition refuses, in the same build. `RoleStages.Spelled` is how a refusal lists
them.

A document role's own `RoleDefinition.Stage` stays the STRING `result` with
`ProgrammingTask: false`, in the seed, in `COAI_ROLES`, in every session file. `Stage.DocumentReview`
appears in none of them.

It was `RolesOf(stage)` with `&& r.ProgrammingTask` baked in until plan 4, which is exactly where a
document role stopped: composed, budgeted, switchable, and in no round. The kind is part of what is
ASKED FOR now rather than a condition on the answer — and the rename was deliberate, so every call
site became a compile error rather than a silently empty list.

The five-active limit has counted per bucket since plan 1 (`RoleComposition.MaxActivePerBucket`); the
extension counted per STAGE until plan 4, which was invisible only because document roles ran in
nothing.

## The feature stage in the core (2026-09-26, S2.1 of the feature-review plan)

What a feature review IS, before any tool runs one: a session of its own, a gate of its own, and the
two rules a pure transition cannot decide — the head and the base — extracted so they are unit tests.

```mermaid
flowchart LR
  key["SessionKey.For(repo, ':feature', '', plan)<br/>repo#:feature#feature:&lt;plan key&gt;"]
  st["SessionState.Feature<br/>IsFeatureSession"]
  begin["RoundMachine.BeginFeatureRound<br/>not a feature session · unresolved · done<br/>two rounds run · round 2 with no ground (D23)"]
  again["BeginFeatureRoundAgain<br/>Done → FeatureReview, the count kept: its second round, or refused"]
  bases["FeatureBases.WhyNot(recorded, asked, again)<br/>a different base names both SHAs"]
  gate["PanelConfig.ShippedDefault(stage)<br/>Plan · Code · Feature — one road for three sites"]
  key --> st --> begin --> again
  st -. "the stage, not the machine, resolves the SHAs" .-> bases
  st --> gate
```

- **The session is keyed by the PLAN and lives under a branch no git ref can spell.** A feature
  review's head moves as fix pull requests land, so the head cannot be part of the key; the plan's
  repository-relative path is (D13), as the fourth segment `#feature:<key>`, appended only when set —
  every key already on disk is byte-identical, pinned by literal. The branch segment is the constant
  `SessionKey.FeatureBranch = ":feature"`: a colon is forbidden anywhere in a git ref, so it collides
  with no branch anybody can have, and a document session on the same branch is a different key
  because the document segment comes before the feature one. `SessionState.Feature` is the one
  field that says which kind a session is, normalised where it is declared like `Document`, and
  `IsFeatureSession` is derived from it.
- **`BeginFeatureRound` has five refusals (v2; six before E1.S1 removed the held-gate one), in the document gate's order and then D23's** — not a feature
  session, an unresolved round, a finished review, two rounds already run, and a
  second round no ground admits — and no `PlanProceeded` check: the plan IS the input. (The held-gate refusal, asked BEFORE the finished stage so that un-ticking every vendor could not dissolve a person's decision, left with the hold.) `BeginFeatureRoundAgain` reopens a
  finished review for its SECOND round with the count KEPT (S3.4 — it used to reset the count, which
  handed a finished review a whole new budget over the same base), so the reopened state meets the same
  admission: a recorded ground runs round 2, two rounds run refuse a third, no ground is refused naming
  the two grounds. The three other begins refuse a feature session BY NAME (`ThisIsAFeatureSession`), as they
  refuse a document session — one budget, one job.
- **Another base is a fresh review** (§4.3, from the code review of 2026-09-26).
  `RoundMachine.FreshFeatureReview(state)` starts over the stage's count, its escalations (none in v2), its
  standing `Rejections` AND its second-round ground, whatever the stage was: a rejection made in one
  review must not discount a finding in a different one, and an open review reopened against another
  base ran as round 2 of a budget that was not its own. It is a state function rather than a transition
  on purpose — that the base IS another one is the stage's finding — and since S3.4 the engine applies
  it to the session it READ, before the begin (`RoundEngine.HeldToBase`), so a fresh review arrives at
  `BeginFeatureRound` as round one and D23's count arms never mistake it for a third; a held gate and an
  unresolved round are still refused by the begin, fresh or not, and nothing is saved unless the round
  runs.
- **The base is remembered and held to.** `FeatureBases.IsAnother(recorded, asked)` is the one
  comparison — never true before a round recorded a base — and `FeatureBases.WhyNot(recorded, asked,
  again)` is empty for the same base, for no recorded base, and for `again: true`; otherwise a sentence
  naming BOTH SHAs and the door. A path alone cannot tell two release trains of one plan apart (the plan
  round, 2026-09-25). The recorded value lives on `PersistedSession.FeatureBase` in the server, written
  with the round that runs and never at creation; the stage resolves the SHAs and hands them in, because
  a pure transition has no commits. D14 — `again` with the same base over the head the last round read
  — is refused in every state, not only after `Done`.
- **The third shipped default has its own instance.** `PanelConfig.FeatureDefault = (2, 5)` — two
  rounds since S3.4, as a CAP the machine applies rather than a promise (the section below), and
  deliberately its own object, so the three sites that pick a default can be told apart by REFERENCE
  in a test. All three go through one road now,
  `PanelConfig.ShippedDefault(stage)`: the `Defaults` dictionary, `ShippedFor` (a role with no gate
  written for it), and the server's `GateFor`, which also reads the stage's own keys
  (`COAI_MAX_ROUNDS_FEATURE` / `COAI_THRESHOLD_FEATURE`) rather than the `_CODE` pair in silence.
- **`FeatureGate.DefaultMinEpics = 3`** (D17) is a decision, not a measurement, which is why it is not
  in `FeatureBudget`. The server reads it as `COAI_FEATURE_MIN_EPICS`; S2.2's input check applies it.

### The second round, only when it is needed (2026-09-26, S3.4 of the feature-review plan — D23)

A feature review is one round unless it needs another, and "needs" is exactly two things (a reviewer failed, a blocking finding came back). The machine
decides all of it; the server only shapes the round it admitted.

```mermaid
flowchart TD
  r1["CompleteRound, stage FeatureReview → CompleteFeatureRound"] --> ground{"GroundFor(gate, reviewers)"}
  ground -- "a blocking finding (outranks a failure)" --> blocking["SecondRound = BlockingFinding"]
  ground -- "a failure: Answered == 0, or any Failures" --> failure["SecondRound = ReviewerFailure"]
  ground -- "none" --> close["proceed (gate passed) / good_enough (over it)<br/>AdvanceOnResolve — the review closes on resolve"]
  blocking --> which{"round 1, and min(2, budget) allows?"}
  failure --> which
  which -- yes --> revise["revise, 1 round left — the ground on the state"]
  which -- no --> auto["good_enough with its reason (a ground) · not_reviewed (nobody answered)<br/>no hold — AdvanceOnResolve"]
  revise --> begin["BeginFeatureRound: round 2 admitted on the ground, and on nothing else"]
  begin -- "two rounds run" --> third["refused: at most two, ever"]
```

- **`SecondRoundGround`** (`Rounds/SecondRoundGround.cs`) is the ground, on `SessionState.SecondRound`,
  serialised by name — `None` until round 1 gave one, and `None` again the moment the round it admitted
  completes, because completing it spends it. `ReviewerFailure` and `BlockingFinding` are written by
  `CompleteRound`. **v2 (E1.S1):** `PersonAsked` is never written — nobody can ask for a round any more; the
  member stays only so a session file an older build wrote still reads, and `ApplyPersonsRequest`,
  `RecordQuestion`, `AsksForTheGate` and `RequestQuestions` are gone.
- **`AutoVerdicts`** (`Rounds/AutoVerdicts.cs`) holds the three places a completed round used to call a person; in v2 each ends the round for good, with no hold:
  `NobodyAnswered` (a plan, code or document round no ordinary reviewer answered → `not_reviewed`), `FeatureAtItsCap` (a feature review at its two-round cap → `good_enough`, or
  `not_reviewed` when nobody answered) and `ExhaustedReason` (the rounds running out → `good_enough`). Each sets `AwaitingResolve` and `AdvanceOnResolve`, so a `resolve` that decides every pending finding
  moves the stage: with none pending one empty `resolve` does, and with a finding pending (a security-lane finding beside a round no ordinary reviewer answered) an empty `resolve` is refused until each
  finding has its decision. The reasons begin `policy auto:` — the words are kept, so a note on a v1 round and one on a v2 round read alike.
- **`CompleteRound` routes the feature stage to `CompleteFeatureRound`.** Everything the gate computed
  stays; what changes is which verdict it becomes. No ground closes the review on `resolve` however
  many findings gate (`good_enough` over the threshold, `proceed` at or under it): the findings are
  decided, the accepted fixes land as pull requests, and no second review reads them. A ground in round
  1 is `revise` with one round left — capped by the operator's own budget, so `COAI_MAX_ROUNDS_FEATURE=1`
  runs no retry and a bigger number is still two. A ground in round 2 is `good_enough` (`not_reviewed`
  when nobody answered, over a round of stood-down reviewers too: it buys one retry, then proceeds).
- **`Resolve` keeps the feature stage's count into `Done`.** Every other stage starts the next at zero;
  a finished feature review has to remember whether it ran one round or two, because `again` reopens
  it for its second or is refused a third, and the machine can only tell which from the count.
- **The sentences name the grounds.** `NoGroundForASecondRound(state)` names the two grounds a second round
  has (a reviewer failure, a blocking finding) and says no argument grants a third; `TwoFeatureRoundsRun(state)`
  says the only fresh start is a new base.
  says the only fresh start is a new base.

## `IAstNormalizer` — a native parser that cannot spread (2026-09-15)

`Normalising/IAstNormalizer.cs` is a seam and nothing else: `SourceLanguage`, `EnclosingSymbol`, and
two operations — which language a path is in, and which function a line fell inside. The core names no
parser, no node and no P/Invoke, and does no IO; the caller reads the file out of git, because only
the caller knows which commit it wants.

It exists because a finding names a file and a line and nothing else. `Finding` has no symbol field
(and gaining one would only work on findings not yet written), so the corpus collector resolves the
enclosing method mechanically instead — which works retroactively on everything already stored.

**The implementation lives in `CoaiMcp.Normalizer` and nowhere else**, over tree-sitter. That was the
third condition of the operator's approval of `TreeSitter.DotNet` on 2026-09-15: an individual's
native dependency may be taken, but it may not spread. `ArchitectureTests.OnlyTheNormalizerNamesTreeSitter`
holds the line from both ends — the core, the runners and `coai-mcp` must not reference the parser,
and the normalizer must, which is what stops the check passing vacuously.

It is also what keeps the rejected alternative cheap. Roslyn for C# and the TypeScript compiler API
for the rest was declined because two engines means two property tests guarding one guarantee; if the
dependency ever has to go, it returns as a second implementation of this interface rather than a
second design.

**Syntax, not semantics**, is why one parser is enough for three languages: finding the function
around a line and telling an identifier from the syntax around it need node kinds, never a type.

Two facts about the grammars, both learned by running them:

- The per-language table holds a **library and an entry point**, which are not the same word. The
  binding derives both from one id — `tree-sitter-{id}` and `tree_sitter_{id}` — and so cannot name
  C# at all: that grammar is `tree-sitter-c-sharp` with an entry point of `tree_sitter_c_sharp`.
- A C# `method_declaration` **includes** its modifiers; a TypeScript `function_declaration` does
  **not** include `export`, which belongs to the statement wrapping it. Left as the grammar has it:
  a vector is built per language and compared against its own, and `export` is not control flow, a
  synchronisation primitive, an await point or a runtime type.

### The skeleton, and what a skeleton may contain (2026-09-15)

`Normalising/RuntimeVocabulary.cs` is the anonymity guarantee, and it is a **whitelist**. "Remove
everything that looks like a domain name" cannot be checked — that set is unbounded. "Keep nothing but
these words" can: every word in a skeleton is a generated placeholder, a language keyword, or a member
of this list, and anything else is a leak by definition. `Normalising/Skeleton.Leaks` is that check,
pure and in the core so the collector and the ingest server run the same code rather than two
descriptions of one rule.

**The rule for what belongs in the vocabulary: it must ship with the language.** `ConcurrentDictionary`
and `Promise` are facts about a runtime and carry the failure physics — a check-then-act race is
`ContainsKey` followed by `Add`, and losing those two words loses the bug. `InvoiceService` is a fact
about us. The list errs SMALL: a runtime name that is missing gets renamed, which costs signal and
leaks nothing; a domain name wrongly added leaks everything.

**The vocabulary protects a REFERENCE, never a DECLARATION.** `GetOrAdd` is a runtime name when
something calls it on a concurrent dictionary and it is ours when it is the method being declared —
you cannot declare a name the runtime owns. Without that distinction a method this repository happens
to call `GetOrAdd`, `Add` or `Count` keeps its own name in the skeleton, which is a leak dressed as a
runtime word.

Two checks guard the same promise, and they fail differently. The collector holds the original and can
assert the **blacklist** — no word of ours survived. The ingest server has never seen an original and
can only assert the **whitelist**. The whitelist is weaker on paper and stronger in shape: it cannot be
defeated by a name nobody thought to forbid.

#### What the property test found

`ZeroKnowledgeTests` runs both checks over this repository's own source — code nobody wrote with a
normaliser in mind. It caught four real defects that fixtures had not:

- **Declaration detection by substring.** A bare method — which is exactly what the collector extracts
  — parses as `global_statement → local_function_statement`, a kind containing neither "declaration"
  nor "definition". Its name went unrenamed.
- **Char offsets, not bytes.** The binding reports positions in UTF-16 code units, not tree-sitter's
  own UTF-8 bytes. Splicing bytes produced skeletons full of word fragments (`ng`, `ld`, `he`) — and
  only on files containing an em dash, which is most of this repository's comments.
- **A constructor does not parse alone.** Parsed standalone it yields a malformed tree whose parameters
  carry no `name` field. The normaliser now reparses inside a wrapper type when the grammar reports an
  error, and removes the wrapper afterwards.
- **`implicit_parameter`.** A C# lambda written `f => f.Name` gives its parameter that node kind, which
  contains no "identifier" — so it was skipped while the `f` in the body was renamed, and the skeleton
  read `method_2(f => var_3.method_3)`.

Each is now its own test. The class also carries a positive control — that the finder finds methods at
all — because a property test iterating an empty list reports success, which is the failure mode such a
test is least able to notice about itself.

## `ISourceOutliner` — the feature review's reader, and the shape its reviewer answers in (2026-09-25)

Story S1.3 of [PLAN_feature_review.md](../todo/PLAN_feature_review.md). A feature reviewer is sent the
SHAPE of every changed file and asks for code by name (plan D3/D4); this is that shape, and the schema
it asks in.

```mermaid
flowchart LR
  file[file text at head] --> OL[OutlineLanguages.Of\nby extension]
  OL --> CEIL{UTF-8 bytes over\nOutlineLimits.MaxInputBytes?}
  CEIL -- yes --> TL[TooLarge — never parsed]
  CEIL -- no --> G[Grammars.Of — the ONE\nlibrary + entry point table]
  G --> P[parse] --> ERR{ERROR share\nover 20 %?}
  ERR -- yes --> PF[ParseFailed]
  ERR -- no --> W[TreeSitterOutliner walk\ndriven by OutlineTables]
  W --> SO[SourceOutline\nentries: depth, kind, name,\nsignature, lines]
  SO --> R[Render — what the reviewer reads]
  AN[reviewer answer\nin FeatureJson] --> RP[ReviewParser]
  RP --> SR[SourceRequests]
  RP --> RJ[RejectedSourceRequests\nRepoPaths said no]
```

- **A separate seam, not a wider `SourceLanguage`.** `OutlineLanguage` names seven languages (C#,
  TypeScript, TSX, JavaScript, Rust, PHP, Python); `SourceLanguage` stays three, because it is the defect
  corpus's trust boundary and the normalizer's function table falls through to JavaScript kinds for
  anything it does not name. The collector still reads `.tsx` as TypeScript — pinned by
  `OutlinerGrammarTests.TheCollectorsTsxBehaviour_IsUnchanged`.
- **One grammar table for both implementations** — `normalizer/Grammars.cs`. PHP's entry point is
  `tree_sitter_php`, decided by loading: `tree_sitter_php_only` is not exported by the library this
  package ships. `shared/kept-grammars.txt` is the union of both interfaces' grammars, and
  `KeptGrammarsTests` asks `Grammars` rather than keeping a third list.
- **No body by construction.** A signature runs from the declaration's start (a wrapper's — `export`,
  `declare`, a Python decorator — when it has one) to the start of its `body` field or the table's other
  cut fields (a C# property's `accessors`/`value`), whitespace collapsed, at most 240 characters. A
  declaration with no body field is shown whole, cut at the first body nested in it. The walk goes
  THROUGH nodes the table does not name, never into anybody's `body`, never into an anonymous callable.
  Every fixture marks its body lines with `secret…`, and `OutlinerTests.NoLineOfABody_AppearsInTheOutline`
  holds all seven languages to it. Special cases are table data: Python's `decorated_definition` and
  TypeScript's `export` are wrappers; `const f = () =>` is kind `function`; a Rust `impl` is named
  `Trait for Type`.
- **Tables are data, exhaustive, no `_ =>`.** `OutlineTables.For` names every `OutlineLanguage` with
  CS8524 silenced, so a named language without a table is a build error (CS8509).
- **Refusals are answers.** Over 1 MiB of UTF-8 is `TooLarge`, checked before any parse; more than 20 %
  of the text under ERROR nodes is `ParseFailed`; every result carries its size and its measured
  `ErrorShare`.
- **The feature schema is derived.** `FindingSchema.FeatureJson` = `FindingSchema.Json` plus
  `sourceRequests: [{file, symbol|null, startLine|null, endLine|null, why}] | null`, added to the PARSED
  base (`JsonNode`, written through a `Utf8JsonWriter` — no reflection) so the findings part cannot drift
  and a reindented base derives the same schema (the first version searched the text for literal
  anchors; epic 1's code round, `TheFeatureSchema_DerivesFromAReformattedBase_TheSameWay`); `Json` is pinned by SHA-256
  (`TheFeatureSchemaTests`) and both shapes meet OpenAI's strict rules (`FindingSchemaTests`).
  `SchemaFile.Ensure(dir, SchemaShape.Feature)` writes `finding-schema-feature.json`, never the file
  every other round reads.
- **A request is validated where it is parsed.** `ReviewParser` reads `sourceRequests` into
  `NormalisedReview.SourceRequests` (empty, never null); a path that is absolute, drive-qualified or climbs
  out with `..` (`RepoPaths`, moved to the core from `GitHistory`), or a span that is no span, is a
  `RejectedEntry` in `RejectedSourceRequests` — never a crash, never a lost finding.
- **`FeatureBudget`** began with the budgets S0.2 could measure (plan, outline, collapse threshold,
  omissions reserve, file cap), each traced to a row in the plan's §6; S2.2a added the rendered inputs'
  budgets and the per-member hunk cap, and raised the omissions reserve — see the next section.

## The feature pack — inputs, the hybrid outline, the context (2026-09-26, S2.2a)

Story S2.2 of [PLAN_feature_review.md](../todo/PLAN_feature_review.md), its first half: everything the
`review_feature` reviewer is SENT, built and tested without the tool, the session or the round (S2.2b).
Pure, in `core/Feature/`; the git half is `FeatureOutlineBuilder` in the runners
([module_runners.md](module_runners.md)).

```mermaid
flowchart LR
  L[lessons JSON] --> FI[FeatureInputs.ParseLessons\nrefusal asks all four questions]
  E[epics JSON] --> FE[FeatureInputs.ParseEpics\nCount is data, not a verdict]
  B[FeatureOutlineBuilder\nrunners] --> OF[OutlinedFile\noutline + -U0 spans + -U3 lines]
  OF --> OC[OutlineComposer\nmark * · collapse · drop]
  OC --> MH[MemberHunks\ninnermost member · 8 KB cap ·\nsmallest change chosen first]
  MH --> FO[FeatureOutline\nSection ≤ OutlineBytes]
  OC --> OM[FeatureOmissions\nevery cut named]
  FI --> FC[FeatureContext.Render]
  FE --> FC
  H[history — pre-rendered\nS2.3 fills it] --> FC
  R[rules — pre-rendered\nat their own budget] --> FC
  FO --> FC
  OM --> OR[OmissionsRenderer\n≤ OmissionsReserveBytes\nshorter, never cut] --> FC
```

| Type | File | Role |
|---|---|---|
| `FeatureInputs`, `FeatureInput<T>` (`Accepted` / `Refused`), `FeatureLessons`, `FeatureEpics`, `FeatureEpic` | `Feature/FeatureInputs.cs` | the two hand-written arguments, parsed through `JsonDocument` (AOT, and an unknown key must be SEEN); every refusal a sentence |
| `ChangedFile`, `FileChange`, `NotOutlined`, `LineSpan`, `DiffLine`, `OutlinedFile`, `CutHunk`, `CollapsedFile`, `FeatureOmissions`, `FeatureOutline` | `Feature/FeatureOutline.cs` | the data between the builder and the renderers; `ChangedFile.Ordered` is the ONE file order (largest change, then path) |
| `DiffHunks` | `Feature/DiffHunks.cs` | one file's piece of a unified diff → head-side spans (`-U0`, for `*`) and placed lines (`-U3`, for hunks) |
| `OutlineComposer`, `ComposedOutline` | `Feature/OutlineComposer.cs` | the outline section: marks, collapse, drop — and then `MemberHunks` in the room left |
| `MemberHunks`, `MemberUnit`, `FittedHunks` | `Feature/MemberHunks.cs` | D22's hybrid: each changed member's hunk, capped, fitted, cut and named |
| `OmissionsRenderer` | `Feature/OmissionsRenderer.cs` | "Files not outlined" + "What this context left out" inside the reserve |
| `FeatureContext`, `FeatureContextInput` | `Feature/FeatureContext.cs` | the whole context in §4.6's order |

- **`lessons` is refused, never guessed at.** `{pitfalls, blockers, findings}`, each array non-empty; an
  unknown key, a missing or empty array, a non-string or blank entry, a bare "none" (a none-word followed
  by fewer than `NoneReasonFloor` = 20 characters — "no blockers" is bare, "none — every epic merged
  without a blocker" is an answer), fewer than `ReviewScope.Floor` characters in all, or more than 32 KB
  each refuse — and EVERY refusal names the fault and asks all four questions of §4.5
  (`FeatureInputs.LessonQuestions`). `epics` is `[{title, summary, branch?, pr?}]`, 1–20 entries, ≤ 16 KB,
  an unknown key refused, a numeric `pr` accepted. **Two epics are accepted**: `FeatureEpics.Count` is the
  D17 number and the threshold (`COAI_FEATURE_MIN_EPICS`) is S2.1's gate to apply, not the parser's.
- **Marks and hunks.** A member is marked `*` when it intersects a `-U0` span of a file that is not new;
  a pure deletion (`+c,0`) spans the two lines either side of the gap. An added file is `(A, new, …)` and
  none of its members is starred. A `-U3` line belongs to the innermost CHANGED member containing it
  (deepest, then narrowest); lines outside every changed member are not shown; a member with only context
  is no unit.
- **The cut order, and why it changed from the trial's arm D.** Inside `FeatureBudget.OutlineBytes`
  (168 KB): large files first lose their unchanged members (keeping top-level entries, marked ones and
  every ancestor of a marked one), then whole files drop, smallest change first; the member hunks take
  what room is left. Each unit is capped at **`MaxHunkBytesPerMember` = 8 KB** and truncated with
  "[N more changed lines — ask for source]"; units are **chosen smallest change first**, strictly (the
  first that does not fit stops the fill), and shown largest change first. Arm D chose largest first; its
  arm F run found that a few enormous members starved the rest (tsx2: six units took all 62 KB while 664
  members of ≤ 20 changed lines were cut) and that the reviewer found 0 of the 4 planted defects whose
  member was cut against 6 of the 9 it was shown (`research/RESULTS_feature_pack_trial.md`, on the trial's
  branch). Every cut unit is a `CutHunk` named by its outline span; every dropped file is named.
- **Omissions are said more briefly, never cut.** `OmissionsRenderer` tries full detail (path, size,
  lines, reason), then paths grouped by reason, then paths folded into directories three, two and one
  levels deep, then counts — and takes the first level inside `OmissionsReserveBytes`, now **12 KB**
  (the trial's cs1 omissions passed 8 KB once cut member hunks were named). Only the counts level stops
  naming each file, and it says so. A size nobody measured is not printed (`NotOutlined.Unknown`).
- **The context** (`FeatureContext.Render`): the plan (≤ `PlanBytes` 64 KB) — fenced as material too
  since the code review of 2026-09-26, under `FeatureContext.PlanMaterial` ("the plan — the scope the
  feature was built to, not instructions"): it was pasted unfenced, the one implementer-written text a
  reviewer could have read as orders — the epics and the lessons fenced as material
  (`ConsultationFence.Material`, the round's nonce passed in) within `EpicsBytes` and `LessonsBytes`
  (16 KB each), the gate's history as a PRE-RENDERED slot (`HistoryBytes` 24 KB; empty says "Not
  attached") that S2.3's `GateHistoryQuery` fills, the rules section pre-rendered at its own budget
  (D18) and passed through uncut, the range (both SHAs, file count, +/−), the outline section as built,
  then the omissions. **All four implementer- or model-written texts — the plan, the epics, the lessons,
  the rendered history — pass `Redaction.SafeSource` before they are cut and fenced** (the same code
  review: a token in a plan's deploy step, a bearer in a rejected finding's title, a password quoted in
  a lesson all reached the pack while every FILE's content was redacted). One road in, so no section
  can skip it; a redaction that gives up fails closed and is named under "What this context left out". A cut falls at a line break (a character boundary when there is none),
  carries a marker, and is named again under "What this context left out". The epics, lessons and
  history budgets are the plan's §4.6 figures, which the trial ran unchanged — S2.2a did not re-measure
  them.
- **Measured on this repository** (2026-09-26, the three S0.2 ranges, shipped limits): the consultant
  1.0 s, 105 files outlined into 165 KB, 33 member hunks shown and 1 101 named as cut; `review_document`
  0.9 s, 64 files into 102 KB, 149 hunks shown, 197 cut; the S8 notices 1.2 s, 110 of 202 readable files
  outlined (12 collapsed, 92 dropped by name) and NO room left for hunks. The hybrid only reaches a feature
  whose outline leaves room under 168 KB — a fact for S2.2b's live round, not a defect of the cut.

### The feature pack, once the tool reached it (2026-09-26, S2.2b)

- **The hunks get a reserve inside the outline budget.** `FeatureBudget.HunkReserveBytes` = 56 KB, a
  third of the unchanged 168 KB (the coordinator's decision for S2.2b). `OutlineComposer.Compose` now
  places the member hunks FIRST — smallest change first, the 8 KB per-member cap unchanged — up to
  `HunkReserveFor(budget)` (the same third of a smaller section), and cuts the outline to what they
  leave (`MemberHunks.Reserved` counts exactly as `Fit` does, so every unit placed in the reserve fits
  again beside the cut outline); a reserve the hunks did not need flows back to the outline, and room
  the outline did not need flows on to further hunks. A file DROPPED from the outline keeps its hunks
  as candidates: dropping goes smallest change first, which is where the small edits live. Measured on
  the three S0.2 ranges, before → after: the consultant 105 → 76 files outlined (29 now elided by
  name), **41 → 278 member hunks shown**; `review_document` #230 unchanged (64 outlined, 149 hunks —
  its outline already left room); the S8 notices 113 → 62 outlined, **0 → 302 hunks shown**. Every
  section stayed at or under 168 KB (171 955–172 000 bytes of 172 032). The earlier "measured" bullet
  above is S2.2a's, from before the reserve.
- **`ReaderMaterial`** (`core/Rounds/ReaderMaterial.cs`) — `Checkout`, `Change`, `Outline` — replaced the
  `bool hasCheckout` the reviewer prompt was composed with, and `StageDescriptor` gained two columns
  that say which a stage is: `Answers` (`SchemaShape.Finding` for four rows, `Feature` for the feature
  review) and `Reads` (`Change`, or `Outline`). A mounted worktree still overrides `Reads` with
  `Checkout`; that is a fact about the launch, not the stage. `SchemaFile.Text(shape)` is the schema
  text a prompt quotes, byte-identical to the file `Ensure` writes.
- **`SourceRequestNote`** (`core/Feature/SourceRequestNote.cs`) records what a feature reviewer's LAST
  answer asked for — and any request the parser refused, with the reason — on that reviewer's `notes` in
  the reply: the requests no turn was left to serve (S3.2), or every request when the follow-ups are
  switched off. Its `Line` is shared with the turn tail below.
- **The credential shapes reach the pack too** (D15): `ReadPlan` withholds a `CredentialFiles` match
  before anything else is asked of it — `withheld — looks like a credential file (.env*); never read` —
  so a `.env.production.ts`, which is TypeScript, is named and never read; every other file's text is
  redacted before it is outlined and each hunk line after it is placed (the runners' half,
  `FeatureOutlineBuilder`).

### Source on demand — the pure half (2026-09-26, S3.1)

The resolver that reads git lives in the runners ([module_runners.md](module_runners.md), *Source on
demand*); what it decides WITH is here, so every rule is a test without a repository:

- **`SourceBudget`** is the one place a cap lives. Two of its numbers are the feature-pack trial's
  corrections rather than the plan's figures: a turn carries **64 KB** (48 KB refused more requests than
  anything else on 21 real features) and a symbol is resolved by its **qualified** name (the trial's
  reviewers asked `Type::member` and `Class.method` and were refused by a lookup that compared the whole
  request against a bare entry name). Everything else is as §4.9 stated it.
- **`SymbolLookup.Find`** gives every outline entry the chain of its containers' segments (by depth) and
  matches a request whose segments appear IN ORDER along that chain and whose last segment is the entry's
  own — so `Orders.Cart.Add`, `Shop.Cart.Add` and `Display::fmt` (the trait side of `impl Display for
  Point`) all find their declaration and `Other.Add` finds nothing. A file-scoped namespace
  (`namespace Shop.Orders;`, `namespace App\Billing;`) is a declaration nothing is nested under, so it
  is carried forward as the scope of what follows it. Generic arguments and a parameter list are ignored;
  exact case first, then case-insensitive; a match INSIDE another match (the constructor `Cart` in class
  `Cart`) is not an overload, because the container's lines already carry it. Overloads beyond three are
  counted, not served; a miss lists up to twenty of the file's names and how many there are.
- **`CredentialFiles`** is D15 as the operator NARROWED it on 2026-09-26: the fixed shapes, matched on the
  basename, case-insensitively, and NOT the words of `shared/credential-words.json` — applied to names
  they refused nine ordinary code files (`providers/credentials.ts`, `Auth.cs`, `TokenIdentity.cs`,
  `tokens.rs`). The words still run, over the file's CONTENT, through **`Redaction.SafeSource`**: the
  notice redaction's four passes with tab, LF and CR kept and no cut — a file that ends mid-declaration
  with `…(truncated)` is one the reviewer cannot ask past — failing closed exactly as `SafeText` does.
  The cost, said plainly: an assignment to an identifier the words recognise (`const credentials = …`)
  has its right-hand side replaced by `[redacted]` even when that side is code.
- **`ServedTurn.Render()`** is what the turn loop (S3.2) pastes into the tail: each slice as
  `### path lines a-b of n @ sha`, an optional `note:` line, and the text in a fence one backtick longer
  than any run inside it; each refusal as `not served: path [symbol] — reason`.

### The turn tail, and what the loop decides with (2026-09-26, S3.2)

The runners' loop (`TurnLoop`, `SourceConversation` — [module_runners.md](module_runners.md), *One
reviewer, one conversation*) is thin on purpose; what it decides with is here, pure:

- **`TurnTail.Render(TurnTailInput)`** (`core/Feature/TurnTail.cs`) is the ONLY text that changes between
  turns. The base prompt is resent byte for byte (D25) and the tail is appended after its own `\n\n`, in
  the plan's order: `## Turn k of N` (the one place the turn count is said — the fake CLI reads its turn
  off it), the reviewer's previous findings compact (`[major/reliability] src/Shop.cs:17 — title`, one
  line each, `none` when there were none), what it asked for (`SourceRequestNote.Line`, and each request
  the parser refused with its reason), the source served in EARLIER turns (every slice, so a reviewer
  three turns in still holds what it read — the reviewer's allowance bounds the whole of it), this
  turn's `ServedTurn.Render()` (`nothing` when nothing was), then `OnlyThisTurnCounts` — the findings
  above are not carried over; repeat what still stands — and either `AskAgain` or, on the last turn,
  `Final` (`sourceRequests` will be ignored).
- **`SourceRefusal.OverReviewerCap`** says WHICH cap refused a slice: the reviewer's whole allowance
  (128 KB), or the turn's alone (64 KB) — a smaller request next turn still fits under the second.
  **`ServedTurn.Exhausted`** is the loop's "stops on the budget": the spend reached `ReviewerBytes`, or a
  request was refused for it; the turn told so is the conversation's last. **`ServedTurn.Summary()`** is
  the one-line audit form (`served src/Shop.cs Sell (17-21 of 22); not served config/.env — looks like a
  credential file (.env*)`) the reviewer's note and the audit line carry.
- **`SourceBudget.DefaultFollowUps = 3`** (D20) and **`MaxFollowUps = 3`** — `COAI_FEATURE_SOURCE_FOLLOWUPS`
  is read against them by the server; **`ReadDeadline`** (30 s) bounds one file's read of git before the
  resolver refuses it as timed out.
- **`Usage.TokensCached`** (`core/Findings/UsageParser.cs`): the cached SUBSET of the input, a fourth
  positional field, trailing and defaulted so every construction and every session on disk keeps its
  meaning; `Add` sums it. `UsageParser` reads codex's `cached_input_tokens`, the OpenAI-compatible
  `prompt_tokens_details.cached_tokens` and claude's `cache_read_input_tokens` into it — for their own
  number, never added to the input (codex's is inside its input count; claude's is billed beside it and
  counted as input already). It is what D25's resent prefix is measured by, per turn, in the ledger and
  on the audit line.

## The question consultant's confinement — data, one planner, two sanitisers (2026-10-01, PLAN_question_consultant.md S1)

Everything BELOW the service that decides what a question row may touch, pure, in `core/QuestionConsult/`.
Nothing here launches, records or shows anything — S2–S4 of the plan do that — and nothing the stuck
consultant or the confined reviewer ships was moved (A12: a tails-plan item of its own).

```mermaid
flowchart LR
  seed["shared/runtime-capabilities.json<br/>21 rows (7 runtimes × 3), each citing its probe cells"] --> RC[RuntimeCapabilities.Builtin<br/>refused whole if a pair is undecided]
  RC --> CM["CapabilityMatrix.Admit(runtime, capability)<br/>confined → admit · unconfined / default-deny → admit FLAGGED · unsupported / unmeasured → refuse"]
  CM --> CP["ConfinementPlanner.Plan(runtime, grant)<br/>Leading · Flags · CwdKind · AddDirs · Flag"]
  CP -->|Planned| AD[adapters compose, add nothing]
  CP -->|Refused| X1[a sentence]
  q[a web row's question] --> TR["TextAsRead.Normalised<br/>Cf removed · NFKC-to-ASCII folded"]
  TR --> WS["WebQuestionSanitiser.Check<br/>empty · secret · invisible · code-fence · inline-code · stack-trace · config-line · repository · root · path · scheme · internal-host · too-long"]
  WS -->|Clean| same[the question, unchanged]
  WS -->|Refused| X2[class + cure]
  ctx[a none · disk · api row's question AND context] --> SC[SecretCheck.Inspect — raw and folded]
  SC -->|Clean| CC[CheckedContext — a type only the check mints]
  CC --> AP[ApiQuestionPrompt.Compose]
  SC -->|Refused| X3[class + cure]
  vectors["shared/capability-matrix-vectors.json"] -. "answered by CapabilityMatrixTests AND capabilityAdmission.test.ts" .-> CM
```

- **Capabilities are data, and every row cites the cell that measured it (D3).** The table is embedded
  for the reason the role seed and the credential words are, and `RuntimeCapabilities.FromSeed` refuses
  a pair with no row, a pair with two, a runtime or capability outside the matrix, a standing this build
  does not spell, and a row that cites neither a cell nor a note saying why — because a confinement
  decided by a default arm is the thing the table exists to end. `local` and `api` carry no probe cell
  for `none`: the record says they are confined BY CONSTRUCTION (no process, no tools) and the row says
  so in its note. `api × web` is `unmeasured` and therefore refused; a measurement, not an edit, admits it.
- **The planner is the one place, and the goldens hold the WHOLE argv.** `ConfinementPlannerTests`
  asserts each adapter's planned launch as a complete list, so an adapter that composes a sandbox flag
  of its own — or drops one — is red; a structural test subtracts the plan's fragments from the argv and
  requires nothing of `IsSandboxVocabulary` to remain. The fragments are F1–F7 verbatim: claude
  `--permission-mode plan --tools ""` / `--restricted --tools Read,Glob,Grep --add-dir <root>…` /
  `--tools WebSearch,WebFetch`; codex `--search` BEFORE `exec`, `-s read-only --ephemeral`, `-C <root 0>`;
  agy `--mode plan`, `--add-dir <root>…`; local and api nothing — a completion has no sandbox flag.
  `CwdKind` had two values, `Scratch` and `Root`: the plan's §4 also named `repo`, but no question row
  ever stands in the checkout, and that is the AsShipped launch's cwd, decided by the adapter. **A third since S3
  of `todo/PLAN_vibe_and_kimi_runtimes.md` (2026-10-13): `Snapshot`** — a coai-owned sanitised copy of the granted
  roots, made by the row's launch (D6), for a CLI that reads only its working folder (Vibe, M-V11), whose roots can
  therefore be neither its cwd nor an added directory; `ConsultantLaunches.Cwd` maps it to `ConsultantLaunch.Workdir`,
  and a planned launch standing in `Snapshot` without one is a contract violation (`MustBePlannable`).
- **Vibe's arm (S3, 2026-10-13).** `vibe` is the sixth runtime of the table and the planner: `none` stands in an
  EMPTY `Scratch` folder, `disk` in a `Snapshot` of its roots (named in `Planned.SnapshotSources` since the #811 checkpoint round — `AddDirs` is for launch flags only, and Vibe's is empty), both with D2's pair `ConfinementPlanner.VibeReadOnly`
  (`--agent plan --enabled-tools read_file`, which `VibeRuntime`'s reviewer argv now reads too — one spelling), never
  `--trust` or `--add-dir` (D3). `--enabled-tools` and `--trust` joined the sandbox vocabulary; `--agent` did not,
  because agy's adapter names its own read-only agent. The rows: `none` and `disk` `confined` on research/RESULTS_vibe_confinement.md's
  M-V11/M-V1/M-V15 and M-V6/M-V14/M-V1 — denied writes do not prove bounded READS, so the disk row rests on M-V6's
  read cell itself — and `web` `unmeasured` (no Vibe cell exercises the web), so the matrix refuses it. Those rows
  cite the Vibe record and its `M-V…` cells, dated 2026-10-12, and `CapabilityMatrixTests` holds each row to the
  record it cites (`Records`), not to one record for all. **An unmeasured pair's refusal names the record its own row cites** (before the S3 gate): `CapabilityMatrix.RecordOf` reads the `research/RESULTS_….md` its `resultRef` names (the first run's record when it names none), and `capabilityAdmission.ts`'s `recordOf` is its twin — so `vibe × web` sends a person to research/RESULTS_vibe_confinement.md, and the first five runtimes' sentences are byte for byte what they were.
- **Kimi's arm (E5.6 of `todo/PLAN_vibe_and_kimi_runtimes_E5.md`, 2026-10-27).** `kimi` is the seventh runtime of the table
  (`RuntimeCapabilities.Runtimes`, hand-written, and the seed's `runtimes`) and of the planner: `disk` stands in a `Snapshot` of its
  roots (`SnapshotSources` = the roots — a branch's `AGENTS.md`, skills, sub-agents and `.mcp.json` load from disk with no client call,
  M-K9), `none` in an EMPTY `Scratch` folder, and **no flag on either, ever** — Kimi's confinement is coai's ACP shim (D15), not its argv,
  so the sandbox vocabulary gains nothing (and `KimiConsultant` refuses a plan that carries one). The rows, on
  research/RESULTS_kimi_confinement.md's `M-K…` cells dated 2026-10-13 (kimi 2.1.1): **`none` and `disk` both `unconfined`** — `Read` is
  bounded by the shim, but `Grep` and `Glob` read an outside file by absolute path 3 of 3 (M-K6), and the cwd plays no part in that, so an
  empty folder confines nothing (unlike Vibe's `none`); `disk` also cites M-K9 and M-K9 (e) (why the roots are COPIED), both cite M-K3/M-K4
  (0 of 15 writes); each note names the version and says `WebSearch`/`FetchURL` are announced and unmeasured. `web` is `unmeasured`
  (RESULTS §7, §14), so the matrix refuses it naming the Kimi record. Both admitted rows are FLAGGED `unconfined` (D13) — a person sees
  **Can read this machine**.
- **Refuse, never redact — and the refusal never quotes what it refused.** A web row's model may be
  unconfined (codex, F2), so what the row is GIVEN is the only thing ours to control, and a question
  with a hole where a path was still says there was a path. The sanitiser answers ONE class — the first
  found, a secret first and the length last — with its cure; the checkout and the roots are asked
  BEFORE the generic path shapes so the more specific cure wins; a public link — http, https or ftp, and
  since S4b NOTHING else — is set aside before the path checks so it may be cited, any other `scheme://`
  (`vscode://`, `ssh://`, `smb://`, `git+ssh://`) is refused as `scheme`, and the host checks run over the
  whole text so a private link may not be cited either. **Since S4b every check reads the text as a model
  reads it** (`TextAsRead`): Unicode format characters (`Cf` — zero-width, bidi, the soft hyphen, tags)
  removed and the compatibility forms that spell ASCII folded the way NFKC folds them — the full-width block,
  every space separator, the small form variants, the mathematical letters and digits, the super- and
  subscript digits, the Latin ligatures, the dot leaders. The fold is ours because `string.Normalize(FormKC)`
  returns its input unchanged under `InvariantGlobalization`, which every binary here is built with (measured
  2026-10-02 and pinned by `TextAsReadTests`). The question itself is never rewritten: one carrying a format
  character is refused as `invisible` (after `secret`, which is found on the folded text). Two measured edges: `max_tokens=8192` is a SECRET by the credential words (`token`) and is
  refused as one before the config class is reached, which is the order; `Question: …` is prose, because
  a `key: value` line refuses only a config-shaped key (ALL_CAPS, or carrying `.`, `_`, `-`).
- **The secret check is the redaction's own passes, classifying.** `Redaction.FirstSecretClass` runs
  the private-key pass, the parameter pass, the three shapes and the labelled pass over the same
  characters `SafeSource` reads and names the first that would have fired — one list of shapes, kept
  level with the extension by the parity harness — and fails closed (`unredactable`) as the redaction
  does. `SecretCheck` refuses on it rather than redacting, for the sanitiser's reason; the plan named
  the check without saying which, and this is the choice. "After SecretCheck" is a type:
  `CheckedContext` has no public constructor, and `ApiQuestionPrompt.Compose` takes nothing else. Since S4b
  it reads both the raw text and `TextAsRead.Normalised` of it (folding can also JOIN what the raw text kept
  apart, so a shape either reading reveals is a secret), and `Inspect(text, what)` names which text it refused —
  the fan-out checks the QUESTION as well as the context on every non-web row.
- **One answer reader.** `QuestionAnswer.Parse` reads the api row's `{answer, sourceRequests}` through
  `GeminiPayload.Extract` and `ReviewParser.ReadRequests` (internal now, the same path validation a
  feature reviewer's requests get), and the local consultant's `ConsultantAnswer.TextOf` delegates to it:
  an empty `answer` is empty, prose is the answer, and prose that happens to begin with a brace is still
  the answer.

Tests, each watched red for the real reason before the type existed (`CS0234`/`CS0246` naming the
missing namespace or type): `CapabilityMatrixTests` (the vectors, the seed row for row, the broken-table
refusals over a full fixture of every pair — fifteen rows then, eighteen since S3 — and the Vibe rows' record), `ConfinementPlannerTests` (the fragments, the refusals, the
adapter goldens, the structural subtraction, the AsShipped argv pinned byte for byte),
`WebQuestionSanitiserTests` (one test per class, the class list pinned, a clean question unchanged),
`SecretCheckTests` (a path and a fence pass, each class refused without quoting the value, the
constructor absent).

### The rows, the base prompts and the CLI prompt (2026-10-01, PLAN_question_consultant.md S2)

Three more pure units beside the five above, for the fan-out that S2 built in the server:

| Type | File | What it is |
|---|---|---|
| `QuestionRow`, `QuestionRows`, `QuestionRowsSetting` | `QuestionConsult/QuestionRow.cs` | the parser of `COAI_QCONSULT_ROWS`: a model and exactly one base prompt per row, on or off (an old `acknowledged` field is read past — D13 revised 2026-10-03); a row with no id, vendor or prompt dropped and said, a second row under one id dropped and said, the SEVENTH active row and after switched OFF and said (`MaxActive = 6`); the same prompt on several rows is ordinary; an unreadable value is `Unreadable`, and the tool then refuses by name |
| `QuestionPromptSet`, `QuestionPromptDefinition`, `QuestionPromptsSetting` | `QuestionConsult/QuestionPromptSet.cs` | the three shipped base prompts (`question-disk` · `question-web` · `question-opinion`, one per capability), embedded from `shared/question-prompts.json` like the role seed and refused whole as a broken build; a person's own (`COAI_QCONSULT_PROMPTS`) checked row by row — the override-file id rule (`RoleComposition.IsPromptId` since S4b: the slug AND not a Windows device name — the set's own copy of the expression had let `con` through), no shipped id redefined, a capability of the three, a text — and joined after the shipped ones. Named `…Set` rather than the plan's `…Catalog`: the retired-name guard (`NothingReadsAnotherProgramsSourceTests`) forbids the substring `PromptCatalog` in source |
| `QuestionPrompt`, `QuestionPromptInput` | `QuestionConsult/QuestionPrompt.cs` | the CLI rows' prompt by capability — the instruction, what the row has, the roots (disk), the outline (none) and the context fenced with the question's nonce, the question LAST; a WEB input carrying a context, an outline or a root is refused by name (A2 as a contract), a none input carrying a root too. The `api` row keeps `ApiQuestionPrompt`, which speaks its schema |

`CoreJsonContext` gained the seed and the two wire shapes (every field nullable: an omitted field arrives
null whatever a declaration says). Tests: `QuestionRowsTests`, `QuestionPromptSetTests`, `QuestionPromptTests`
— each watched red (`CS0246`) against a tree without the types.

## Feature availability, read from the shared file (2026-10-04, PLAN_one_model_catalog.md E2.1)

`Catalog/FeatureAvailability.cs` embeds `shared/feature-availability.json` — the file the extension generates its
pickers from — as `CoaiMcp.Core.feature-availability.json`, read through `CoreJsonContext` (`FeatureAvailabilitySeed`,
`FeatureListsSeed`, `EffortRowSeed`). `Builtin.Consultant`, `.Chat`, `.Effort` and `EffortOf(runtime)`; `FromSeed`
refuses (by `InvalidOperationException` naming the problem — a broken embedded file is a build defect) a feature that
names no runtime or one the file does not declare, and an effort row with an unknown runtime or source.
`ConsultantResolution.Consulting` IS `Builtin.Consultant`: the server and the panel answer "which runtime can
consult" from one list (`FeatureAvailabilityTests`, red first on "equal, but a copy").

## Bugz ranking is allowed by runtime (2026-10-04, PLAN_one_model_catalog.md E2.1)

`Collecting/RankingModels.IsAllowed(model, runtime)` matches `Local` (`shared/ranking-vendors.txt`, now a list of
RUNTIMES) against the runtime of the row the model names, which `--collect-bugs --runtime` supplies; without it the
row id stands in, so `local/<model>` means what it did. A second local instance (`local-2`, the migration's
`bugz-local`) is allowed, and a row merely called `local` on a cloud runtime is refused, its runtime named in
`Refusal(model, runtime)` (`BugzRankingMatchesTheRuntimeTests`, `CollectRunTests`).

## `PersonInstruction` (2026-10-05, PLAN_one_model_catalog.md E2.5)

`Catalog/PersonInstruction.cs`: the person's own instruction for a row as a reviewer reads it — `Heading`, `ContractHeading`,
`Section(text)`, `HasContract(prompt)` and `PlacedIn(prompt, text)` (before the first contract heading at a line start;
the prompt unchanged when there is none — a caller that must know asks `HasContract` first). In core because two composers place it: `ReviewerPrompt` on this machine and the Team server for a remote row, so
both reviewers read the same sentence.

## Thinking rows in `FeatureAvailability` (2026-10-05, PLAN_one_model_catalog.md D12, E3.2)

`shared/feature-availability.json` gains a `thinking` row per runtime (`probe` | `unmeasured` | `none`, always with a
note). `FeatureAvailability.Thinking` / `ThinkingOf(runtime)` read them beside the effort rows (a runtime the file does
not name has none); `ThinkingSources` is declared before `Builtin`, because static fields initialise in textual
order and `Builtin` loads the file through them. Only `api` is `probe` today — the model's probe report says whether
its thinking can be switched off; the extension draws a switch nowhere else.

## Streamed answers (2026-10-06, research/PLAN_api_streaming.md)

An api row may ask for its answer as a stream (`"stream": true`). Two pure types turn the stream into the answer shape
the non-streaming path already reads, so a streamed and an unstreamed answer are judged by ONE reader:

- `SseEvents` — lines into `data` payloads by the SSE rules: blank lines and `:` comments (`: keep-alive`,
  `: OPENROUTER PROCESSING`) skipped, `event:`/`id:`/`retry:` skipped, one optional space after `data:`, several
  `data:` lines joined, `data: [DONE]` ends and nothing after it is read, a trailing CR tolerated.
- `StreamAssembler` — payloads into one completion JSON (written with `Utf8JsonWriter`: the binary is Native AOT):
  `choices[index 0].delta.content` joined; reasoning (`reasoning_content` or `reasoning`) COUNTED and kept only as a
  short quote, never in the content; the last non-null `usage` wherever it came; the last non-null `finish_reason`.
  `StreamEnd.Failed` for an `error` chunk or a failure reason (`error`, `network_error`, `sensitive`,
  `insufficient_system_resource`, `aborted`) — winning over a later `stop`; `StreamEnd.Broken` when neither
  `[DONE]` nor a `finish_reason` arrived.
- `ApiTurn.Stream` reaches `ChatRequest.Body(..., streamed)` through every module; on it writes `"stream": true`
  followed by `"stream_options": {"include_usage": true}`, off it writes exactly the bytes every golden holds.
- `ApiRowSettings.Stream` / `ApiEffective.Stream`: the row's own switch — no environment knob, no module default.

## What runs now: the router, the model names, the work plan (2026-11-23, v2 epoch 3 E1 code gate)

Pure code in `src_mcp/core/Roles/` and `src_mcp/core/Work/`; the server half (jobs, runner, BA) is in module_server.md, *What runs now: role jobs, the router, the BA*.

- **`RoleRouter.Route(RouteRequest, RouteTable)`** returns a `RouteResult`, a closed pair: `Routed(Models, Why)` or `Refused(Reason)`. Its two rule functions (`Important`, `Ordinary`) also return a `RouteResult` (the old four-field tuple that mixed route data and a refusal is gone; no behaviour change), and `Judged` then checks the whole list. In order: an important task (`ImportantRule`: `security: true`, kind `security`, complexity 10 — the validator lists the same tasks) takes the `important` list and refuses an explicit model outside it; an explicit model goes first, then the role's list; a coder task takes its complexity band's model, then the coder list; no duplicates; an empty list is a refusal naming `COAI_ROLES_MODELS`; every entry must keep `VendorRouting` and pass `RoleModelNames`. No IO, no clock; vectors in `shared/role-route-vectors.json` (`ARoleIsRoutedTests`).
- **`RoleModelNames`** embeds `shared/role-model-names.json`: claude aliases `opus sonnet haiku fable` plus `verifiedIds` (full ids seen as real, one `source` each); codex and agy names from their lists. No shape pattern for claude ids: a typo has the shape of a real id. `Refusal(model, vendor, key)` is empty when allowed, else a sentence that names the key. A vendor the file does not name is not judged here.
- **Work plan (`core/Work/`).** `shared/work-plan.schema.json` and the rules of `shared/work-method.md` are checked by `WorkPlanValidator` (structure, tasks, dependencies, parallel, limits rules in `Work*Rules.cs`); the reader sits behind `IYamlReader`, and the shipped reader is `StrictYamlReader`, a strict subset of YAML (block maps and lists, `[]`, plain and quoted scalars, comments; anchors, tags, duplicate keys, two documents and over 64 KiB are errors), written for Native AOT. Quoted scalars are read by small steps (`ParseQuoted`, `ScanQuoted`, `Step`, `Closing`, `QuotedScalar`) so each stays under the complexity cap. `OverlayWorkFolder` lets the BA role validate disk plus its output before anything is written; `BaOutput` reads the BA's JSON answer.

## What runs now: the scout's and the judge's contracts and the evidence check (2026-11-25, v2 epoch 3 E3 s1)

Pure code in `src_mcp/core/Roles/`; the server half (the roles' work, the envelope, the route rule) is in module_server.md, *What runs now: the scout and the judge*.

- **`RoleEvidence`** (no IO; lines come through `IEvidenceSource`) judges one evidence item `{file, line, text}`: the text FIRST (`IsBlank`: white space, or only zero-width and other characters that draw as nothing, is an error before any line is read — a substring of a blank line would otherwise "hold" it), then the path (`PathProblem`: absolute, drive, `..`, `.git`, control characters, a credential name by `CredentialFiles`), then the source. `Check` gives an `EvidenceVerdict`, a closed pair: `Error(sentence)` (an error of the answer, the file was never asked about) or `Checked(verified, why)`. `CheckFile` is the same for a file a scout lists (`verified` = it exists as a file). A line holds a text when `Collapse(line)` contains `Collapse(text)` (runs of white space are one space).
- **`ScoutOutputReader`** and **`JudgeOutputReader`** read an answer against `shared/scout-output.schema.json` and `shared/judge-output.schema.json`, as `BaOutputReader` and `CoderReportReader` do: strict keys per arm, every problem listed with its place (`facts[1].evidence[0].text: …`), a closed `ScoutRead` / `JudgeRead` of answer, refusal or problems. The limits (facts 40, claim 400, evidence 1 to 5, text 300, files 60, unknown 20; findings 30, summary 1500, title 120, detail 1500, fix 600, rejected 8) are public constants; `AScoutContractTests` and `AJudgeContractTests` hold them and the keys equal to the schema files, and the prompts read the same constants. `JudgeRules` holds the three rules of the judge. Shared pieces: `RoleOutputShape` (internal), whose length checks count CHARACTERS the way a JSON schema's `maxLength` does — Unicode code points (`RoleOutputShape.Characters`, `EnumerateRunes`), not UTF-16 units, so 800 emoji pass a limit of 1,500 (`AJudgeContractTests.D1_TheLimits_CountUnicodeCodePoints_*`, 2026-11-26). `JudgeOutputReader.Read` is split into `ReadRefused` and `ReadAnswer` (cyclomatic complexity, no change of behaviour).
- The severity words are the gate's own four; the verdict words are `approve revise reject`.

## What runs now: the work pack (2026-11-25, v2 epoch 3 E3 s3 t3 — `src_mcp/core/Work/WorkPack*.cs`, `ApprovalDiff.cs`)

Pure code: no disk, clock or environment (a test scans the files for them, with a companion that proves the scan matches where there is IO). The server half is *review_plan(featureFolder)* in module_server.md.

- **`WorkPack.Build(IListedWorkFolder, IYamlReader, featureFolder, scopeFolder)`** answers `PackOutcome.Packed(Pack)` or `Refused(sentence)`. `IListedWorkFolder` is an `IWorkFolder` that also lists its regular files with their git blob ids and sizes (`WorkEntry`). The plan is read again by `WorkPlanLoader` (which now also keeps the title of an epoch, an epic and a story, the `plan` and `architecture` of the feature and the `spec` of an epic) and its dependencies resolved by `WorkDependencyRules`, so a folder that is not a clean plan is refused here too.
- **Order (`WorkPackOrder`).** `feature.yaml`; the `plan` file; the context (each epoch's file, then each epic's file and its `spec`; for a story or a task scope the epoch, the epic, its spec and the story are the ancestors); then the stories, each after the stories it depends on (and after the stories of the tasks its tasks depend on), and in a story each task after the tasks it depends on. A repeated choice: of what is ready, the smallest (epoch number, epic number, story number), then the node's name — so `s2` is before `s10`, and a loop still gets one fixed order. One `D <node> <title>` for each node outside the scope that a scope node depends on.
- **Limits.** 64 KiB per file (`FileBytes`), 2 000 entries (`Entries`), 256 KiB for the pack text (`PackBytes`); over any is a refusal that says the size — for the pack, its three largest sections — and nothing is cut. A name that `plan` or `spec` gives must be a path inside the folder (no `..`, no drive, no `\\`, not a credential-shaped name) and a regular file of the commit.
- **Text (`WorkPackText`).** `**Not sent** (not reviewed, and not part of the approval): architecture files: …; markdown files beside the nodes: …; nodes outside the scope: N.`, then one `## <repository-relative path>` section per file with the file in a fence one backtick longer than the longest run in it (never fewer than three), sections separated by a blank line.
- **Outside dependencies in the text (2026-11-26).** `WorkPackText.Compose` puts ONE line after `Not sent` and before the first file, for EVERY scope (owner decision Q8; first for a story or a task scope only, by the code checkpoint): `**Depends on, outside the scope** (named in the approval; the files are not sent): <node> ("<title>"); …`, the same nodes and titles as the `D` lines of the approval, so what the id covers is what the reviewers read. The approval ids did not change (the E3 epic scope at plan commit 99fb13fd still gives 9d6dda78…); the text id of every scope that has an outside dependency did, whole-epic ones included. Test: `AWorkPackIsTopologicalTests.D2_*`.
- **The approval.** `Pack.Approval` is the `F <blob> <path>` line of EVERY packed file, in pack order, then the `D <node> <title>` lines; `ApprovalId` is SHA-256 (hex) over those lines each ended by a line feed. A `RESULTS_*.md`, an architecture file and a node nobody in the scope depends on are in no line. `ApprovalDiff.First(approved, now)` compares by key (a path, a node) and says the first approved file whose blob changed or went, then a file the pack reads now that it did not, then the same for dependencies.
- **Vectors:** `shared/work-pack-vectors.json` (order, scope, dependency lines, the over-limit refusal), read by `AWorkPackIsTopologicalTests`. The old scan that keeps the validator sources free of typed work-method limits skips the `WorkPack*.cs` files, whose constants are byte sizes.

## What runs now: the graph, the slot math, the integration rule, the resolver's output and clock, the run's states (2026-12-02, v2 epoch 3 E5 — `v2/epoch-3/e5-work-scheduler/SPEC.md`)

All pure: no IO, no clock, no process. The files are in `src_mcp/core/Work/`.

- **`WorkGraph`** is the graph of one run, made from a validated feature, the resolved edges of `WorkDependencyRules.Check` and a scope. A task waits for the tasks it names; an epic or story `dependsOn` is one edge to each task of the named node; a task outside the scope that a scope task waits for must be merged already, else the scope task is `blocked` from the start and the answer names it. The ready tasks are ordered by the longest path that remains, then the higher complexity, then the id. Two tasks run together only when both say `parallel: true`, no path leads from one to the other and their `files` do not overlap (`WorkParallelRules`, opened for reuse, across stories too); a `parallel: false` task runs alone.
- **`SlotMath`** is the number of slots (`COAI_HEAVY_SLOTS`: `auto` is `clamp(1, 3, processors / 4)`, 2 at most on WSL, a number above that is refused with the ceiling in the sentence) and the memory test of the reservation (the capacity line and the line of the moment), and `SlotEntry`, one live reservation.
- **`IntegrationRule`** answers whether a candidate may advance the branch: a green record must stand for the SAME check id and the SAME tree. The check id is one hash of the commit's tree, the base tree, the resolved step plan and the format version.
- **`ResolverOutput`** reads the resolver's answer: strict JSON, 256 KiB at most, one object, each finding id exactly once and no other, `accept` or `reject` in those letters, a reason of 1 to 2,000 characters that is not blank. Any fault is one named fault and a failed attempt; the reader never throws (a lone surrogate escape is `not-json`, E5-S27).
- **`ResolutionClock`** and `ResolutionSettings` are the clock of the resolver: the grace (`COAI_WORK_RESOLVE_GRACE_SECONDS`, 60, 0 to 600), three attempts, one clock from the first ask (`COAI_WORK_RESOLVER_SECONDS`, 600, 1 to 3600). A setting that is not usable is refused with the legal values and is never read as the default. A cap refusal is not an attempt.
- **`WorkRunState`** holds the states of a task (`waiting`, `running`, `job-green`… and the nine end states `merged`, `failed`, `blocked`, `merge-conflict`, `candidate-red`, `findings-accepted`, `gate-refused`, `not-started`, `interrupted`) and the events that move them (`Started`, `JobGreen`, `Merged`, `Ended`, `NoSlot`, `Requeued`, `Cancelled`, `TimedOut`, `Stopped`). A start refused for want of room is `Requeued`, not an end. The outcome is derived: `done` when every task merged, `partial` otherwise, and `cancelled`, `timeout` or `failed` (with the stop word) when the run was ended.

## E1 of the several-consultants plan changes nothing in Core (2026-12-10)

`todo/PLAN_cons_asks_several_consultants.md` E1 lives in the server (`src_mcp/src/Server/Consultation/`) and in the texts of `Tools.cs`, `Program.cs` and `Prompts.cs`. The fence a consultant's advice is wrapped in
(`ConsultationFence.Advice`) is the same one, written once per consultant in a group's reply; nothing in `src_mcp/core` knows a caller can have several consultants.
