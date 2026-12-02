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
