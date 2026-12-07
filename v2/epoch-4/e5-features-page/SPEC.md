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

**A gate covers only the work before it** (plan gate 2026-12-06, finding 1). The gate covers the task only when it was
resolved AFTER the end of the task's last coder job and after the end of the last other event that names the task
itself, a code-gate round excepted, so the deciding gate is never part of the work it covers (the earliest time the
task can have been marked done). A round is resolved at the latest time one of its
findings was decided, and never before its end. A gate that is not later than that work does not cover it, whatever it
said: the task is `in-progress`, marked "not gated". A file that declares done with no event of the task has no time,
so the gate covers it.

**Work that has not ended is later than every gate** (code gate 2026-12-06, finding 5). A job, a consultation or a
question of a GREEN task that has started and not ended keeps the task `in-progress` and "not gated", whatever gate
came before (a task that is not green is never marked "not gated"); the task is covered again only after that work ends and a gate is resolved after it.

**Only the events of this repository count** (code gate 2026-12-06, findings 3 and 4). A `workItem` is a path
relative to its repository, so two repositories with the same plan path name the same item. Each record holds the
checkout it was made in (and a round, a consultation and a question the commit): a checkout that exists is this
repository's when its git folder is this repository's (a linked worktree included); a checkout that is gone is this
repository's when a commit recorded there is an object of this repository. Every other event is left out, and the
answer says how many (`leftOut`: `anotherRepository`, `notPlaced`).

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

## Plan gate 2026-12-06 (E5): the accepted findings, and where each one is

| Finding | Where |
|---|---|
| 1. A gate covers a task only when it was resolved after the task's last coder job ended and after the last other event of the task ended (a code-gate round excepted); otherwise the task is "not gated" | section B; `WorkStatusRule`, `TheWorkStatusRuleTests` |
| 2. The `--plan-tree` reader runs through the shared process launcher, which kills the tree at the time limit; a hung reader is gone before the next poll | s2 t1; `src_vs_code/src/plansServerRun.ts`, `plansPageHost.test.ts` |
| 3. A timeout or exit 65/74 keeps the last tree, marks it stale and says why; exit 64 says the server is too old for the Plans page and how to update coai | section C; s2 t2, `plansPage.test.ts` |
| 4. One live contract test runs the built `coai-mcp --plan-tree` on a fixture plan through the host and the page | s4 t1; `plansLiveContract.test.ts` |
| 5. The baseline counts the gate time and the CI time as the union of their intervals, so an overlap counts once | section D; s3 t1 (`gateSpans` of the tree answer, `scripts/speed-baseline.mjs`); s3 t2 stays open |
| 6. A remove action for a manually opened plan path | [todo.md](todo.md) |

## Code gate 2026-12-06 (E5): the accepted findings, and where each one is

| Finding | Where |
|---|---|
| 0. The speed baseline starts its programs through the shared script launcher, whose timeout ends the whole process tree | s3 t1; `scripts/speed-baseline.mjs` (`runProgram` → `scripts/lib/launch-tree.mjs`), `scripts/speed-baseline.test.mjs` |
| 1. The LIVE check of the baseline fails, never skips, when the binary is not built; CI names its Release build (`COAI_MCP_BIN`) | s3 t1; `scripts/speed-baseline.test.mjs`, `.github/workflows/ci.yml` |
| 2. The status tables say a gate covers a task only when it was resolved after the task's last coder job and other event | `shared/work-method.md`, `README.md` |
| 3 and 4. `--plan-tree` and `--plan-report` count only the events of the repository the plan is read in | section B; `src_mcp/src/PlanEvents.cs`, `PlanRepository.cs`, `GitObjectNames.cs`, `ThePlanTreeReadsOneRepositoryTests` |
| 5. Work on a task that has not ended keeps it not gated until it ends and a later gate is resolved | section B; `WorkStatusRule` (`HasOpenWork`), `TheWorkStatusRuleTests` |
| 6. The numbers of every item come from the events grouped by work item once; 1000 tasks and 100 000 events are answered inside a time bound | `src_mcp/src/PlanEventIndex.cs`, `ThePlanTreeScalesWithItsHistoryTests` |
