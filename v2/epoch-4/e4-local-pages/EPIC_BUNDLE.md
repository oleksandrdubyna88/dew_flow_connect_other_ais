# Plan bundle: v2 epoch 4 e4-local-pages

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

# Spec — epoch 4, E4 "Local pages: Prompts & Commands, and the notifications tab"

> Status: **plan only, nothing built, 2026-12-02.** Plan gate 2026-12-02: proceed (codex only; the agy quota was spent); the four accepted findings are in the text (the last section). The owner approved the plan of epoch 4 on 2026-12-02 («одобряю план 4», as the lead gave it). Not started: hour 0 is the first code, and it is not set.
> Scope: the extension half (`src_vs_code`) and two reader modes of `src_mcp`. Written by the planner from `v2/`, the code
> at main `48ff5c60` and `dew_flow_vscode_kit` at `1d2681c` (release 0.2.0), read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget: [BUDGET.md](../BUDGET.md); architecture: [extension.md](../../architecture/extension.md) §2, §3, §10 rows 7 and 8.
> Stories and tasks: the YAML tree under `stories/` (5 stories, 15 tasks, complexity sum 70, no task above complexity 6).

## 0. Goal, and what is there today

The owner's requirement 4 (2026-11-22): a settings page with all prompts, and the commands apart from them, with filters
(gates, review, documents, consult and so on). Requirement 2: the extension starts in at most 2 s, every new page loads
lazily, and the budget is measured again. Requirement 3: use the existing UI kit.

What is there today:

- **The kit is release 0.2.0** (`@oleksandrdubyna88/vscode-webview-kit`): `Tabs`, `DataTable` (sort, text search),
  `RecommendationCard`, the status mark. It has no chip filter, no tree, no form field. Release 0.3.0 (K1 to K6 of
  extension.md §3) is the work of epoch 2 E5, and epoch 2 is not planned. **The extension does not depend on the kit
  today** (`src_vs_code/package.json` has no such entry). The package is on GitHub Packages and needs a read access to install.
- The shell has the modules `sidebar`, `chat`, `install` and `legacy` (`src_vs_code/scripts/bundle-entries.json`). There
  is no `pages` module. The old pages (phrases, notifications, rounds log) live in the `legacy` module and work.
- A prompt has a shipped text in the binary and an optional override file `<dataDir>/prompts/<id>.md`
  (`src_mcp/src/Server/RolePrompts.cs`). The extension already writes such a file for the consultant
  (`src_vs_code/src/consultPromptFile.ts`, the atomic writer, the id guard, the cap of `promptCap.ts`).
- There is no `--prompts-json` and no `--commands-json` mode.
- The operator commands of v1 were deleted in v2 (server.md §1). So "commands" needs a meaning: section B.
- The notifications page has one tab for each notice class (`notificationsRows.ts`, `TABS`). The server already writes
  the notices `instructions-secret` and `coder-tool-unknown` (`src_mcp/core/Notices/ServerNoticeCodes.cs`).
- The start measure exists: `npm run measure:host`, results in `research/RESULTS_v2_start.md`.

## 1. Decisions that change extension.md

1. **Kit 0.2.0, as it is.** The page uses its `Tabs` and `DataTable`. The facet chips and the text editor are local page
   code, built with the DOM functions of the kit. They move to the kit with release 0.3.0 (not in this epoch).
2. **An override is a local file**, not a field of the device document. The device document is epoch 2.
3. **Only the new page is built on the kit.** The phrases page, the rounds page and the notifications page are not
   rebuilt. The two notification `doneWhen` lines are met on the page that exists.
4. **The server lists; the extension never reads prompt files by itself.** After a write the page asks the server again.

## A. The kit and the page host (story 1)

- The kit is a devDependency at the exact version 0.2.0. The committed `.npmrc` sends only the kit scope to GitHub
  Packages and reads the access value from the environment. Each CI job that runs `npm ci` for the extension reads the
  package with the job's own short-lived access (`packages: read`). **Stop rule:** when CI cannot read the package after
  one fix round, the lead asks the owner to give this repository read access to the package.
- **A developer install.** README.md says how an authorised developer installs: the access value comes from the GitHub
  CLI session of that developer into the environment of the one install command, with the read right for packages
  only. It is never written to `.npmrc`, a shell profile or a script, and never printed. The road is verified one time:
  a fresh clone with an empty package cache installs with `npm ci`.
- `shell/modules/pages/index.ts` → `dist/modules/pages.js`. One command `coai.openPage` with a page id from a fixed list.
  One panel for each page id; an open page is shown again. Each page is one browser bundle `dist/pages/<id>.js`. The kit
  stylesheet is emitted one time to `dist/pages/kit.css`.
- The entry only registers the command and the panel serializer. `entryPurity.test.ts` and the entry firewall hold it.
- `pages/facetChips.ts`: buttons with a count for each facet value; OR inside a group, AND between groups. It gives a
  predicate; the page gives the filtered rows to the kit `DataTable`.
- `src/test/runPage.ts`: the harness that runs the **shipped, minified** bundle against a DOM. E5 uses the module, the
  chips and the harness for its page.

## B. What is a prompt, and what is a command (story 2)

The owner decided this reading on 2026-12-02 (answer 1, «да»): a command is a text that coai gives the main AI, and it
is read-only on the page.

| | Prompt | Command |
|---|---|---|
| Meaning | a text that coai sends to ANOTHER model | a text that coai gives to the MAIN AI |
| Items | the reviewer prompts, the document and feature prompts, `cons`, the `consask` prompts, the role prompts (scout, judge, BA), the coder prompt of each vendor, the hook prompt of E1 | the server instructions, the description of each MCP tool, the MCP prompt `cons`, the text of `--roles --format claude-hook`, the codex instruction block |
| Mode | `coai-mcp --prompts-json` | `coai-mcp --commands-json` |
| Override | yes, a file | no, read-only |

**Which prompt can be edited.** A row of `--prompts-json` has the effective text that the resolver gives (`RolePrompts`)
and `editable` with a reason. `editable` is true only when the REAL invocation of that prompt takes its text from the
same resolver, by the same id. The resolver owns the one list of such ids. A test (s2 t3) saves an override for every
editable id, runs the real invocation with a FakeCli row, and finds the override text in the prompt that was sent. An
id with no such proof is read-only. So the page never offers an edit that the server would not use.

Both modes are readers: they never make the data directory; exit 0 with one JSON object, 65 for a wrong argument, 74 for
a file that cannot be read, never 64. `.agents/PROJECT.md` gets both names. Each row has `id`, `facet`, `title`, the text,
`bytes`, a token estimate that is marked as an estimate, and `long: true` above a named constant. This is item 1 of
`todo/PLAN_claude_writes_code_faster.md` (the sizes); the shorter defaults of that item are not built.

The facets are one shared table, `shared/prompt-facets.json`: `gates`, `review`, `documents`, `cons`, `consask`, `roles`,
`coder`. A test fails when a prompt has no facet. The facet `chat` is added by the page host for the chat presets. The
chip `overridden` is computed.

## C. The page (story 3)

- Two tabs: Prompts, Commands. One table in each: name, facet, source (shipped or override), bytes, tokens (with the
  sign of an estimate), a mark for a long text.
- Chips: `gates`, `review`, `documents`, `cons`, `consask`, `chat`, `roles`, `coder`, `overridden`, each with its count.
  A chip and the text search work together.
- A row opens the text. An editable prompt has an editor with Save and Restore. A command, a chat preset and a prompt
  with `editable: false` are read-only, with the reason of the server; the host refuses a Save for such an id. The chat
  preset has a button that opens its setting.
- Save writes `<dataDir>/prompts/<id>.md` through the existing atomic writer. The id passes the existing id guard before
  it is a part of a path. A text above the prompt cap is refused with the number. An empty text is a restore.
- The host starts the two modes as a program with an argument list and a timeout. Exit 64 shows "update the server".
  Another failure shows its sentence. Neither is an empty table.

## D. The notifications tab (story 4)

On the page that exists (`notificationsPage.ts`), in the `legacy` module, which is already loaded lazily:

- **The redacted-line contract** (s4 t1, the server). Today the notice holds the class and the line NUMBER of a finding
  (`RoleJobNotices.InstructionsSecret`). It gets an optional field `findings`: for each finding the class, the line
  number and `context`. The server makes `context` at the notice boundary: the text of that line with every flagged
  span replaced by the mark `[<class>]`, cut to 160 characters. It fails closed: `context` is written only when a second
  pass of the redactor finds nothing in it; else the finding says "context withheld". A reader never makes `context`.
- **The tab "Secret findings"** lists the notices `instructions-secret`: the job and, for each finding, the class, the
  line number and the context. Never the value: the page reads only the fields of the contract. A notice of an older
  server (no `findings`) shows the job and says that there is no line context. No action on the job. With no such notice the tab says so. The
  rule that puts a notice code into this tab is one list in one file, so the findings of other job kinds go there later.
- **The notice `coder-tool-unknown`** is shown with the job, the vendor, the model as asked and as resolved, the
  installed CLI version, the reason, and the tool names as the notice holds them (at most 5, then the count; a name that
  could not be shown is said so). No action on the job.
- Both are tested by running the shipped bundle against a notice ledger with such records, and against one without.
  The secret record of the fixture is the one that the server test wrote for an output line with a stand-in value: the
  tab shows the words around the mark, and the test fails when the stand-in value is anywhere in the page.

## E. The start budget (story 5)

M1 and M2 are measured again on Linux and Windows CI with the pages module, the kit stylesheet and the new tab in the
build. M2 is at most 2000 ms on Linux and 3000 ms on Windows. The marks must show that nothing of the pages is loaded
before `menuReady`. The Remote-WSL row needs the owner's script; until the owner runs it, the file says "not run".

## F. Security rules

1. A prompt text, a notice text and a command text are data. The page shows them as text, never as HTML.
2. The page has a content policy with a nonce. It loads its one script and two stylesheets and nothing else.
3. A message from a page is checked by type and field. A prompt id is checked before it is a part of a path.
4. The access value for the package registry is never in a file, in argv or in a log.
5. The secret findings tab can never show a value: the server replaces it before the notice is written (section D), and
   the tests of both sides fail when the stand-in value is found.
6. Tasks that touch these rules have `security: true` (6 of 15). The validator notes the word "token" in three other
   tasks; there it means the size of a text, not a credential.

## G. Growth and interruption

- Override files: one for each prompt id, at most the prompt cap each; about 40 ids. A restore deletes the file.
- Page bundles: a byte budget for each in `bundle-entries.json`; the build fails above it.
- Each open of the page starts two short reader processes with a timeout. Nothing polls.
- A write that is interrupted leaves the old file: the writer writes beside the file and renames.

## H. Not in E4

- Kit 0.3.0 (K1 to K6) and its release. The phrases page and the rounds page on the kit. The notifications page on the kit.
- Overrides in the device document, and a sync of overrides between devices (epoch 2).
- An override of a command (a tool description).
- Editing a chat preset on this page.
- A shorter default text for each long prompt (it needs a paid measure; `todo/PLAN_claude_writes_code_faster.md` item 1).

## I. Risks, and what the owner decided

1. **CI cannot read the kit package.** The stop rule of section A. The owner gives this repository the read access
   before hour 0 (answer 3 of 2026-12-02, BUDGET.md section 7).
2. **The meaning of "commands"** (section B) was the planner's reading, because v2 deleted the operator commands. The
   owner said yes to it on 2026-12-02. The answer names the server instructions, the tool descriptions, the `cons`
   prompt and the roles hook text; the codex instruction block is listed with them as the same kind of text.
3. **The start budget fails on Windows CI.** Then the page code is not the cause (it is not loaded); the measure names
   the mark that grew, and the fix is in the entry or the sidebar bundle.

## J. Build order, test plan, Definition of Done

Order: s1 and s2 and s4 can run side by side; s3 needs s1 and s2; s5 is last. In s4 the server contract (t1) is first. Each code task is red first. Every page
behaviour is tested by running the shipped bundle; no assertion reads the source text of a page for behaviour. The epic
is done when the `doneWhen` lines of `epic.yaml` hold and the measure rows are recorded.

## Changes to doneWhen

No `doneWhen` line is changed or cut. Two things are made exact. The new title is a part of ledger entry 3.1 of
[PLAN.md](../../PLAN.md), which the owner approved on 2026-12-02:

| What | Was | Now | Reason |
|---|---|---|---|
| the title | "… Prompts & Commands, Phrases, Rounds (kit 0.3.0)" | "… Prompts & Commands, and the notifications tab (kit 0.2.0)" | kit 0.3.0 is epoch 2 E5 and is not built; the phrases and rounds pages are not rebuilt (BUDGET.md, Cut to fit) |
| line 2, how it is read | "prompt overrides and facets (gates, review, documents, cons, consask, chat, roles, coder)" | the same line; an override is for a prompt with an override file; the facet `chat` lists the chat presets read-only | the chat presets have their own setting and editor today; a prompt is editable only when its real invocation reads the override (plan gate, finding 2) |

## Plan gate 2026-12-02: the accepted findings, and where each one is

| Finding | Where |
|---|---|
| 1. A redacted-line contract at the notice boundary for the secret tab | section D; s4 t1 (new task, the server), s4 t2, s4 t4 |
| 2. A prompt is editable only when its real invocation reads the override through the same resolver | section B; s2 t1, s2 t3 (new task), s3 t2, s3 t3 |
| 3. How a developer installs the private kit with no exposed access value | section A; s1 t1 |
| 4. The budget cut that put "open the file" in place of the override editor is removed | BUDGET.md section 5 |

## epic.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: e4-local-pages
title: "Local pages: Prompts & Commands, and the notifications tab (kit 0.2.0)"
half: extension
dependsOn: []
doneWhen:
  - "each page tested by running its shipped bundle"
  - "prompt overrides and facets (gates, review, documents, cons, consask, chat, roles, coder)"
  - "the notifications page has a tab of its own for the secret findings of jobs (the owner, 2026-11-26: «секреты в выводе — не останавливают ничего. это нужно просто норм в интерфейсе в нотификациях отдельным табом показывать, что б человек мог узнать про это, и сам решит, проблема это или нет»): it lists the server notices `instructions-secret` of epoch 3 E3 s7 t3 (the job, the class of the secret and the line of the output; never the value) and is the place for the secret findings of other job kinds when they come; a finding stops nothing and the tab offers no action on the job; with a server that writes no such notice the tab is empty and says so; tested by running the shipped bundle against a notice ledger that holds such a record"
  - "the notifications page lists the server notice `coder-tool-unknown` of epoch 3 E3 s2 t5 (the owner's decision of 2026-11-27, ledger entries 2.1 and 2.2: a codex model that offers a tool outside the known set is not launched, the job goes to the next model, and the person is told which tool): the job, the vendor, the model name as asked and as resolved, the installed CLI version and the reason of the notice (a tool outside the known set, or a tool inventory that was not read whole, which has no name) and the names of the tools as the notice holds them (at most 5, then the count; a name the server could not show is said so, never guessed); the page offers no action on the job; tested by running the shipped bundle against a notice ledger that holds such a record"
  - "the tab is part of the lazily loaded page: nothing is added to activation, and the 2 s start budget of the shell (epoch 1 E2; architecture/extension.md section 2, M1 and M2) is measured again and holds"
spec: SPEC.md
```

## stories/s1-kit-page-host/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s1-kit-page-host
title: "The existing UI kit (0.2.0) becomes a dependency, and one lazy module hosts every new page; the facet chips and the page test harness come with it"
dependsOn: []
```

## stories/s1-kit-page-host/tasks/t1-adopt-kit/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-adopt-kit
title: "The kit package at one exact version: the registry line, the read access in CI, and the stylesheet emitted one time"
kind: config
complexity: 4
dependsOn: []
parallel: false
security: true
files:
  - src_vs_code/.npmrc
  - src_vs_code/package.json
  - src_vs_code/package-lock.json
  - src_vs_code/scripts/bundle.mjs
  - .github/workflows/ci.yml
  - .github/workflows/release.yml
  - README.md
dod:
  - id: d1
    item: "the kit @oleksandrdubyna88/vscode-webview-kit is a devDependency at the exact version 0.2.0; the result names its licence (MIT) and its publisher; the extension still has zero runtime dependencies"
  - id: d2
    item: "the committed .npmrc sends only the scope of the kit to GitHub Packages and reads the access value from the environment; no access value is in a file, in argv or in a log"
  - id: d3
    item: "every workflow job that runs npm ci for the extension can read the package with the job's own short-lived access and the smallest permission (packages: read); a job that cannot read it is red, not skipped"
  - id: d4
    item: "README.md (the part for developers) says how an authorised developer installs: the access value comes from the GitHub CLI session of that developer into the environment of the one install command, with the read right for packages only; it is never written to .npmrc, to a shell profile or to a script, and never printed"
  - id: d5
    item: "this road is verified one time: a fresh clone with an empty package cache installs with npm ci, and the result records the commands with the value left out; without the access the install fails with the refusal of the registry, and the README names the cure"
  - id: d6
    item: "the bundle step writes the kit stylesheet one time to dist/pages/kit.css"
  - id: d7
    item: "stop rule: when CI cannot read the package after one fix round, the task stops and the lead asks the owner to give this repository read access to the package"
```

## stories/s1-kit-page-host/tasks/t2-pages-module/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-pages-module
title: "shell/modules/pages: one panel for each page id, loaded on the first open, with a strict content policy"
kind: code
complexity: 6
dependsOn:
  - t1-adopt-kit
parallel: false
security: true
files:
  - src_vs_code/shell/modules/pages/index.ts
  - src_vs_code/shell/modules/pages/pageHtml.ts
  - src_vs_code/shell/entry.ts
  - src_vs_code/shell/ids.ts
  - src_vs_code/package.json
  - src_vs_code/scripts/bundle-entries.json
  - src_vs_code/scripts/bundle-lib.mjs
  - src_vs_code/src/test/pagesModule.test.ts
  - src_vs_code/src/test/entryPurity.test.ts
dod:
  - id: d1
    item: "red first; one command coai.openPage with a page id from a fixed list; an unknown id is refused with the legal ids; a page that is open is shown again, not opened a second time"
  - id: d2
    item: "the module is dist/modules/pages.js and each page is one browser bundle dist/pages/<id>.js; both kinds are rows of bundle-entries.json with byte budgets; the entry only registers the command and the panel serializer"
  - id: d3
    item: "the page HTML has a content policy with a nonce for the one script and the two stylesheets and allows nothing else; it reuses webviewHtml.ts and webviewNonce.ts"
  - id: d4
    item: "a message from a page is checked by type and by field before the host acts on it; an unknown message does nothing"
  - id: d5
    item: "entryPurity.test.ts and the entry firewall pass; the entry bundle stays inside 16 KiB"
```

## stories/s1-kit-page-host/tasks/t3-chips-and-harness/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-chips-and-harness
title: "The local facet chips and the harness that runs a shipped page bundle in a test"
kind: code
complexity: 4
dependsOn:
  - t2-pages-module
parallel: false
security: false
files:
  - src_vs_code/pages/facetChips.ts
  - src_vs_code/src/test/runPage.ts
  - src_vs_code/src/test/facetChips.test.ts
dod:
  - id: d1
    item: "facetChips builds buttons with a count for each facet value with the DOM functions of the kit: OR inside a group, AND between groups; it gives the page a predicate, and the page gives the filtered rows to the kit DataTable"
  - id: d2
    item: "runPage loads the minified bundle that npm run bundle made, runs it against a DOM and lets a test click, type and read; it follows the pattern of bundledPage.test.ts"
  - id: d3
    item: "the chips test runs the shipped bundle of a small demo page, and it fails when the filter line is removed from the page (the test says how this was checked)"
```

## stories/s2-prompts-commands-server/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s2-prompts-commands-server
title: "The server lists every prompt and every command with its facet, its size and its token estimate"
dependsOn: []
```

## stories/s2-prompts-commands-server/tasks/t1-prompts-json/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-prompts-json
title: "The one-shot mode --prompts-json: each prompt that coai sends to another model, shipped text and override, with sizes"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/src/PromptsJsonMode.cs
  - src_mcp/src/Program.cs
  - src_mcp/src/Server/RolePrompts.cs
  - shared/prompt-facets.json
  - .agents/PROJECT.md
  - src_mcp/tests/ThePromptsJsonModeTests.cs
  - src_mcp/tests/AReaderModeNeverMakesTheDataDirectoryTests.cs
dod:
  - id: d1
    item: "red first; the mode prints one JSON object: for each prompt its id, facet, title, shipped text, the effective text that the resolver gives (RolePrompts), the override text when there is one, editable true or false with a reason, the bytes of each, a token estimate marked as an estimate, and long: true above a named constant"
  - id: d2
    item: "editable is true only for a prompt whose real invocation takes its text from the same resolver that this mode asks (RolePrompts.For and its sisters), by the same id; the set of such ids is ONE list that the resolver owns; a prompt that is read in another way (ShippedDefaultFor, a text built in code) is editable false"
  - id: d3
    item: "the facets are gates, review, documents, cons, consask, roles and coder, from shared/prompt-facets.json; a test fails when an embedded prompt has no facet, and names the prompt"
  - id: d4
    item: "the mode is a reader: it never makes the data directory, exits 0 with the object, 65 for a wrong argument, 74 for a file that cannot be read and never 64; .agents/PROJECT.md names the mode"
  - id: d5
    item: "the coder prompt of each vendor is one row each (decision 40); the hook prompt ask-hook of E1 gets the facet consask when it exists"
```

## stories/s2-prompts-commands-server/tasks/t2-commands-json/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-commands-json
title: "The one-shot mode --commands-json: each text that coai gives to the main AI, read-only, with sizes"
kind: code
complexity: 4
dependsOn:
  - t1-prompts-json
parallel: false
security: false
files:
  - src_mcp/src/CommandsJsonMode.cs
  - src_mcp/src/Program.cs
  - src_mcp/src/Tools.cs
  - src_mcp/src/Prompts.cs
  - .agents/PROJECT.md
  - src_mcp/tests/TheCommandsJsonModeTests.cs
dod:
  - id: d1
    item: "red first; the mode prints one JSON object with a row for the server instructions, for each MCP tool (name and description), for the MCP prompt cons, for the text of --roles --format claude-hook and for the codex instruction block; each row has its facet, bytes, a token estimate and the long mark"
  - id: d2
    item: "the texts are read from the same definitions that the server serves: a test compares the tool rows with the tools of a real initialize and tools/list of the binary"
  - id: d3
    item: "the same exit codes and the same reader rule as --prompts-json; .agents/PROJECT.md names the mode"
```

## stories/s2-prompts-commands-server/tasks/t3-override-reaches-invocation/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-override-reaches-invocation
title: "A saved override is seen in the real invocation of every prompt that the server calls editable"
kind: test
complexity: 5
dependsOn:
  - t1-prompts-json
parallel: false
security: false
files:
  - src_mcp/tests/ASavedOverrideReachesTheRealInvocationTests.cs
dod:
  - id: d1
    item: "for every editable id the test writes an override file, starts the real invocation of that prompt with a FakeCli row (a review round, a document review, cons, consask, a role job), and finds the override text in the prompt that the FakeCli received; with the override removed it finds the shipped text"
  - id: d2
    item: "the list of editable ids of the resolver equals the list of ids that this test covers: an editable id with no row fails the suite and names the id, so an id that is not proven this way stays read-only"
  - id: d3
    item: "--prompts-json gives for the same id the same effective text that the invocation sent"
```

## stories/s3-prompts-commands-page/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s3-prompts-commands-page
title: "The page Prompts and Commands on the kit: two tabs, facet filters, a text view, and the override of a prompt"
dependsOn:
  - s1-kit-page-host
  - s2-prompts-commands-server
```

## stories/s3-prompts-commands-page/tasks/t1-page/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-page
title: "pages/prompts.ts: the tabs Prompts and Commands, the table with sizes, the facet chips and the text search"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: false
files:
  - src_vs_code/pages/prompts.ts
  - src_vs_code/src/promptsPageHost.ts
  - src_vs_code/shell/modules/pages/index.ts
  - src_vs_code/scripts/bundle-entries.json
  - src_vs_code/package.json
dod:
  - id: d1
    item: "the page uses the kit Tabs and DataTable; the columns are name, facet, source (shipped or override), bytes, tokens (shown with the sign of an estimate) and a mark for a long text; the table sorts by size"
  - id: d2
    item: "the chips are gates, review, documents, cons, consask, chat, roles, coder and overridden, each with its count; a chip and the text search work together"
  - id: d3
    item: "the host starts coai-mcp --prompts-json and --commands-json as a program with an argument list and a timeout; exit 64 shows \"update the server\", another failure shows its sentence; neither is an empty table"
  - id: d4
    item: "the chat presets are rows with the facet chat, read from where the chat reads them, read-only, with a button that opens their setting"
  - id: d5
    item: "a menu entry of the sidebar and one command open the page; nothing is loaded before the first open"
```

## stories/s3-prompts-commands-page/tasks/t2-view-and-override/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-view-and-override
title: "Open a row: the shipped text, and for a prompt the override editor with Save and Restore"
kind: code
complexity: 6
dependsOn:
  - t1-page
parallel: false
security: true
files:
  - src_vs_code/pages/prompts.ts
  - src_vs_code/pages/promptEditor.ts
  - src_vs_code/src/promptsPageHost.ts
  - src_vs_code/src/consultPromptFile.ts
  - src_vs_code/src/promptCap.ts
dod:
  - id: d1
    item: "a row opens the shipped text as text, with a copy button; a command row, a chat preset and a prompt that the server calls editable false are read-only, and the page shows the reason of the server; the host refuses a Save or a Restore for such an id, also when a page asks for it"
  - id: d2
    item: "Save writes the override file of that prompt id in the prompts folder of the data directory through the existing atomic writer; the id passes the existing id guard before it is a part of a path; Restore deletes the file"
  - id: d3
    item: "a text above the prompt cap is refused with the number; an empty text is a restore; the server stays the reader: after a write the page reads --prompts-json again and shows what the server now uses"
  - id: d4
    item: "a prompt text is never put into the page as HTML: the test of t3 saves a text that holds a script tag and reads it back as text"
```

## stories/s3-prompts-commands-page/tasks/t3-page-tests/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-page-tests
title: "The page is tested by running its shipped bundle"
kind: test
complexity: 5
dependsOn:
  - t2-view-and-override
parallel: false
security: false
files:
  - src_vs_code/src/test/promptsPage.test.ts
  - src_vs_code/src/test/fixtures/prompts-json.json
  - src_vs_code/src/test/fixtures/commands-json.json
dod:
  - id: d1
    item: "the tests run dist/pages/prompts.js through runPage with recorded answers of the two modes: the counts of the chips, a chip with a search text, the sort by size, the long mark"
  - id: d2
    item: "Save posts the id and the text, and the row turns to override after the host answers; Restore turns it back; a text above the cap shows the refusal and posts nothing"
  - id: d3
    item: "a row with editable false has no Save and no Restore; a Save message with its id is refused by the host and writes no file"
  - id: d4
    item: "for each behaviour test the result says what the test saw when the behaviour was removed; no assertion reads the source text of the page for behaviour"
```

## stories/s4-notifications-tab/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-notifications-tab
title: "The server gives each secret finding a redacted line; the notifications page gets the tab for these findings and the row of the notice coder-tool-unknown"
dependsOn: []
```

## stories/s4-notifications-tab/tasks/t1-notice-line-contract/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-notice-line-contract
title: "The redacted-line contract of the notice instructions-secret: the class, the line number and a context line in which the value is replaced, made by the server"
kind: code
complexity: 5
dependsOn: []
parallel: false
security: true
files:
  - src_mcp/src/Server/RoleJobs/RoleJobNotices.cs
  - src_mcp/src/Server/RoleJobs/CoderInstructions.cs
  - src_mcp/core/Notices/ServerNotice.cs
  - src_mcp/core/Notices/Redaction.cs
  - src_mcp/tests/TheSecretFindingHasARedactedLineTests.cs
dod:
  - id: d1
    item: "red first; the notice gets an optional field findings: for each finding its class, its line number (0 for the output as a whole) and context; the fields that exist today keep their names and their text"
  - id: d2
    item: "context is made by the server at the notice boundary: the text of that line with every span that the redactor flags replaced by the mark [<class>], cut to 160 characters around the first mark; a reader never makes or changes it"
  - id: d3
    item: "fail closed: the context is written only when a second pass of the redactor over it finds nothing; else the finding has no context and the reason \"context withheld\"; a finding in the output as a whole has no context"
  - id: d4
    item: "the test has an output line that holds a stand-in value between other words: the notice record holds the words around it and the mark, and the bytes of the notice file do not hold the stand-in value"
  - id: d5
    item: "a notice of an older server has no findings field; the contract says that a reader takes this as \"no line context\""
```

## stories/s4-notifications-tab/tasks/t2-secret-findings-tab/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-secret-findings-tab
title: "The tab \"Secret findings\": the notices instructions-secret, with the job and the class, the line number and the redacted context of each finding, never the value, and no action"
kind: code
complexity: 5
dependsOn:
  - t1-notice-line-contract
parallel: false
security: true
files:
  - src_vs_code/src/notificationsRead.ts
  - src_vs_code/src/notificationsRows.ts
  - src_vs_code/src/notificationsPage.ts
  - src_vs_code/src/notifications.ts
dod:
  - id: d1
    item: "red first (the test of t4); the tab is chosen by the notice code, beside the tabs of the classes; a row shows the job and, for each finding, the class, the line number and the context of the contract of t1, as text; the page reads only the fields of the contract and has no field that could hold the value"
  - id: d2
    item: "a notice with no findings field (an older server) shows the job and the title and says that this server gives no line context"
  - id: d3
    item: "the tab offers no action on the job: no button stops, restarts or opens the job; a finding stops nothing"
  - id: d4
    item: "with no such notice the tab says that this server wrote no secret finding; it is never a blank table"
  - id: d5
    item: "the tab is the place for the secret findings of other job kinds: the rule that puts a code into the tab is one list in one file"
```

## stories/s4-notifications-tab/tasks/t3-coder-tool-unknown-row/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-coder-tool-unknown-row
title: "The notice coder-tool-unknown is shown with all its facts"
kind: code
complexity: 4
dependsOn:
  - t2-secret-findings-tab
parallel: false
security: false
files:
  - src_vs_code/src/notificationsRows.ts
  - src_vs_code/src/notificationsRead.ts
dod:
  - id: d1
    item: "the row shows the job, the vendor, the model name as asked and as resolved, the installed CLI version and the reason of the notice: a tool outside the known set, or a tool inventory that was not read whole, which has no name"
  - id: d2
    item: "the tool names are shown as the notice holds them: at most 5, then the count; a name the server could not show is said so and never guessed"
  - id: d3
    item: "the row offers no action on the job; every value is escaped"
```

## stories/s4-notifications-tab/tasks/t4-tab-tests/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-tab-tests
title: "The tab and the row are tested by running the shipped bundle against a notice ledger"
kind: test
complexity: 4
dependsOn:
  - t3-coder-tool-unknown-row
parallel: false
security: true
files:
  - src_vs_code/src/test/notificationsPage.test.ts
  - src_vs_code/src/test/bundledPage.test.ts
  - src_vs_code/src/test/fixtures/notices-secret-and-tool.jsonl
dod:
  - id: d1
    item: "the test runs the shipped bundle against a notice ledger that holds one instructions-secret record and one coder-tool-unknown record of each reason: the tab lists the first, the row shows the facts of the second"
  - id: d2
    item: "the instructions-secret record of the fixture is the record that the server test of t1 wrote for an output line with a stand-in value: the tab shows the words around the mark and the mark, and the test fails if the stand-in value is anywhere in the page"
  - id: d3
    item: "a record with no findings field shows the sentence for an older server; against a ledger with no such record the tab is empty and says so"
  - id: d4
    item: "the fixture also holds a value-like text in a field that the page must not show, and the test fails if that text is in the page"
```

## stories/s5-budget-and-docs/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s5-budget-and-docs
title: "The 2 s start budget is measured again with the new pages, and the documents"
dependsOn:
  - s3-prompts-commands-page
  - s4-notifications-tab
```

## stories/s5-budget-and-docs/tasks/t1-measure-again/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-measure-again
title: "M1 and M2 measured again on Linux and Windows CI with the pages module, the kit stylesheet and the new tab in the build"
kind: measure
complexity: 3
dependsOn: []
parallel: false
security: false
files:
  - research/RESULTS_v2_start.md
  - src_vs_code/scripts/bundle-entries.json
dod:
  - id: d1
    item: "npm run measure:host gives new rows with the commit: M1 inside its limit, M2 at most 2000 ms on Linux and 3000 ms on Windows, the maximum of 3 cold starts"
  - id: d2
    item: "the marks show that no page bundle, no pages module and no kit stylesheet is loaded before menuReady; the new tab adds nothing to activation"
  - id: d3
    item: "the Remote-WSL row is added when the owner runs scripts/measure-remote-wsl.ps1; until then the file says that it was not run for this commit"
```

## stories/s5-budget-and-docs/tasks/t2-docs/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-docs
title: "Docs: the pages module, the two modes and the page in README.md, the knowledge base and extension.md"
kind: docs
complexity: 3
dependsOn:
  - t1-measure-again
parallel: false
security: false
files:
  - README.md
  - ARCHITECTURE.md
  - research/module_extension.md
  - research/module_server.md
  - research/module_tests.md
  - v2/architecture/extension.md
dod:
  - id: d1
    item: "README.md says where the page is, what a facet is, how an override is saved and restored and what the size columns mean; research/module_tests.md lists the page tests"
  - id: d2
    item: "extension.md gets the section \"What epoch 4 E4 decided differently from section 3\": kit 0.2.0 with local chips and a local text editor, overrides as local files, and which pages were not rebuilt"
```

## The epoch BUDGET.md

# Budget — coai v2 epoch 4 "Operator": at most 50 hours

> Status: **plan only, nothing built. Approved by the owner on 2026-12-02 («одобряю план 4», as the lead gave it). NOT
> started: hour 0 is the first code of epoch 4, and it is not set.** Written by the planner with the five SPECs.
> Plan gate 2026-12-02: proceed for all five epics (codex only; the agy quota was spent). The accepted findings are in the
> SPECs and the tasks; section 9 says what they did to the hours.
> The owner's limit (2026-12-02): each epoch is at most 50 hours of wall clock, from the first code to the merge into main,
> with the coai gates, the CI fixes and the security verifies inside.
> The hours below are estimates. No hour of this table was measured. Epoch 3 took about 5 days and each of its epics
> needed 1 to 3 CI fix rounds; this plan is smaller on purpose (section 6).

## 1. The result

| | Hours |
|---|---|
| The longest lane (E4), wall clock | 33.5 |
| The merge tail (E5 merges after E4; the baseline step after the last merge) | 2.25 |
| **Planned end** | **35.75** |
| Reserve for CI and gates, 20% of 50 | 10.0 |
| End with the whole reserve used | 45.75 |
| Not assigned | 4.25 |
| **The owner's limit** | **50.0** |

Work of all agents together: 101 h of story work and 43.25 h of gates, CI and merges, in 5 lanes.

## 2. The hours of each story

| Epic | Stories (hours) | Story work | Tasks |
|---|---|---|---|
| [E1 ask hook](e1-ask-hook/SPEC.md) (MVP) | s1-spike 3 · s2-hook-mode 5 · s3-consask-answer 6 · s4-install 3.5 · s5-proof 3 | 20.5 | 14 |
| [E2 sessions](e2-sessions-creds/SPEC.md) (MVP) | s1-spike 3.25 · s2-client-and-tree 5.5 · s3-create-attach-reconnect 6.75 · s4-proof 3.25 | 18.75 | 11 |
| [E3 Claude mod](e3-claude-mod/SPEC.md) | s1-road-and-skeleton 3.75 · s2-band 5.5 · s3-install 5.5 · s4-proof 2.5 | 17.25 | 10 |
| [E4 local pages](e4-local-pages/SPEC.md) | s1-kit-page-host 5.25 · s2-prompts-commands-server 5.25 · s3-prompts-commands-page 6.25 · s4-notifications-tab 5.25 · s5-budget-and-docs 2.5 | 24.5 | 15 |
| [E5 Plans page](e5-features-page/SPEC.md) | s1-plan-tree 7 · s2-plans-page 8 · s3-speed-baseline 2.5 · s4-proof 2.5 | 20.0 | 11 |
| **Sum** | 22 stories | **101.0** | **61** |

The hours of a lane outside the stories:

| Epic | Plan gate | Security verify | Code gate | CI, 2 fix rounds | Full runs behind the lock | Merge | Sum | **Lane** |
|---|---|---|---|---|---|---|---|---|
| E1 | 1 | 1.5 | 2 | 2 | 2.25 | 0.75 | 9.5 | **30.0** |
| E2 | 1 | 1 | 2 | 2 | 1.5 | 0.75 | 8.25 | **27.0** |
| E3 | 1 | 1 | 2 | 2 | 2 | 0.75 | 8.75 | **26.0** |
| E4 | 1 | 1.5 | 2 | 2 | 1.75 | 0.75 | 9.0 | **33.5** |
| E5 | 1 | 0 | 2 | 2 | 2 | 0.75 | 7.75 | **27.75** |

One plan gate and one code gate for each epic. The plan gate ran on 2026-12-02; its hour stays in each lane. When the
lead counts it as before hour 0, each lane is 1 hour shorter. One security verify for each epic that has security tasks
(E1 8 tasks, E2 4, E3 3, E4 6); E5 has one such task and the code gate covers it.

## 3. The parallel lanes

Five lanes, one agent for each epic, all from hour 0. A lane does its stories one after the other.

| Lane | Hour 12 | Hour 23 | Ready to merge | Merged |
|---|---|---|---|---|
| E1 | s2 done, s3 in work | all stories done | 29.25 | 30.0 |
| E2 | s2 done, s3 in work | all stories done | 26.25 | 27.0 |
| E3 | s2 done, s3 in work | all stories done | 25.25 | 26.0 |
| E4 | s2 done, s3 in work | s4 done, s5 in work | 32.75 | 33.5 |
| E5 | s1 done, s2 in work | all stories done | 27.0, then it waits for E4 | 35.5 |

Where the lanes meet:

1. **E5 s2 needs E4 s1** (the pages module, the chips, the test harness). E4 s1 ends at about hour 6; E5 s1 ends at
   about hour 8, so E5 does not wait. The E5 branch takes the E4 s1 commits from the E4 branch. **E5 merges after E4.**
2. **Shared files.** `InstallTargets.For` (E1, E3); the mode list of `.agents/PROJECT.md` and `Program.cs` (E1, E4, E5);
   `package.json`, `shell/ids.ts`, `scripts/bundle-entries.json` (E2, E4, E5); `BandJsonMode.cs` (E3 only);
   `RoleJobNotices.cs` and `RolePrompts.cs` (E4 only). Each lane adds lines and removes none. The later merge takes main
   and adds its lines again.
3. **Merges are serial**, in this order: E3, E2, E1, E4, E5. A merge takes 0.75 hour and the next lane is ready 1 hour
   or more after the one before it, so no merge waits for another, except E5.
4. **The step after the last merge** (0.25 hour, the lead): the script of E5 s3 runs again on main, and the baseline
   table gets the rows of E5 and of every epic that merged after the first run, as one docs commit.
5. **The build lock.** At most 3 planned full runs for each epic: one before the code gate, one after its fixes, one
   after the last CI fix. 15 runs of about 25 minutes are about 6 hours of lock time in 33 hours. A lane runs the narrow
   tests of its task while it works.

## 4. The critical path

`E4 plan gate → E4 s1 → s2 → s3 → s4 → s5 → security verify → code gate → CI → merge (hour 33.5) → E5 takes main, one CI run, merge (hour 35.5) → the baseline step (hour 35.75)`.

What makes it longer, and what the plan does:

- **CI cannot read the kit package** (E4 s1 t1). It stops E4 and E5 s2. The owner gives the access before hour 0 (section 7).
- **The start budget fails on Windows CI** (E4 s5). The fix is in the entry or the sidebar bundle; it uses the reserve.
- **E4 is late.** E5 can merge first when its page does not need a later E4 commit; then E4 s1 goes to main as its own
  small pull request under the E4 plan gate. The lead decides at hour 23.

## 5. The reserve, the checkpoints and the next cuts

The reserve is 10 hours (20% of 50). It is for a third CI fix round, a second gate round, a long lock queue and the two
flaky tests named in section 8. It is not for new scope.

| Checkpoint | A lane is late when | Then |
|---|---|---|
| Hour 12 | it is behind its row of section 3 | the lead reads why; no cut yet |
| Hour 23 | its stories are not done (E4: s4 not done) | the next cut of the list below, for that lane |
| Hour 34 | it is not in the merge queue | the next cut; the reserve starts |
| Hour 45.75 | it is not merged | it is not merged in this epoch; its branch stays, the lead writes a todo |

The next cuts, in this order. Each one is said to the owner when it is made.

**A cut that takes away a part of a `doneWhen` line is made only with the approval of the owner.** It is a plan
change: ledger epoch 3 has its one allowed change (entry 3.1), so such a change is the second one and stops the plan for a whole re-review. The scenario and the proof of the epic are changed with it, so they check what was built. Cuts 1 and 3 are
such cuts.

1. E3 s3 (the installer of the mod, 5.5 h): the mod is installed by hand with the lines of the README. `doneWhen` line 1
   of E3 changes.
2. E5 s3 (the speed baseline, 2.5 h): it goes back to `todo/PLAN_claude_writes_code_faster.md`.
3. E2 s3 t2 (the automatic reconnect): the tree node gets the reattach action only, by rule R1 of the E2 SPEC.
   `doneWhen` line 2 of E2 changes.
4. E3 whole: epoch 5.
5. E5 whole: epoch 5.

Never cut by this list: E1; the tree and the attach of E2; the page, the override editor and the notifications tab of
E4; the start measure.

## 6. Cut to fit: what is not in epoch 4, and why

| What | Where it goes | Why |
|---|---|---|
| Kit 0.3.0 (K1 to K6) and its release | epoch 2 E5, where it is planned | a second repository with its own release; the page needs only `Tabs` and `DataTable` of 0.2.0 |
| The phrases page and the rounds page built again on the kit; the notifications page on the kit | todo | they work today; the two notification lines are met on the page that exists |
| Prompt overrides in the device document and their sync | epoch 2 | no device document exists |
| The override of a command; editing a chat preset on the new page | todo | a command is a tool description in the binary; the presets have their editor |
| The image paste command `coai.pasteImageToSession` | todo | `doneWhen` asks for the PNG round trip in the spike only |
| A live `tmux list-sessions` in the tree | todo | one consent dialog for each VM at each open; the view is named "Saved sessions" |
| Any change of the creds repository | a plan of that repository, if the spike asks for it | another repository and another release |
| The mod on native Windows; the mod in the marketplace `dew-flow-mods`; phrase editing in the band | todo | each is a second platform or a second release gate |
| A real session for every candidate install road of the mod (plan gate, E3 finding 2, the rejected part) | not built | only the chosen road is proven in real sessions, in both install orders |
| "A remote-only plan through the hub" (E5 `doneWhen` line 3, second half) | the hub pages of epoch 2 | the hub is not built |
| The status written into the YAML files | not built | computed on read gives the same answer with no second writer |
| The kit tree component; the columns model and parallel lane of the Plans page | todo | kit 0.3.0; the scheduler of epoch 3 E5 is not on main |
| Speed plan item 1, second half: a shorter default for each long prompt | todo, after the baseline | it needs a paid before-and-after measure for each prompt |
| Speed plan item 2: rules loaded by need | todo | the loader is the conventions repository; it needs a quality measure over many tasks |
| Speed plan item 3: prompt cache and lighter models | todo | a paid measure for each role |
| Speed plan item 4: the end-to-end gain of the scheduler | after epoch 3 E5 is on main | its code is not on main |
| Speed plan item 5: one global build lock | **recommended to the lead as a step before hour 0, outside the 50 h** | it is our dev setup, not the product; it makes section 3 point 5 cheaper |
| Epoch 3 E4 todo: a solution owns only the projects it names | epoch 5 E3 (adapters), with a plan entry | detection work of the adapters |
| Epoch 3 E4 todo: a node project for `src_vs_code` in `.coai/toolchain.yaml` | todo | waits for the owner's answer on this repository's own steps |
| Epoch 3 E3 s7 todo: the codex and agy main-AI rows | stays there | the owner's answer is missing |
| Epoch 3 E3 s7 and s8, E4 s2, s3 and s5 TODO files: the open "should" items of the security verifies | stay there | boundary and detection work, not operator work |

Folded in, not cut:

| What | Where |
|---|---|
| The speed plan "measure first" | E5 s3 (the baseline) |
| Speed plan item 1, first half: the size and token estimate of every prompt and command, the long ones marked | E4 s2 and s3 |
| Ledger entries 1.5 and 2.1: the tab for `instructions-secret`, the row of `coder-tool-unknown` | E4 s4 |
| Epoch 3 E4 todo: the sentence on `COAI_ROLES_MODELS` | E5 s4 t2 |

No epic was removed. Three `doneWhen` lines were changed (E1 line 4, E3 line 1, E5 line 3) and one epic title (E4); each
SPEC has the table "Changes to doneWhen". They are ONE ledger entry, 3.1 of `v2/PLAN.md`, which came with the approval
of the owner on 2026-12-02 (answer 5, «да»). Two more changes are possible later, by the rules R1 and R2 of the E2 SPEC;
each would be the second change of ledger epoch 3.

## 7. Before hour 0

The plan is approved. It is not started. Hour 0 is the first code of epoch 4; nobody has set it.

**The checklist of the owner.** The owner said on 2026-12-02 (answer 3, «да») that these actions are done before hour 0.
The actor of each line is the owner. The lead ticks a line when the action is seen to work.

- [ ] **owner** — gives this repository read access to the package `@oleksandrdubyna88/vscode-webview-kit` on GitHub
      Packages (E4 s1, E5 s2). Without it E4 and E5 s2 stop.
- [ ] **owner** — opens in creds one host entry and one sessions folder to agents, with the right to create (E2).
- [ ] **owner** — gives a scratch claude sign-in for the three real sessions of E3 (s1 t2, s4 t1), through the
      environment of the runner. No task copies it from the real config folder.
- [ ] **owner** — names two slots of 30 minutes at the Windows window: one for the E2 spike (s1 t2), one for the E2
      real pass (s4 t2).

A line that is open at hour 0 makes its lane wait. A wait for the owner is not work time, but it is wall clock. When the
owner is not there, E2 does s2 t1 (the module and the view, which need no spike fact) and then waits. A wait of more
than 2 hours is taken from the reserve and is said in the report of the epoch. The same holds for a wait for the answer
to rule R1 or R2 of E2.

**The lead.** Every gate, `cons` and `consask` call of epoch 4 names its `workItem`, and a task that ends gets
`status: done` in its `task.yaml`. Without this the Plans page and the baseline of E5 have no data of this epoch.

**The answers of the owner, 2026-12-02** («1 да, 2 да, 3 да, 4 нет, 5 да», as the lead gave them):

| # | The question | The answer | Where it is |
|---|---|---|---|
| 1 | Are "commands" the texts that coai gives the main AI, read-only? | yes | E4 SPEC sections B and I |
| 2 | Is a task done when it is declared done (or its coder job is green) AND its code gate advanced? | yes | E5 SPEC sections B and H |
| 3 | Does the owner do the actions of the checklist before hour 0? | yes | the checklist above |
| 4 | A toast for each question that the consultants answer? | no: the notifications page only | E1 SPEC sections E and J; s3 t4 |
| 5 | Are the changed `doneWhen` lines one ledger entry, with the approval of the plan? | yes | `v2/PLAN.md`, entry 3.1 |

Two smaller points of the SPECs were not among these questions, and they are no condition of the start: the consent
setting of the sessions folder (E2 SPEC J3) and the height of the band (E3 SPEC I2). The plan uses its own choice for
each; the owner can change it.

## 8. Risks that the budget does not remove

1. Two known flaky tests (`ACheckBoundaryPreflightTests`, row `windows-exe`; `HeldFileInheritableOnLinuxTests`) can make
   a CI run red. A re-run is from the reserve.
2. E1 s5 t2 makes at most 6 paid model calls. Nothing else in the epoch calls a paid model, outside the gates.
3. Three spikes (E1 s1, E2 s1, E3 s1) can end with "stop". Each SPEC says what is then built and what is reported as
   not met. A stop makes the epoch shorter, not longer.
4. The not-assigned time went from 7.5 to 4.25 hours with the plan gate. A new finding of a code gate that adds scope
   has no free hour: it uses the reserve or it is a todo.

## 9. What the plan gate of 2026-12-02 did to the hours

| Epic | Story work before | After | Change | Tasks | The main cost |
|---|---|---|---|---|---|
| E1 | 19.0 | 20.5 | +1.5 | 14 → 14 | the fail-open measure in each permission mode; the lock, the input checks and their process tests |
| E2 | 17.0 | 18.75 | +1.75 | 11 → 11 | the consent deadline; attach failures in the reconnect machine; the resume checks |
| E3 | 14.5 | 17.25 | +2.75 | 9 → 10 | the install as one transaction with its step tests (new task s3 t3); real sessions in both orders |
| E4 | 21.5 | 24.5 | +3.0 | 13 → 15 | the redacted-line contract of the server (new task s4 t1); the proof that an override reaches the invocation (new task s2 t3) |
| E5 | 18.0 | 20.0 | +2.0 | 11 → 11 | the latest-wins rule; the parent numbers over real events; the poll and the search limits |
| **Sum** | 90.0 | 101.0 | **+11.0** | 58 → 61 | |

The planned end went from hour 32.5 to hour 35.75 (the E4 lane +3.0, the baseline step +0.25). The reserve stays 10
hours. Nothing was cut to pay for the findings. One cut of the list of section 5 was removed (the override editor of E4
stays, finding 4 of E4), and two cuts of that list now need the approval of the owner.

