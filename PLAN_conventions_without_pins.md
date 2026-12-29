# Plan: conventions without pins, and a short coai snippet

Date: 2026-12-29. Status: PLAN ONLY — nothing edited, no PR. Repos read at: coai `origin/main` d0411f569,
conventions `origin/main` d23ec19. Consultations (codex-2, all closed `solved`): 3180ae88 (source and refresh),
c73ba73e (delivery channel), c661dac4 (what to delete), 8094dc02 (snippet inline vs on demand).

Owner's asks: «пины на конвеншинс вобще убрать … как коаи будет давать команду, что прочитай конвеншинс и следуй
правилам, которые применимы на этом проекте … я не хочу пины» and «клод снипет тоже нужно переделать … и уменьшить его».

## 1. Inventory: what still couples to conventions

### 1a. coai product code (the only place with live behaviour)

| File:line (origin/main) | What it does | Action |
|---|---|---|
| `src_mcp/runners/Context/RuleFiles.cs:86` `NeutralMount = ".agents/conventions"` | Treats that path as the shared rules mount | Delete |
| `RuleFiles.cs:90-91` `NeutralRuleFolders` (common/csharp/rust/typescript) | Reads only those folders of the mount (the new conventions has `testing/`, so it would read nothing anyway) | Delete |
| `RuleFiles.cs:297-304` neutral branches in `IsRulesMount` / `MissingRuleMount` | Reports a missing `.agents/conventions` submodule to reviewers | Delete the neutral branches; keep the generic ones for submodules under `.claude/rules` etc. |
| `RuleFiles.cs:135-147` housekeeping lists, `:223` local-first `Candidates`, `MissingMounts` | Generic handling of any submodule inside a rule folder | Keep (generic; a user's repo may have one) |
| `src_mcp/runners/Context/RuleOrder.cs:107-134` `TierRules` | Ranks old conventions files (`csharp/doctrine.md`, `common/testing.md` …) first under the budget | Delete the tier list and ranking |
| `RuleOrder.ForBranch` (callers `PanelService.cs:679,825,1006,1333`, `FeatureStage.cs:228`) | Branch-hash order of mounted rules over budget | Keep (also orders a user's own mounted rules) |
| `src_mcp/runners/Worktrees/SubmodulePopulator.cs` | Fills any submodule of a review worktree from the parent checkout | Keep (generic; used by `WorktreeManager.cs:82`, `ReviewWorktrees.cs:74`); reword the comment |
| `src_vs_code/src/claudeSnippet.ts:94-95` `SNIPPET_LOCATIONS` entries `.agents/conventions/common/coai-review-gate.md`, `.claude/rules/shared/common/coai-review-gate.md` | Looks for the gate snippet inside a conventions mount | Delete |
| `claudeSnippet.ts:365-378, 403-411` `MOUNTED_RULE_FOLDERS`, `MOUNTED_SIBLINGS`, `withMountedSiblings` | Reads the six halves as sibling files of a mount | Delete |
| `src_vs_code/src/snippetInWorkspace.ts:12-15`, `projectIdentity.ts:27` | Comments naming `dew_flow_conventions` | Reword |
| `src_mcp/src/Server/PanelService.cs:677`, `RELEASE_NOTES_2.0.md:36` | Say "a repository that mounts the shared conventions has them read" | Reword |
| `POST_DEPLOY.md` "Run locally" lines (25…409) | Point to `.agents/conventions/tools/post-deploy-check.mjs`, which no longer exists | Change to `scripts/post-deploy-check.mjs` (the tool is in coai) |
| Tests: `RuleFilesTests.cs:43-75`, `RuleOrderTests.cs:44-69`, `ASubmoduleMountInTheUnitsTests.cs:33`, `CoderSubmoduleWorld.cs:14`, `ATwoTasksInParallelAreMeasuredTests.cs:126` (`git submodule update --init .agents/conventions`), `CatFileTests.cs:26`, `ASubmoduleInTheRangeIsNamedNotDeletedTests.cs:17` | Build a fake `.agents/conventions` mount | Retarget to a generic mount path; delete the tier assertion; delete the hard-coded submodule line |

There is **no** version, sha or pin check left in coai: no `conventions-version`, no lock file, no `.gitmodules`.
`shared/gate-rules/*.md` does not mention conventions; it is coai's own snippet source (rewritten in section 5).

### 1b. Other repositories (origin/main of 14 repos fetched; GitHub code search; ~/.claude, ~/.codex)

No functional coupling is left: no `.gitmodules`, workflow, Dependabot, `.claude/settings.json`, `AGENTS.md`
or `CLAUDE.md` refers to conventions. What remains is text only:
- Comments: `.claude/hooks/build-flags.mjs:7` (r9700, mcp, sidecar_rust, vscode_kit, wsl_care) names
  `load-instructions.mjs`; `.github/scripts/branch-protection.mjs:32,153` (mcp, rag_qln, sidecar_rust);
  `wsl_care ExecutableResolver.cs:39`; `vscode_kit .github/scripts/lib/resolved.mjs:8`; `mods tools/promote-release.mjs:12`.
- Old plans in `todo/` that run `node .agents/conventions/tools/...` (r9700 `todo/PLAN_comfyui_r9700_E1.md`, `_E2.md`;
  wsl_care `todo/PLAN_disk_hygiene_windows*.md`; vscode_kit `todo/PLAN_local_cpu_budget.md`; mcp `todo/PLAN_F42_…`).
  They break the new rule (tasks are issues) and will fail if run; handle as separate issues, not in this plan.
- History: benchmark (235 files: research, spikes, fixtures), mods README:245, jinx_studio raw logs. Leave as is.
- User level: `~/.claude/settings.json` auto-mode notes mention the conventions repo (permission text, not a pin).
  Neither `~/.codex/AGENTS.md` nor coai's SessionStart hook is installed on this WSL machine today.

## 2. Chosen design

**One sentence, delivered by coai at user level, pointing at a local copy coai keeps fresh. No per-repo file, no pin.**

1. **Setting** `COAI_CONVENTIONS_SOURCE` in coai's layered settings (env over `<data dir>/settings.json`, the
   same reader as the roles keys, `RolesMode.Layered`). Value: a git URL (default
   `https://github.com/oleksandrdubyna88/dew_flow_conventions`), an absolute folder path (read as is, never
   fetched), or `off`. (An empty env value falls through to the file, so `off` is the off switch.)
   **Source safety (round 1):** a URL with userinfo (`user:token@`) is refused with a message (private repos use
   the machine's git credential helper, never a token in the value); the value never reaches argv as an option —
   `git clone --depth 1 --branch main -- <url> <dir>`; the clone runs with `GIT_TERMINAL_PROMPT=0` and
   `GCM_INTERACTIVE=never`, so a private or mistyped URL fails at once instead of prompting. `--branch main` is
   explicit: a source without a `main` branch is a refresh failure that says so.
   (Round 2) Accepted URL forms are `https://host/path`, `ssh://…` and `git@host:path` with no userinfo, no query
   string and no fragment; anything else is refused before any git process starts or anything is written, and the
   refusal message does not echo the value.
2. **Copy.** coai keeps `<data dir>/conventions/CONVENTIONS.md`: every tracked `*.md` of the source except its root
   `AGENTS.md`, `CLAUDE.md`, `GEMINI.md` and anything under `tools/` or `.github/`, verbatim, each under a heading with
   its path, after a header line: source, commit, fetched-at time. Today that is RULES.md + testing/ ≈ 20 KB.
   Refresh: by the MCP server at start (in the background, never blocking) and before a review round when the last
   attempt is older than 1 h. Under a non-blocking file lock: record the attempt time, `git clone --depth 1` into a
   scratch folder (30 s limit), build the bundle into a temp file beside the real one, replace it atomically, delete
   the scratch. A failure keeps the old file and says its age. Windows and WSL keep separate copies (separate data
   dirs), each giving a path its own agents can read. Always the latest main; the commit id is shown, never checked.
   **Bound to its source (round 1):** the header and a side file `conventions/state.json` record the source the copy
   came from. A copy is served only when that source equals the current setting; when the setting changes, the 1 h
   throttle is bypassed and a refresh runs at once; until it succeeds, agents and reviewers get "the selected
   source has no usable copy yet" — never the old source's rules under the new name. `off` deletes the copy.
   (Round 2) A setting change deletes the old `CONVENTIONS.md` at once, under the refresh lock, so a static
   instruction that only checks for the file never reads the old source. A refresh re-reads the setting under the
   lock just before it publishes and discards its result if the setting changed meanwhile (including `off`), so an
   in-flight clone can never bring back an obsolete copy.
   **Local folder source (round 1):** no git needed. The bundle is built straight from the folder's `*.md` files
   (same exclusions), rebuilt whenever a file's mtime or the file list changes (checked on each read, no 1 h
   throttle); the header says `local folder, <path>, read <time>` instead of a commit.
   **First review on a fresh install (round 1):** a review round that finds no usable copy runs one refresh in the
   round (same 30 s limit). If that fails, the round's rules section says "shared conventions not available:
   <reason>", the Conventions role still runs on the repository's own rules when it has any, and the verdict
   report names the missing conventions; nothing is skipped silently.
3. **Agents.** One sentence added to `RolesAnswer.HookText` (Claude Code SessionStart hook) and `RolesAnswer.Json`
   (the `roles` tool: Codex is told by its `coai:roles` block to call it; any MCP client can). The Codex block
   (`CodexInstructions.Line`) gets the same sentence so Codex does not depend on calling `roles`.
   The hook never fetches; with no copy yet it gives the URL instead.
   **Static files get a static sentence (round 1):** the Codex block (and GEMINI.md, if agy reads it) is written
   once at install, so it carries no commit, time or "no copy yet" text: "Shared conventions: if
   `<data dir>/conventions/CONVENTIONS.md` exists, read it before you change files and apply the rules that fit
   this project (this project's own instruction files win)." (Round 2: no "otherwise call roles" branch, so an
   absent file — `off`, or no copy yet — is a no-op.) With `off` the file does not exist, so the sentence does nothing.
4. **Reviewers.** `RuleFiles.Collect` gets the shared conventions as a second, separately budgeted part (cap 60 KB),
   **per source file** (round 2): the copy keeps each rule file's section, so only files past the cap are named as
   omitted, never the whole set; `RuleBundle.HasRules` counts only shared content actually included. It counts it, so the Conventions role is not dropped for a repository with
   no rules of its own (`RosterBuilder.cs:582` drops it today when `!hasRules`). `RulesText.Section` renders two
   labelled blocks: "this repository's rules" and "shared conventions from <source> (commit, fetched <time>) —
   apply only where they fit this project; a shared rule that does not fit is not a finding". The criteria-only
   boundary sentence covers both. `src_mcp/src/prompts/conventions.md` and the Conventions purpose in
   `shared/builtin-roles.json` get the same words.
5. **What the user sees.** The agent names the conventions it applied or skipped in its report (snippet, section 5).
   Each review round's rules section and log line name the source, commit and fetch time. `coai-mcp --roles`
   prints the same sentence.

Proposed sentence (hook, `roles`, Codex block):

> Shared conventions: before you change files in a repository, read `<abs path>/CONVENTIONS.md` (from `<source>`,
> commit `<id>`, fetched `<time>`). Apply each rule that fits this project and skip the ones that do not; this
> project's own instruction files win where they disagree. When you start a subagent for such work, give it this
> path. In a report that goes with a coai gate round, name the conventions you applied and the ones you skipped.

With no copy yet: "Shared conventions are at `<url>` (RULES.md and testing/); no local copy yet — read them there if
you can, otherwise say they were not read." With `off`: nothing.

**Coverage, stated honestly:** Claude Code at session start; Codex through its block; other MCP clients when they
call `roles`. agy gets nothing automatically: its global instruction file is unmeasured
(`shared/install-clients.json` "agy … status unmeasured", the installer writes nothing for agy). Claude subagents
probably do not see SessionStart context; the sentence tells the main agent to pass the path on, and step M2 measures it.

**For repositories used without coai** (cloud sessions, other people): an optional line they may put in their own
AGENTS.md — "Read and follow the rules in https://github.com/oleksandrdubyna88/dew_flow_conventions (RULES.md,
testing/) that fit this project; this file wins where they disagree." Put it in the conventions README.

**Migration of a repository that still has a mount:** coai stops reading `.agents/conventions`; the sentence reaches
its agents anyway. Release note tells the user how to remove the mount safely: first check it for local work
(`git -C .agents/conventions status` and unpushed commits) and keep anything they want, then `git submodule deinit
.agents/conventions && git rm .agents/conventions` (no `-f`; it refuses when local changes remain), and drop the
old ENTRY.md lines from AGENTS.md. A repository whose gate snippet lived only in
the mount now shows the snippet as absent and is told to paste the new one. All family repos are already decoupled.

## 3. Rejected options

- **Agent fetches the GitHub URL itself every session.** Claude Code's WebFetch passes pages through a small model,
  so rule text can come back paraphrased; curl or gh needs a Bash permission; offline gives nothing; reviewers
  would still need their own copy.
- **A new half in the per-repo CLAUDE.md paste** (owner's first idea). A pasted copy goes stale and must be pasted
  into each repo; `claudeSnippet.ts:459` counts every missing half as "behind", so adding one would turn every
  current paste "older" at once. The paste instead says one line: "read the conventions coai names" (section 5).
- **Submodule, pinned sha, release branch, autobump, CI guard.** Exactly what the owner removed.
- **Inlining the whole conventions text into the hook.** About 5 k tokens in every session, including sessions with
  no repository; a path costs one line.
- **Deleting `RuleOrder` and `SubmodulePopulator` entirely.** Both also serve a user's own submodules; only the
  conventions-specific tier list goes.

## 4. Changes per repository and file

**coai** (two PRs, **released together**: PR A merges only right before PR B, and no release is cut between them,
so a user never runs a build that has lost the mount without the replacement — round 1).

PR A — remove the mount (no behaviour change for family repos, which no longer have one):
`RuleFiles.cs` (neutral mount and branches), `RuleOrder.cs` (tier list and ranking), `claudeSnippet.ts` (mounted
locations and sibling reading), comments in `snippetInWorkspace.ts`, `projectIdentity.ts`, `SubmodulePopulator.cs`,
`PanelService.cs:677`; `POST_DEPLOY.md` paths; the tests in 1a retargeted or trimmed.

PR B — deliver the conventions and the new snippet:
- New `src_mcp/src/Conventions/ConventionsCopy.cs` (setting, refresh, lock, bundle, status) and a start-up call
  in the server.
- Settings page (owner's answer): a "Conventions git URL" field, default the public dew_flow_conventions URL,
  accepting a URL, a local folder or `off`; written to the server settings file as `COAI_CONVENTIONS_SOURCE`
  (`settingsShape.ts` envBlock + `consultantView`-style settings tab + `package.json` setting `coai.conventionsSource`).
- agy (owner's answer): one measured agy turn decides whether it reads `~/.gemini/GEMINI.md`; if it does, the
  installer writes the same sentence there (`shared/install-clients.json` row from "unmeasured" to measured).
- `src_mcp/src/Roles/RolesAnswer.cs` (sentence in `HookText` and `Json`), `RolesKeys` (new key),
  `src_mcp/src/Install/CodexInstructions.cs` (`Line`).
- `src_mcp/runners/Context/RuleFiles.cs` / `RuleBundle` (shared part, `HasRules`), `src_mcp/src/Server/Rounds/RulesText.cs`,
  `src_mcp/src/prompts/conventions.md`, `shared/builtin-roles.json` (+ regenerated `builtinRoles.generated.ts`).
- Snippet (section 5): `shared/gate-rules/` reduced to one file, `src_vs_code/scripts/prepare-gate.mjs` to one
  source, `src_vs_code/src/generated/` to one module, `claudeSnippet.ts` to one half, `package.json` command title.
- Help text `helpContent.ts`, `helpDe.ts`, `helpEs.ts`, `helpRu.ts` (snippet and conventions paragraphs);
  `RELEASE_NOTES` / changelogs.

**dew_flow_conventions:** README gets the optional "without coai" line. Nothing else.

**Other repos:** none for this plan. The stale `todo/` plans and comments in 1b go to issues per repo if wanted.

## 5. The coai CLAUDE.md snippet: rewrite and shrink

### Today (measured from `origin/main:shared/gate-rules/`)

The clipboard text is six "halves" joined; 639 lines, 8 002 words, 47 KB (≈ 12 k tokens):

| Half | Lines / words | What it is for | Problems |
|---|---|---|---|
| `coai-review-gate.md` (v6) | 148 / 1 832 | Plan → code loop, verdicts, `call_human`/`ask_human` holds, commands | Most text is about `ask_human`/holds, removed in v2; repeats the server instructions |
| `coai-document-gate.md` (v4) | 93 / 1 153 | When to use `review_document`, not a plan | Opens with a "frozen file, baseline 5d6984eb" note from the old conventions |
| `coai-feature-gate.md` (v5) | 105 / 1 387 | `review_feature` once, for 3+ epics | Argument lists that the tool description already has |
| `coai-caller-model.md` (v2) | 60 / 559 | Pass `callerModel` on `open` | Same frozen-file note; long rationale |
| `coai-consultant.md` (v4) | 122 / 1 695 | When to call a consultant | Names `mcp__coai__consult` (now `cons`) |
| `coai-question-consultant.md` (v2) | 111 / 1 376 | Ask consultants before the person | Names `ask_consultants` / `ask_human` (now `consask`; `ask_human` removed) |

Nothing about `review_tests`, Critical-only tests, conventions or issues. Every coai MCP client already gets the
protocol from the server's `instructions` (`Program.cs:2654`, ~25 lines; Claude Code shows them in the system
prompt) and the argument details from the tool descriptions (`Tools.cs`, e.g. `review_tests` at :191).

### Keep / merge / delete

- **Keep inline** (decisions made before any tool description is read; consultant 8094dc02, verified):
  read the conventions coai names; work without asking, `cons` triggers, `consask` before the person and the three
  things that always go to the person; the gate order — plan (also when the plan is a Markdown file) → code → tests
  → PR, `review_document` only when the document is the deliverable, `review_feature` once for 3+ epics;
  resolve every round, reject wrong findings in round one; follow `commands`; what to report.
- **Merge** the six halves into one block with ONE marker.
- **Delete** (left to server instructions, tool descriptions or the conventions): `call_human`/`ask_human` hold
  procedure, `again: true`, argument lists, `callerModel` rationale, consultation bookkeeping, frozen-file notes,
  history paragraphs; issues rule and test policy (they come from the conventions).

### New snippet (full text) — 31 lines, 323 words, 2.0 KB (≈ 5 % of today)

```markdown
<!-- coai-snippet v21 -->
## Multi-model review gate (ConnectOtherAIs)

This repository is reviewed by other vendors' models through the `coai` MCP server. Its server
instructions and tool descriptions give the arguments; this block says when and what to report.

**Rules.** At task start, read the shared conventions coai names (session-start note, or the `roles`
tool) and apply the rules that fit this project. This repository's own instruction files win where
they disagree.

**Work on your own.** Do not stop to ask the person.
- Stuck — the same test red after two attempts, two sources disagree, a design fork nothing
  measures, a finding that changes the plan: call `cons`, one question per call; verify the advice,
  report back on the same id, then `cons_close`.
- Before any question to the person, ask `consask`. The person gets only what the consultants did
  not settle, plus always: an action outside this working copy (release, publish, another owner's
  repository), a change to their machine or accounts, a pure preference. Show the answers and your
  recommendation.

**Gates.** In addition to your own review, started at the same time.
1. Before a non-trivial change: `open` (pass `callerModel`, your model id, or none if unsure), then
   `review_plan` with the plan verbatim. A plan for code goes here even when it is a Markdown file.
2. `resolve` every round, the advancing one too. Reject a wrong finding in round one, with a reason.
3. Committed: `review_code` with the plan as scope. Same loop.
4. Tests written: `review_tests`, also when the change adds none. Then the pull request.
5. The document is the whole deliverable: `review_document`. A plan of three or more epics, after
   the last one and before release: `review_feature` once.
6. Follow the `commands` a round returns.

**Report** each verdict with its reviewer count, what was not reviewed, the findings you declined and
why, what the consultants said and what you took, and which conventions you applied or skipped.
(The last item only in reports that go with a gate round.)
```

The heading stays word for word: `SNIPPET_MARKER` matches it literally, so another heading would read as "absent".

### Version machinery

One marker, `coai-snippet v21`; the menu title uses the same number ("Copy the CLAUDE.md snippet (v21)"), so
`SNIPPET_VERSION` and `ARTEFACT_VERSION` become one constant. `KNOWN_HALVES` has one row. The five old half ids
(`coai-document`, `coai-caller`, `coai-consultant`, `coai-feature`, `coai-question`) are listed as retired: a paste
carrying any of them, or `coai-snippet` below 21, is `older` ("replace the whole block"). It must not be `ahead`,
which today's rule gives any unknown id and which would tell the person to keep the old text. An unknown id that is
not retired still reads as `ahead`. The hash guard stays (one hash).

## 6. Tests — Critical only

1. **Offline keeps the rules.** A refresh that fails (unreachable URL) leaves the previous `CONVENTIONS.md` in place
   and the hook sentence still names it with its age. Failure would drop the rules from every session in silence.
2. **Shared-only repository is still reviewed.** A repository with no rule files of its own but a conventions copy
   gets the Conventions role and the labelled shared block in its round. Today's `!hasRules` path would drop the
   whole pass.
3. **An old paste reads as older.** `snippetStatus` on today's exact six-half paste gives `older`; on the v21 text
   `current`; on v21 plus an unknown future marker `ahead`. Wrong here tells every adopter to keep stale text.

4. **A secret-bearing source is refused before git runs** (round 2, security): a URL with userinfo or a query string is refused; no git process starts, and the value appears in no argv, file or log line.

Test 1 also covers round 1's source binding: switch the source, fail the refresh, and the old source's rules are
not served. The settings field rides on the existing settings-to-env mapping test (one more row:
`coai.conventionsSource` → `COAI_CONVENTIONS_SOURCE`), not a new test.

Existing tests: retarget or delete those listed in 1a; delete the six-half snippet guards that lose their subject.
Declined (Additional-grade): the consultant's branch-rotation test for user mounts and a two-process refresh race
test (the lock plus atomic replace is the design; the race is checked once by hand in M3).

Manual checks (not kept as tests): M1 a fresh Claude Code session on Linux and on Windows shows the sentence and
can read the file; M2 a Claude subagent started without the path — does it see the SessionStart context? (decides
whether the "pass the path on" line is needed); M3 kill a refresh mid-clone while a second server reads the bundle.

## 7. Estimate (after plan-gate round 1)

| Work | Hours |
|---|---|
| PR A: remove mount code, comments, POST_DEPLOY paths, retarget tests | 3 |
| `ConventionsCopy` (setting, clone/refresh, lock, bundle, folder source) | 4 |
| Roles sentence (hook, `roles`, Codex block) | 1.5 |
| Reviewer integration (bundle part, HasRules, RulesText, prompt, role purpose) | 3 |
| Snippet rewrite: one gate-rule file, prepare-gate, generated module, status logic, menu title | 3 |
| Help text in 4 languages, release notes | 1.5 |
| Round 1 additions: source safety, source binding, local-folder mode, first-review refresh | 3 |
| Settings field "Conventions git URL" (settings tab, package.json, env mapping row) | 1.5 |
| agy: one measured turn for `~/.gemini/GEMINI.md`, installer row if it reads it | 1 |
| 4 Critical tests | 2.5 |
| M1–M3 manual checks | 1.5 |
| coai gates (plan, code, tests), CI, fixes | 3.5 |
| **Total** | **≈ 29 h** |


## Owner answers (2026-12-29)
- Default source: the owner public dew_flow_conventions for every install, plus a settings field "conventions git URL" (default that repo). Not off by default.
- agy: measure once whether it reads ~/.gemini/GEMINI.md; if yes, the installer writes the sentence there.
- Applied/skipped conventions are named only in gate-round reports.
- Start: waits until the owner has read this plan.
