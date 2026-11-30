# E5 s1 t1 — two coder jobs in parallel against the same two in series (the measure gate)

Status: **the run is not made yet.** This section was written and committed BEFORE the first leg (rule `common.measurement` §4); the numbers follow it when the run has ended.

## Predictions (written before the run, 2026-11-30)

Basis: one whole round of checks of this repository inside a check unit is about 12 minutes (E4 `RESULTS_s5_this_repository.md`: restore 5 s, build 50 to 58 s, the whole test executable 11 minutes); the test step of a coder job peaked at 2.19 GB in the E2 dry run
(`RESULTS_coder_proof.md`); the machine has 14 processors, 15.6 GiB of memory and 4 GiB of swap, and about 11 to 12 GiB of MemAvailable when it is quiet; each test executable runs at most 8 threads (`xunit.runner.json`), so two of them ask for 16 threads on 14 processors.

| Quantity | Predicted | Why |
|---|---|---|
| `T(S)` of a leg (two jobs one after the other) | 24 to 26 minutes | two rounds of about 12 minutes; FakeCli adds no model time |
| `T(P)` of a leg | 15 to 18 minutes | the build and the restore run together, the two test executables share 14 processors |
| speed-up `T(S) / T(P)` | **1.4 to 1.7** | not 2: the processors, the disk and the 8-thread caps are shared; a suite that waits on timers and processes gains more than one that computes |
| lowest MemAvailable of a parallel leg | 5,500 to 7,500 MiB | 11.5 GiB at the start, minus about 2 × 2.2 GB of test step and the page cache that the kernel gives back |
| fall of SwapFree | 0 | nothing should reach the swap above 3.5 GiB free |
| `oom_kill` | no change | the memory ceiling of a unit is 6,000 MiB, far above 2.2 GB |
| the answer | **GO after the first pair, with a real chance of a second pair** | the speed-up could land between 1.15 and 1.45 |
| the memory estimate of a job with no `memoryMb` | 3,000 MiB | the fall of MemAvailable in a serial leg is expected to be 2 to 3 GiB, and the rule never gives less than 3,000 |
