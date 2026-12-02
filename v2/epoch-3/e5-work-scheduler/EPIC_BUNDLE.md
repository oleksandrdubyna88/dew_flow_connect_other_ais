# coai v2 — epoch 3, epic E5 (parallel work scheduler) — epic plan for the gate (generated)

Parent plan: v2/PLAN.md; architecture: v2/architecture/server.md (§2, §9, §10, §15 risks 6 and 9, §16 rows 1, 4, 5 and 7, §17 item 4, §18 items 2 and 3, §22 item 2, §23). Built on epoch-3 E2 (the coder as a role job, the check boundary, the claude key pool), E3 (the read-only roles, the plan round over a folder) and E4 (detection, the fix loop, the job lease with a generation). The full spec is SPEC.md in the same folder; its digest is below, before the YAML files. This is the plan AFTER the plan gate of 2026-11-30 (coai session 0b398bf5 at 4056032e, proceed, 5 findings accepted: SPEC section N, and the last paragraph of this digest). No second plan round reads it: the owner's rule is one plan gate. The owner's speed rules of 2026-11-30 hold: one plan gate and one code gate for the epic, the security-verify pass only for the tasks that touch a boundary, and the scope is the six `doneWhen` lines.

| Story | Tasks | Complexity sum | Depends on |
|---|---|---|---|
| s1-two-parallel-measure | 1 | 5 | — |
| s2-graph-and-slots (cornerstone) | 5 | 25 | s1-two-parallel-measure |
| s3-candidate-merge (cornerstone) | 4 | 21 | s1-two-parallel-measure |
| s4-gate-and-resolver | 5 | 25 | s1-two-parallel-measure |
| s5-work-run | 5 | 25 | s2-graph-and-slots, s3-candidate-merge, s4-gate-and-resolver |
| s6-proof | 3 | 12 | s5-work-run |
| **Total** | 23 | 113 | |

**Parallel groups.** Group 1: s1, alone (the gate). Group 2: s2, s3 and s4 at the same time, three coders, no shared file. Group 3: s5. Group 4: s6. Inside a story the `parallel: true` tasks can run together: s2 t1, t2, t3; s3 t1, t2; s4 t1, t2, t3; s5 t1, t2; s6 t1, t2.

**Security.** E5 is not a security epic. Five tasks have `security: true`: s2 t3 (the host-level slot folder), s3 t1 (the candidate commit and the ref writes), s3 t3 (the candidate's checks in the check boundary), s4 t4 (the resolver's launch), s6 t2 (the scans). The security-verify pass is for the first four, one pass each.

## Spec digest (the full spec is SPEC.md beside this file; its section letters are used here and in the task files)

**Goal.** coai runs the tasks of a plan by itself: the order from the YAML, two tasks at the same time when the host has the room, a check of each merge before the integration branch moves, a code gate that coai starts and resolves when no main AI is there, and a clean end when a part cannot be done.

**Today** (`feat/v2-ep3-e4-plan` `08548838`). One coder job is one role job with a detached runner, a lease with a generation, a heartbeat and a cancel. The cap `COAI_ROLE_JOBS_MAX` (3, and 2 on WSL) is for one data folder; a start at the cap is refused. `{jobs}` is the constant 2. `memoryMb` of the toolchain file is read by nothing. The main AI calls `review_code` and `resolve`; a `coder/<jobId>` branch inherits its feature's plan round. The plan's edges and the parallel proof exist in the validator. The scout and the judge are read-only roles with strict JSON; the `orchestrator` list of the roles table is used by no role job. One round of checks of this repository in a unit is about 12 minutes. This machine: WSL 2, 14 processors, 15.6 GiB, 4 GiB swap.

**Decisions that change server.md.** (1) A run is a role job of the new role `work`; no `--work-run` mode and no `work_runs` / `work_tasks` tables; the job's files are the authority. (2) `start_work` takes one `scopeFile` (an `epoch.yaml`, `epic.yaml`, `story.yaml` or `task.yaml`). (3) The slot count comes from the processors; the memory decides by the reservation, one rule. (4) Only heavy slots are host-level; the reviewer caps stay for each process. (5) No unit property changes. (6) No fix turn for a merge conflict and none for an accepted gate finding: such a task is not merged, blocks only its dependants, and the run ends `partial`. (7) A check result belongs to a tree and to the inputs of its checks (the check id): a candidate with a green check id runs no step again. (8) The first gate round runs on the task's head; the round on the candidate runs only when the trees differ. (9) `COAI_ROLE_JOBS_MAX` no longer counts a coder or a run.

**A. Story 1, the measure gate.** Two real coder jobs through `start_role` on the built binary, FakeCli as the model, a scratch clone of this repository with its own toolchain file; each turn adds one source file, so restore, build and the whole test executable run. No paid call. Serial leg: A then B. Parallel leg: A and B together. The speed-up is `T(S) / T(P)`. A sampler reads `MemAvailable`, `SwapFree` and `oom_kill`. "Inside the WSL limit" in a parallel leg: the lowest `MemAvailable` is 3,584 MiB or more (the 2 GiB reserve and 2 × 768 MiB for the two real CLI processes that FakeCli replaces; three real ones had 473 to 546 MiB), `SwapFree` falls by 256 MiB at most, `oom_kill` does not change and no step ends by its memory ceiling. After one pair: GO at a speed-up of 1.45 or more with 4,608 MiB or more; STOP under 1.15 or on a memory line; else a second pair, and GO only when `min(T(S)) / max(T(P))` is 1.30 or more and the memory lines hold in both parallel legs. A void leg (under 8 GiB at its start, a job not green, another heavy build beside it) decides nothing. On STOP no other story is built and the lead takes it to the owner. The results file says what the measure does not show: no model time (so it is a lower bound), one repository, one machine, and not the second task's candidate round. It also sets the default memory estimate of a job.

**B. The graph.** `WorkGraph` is pure: the tasks of a scope; edges from `WorkDependencyRules.Check` (a `dependsOn` of a story or an epic is an edge to each of its tasks); ready tasks by the longest remaining path, then complexity, then id. Two tasks run together only when both say `parallel: true`, no path joins them and their `files` do not overlap (the validator's own overlap function, also across stories). A `parallel: false` task runs alone. An outside dependency that is not merged blocks, with its name.

**C. Slots and the reservation.** One folder for the host, never for a data folder: `COAI_SLOTS_DIR`, else `/var/lib/coai/slots` when it is there (made by epoch 2 E2), else `~/.local/state/coai/slots`. Files: `heavy-0` to `heavy-2`, `slots.lock`, `reservations.json`. `COAI_HEAVY_SLOTS` is `auto` (`clamp(1, 3, processors / 4)`) or 1 to 3; on WSL 2 at most, and a higher number is refused. A holder keeps a slot file with `flock` for its life: the runner of a coder job, or a run for a round of checks it makes. One step under `slots.lock`: drop the entries of dead holders, take a free slot file, test the memory, write the entry. The memory test: the sum of the live reservations plus the estimate is not above the capacity (`MemAvailable − 4,096 MiB`, read when the ledger was empty); and the estimate is not above `MemAvailable now − 2,048 MiB`. The estimate of a coder job is the largest `memoryMb` of its projects (a default from s1, 3,000 at least) plus 1,024. `{jobs}` is 4 for a holder alone, else 2. `start_role` looks first and refuses with the holders named; the runner takes the slot; a race ends the job `no-slot` after 30 s with no model call.

**D. The run.** Tools: `start_work(repoPath, scopeFile, maxParallel?, timeoutMinutes?)`, `work_status(workId, maxSeconds)`, `work_cancel(workId)`. The start refuses before a job is made: a scope file that is no node of a plan, a plan that is not valid at the start commit, a task that the approved plan does not bind, an integration branch that is checked out, another live run on that branch from any data folder. The claim of a branch is one for the repository: a lock and a claim file in the repository's common git folder, taken in one step before the job is made. The integration branch is `work/<feature id>/<epoch id>`, made at `HEAD` when it is not there; the start commit is its head and the plan is read from it. What is merged is read from the trailers `Coai-Task` of coai's merge commits. The base check (the owner's answer of 2026-11-25 to question 5 of the E4 spec): with no green record for the start commit's tree the run checks it one time; red ends the run `base-red` with zero coder jobs. The loop starts coder jobs through `RoleJobService.StartAsync` with the integration head as the base. End states of a task: `merged`, `failed`, `blocked`, `merge-conflict`, `candidate-red`, `findings-accepted`, `gate-refused`, `not-started`, `interrupted`. A run that was killed is recovered before another run is accepted: its child jobs are stopped by the cancel of E1, its tasks get `interrupted`, its slots and its claim are freed. A task that does not merge blocks only its dependants. Outcomes: `done`, `partial`, `cancelled`, `timeout`. Clean means: one end state and a reason for each task; the branch at the last candidate that passed; no live job, slot, worktree or lock of the run; open pending resolutions still listed; `result.json` and one notice; the same answer for a new client.

**E. The candidate.** One task at a time in the lane. (1) `C` is a merge commit of the integration head `B1` and the task's green head `H`, made in the object store (`git merge-tree --write-tree`, `git commit-tree`) by the hardened git, with trailers; no worktree, hook, merge driver or filter of the repository takes part; a conflict ends the task `merge-conflict`. (2) The checks of `C`: a green record for its check id stands; else a heavy slot, a worktree at `C`, and restore, build, typecheck and test through the check boundary; red ends the task `candidate-red`. (3) The whole-tree compare: the tree id of `C` against the tree id of the commit that the task's last resolved code round read; when they differ, `coder/<jobId>` is moved forward to `C` and the code gate runs again on `C` (`again: true`). (4) The advance: `git update-ref` with `B1` as the old value, inside the fence: the compare of the run's generation and each protected write are one step under the lock that every change of the generation takes. When `B1` is the job's base, the tree of `C` is the tree of `H`: no check and no round. Green records: one small file for a check id (the tree, the base tree and the digest of the resolved step plan) in the data folder, 30 days and the newest 500 for a repository. coai writes only `refs/heads/work/…` and `refs/heads/coder/<jobId>` (forward), through one function.

**F. The code round and pending resolutions.** The run starts the code round through the same service method as the `review_code` tool. The scope text comes from the task file at the base and goes through the redaction pass. A pending resolution is one file in the run's folder, written before anything waits, listed by `work_status`, closed with who resolved it (`main`, `resolver`, `good_enough`): a resolution record is written first, and only then is the pending file removed. After a resolve: the stage advanced → the lane; not advanced and nothing accepted → the next round, by the gate's own budget (a refused round on the same commit ends `gate-refused`); a finding accepted and not advanced → `findings-accepted`, not merged.

**G. The resolver.** A role job of the new role `resolver`, routed as the `orchestrator` list, on the judge's read-only launch, not changed. The prompt has the findings as fenced data, the scope text and one rule. The output is strict JSON: one decision and one reason for each finding id, nothing else. The clock: the first ask after a grace of 60 s (a main AI that is there can resolve first), three attempts at most, 10 minutes from the first ask; then the task is recorded `good_enough` with the open findings named and the notice `work-task-good-enough`; the round is closed through `resolve` with one fixed sentence for each finding, and the run's record lists them as open.

**I. Security rules.** One road for a process (`RoleJobService.StartAsync`, `CheckBoundary.RunAsync`, the hardened git), held by a scan. The check boundary is not widened; the candidate's units equal a coder job's check units. The slot folder is not trusted: no link followed, a strict ledger reader, a holder is alive only by its lock. coai writes only its own refs, with the old value, never with force, never a push. A repository's text is data in a prompt. No secret in an argv, a log, a record or a prompt. Tests never touch the real home or the real slot folder. A measure that was not seen is a comment.

**J. Growth.** The slot folder is 5 fixed files. A run's folder is a job folder (E1's retention: 30 days, 200 jobs); candidate logs are 80 MiB a candidate at most. One live candidate worktree for a run, removed after its round; the worktree sweep of E2 finds a stranded one. Green records: 30 days and 500 for a repository. Candidate commits that did not advance have no ref. No state waits without an end.

**K. Not in E5.** A fix turn for a conflict or for an accepted finding; taking over the jobs of a dead run; vendor slots across processes; database tables and a page for runs (epoch 4); a status that coai writes into `task.yaml` (epoch 4 E5); the shared slot folder's install (epoch 2 E2); a pull request, a push, CI (epoch 5 E4); a real run with a paid model.

**L. Risks.** The gate of s1 can say STOP. The second task's candidate round costs one round of checks (12 minutes here), so the whole speed-up of two tasks of this repository can be under the measured one. An estimate is not the use; the unit ceilings of E2 kill a job that goes over. `good_enough` merges with open findings, and an accepted finding does not merge. The close of a round for `good_enough` is a reasoned reject with a fixed sentence, because `resolve` needs a decision for each finding. A round from a detached process can miss what the server's process has; s4 t1 proves what works. No owner question stops the plan. For the lead: the base check (s5 t5) is the one task outside the six `doneWhen` lines (the owner gave it to E5 on 2026-11-25), and decision 6 leaves two things of server.md out.

**M. Gates and tests.** One plan round, one code round at the end, a security-verify pass for s2 t3, s3 t1, s3 t3 and s4 t4. Every scenario (M1 to M3, G1 to G7, S1 to S10, R1 to R12, C1 to C12, P1 to P8, X1 to X9) has a test with its number in its name. A code task writes its tests first and sees them red. FakeCli is the only double, and only for a model.


**N. Plan gate (proceed, 2026-11-30, coai session 0b398bf5, 5 findings, all accepted).** F0: a green record is for a check id, not for a tree alone; a changed input of the checks forces a new check (section E; s3 t2 d1 to d4, s3 t4 d1, s5 t5 d1; scenario C12). F1: the claim of the integration branch is one for the repository, in its common git folder, taken in one step before a run is accepted; two starts from two data folders give one run (section D; s5 t2 d5; R10). F2: the compare of the generation and each protected write are one step under one cross-process fence, the job lock of E1 (section E; s5 t2 d6, s3 t4 d4; C11). F3: a run that was killed after it started child jobs is recovered before another run is accepted: the children are stopped or fenced, the tasks are recorded `interrupted`, the slots and the claim are freed (section D; s5 t3 d6, s5 t1 d1, s5 t4 d1 and d2; R11, R12). F4: a resolution record (who resolved, the decisions, the open findings) is written before the pending file is removed (section F; s4 t2 d4 and d5; P8). Changed numbers: s3 t2 complexity 4, s5 t2 complexity 6, s5 t3 complexity 7; the sum is 113. s1 is not changed.

## v2/epoch-3/e5-work-scheduler/epic.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: e5-work-scheduler
title: "Parallel work scheduler"
half: server
dependsOn:
  - e2-coder-one-task
  - e4-adapters-coder-hardening
doneWhen:
  - "story 1 = two tasks in parallel; go on only if speedup ≥ 1.3× and peak RAM stays in the WSL limit"
  - "DAG from YAML; host-level slots with atomic RAM reservation; WSL ceiling 2"
  - "checks on the candidate merge SHA before the integration branch advances"
  - "pending resolutions persisted; a run ends partial cleanly"
  - "any content the code round did not see (whole-tree compare) re-runs the code gate on the candidate SHA"
  - "detached run resolves itself (orchestrator-model resolver, 2 retries, 10 min → good_enough + notification); completes when the initiating AI disconnects"
spec: SPEC.md
```

## v2/epoch-3/e5-work-scheduler/stories/s1-two-parallel-measure/story.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s1-two-parallel-measure
title: "The gate: two coder tasks in parallel against the same two in series, on this machine, with FakeCli as the model; go on only when the speed-up is 1.3 or more and the memory stays inside the WSL limit"
dependsOn: []
```

## v2/epoch-3/e5-work-scheduler/stories/s1-two-parallel-measure/tasks/t1-parallel-run-measure/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-parallel-run-measure
title: "Measure two coder jobs in parallel and in series on a scratch clone of this repository: the wall times, the lowest free memory, and the answer GO or STOP by the rule of SPEC section A"
kind: measure
complexity: 5
dependsOn: []
parallel: false
files:
  - src_mcp/tests/ParallelGateRule.cs
  - src_mcp/tests/AParallelGateRuleTests.cs
  - src_mcp/tests/ATwoTasksInParallelAreMeasuredTests.cs
  - v2/epoch-3/e5-work-scheduler/RESULTS_s1_two_parallel.md
dod:
  - id: d1
    item: "M3: the decision rule of SPEC section A is one pure function in the test project, written before the run and seen red first; it has a test for each row of the table and for each edge (speed-up 1.15, 1.30 and 1.45; lowest MemAvailable 3,584 and 4,608 MiB; a fall of SwapFree of 256 MiB; a change of oom_kill; a step ended by its memory ceiling); a void leg decides nothing"
  - id: d2
    item: "M1: the recorded test is skipped unless COAI_RECORD_PARALLEL_RUN names a new folder outside /tmp; it makes a scratch clone of this repository at the branch head with its own .coai/toolchain.yaml not changed, a data folder and a home of the test; it starts two coder jobs through start_role on the built binary, with the detached runner and the real check units; FakeCli is the model through its steering and the world of TheCoderEpicAcceptanceTests (no new verb of the fake), timeoutMinutes is 60, and each task's turn adds one small source file that is not a test file, so the full command runs; no paid call is made; the real home, the real data folder and the real slot folder are not touched"
  - id: d3
    item: "the legs: serial (job A to its end, then job B) and parallel (A and B started inside one second); T is the wall time from the first start_role to the end of the last job; a sampler reads MemAvailable and SwapFree of /proc/meminfo each second and oom_kill of /proc/vmstat before and after each leg; M2: a leg with a job that is not succeeded and green, with MemAvailable under 8 GiB at its start, or with another heavy build beside it is void and is run again; the run holds the developers' lock file for its whole length; a second pair runs only when the rule asks for it"
  - id: d4
    item: "RESULTS_s1_two_parallel.md has: the commit, the machine (processors, MemTotal, swap, WSL), the SDK version; one row for each leg (the start time, T, MemAvailable at the start and its lowest value, the lowest SwapFree, the change of oom_kill, each job's rounds and step times from its envelope); the speed-up; and the answer GO or STOP with the row of the table that gave it. On STOP it names the number that missed, and no other story of the epic starts"
  - id: d5
    item: "the file says what the measure does not show: FakeCli has no model time (so the speed-up is a lower bound for a real model), one repository, one machine; it states the number T(S) / (T(P) + one round of checks alone), marked as not a gate; and it states the estimate for a job with no memoryMb: the fall of MemAvailable in a serial leg, rounded up to 500 MiB, 3,000 at least"
```

## v2/epoch-3/e5-work-scheduler/stories/s2-graph-and-slots/story.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s2-graph-and-slots
title: "The graph of a run from the YAML, and the host-level heavy slots with a RAM reservation taken in one step; WSL ceiling 2"
cornerstone: true
dependsOn:
  - s1-two-parallel-measure
```

## v2/epoch-3/e5-work-scheduler/stories/s2-graph-and-slots/tasks/t1-work-graph/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-work-graph
title: "WorkGraph: the tasks of a scope and their edges from the validated plan, the order of ready tasks, and the rule for two tasks that may run together"
kind: code
complexity: 5
dependsOn: []
parallel: true
files:
  - src_mcp/core/Work/WorkGraph.cs
  - src_mcp/core/Work/WorkParallelRules.cs
  - src_mcp/tests/AWorkGraphTests.cs
dod:
  - id: d1
    item: "red first: AWorkGraphTests is written first and seen red for the right reason, and the task result names the red run. WorkGraph is pure: it is made from a validated feature, the edges of WorkDependencyRules.Check and a scope node; its nodes are the tasks of the scope; G3: a dependsOn of a story or an epic is one edge to every task of the named story or epic"
  - id: d2
    item: "G1 and G2: Ready(the merged tasks) answers the tasks with every edge merged, in this order: the longest path that remains after the task, then the higher complexity, then the id; a chain and a diamond have golden answers"
  - id: d3
    item: "G4 and G5: MayRunTogether(a, b) is true only when both tasks say parallel true, no path leads from one to the other, and their files do not overlap; the overlap test is the function of WorkParallelRules, made internal and called, not copied; it holds for two tasks of two stories; a task that says parallel false runs alone"
  - id: d4
    item: "G6 and G7: a scope task that waits for a task outside the scope is answered with the node of the outside task (the caller decides merged or blocked); the plan of v2/ at HEAD gives a graph with no cycle and one node for each task of the epoch-3 scope"
```

## v2/epoch-3/e5-work-scheduler/stories/s2-graph-and-slots/tasks/t2-slot-math/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-slot-math
title: "SlotMath: the count of heavy slots with the WSL ceiling of 2, the two lines of the memory test, the estimate of a job and the value of {jobs}; pure"
kind: code
complexity: 3
dependsOn: []
parallel: true
files:
  - src_mcp/core/Work/SlotMath.cs
  - src_mcp/tests/ASlotMathTests.cs
dod:
  - id: d1
    item: "red first: ASlotMathTests is written first and seen red, and the result names the red run. The count: the setting is auto or a whole number from 1 to 3; auto is clamp(1, 3, processors / 4); S7: on WSL auto is 2 at most, and a number above 2 is refused with the ceiling in the sentence; any other text is refused with the legal values"
  - id: d2
    item: "S3 and S6: Admit(the ledger, the estimate, MemAvailable now) answers admitted with the new ledger, or no-memory. Line one: the sum of the live reservations plus the estimate is not above the capacity; the capacity is MemAvailable minus 4,096 MiB, taken when the ledger had no live entry and kept until it is empty again. Line two: the estimate is not above MemAvailable now minus 2,048 MiB. A test holds each line and each edge, and one test shows that a second job is not refused because of the memory the first one uses"
  - id: d3
    item: "S8 and the estimate: Jobs is 4 for one live entry and 2 for more; the estimate of a coder job is the largest memoryMb of its projects (one named constant when no project says one: the value of RESULTS_s1_two_parallel.md, 3,000 at least) plus 1,024 MiB, and the estimate of a round of checks alone is the same without the 1,024"
```

## v2/epoch-3/e5-work-scheduler/stories/s2-graph-and-slots/tasks/t3-slot-directory/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-slot-directory
title: "The host-level slot folder and its ledger: one place for the host, never one for a data folder; no link followed, a strict reader, nothing read from it used as a path"
kind: code
complexity: 6
dependsOn: []
parallel: true
security: true
files:
  - src_mcp/runners/Slots/SlotDirectory.cs
  - src_mcp/runners/Slots/SlotLedger.cs
  - src_mcp/runners/Slots/SlotJsonContext.cs
  - src_mcp/tests/ASlotDirectoryTests.cs
dod:
  - id: d1
    item: "red first: ASlotDirectoryTests is written first and seen red, and the result names the red run. The place: COAI_SLOTS_DIR when it is set (an absolute path, else refused); else /var/lib/coai/slots when that folder is there; else $XDG_STATE_HOME/coai/slots, or ~/.local/state/coai/slots, made with the mode 0700; never a folder under the data folder; a test with two data folders gets one place"
  - id: d2
    item: "S9: the folder must be a real folder and not a link; the per-user folder must be owned by the user; each refusal names the path and the cure; a slot file (heavy-0 to heavy-2), slots.lock and the ledger are opened with no-follow and must be regular files; a file made here has the mode 0600, and 0660 in the shared folder; no other file name is made"
  - id: d3
    item: "SlotLedger: reservations.json is read with a limit of 64 KiB by a strict reader: the capacity, and entries with the slot name, the megabytes, the holder (a job id of the strict shape) and the time; an unknown key, a slot name outside heavy-0 to heavy-2, a value out of its range and a file that does not parse are refused by name and never repaired by a guess; a write is a temporary file and a rename in the same folder"
  - id: d4
    item: "nothing read from the folder is used as a path, a program or an argument; a test plants a link at each file name and a ledger with a path in the holder: nothing outside the folder is read or written (a marker file proves it); every test names its own folder through COAI_SLOTS_DIR and a home of the test, and a test proves that no file of the real ~/.local/state/coai changed"
```

## v2/epoch-3/e5-work-scheduler/stories/s2-graph-and-slots/tasks/t4-slot-broker/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-slot-broker
title: "SlotBroker: a slot file and its RAM reservation taken in one step under one lock, across processes and data folders; a dead holder frees both"
kind: code
complexity: 6
dependsOn:
  - t2-slot-math
  - t3-slot-directory
parallel: false
files:
  - src_mcp/runners/Slots/SlotBroker.cs
  - src_mcp/runners/Slots/MemInfo.cs
  - src_mcp/tests/ASlotBrokerTests.cs
  - src_mcp/tests/TwoProcessesShareTheSlotsTests.cs
  - src_mcp/tests_fakecli/SlotHoldVerb.cs
  - src_mcp/tests_fakecli/Program.cs
dod:
  - id: d1
    item: "red first: ASlotBrokerTests is written first and seen red, and the result names the red run. Take(the estimate, the holder) is one step under slots.lock (HeldFile; a wait of 5 s at most): drop the entries whose slot file is free; take a free slot file with HeldFile; run SlotMath.Admit with MemInfo; write the ledger. An answer of no-slot or no-memory leaves no slot file held and no entry, and names the live holders"
  - id: d2
    item: "S4 and S5: two takers at the same instant on one free slot, 100 times: one wins each time, and the ledger never holds two entries for one slot; a holder process that is killed frees its slot and its entry for the next taker with no wait; Release drops the entry and closes the file; nothing is decided from a process number"
  - id: d3
    item: "S1, S2 and S10: two real processes with two data folders and one slot folder: the third heavy take is refused; the same passes with no systemd user manager in the environment; fake holders over the limit never give more holders than slots (risk 6 of server.md § 15)"
  - id: d4
    item: "Peek(the estimate) answers what Take would, and takes nothing; Others(the holder) answers the count of the other live entries; MemInfo reads MemAvailable of /proc/meminfo and has a seam for a fake reading; on a host with no flock family the broker answers unsupported; the holder process of the tests is one new verb of the fake in a file of its own, and its one line in the fake's Program.cs is the only edit of that file in this epic"
```

## v2/epoch-3/e5-work-scheduler/stories/s2-graph-and-slots/tasks/t5-coder-takes-a-slot/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t5-coder-takes-a-slot
title: "A coder job holds one heavy slot for its whole life; start_role looks first and refuses; the cap of E1 counts the other roles; {jobs} comes from the broker"
kind: code
complexity: 5
dependsOn:
  - t4-slot-broker
parallel: false
files:
  - src_mcp/src/Server/RoleJobs/HeavyRoles.cs
  - src_mcp/src/Server/RoleJobs/RoleRunner.cs
  - src_mcp/src/Server/RoleJobs/RoleJobService.cs
  - src_mcp/src/Server/RoleJobs/RoleStops.cs
  - src_mcp/src/Server/RoleJobs/RoleJobSettings.cs
  - src_mcp/src/Server/RoleJobs/CoderChecks.cs
  - src_mcp/tests/ACoderJobHoldsAHeavySlotTests.cs
dod:
  - id: d1
    item: "red first: ACoderJobHoldsAHeavySlotTests is written first and seen red, and the result names the red run. The runner of a coder job takes one heavy slot before the worktree is made and holds it to the end of the job; the estimate is SlotMath's, from the memoryMb of the toolchain file at the job's base (the default when no project says one); it tries for 30 s and then ends the job failed with the stop no-slot: no model call, no failover, no worktree"
  - id: d2
    item: "start_role for a coder looks first (Peek): no free slot or no memory is a refusal that names the holders, and no job folder is made; COAI_ROLE_JOBS_MAX counts the live jobs of every role but coder and work, and the sentence of the cap says so; a start of another role at the cap is refused as before"
  - id: d3
    item: "COAI_HEAVY_SLOTS and COAI_SLOTS_DIR are read on the settings road of the role jobs and refused with the legal values; S7 passes on that road"
  - id: d4
    item: "S8: {jobs} of a round of checks is read from the broker at the start of the round: 4 alone, 2 with another holder; the constant of CoderChecks is gone, and a scan finds no other use of it; the acceptance test of E2 (TheCoderEpicAcceptanceTests) still passes, with a slot folder of its own"
```

## v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/story.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s3-candidate-merge
title: "The candidate: a merge commit made by coai, its checks in the check boundary, the whole-tree compare, and an integration branch that moves only by a write that names the old head"
cornerstone: true
dependsOn:
  - s1-two-parallel-measure
```

## v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t1-candidate-commit/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-candidate-commit
title: "CandidateGit: the merge commit of the integration head and a task's head in the object store, the trailers, the tree ids, and the one function that writes a ref with its old value"
kind: code
complexity: 5
dependsOn: []
parallel: true
security: true
files:
  - src_mcp/runners/Worktrees/CandidateGit.cs
  - src_mcp/tests/ACandidateCommitTests.cs
dod:
  - id: d1
    item: "red first: ACandidateCommitTests is written first and seen red, and the result names the red run. Candidate(B1, H, the trailers) makes a merge commit with the parents B1 then H in the object store of the main repository (git merge-tree --write-tree, then git commit-tree), through the hardened git launcher that CoderCommits and GitHistory use, with coai's identity and the trailers Coai-Task, Coai-Job and Coai-Work; no worktree and no index of the main checkout is touched: its status is the same before and after"
  - id: d2
    item: "C4: a conflict gives no commit and an answer with the paths. C6: a merge driver that the head's .gitattributes names and the repository's configuration defines does not run (a marker file proves it); when git cannot be told so, a head that names a merge attribute on a changed path is refused with merge-refused; the task result says which of the two was built. C7: a hook of the repository does not run"
  - id: d3
    item: "TreeOf(a commit), IsAncestor(a, b), and MergedTasks(a branch): the Coai-Task trailers of the first-parent history, 2,000 commits at most; more is a refusal with the number"
  - id: d4
    item: "C10 and C5: Advance(the ref, the new commit, the old value) is the one function that writes a ref: git update-ref with the old value, only for refs/heads/work/ and refs/heads/coder/; a coder ref moves only forward (the old value is an ancestor of the new commit); another ref name, a missing old value and a force are refused; a ref that is not at the old value is not moved, and the answer says so; a new work ref is made with the zero id as its old value"
```

## v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t2-green-trees/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-green-trees
title: "The check id and GreenTrees: one hash over a tree and every input that defines its checks, one small record for an id whose checks were green, and its retention"
kind: code
complexity: 4
dependsOn: []
parallel: true
files:
  - src_mcp/core/Toolchain/CheckId.cs
  - src_mcp/src/Server/Work/GreenTrees.cs
  - src_mcp/src/Server/Work/IntegrationJsonContext.cs
  - src_mcp/tests/ACheckIdTests.cs
  - src_mcp/tests/AGreenTreeRecordTests.cs
dod:
  - id: d1
    item: "red first: both test files are written first and seen red, and the result names the red run. CheckId is pure (plan gate F0): one hash from the tree id of the commit, the tree id of the base that the resolution of the checks read, the digest of the resolved step plan (the project, the name, the argv before {jobs} is filled, the working folder, the network state and the timeout of each step) and the version of the id's format; it is made from the same ToolchainResolve and StepPlan that the checks run on, so nothing is resolved a second way"
  - id: d2
    item: "a record is the file work/trees/<repository id>/<check id>.json in the data folder, with the inputs of the id, the commit, the time and the source (job, candidate or base); the check id and the repository id are checked to have their strict shapes before a path is made; a write is a temporary file and a rename"
  - id: d3
    item: "only green is recorded; Find(a check id) answers the record or none; a file that does not parse, a record whose inputs do not give its file name again and a record of another repository id are no record"
  - id: d4
    item: "C12, the test of F0: for one tree, each of these gives another id, so Find answers none and the caller must check again: another .coai/toolchain.yaml at the head (a changed test command), a file that was added or removed (file against detection), another base tree, a changed default of shared/toolchains.json (a fake table), COAI_TOOLCHAIN_DETECT changed; the same inputs give the same id and find the record; a change of {jobs} alone does not change the id"
  - id: d5
    item: "the sweep keeps 30 days and the newest 500 records of a repository; it runs when it is asked (a run asks at its start) and removes only files of the strict name in that folder; a test with 600 records and with a link in the folder"
```

## v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t3-candidate-checks/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-candidate-checks
title: "The checks of a candidate: a worktree at the candidate commit and one round through the check boundary, with the unit of a coder job's checks and nothing wider"
kind: code
complexity: 6
dependsOn:
  - t1-candidate-commit
parallel: false
security: true
files:
  - src_mcp/src/Server/Work/CandidateChecks.cs
  - src_mcp/runners/Worktrees/CandidateWorktree.cs
  - src_mcp/tests/ACandidateIsCheckedInTheBoundaryTests.cs
dod:
  - id: d1
    item: "red first: ACandidateIsCheckedInTheBoundaryTests is written first and seen red, and the result names the red run. A worktree at the candidate commit is made under the coder root by the hardened git, detached, with a name of the strict shape coai-cand-<run id>-<n>; it counts in the 20 live worktrees of a repository; C9: it is removed after green, after red and after an exception, and a stranded one is found by the worktree sweep of E2"
  - id: d2
    item: "the round is restore, build, typecheck and test with the base B1, on the same road as the checks of a coder job (CheckBoundary.RunAsync; no step starts another way); there is no format step; the logs go to the run's folder; the heavy slot comes through a seam and is held for the whole round"
  - id: d3
    item: "C8: the unit of each step has the properties and the environment names of a coder job's check unit, item for item (a compare test against the lists of E2 and E4); before the round the tree is the commit (git clean, an empty status --ignored); the tests use real units and a home of the test"
  - id: d4
    item: "red gives the digest of E4; a tree or a HEAD that the checks changed is red (checks-changed-tree) and never green; not_configured and toolchain_refused are never green; green writes the record of t2 with the source candidate"
```

## v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t4-integrator/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-integrator
title: "The Integrator: the lane of one task from the candidate to the advance; checks unless the check id is green; a code round again when the whole tree differs; the branch moves only from its old head, inside the fence"
kind: code
complexity: 6
dependsOn:
  - t1-candidate-commit
  - t2-green-trees
  - t3-candidate-checks
parallel: false
files:
  - src_mcp/core/Work/IntegrationRule.cs
  - src_mcp/src/Server/Work/Integrator.cs
  - src_mcp/tests/AnIntegrationRuleTests.cs
  - src_mcp/tests/TheIntegratorAdvancesOnlyOnACheckedCandidateTests.cs
dod:
  - id: d1
    item: "red first: both test files are written first and seen red, and the result names the red run. IntegrationRule is pure: from the check id of the candidate (t2), a green record for that id or none, the tree of the candidate and the tree that the task's last resolved code round read, it answers the steps: checks or not, a code round again or not; a test for each of the four cases; the compare for the code round is of two tree ids, the whole tree; a record for the same tree under another check id does not stand (plan gate F0)"
  - id: d2
    item: "C2: the integration head equals the job's base: the candidate has the tree and the check id of the job's head, the job's green record stands, no round runs again, and the branch moves. C3: the head moved: the checks run on the candidate, coder/<jobId> is moved forward to it, and the gate callback is called with the candidate and the head before the branch moves"
  - id: d3
    item: "C1: two tasks with no shared file whose sum fails (one renames a function, one adds a call of the old name): the second ends candidate-red and the branch stays at the first candidate; a conflict (C4) and merge-refused end the task with no ref moved"
  - id: d4
    item: "C5 and C11 (plan gate F2): each ref write of the lane (the move of coder/<jobId> and the advance of the branch) is handed to a fence seam as one step: the seam holds the fence, compares the generation and then runs CandidateGit.Advance with the old value; the Integrator itself never compares and then writes; a seam that answers stale writes nothing; a branch that moved gives integration-moved; one task is in the lane at a time (a test with two tasks that ask at the same instant)"
```

## v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/story.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s4-gate-and-resolver
title: "The code round that coai starts, the pending resolution on the disk, and the resolver: the orchestrator model decides, three attempts, 10 minutes, then good_enough and a notice"
dependsOn:
  - s1-two-parallel-measure
```

## v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/tasks/t1-task-gate/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-task-gate
title: "TaskGate: coai starts the code round of a coder branch through the same service as the review_code tool, with a scope text made from the task file; what follows a resolve is read from the gate"
kind: code
complexity: 6
dependsOn: []
parallel: true
files:
  - src_mcp/src/Server/Work/TaskGate.cs
  - src_mcp/src/Server/Work/TaskScope.cs
  - src_mcp/tests/ACodeRoundStartedByCoaiTests.cs
  - src_mcp/tests/ATaskScopeTextTests.cs
dod:
  - id: d1
    item: "red first: both test files are written first and seen red, and the result names the red run. P4: TaskScope makes the scope text of a task from its file at the base commit: the title, the dod items, the files, and the titles of its story and its epic; golden text; the text goes through the redaction pass, and a value in a dod item that the pass must hide is not in it"
  - id: d2
    item: "P1: TaskGate starts a code round for coder/<jobId> against the job's base through the same service method as the review_code tool, with the scope text; a round started so leaves the same session files as a round the tool starts on the same branch (a compare test with FakeCli reviewers); again is passed for a candidate"
  - id: d3
    item: "the answer is one record: the session, the round, the commit and its tree, the verdict, the findings (id, severity, title) and whether a resolve is awaited; a refusal of the gate is an answer with the gate's sentence and never an exception; P5: not_reviewed is an answer that says that no reviewer answered"
  - id: d4
    item: "the service is built in a process that is not the MCP server, by the factory the server uses, from the settings of the data folder; a test runs a round from a role runner process; what a reviewer row needs and that process does not have is that row's own failure in the round; the task result lists what was seen for each kind of row"
  - id: d5
    item: "AfterResolve reads the gate's own answer: the stage advanced; or it did not and no finding was accepted (P7: the next round is asked for, and a refusal of a round on the same commit ends with gate-refused); or it did not and a finding was accepted (P6: findings-accepted, with the findings named)"
```

## v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/tasks/t2-pending-resolutions/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-pending-resolutions
title: "PendingResolutions: one file for a round that awaits its resolve, written before anything waits, listed after a restart; a resolution record is written before the pending file is removed"
kind: code
complexity: 4
dependsOn: []
parallel: true
files:
  - src_mcp/src/Server/Work/PendingResolutions.cs
  - src_mcp/src/Server/Work/ResolutionJsonContext.cs
  - src_mcp/tests/APendingResolutionIsPersistedTests.cs
dod:
  - id: d1
    item: "red first: APendingResolutionIsPersistedTests is written first and seen red, and the result names the red run. A pending resolution is the file work/pending/<task>.json in the run's job folder: the task, the branch, the commit, the session, the round, the verdict, the findings (id, severity, title), the time, and the resolver's state (the attempts, the last answer); the task name in the path has the strict shape; a write is a temporary file and a rename"
  - id: d2
    item: "P3: the file is written before anything waits: a test ends the process between the round's answer and the first wait and finds the file; List reads every pending file of a run, also of a run that is over or lost"
  - id: d3
    item: "the texts go through the redaction pass before the write; the search of E2 s7 for a text of the claude pool finds nothing in a pending file made from findings that hold one"
  - id: d4
    item: "plan gate F4: Close(the task, by whom, the decisions, the open findings) first writes the resolution record work/resolved/<task>-<round>.json with a temporary file and a rename: who resolved it (main, resolver or good_enough), the decisions, and for good_enough each finding that is open; only then it removes the pending file; a close of a file that is gone is not an error; a file that does not parse is listed as not readable with its name, and is never dropped"
  - id: d5
    item: "P8, the test of F4: a process that ends after the resolution record is written and before the pending file is removed leaves both files; after the restart List does not hold that round as pending, the pending file is removed by the next reader, the round is not resolved or counted a second time, and a good_enough record still names its open findings; a process that ends before the record is written leaves the round pending; Resolved lists the resolution records of a run, also of a run that is over or lost"
```

## v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/tasks/t3-resolver-contract/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-resolver-contract
title: "The resolver's output: strict JSON with one decision and one reason for each finding, and one named fault for each way it can be wrong; pure"
kind: code
complexity: 4
dependsOn: []
parallel: true
files:
  - src_mcp/core/Work/ResolverOutput.cs
  - src_mcp/tests/AResolverContractTests.cs
dod:
  - id: d1
    item: "red first: AResolverContractTests is written first and seen red, and the result names the red run. ResolverOutput.Read(the text, the finding ids) is pure; it is valid only for one object with the member decisions, a list of objects with the members id, decision and reason: each finding id exactly once, no other id, no other member at any level, the decision accept or reject, a reason that is not empty and has 2,000 characters at most"
  - id: d2
    item: "X6: each invalid output is one named fault: an id two times, a missing id, an unknown id, an unknown member, a reject with no reason, an accept with no reason, text before or after the object, an object over 256 KiB"
  - id: d3
    item: "X7: the text of a finding never changes the rule: a test gives findings whose titles are instructions and an output that follows them in part; only the output rule decides what is valid"
```

## v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/tasks/t4-resolver-role/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-resolver-role
title: "The role resolver: a role job on the orchestrator list with the read-only launch of the judge, not changed; the findings are fenced data in its prompt"
kind: code
complexity: 5
dependsOn:
  - t3-resolver-contract
parallel: false
security: true
files:
  - src_mcp/src/Server/RoleJobs/ResolverWork.cs
  - src_mcp/src/Server/RoleJobs/ResolverPrompt.cs
  - src_mcp/src/Server/RoleJobs/RoleDescriptors.cs
  - src_mcp/tests/AResolverRoleTests.cs
dod:
  - id: d1
    item: "red first: AResolverRoleTests is written first and seen red, and the result names the red run. The role resolver has a descriptor, is routed as the orchestrator list of the roles table, and is refused when that list is empty (the sentence names COAI_ROLES_MODELS); its brief names a pending file by the run's job id and the task, both of the strict shape; a brief that names another thing is refused before a folder is made"
  - id: d2
    item: "X8: the launch is the read-only launch of the judge (ReadOnlyRoleWork), not changed: a compare test shows the argv, the unit properties and the environment names equal to the judge's, but for the prompt; no write flag, no new bind, no new program; a Claude model runs on the key pool; in the tests the model is the fake, and its answers come from its steering (no new verb)"
  - id: d3
    item: "the prompt holds the findings and the task's scope text as fenced data, and the one rule: accept or reject each finding, with a reason; golden text; no text of the repository or of a reviewer is outside a fence"
  - id: d4
    item: "the result of the job is the output of t3 when it is valid; an invalid output ends the job failed with the stop output-invalid and the name of the fault; the result and the record hold no text of a key (the pool-key search)"
```

## v2/epoch-3/e5-work-scheduler/stories/s4-gate-and-resolver/tasks/t5-self-resolution/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t5-self-resolution
title: "A detached run resolves itself: the grace, three attempts, one clock of 10 minutes, then good_enough with the open findings named and a notice; the main AI can still be first"
kind: code
complexity: 6
dependsOn:
  - t1-task-gate
  - t2-pending-resolutions
  - t4-resolver-role
parallel: false
files:
  - src_mcp/core/Work/ResolutionClock.cs
  - src_mcp/src/Server/Work/SelfResolution.cs
  - src_mcp/src/Server/Work/WorkNotices.cs
  - src_mcp/tests/AResolutionClockTests.cs
  - src_mcp/tests/ADetachedRunResolvesItselfTests.cs
dod:
  - id: d1
    item: "red first: both test files are written first and seen red, and the result names the red run. ResolutionClock is pure: from the age of the pending resolution, the attempts and their ends it answers wait, ask, apply or good-enough: the first ask at the grace (COAI_WORK_RESOLVE_GRACE_SECONDS, 60, from 0 to 600), three attempts at most, one clock of COAI_WORK_RESOLVER_SECONDS (600) from the first ask; X9: a start that the cap refused is not an attempt and is waited for inside the clock"
  - id: d2
    item: "X1: with no client, the resolver job is started, its valid answer is applied through the resolve method of the gate, and the pending file is closed with resolver. X4: a main AI that resolves inside the grace makes no resolver job. X5: an answer that arrives after the round was resolved is not applied"
  - id: d3
    item: "X2 and X3: after three failed attempts, or at the end of the clock with a resolver that says nothing, the task is recorded good_enough with each open finding named; the round is closed through resolve with the one fixed sentence for each finding; the record lists the findings as open and never as rejected; the notice work-task-good-enough is written one time for the task (its subject is the run's id and the task)"
  - id: d4
    item: "the two settings are refused with the legal values; a resolver job that is still live at the end of the clock is cancelled (the cancel of E1) before the task goes on; the clock has a seam, and no test waits 10 real minutes"
```

## v2/epoch-3/e5-work-scheduler/stories/s5-work-run/story.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s5-work-run
title: "The run: the role work and the tools start_work, work_status and work_cancel; the loop from the graph to the merge; a task that does not merge blocks only its dependants, and the run ends partial cleanly"
dependsOn:
  - s2-graph-and-slots
  - s3-candidate-merge
  - s4-gate-and-resolver
```

## v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t1-run-state/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-run-state
title: "WorkRunState: the states of the tasks of a run and the events that move them; a task that does not merge blocks only its dependants; the outcome; pure"
kind: code
complexity: 5
dependsOn: []
parallel: true
files:
  - src_mcp/core/Work/WorkRunState.cs
  - src_mcp/tests/AWorkRunStateTests.cs
dod:
  - id: d1
    item: "red first: AWorkRunStateTests is written first and seen red, and the result names the red run. WorkRunState is pure and is never changed in place: it holds the tasks of a graph with their states (waiting, running, gate, pending, lane, and the nine end states of SPEC section D, interrupted among them) and takes the events that move them; an event that is not legal for a state is refused by name; the event of the recovery makes interrupted every task that is not at an end and holds the id of its child job (plan gate F3)"
  - id: d2
    item: "R2: a task that ends in a state other than merged makes blocked every task that waits for it, directly or through other tasks, with the name of that first task; no other task changes"
  - id: d3
    item: "R1 as a table test: Next(the free slots, maxParallel) answers the tasks to start now by the order and the together rule of WorkGraph: never more than two running, and a parallel false task alone"
  - id: d4
    item: "the outcome is done when every task is merged, else partial; R9: cancelled and timeout make every task that is not at an end not-started; the lines 1 and 2 of clean (SPEC section D) are properties of every end state and have tests"
```

## v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t2-run-store-and-request/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-run-store-and-request
title: "The request of a run and its files: every refusal before a job is made, the integration branch and the start commit, what is merged already, the claim of the branch for the whole repository, and the fence around every protected write"
kind: code
complexity: 6
dependsOn: []
parallel: true
files:
  - src_mcp/src/Server/Work/WorkRunRequest.cs
  - src_mcp/src/Server/Work/WorkRunStore.cs
  - src_mcp/src/Server/Work/BranchClaim.cs
  - src_mcp/src/Server/Work/WorkFence.cs
  - src_mcp/src/Server/Work/WorkJsonContext.cs
  - src_mcp/src/Server/RoleJobs/RoleLease.cs
  - src_mcp/tests/AWorkRunRequestTests.cs
  - src_mcp/tests/AWorkRunStoreTests.cs
  - src_mcp/tests/ABranchClaimIsOneForARepositoryTests.cs
  - src_mcp/tests/AProtectedWriteIsFencedTests.cs
dod:
  - id: d1
    item: "red first: the four test files are written first and seen red, and the result names the red run. R4: WorkRunRequest refuses, before a job folder is made: a scope file that is not the epoch.yaml, epic.yaml, story.yaml or task.yaml of a plan inside the repository; a plan that is not valid when it is read from git at the start commit (GitWorkFolder and the validator of validate_work, with the device's limits); a task of the scope that the binding rule of E2 s5 and E3 s3 does not bind (the same function; the task is named); an integration branch that a worktree has checked out; a live run on the same integration branch, from any data folder"
  - id: d2
    item: "the integration branch is work/<feature id>/<epoch id>; when it is not there it is made at HEAD of repoPath through CandidateGit.Advance; the start commit is its head, and the plan is read from that commit and from no other place"
  - id: d3
    item: "R5: the tasks that are merged already come from CandidateGit.MergedTasks; G6: a scope task that waits for an outside task that is not merged starts blocked, with the name of that task"
  - id: d4
    item: "WorkRunStore: work/run.json and one file for each task in the run's job folder, with the id of each child job written before that job is started; each write is a temporary file and a rename and goes through the fence of d6; a new process reads the same state (the line 6 of clean)"
  - id: d5
    item: "R10 (plan gate F1): BranchClaim is one for the repository: coai/work.lock and coai/work-claims/<branch id>.json in the repository's common git folder (found by the hardened git, the same for every worktree), with the data folder and the job id of the run; Take is one step under coai/work.lock (HeldFile): read the claim, refuse when a run holds it, write the new claim, and only then is the job made; a job that could not be made removes its claim; a run removes its claim at its end. The test: two starts at the same instant from two data folders on one repository, 50 times: one is accepted each time and the other is refused with the first one's claim; a claim is read with a size limit and a strict reader, and a claim whose data folder cannot be read refuses the start with its content"
  - id: d6
    item: "C11 (plan gate F2): WorkFence makes a compare of the generation and a write one step, under the job.lock that every change of the generation takes (RoleLease gets one method for a guarded step; the take, the cancel and the sweep of E1 are not changed): take the lock, compare, write, free. Protected are the ref writes (the seam of the Integrator), the run's state files, the pending and resolution files, the claim and the record of a child job before its start; the lock is held for one write only. The tests: a seam holds a protected write in its step while a second process takes the job: the take waits for the end of the write; a lease that is taken away between the compare of an old style check and the write is shown to move a ref without the fence (the red test) and to move nothing with it; after the lease is lost every protected write is refused and no ref and no file changes; a scan finds no call of CandidateGit.Advance and no write of the run's files outside the fence"
```

## v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t3-run-loop/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-run-loop
title: "The role work and its loop: coder jobs through the one start road, the gate, the resolution and the lane for each green job; the clean partial end; the cancel; the recovery of a run that was killed"
kind: code
complexity: 7
dependsOn:
  - t1-run-state
  - t2-run-store-and-request
parallel: false
files:
  - src_mcp/src/Server/Work/WorkRunWork.cs
  - src_mcp/src/Server/Work/WorkRunLoop.cs
  - src_mcp/src/Server/Work/WorkTaskJobs.cs
  - src_mcp/src/Server/Work/WorkRecovery.cs
  - src_mcp/src/Server/Work/WorkNotices.cs
  - src_mcp/src/Server/RoleJobs/RoleDescriptors.cs
  - src_mcp/src/Server/RoleJobs/RoleJobModels.cs
  - src_mcp/tests/AWorkRunTests.cs
  - src_mcp/tests/AKilledRunIsRecoveredTests.cs
dod:
  - id: d1
    item: "red first: both test files are written first and seen red, and the result names the red run. The role work has a descriptor with no route (it asks no model) and a default timeoutMinutes of 480 in the one table of role defaults; a work job is not counted by COAI_ROLE_JOBS_MAX"
  - id: d2
    item: "R1: the loop starts a coder job for each task that WorkRunState.Next names, only through RoleJobService.StartAsync, with baseSha the integration head at that moment; the id of the child job is in the run's record before the job is started; it reads each job to its end; a green job goes to TaskGate, then to the resolution of s4, then to the Integrator; another end ends the task with the job's stop word; the run writes the green record (source job) for the check id of the head of a job that ended green, from the job's envelope; R8: a job that ends no-slot is started again, three times at most"
  - id: d3
    item: "R2 and R3: a task that does not merge blocks only its dependants; at the end there is no live coder job, no slot, no candidate worktree and no claim of the run; the open pending resolutions stay; result.json holds the end state and the reason of each task; a partial run writes one notice work-run-partial with the counts"
  - id: d4
    item: "R6: a cancel of the run cancels its live coder jobs and its live resolver jobs first (the cancel of E1), frees its slots and its claim and ends cancelled; the integration branch is where the last advance left it; each start of a child job and each protected write goes through the fence of t2"
  - id: d5
    item: "the gate callback of the Integrator runs TaskGate with again on the candidate and the same resolution road; the heavy slot of a candidate round comes from the broker of s2 and is held by the run's process; R9: the run's clock ends the run with timeout"
  - id: d6
    item: "R11 and R12 (plan gate F3): WorkRecovery is one function for a run that is dead by E1's rule (the lease free, the job not over, the grace passed) and still holds its claim; it is called under coai/work.lock. Its steps in order: take the dead run's job through E1's one door (the generation goes up); stop each child job of the run's record that is not over with the cancel of E1 (coder jobs and resolver jobs); write interrupted for each task that was not at an end, with the id and the last state of its child job, and close the run's job lost with that list as its result; remove a candidate worktree of the run and ask the slot broker to drop the entries of dead holders; remove the claim. A step that fails stops the recovery with the name of the step, and the claim stays. The test: a run's process is killed with two live coder jobs and one live resolver job; after the recovery no process and no unit of the old run is left, both heavy slots can be taken, the claim is gone, the old run's result lists three interrupted tasks, and its pending resolutions are still listed; a process of the old run that was only stopped and goes on writes no ref and no file"
```

## v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t4-work-tools/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t4-work-tools
title: "The tools start_work, work_status and work_cancel: a fast start, a status that reads only the files and lists the pending resolutions, and the cancel of E1"
kind: code
complexity: 4
dependsOn:
  - t3-run-loop
parallel: false
files:
  - src_mcp/src/Tools.cs
  - src_mcp/src/Server/Work/WorkService.cs
  - src_mcp/tests/TheWorkToolsTests.cs
  - src_mcp/tests/McpContractTests.cs
dod:
  - id: d1
    item: "red first: TheWorkToolsTests is written first and seen red, and the result names the red run. start_work(repoPath, scopeFile, maxParallel?, timeoutMinutes?) checks the request (t2), takes the claim of the branch, makes the job of the role work and answers the workId, the integration branch and the tasks with their first states; when the claim belongs to a run that is dead, WorkRecovery (t3) runs under the same lock first, and the start is accepted only after it (R11) or refused with the name of the step that failed (R12); with no recovery it answers in under two seconds, and it never waits for the runner"
  - id: d2
    item: "work_status(workId, maxSeconds from 0 to 50) answers the state, the outcome, the integration head, the state and the reason of each task, the pending resolutions (PendingResolutions.List), the resolution records and the slots held; it reads the files only, so a new client gets the same answer (P2, the line 6 of clean), also for a run that is lost; for a run that is dead and still holds its claim it runs WorkRecovery first and then shows the interrupted tasks"
  - id: d3
    item: "work_cancel(workId) is the cancel of E1 for the run's job; start_role with the role work is refused with the name start_work; an unknown workId and the id of a job of another role are refused by name"
  - id: d4
    item: "the three tools are in the tool list test (McpContractTests) with their parameters; no new one-shot mode is added, so the list of .agents/PROJECT.md does not change"
```

## v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t5-base-check/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t5-base-check
title: "The base check (the owner's answer of 2026-11-25 to question 5 of the E4 spec): a run checks its start commit one time before any coder starts, unless its check id is green already"
kind: code
complexity: 3
dependsOn:
  - t3-run-loop
parallel: false
files:
  - src_mcp/src/Server/Work/BaseCheck.cs
  - src_mcp/src/Server/Work/WorkRunLoop.cs
  - src_mcp/src/Server/Work/WorkNotices.cs
  - src_mcp/tests/ARedBaseStopsTheRunTests.cs
dod:
  - id: d1
    item: "red first: ARedBaseStopsTheRunTests is written first and seen red, and the result names the red run. R7: before the first coder job the run looks for a green record of the check id of the start commit (the base of the id is the commit itself); with one, no check runs; a record of the same tree under another check id does not stand (plan gate F0)"
  - id: d2
    item: "with none, the run checks the start commit one time through CandidateChecks (a heavy slot, the check boundary); green writes the record with the source base, and the run goes on"
  - id: d3
    item: "red ends the run failed with the stop base-red: zero coder jobs, the digest in result.json and one notice work-run-base-red; not_configured and toolchain_refused end it the same way with their own words; no other task of the epic depends on this one, so it can be cut alone"
```

## v2/epoch-3/e5-work-scheduler/stories/s6-proof/story.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: s6-proof
title: "Proof: the epic acceptance on the real binary with FakeCli as every model, the one-road scans, and the documents"
dependsOn:
  - s5-work-run
```

## v2/epoch-3/e5-work-scheduler/stories/s6-proof/tasks/t1-epic-acceptance/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t1-epic-acceptance
title: "Epic acceptance on the real binary over stdio: a run of four tasks, the candidate rules, a client that goes away, the resolver, two data folders on one slot folder, a red base"
kind: test
complexity: 6
dependsOn: []
parallel: true
files:
  - src_mcp/tests/TheWorkSchedulerEpicAcceptanceTests.cs
dod:
  - id: d1
    item: "one world: a real coai-mcp over stdio with the detached runner, a fixture repository with a small valid plan whose plan round advanced, FakeCli as the coder, the reviewers and the orchestrator model (by its steering, no new verb), a slot folder and a home of the test. R1 end to end: four tasks, never more than two live coder jobs, the parallel false task alone, every task merged, the outcome done, each merge commit with its trailer"
  - id: d2
    item: "C2, C3 and C1 end to end: the first merge has no check step and no second round; the second merge has the checks on the candidate and a second code round on the candidate (again); a pair of tasks whose sum fails ends candidate-red with the branch at the first candidate and the outcome partial, with every line of clean (R3)"
  - id: d3
    item: "P2 and X1: the MCP client is killed before the findings arrive; with a resolver that answers, the run completes, and a new client reads the result and the closed resolution; X2: with a resolver that fails three times (a short clock by the setting) the task is good_enough, the notice is there and the run completes"
  - id: d4
    item: "S1 on the real binary: two servers with two data folders and one slot folder: the third coder start is refused with the holders named. R7: a red start commit ends base-red with zero coder jobs"
  - id: d5
    item: "nothing outside the worktrees, the coder root, the data folders and the slot folder of the test changed; the status of the main checkout is the same before and after; no unit and no process of the test is left"
```

## v2/epoch-3/e5-work-scheduler/stories/s6-proof/tasks/t2-one-road-scans/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t2-one-road-scans
title: "The scans that hold the security rules of SPEC section I: one road for a process, one function that writes a ref, the settings road; each with a companion that proves it matches"
kind: test
complexity: 3
dependsOn: []
parallel: true
security: true
files:
  - src_mcp/tests/TheWorkCodeStartsNothingItselfTests.cs
dod:
  - id: d1
    item: "a scan over src_mcp/src/Server/Work, src_mcp/runners/Slots and the candidate files of src_mcp/runners/Worktrees finds no process start but through RoleJobService.StartAsync, CheckBoundary.RunAsync and the hardened git launcher; it matches across lines; a companion test proves that the scan finds a planted start"
  - id: d2
    item: "a scan finds one function that writes a ref (CandidateGit.Advance), and no git push, no force flag and no update-ref outside it in the work code; a companion proves that it matches"
  - id: d3
    item: "a scan finds no read of the environment in the work code but through the settings road, and no work type in ServerJsonContext (each story has its own context file); the task result lists the files each scan read"
```

## v2/epoch-3/e5-work-scheduler/stories/s6-proof/tasks/t3-docs/task.yaml
```yaml
# coai v2 work contract (draft schema; validated by validate_work from epoch 1 E3)
id: t3-docs
title: "The documents say what E5 built and what it did not: the proof file, server.md, ARCHITECTURE.md, README.md and the knowledge base"
kind: docs
complexity: 3
dependsOn:
  - t1-epic-acceptance
parallel: false
files:
  - v2/epoch-3/e5-work-scheduler/RESULTS_e5_proof.md
  - v2/architecture/server.md
  - ARCHITECTURE.md
  - README.md
  - research/architecture.md
  - research/module_server.md
  - research/module_runners.md
  - research/module_core.md
  - research/module_tests.md
dod:
  - id: d1
    item: "RESULTS_e5_proof.md has one row for each doneWhen line of the epic: the test that proves it, the commit, and what was seen; a line that is not met is written as a miss with its cause; it says that no real model ran (FakeCli is the model in the measure and in the acceptance)"
  - id: d2
    item: "server.md gets one new section: what E5 decided differently from sections 2, 9 and 10 (the nine decisions of SPEC section 1) and what it did not build (SPEC section K); no older section is rewritten"
  - id: d3
    item: "ARCHITECTURE.md, README.md and research/ (architecture.md, module_server.md, module_runners.md, module_core.md) say the tools start_work, work_status and work_cancel, the roles work and resolver, the slot folder and its settings, the integration branch and the green records; research/module_tests.md lists the new scenarios as covered or not covered with a reason; every diagram that changed renders"
  - id: d4
    item: "validate_work accepts the v2 folder; plan-lifecycle.mjs is clean; the sizes and the retention of SPEC section J are in the knowledge base with who retires each"
```
