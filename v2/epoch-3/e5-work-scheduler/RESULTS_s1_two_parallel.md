# E5 s1 t1 — two coder jobs in parallel against the same two in series (the measure gate)

**Answer: GO, by row 1 of the table of `SPEC.md` section A, after the first pair.** Speed-up `T(S1) / T(P1)` = 1,349,269 ms / 790,218 ms = **1.707** (needed: 1.45 or more). Lowest `MemAvailable` of the parallel leg = **8,885 MiB**
(needed: 4,608 MiB or more). The other memory lines held: `SwapFree` fell by 0 MiB (limit 256), `oom_kill` did not change (2 before, 2 after), no step ended by its memory ceiling. No paid call. No product code changed.

The decision is the output of one pure function, `ParallelGateRule.Decide` (`src_mcp/tests/ParallelGateRule.cs`), written before the run; its words for this run: `Go, row 1: the speed-up 1.707 is 1.45 or more and the lowest MemAvailable 8885 MiB is 4,608 MiB or more`.

## Subject, harness, machine

- **Subject.** This repository at `01d212f7938ac406c21b642fe7be6d46aeafdacc` (branch `feat/v2-ep3-e5-scheduler` plus the s1 commits). The scratch clone is of that commit, with ONE commit on top, `d678710bdec858d6a884d00742652a67f584fdff`, that adds
  `.fake/model-map.json` (what FakeCli writes and answers). `.coai/toolchain.yaml` is the clone's own and was not changed: restore `dotnet restore dew_flow_connect_other_ais.slnx`, build `dotnet build … -c Debug -m:{jobs}`, test `./src_mcp/tests/bin/Debug/net10.0/CoaiMcp.Tests`.
- **Harness.** `src_mcp/tests/ATwoTasksInParallelAreMeasuredTests.cs` (the legs and the sampler), `src_mcp/tests/ParallelGateRule.cs` (the rule and the readings of `/proc`), `src_mcp/tests/AParallelGateRuleTests.cs` (41 tests). Run, 2026-11-30, as
  `flock -o /home/jinx/coai-t3/heavy.lock sh measure.sh`, where the script builds, runs the rule's guard tests, and runs
  `COAI_RECORD_PARALLEL_RUN=<new folder under the home> COAI_RECORD_PARALLEL_LOCK=/home/jinx/coai-t3/heavy.lock node .agents/conventions/tools/low-priority.mjs ./src_mcp/tests/bin/Debug/net10.0/CoaiMcp.Tests --filter-class CoaiMcp.Tests.ATwoTasksInParallelAreMeasuredTests`.
  The test refuses to run unless the lock file is held by another process (`flock -n`). The folder is `/home/jinx/coai-t3/e5s1/run` (a real disk, a short path, not a temp folder); it holds `RESULT.json`, `RESULT.txt`, the sample file of every leg and every job folder; it is removed after this file is written.
- **The one hold of the lock.** 14:51:19Z to 15:43:05Z, 51 m 46 s: build 35 s, guard tests 5 s, then the legs S1, P1 (void), P1-again1. Nobody else's build ran inside it. An earlier hold (14:35:47Z to 14:47:55Z) was a one-job trial, not a measure; see "What was found on the way".
- **Machine.** WSL 2, kernel `6.18.58.1-microsoft-standard-WSL2`, 14 processors, MemTotal 16,378,176 kB (15.6 GiB; `.wslconfig` `memory=16GB` per `SPEC.md` §0), swap 4,194,304 kB (4,096 MiB), a real disk (`/dev/sdd`). Nothing else of the person's was stopped: other agents wait for the lock, an editor and idle processes stay.
- **SDK.** `dotnet --version` in the repository: **10.0.114** (`global.json` asks 10.0.100 with `latestFeature`; the machine also has 11.0.100, which a folder with no `global.json` gets).

## What ran, and what was pinned

Two real coder jobs through `start_role` (role `coder`, `timeoutMinutes` 60) on the built `coai-mcp` (`src_mcp/src/bin/Debug/net10.0/coai-mcp`) over real stdio, with the detached runner (`COAI_ROLE_LAUNCHER=setsid`), the real `systemd-run --user` units for the coder and for every check step, and the
real boundary. FakeCli is the only double: the claude CLI is FakeCli through the steering file beside its binary and the model map committed in the clone (the world of `TheCoderEpicAcceptanceTests`, no new verb). Each turn writes ONE new file, `src_mcp/core/E5MeasureProbe.cs`, that is not a test file,
so the toolchain's selection finds no test and the **full** command runs: restore, build of the whole solution, the whole test executable (each step's `scope` in the envelope says `full`).

| Pinned (not varied) | Value |
|---|---|
| Task A, task B | `v2/epoch-3/e4-adapters-coder-hardening/stories/s6-fix-loop-hardening/tasks/t1-turn-order` and `…/t2-no-progress-stop` (both `kind: code`, dod ids `d1 d2 d3`; the fake's one report answers all three) |
| Route | `COAI_ROLES_MODELS` coder = `claude/sonnet` only; the launch argv recorded by the fake has `--model sonnet` and `--add-dir <the job's worktree>` in every job |
| Jobs at once | `COAI_ROLE_JOBS_MAX=2` |
| Fix rounds | `COAI_FIX_ROUNDS=0` (a red round would not be repeated; none was red) |
| Memory ceiling of a check unit | the product's default, `MemoryMax` 6,000 MiB with `MemorySwapMax=0` (`BoundaryJob`) |
| Server home | a folder of the run, with a made-up sign-in line; `.nvm` and `.nuget/packages` of the real home are links in it, which the units get back READ-ONLY (`BoundaryHost.ReadOnlyCaches`), as on the person's own machine. The real home was never written; the real data folder and the real slot folder were never named |
| Data folder, coder root, job folders | folders of the run |
| Order | S1 then P1; the harness has a second pair in the other order (P2 then S2) for when the rule asks for one; it was not asked |
| Cooling | 30 s before each leg; the leg waits for `MemAvailable` ≥ 8 GiB first (up to 15 min) |

**One cell read back per arm (rule `common.measurement` §1).** The serial arm: S1 jobs ran one after the other (`14:52:37 → 15:03:29`, then `15:03:30 → 15:15:06`). The parallel arm: both jobs of P1-again1 ran over the same time (`15:29:55 → 15:41:47` and `15:29:55 → 15:43:04`). In every job the fake was launched
once (`launches 1`), `fixTurns` 0, one round (`turn 0`, green), and `filesChanged` is exactly `A src_mcp/core/E5MeasureProbe.cs`. The full test step ran in every job: 18,757 tests, 0 failed, 18,053 succeeded, 704 skipped.

## The legs (every number)

`T` = wall time from the first `start_role` to the end of the last job. MemAvailable and SwapFree are the sampler's (one reading each second of `/proc/meminfo`; rounded DOWN to a whole MiB); `oom_kill` is `/proc/vmstat` before and after the leg.

| Leg | Kind | Start (UTC) | T | MemAvailable at start | MemAvailable lowest | SwapFree at start | SwapFree lowest | oom_kill before → after | A step ended by its memory ceiling | Another heavy build seen | Void |
|---|---|---|---|---|---|---|---|---|---|---|---|
| S1 | serial | 14:52:36 | 22 m 29.3 s (1,349,269 ms) | 13,553 MiB | 11,078 MiB | 4,095 MiB | 4,091 MiB | 2 → 2 | no | no | no |
| P1 | parallel | 15:15:37 | 13 m 47.2 s (827,212 ms) | 13,349 MiB | 9,274 MiB | 4,095 MiB | 4,095 MiB | 2 → 2 | no | no | **yes**: "the two jobs were not started inside one second (1,810 ms)" |
| P1-again1 | parallel | 15:29:54 | 13 m 10.2 s (790,218 ms) | 13,265 MiB | 8,885 MiB | 4,095 MiB | 4,095 MiB | 2 → 2 | no | no | no |

The counted pair is S1 and P1-again1. The harness measures "started inside one second" as the time the two `start_role` calls took together; in P1 it was 1,810 ms and in P1-again1 841 ms. (The job records say the two jobs of P1 were created 0.76 s apart, so
P1 was not far out; the leg was run again because the harness's rule is stricter, not because of a finding.) P1 is kept above, and it gives the same answer: 1,349,269 / 827,212 = 1.631 with a lowest MemAvailable of 9,274 MiB.

### The jobs of each leg, from their envelopes

Every job: `succeeded`, `green`, `checksState green`, one round, `fixTurns` 0, the step `scope` `full`, every exit code 0.

| Leg | Job | Task | Job start → end (UTC) | Job time | restore | build | test (the step) | tests in the step |
|---|---|---|---|---|---|---|---|---|
| S1 | `r20261130145237-1394323c` | t1-turn-order | 14:52:37 → 15:03:29 | 652.2 s | 3.1 s | 40.2 s | 605.8 s | 18,757 / 0 failed / 704 skipped |
| S1 | `r20261130150330-ac8dabc2` | t2-no-progress-stop | 15:03:30 → 15:15:06 | 695.7 s | 3.9 s | 44.5 s | 644.0 s | same |
| P1 (void) | `r20261130151538-07c51036` | t1-turn-order | 15:15:38 → 15:29:23 | 825.4 s | 8.8 s | 83.5 s | 726.5 s | same |
| P1 (void) | `r20261130151538-9a2370a2` | t2-no-progress-stop | 15:15:39 → 15:28:46 | 787.5 s | 10.0 s | 82.2 s | 686.3 s | same |
| P1-again1 | `r20261130152955-840df6f0` | t1-turn-order | 15:29:55 → 15:41:47 | 712.2 s | 4.8 s | 64.5 s | 639.8 s | same |
| P1-again1 | `r20261130152955-9fedd432` | t2-no-progress-stop | 15:29:55 → 15:43:04 | 789.1 s | 5.0 s | 63.6 s | 716.3 s | same |

In the parallel leg each job took 9 % to 13 % longer than the same job alone (712 s against 652 s, 789 s against 696 s); the gain is that the two ran over the same time. The build is the step that suffers most (64 s against 40 s and 45 s) and the whole-suite step the least.

## The decision, row by row

| Line of `SPEC.md` section A | Needed | Seen (counted pair) | Holds |
|---|---|---|---|
| speed-up, row 1 | 1.45 or more | 1,349,269 / 790,218 = **1.707** | yes |
| lowest MemAvailable, row 1 | 4,608 MiB or more | **8,885 MiB** | yes |
| lowest MemAvailable, the WSL limit | 3,584 MiB or more | 8,885 MiB | yes |
| SwapFree, the WSL limit | falls by 256 MiB at most | fell by 0 MiB (4,095 → 4,095; the serial leg: 4 MiB) | yes |
| oom_kill, the WSL limit | no change | 2 → 2 | yes |
| a step ended by its memory ceiling | none | none (every exit code 0) | yes |
| row 2 (speed-up under 1.15, or a memory line fails) | not the case | not the case | |

So the table gives **GO** (row 1). No second pair was asked for and none was run. The fall of MemAvailable in the parallel leg is 4,380 MiB (13,265 → 8,885) for two jobs, about 2,190 MiB each, and 2,475 MiB in the serial leg for one job at a time.

## Predictions against what was seen

The predictions are in the first commit of this file, written before the first leg.

| Quantity | Predicted | Seen | |
|---|---|---|---|
| `T(S)` of a leg | 24 to 26 min | 22 m 29 s | a little faster (each job 10.9 to 11.6 min: the suite step 10.1 to 10.7 min) |
| `T(P)` of a leg | 15 to 18 min | 13 m 10 s (13 m 47 s in the void leg) | faster than predicted |
| speed-up | 1.4 to 1.7 | 1.707 (1.631 in the void leg) | at the top edge, just over |
| lowest MemAvailable of a parallel leg | 5,500 to 7,500 MiB | 8,885 MiB (9,274 MiB) | more room than predicted: the start was 13,265 MiB, not 11.5 GiB |
| fall of SwapFree | 0 | 0 MiB | as predicted |
| `oom_kill` | no change | no change | as predicted |
| the answer | GO after the first pair, a real chance of a second | GO after the first pair | as predicted |
| the memory estimate of a job with no `memoryMb` | 3,000 MiB | 3,000 MiB (the fall is 2,475 MiB, the rule's floor is 3,000) | as predicted |

## What the measure does not show

- **FakeCli has no model time.** It answers at once, so the 1.707 is a lower bound for a real model: model time runs fully in parallel. For model time `m`, check time `c` and a check speed-up `s ≤ 2`, the whole speed-up `(2m + 2c) / (m + 2c/s)` is never under `s`. The measure gives `s` for the checks (here 1.707 with `c` about 11 min); it does not give `m`.
- **One repository, one machine, one pair.** The repository is this one (18,757 tests, a 40 to 80 s build); the machine is this WSL 2 box with 14 processors and 16 GB. A repository with a light test step would gain less; a heavier one on a smaller machine would run closer to the memory lines. The measure says nothing about three jobs at once.
- **The checks of two jobs only.** There was no merge, no candidate round, no code gate. `T(S)` holds two rounds of checks and `T(P)` holds two rounds run together.
- **The kernel's memory view is the WSL guest's.** `MemAvailable` of the guest is what a coder sees; the Windows host's own pressure was not read.
- **"Another heavy build beside the leg"** is detected by the sampler (every 5 s: a process named `dotnet`, `MSBuild`, `CoaiMcp.Tests`, `testhost`, `VBCSCompiler` or `csc`, in none of the run's units, that used two CPU seconds or more since the last look) and by the lock. It saw nothing. It was never given a positive control; the lock is the stronger evidence.
- The numbers of the sampler were hand-checked against the sample files: the lowest MemAvailable of each leg is the lowest line of its `*.samples.csv` (8,885 MiB is `9,098,476 kB` at second 179 of P1-again1).

### The number the plan asks for beside the gate, NOT a gate

`T(S) / (T(P) + one round of checks alone)`: the second task's candidate round runs after the two parallel jobs, alone. One round of checks alone is the three steps of the second job of S1: 3,892 + 44,490 + 643,988 = 692,370 ms. Then

**1,349,269 / (790,218 + 692,370) = 0.91** (0.89 with the void leg's 827,212 ms).

So with a candidate round that is a whole round of the full suite, the end-to-end gain of two parallel tasks is gone on this repository (0.91 is under 1): the parallel jobs save about 559 s and one more full round costs 692 s. This is the figure the plan said the measure does not hold; it is the reason the
decision-7 and decision-8 rules of `SPEC.md` §1 (a check result belongs to a tree and its inputs; the candidate round runs only when the trees differ) are not a detail for E5, and it needs a real model time to be read at all (FakeCli's `m` is zero, see above). It is information for the lead, not a result of the gate.

### The estimate for a job with no `memoryMb` (section C default)

The fall of MemAvailable in the serial leg: 13,553 − 11,078 = 2,475 MiB. Rounded up to 500 MiB: 2,500; never under 3,000. **The estimate is 3,000 MiB** (`ParallelGateRule.MemoryEstimateMiB`; this repository's own `.coai/toolchain.yaml` already says `memoryMb: 3000`).
The parallel leg's fall was about 2,190 MiB for each of two jobs, so 3,000 each is a reservation with room.

## What was found on the way

1. **Red first.** The rule was written as a stub that throws and its 41 tests were run against it: 41 of 41 failed. After the implementation: 41 passed (the recorded test, a 42nd, is skipped without its variable).
2. **A quick trial of the pieces** (a toolchain that builds and tests nothing, no lock, `COAI_RECORD_PARALLEL_TRIAL=quick`): job green in 4 s, `launches 1`, one file changed. It proved the clone, the submodule, the links, the unit and the fake before any heavy hold.
3. **The first heavy trial failed inside the unit, on my own file.** One job, 11 m 30 s: restore 3.3 s, build 42.2 s, test step 602.6 s, exit 2: 18,757 tests, 1 failed, `LeftoversRepositoryGuardTests.This_repository_passes_the_guard`, because a string of the recorded test named a temp folder (class `raw-temp`, `ATwoTasksInParallelAreMeasuredTests.cs:484`). The job was red, the leg void, the trial ended. The string was reworded
   (commit `01d212f7`), a guard test was added to the script before the heavy step, and the measure ran in a new hold. The lesson for the harness: a new test file is judged by the whole suite inside the unit, so it must satisfy every structural test; the host run of the `*Every*`, `*Leftover*` and `*LinkResolver*` classes had shown the same finding and I had fixed one of the two lines it named.
4. **P1 was void by the harness's own rule** (above) and was run again once.

## The verdict, and what it licenses

On this machine, with FakeCli as the model and the full check round of this repository, two coder jobs started together finish in 58.6 % of the time of the same two one after the other (a speed-up of 1.707), with at least 8,885 MiB of MemAvailable left, no swap used and no OOM kill. By the rule fixed before the run, **GO**: E5 goes on.
The answer is no wider than that: not a statement about a real model's time, about three jobs, about another repository, or about the end-to-end time of a run with candidate rounds (0.91 above).
