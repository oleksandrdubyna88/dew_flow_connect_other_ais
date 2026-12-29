# Plan: conventions without pins, and a short coai snippet (v2)

Date: 2026-12-29. Status: PLAN ONLY — nothing edited, no PR. Repos read at: coai `origin/main` ee51c2c78 (v1 of this
plan read d0411f569; the two commits between touch only the conventions prompt text and the extension version),
conventions `origin/main` d23ec19. Consultations (codex-2, all closed `solved`): 3180ae88 (source and refresh),
c73ba73e (delivery channel), c661dac4 (what to delete), 8094dc02 (snippet inline vs on demand), 3b3403d8 (reviewer
bundle once per content revision), 4313915d (no destination setting), 331ae10f (api reviewers have no memory
between rounds).

v1 passed the plan gate in two rounds. v2 passed it in two rounds too (session 92654a3a: round 1 `revise`, 11
findings accepted; round 2 `proceed`, 7 findings accepted and applied after the verdict). v2 applies the owner's later decisions (2026-12-29, section "Owner answers"):
no per-session injection — the per-repository snippet carries one pointer line; reviewers get the conventions once
per content revision, not as a 20 KB block in every round; everything stale leaves the snippet; the snippet reaches
Codex and agy too and updates in place.

Owner's asks: «пины на конвеншинс вобще убрать … как коаи будет давать команду, что прочитай конвеншинс и следуй
правилам, которые применимы на этом проекте … я не хочу пины», «клод снипет тоже нужно переделать … и уменьшить его»,
«он же не должен говорить это постоянно. давай только добавим в сниппет просто запись, что вот тут посмотри и добавь
один раз. а в код гейты тоже нужно как-то один раз добавлять, только при изменении. по сниппету удалить всё, что уже
не актуально — разрешаю», «если сниппет обновился — должно как-то обновляться для GPT и agy».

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

**coai keeps a local copy of the shared conventions, fresh, with no pin. Agents learn of it from ONE pointer line in
the repository's snippet (read once per task). Reviewers get it once per content revision: a pointer to a read-only
file for reviewers that can read files, the text for those that cannot.**

1. **Setting** `COAI_CONVENTIONS_SOURCE` in coai's layered settings (env over `<data dir>/settings.json`, the
   same reader as the roles keys, `RolesMode.Layered`). Value: a git URL (default
   `https://github.com/oleksandrdubyna88/dew_flow_conventions`), an absolute folder path (read as is, never
   fetched), or `off`. (An empty env value falls through to the file, so `off` is the off switch.)
   **Source safety (round 1):** a URL with userinfo (`user:token@`) is refused with a message (private repos use
   the machine's git credential helper, never a token in the value); the value never reaches argv as an option —
   `git clone --depth 1 --branch main -- <url> <dir>`; the clone runs with `GIT_TERMINAL_PROMPT=0` and
   `GCM_INTERACTIVE=never`, so a private or mistyped URL fails at once instead of prompting. `--branch main` is
   explicit: a source without a `main` branch is a refresh failure that says so.
   (Round 2) Accepted URL forms are `https://host/path` with no userinfo, `ssh://[user@]host/path` and
   `user@host:path` whose userinfo is a bare user name (no `:` and no password part, as in `ssh://git@github.com/…`),
   with no query string and no fragment; anything else is refused before any git process starts or anything is
   written, and the refusal message does not echo the value. (v2 round 1: a plain SSH user name is not a secret.)
   No destination setting: the copy always lives in coai's data directory (section 3).
2. **Copy, one file per source and content revision.** coai keeps `<data dir>/conventions/<source key>/CONVENTIONS.md`,
   where `<source key>` is the first 16 hex of the SHA-256 of the normalised source value (v2 round 2: each source has
   its own folder, so no source's copy is ever deleted or overwritten for another — see "Bound to its source"). The
   file holds every tracked `*.md` of the source except its root `AGENTS.md`, `CLAUDE.md`, `GEMINI.md` and anything
   under `tools/` or `.github/`, verbatim, each under a heading with its path, after a header line: source and
   **revision** (the first 12 hex of the SHA-256 of the rule content). Neither the commit nor the fetch time is in the
   file (v2 round 2: a new commit that changes only excluded files would otherwise leave a stale commit in it); they
   live in the side file `state.json` beside it (source, revision, the commit that first produced this revision, the
   latest commit seen, fetched-at, last attempt), and rounds and the tool report the commit from there. Today the
   bundle is RULES.md + testing/ ≈ 20 KB. The source folder holds only these two files and the lock.
   **Rebuilt only when the content changes:** a refresh that produces the same revision touches only `state.json`;
   `CONVENTIONS.md` (bytes and mtime) changes only when the rule content does.
   Refresh: by the MCP server at start (in the background, never blocking) and before a review round when the last
   attempt is older than 1 h. Under a non-blocking file lock: record the attempt time, `git clone --depth 1` into a
   scratch folder (30 s limit), build the bundle into a temp file beside the real one, replace it atomically (only
   when the revision differs), delete the scratch.
   **Shared data directory (v2 round 1).** The `conventions/` folders and their files take their permissions from the
   data directory, explicitly, whatever the process umask: when the data directory is group-writable (the shared
   set-up on AI1/AI2), the folder is created setgid `2775` with the data directory's group and the files (bundle,
   state, lock, temp) `0664`, so every user of the group can refresh, replace and delete; otherwise `0755` / `0644`.
   A user who still cannot open the lock or write (EACCES) does not fail: it serves the existing copy read-only,
   says "refresh not permitted for this user" with the copy's age, and never deletes or replaces it. M5 checks
   both a second user's read and a second user's refresh.
   A failure keeps the old file and says its age. Windows and WSL keep separate copies (separate data dirs), each
   giving a path its own agents can read. Always the latest main; the commit id is shown, never checked.
   **Bound to its source (round 1; v2 round 2 makes it structural).** Every reader — the tool, the flag, a round —
   computes the folder from the CURRENT setting at the moment it reads, so it can only ever reach the current
   source's copy; another source's folder is never served, whatever lock a refresh holds. `off` serves nothing and
   deletes nothing (on a shared data directory one user's `off` or private source must not remove anyone else's
   copy). When the setting changes, the 1 h throttle is bypassed and a refresh of the new source runs at once; until
   it succeeds, agents and reviewers get "the selected source has no usable copy yet". A refresh publishes into the
   folder of the source it started with, so an in-flight clone of an old source never lands in the new source's
   folder. Folders of sources not read for 30 days are deleted by the start-up refresh (each under its own lock).
   (This replaces v1 round 2's "delete the old copy at once under the lock", which a refresh already holding the
   lock could delay — v2 round 2.)
   **Local folder source (round 1):** no git needed. The bundle is built straight from the folder's `*.md` files
   (same exclusions, plus every dot-directory such as `.git` and every `node_modules/` — v2 round 1; when the folder
   is a git working tree, its tracked `*.md` files are listed with `git ls-files` instead, as in URL mode), re-checked
   on each read (file list and mtimes, no 1 h throttle) and republished only when the revision changes; `state.json`
   says `local folder` instead of a commit.
   **First review on a fresh install (round 1):** a review round that finds no usable copy runs one refresh in the
   round (same 30 s limit). If that fails, the round's rules section says "shared conventions not available:
   <reason>", the Conventions role still runs on the repository's own rules when it has any, and the verdict
   report names the missing conventions; nothing is skipped silently.
3. **Where the copy is: one tiny read-only MCP tool and one CLI flag.** MCP tool `conventions` (no arguments)
   returns `{path, source, commit, revision, fetchedAt, ageNote}`, or `{off}` / `{none, reason}`; it never fetches.
   `coai-mcp --conventions-path` prints the same path (exit 1 and a reason on stderr when there is none) for people
   and scripts. The tool, not the flag, is what the snippet names: `coai-mcp` is not on the agents' PATH (it is
   installed in VS Code's global storage and started by absolute path), while every coai client already has the
   MCP server. Both work offline: they only read the local copy.
4. **Agents: nothing per session.** No sentence in the SessionStart hook, the `roles` answer, the Codex
   instruction block or any GEMINI.md; agy's global instruction file stays unmeasured and untouched. The
   repository's snippet (section 5) carries one line: once per task, call coai's `conventions` tool, read the file
   it names, apply what fits; this repository's own files win; without coai, read the source URL. The URL is the
   coai setting's value, filled in when the person copies the snippet; when the setting is a local folder or `off`,
   the copied line has no URL (a machine path never enters a repository).
   **Only a shareable URL is committed (v2 round 1).** The default public URL is filled in without a question. Any
   other URL is filled in only after the copy command asks once "Put <url> into the snippet? It will be committed
   to the repository and read by everyone who works in it" and the person says yes; otherwise the line has no URL
   and says the conventions need coai.
5. **Reviewers: once per content revision.**
   - **Reviewers that can read files on this machine** (the CLI runtimes launched locally: claude, codex, custom
     codex endpoints, agy). The round's rules section carries ONE line instead of the text: "Shared conventions
     (revision X, from <source>): read `<path>` and apply the conventions that fit this review; a shared rule that
     does not fit is not a finding." Each fresh launch gets this line (a fresh reviewer has no memory, so the
     pointer is repeated; the 20 KB is not).
     **One frozen snapshot per round (v2 round 1).** The round copies the revision it records, once, to
     `<round scratch>/conventions/CONVENTIONS.md` (read-only, `0444`, a folder holding nothing else) and `<path>`
     points there, so a refresh during the round cannot change what its reviewers read; the snapshot goes with the
     round's scratch, like today's sanitised snapshot. The data-directory file is still rewritten only when the
     content changes. The path must be readable from the reviewer's real workspace, including a plan reviewer
     standing in an empty scratch directory and a repair in its empty repair folder: runtimes with a root list get
     the snapshot folder as one more read-only root (claude `--add-dir`, agy `--add-dir`, alongside today's worktree
     root; codex's read-only sandbox reads it already). M4 proves the pointer through the real launcher.
   - **Reviewers that cannot read this machine's files** (api rows through `--ask-api`, local-engine rows, remote
     rows on a Team server). Every round's launch is a fresh request carrying only that prompt — the conversation
     key only routes a vendor's cache between turns of one review (`AskApiMode.cs:161,203`, cons 331ae10f) — so
     "unchanged since round N" would leave them with no conventions. They get the text inline in every launch and
     repair, in the byte-stable part of the prompt before the plan or diff, so a vendor's prompt cache can serve the
     repeat; the inline text is taken from the same round snapshot. Inline text has its own cap (60 KB) **per source
     file** (round 2): only files past the cap are named as omitted, never the whole set.
     **Fitting the row's whole-prompt cap (v2 round 1).** Its bytes count toward the row's `maxPromptKib`. When the
     composed prompt is over it, shared files are dropped one at a time from the END of the bundle's order (the
     source's path order) until it fits; the plan or diff and the repository's own rules are never cut for them.
     Each dropped file is named in that reviewer's prompt and in the round's reply ("api row X reviewed without
     shared files: …"). If the prompt is still over with no shared file left, today's over-cap refusal for the row
     (`WhyOverTheCap`) applies unchanged.
   - **Change is said once.** The round record and log line carry the revision; when it differs from the session's
     previous round, the round's reply says "shared conventions changed since round N: revision A → B".
   - **Labels and boundary.** `RulesText.Section` renders two labelled parts: "this repository's rules" and "shared
     conventions from <source> (revision X) — apply only where they fit this project; a shared rule that does not
     fit is not a finding". The criteria-only boundary sentence covers both, including the pointed-to file.
     `src_mcp/src/prompts/conventions.md` and the Conventions purpose in `shared/builtin-roles.json` get the same
     words.
   - **HasRules.** `RuleBundle.HasRules` is true when a usable shared copy is delivered, by pointer or inline, so
     the Conventions role is not dropped for a repository with no rules of its own (`RosterBuilder.cs:582` drops it
     today when `!hasRules`). With no usable copy and no repository rules the role is dropped as today, and the
     round says why.
6. **What the user sees.** In reports that go with a gate round the agent names the conventions it applied or
   skipped (snippet). Each round's rules section and log line name the source, commit and revision.

**Coverage, stated honestly:** Codex reads the repository's `AGENTS.md` natively; Claude Code reads `CLAUDE.md`,
which imports it with `@AGENTS.md`; any agent that reads the snippet and has coai connected can call the tool.
agy: whether it reads a repository's `AGENTS.md` or `GEMINI.md` is unmeasured today (its binary names both as
strings; coai's installer writes nothing for agy and configures no `contextFileName`). The owner dropped the
measurement of agy's GLOBAL file (it served the per-session sentence, now gone), but the newer ask — the snippet
must reach agy — needs the REPOSITORY file answered, so implementation runs one agy turn (M6, v2 round 1) before the
copy text is final: the result decides whether `AGENTS.md` alone reaches agy or the copy command also tells the
person to add a `GEMINI.md` that carries the same block (the status check already reads `GEMINI.md`, so the update
action covers it). Until M6 has run, the release note says agy coverage is unmeasured. Subagents see the pointer when they read the
repository's instruction files; the plan does not inject anything into them.

**For repositories used without coai** (cloud sessions, other people): an optional line they may put in their own
AGENTS.md — "Read and follow the rules in https://github.com/oleksandrdubyna88/dew_flow_conventions (RULES.md,
testing/) that fit this project; this file wins where they disagree." Put it in the conventions README.

**Migration of a repository that still has a mount:** coai stops reading `.agents/conventions`; its agents see the
conventions once the new snippet is in its `AGENTS.md`. Release note tells the user how to remove the mount safely:
first check it for local work (`git -C .agents/conventions status` and unpushed commits) and keep anything they want,
then `git submodule deinit .agents/conventions && git rm .agents/conventions` (no `-f`; it refuses when local changes
remain), and drop the old ENTRY.md lines from AGENTS.md. A repository whose gate snippet lived only in the mount now
shows the snippet as absent and is told to paste the new one. All family repos are already decoupled.

## 3. Rejected options

- **Per-session injection** (v1's design: a sentence in the SessionStart hook, the `roles` answer, the Codex block,
  GEMINI.md). Rejected by the owner 2026-12-29: the agent must not be told this in every session; one line in the
  repository's snippet, read once per task, replaces it. The agy measurement it needed goes with it.
- **The whole bundle inline in every round for every reviewer.** Rejected by the owner ("once, only on change"):
  file-capable reviewers get a one-line pointer; the text goes only to rows that cannot read files.
- **"Unchanged since round N" instead of the text for api / local-engine / Team rows.** Each round is a fresh,
  stateless request for them (cons 331ae10f, verified in `AskApiMode.cs`), so they would review without the rules.
- **`coai-mcp --conventions-path` as the agents' way in.** `coai-mcp` is not on their PATH (installed in VS Code's
  global storage, started by absolute path), so the snippet names the MCP tool; the flag stays for people, scripts
  and M5.
- **A setting for where the copy is downloaded** (cons 4313915d). The copy is a cache coai owns and replaces
  atomically; a person-chosen folder invites hand edits that the next refresh overwrites, and adds path, permission
  and Windows/WSL cases. A person who wants to edit or diff the rules points the SOURCE setting at their own
  checkout (local folder mode). Shared servers (one `/home/coai` data dir for several Linux users) are covered by
  explicit file modes and M5.
- **Agent fetches the GitHub URL itself every task.** Claude Code's WebFetch passes pages through a small model,
  so rule text can come back paraphrased; curl or gh needs a Bash permission; offline gives nothing. The URL stays
  only as the fallback when coai is not connected.
- **Pasting the conventions text into each repository** (owner's first idea). A pasted copy goes stale and must be
  re-pasted everywhere; the snippet carries a pointer, not the rules.
- **Submodule, pinned sha, release branch, autobump, CI guard.** Exactly what the owner removed.
- **Deleting `RuleOrder` and `SubmodulePopulator` entirely.** Both also serve a user's own submodules; only the
  conventions-specific tier list goes.

## 4. Changes per repository and file

**coai** (two PRs, **released together**: PR A merges only right before PR B, and no release is cut between them,
so a user never runs a build that has lost the mount without the replacement — round 1).

PR A — remove the mount (no behaviour change for family repos, which no longer have one):
`RuleFiles.cs` (neutral mount and branches), `RuleOrder.cs` (tier list and ranking), `claudeSnippet.ts` (mounted
locations and sibling reading; the two `.agents/conventions` / `.claude/rules/shared` entries of
`SNIPPET_LOCATIONS`), comments in `snippetInWorkspace.ts`, `projectIdentity.ts`, `SubmodulePopulator.cs`,
`PanelService.cs:677`; `POST_DEPLOY.md` paths; the tests in 1a retargeted or trimmed.

PR B — deliver the conventions and the new snippet:
- New `src_mcp/src/Conventions/ConventionsCopy.cs` (setting, refresh, lock, revision, bundle, file modes, status)
  and a start-up call in the server.
- `src_mcp/src/Tools.cs` + handler: read-only tool `conventions`; `Program.cs`: `--conventions-path` (and its
  line in `--help`); `.agents/PROJECT.md`: `--conventions-path` added to the sanctioned one-shot CLI modes, keeping
  the rule that a binary that knows a one-shot mode never exits 64 (v2 round 1).
- Settings page (owner's answer): a "Conventions git URL" field, default the public dew_flow_conventions URL,
  accepting a URL, a local folder or `off`; written to the server settings file as `COAI_CONVENTIONS_SOURCE`
  (`settingsShape.ts` envBlock + settings tab + `package.json` setting `coai.conventionsSource`).
- Reviewers: `src_mcp/runners/Context/RuleFiles.cs` / `RuleBundle` (shared part, `HasRules`),
  `src_mcp/src/Server/Rounds/RulesText.cs` (pointer or inline form, labels), prompt composition in
  `RosterBuilder.cs` (form chosen per runtime; inline in the base prompt and in `repairBase`; counted by the
  cap), `ClaudeRuntime.cs` / `AntigravityRuntime.cs` (one more `--add-dir` for the round's snapshot folder), the
  round record and reply (revision, "changed since round N"), `src_mcp/src/prompts/conventions.md`,
  `shared/builtin-roles.json` (+ regenerated `builtinRoles.generated.ts`).
- Snippet (section 5): `shared/gate-rules/` reduced to one file, `src_vs_code/scripts/prepare-gate.mjs` to one
  source, `src_vs_code/src/generated/` to one module, `claudeSnippet.ts` to one half plus the `{{source}}` fill-in
  at copy time, the end marker, the in-place update command and the `@AGENTS.md` note; `package.json` command
  titles.
- Help text `helpContent.ts`, `helpDe.ts`, `helpEs.ts`, `helpRu.ts`, `helpUk.ts` (snippet and conventions
  paragraphs); `RELEASE_NOTES` / changelogs.
- NOT changed (v1 changed them): `RolesAnswer.cs`, `RolesKeys`, `CodexInstructions.cs`,
  `shared/install-clients.json`.

**dew_flow_conventions:** README gets the optional "without coai" line. Nothing else.

**Other repos:** none for this plan. The stale `todo/` plans and comments in 1b go to issues per repo if wanted.
Each repository adopts the new snippet when its owner presses the update action (section 5).

## 5. The coai snippet: rewrite and shrink

### Today (measured from `origin/main:shared/gate-rules/`)

The clipboard text is six "halves" joined; 639 lines, 8 002 words, 47 KB (≈ 12 k tokens):

| Half | Lines / words | What it is for | Problems |
|---|---|---|---|
| `coai-review-gate.md` (v6) | 148 / 1 832 | Plan → code loop, verdicts, `call_human`/`ask_human` holds, commands | Most text is about `ask_human`/holds and round `commands`, both removed in v2 (`RoundsDb.cs:915` writes `commands` as `[]`; `MigrationV2Tables` removed `COAI_COMMANDS`); repeats the server instructions |
| `coai-document-gate.md` (v4) | 93 / 1 153 | When to use `review_document`, not a plan | Opens with a "frozen file, baseline 5d6984eb" note from the old conventions; the tool description says the same |
| `coai-feature-gate.md` (v5) | 105 / 1 387 | `review_feature` once, for 3+ epics | Argument lists that the tool description already has |
| `coai-caller-model.md` (v2) | 60 / 559 | Pass `callerModel` on `open` | Same frozen-file note; `open`'s description already asks for it |
| `coai-consultant.md` (v4) | 122 / 1 695 | When to call a consultant | Names `mcp__coai__consult` (now `cons`); its triggers are in `cons`'s description |
| `coai-question-consultant.md` (v2) | 111 / 1 376 | Ask consultants before the person | Names `ask_consultants` / `ask_human` (now `consask`; `ask_human` removed) |

Every coai MCP client already gets the protocol from the server's `instructions` (`Program.cs`, ~25 lines: open,
review_plan, resolve every finding, reject in round one, review_code, review_tests, cons, consask) and the argument
details and when-to-call from the tool descriptions.

### What stays and what goes

- **Stays** (what this repository asks for, which no tool description can say): the conventions pointer; that the
  repository's work passes the gates, in which order, before the pull request; the person's three always-asked
  cases and `consask` before any other question (the owner's policy); what to report.
- **Goes** (stale, or already said by the server, the tool descriptions or the conventions): `call_human` /
  `ask_human` holds, `again: true`, round `commands`, `ask_consultants`, `consult`/`close_consult` names,
  frozen-file notes, `callerModel` rationale, argument lists, the `cons` triggers, "resolve every round / reject in
  round one" (server instructions), "start your own review at the same time" (a method, and the server
  instructions say it), history paragraphs, the issues rule and test policy (they are in the conventions).

### New snippet (full text) — 18 lines, 170 words, 1.1 KB (≈ 2 % of today)

```markdown
<!-- coai-snippet v21 -->
## Multi-model review gate (ConnectOtherAIs)

Work in this repository passes the gates of the `coai` MCP server; its instructions and tool
descriptions say how.

- **Shared conventions.** Once per task, call coai's `conventions` tool and read the file it names
  (coai's local copy of {{source}}; works offline). Without coai, read {{source}}. Apply the rules
  that fit this project; this repository's own instruction files win.
- **Gates.** Plan, then code, then tests, then the pull request. A document that is itself the
  deliverable goes to `review_document`; a plan of three or more epics gets `review_feature` once,
  before release.
- **The person** is asked only what `consask` did not settle, and always about: an action outside
  this working copy (release, publish, another owner's repository), a change to their machine or
  accounts, a pure preference.
- **Report** each verdict with its reviewer count, what was not reviewed, the findings you declined
  and why, and — with a gate round — the conventions you applied or skipped.
<!-- /coai-snippet -->
```

`{{source}}` is the setting's URL, filled in when the person copies the snippet. When the setting is a local folder
or `off`, the copy reads "(coai's local copy; works offline)" and drops the "Without coai" sentence. The version hash
is taken over the template, so the fill-in never makes a paste look changed. The heading stays word for word:
`SNIPPET_MARKER` matches it literally. The closing `<!-- /coai-snippet -->` is new and is what makes the in-place
update possible.

### Where it lives, and how it reaches Codex and agy

- **Home: the repository's `AGENTS.md`.** Codex reads it natively; `CLAUDE.md` imports it with the line
  `@AGENTS.md`. The copy command says so: "paste into AGENTS.md; CLAUDE.md needs `@AGENTS.md`". The status check
  already reads `CLAUDE.md`, `AGENTS.md`, `GEMINI.md` and the other locations. **v2 round 2:** it no longer stops
  at the first file with the marker: it judges EVERY location that holds a block and reports the worst status
  (`older` over `ahead` over `current`), naming each file that is behind — so a second copy (for example a
  `GEMINI.md` for agy) can never sit stale behind a current `AGENTS.md`. When the block is in `AGENTS.md` and `CLAUDE.md` neither imports
  it nor holds a block, the status adds one sentence: "Claude Code reads CLAUDE.md — add `@AGENTS.md` to it."
- **agy:** M6 (section 6) measures, during implementation, whether agy reads a repository's `AGENTS.md`; if it
  reads only `GEMINI.md`, the copy command also says "agy reads GEMINI.md: put the same block there", and the
  update action keeps that copy current too (it updates every block, below). If agy reads neither file (v2 round 2),
  no agy path is invented: the copy text and the release note say "agy: no repository instruction file reaches it
  (measured <date>); agy is not covered", the `shared/install-clients.json` agy notes record the measurement, and
  an issue is opened in coai for the owner to decide; the release is not held for it.
- **One update action.** When any block is `older` and has both markers (`<!-- coai-snippet vN -->`
  … `<!-- /coai-snippet -->`, so v21 and later), the panel offers "Update the snippet": it replaces exactly the
  marked span of EVERY outdated two-marker block, in every file that holds one, in one VS Code `WorkspaceEdit`
  (undoable, left unsaved for the person to look at and save; v2 round 2). Nothing outside the span is touched. A paste without the closing marker (every paste
  before v21) is not edited: the sentence says "replace the whole old coai block with the copied one" and the
  command copies it, as today. Because Codex, Claude (through the import) and any other reader share the one file,
  one update reaches all of them (agy per M6).
  **Source changed (v2 round 1).** A `current` block that names a URL other than the one the copy command would
  fill in now (the setting changed) gets one sentence — "the snippet names another conventions source" — and the
  same update action. The version stays; only the fill-in differs. (v2 round 2) A block with NO URL matches any
  non-default source, so declining to commit a private URL never raises this sentence; and the update action asks
  the same consent question as the copy command before it writes any non-default URL into a file.

### Version machinery

One marker, `coai-snippet v21`; the menu title uses the same number ("Copy the coai snippet (v21)"), so
`SNIPPET_VERSION` and `ARTEFACT_VERSION` become one constant. `KNOWN_HALVES` has one row. The five old half ids
(`coai-document`, `coai-caller`, `coai-consultant`, `coai-feature`, `coai-question`) are listed as retired: a paste
carrying any of them, or `coai-snippet` below 21, is `older` ("replace the whole block"). It must not be `ahead`,
which today's rule gives any unknown id and which would tell the person to keep the old text. An unknown id that is
not retired still reads as `ahead`. The hash guard stays (one hash, over the template).

## 6. Tests — Critical only

1. **Offline keeps the rules.** A refresh that fails (unreachable URL) leaves the previous `CONVENTIONS.md` in place,
   and the `conventions` tool still names it with its age. Failure would drop the rules from every task in silence.
   Also covers round 1's source binding: switch the source, fail the refresh, and the old source's rules are not
   served (the tool says "no usable copy yet").
2. **Shared-only repository is still reviewed, in the right form.** A repository with no rule files of its own but a
   conventions copy keeps the Conventions role; the round prompt of a file-capable CLI row carries the pointer line
   with a path that exists, is the round's snapshot (not the data-directory file) and is inside a root the launch
   grants, and the prompt of an api row carries the labelled
   inline block. Today's `!hasRules` path would drop the whole pass, and a wrong form would leave a reviewer either
   without the rules or unable to open them.
3. **Snippet status and update.** `snippetStatus` on today's exact six-half paste gives `older`; on the v21 text
   `current`; on v21 plus an unknown future marker `ahead`. The update of a two-marker block carrying a lower
   number, in a file with text before and after it, replaces only the marked span (the surrounding bytes are
   identical); with a current block in `AGENTS.md` and an older one in `GEMINI.md` the status is `older`, names
   `GEMINI.md`, and the update changes that block too (v2 round 2). Wrong here tells every adopter to keep stale text, or edits text that is not coai's.
4. **A secret-bearing source is refused before git runs** (round 2, security): an https URL with any userinfo, an ssh URL with a
   password part (`user:pass@`) or a query string is refused (a bare SSH user name such as `git@` is accepted); no git process starts, and the value appears in no argv, file or log line.

The settings field rides on the existing settings-to-env mapping test (one more row: `coai.conventionsSource` →
`COAI_CONVENTIONS_SOURCE`), not a new test. "Rebuilt only on content change" is checked in M4 (mtime unchanged
across two rounds), not a kept test: getting it wrong costs a rewrite of one file, not correctness.

Existing tests: retarget or delete those listed in 1a; delete the six-half snippet guards that lose their subject;
the roles/hook/Codex-block tests are untouched (those texts do not change).
Declined (Additional-grade): the consultant's branch-rotation test for user mounts and a two-process refresh race
test (the lock plus atomic replace is the design; the race is checked once by hand in M3).

Manual checks (not kept as tests):
- M1: a fresh Claude Code session on Linux and on Windows, in a repository whose `AGENTS.md` holds the v21 block and
  whose `CLAUDE.md` has `@AGENTS.md`, calls `conventions` once and reads the file; a fresh Codex session does the
  same from `AGENTS.md` alone.
- M3: kill a refresh mid-clone while a second server reads the bundle.
- M4: a test bundle holding a unique marker string, unchanged between rounds. Through the real launcher, for each
  file-capable CLI vendor enabled here: a plan gate round 1, then round 2; the fresh round-2 plan reviewer (empty
  scratch directory) must quote the marker using only the pointer line; `CONVENTIONS.md`'s mtime is the same after
  both rounds.
- M5 (shared server, AI1/AI2: one `/home/coai` data dir for several Linux users): after a refresh, each user with the same source
  setting runs
  `p=$(coai-mcp --conventions-path) && test -r "$p" && stat -Lc '%d:%i' "$p"`; all print the same device:inode and
  the file is readable by all — again after a refresh that changed the revision (atomic replace under the
  updater's umask). Then a SECOND user (same group) runs a refresh that changes the revision: it succeeds, and the
  first user can still read and refresh. A user outside the group gets the read-only answer with the copy's age.
- M6 (agy, one turn, during implementation; v2 round 1): a scratch repository whose `AGENTS.md` holds a unique
  marker and no `GEMINI.md`; one signed-in agy turn asked to quote the repository's instructions. Quoted → `AGENTS.md`
  reaches agy. Not quoted → repeat with the marker in `GEMINI.md`. Neither → agy is recorded as not covered
  (section 5). The result sets the copy text and the `shared/install-clients.json` agy notes.

## 7. Estimate (v2)

| Work | Hours |
|---|---|
| PR A: remove mount code, comments, POST_DEPLOY paths, retarget tests | 3 |
| `ConventionsCopy` (setting, clone/refresh, lock, revision, bundle, file modes, folder source) | 4 |
| `conventions` MCP tool and `--conventions-path` | 1 |
| Reviewer integration (pointer vs inline per runtime, `--add-dir`, repair prompt, cap, revision in record and reply, HasRules, RulesText, prompt, role purpose) | 4.5 |
| Snippet rewrite: one gate-rule file, prepare-gate, generated module, status logic, fill-in, menu title | 3 |
| Snippet home in AGENTS.md, `@AGENTS.md` note, in-place update action, source-changed note, URL consent | 2 |
| Help text in 5 languages, release notes | 1.5 |
| Round 1 additions: source safety, source binding, local-folder mode, first-review refresh | 3 |
| v2 round 1 additions: shared-dir permissions and read-only fallback, per-round snapshot, cap fitting, SSH user names, folder exclusions | 2.5 |
| v2 round 2 additions: source-keyed cache folders and their pruning, all-blocks status and update, no-URL match, consent in update | 1.5 |
| Settings field "Conventions git URL" (settings tab, package.json, env mapping row) | 1.5 |
| 4 Critical tests | 2.5 |
| M1, M3, M4, M5, M6 manual checks | 2.5 |
| coai gates (plan, code, tests), CI, fixes | 3.5 |
| **Total** | **≈ 36 h** |

v1 was ≈ 29 h: −2.5 h (no roles/hook/Codex sentence, no global agy measurement), +4.5 h (tool and flag,
per-runtime reviewer delivery, in-place snippet update, M4/M5), +3.5 h (v2 plan-gate round 1), +1.5 h (v2 plan-gate round 2).

## Owner answers (2026-12-29)
- Default source: the owner's public dew_flow_conventions for every install, plus a settings field "conventions git
  URL" (default that repo). Not off by default.
- No per-session injection (newer decision, supersedes v1's hook / `roles` / Codex / GEMINI.md sentence): the
  repository's snippet carries one pointer line, read once per task.
- agy: the measurement of its GLOBAL instruction file is dropped (newer decision); nothing is written there. The
  repository-file question (does agy read `AGENTS.md`?) is one turn in M6, because the snippet must reach agy.
- Reviewers: the conventions are added once, and again only when they change.
- Snippet: everything no longer current may be deleted; an updated snippet must reach GPT (Codex) and agy too.
- No download-location setting (consultant 4313915d; the coordinator's proposal).
- Applied/skipped conventions are named only in gate-round reports.
- Start: waits until the owner has read this plan.
