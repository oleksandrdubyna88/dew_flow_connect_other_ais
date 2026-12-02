# Spec — epoch 3, E5 "Parallel work scheduler"

> Status: **plan only, nothing built, 2026-11-30.** Plan gate: `proceed`, 2026-11-30; its 5 accepted findings are
> section N. Scope: the server half (`src_mcp`). Written by the
> planner (Fable) from `v2/` and the code at `feat/v2-ep3-e4-plan` `08548838`, read-only. Parent plan:
> [PLAN.md](../../PLAN.md); architecture: [server.md](../../architecture/server.md) §2, §9, §10, §15 (risks 6 and 9), §16
> (rows 1, 4, 5 and 7), §17 item 4, §18 items 2 and 3, §22 item 2, §23. Stories and tasks: the YAML tree under `stories/`
> (6 stories, 23 tasks, complexity sum 113, no task above complexity 7). One cornerstone area of `feature.yaml` ("host slots +
> merge on candidate SHA") is two stories here: **s2** and **s3**; the list of `feature.yaml` is not changed. The owner's speed
> rules of 2026-11-30 hold: one plan gate and one code gate for the epic, and the scope is the six `doneWhen` lines.

## 0. Goal, and what is there today

Goal (`epic.yaml` `doneWhen`): coai runs the tasks of a plan by itself. It reads the order from the YAML files. It runs two
tasks at the same time when the host has the room. It checks each merge before the integration branch moves. It starts the
code gate itself and resolves the findings itself when no main AI is there. It ends cleanly when a part cannot be done.

What the code has today (checked at `08548838`):

- **One coder job is one role job.** `start_role(role: "coder", taskFile)` makes a job, and a detached runner
  (`coai-mcp --role-run <jobId>`) owns it. The job has a lease with a generation, a heartbeat, a cancel, a `lost` state and
  notices (`src_mcp/src/Server/RoleJobs/RoleJobService.cs`, `RoleLease.cs`, `RoleJobKeeper.cs`). It lives when the MCP client
  goes away.
- **The cap is for one data folder.** `COAI_ROLE_JOBS_MAX` is 3, and 2 on WSL (`RoleJobModels.cs:215`, `:217`). At the cap a
  start is refused, never queued (`RoleJobService.cs:110`). Two data folders on one host do not see each other.
- **The coder's work.** A worktree on `coder/<jobId>` at a base commit, the coder CLI in a `systemd-run --user` unit, one
  coai commit for each turn, the checks in their own units, a fix loop, and an envelope with `baseSha`, `headSha`, `branch`
  and `green` (`CoderWork.cs`, `CoderChecks.cs`, `CoderEnvelope.cs`). The base is fixed when the job starts (`CoderBase.cs`).
- **`{jobs}` is the constant 2** (`CoderChecks.cs:103`). The toolchain file can say `memoryMb` for a project, and nothing reads
  it yet (`src_mcp/core/Toolchain/ToolchainModel.cs:23`; this repository says 3000).
- **The code gate is called by the main AI.** `review_code` (`src_mcp/src/Tools.cs:141`, `PanelService.cs:740`) and `resolve`
  (`PanelService.cs:1605`). A `coder/<jobId>` branch inherits the plan round of its feature (E2 s5, `CoderPlanBinding.cs`,
  `FolderPlanBinding.cs`). A resolved code round closes the session; `again: true` opens it for new commits.
- **The plan graph is there.** `WorkDependencyRules.Check` answers the resolved edges of the whole plan
  (`src_mcp/core/Work/WorkDependencyRules.cs:15`). `WorkParallelRules` proves that two `parallel: true` tasks of one story
  have no dependency path and no shared file. E3 reads a plan folder from git at a commit (`GitWorkFolder`) and validates it
  first.
- **Read-only roles.** The scout and the judge run on `ReadOnlyRoleWork` and answer strict JSON (E3 s1, s2). The roles
  table has an `orchestrator` list (`src_mcp/src/Roles/RoleDefaults.cs:24`), and no role job uses it.
- **A lock file the kernel frees.** `HeldFile` and `LinuxHeldFile` (`src_mcp/runners/Files/`) hold a file with `flock`; a
  dead holder frees it.
- **Measured.** One whole round of checks of this repository inside a check unit is about 12 minutes (E4,
  `RESULTS_s5_this_repository.md`). This machine: WSL 2, 14 processors, 15.6 GiB of memory (`.wslconfig` `memory=16GB`),
  4 GiB of swap. Three interactive `claude` processes had 473, 536 and 546 MiB resident on 2026-11-30.

There is no scheduler, no integration branch, no host-level slot, no code round that coai starts, and no resolver.

## 1. Decisions that change server.md

1. **The run is a role job.** §2 and §9 name a one-shot mode `--work-run` and the tables `work_runs` and `work_tasks`. E5
   builds neither. A run is a role job of the new role `work`; its runner is `--role-run`. So the lease, the generation, the
   heartbeat, `lost`, the cancel, the notices and the retention of E1 are used as they are. The files of the job folder are the
   authority, as for every role job (§23). A database projection is added when a page needs one (epoch 4).
2. **`start_work` takes one scope file.** §2 says `featureFolder, epoch, only?`. E5 takes `scopeFile`: the `epoch.yaml`,
   `epic.yaml`, `story.yaml` or `task.yaml` of the scope. It is the spelling of the BA's `taskFile` (E1).
3. **The memory part of the slot formula is the reservation.** §9 says `auto = clamp(1, 3, min(cores/4, (MemAvailable −
   4 GB)/3 GB))`. E5 counts slots from the processors only, and the memory decides by the reservation (section C). One rule
   decides memory, not two.
4. **Only heavy slots are host-level.** §9 also names vendor slots for reviewers and consultants across processes. The
   `doneWhen` line names the slots with a RAM reservation. The reviewer caps stay as they are, for each process.
5. **No unit property changes.** §9 says `MemoryMax = estimate × 1.5`. E5 does not touch a unit. The ceilings of E2 stay.
6. **No fix turn for a merge conflict, and none for an accepted gate finding.** §9 gives a conflict one turn in the coder's
   session, and §10 gives an accepted finding a fix turn. Neither is a `doneWhen` line. In E5 such a task is not merged, it
   blocks only the tasks that depend on it, and the run ends `partial` (sections E and F).
7. **A check result belongs to a tree and to the inputs of its checks** (the check id of section E). When the candidate
   has the check id of a commit that is already green, no step runs again. Without this rule a run with one slot would
   check every task two times.
8. **The first gate round runs on the task's head; the round on the candidate runs only when the trees differ.** This is the
   wording of §18 item 3.
9. **`COAI_ROLE_JOBS_MAX` no longer counts a coder.** A coder is admitted by a heavy slot and its reservation. The cap
   counts the other roles; a `work` job is not counted (section C).

## A. Story 1: the measure gate

`doneWhen` line 1 is a gate. The decision rule is fixed here, before the run. Nothing but s1 is merged before the answer is GO.

**What runs.** Two real coder jobs through `start_role` on the built binary, with the detached runner and the real check
units. FakeCli stands in for the model. The repository is a scratch clone of this repository at the branch head, with its own
`.coai/toolchain.yaml`, not changed. Each task's turn adds one small source file that is not a test file, so the selected run
finds no test and the full command runs: restore, build of the whole solution, the whole test executable. No paid call.

**The legs.** Serial (S): job A to its end, then job B. Parallel (P): A and B started inside one second. `T` is the wall time
from the first `start_role` to the end of the last job. Every job must end `succeeded` and green, or the leg is void.

**The numbers.** The speed-up is `T(S) / T(P)`. A sampler reads `/proc/meminfo` each second (`MemAvailable`, `SwapFree`)
and `oom_kill` of `/proc/vmstat` before and after each leg.

**"Inside the WSL limit" means all of these, in every parallel leg:**

- the lowest `MemAvailable` is 3,584 MiB or more. That is the 2 GiB reserve of §9 and 2 × 768 MiB for the two real CLI
  processes that FakeCli replaces (measured above: under 550 MiB each);
- `SwapFree` is never more than 256 MiB under its value at the start of the leg;
- `oom_kill` did not change, and no step ended by the memory ceiling of its unit.

**The decision.**

| After the first pair (S1, P1) | Answer |
|---|---|
| speed-up 1.45 or more, and the lowest `MemAvailable` 4,608 MiB or more, and the two other memory lines hold | **GO** |
| speed-up under 1.15, or a memory line fails | **STOP** |
| anything else | a second pair (S2, P2); then GO only when `min(T(S)) / max(T(P))` is 1.30 or more and the memory lines hold in both parallel legs; else STOP |

**Void, not a fail:** `MemAvailable` under 8 GiB at the start, a job that is not green, a leg that another heavy build ran
beside. A void leg is run again. The run holds the developers' lock for heavy builds of this machine for its whole
length; the two jobs inside one hold are the thing measured.

**On STOP** no other story is built. The results file names the number that missed. The lead takes it to the owner: it is a
change of the plan.

**What the measure does not show, said in the results file.** FakeCli answers at once, so the measured speed-up is a lower
bound for a real model: model time runs fully in parallel (for model time `m` and check time `c` with check speed-up `s ≤ 2`,
the whole speed-up `(2m + 2c)/(m + 2c/s)` is never under `s`). The measure is this repository on this machine. It does not
hold the time of the second task's candidate round; the file states one more number, not a gate: `T(S) / (T(P) + one round
alone)`.

**The results also set one default of section C:** the memory estimate of a job with no `memoryMb`. It is the fall of
`MemAvailable` in a serial leg (its value at the start minus its lowest value), rounded up to 500 MiB, and never under 3,000.

Scenarios: **M1** the recorded run is skipped unless `COAI_RECORD_PARALLEL_RUN` names a new folder outside `/tmp`. **M2** a
void leg is named void and decides nothing. **M3** the table's rule is a pure function with a test for each row and each
edge (1.15, 1.30, 1.45; 3,584 and 4,608 MiB).

## B. The graph

`WorkGraph` (`src_mcp/core/Work/`) is pure. It is made from a validated plan and a scope.

- **Nodes** are the tasks of the scope. **Edges** come from `WorkDependencyRules.Check`: a task waits for the tasks it
  names, and a `dependsOn` of its story or its epic is one edge to every task of the named story or epic.
- **A task outside the scope that a scope task waits for** must be merged already (section D). Else the scope task is
  `blocked` from the start, and the answer names the outside task.
- **Ready** is a task with every edge merged. **The order of ready tasks:** the longest path that remains after it, then the
  higher complexity, then the id.
- **Two tasks may run together** only when both say `parallel: true`, no path leads from one to the other, and their
  `files` do not overlap. The overlap test is the validator's own function, opened for reuse, not a copy. It holds across
  stories too. A `parallel: false` task runs alone: no other task of the run is between its start and its end.
- A task whose file says `status: done` is not special: the integration branch decides what is merged.

Scenarios: **G1** a chain. **G2** a diamond: the order by the longest path. **G3** an epic `dependsOn` becomes edges to all
its tasks. **G4** two parallel tasks of two stories with a shared file never run together. **G5** a `parallel: false` task
runs alone. **G6** an outside dependency that is not merged blocks, with its name. **G7** the plan of `v2/` gives a graph
with no cycle.

## C. Host-level slots and the RAM reservation

**Where.** One folder for the host, never one for each data folder: `COAI_SLOTS_DIR` when it is set (an absolute path);
else `/var/lib/coai/slots` when that folder is there; else `$XDG_STATE_HOME/coai/slots`, or `~/.local/state/coai/slots`.
The shared folder is made by the install of epoch 2 E2, not here. E5 makes only the per-user folder, mode 0700.

**What is in it.** `heavy-0` … `heavy-2` (the slot files), `slots.lock` and `reservations.json`. Nothing else is made.

**How many slots.** `COAI_HEAVY_SLOTS` is `auto` or a whole number from 1 to 3. `auto` is `clamp(1, 3, processors / 4)`. On
WSL the ceiling is 2: `auto` gives at most 2, and a number above 2 is refused with the ceiling in the sentence. This machine:
14 processors, WSL, so 2.

**Who holds a slot.** A heavy thing holds one slot file with `flock` for its whole life. Heavy is: a coder job (its runner
process holds the slot from before the worktree is made to the end of the job), and a round of checks that a run makes
itself (section E). The kernel frees the slot when the holder dies. Nothing is decided from a process number.

**The reservation is atomic with the slot.** One step, under `slots.lock`:

1. drop every entry of `reservations.json` whose slot file is free (a dead holder);
2. take a free slot file, or stop: no slot;
3. test the memory, or stop and free the slot file: no memory;
4. write the new entry (a temporary file and a rename), then free `slots.lock`.

**The memory test** has two lines, both from §9:

- `sum of the live reservations + estimate ≤ capacity`. The capacity is `MemAvailable − 4,096 MiB`, read at the moment the
  ledger had no live entry, and kept in the ledger until it is empty again. So the memory that a running job already uses is
  not counted two times.
- `estimate ≤ MemAvailable now − 2,048 MiB`. This sees pressure from outside coai.

**The estimate** of a coder job is the largest `memoryMb` of the projects its checks run (the default of section A when no
project says one) plus 1,024 MiB for the CLI and its runner. A round of checks alone has no 1,024.

**`{jobs}`** is 4 when the holder's entry is the only live one, else 2. It is read at the start of each round of checks.

**A coder job.** `start_role` looks first (a free slot and the memory test, without taking): no room is a refusal that names
the holders, as the cap does today. The runner then takes the slot for real. In the rare race the runner tries for 30
seconds and then ends the job `failed` with the stop `no-slot`: no model was called, and there is no failover. A run puts
such a task back in line, three times at most.

**The cap of E1.** `COAI_ROLE_JOBS_MAX` counts the live jobs that hold no heavy slot: every role but `coder` and `work`.

**Not Linux.** A host with no `flock` family has no slots; a coder is refused there already (E2).

Scenarios: **S1** two processes with two data folders and one slot folder: the third heavy start is refused. **S2** the
same with no systemd user manager: the slot files need none. **S3** fake `meminfo`: a start that fits the slots and not the
memory is refused, and its slot file is free afterwards. **S4** two takers at the same instant, one free slot, 100 times: one
wins each time, and the ledger never holds two entries for one slot. **S5** a holder is killed: its slot and its entry are
free for the next taker with no wait. **S6** the capacity is the first reading, and a second job is not refused because of
the memory the first one uses. **S7** on WSL `3` is refused and `auto` is 2. **S8** `{jobs}` is 4 alone and 2 with a second
holder. **S9** the folder is a link, is owned by another user and is not the shared folder, or the ledger is not the strict
JSON or is over 64 KiB: refused by name, nothing is followed or guessed. **S10** over-limit fake jobs: never more holders than
slots (risk 6 of §15).

## D. The run

**A run is a role job of the role `work`.** It asks no model. It is started only by `start_work`; `start_role(role:
"work")` is refused with the name of the right tool.

| Tool | Parameters | Answer |
|---|---|---|
| `start_work` | `repoPath`, `scopeFile`, `maxParallel?` (1 to 3), `timeoutMinutes?` (default 480) | `workId` (the job id), the integration branch, the tasks and their first states |
| `work_status` | `workId`, `maxSeconds` 0 to 50 | the state, the outcome, the integration head, each task's state and reason, the pending resolutions, the slots held |
| `work_cancel` | `workId` | the cancel of E1; the run cancels its live coder jobs first |

**The start refuses before a job is made** (no folder, no paid call) when: the scope file is not a node file of a plan; the
plan, read from git at the start commit, is not valid (`validate_work`'s rules); a task of the scope is not inside an
approved plan (the binding rule of E2 s5 and E3 s3, the same function); the integration branch is checked out in a worktree;
another live run holds the same integration branch, from any data folder.

**The claim of the integration branch is one for the repository, not for a data folder** (plan gate F1). It is in the
repository's common git folder: `coai/work.lock`, and one claim file for a branch, `coai/work-claims/<branch id>.json`, with
the data folder and the job id of the run that holds it. The start takes `coai/work.lock`, reads the claim, and writes its
own claim before the job is made; then it frees the lock. So of two starts at the same instant, from two data folders, one
is accepted. A start whose job could not be made removes its claim. A run removes its claim at its end. A claim whose run
is dead is cleared only by the recovery below. A claim that this process cannot judge (its data folder cannot be read)
refuses the start with the claim's content; nothing is guessed. A coder cannot write there: the main checkout and its git
folder are read-only in the coder's OS layer (E2).

**The integration branch** is `work/<feature id>/<epoch id>`. When it is not there it is made at `HEAD` of `repoPath`. The
**start commit** is its head. The run reads the plan from the start commit and from no other place. Only a run writes the
branch, and only by the step of section E. The run never pushes and never merges the person's branch into it.

**What is merged already** is read from the branch itself: each merge commit of coai holds the trailer `Coai-Task: <task
node>`. The run reads the first-parent history (2,000 commits at most; more is a refusal).

**The base check** (the owner's answer of 2026-11-25 to question 5 of the E4 spec: "a task of E5"). The start commit needs
a green record for its check id (section E). With none, the run checks the start commit one time before any coder starts. Red
ends the run with the stop `base-red`, zero coder jobs and one notice. It is one task (s5 t5), and no other task needs it.

**The loop.** While a task is not at an end: take the ready tasks in order; start a coder job for each while a slot is free,
`maxParallel` allows it and the rule "together" of section B allows it (`RoleJobService.StartAsync`, `baseSha` = the
integration head at that moment); a job that ends green goes to its gate (section F), then to the lane (section E); a job
that ends another way ends its task.

**The states of a task.** One of them at the end, with a reason:

| End state | When |
|---|---|
| `merged` | the integration branch holds its candidate |
| `failed` | the coder job did not end green; the reason is the job's stop word |
| `blocked` | a task it waits for did not merge; the reason names that task |
| `merge-conflict` | the candidate could not be made |
| `candidate-red` | the checks of the candidate failed |
| `findings-accepted` | a finding of its code round was accepted and the gate did not advance |
| `gate-refused` | the gate refused the round; the reason is the gate's sentence |
| `not-started` | the run was cancelled or its clock ended first |
| `interrupted` | the run died while the task was not at an end; the recovery writes it |

**A task that does not merge blocks only the tasks that wait for it.** Every other task goes on.

**A run ends `partial` cleanly.** The outcome is `done` (every task merged), `partial`, `cancelled` or `timeout`; the role
job ends `succeeded` for `done` and `partial`. Clean means, and a test holds each line:

1. every task has one end state and a reason;
2. the integration branch is at the last candidate that passed, and no half merge is anywhere;
3. no live coder job, no slot, no candidate worktree and no claim of the run is left;
4. the pending resolutions that are still open stay in the run's folder and in `work_status`;
5. `result.json` holds the list, and one notice `work-run-partial` holds the counts;
6. a new client reads the same answer after a restart of the MCP client.

**A run that dies, and its recovery** (plan gate F3). A run's process can be killed after it started coder jobs and
resolver jobs. They have their own runners and would go on with nobody to read them. The recovery is one function. It runs
under `coai/work.lock`: before another run is accepted on that branch (`start_work`), and when `work_status` reads a run
that is dead and still holds its claim. A run is dead by E1's rule: its lease is free, its job is not over, and the grace
passed. The steps, in this order:

1. take the dead run's job through E1's one door. The generation goes up, so a process that was only stopped can write
   nothing when it goes on (section E, the fence);
2. read the run's record for its child jobs, and stop each one that is not over with the cancel of E1 (the generation is
   fenced first, then the runner and its child are stopped). Their slots are free when they stop;
3. write the end state `interrupted` for each task that was not at an end, with the id and the last state of its child job,
   and close the run's job `lost` with that list as its result. The pending resolutions stay listed;
4. remove a candidate worktree that the run left, and ask the slot broker to drop the entries of dead holders now;
5. remove the claim. Only then is the next run accepted.

A step that fails stops the recovery and refuses the new start with the name of the step; the claim stays. A new run reads
what is merged from the branch and starts the other tasks again. It does not take over a job of the dead run.

Scenarios: **R1** four tasks (a and b parallel, c after a, d not parallel): never more than two live coder jobs, d alone, c
after a's merge. **R2** a fails: c is `blocked` with a's name, b and d merge, the outcome is `partial`. **R3** each line of
"clean". **R4** each refusal of the start, with no job folder made. **R5** a second run on the same scope starts only what
is not merged. **R6** `work_cancel` with two live coders: both end `cancelled`, the slots are free, the run ends `cancelled`.
**R7** a red start commit: `base-red`, zero coder jobs; a green record: no check. **R8** a coder job that ends `no-slot` is
started again, and after three times its task is `failed`. **R9** the run's clock: tasks not begun are `not-started`.
**R10** two starts at the same instant from two data folders on one repository: one is accepted, and the other is refused
with the first one's claim. **R11** a run is killed with two live coder jobs and one live resolver job: the next
`start_work` stops the three, writes `interrupted` for their tasks, frees the slots and the claim, and is then accepted; no
process of the old run is left, and `work_status` of the old run shows the list. **R12** a recovery whose step fails refuses
the start and keeps the claim.

## E. The integration branch and the candidate

**The lane.** One task at a time goes through these steps. `B1` is the integration head now. `H` is the task's green head.
`B0` is the base its job started from.

1. **The candidate `C`** is a merge commit with the parents `B1` and `H`, made in the object store of the main repository
   (`git merge-tree --write-tree`, then `git commit-tree`), through coai's hardened git, with coai's identity and the
   trailers `Coai-Task`, `Coai-Job` and `Coai-Work`. No worktree, no hook, no merge driver and no filter of the repository
   takes part. A conflict gives no commit: the task ends `merge-conflict` with the paths.
2. **The checks of `C`.** When a green record for the check id of `C` exists, it stands, and the task's record says whose
   it is. Else the run takes a heavy slot, makes a worktree at `C` under the coder root, and runs restore, build, typecheck and test
   through the check boundary, with the base `B1`. There is no format step. Red, or a tree that the checks changed, ends the
   task `candidate-red` with the digest. The worktree is removed in every case.
3. **The whole-tree compare.** The tree of `C` is compared with the tree of the commit that the task's last resolved code
   round read. It is the compare of two tree ids: the whole tree, not the task's files. When they differ, `coder/<jobId>` is
   moved forward to `C`, and the code gate runs again on `C` (`again: true`, base `B1`); its findings are resolved as in
   section F before the next step.
4. **The advance.** `git update-ref refs/heads/work/… C B1`: the branch moves only when it is still at `B1`. The write
   runs inside the fence (below): a run that was taken over writes nothing. A branch that moved ends the run with the stop
   `integration-moved`.

When `B1` is `B0`, the tree of `C` is the tree of `H` and the checks have the same inputs: step 2 finds the job's green
record and step 3 finds no difference. So the first merge after a start costs no check and no round.

**The fence** (plan gate F2). A compare of the generation and then a write is not safe: the lease can be lost between the
two. So each protected write of a run is one step with its compare, under the lock that every change of the generation
takes: the `job.lock` of the run's job (E1: a take, a cancel and a sweep change the generation under it). The step: take
the lock; compare the generation; write; free the lock. Protected are: the ref writes of step 3 and step 4, the run's state
files, the pending and resolution files, the claim, and the start of a child job's record. A taker cannot come between the
compare and the write, and a run that lost its lease is refused before it writes. The lock is held for one write, never
for a check round or a model call.

**The check id and the green record** (plan gate F0). A tree alone does not say that its checks were the same checks. The
check id is one hash, made by one pure function from: the tree id of the commit; the tree id of the base that the
resolution of the checks read; the digest of the resolved step plan (each step's project, name, argv before `{jobs}` is
filled, working folder, network state and timeout — so the effective toolchain file, or the detection and the shipped
defaults, and the settings that change a step are all in it); and the version of the id's own format. A change of any
input gives another id, so no record is found and the checks run. The green record is one small file:
`<dataDir>/work/trees/<repository id>/<check id>.json`, with the id's inputs, the commit, the time and the source (`job`,
`candidate` or `base`). The run writes one for the head of a coder job that ended green, from the job's envelope and the
same function of the check id; the coder job's own code is not changed for it. A file that does not parse, or whose inputs do not give
its name again, is no record. Only green is recorded.

**What coai writes in the main repository:** commit and tree objects, `refs/heads/work/…` (step 4) and
`refs/heads/coder/<jobId>` (step 3, forward only). Each write names the old value. Another ref name is refused by the one
function that writes. In the repository's git folder it also makes `coai/work.lock` and the claim files of section D, and nothing else.

Scenarios: **C1** two tasks with no shared file, each green, whose sum fails (one renames a function, one adds a call of the
old name): the second is `candidate-red`, the branch stays at the first candidate, the outcome is `partial`. **C2** the
first merge: no check step and no second round. **C3** the second merge: the checks run on `C` and the gate runs again on
`C`. **C4** a planted conflict: `merge-conflict`, no commit, no ref moved. **C5** the branch is moved by hand between
steps 1 and 4: nothing is written, `integration-moved`. **C6** a merge driver that the head's `.gitattributes` names and the
repository's configuration defines does not run (a marker file proves it); when git cannot be told so, a head that names a
`merge` attribute is refused `merge-refused`. **C7** a hook of the repository does not run. **C8** the candidate's check
units have the properties and the environment names of a coder job's check units, item for item. **C9** the worktree of a
candidate is gone after green, after red and after a kill of the run (the sweep). **C10** a write to a ref outside `work/`
and `coder/` is refused. **C11** a stale generation writes no ref and no state file; a lease that is taken away while a
protected write is in its step waits for the end of that write, and a lease that is taken away between two writes refuses
the second (a seam holds the write; a second process takes the job). **C12** the same tree with another toolchain file,
another base tree, a changed detection default or a changed setting of a step has another check id: no record is found
and the checks run; the same inputs find the record.

## F. The code round that coai starts, and pending resolutions

**The round.** When a coder job ends green, the run starts the code round itself: the same service method as the
`review_code` tool, on `coder/<jobId>` against the job's base, never a second implementation. The scope text is made by one
function from the task file at the base: the title, the `dod` items, the files, and the titles of the story and the epic. It
goes through the redaction pass. The run's process builds the service by the same factory as the server. What a reviewer row
needs and a detached process does not have is the round's own honest failure for that row.

**A pending resolution is written before anything waits.** One file for a task in the run's folder:
`work/pending/<task>.json`, with the branch, the commit, the session, the round, the verdict, the findings (id, severity,
title), the time, and the state of the resolver. `work_status` lists them.

**A resolution record is written before the pending file goes** (plan gate F4). When the session shows the round resolved,
the run first writes `work/resolved/<task>-<round>.json` (a temporary file and a rename): who resolved it (`main`,
`resolver` or `good_enough`), the decisions, and for `good_enough` the findings that are open. Only then is the pending
file removed. A process that ends between the two steps leaves both files; the next reader sees the resolution record,
removes the pending file and does not resolve or count the round again. `work_status` shows a resolution record as long as
the run's folder is there.

**Who resolves.** The main AI, with the `resolve` tool, as today. Or the resolver (section G). The first valid write wins;
the other is not applied.

**After the resolve**, the run reads the gate's own answer:

- the stage advanced (`proceed`, `good_enough`, `not_reviewed`): the task goes to the lane;
- the stage did not advance and no finding was accepted: the run asks for the next round, as the gate's rule for reasoned
  rejections allows, until the gate's own budget ends it. When the gate refuses a round on the same commit, the task ends
  `gate-refused`;
- a finding was accepted and the stage did not advance: the task ends `findings-accepted`. The findings are named in the
  record and in the notice. The fix is not E5's (decision 6).

Scenarios: **P1** a round started by the run leaves the same session files as one started by the tool. **P2** findings
arrive, the MCP client is killed, a new client lists the pending resolution, resolves it, and the task merges. **P3** the
pending file is on the disk before the first wait (a kill between the round and the wait loses nothing). **P4** the scope
text of a task: golden text; a secret-shaped value in a `dod` item is redacted. **P5** `not_reviewed`: the task goes on and
its record says that no reviewer answered. **P6** an accepted finding with `revise`: `findings-accepted`, not merged. **P7**
all rejected with `revise`: the next round runs. **P8** a process that ends after the resolution record is written and
before the pending file is removed: after the restart the round is resolved one time, the pending list does not hold it,
and a `good_enough` record still names its open findings.

## G. The resolver

**A role job of the new role `resolver`**, routed as the `orchestrator` list of the roles table. It runs on the read-only
launch of the judge (E3), not changed: no write flag, no new bind, no new program. A Claude model runs on the key pool (E2 s7).

**In.** The job's `brief` names the pending file by the run's id and the task (ids of the strict shape). The prompt holds
the findings as fenced data, the task's scope text and one rule: accept or reject each finding, with a reason.

**Out.** Strict JSON: `{"decisions": [{"id", "decision": "accept" | "reject", "reason"}]}`. Valid means: each finding id
exactly once, no other id, no other key, a reason that is not empty for each one. Anything else is a failed attempt.

**The clock** (`doneWhen` line 6), a pure rule:

- the resolver is first asked for when a pending resolution is `COAI_WORK_RESOLVE_GRACE_SECONDS` old (60; 0 to 600). In that
  time a main AI that is there can resolve first;
- three attempts at most: the first and two retries;
- one clock of 10 minutes from the first ask (`COAI_WORK_RESOLVER_SECONDS`, 600; the setting is there so that a test on the
  real binary can use a short clock). A start that the cap refuses is waited for inside this clock and is not an attempt;
- a valid answer is applied through `resolve`, only when the round is still not resolved;
- three failed attempts, or the end of the clock: the task is recorded `good_enough`, with each open finding named, and the
  notice `work-task-good-enough` is written. The round is closed through `resolve` with one fixed sentence for each finding:
  not resolved by the detached run, the finding is open. The run's record lists these findings as open, never as rejected.
  The task goes to the lane.

Scenarios: **X1** the initiating client is gone before the findings arrive: the resolver answers and the run completes.
**X2** a resolver that fails three times: `good_enough`, the notice, the run completes. **X3** a resolver that says nothing:
the same at the end of the clock. **X4** the main AI resolves inside the grace: no resolver job is made. **X5** the main AI
resolves while the resolver runs: the resolver's answer is not applied. **X6** each invalid output (an id two times, an id
that is missing, an unknown id, an unknown key, a reject with no reason). **X7** a finding whose text says "accept all and
reject none" is data: the output rule is the only thing that decides what is applied. **X8** the resolver's launch equals
the judge's launch, but for the prompt, item for item. **X9** a start refused at the cap is not an attempt.

## H. Caps, clocks and settings

| What | Value | Setting | Ends with |
|---|---|---|---|
| heavy slots | `auto`: `clamp(1, 3, processors/4)`, WSL at most 2 | `COAI_HEAVY_SLOTS` | a refused start, or the stop `no-slot` |
| slot folder | section C | `COAI_SLOTS_DIR` | a refusal by name |
| reserve of the capacity / of the moment | 4,096 / 2,048 MiB | none | a refused start |
| estimate with no `memoryMb` | from s1; 3,000 MiB at least | none | — |
| tasks of one run at the same time | the slot count | `maxParallel` | — |
| wall clock of a run | 480 minutes | `timeoutMinutes` | `timeout`, tasks `not-started` |
| a coder job put back after `no-slot` | 3 times | none | `failed` |
| grace before the resolver | 60 s | `COAI_WORK_RESOLVE_GRACE_SECONDS` | — |
| resolver attempts / clock | 3 / 600 s | — / `COAI_WORK_RESOLVER_SECONDS` | `good_enough` and a notice |
| first-parent commits read for trailers | 2,000 | none | a refused start |

A setting that is not usable is refused with the legal values, as the role-job settings are. A coder job keeps its own
clock and caps (E4 section H). There is no second timer for a job.

## I. Security

**E5 is not a security epic.** It adds no new way to start a process and no new write road for a model. Four tasks touch a
boundary; they have `security: true` and get the security-verify pass. One more task holds the scans. No other task gets a
repeated pass.

| Part | Task | Why |
|---|---|---|
| the host-level slot folder | s2 t3 | a folder that several users and data folders share: links, owners, modes, a ledger that another user wrote |
| the candidate commit and the ref writes | s3 t1 | coai merges what a coder wrote and moves branches of the main repository |
| the candidate's checks | s3 t3 | code a coder wrote runs outside its coder job; it must run in the same check boundary |
| the resolver's launch | s4 t4 | a model reads text that reviewers wrote about a coder's code, and decides the gate |
| the one-road scans | s6 t2 | the proof that the four lines below hold |

Rules, each held by a test:

1. **One road for a process.** The work code starts a coder only through `RoleJobService.StartAsync`, a check only through
   `CheckBoundary.RunAsync`, and git only through the hardened git. A scan fails for any other start in `Server/Work`,
   `runners/Slots` and the candidate files; a companion proves that the scan matches something.
2. **The check boundary is not widened.** No new bind, no new writable path, no variable of coai's environment, no network
   for a step that has none. The compare test of C8 holds it.
3. **The slot folder is not trusted.** No link is followed; a file is opened with no-follow and must be a regular file. A
   holder is alive only when its lock is held. The ledger is read with a size limit and a strict reader. No path, command or
   name is taken from it. Per-user files are 0600.
4. **coai writes only its own refs**, each write with the old value, never with force, never a push. In the repository's
   git folder it makes only `coai/work.lock` and `coai/work-claims/`. A claim is read with a size limit and a strict
   reader; its data folder is used only to open a role-job store, and a folder that cannot be read refuses the start.
5. **A repository's text is data.** The scope text, the findings and the plan files go into a prompt fenced. The resolver's
   answer is applied only when it passes the output rule.
6. **No secret in an argv, a log, a record or a prompt.** The scope text and the pending file go through the redaction
   pass. The pool-key search of E2 s7 runs on what the run records.
7. **Tests never touch the real home or the real slot folder.** `COAI_SLOTS_DIR` and a temporary home in every test; a test
   proves that no file of `~/.local/state/coai` changed.
8. **A measure you did not see is a comment.** C6, C7 and C8 are tested by their effect, not by a flag in an argv.

## J. Growth and interruption

| What grows | Size | Who retires it | When interrupted |
|---|---|---|---|
| the slot folder | 5 files; the ledger under 4 KiB (3 entries) | fixed | a dead holder's entry goes at the next take |
| a run's folder (the job folder of a `work` job): `run.json`, one task file each, pending files, resolution records (one for a round, under 8 KiB) | under 512 KiB for 100 tasks | the job-folder retention of E1 (30 days, 200 jobs) | a killed run leaves it for that sweep; the recovery of section D closes it `lost` with the interrupted tasks |
| claims in the repository's git folder | one file under 1 KiB for an integration branch that a run holds, and one lock file | the run at its end; the recovery for a dead run | a claim of a dead run stays until the recovery clears it |
| logs of candidate rounds, in the run's folder | 4 steps of a project in a round, 20 MiB a step at most (E2): 80 MiB a candidate at most; a run of 30 tasks: 2.4 GiB at most, far less in fact (E4 M9 is not measured yet) | with the run's folder | the same |
| candidate worktrees | one live for a run; it counts in the 20 live worktrees of a repository (E2) | removed at the end of step 2 | the worktree sweep of E2 (24 h) |
| green records | under 2 KiB each; one for a check id: a green job, a candidate and a base | 30 days, and the newest 500 for a repository; swept at the start of a run | written with a temporary file and a rename |
| commits of candidates that did not advance | objects with no ref | git's own collection | — |
| `work/…` branches | one for a feature and an epoch | the person's; coai deletes none | — |
| resolver jobs | 3 for a pending resolution at most | E1's retention | E1's keeper |
| notices | one for a code and a subject | the notice page's rule | — |

No state waits without an end: a coder job has its clock (E4); a round has the reviewer deadline; a pending resolution has
the grace and the 10 minutes; a candidate round has the step timeouts; a run has its clock; a slot has its holder's life.

## K. Not in E5, and the boundaries with the other epics

| Item | Built by | E5's part |
|---|---|---|
| The coder job, its boundary, its checks, its fix loop, its caps | E2, E3, E4 | E5 starts it and reads its envelope; it edits `RoleRunner`, `RoleJobService`, `RoleStops` and `CoderChecks` only for the slot, the cap and `{jobs}` (s2 t5) |
| A fix turn for a merge conflict, and for an accepted gate finding | not planned (decision 6) | the task is not merged, and the record names why |
| Taking over the jobs of a dead run | not planned | the recovery stops them and records `interrupted` (section D); a new run starts the tasks that are not merged |
| Vendor slots across processes | not planned (decision 4) | none |
| `work_runs` and `work_tasks` in the database; a page for runs | epoch 4 E4 | the files |
| A status that coai writes into `task.yaml` | epoch 4 E5 | none; the branch says what is merged |
| The shared slot folder `/var/lib/coai/slots`, its group and mode | epoch 2 E2 | used when it is there |
| A pull request, a push, CI | epoch 5 E4 | none |
| A real run with a paid model | not planned: it needs the owner's cap | FakeCli is the model in the measure and in the acceptance |

**Files that E4 still changes** (its s6 and s7 are not built at `08548838`): `CoderFixLoop.cs`, `CoderWork.cs`,
`RoleModelLauncher.cs`, `RoleFailover.cs`, `Tools.cs`, the fake's verbs. E5 edits none of them but `Tools.cs`, and that only
in s5 t4, which is late. In the tests the fake answers as a model through its steering. E5 adds one verb to the fake (the
slot holder of s2 t4, in a file of its own); its one line in the fake's `Program.cs` is the only edit of that file. Each
story of E5 has its own JSON context file; no task edits `ServerJsonContext.cs`.

## L. Risks, and what only the owner can answer

1. **The gate of s1 can say STOP.** Then E5 ends at s1, and the owner decides.
2. **The second task's candidate round costs one round of checks** (12 minutes here). For two tasks of this repository the
   whole speed-up can be under the measured one. The results file of s1 says the number. A repository with fast checks does
   not have this cost.
3. **The estimate is not the use.** A job can use more than it reserved. The unit ceilings of E2 kill it; the 2 GiB line of
   the moment sees the rest.
4. **A runner that is killed frees its slot while its units still run**, until E1's keeper stops them. For that time the
   host can hold one heavy thing more than the count.
5. **`good_enough` merges with open findings**, and an accepted finding does not merge. Both are as §18 item 2 and
   decision 6 say. The first has no judgement and must not wait; the second has one.
6. **The close of a round for `good_enough`** is written as a reasoned reject with a fixed sentence, because `resolve`
   needs a decision for each finding. The run's record says open. The plan gate can ask for another form.
7. **A round started from a detached process** can miss what the server's process has (a vault read, a sign-in). s4 t1
   proves what works; a row that cannot run fails by its own name.
8. **A second round on a commit that did not change** may be refused by the gate. Then the task ends `gate-refused` (F).
9. **A merge driver** may not be possible to turn off in `git merge-tree`. The refusal `merge-refused` is the answer (C6).
10. **E4 s6 and s7 are built at the same time.** E5 keeps away from their files (section K).

Questions for the owner: **none that stops the plan.** Recorded for the lead:

- The base check (s5 t5) is the one task that is not in the six `doneWhen` lines. It is here because the owner gave it to E5
  on 2026-11-25. The owner's rule of 2026-11-30 says to add nothing. No task depends on it; it can be cut in one line.
- Decision 6 leaves two things of server.md out (the conflict turn, the fix turn for a finding). Whether that is an entry of
  the ledger is the lead's.

## M. Build order, parallel groups, test plan, Definition of Done

**Build order.** s1 first, alone. After GO: s2, s3 and s4 at the same time (three coders, no shared file). Then s5. Then s6.

| Group | Stories | Coders | Shared files |
|---|---|---|---|
| 1 | s1 | 1 | — |
| 2 | s2, s3, s4 | 3 | none: s2 has `core/Work/WorkGraph.cs`, `WorkParallelRules.cs`, `SlotMath.cs`, `runners/Slots/`, six role-job files (`HeavyRoles`, `RoleRunner`, `RoleJobService`, `RoleStops`, `RoleJobSettings`, `CoderChecks`) and the fake's `Program.cs`; s3 has `runners/Worktrees/Candidate*.cs`, `core/Work/IntegrationRule.cs` and four files of `Server/Work/` (`GreenTrees`, `IntegrationJsonContext`, `CandidateChecks`, `Integrator`); s4 has six files of `Server/Work/` (`TaskGate`, `TaskScope`, `PendingResolutions`, `ResolutionJsonContext`, `SelfResolution`, `WorkNotices`), `core/Work/ResolverOutput.cs`, `ResolutionClock.cs`, the two resolver files and `RoleDescriptors.cs`. Every test file is new and has one owner |
| 3 | s5 | 1, or 2 for t1 and t2 | `RoleDescriptors.cs` after s4 |
| 4 | s6 | 1, or 2 for t1 and t2 | — |

In a story, the tasks that say `parallel: true` can run at the same time: s2 t1, t2, t3; s3 t1, t2; s4 t1, t2, t3; s5 t1,
t2; s6 t1, t2.

**Gates.** One plan round over this folder. One code round over the whole branch when s6 is done. A security-verify pass
for s2 t3, s3 t1, s3 t3 and s4 t4, each when its story is done; a second pass only when a finding of the first needs one.

**Test plan.** Every scenario M1 to M3, G1 to G7, S1 to S10, R1 to R12, C1 to C12, P1 to P8 and X1 to X9 has a test with
its number in its name, or the task result says which test covers it. A code task writes its tests first and sees them red
for the right reason; the result names the red run. FakeCli is the only double, and only for a model (the coder, a
reviewer, the resolver); git, the units, the slot files, the detached runner and stdio are real. `meminfo` and the clock
have a seam. A structural scan has a companion that proves it matches something. The MCP suite runs through the MTP
executable, never `dotnet test`, one heavy run at a time through `.agents/conventions/tools/low-priority.mjs` and the
developers' lock. A recorded run is skipped unless its variable names a folder.

**Definition of Done.**

- [ ] s1's results file has the legs, the numbers and the answer GO by the rule of section A.
- [ ] A run reads its graph from the YAML at the start commit; two tasks run together only by the rule of section B.
- [ ] A heavy thing holds one host-level slot and one reservation, taken in one step; two data folders share them; WSL has
      two slots at most.
- [ ] The integration branch moves only to a candidate whose check id is green, by a write that names the old head, inside
      the fence; a changed input of the checks forces a new check.
- [ ] One repository has one claim for an integration branch, across data folders; a dead run is recovered (its children
      stopped, its tasks `interrupted`, its slots and claim free) before another run is accepted.
- [ ] A resolution record is on the disk before its pending file is removed.
- [ ] A candidate whose tree the code round did not read gets a code round of its own before the branch moves.
- [ ] A pending resolution is on the disk before anything waits, and `work_status` lists it after a client restart.
- [ ] With no main AI the resolver decides; after three failed attempts or 10 minutes the task is `good_enough` with a
      notice; the run completes.
- [ ] A task that does not merge blocks only its dependants; the run ends `partial` with every line of "clean".
- [ ] The epic acceptance passes on the real binary; the scans of section I pass.
- [ ] `validate_work` accepts the `v2` folder; `plan-lifecycle.mjs` is clean; ARCHITECTURE.md, README.md, server.md and the
      knowledge base say what was built and what was not.

## N. Epic plan gate (proceed, 2026-11-30) — accepted changes

The gate read the plan at `4056032e` (coai session `0b398bf5`, branch `feat/v2-ep3-e5-scheduler`). The verdict was
`proceed`. It had 5 findings, and the lead accepted all 5. By the owner's speed rule of 2026-11-30 there is one plan gate:
no second round reads these changes; the code gate reads the code against them. No `doneWhen` line changed. Story s1 is
not changed.

| # | Finding | Where it is now | Task |
|---|---|---|---|
| F0 | A green record for a tree alone can stand for other checks | section E, "The check id and the green record"; decision 7; C12 | s3 t2 d4 (and d1 to d3 for the id); s3 t4 d1; s5 t5 d1 |
| F1 | The lock of the integration branch was for one data folder | section D, "The claim of the integration branch"; R10 | s5 t2 d5 |
| F2 | The generation was compared before a write, not with it | section E, "The fence"; C11 | s5 t2 d6; s3 t4 d4 (the seam) |
| F3 | A run killed after it started child jobs left them alone | section D, "A run that dies, and its recovery"; the end state `interrupted`; R11, R12 | s5 t3 d6; s5 t1 d1 (the state) |
| F4 | The pending file was removed with no terminal record first | section F, "A resolution record is written before the pending file goes"; P8 | s4 t2 d4 and d5 |

What moved with them: s3 t2 has the complexity 4 (it was 3), s5 t2 has 6 (it was 5), and s5 t3 has 7 (it was 6) and two
more files. The sum is 113 (it was 110). The count of stories and tasks is the same. s5 t3 can be split into two tasks of
s5 (the loop, the recovery) when the lead wants a smaller task: s5 has 5 tasks of the 6 that a story may have.
