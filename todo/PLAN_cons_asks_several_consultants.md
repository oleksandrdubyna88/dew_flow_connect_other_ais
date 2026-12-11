# PLAN — cons asks several consultants at once

> Status: **approved by the owner 2026-12-10 (all draft answers of section 10); nothing implemented yet.** Scope: `src_mcp` (the `COAI_CONSULTANTS` reader, the
> consultation turn and a fan-out over it, the replies of `cons`, `cons_close` and `status`, the consultant health keys,
> the tool texts) and `src_vs_code` (the `coai.consultants` reader and wire, the Cons tab's pickers, the health block
> per consultant, help). Not in scope: a new vendor, `consask`, the hub (epoch 2), the Team server.
>
> Related docs: [PLAN_consultant.md](../research/PLAN_consultant.md),
> [PLAN_the_consultant_has_its_own_vendors.md](../research/PLAN_the_consultant_has_its_own_vendors.md),
> [PLAN_a_consultation_closes_with_an_outcome.md](../research/PLAN_a_consultation_closes_with_an_outcome.md),
> [PLAN_consult_limits_kinds_and_help.md](../research/PLAN_consult_limits_kinds_and_help.md),
> [PLAN_question_consultant.md](PLAN_question_consultant.md), [module_server.md](../research/module_server.md),
> [module_extension.md](../research/module_extension.md).

## 1. The symptom

The owner, 2026-12-10: "add that in cons you can choose more than 1 model".

- `coai.consultants` maps each kind of caller (claude, codex, gemini, other) to ONE consultant. On the Cons tab,
  "Claude Code asks" is one dropdown.
- So `cons` asks one model. The owner's antigravity row is ticked Cons on Models and never answers `cons`.
- `consask` already asks several rows at once and returns each answer in its own fence.

The goal: a kind of caller can have up to three consultants, for example codex-2 and antigravity-2 for Claude Code. One
`cons` call asks them at the same time and each answer comes back separately. A person with one consultant sees no
change.

## 2. What exists (verified at `0a0d5822`, 2026-12-10)

| Fact | Where |
|---|---|
| The setting is an object per caller kind; the shipped default is four pairs | `src_vs_code/package.json:899-957` |
| The extension's one reader of a stored entry; an array reads as `{}`, so as the shipped pair | `src_vs_code/src/consultSettings.ts:611-621`, `:676-680` |
| The Cons tab: one `<select data-setting="consultantRow">` per caller, its health block under it | `src_vs_code/src/consultantPicks.ts:158-169` |
| A pick is stored as `{ vendor: '<catalog row id>' }`; the shipped pair is absence | `src_vs_code/src/consultantPicks.ts:129-137` |
| The wire `COAI_CONSULTANTS`: one entry per caller that differs from its shipped pair | `src_vs_code/src/consultantsWire.ts:45-64`, `:91-96` |
| The server's DTO and parse; a value that does not parse refuses every `cons` | `src_mcp/src/Server/SettingsJsonContext.cs:120-130`, `src_mcp/src/Server/Consultation/ConsultantRouting.cs:89-110` |
| `ConsultantRouting.For` has four call sites | `ConsultationService.cs:375`, `:492`; `ConsultantsReadMode.cs:106`; `ConsultantCheckMode.cs:205` |
| The `cons` flow: lock, resolve, count, snapshot, launch, snapshot, fence | `src_mcp/src/Server/Consultation/ConsultationService.cs:455-541`, `:598-691`, `:775-802` |
| The call is counted last, just before the launch | `ConsultationService.cs:526` |
| One consultation per repository at a time | `src_mcp/src/Server/Consultation/RepositoryLock.cs:17-19` |
| A record is one conversation: vendor, model, runtime, handle, turns, outcome | `src_mcp/src/Server/Consultation/ConsultationRecord.cs:72-86` |
| A failed turn decides the give-back, the ledger row, the health file and the wire answer in one method | `src_mcp/src/Server/Consultation/ConsultationFailedTurns.cs:194-209` |
| Health and check files are one set per caller kind | `ConsultHealth.cs:213`, `ConsultCheckState.cs:264-266` |
| The survey has one row per caller kind; the page finds its row by `callerKind` | `ConsultantsReadMode.cs:88`, `src_vs_code/src/consultantHealthState.ts:223-224` |
| The extension's health code is keyed by a string and already has a second key form, `model-<row id>` | `src_vs_code/src/consultantCheckRun.ts:53-63` |
| `consask`: rows in parallel with no scheduler and no lock; one snapshot per root before any launch; one status | `src_mcp/src/Server/QuestionConsult/QuestionFanOut.cs:275`, `:390`, `:454-478` |
| Two snapshots cannot name a writer, and the sentence says so | `src_mcp/core/Consultation/FilesystemSnapshot.cs:52-70` |
| Every file a launch writes has a GUID in its name | `src_mcp/runners/Consultation/IConsultantRuntime.cs:150` |
| The band and the log read one record per conversation | `src_mcp/src/BandJsonMode.cs:256-267`, `src_mcp/src/Server/Consultation/ConsultationRows.cs` |
| `ConsultationService.cs` is 943 lines, past the 800 cap | [PLAN_consultation_service_and_program_under_800_lines.md](PLAN_consultation_service_and_program_under_800_lines.md) |
| The extension sends a field only to a binary that lists its feature | `src_vs_code/src/binaryFeatures.ts:19-52`, `src_mcp/src/Server/FeaturesMode.cs:37` |

README.md describes `cons` in one sentence (`README.md:158`, the band). ARCHITECTURE.md has no section about `cons`
(checked by search).

## 3. Decisions

### D1. The stored shape: the entry keeps its place, and gains `also`

```json
"coai.consultants": {
  "claude": { "vendor": "codex-2", "also": [ { "vendor": "antigravity-2" } ] }
}
```

- The caller's entry is the FIRST consultant, exactly as today. `also` is an optional list of further entries of the
  same shape. One consultant is written with no `also` member, so that file is the file of today.
- An old single-object value is read unchanged. Nothing is migrated and nothing is asked.
- Why not an array per caller: an older extension reads an array as "nothing chosen" and falls back to the shipped pair
  (`consultSettings.ts:616-621`), which sends a working tree to a vendor nobody picked. An older server reads an array
  as an unreadable setting and refuses every `cons` (`ConsultantRouting.cs:98-108`). With `also`, both older halves
  skip the unknown member and ask the first consultant.
- Why not a second setting: `consultants` is already in every list of setting names (backup, export, migration
  triggers, per-side overlay). A second key would have to be added to each of them.
- A consultant's NAME is what the person sees on the page: the catalog row's id when the entry carries a row, else
  the `vendor` id. Two rows can share a vendor id (one vault key), so the name, not the vendor, tells them apart.

### D2. Validation

- At most **3** consultants per caller (the first and two in `also`). One constant on the server; the extension's is
  held level with it by `panelServerDefaultsAgreement.test.ts`.
- A name listed twice for one caller (compared without case) is asked once. Entries past the third are not asked.
  An `also` inside an `also` entry is ignored. Each of the three is a sentence in the setting's complaints, shown on
  the settings page, and in the reply's note.
- `also` that is not a list of objects does not parse: the setting is unreadable and `cons` is refused, as today.
- A name that resolves to nothing is not a parse fault. That consultant is refused by name when asked (the resolver's
  existing rule), and the others still run.
- The default is unchanged: one consultant, the same four pairs.

### D3. The wire

- `COAI_CONSULTANTS` keeps its shape; a caller's entry gains `also` with entries of the same DTO shape.
- The server lists a new feature, `consultantsMany`, in `--features`. The extension writes `also` only to a binary
  that lists it. To an older binary it writes the first consultant alone, and the Cons tab says that the installed
  coai-mcp asks only the first model.
- One consultant crosses byte-for-byte as today.
- The Team server never reads this setting (a consultation is refused on `remote`), so it does not change.

### D4. One call: one lock, one count, and what is taken once

- One `cons` call takes the repository lock once and holds it until the last consultant has settled.
- Taken once under the lock and shared by every consultant: the invariant's first snapshot, the shaped working tree
  (status and diff) that the prompts carry, and HEAD (commit and branch) for the records. Every consultant is shown
  the same tree.
- A consultant that must not stand in the checkout (Vibe) still gets its own copy per conversation; that rule is not
  changed here.
- The consultants are not told about each other and never see each other's advice.

### D5. In parallel, each with its own deadline

- Every consultant that can be asked is launched at once (`Task.WhenAll`, no scheduler cap: the `consask` precedent).
- Each has its own deadline, as today: its model's timeout on Models, else the reviewer timeout, plus the turn's
  grace (`ConsultationDeadline`). The call returns when the slowest has ended.
- A consultant that times out, fails or is refused does not stop the others. The caller's own cancellation stops
  them together.

### D6. The reply

- **One consultant configured: the reply is byte-identical to today's** — `consultationId`, `turnIndex`, `maxTurns`,
  `advice`, `costUsd`, or `{"error": "…"}`.
- **Several configured:** the same field names with the same meaning, plus three.

```json
{ "consultationId": "<the consultation>", "status": "partial", "turnIndex": 1, "maxTurns": 5,
  "advice": "<consultant_advice vendor=\"codex\" model=\"…\" turn=\"1/5\" status=\"advisory_only\" nonce=\"…\">…",
  "consultants": [
    { "consultant": "codex-2", "id": "<its own id>", "vendor": "codex", "model": "…", "status": "answered",
      "turn": 1, "seconds": 41.2 },
    { "consultant": "antigravity-2", "id": "<its own id>", "vendor": "antigravity", "model": "…",
      "status": "timed_out", "reason": "…", "cure": "…" } ],
  "costUsd": null }
```

- `advice`: each kept answer in its own fence, in the configured order. A fence is built by the unchanged
  `ConsultationFence.Advice`: its own vendor, model, turn and nonce, then the IMPORTANT note.
- `status`: `complete` when each consultant asked in this call answered; `partial` when some did; `failed` when none
  did (then there is no `advice`). The words of `consask`.
- A consultant's own `status`: `answered`, `timed_out`, `failed`, `refused` (not launched), `withheld` (D11) or
  `skipped` (a follow-up that it could not take, D8). Everything but `answered` carries `reason`, and `cure` when
  there is one.
- `costUsd`: the sum of the known shares; null when no consultant priced its turn. `alert`: the tree-changed
  sentence, once, when D11 fired.
- A refusal decided before any launch is still `{"error": "…"}`: switched off, unreadable setting, bad arguments,
  lock held, cap spent, unknown id, or no consultant can be asked (each reason named).

### D7. Ids: one for the call, one per consultant

- Each consultant keeps its own record, exactly today's `ConsultationRecord`, with two new members: `group` (the
  consultation's id) and `consultant` (its name). Both are empty on a record asked alone and on every old record.
- The reply's `consultationId` is the group's id. A consultant's own id is its `id` in `consultants`.
- A group index, not a scan (deviation decided by the code gate on 2026-12-10, replacing "no group file"): `consultations/groups/<group id>.json` lists the member records' ids in order and is written, under the repository lock and before any launch, together with the member records; a follow-up or close on a record's own id reads that record only, and on the group's id reads the index and the members it names.
- Membership is durable before any launch: every member's record is written, under the repository lock, before the
  first consultant is launched, and each record also carries `members` (the names of the whole group, in order). A
  follow-up or close that finds fewer records than `members` names says which are missing and acts on the ones it
  found; it never treats a short set as the whole consultation. A test kills the call after each record write and
  checks the follow-up's answer.
- Why records stay per consultant: the store, the sweep, the projection, the health files, the billing counter and
  the vendor handle are all written against one conversation. Nothing of them changes.

### D8. A follow-up

- `cons` with the consultation's id sends the report to every consultant of it that can still answer (open or
  interrupted, turns left, not idle past its budget), in parallel, each on its own vendor conversation.
- `cons` with a consultant's own id continues with that one alone, through today's path, and returns today's reply.
- A consultant that is closed, failed, out of turns or idle is not asked: it is listed as `skipped` with the reason.
  A consultant that failed on the first turn is not retried; a new consultation asks everyone again.
- The repeat rule (a problem text that repeats an earlier turn) is asked per consultant. When no consultant can take
  the follow-up, the call is an `{"error"}` and nothing is counted.
- No new tool argument: the input schema of `cons` does not change.

### D9. Closing

- `cons_close` with the consultation's id records the outcome on every consultant of it that has no verdict yet. One
  that already carries the same verdict is left alone; one that carries a different verdict is kept and said; a failed
  one has no outcome to record and is listed.
- `cons_close` with a consultant's own id closes that one alone, as today. This is how "codex-2 solved it,
  antigravity-2 did not" is recorded.
- The reply keeps `id`, `outcome`, `recorded`, `said`; for a group it adds `consultants` (name, id, recorded, said).
- The person's door (`--close-consult`) takes either id through the same method.

### D10. Caps and cost

- `coai.consultCallsPerSession`: one call counts **1**, however many consultants answer. The counter is taken once
  per call, last, as today. The spend bound becomes calls × consultants: 10 × 3 = 30 launches at the defaults. The
  help text says so.
- The call is given back once, and only when no consultant answered and every launched consultant failed in a way
  that gives the call back (`ConsultFailure.GivesTheCallBack`). A partial call stays spent.
- `coai.consultTurns` is per consultant conversation. Each fence states its own `turn`. `turnIndex` is the highest
  turn answered in this call.
- A follow-up on one consultant's own id is a call and counts 1.

### D11. Read-only, and "its advice is withheld", per consultant

- The rule: a consultant's advice is kept only when the checkout at the moment ITS process ended equals the one
  snapshot taken before any launch.
- The comparison runs at each consultant's own end, through one gate. A change once seen by any comparison stays seen
  for the rest of the call.
- Known limit, the same as today's single `cons`: a file that a process creates and removes again before the next
  comparison is not seen, because snapshots compare states, not events. This plan does not make that limit wider:
  it adds comparisons (one per consultant end), never fewer. The limit is written in `research/module_server.md` next
  to the rule, and a test pins it (a create-then-remove inside one launch is not reported), so a later change of
  mechanism has to change that test on purpose.
- So the consultant whose process wrote is always withheld. A consultant that ended before the change keeps its
  advice. A consultant still running when the tree changed is withheld too: two snapshots cannot name a writer
  (`FilesystemSnapshot.cs:52-62`), and it may have read what the other wrote.
- A withheld consultant has status `withheld`, its record carries the alert, and the paths are named. Nothing is
  deleted or reverted. The others are not stopped early.
- Each consultant keeps its own read-only launch flags and its own confinement, unchanged.

### D12. What the ledger, the log, the band and the report count

- The usage ledger: one row per consultant per turn, with that consultant's own id. Unchanged code.
- The rounds log, the sidebar and the band of E3: one row per conversation, so one per consultant, each with its own
  vendor, model, tokens, cost and outcome. Unchanged code. `README.md:158` is reworded.
- The per-item report (`--plan-report`) counts records, so a call with two consultants is two `cons`.
- One call with two consultants is therefore two rows in each of these and one call against the cap. No schema step.

### D13. Health, survey and check per consultant

- A health key: `<kind>` for a caller's first consultant (today's files, unchanged), `also-<kind>-<name>` for each
  further one, beside today's `model-<row id>`. One function on each half builds it.
- `--consultants`: one row per consultant, with a new `consultant` member; a caller's first row keeps its place and
  shape, so an older page still finds it.
- `--check-consultant --caller <kind> --consultant <name>`: the same run, lock and record under that consultant's
  key. Without `--consultant` it checks the first. The page offers the Check of a further consultant only to a binary
  that lists `consultantsMany`.
- `providers` and the preflight: `cons` is available when at least one consultant of the caller can be asked.
- An `also-*` health file whose name is no longer configured is removed by the consultation beat after 7 days.

### D14. The settings page

- Under each caller: one picker per chosen consultant, the same `<select>` as today, with its "Runs on …" hint, its
  notes, and its health block (CLI, Confinement, Last failure, Check). The first is labelled "<caller> asks", the
  others "and also asks", each with a Remove link.
- Below them, while fewer than three are chosen and an unchosen row ticked Cons exists: an "Also ask" picker whose
  first option is "Add another model…". A row already chosen for this caller is not offered again.
- Removing the first consultant makes the next one the first. Removing the last `also` entry returns the stored value
  to today's shape.
- When the first consultant changes (removed, replaced or promoted), the `<kind>` health and check files are moved
  with it: the promoted consultant's `also-<kind>-<name>` files become `<kind>`, and the removed one's are deleted, in
  the same write. The page never shows one consultant's health under another's name; a test removes the first and
  reads the second's block.
- An older extension that saves a pick may drop `also` (it writes a new object). The new extension keeps the last
  `also` list it wrote, per caller, in its own state; when it reads a caller whose `also` is gone and whose first
  consultant is the same, the Cons tab says the other models were removed by another window or version and offers
  to put them back. Nothing is restored without that press. E2.S1 measures what the released extension really writes.
- One hint under the group: "These models answer one cons call at the same time, each separately. The call waits for
  the slowest and counts once against Calls per session."
- The help of `consultCaller` is rewritten for one or several, in English and in the four translations.

### D15. Where it is documented

- The text the AI reads: the descriptions of `cons`, `cons_close` and `status` (`src_mcp/src/Tools.cs:397-471`), the
  server instructions (`src_mcp/src/Program.cs:2615`), the `cons` prompt (`src_mcp/src/Prompts.cs:64`, `:134`).
- `research/module_server.md`: a new dated section, and the contract of "The consultant — the ninth tool" and "A
  consultation ends with an outcome" brought level. `research/module_core.md`, `module_extension.md`,
  `module_tests.md`: a dated section each. `research/architecture.md`: the seam (`also`, the feature, the health
  keys).
- `README.md:158`; `src_vs_code/package.json:919` (the setting's description); `POST_DEPLOY.md` (one check item).
- The consultant's own prompt (`src_mcp/src/consultant/consult.md`) does not change.

### D16. Units and file sizes

- `ConsultationService.cs` must not grow; it must end smaller than 943 lines. The turn moves into a unit of its own
  that ends in a value; the fan-out is a second unit over it. No `partial`.
- `panelProvider.ts` (4943 lines) and `panelView.ts` (3211) gain wiring only. `consultSettings.ts` (688) gains no
  list code: the list reader is a module of its own.

## 4. Growth

| What grows | Size at this plan's volumes | Who retires it | When interrupted |
|---|---|---|---|
| Consultation record files | at most 10 calls × 3 = 30 files a day per caller session; ≤ 20 KB each; 210 files, about 4 MB, at steady state | the existing 7-day retention sweep | the existing sweep ends a stranded `asking` record under the repository lock |
| Rows in the `consultations` table | at most 30 a day per session, about 4 KB each: about 44 MB a year per session at the cap | no retention today; not added here — a follow-up plan for consultation-row retention (the question table's is in [PLAN_question_consultant_tails.md](PLAN_question_consultant_tails.md)); the plan gate of 2026-12-10 raised it and it was declined for this plan | the projection may fail; `Reproject` catches up |
| Health and check files | at most 4 kinds × 2 further consultants × 3 files = 24 small files, overwritten in place | the consultation beat removes an unconfigured `also-*` file after 7 days | a check left `checking` is settled by the existing check sweep |
| Processes | at most 3 at once per repository | each launch's own timeout, then the turn's deadline | the launcher kills the whole process tree |
| Vibe and Kimi homes | one per conversation, so at most 3 per call | the existing home sweep | the same sweep |

## 5. Boundaries

| Item | Which plan builds it | The other plan's part |
|---|---|---|
| The turn out of `ConsultationService.cs` | this plan, E1.S2 | [the 800-lines plan](PLAN_consultation_service_and_program_under_800_lines.md) does not move it again |
| The record lifecycle and the prompt composition out of the service; `Program.cs` | the 800-lines plan | this plan calls them where they are and adds no mode |

Order: whichever merges first; the second rebases. Disjoint: `Program.cs`.

Across repositories: `dew_flow_conventions · common/coai-consultant.md` (v4) says "this is you ASKING one". A sentence
for several consultants is a follow-up in that repository, with `CONSULTANT_VERSION` in
`src_vs_code/src/claudeSnippet.ts:163`. Nothing here waits for it.

## 6. Stories and tasks

Both epics are small and their stories are in this document. An `_E<n>` document is split off only if this file
passes 45 KB. Every story starts with its failing test.

### E1 — the server asks several

**E1.S1 — the setting reader takes a list**
- T1. Tests, RED: old object; object with `also`; duplicate; four entries; nested `also`; `also` of the wrong type;
  empty vendor in `also`; a caller kind with no entry.
- T2. `ConsultantDto.Also`, the validated list and its complaints, the maximum as one constant.
- T3. `ConsultantRouting.AllFor` replaces `For` at its four call sites; `For` is deleted, and a test fails naming
  file and line if a call to it comes back.
- T4. `--features` lists `consultantsMany`.
- T5. Measure the last released coai-mcp with `also` on the wire (`src_vs_code/scripts/seam-consultant-row.mjs`):
  record its reply verbatim in `research/module_server.md`.

**E1.S2 — the turn is a unit that ends in a value** (a move; no behaviour change)
- T1. `RunTurnAsync`, `PreparedAsync` and `Settle` move into a turn runner that returns answered or failed; the
  single path writes today's reply from it. Proof: the whole suite green with no test edited.
- T2. `ConsultationFailedTurns.Applied` splits into "apply" (ledger, health) and "answer" (give-back, wire).
- T3. The turn takes the first snapshot and the shaped tree from its caller.
- T4. `shared/refusal-sites.json` level with the moved sites.
- T5. `ConsultationService.cs` is smaller than 943 lines; the boundary paragraph is in the 800-lines plan.

**E1.S3 — several consultants run at once** (cornerstone)
- T1. Pure rules with table tests: the status, the order of the fences, the cost sum (absent is not zero).
- T2. The tree watch: one gate, the comparison at each end, a change that stays seen.
- T3. The fan-out: resolve each, one counter take, the shared snapshot, tree and HEAD, the parallel turns, the reply;
  the record's `group` and `consultant`; the reply's type in `ServerJsonContext.cs`.
- T4. Scenarios: two answer; one times out; the writer withheld in both orders; two rows on one runtime.
- T5. Scenarios: one take per call; one give-back when nobody answered; none on a partial call.
- T6. The health writes of one call go through the call's gate.

**E1.S4 — follow-up and close**
- T1. The consultation's id finds its records; the rules are asked per consultant; `skipped`.
- T2. `ConsultantResolver.Resumed` finds a consultant by its name in the caller's list, then by vendor id.
- T3. The group close as a pure table, then `CloseAsync`'s group arm and the reply's `consultants`.
- T4. `status` lists `consultant` and `group` for each open conversation.
- T5. Scenarios: follow-up to everyone; to one; one closed in between; a repeated problem; close everyone; close one,
  then everyone.

**E1.S5 — health, survey and check per consultant**
- T1. The health key; the health store and `ConsultantsFile.Refresh` by key.
- T2. `--consultants`: one row per consultant, the first row per caller unchanged; the preflight.
- T3. `--check-consultant --consultant <name>`.
- T4. The beat removes an unconfigured `also-*` file after 7 days.
- T5. Tests, including an older reader's view: a caller's first row comes first.

**E1.S6 — the text the AI reads, and the server's documents**
- T1. The descriptions of `cons`, `cons_close` and `status`.
- T2. The server instructions and the `cons` prompt.
- T3. The tests and goldens that hold those texts.
- T4. `research/module_server.md`, `module_core.md`, `module_tests.md`, `architecture.md`.

### E2 — the person chooses several

**E2.S1 — the reader and the stored shape**
- T1. Tests, RED: old shape; with `also`; junk in `also` (a number, null, a string, a nested list); duplicate; four.
- T2. A list reader in a module of its own; `ConsultSettings.byCaller` and `stored` hold a list per caller.
- T3. Every site the compiler then lists is decided, not patched to the first: `consultantsWire.ts`,
  `consultantPicks.ts`, `consultantHealthState.ts:169`, `modelsTab.ts:36`, `catalogEdit.ts:78-83`, `:184`,
  `claudeCli.ts:43`, `:84`, `catalogMigration.ts:159`, `:367`, `:482`, `consultantWrite.ts:157`,
  `panelProvider.ts:1140`, `:4561`, and the three notes in `consultSettings.ts:493`, `:514`, `:543`.
- T4. `package.json`: the `also` member in the schema and the description, and the `PATH_SETTINGS` entry `coai.consultants.*.also[].executablePath` (a CLI path inside an `also` entry is a path setting like the first consultant's, kept per side).
- T5. `panelServerDefaultsAgreement.test.ts`: the maximum and the DTO's order level with the C#.

**E2.S2 — the wire**
- T1. `consultantsEnv` writes `also` only to a binary that lists `consultantsMany`; a golden for one consultant.
- T2. The note for an older binary: it asks only the first.
- T3. A seam test against a real binary.

**E2.S3 — the page: several pickers per caller**
- T1. The pure view and writes: choose, add, remove, promote, and each refusal.
- T2. The markup: the pickers, Remove, "Also ask", the hints.
- T3. The host: the message carries the caller and the position; `savePick` writes through the pure function.
- T4. Tests that RUN the page (`bundledPage.test.ts`): add a second, remove it, remove the first.
- T5. The notes per picker: a stranded pick, the caller's own vendor, rows ticked but not asked.

**E2.S4 — health per consultant on the page**
- T1. The health key in the state, the file reader and the watcher.
- T2. The survey's `consultant` member; a report without it reads as the first.
- T3. A Check button per consultant; a further one is disabled, with the reason, on an older binary.
- T4. Tests, with the page run for the button.

**E2.S5 — help and documents**
- T1. `help.ts` and the four translations; `helpCoverage.test.ts`.
- T2. `research/module_extension.md`, `README.md:158`, `POST_DEPLOY.md`.

## 7. Build order

1. E1.S1, then E1.S2 (the move, alone in its pull request), then E1.S3, S4, S5, S6.
2. E2.S1 to E2.S3 can start when E1.S1 has fixed the shape. E2.S4 needs E1.S5.
3. The server is released first (`mcp-v*`), then the extension (`extension-v*`).
4. In between: an older server with the new extension asks the first consultant and the page says so. A new server
   with an older extension asks one, because that extension never writes `also`.
5. The plan goes through `review_plan`, each epic's code through `review_code` with its scope, and one `cons`
   consultation is taken on E1.S3 before it is coded.

## 8. Test plan

Unit, server: the setting reader (T1 of E1.S1); the status, order and cost rules; the tree watch; the close table.

Scenario, server (`ConsultScenarioBase`, `tests_fakecli`):
- two consultants answer: `complete`, two fences each with its own vendor, model and nonce, two records with one
  `group`, one counter take, two ledger rows;
- one runs past its deadline: `partial`, the other's advice kept, the call not given back;
- a fake that writes a file (`CwdWrites`), the other ending before the write: the writer `withheld`, the other kept,
  `alert` names the path. The companion: both still running at the write, both `withheld`, `failed`, and the sentence
  says the snapshots cannot say who wrote. RED proof: with the comparison at each end removed, the writer's advice
  comes back;
- two rows on one runtime at once: neither overwrites the other's files;
- follow-up and close as listed in E1.S4;
- the cap: with a cap of 1, the second call is refused and the counter file says 1;
- one consultant configured: today's tests unchanged and green, which is the proof of the byte-identical reply;
- `--consultants`, `--check-consultant --consultant`, `--features`.

Unit, extension: the reader; the pick writes; the wire (one, several with the feature, several without); the health
state by key; the agreement test; help coverage.

Page, extension: run, not read (`.agents/PROJECT.md`): two pickers and two health blocks are drawn; choosing in "Also
ask" posts the caller and the position; Remove posts; the second Check carries its own key. For each assertion, say
what it would see if the behaviour were deleted.

Seam: a real binary reads `also`; the last released binary asks the first (E1.S1.T5).

## 9. Risks

- **A consultant CLI that writes a cache into the checkout** would withhold everyone still running. Today such a CLI
  already fails every consultation of its own, so none of the admitted runtimes does; the two-on-one-runtime scenario
  is the check.
- **The older halves.** The whole of D1 and D3 rests on both older halves skipping `also`. It is measured (E1.S1.T5)
  before the extension writes it.
- **Three projections at once.** The projection may fail on a locked database by design and `Reproject` catches up; a
  test settles three at once and reads three rows.
- **The survey gets slower.** Up to 12 rows instead of 4. Its wall time is measured before and after with three
  consultants for one caller, and written into `module_server.md`.
- **The move in E1.S2** touches the file with the most review history. It is its own pull request with no test edited.

## 10. Questions for the owner — all draft answers approved 2026-12-10

1. How many consultants per caller at most? Draft: **3**.
2. Does one call with two consultants count as 1 or 2 against Calls per session? Draft: **1**.
3. Does a follow-up go to everyone or to named ones? Draft: **everyone still open on the consultation's id; one
   alone by its own id**.
4. One outcome for everyone, or per consultant? Draft: **both, by which id is closed**.
5. The tree changed while several were running: withhold only the writer? Draft: **not possible; withhold everyone
   still running then, keep those that had ended, and do not stop the others early in this plan**.
6. Should one consultant's reply also get `status` and `consultants`? Draft: **no, it stays byte-identical**.
7. Is `also` inside the entry acceptable instead of an array? Draft: **yes; it is the one shape both older halves
   read as the first consultant**.
8. Should the log fold the consultants of one call into one row? Draft: **not in this plan**.
9. Is a consultant that failed on the first turn asked again on a follow-up? Draft: **no**.
10. Does the shipped default change? Draft: **no**.
11. The shared rule in `dew_flow_conventions`: a sentence for several consultants, v5? Draft: **yes, as a follow-up
    after the server ships**.

## 11. Definition of Done

- [ ] With codex-2 and antigravity-2 chosen for Claude Code, one `cons` call returns two fences and
      `status: "complete"`; the live check is recorded in `POST_DEPLOY.md`.
- [ ] A settings file with one consultant is read, shown, sent and answered exactly as before; today's tests are
      unchanged and green.
- [ ] One timed-out consultant gives `partial` and keeps the other's advice.
- [ ] A consultant whose process changes the tree has its advice withheld and the paths named; nothing is deleted.
- [ ] A follow-up and a close work on the consultation's id and on one consultant's own id.
- [ ] One call takes one from the cap, whatever the number of consultants.
- [ ] The Cons tab shows a picker, Confinement and Check per chosen consultant; its tests run the page.
- [ ] An older server with the new extension asks the first consultant, and the page says so.
- [ ] `ConsultationService.cs` is smaller than it was; no new file is past 400 lines.
- [ ] The tool descriptions, the module documents, `README.md` and the help in five languages say what runs.
- [ ] `node .agents/conventions/tools/plan-lifecycle.mjs` is clean; the plan is promoted in the last task.

## Changes

- 2026-12-10, the coai plan gate (codex-4, antigravity; proceed): four findings accepted and written in — the
  health files move with a promoted first consultant (D14), membership is durable before any launch (D7), an older
  extension's lost `also` is noticed and offered back (D14), and the transient-write limit of D11 is named and pinned
  by a test (it is today's limit, not a new one). One declined: retention of consultation rows (pre-existing; a
  follow-up, noted in section 4).
- 2026-12-10, the coai code gate of E1.S1 to E1.S6: the group gets an index file (`groups/<group id>.json`) in place of "no group file" so a follow-up never scans the history; the consultants of a caller are a list in the settings model (`ConsultantChoice` loses `Also`; the wire is unchanged); a resumed member is matched on name and vendor, and one whose entry is gone is refused; a failed setup returns the take and settles written records; the fan-out reads an injected clock.
- 2026-12-11, E2 (the extension half, found while building E2.S4): E2.S1 T4 names the `PATH_SETTINGS` entry `coai.consultants.*.also[].executablePath`, which the code already carries (`pathSettings.ts`) and the plan text did not say. Text behind the code only; no definition-of-done or done-when word is changed.

## Epics

Cornerstones: E1.S3 (the fan-out and the withhold rule of D11) and the wire's behaviour on older halves (D1, D3).

### E1 — the server asks several (MVP)

- Goal: `cons` asks every consultant configured for the caller, in parallel, and answers with one status.
- Scope: `src_mcp/src/Server/Consultation/*`, `src_mcp/core/Consultation/*`, `src_mcp/src/Server/SettingsJsonContext.cs`,
  `ServerJsonContext.cs`, `FeaturesMode.cs`, `Tools.cs`, `Program.cs` (the instructions text only), `Prompts.cs`,
  the server's tests and documents.
- Depends on: nothing.
- Done when: the server scenarios of section 8 are green, a hand-written `also` in `COAI_CONSULTANTS` gives two
  fences from a real binary, and the last released binary's reading of `also` is recorded.
- Stories: E1.S1 to E1.S6, in section 6.

### E2 — the person chooses several

- Goal: the Cons tab lets a person choose up to three consultants per caller and shows each one's health.
- Scope: `src_vs_code/src/consultSettings.ts`, a new list reader module, `consultantPicks.ts`, `consultantsWire.ts`,
  the `consultantHealth*.ts` files, `consultantCheckRun.ts`, `help*.ts`, `package.json`, the sites named in E2.S1.T3,
  the extension's tests and documents.
- Depends on: E1.S1 (the shape and the feature) for S1 to S3; E1.S5 for S4.
- Done when: the page tests of section 8 are green and the first line of the Definition of Done holds on the owner's
  machine.
- Stories: E2.S1 to E2.S5, in section 6.
