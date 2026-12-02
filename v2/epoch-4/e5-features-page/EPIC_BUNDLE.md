# Plan bundle: v2 epoch 4 e5-features-page

> Generated for the coai plan gate. It joins the epic's SPEC.md, epic.yaml, every story.yaml and task yaml, and the epoch BUDGET.md (the 50 h limit is the owner's rule of 2026-12-02). The sources are the files next to this one.

## SPEC.md

# Spec — epoch 4, E5 "Plans page: tree of all plans, status, progress, per-item report"

> Status: **plan only, nothing built, 2026-12-02.** Plan gate 2026-12-02: proceed (codex only; the agy quota was spent); the five accepted findings are in the text (the last section). The owner approved the plan of epoch 4 on 2026-12-02 («одобряю план 4», as the lead gave it). Not started: hour 0 is the first code, and it is not set.
> Scope: one new reader mode and one widened reader mode of `src_mcp`, one page of `src_vs_code`, one measure script.
> Written by the planner from `v2/` and the code at main `48ff5c60`, read-only.
> Parent plan: [PLAN.md](../../PLAN.md); budget: [BUDGET.md](../BUDGET.md); architecture: [server.md](../../architecture/server.md) §21, [extension.md](../../architecture/extension.md) §3 (row "Features").
> Stories and tasks: the YAML tree under `stories/` (4 stories, 11 tasks, complexity sum 54, no task above complexity 7).

## 0. Goal, and what is there today

Goal: the person sees every plan as a tree — feature, epoch, epic, story, task — with a status and a progress for each
item, and opens the report of an item: the gates that ran, the consultations, the time.

What is there today:

- `coai-mcp --plan-report <feature-dir> --json` exists (`src_mcp/src/PlanReportMode.cs`). It reads the items from folder
  names and counts, for each item, the rounds and gates, `cons`, `consask` and the wall time of their union. It does not
  count role jobs. It reads no YAML.
- The table `role_jobs` holds the `work_item` and the state of each job (`src_mcp/src/Store/RoleJobsTable.cs`). The
  rounds tables hold the sizes in and out.
- The loader and the strict YAML reader of `validate_work` exist (`src_mcp/core/Work/WorkPlanLoader.cs`,
  `StrictYamlReader.cs`). A task may declare `status: open | in-progress | done` (`WorkTables.Statuses`).
- There is no `--plan-tree` mode and no Plans page.
- The hub is epoch 2 and is not built. The scheduler of epoch 3 E5 is not on main at `48ff5c60`.
- In this repository the main AI writes most code itself. So most tasks have no coder job of coai. A status rule that
  needs a coder job would show almost nothing as done.

## 1. Decisions that change server.md

1. **The status is computed when the tree is read. coai writes no YAML file.** §21 says "coai sets the item status in the
   YAML". The main AI edits those files in the same worktree, so a second writer needs a splice writer and a lock. The
   computed status is the same for the same inputs, which is what "deterministically" asks.
2. **"Green" has two sources**: a coder job of the task that ended `succeeded`, or `status: done` in the task file. The
   gate outcome is always needed too (section B).
3. **One mode gives the page everything**: `--plan-tree` holds the tree, the status and the report. `--plan-report` stays
   and gets the role jobs.
4. **No plan of another device.** It needs the hub (section "Changes to doneWhen").

## A. The mode `--plan-tree` (story 1)

`coai-mcp --plan-tree <feature-dir> --json` prints one JSON object: the feature, its epochs, epics, stories and tasks.
Each item has its path (the `workItem` spelling), title and parent. A task has kind, complexity, the security flag,
`dependsOn`, the declared status and its dod items.

- The tree comes from the loader of `validate_work`. There is no second parser, and the extension never parses YAML.
- The errors and notes of the validator are in the answer beside the item they name. A broken plan shows its errors.
- A reader: it never makes the data directory. Exit 0 with the object; 65 for wrong arguments or a folder with no
  `feature.yaml`; 74 for a file that cannot be read; never 64. `.agents/PROJECT.md` gets the name.

`--plan-report` gets, for each item: `roleJobs` (the count, the count that ended `succeeded`) and the sizes in and out of
its rounds. A size has a flag that says if it is known. An item with no record has no number, not a zero.

**A parent is computed, not added.** The numbers of a story, an epic and an epoch come from the real events of that
item and of every item below it. An event that names the parent itself (a gate of the epic) is counted. The wall time
is the length of the union of the time intervals, so two events that overlap are counted one time. When a number of an
item below is not known, the parent number has the flag `partial`. The page shows these numbers and adds nothing.

## B. The status rule (`WorkStatusRule`, pure)

| A task is | When |
|---|---|
| `done` | it is green (a coder job of it ended `succeeded`, or its file declares `status: done`) AND the code gate that covers it ended with an outcome that advances (`proceed`, `good_enough`, `not_reviewed`) and was resolved |
| `in-progress`, marked "not gated" | it is green, and no such gate exists yet |
| `in-progress` | it has any round, consultation or job, or its file declares `in-progress` |
| `open` | every other case |

**The latest one decides.** "Green" is the LATEST coder job of the task; when the task has no coder job, it is
`status: done` in its file. The gate is the LATEST code gate round of the nearest item that has one. Order: the end
time, then the record id. So a later failed job, or a later round that does not advance, takes `done` away: the task is
`in-progress` with the reason. The test has "job succeeded, gate proceed, job failed" and "gate proceed, gate with
findings".

The gate that covers a task is the gate with the `workItem` of the task, else of its story, else of its epic. A story, an
epic and an epoch have the counts `done`, `in-progress` and `open` of their tasks. Such an item is done only when all its
tasks are done. When the declared status and the computed status differ, the answer holds both and a mark.

A gate that ended `not_reviewed` advances the stage, and the report of the item says that it was not reviewed. The page
shows that word. It is never shown as a pass.

## C. The page (story 2)

It uses the page host, the chips and the test harness of E4 story 1 (`e4-local-pages/s1-kit-page-host`).

- **The host** (`plansPageHost.ts`) finds `feature.yaml` files in the open workspace folders: at most 3 levels deep, at
  most 20, never inside `node_modules` or an ignored folder. It starts `--plan-tree` with the folder as one argument of an
  argument list, with a timeout of 20 seconds.
- **The limits are said.** When the depth or the count cut the search, the page says so with the limit. The person can
  always open a plan by its path (the folder dialog of the editor); the workspace keeps that path.
- **Refresh.** While the page is visible, a change of a YAML file of the plan reads the tree again after 2 seconds of
  quiet, and a poll reads it again every 30 seconds. So a change that is only in the database (a gate, a job) is seen
  with no YAML edit. A poll does not start while a read runs; the page draws again only when the answer changed, and
  keeps the fold state and the focus. A hidden page watches nothing and polls nothing.
- **The tree** (`pages/plans.ts`) is an indented table on the kit `DataTable` with the kit status mark: status, progress
  as done of total, complexity, the security mark. A row with children folds and unfolds by click and by Enter or Space.
  The kit has no tree component in release 0.2.0; the fold is local page code.
- **Chips** by status and by level.
- **The report** of an item: gates run and rounds, the counts of `cons` and `consask`, the role jobs, the execution time
  as hours and minutes, the sizes when they are known, the dod items, the errors. A number that is not known is a dash.
  A parent number comes from the server (section A); when the server marks it partial, the page shows that word.

## D. The speed baseline (story 3)

`todo/PLAN_claude_writes_code_faster.md` says "measure first". This story is that measure, and only that.

`scripts/speed-baseline.mjs` makes one table for the epics of epoch 4, with no model call: the time from the first event
to the merge, the time inside gates, the time inside CI (from the `gh` command), the rest, and the fixed share of a task
(the bytes of the prompts, the commands and the rules that a session start loads). A value that could not be measured is
a dash with the reason. The table goes to `research/RESULTS_v2_speed_baseline.md`.

**After the merge.** The script runs inside the E5 branch, so its first table cannot hold E5 itself or an epic that
merges later. The lead of the epoch runs the script again on main after the last merge of the epoch and commits the
new rows as one docs commit. The row in `todo/README.md` says that this step is open, and who does it, until that
commit exists. BUDGET.md counts it in the merge tail.

**A condition for the lead:** the report has data only when each gate, `cons` and `consask` call of epoch 4 names its
`workItem`. BUDGET.md says this as a rule of the run.

## E. Security rules

1. A folder name from the workspace is one argument of an argument list. It is never a part of a shell line.
2. A plan text (a title, a dod item, an error) is data. The page shows it as text.
3. Both modes are readers. They open the database read-only and write nothing.
4. The page loads nothing from the network; the content policy of the pages module holds.
5. One task has `security: true` (the page host). The epic needs no security verify of its own.

## F. Growth and interruption

- Nothing new is stored. The page reads the tree again when it must.
- One reader process for each read, with a timeout. The watcher has a quiet time of 2 seconds, so a rebase that changes
  200 files starts one read. The poll is one read every 30 seconds for a visible page, and none for a hidden one.
- The answer for `v2` today (66 stories, 227 tasks) is about 300 KB with the dod items. The page budget and the timeout
  are sized for a plan 5 times larger.

## G. Not in E5

- A plan that is only on another device (the hub, epoch 2).
- A write of the status into the YAML files.
- The kit tree component (K3, kit 0.3.0).
- The columns model and parallel lane of extension.md §3: their data comes from the scheduler of epoch 3 E5.
- The items 2 to 5 of the speed plan (BUDGET.md, Cut to fit).

## H. Risks, and what the owner decided

1. **Few tasks are done by the rule**, because nobody wrote `status: done` and no coder job ran. Then the page is right
   and looks empty. The lead writes the status into the task files of epoch 4 as tasks end; the page then shows this
   epoch itself.
2. **What "done" means.** Decided by the owner on 2026-12-02 (answer 2, «да»): a task is done when it is declared done
   (or its coder job is green) AND its code gate advanced. Section B is that rule.
3. **E5 waits for E4 story 1.** The server stories of E5 do not wait. BUDGET.md has the order.

## I. Build order, test plan, Definition of Done

Order: s1 first; s2 needs s1 and E4 s1; s3 needs s1; s4 is last. Each code task is red first. The status rule is tested
as a table. The page is tested by running its shipped bundle against recorded answers of the real binary. The epic is
done when the `doneWhen` lines of `epic.yaml` hold.

## Changes to doneWhen

| Line | Was | Now | Reason |
|---|---|---|---|
| 3 | "coai sets item status deterministically (task done when green + gate outcome); a remote-only plan through the hub" | "coai sets item status deterministically (task done when green + gate outcome), computed when the tree is read" | the hub is epoch 2 and is not built, so a plan on another device cannot be shown; the status is computed and not written (section 1, decision 1) |

The cut half, "a remote-only plan through the hub", moves to the hub pages of epoch 2 (BUDGET.md, Cut to fit). Lines 1 and
2 are kept as they are. It is a part of ledger entry 3.1 of [PLAN.md](../../PLAN.md), which the owner approved on 2026-12-02.

## Plan gate 2026-12-02: the accepted findings, and where each one is

| Finding | Where |
|---|---|
| 1. Which gate and which coder job decide: the latest; a later failure wins over an earlier success | section B; s1 t3, s4 t1 |
| 2. The open page is read again when only the database changed | section C; s2 t1 (the poll), s2 t4 |
| 3. The limits of the search are said, and a plan opens by path | section C; s2 t1, s2 t2, s2 t4 |
| 4. A parent is computed over the real events; the wall time is a union | section A; s1 t2, s2 t3, s4 t1 |
| 5. A step after the merge adds E5 and later epics to the baseline | section D; s3 t2; BUDGET.md section 3 |

## epic.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: e5-features-page
title: "Plans page: tree of all plans, status, progress, per-item report"
half: extension
dependsOn: []
doneWhen:
  - "tree of every plan (feature) → epoch → epic → story → task with status open / in progress / done and progress counts"
  - "per item: gates run, cons and consask counts, execution time (from --plan-report)"
  - "coai sets item status deterministically (task done when green + gate outcome), computed when the tree is read"
spec: SPEC.md
```

## stories/s1-plan-tree/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s1-plan-tree
title: "The server gives the whole tree of a plan with a status for each item, progress counts and the report of each item"
dependsOn: []
```

## stories/s1-plan-tree/tasks/t1-plan-tree-mode/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-plan-tree-mode
title: "The one-shot mode --plan-tree: the YAML tree of a feature folder as one JSON object, with the errors of the validator"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/src/PlanTreeMode.cs
  - src_mcp/src/Program.cs
  - src_mcp/core/Work/WorkPlanLoader.cs
  - .agents/PROJECT.md
  - src_mcp/tests/ThePlanTreeModeTests.cs
  - src_mcp/tests/AReaderModeNeverMakesTheDataDirectoryTests.cs
dod:
  - id: d1
    item: "red first; coai-mcp --plan-tree <feature-dir> --json prints the feature, its epochs, epics, stories and tasks; each item has its path, title and parent; a task has kind, complexity, the security flag, dependsOn, the declared status and its dod items"
  - id: d2
    item: "the tree is read by the loader and the strict YAML reader that validate_work uses, not by a second parser; the errors and notes of the validator are in the answer beside the item they name, so a broken plan shows its errors and is not an empty tree"
  - id: d3
    item: "the counts of the answer for the folder v2 equal the counts of --validate-work for the same folder"
  - id: d4
    item: "the mode is a reader: it never makes the data directory; exit 0 with the object, 65 for wrong arguments or a folder with no feature.yaml, 74 for a file that cannot be read, never 64; .agents/PROJECT.md names the mode"
```

## stories/s1-plan-tree/tasks/t2-report-role-jobs/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-report-role-jobs
title: "--plan-report also counts the role jobs of an item, and gives the model sizes where the database has them"
kind: code
complexity: 6
dependsOn:
  - t1-plan-tree-mode
parallel: false
security: false
files:
  - src_mcp/src/PlanReportMode.cs
  - src_mcp/src/Store/RoleJobsTable.cs
  - src_mcp/tests/ThePlanReportCountsRoleJobsTests.cs
dod:
  - id: d1
    item: "red first; each item of the report gets roleJobs: the count, the count that ended succeeded, and their time inside the union that wallSeconds already is; the old keys keep their names and meaning"
  - id: d2
    item: "each item gets the sizes in and out of its rounds where the rounds table holds them, with a flag that says if the number is known; an item with no record has no number, not a zero"
  - id: d3
    item: "the numbers of a parent are computed from the real events of the parent and of every item below it, the events that name the parent itself included; they are never a sum of the numbers of its children; when a number of an item below is not known, the parent number has the flag partial"
  - id: d4
    item: "wallSeconds of every item, a parent too, is the length of the union of the time intervals of its events, so two events that overlap are counted one time; the test has two child events that overlap and one event on the parent itself, and it names the three numbers"
  - id: d5
    item: "a database that an older server wrote (no role_jobs table) answers as before: zeros for the counts, not known for the sizes, exit 0"
```

## stories/s1-plan-tree/tasks/t3-status-rule/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-status-rule
title: "WorkStatusRule: the status of each item computed by one pure rule, and the progress counts of its parents"
kind: code
complexity: 7
dependsOn:
  - t2-report-role-jobs
parallel: false
security: false
files:
  - src_mcp/core/Work/WorkStatusRule.cs
  - src_mcp/src/PlanTreeMode.cs
  - src_mcp/tests/TheWorkStatusRuleTests.cs
dod:
  - id: d1
    item: "red first; the rule is pure and is a table in the test: a task is done when it is green AND its code gate advanced; green is decided by the LATEST coder job of the task (it ended succeeded) or, when the task has no coder job, by status done in its file; the gate is the LATEST code gate round of the nearest item that has one (the task, else its story, else its epic), and it must have ended with an outcome that advances and be resolved"
  - id: d2
    item: "the latest one wins, by the end time and then by the record id: a later failed coder job, or a later gate round that does not advance, takes done away, and the task is in progress with the reason; the test has the sequence \"job succeeded, gate proceed, job failed\" and the sequence \"gate proceed, gate with findings\""
  - id: d3
    item: "a task that is green with no such gate is in progress and is marked \"not gated\"; a task with any event or job, or with the declared status in-progress, is in progress; every other task is open"
  - id: d4
    item: "a story, an epic and an epoch have the counts done, in progress and open of their tasks; such an item is done only when all its tasks are done"
  - id: d5
    item: "--plan-tree adds to each item the computed status, the declared status when the file has one, a mark when the two differ, the counts and the report of t2; coai writes no YAML file"
```

## stories/s2-plans-page/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s2-plans-page
title: "The Plans page on the kit: every plan as a tree with status and progress, and the report of each item"
dependsOn:
  - s1-plan-tree
  - e4-local-pages/s1-kit-page-host
```

## stories/s2-plans-page/tasks/t1-page-host/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-page-host
title: "The host of the page: it finds the plans of the workspace, runs --plan-tree, and reads again when a plan file changes"
kind: code
complexity: 6
dependsOn: []
parallel: false
security: true
files:
  - src_vs_code/src/plansPageHost.ts
  - src_vs_code/shell/modules/pages/index.ts
  - src_vs_code/shell/ids.ts
  - src_vs_code/package.json
  - src_vs_code/src/test/plansPageHost.test.ts
dod:
  - id: d1
    item: "red first; the host finds feature.yaml files in the open workspace folders, at most 3 levels deep and at most 20, and never inside node_modules or a folder that git ignores; when a limit cut the search, the answer to the page says so and names the limit; the page id plans is in the list of the pages module"
  - id: d2
    item: "the person can open a plan by its path: a folder that holds feature.yaml, chosen in the folder dialog of the editor; it is given to --plan-tree as one argument, and the workspace keeps it in its list"
  - id: d3
    item: "it starts coai-mcp --plan-tree with the folder as one argument of an argument list, with a timeout of 20 seconds; a folder name is never a part of a shell line; exit 64 shows \"update the server\", another failure shows its sentence"
  - id: d4
    item: "while the page is visible, a change of a YAML file of the plan reads the tree again after 2 seconds of quiet, and a poll reads it again every 30 seconds, so a change that is only in the database (a gate, a job) is seen with no YAML edit; a poll does not start while a read runs, and the page draws again only when the answer changed; a hidden page watches nothing, polls nothing and starts no process"
  - id: d5
    item: "a menu entry of the sidebar and one command open the page; nothing is loaded before the first open"
  - id: d6
    item: "the tests of the host have a folder tree of 4 levels and one with 25 plans (the plans inside the limits are listed and the cut is said), and two answers that differ only in one status with no file event between them (the page gets the second tree)"
```

## stories/s2-plans-page/tasks/t2-tree-view/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-tree-view
title: "pages/plans.ts: the indented table of feature, epoch, epic, story and task, with the status mark and the progress"
kind: code
complexity: 6
dependsOn:
  - t1-page-host
parallel: false
security: false
files:
  - src_vs_code/pages/plans.ts
  - src_vs_code/scripts/bundle-entries.json
dod:
  - id: d1
    item: "the page uses the kit DataTable and the kit status mark: one row for each item, indented by its level, with the status (open, in progress, done), the progress as done of total, the complexity and the security mark of a task"
  - id: d2
    item: "a row with children has a button that folds and unfolds it, by click and by Enter or Space; the focus stays on the button; the epochs start folded except the first that is not done"
  - id: d3
    item: "the chips of E4 (pages/facetChips.ts) filter by status and by level; a status that differs from the declared one shows both; \"not gated\" is shown as text"
  - id: d4
    item: "a plan chooser is shown when there is more than one plan; when the search was cut, the page says so with the limit that was met, and it always has the action \"open a plan by path\""
```

## stories/s2-plans-page/tasks/t3-item-report/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-item-report
title: "The report of an item: gates and rounds, cons and consask counts, role jobs, execution time, sizes, the dod items and the errors"
kind: code
complexity: 4
dependsOn:
  - t2-tree-view
parallel: false
security: false
files:
  - src_vs_code/pages/plans.ts
  - src_vs_code/pages/planReport.ts
dod:
  - id: d1
    item: "a row opens the report of that item: gates run and rounds, the counts of cons and consask, the role jobs, the execution time as hours and minutes; for a parent the page shows the numbers that the server computed for the parent (its own events and those of every item below it) and never adds numbers itself"
  - id: d2
    item: "a number that is not known is shown as a dash; a parent number that the server marks partial is shown with the word partial"
  - id: d3
    item: "a task shows its dod items as text; an item with errors of the validator shows them as text"
```

## stories/s2-plans-page/tasks/t4-page-tests/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-page-tests
title: "The page is tested by running its shipped bundle against recorded answers of --plan-tree"
kind: test
complexity: 5
dependsOn:
  - t3-item-report
parallel: false
security: false
files:
  - src_vs_code/src/test/plansPage.test.ts
  - src_vs_code/src/test/fixtures/plan-tree-v2.json
  - src_vs_code/src/test/fixtures/plan-tree-broken.json
dod:
  - id: d1
    item: "the tests run dist/pages/plans.js through the harness of E4 (src/test/runPage.ts) with the recorded answer for the folder v2: the row counts, the status marks, the progress of an epic"
  - id: d2
    item: "fold and unfold by the keyboard keeps the focus; a status chip with a level chip gives the rows that match both"
  - id: d3
    item: "a second answer that differs only in the status of one task changes that row and keeps the fold state and the focus"
  - id: d4
    item: "an answer that says the search was cut shows the notice with the limit and the action \"open a plan by path\""
  - id: d5
    item: "the broken fixture shows the errors of the server as text and no blank table; a report with a number that is not known shows the dash and the word partial"
  - id: d6
    item: "for each behaviour test the result says what the test saw when the behaviour was removed"
```

## stories/s3-speed-baseline/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s3-speed-baseline
title: "Measure first: the baseline of how long a task of this epoch took and where the time went (todo/PLAN_claude_writes_code_faster.md)"
dependsOn:
  - s1-plan-tree
```

## stories/s3-speed-baseline/tasks/t1-baseline-script/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-baseline-script
title: "scripts/speed-baseline.mjs: one table from the plan report, the CI runs and the size of the fixed texts; no model call"
kind: measure
complexity: 4
dependsOn: []
parallel: false
security: false
files:
  - scripts/speed-baseline.mjs
  - scripts/speed-baseline.test.mjs
dod:
  - id: d1
    item: "the script reads --plan-tree of v2 for the items of epoch 4 (the wall time, the gates and rounds, the role jobs, the sizes that are known) and the CI runs of the pull requests of the epoch from the gh command (queued, started, ended)"
  - id: d2
    item: "it reads the bytes of every prompt and command from --prompts-json and --commands-json when the binary has them, and the bytes of the rules that a session start loads, as the fixed share of a task"
  - id: d3
    item: "for each epic it prints the time from the first event to the merge, the time inside gates, the time inside CI and the rest; a value that could not be measured is a dash with the reason, never a zero"
  - id: d4
    item: "the test runs the script on recorded inputs; the script makes no model call and writes only its output file"
```

## stories/s3-speed-baseline/tasks/t2-baseline-record/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-baseline-record
title: "The baseline is recorded in research/ and the todo plan says what is measured and what is left"
kind: measure
complexity: 3
dependsOn:
  - t1-baseline-script
parallel: false
security: false
files:
  - research/RESULTS_v2_speed_baseline.md
  - todo/PLAN_claude_writes_code_faster.md
  - todo/README.md
dod:
  - id: d1
    item: "research/RESULTS_v2_speed_baseline.md has the table for the epics of epoch 4 that were merged when the script ran, the commit, the date, and the list of what was not measured (the queue of the build lock when no log of it exists)"
  - id: d2
    item: "todo/PLAN_claude_writes_code_faster.md says that the baseline exists and where, and that its items 2 to 5 are measured against it later; its row in todo/README.md says the same; the plan check of the conventions passes"
  - id: d3
    item: "the file ends with the step \"After the merge\": the lead of the epoch runs the script again on main after the last merge of the epoch and commits the table with the rows of E5 and of every epic that merged after the first run, as one docs commit that names the command; the row in todo/README.md says that this step is open, and who does it, until that commit exists"
```

## stories/s4-proof/story.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-proof
title: "Proof: the epic acceptance on the real binary and the documents"
dependsOn:
  - s2-plans-page
  - s3-speed-baseline
```

## stories/s4-proof/tasks/t1-epic-acceptance/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-epic-acceptance
title: "The epic acceptance on the real binary: the tree of v2, and a fixture plan whose status follows the rule"
kind: test
complexity: 4
dependsOn: []
parallel: false
security: false
files:
  - src_mcp/tests/ThePlansEpicAcceptanceTests.cs
  - src_mcp/tests/fixtures/plan-status
dod:
  - id: d1
    item: "the real coai-mcp gives --plan-tree for the folder v2 of this repository as valid JSON with 5 epochs and the counts of --validate-work"
  - id: d2
    item: "for the fixture plan with a database that holds a succeeded coder job and a resolved code round, the tasks have the statuses that the rule table says: done, in progress with \"not gated\", open; after a later failed job of the done task is added to the database, that task is in progress"
  - id: d3
    item: "a parent of the fixture has one event on the parent itself and two child events that overlap: its counts hold all three and its wall time is the union"
  - id: d4
    item: "the page side: the recorded answer of this run is the fixture of the page test of s2 t4, made by one command that the test file names"
```

## stories/s4-proof/tasks/t2-docs/task.yaml

```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-docs
title: "Docs: the Plans page, the two modes and the status rule in README.md, the knowledge base and server.md"
kind: docs
complexity: 3
dependsOn:
  - t1-epic-acceptance
parallel: false
security: false
files:
  - README.md
  - ARCHITECTURE.md
  - research/module_server.md
  - research/module_extension.md
  - research/module_tests.md
  - shared/work-method.md
  - v2/architecture/server.md
dod:
  - id: d1
    item: "README.md and shared/work-method.md say the status rule as a table and that coai computes the status and writes no file; research/module_tests.md lists the new scenarios"
  - id: d2
    item: "server.md gets the section \"What epoch 4 E5 decided differently from section 21\": the status is computed when the tree is read, the declared status is one input, and a plan on another device is not shown (the hub is epoch 2)"
  - id: d3
    item: "README.md says of the setting COAI_ROLES_MODELS that it is an order of models and not an allow-list: the model of the complexity band can still be first (epoch 3 E4 todo, item 3)"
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

