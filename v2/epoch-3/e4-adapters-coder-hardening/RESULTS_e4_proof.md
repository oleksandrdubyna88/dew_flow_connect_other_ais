# Epic e4-adapters-coder-hardening, story s7 — t3: one real coder job (claude haiku on a pool key) on a repository with no toolchain file

This file holds numbers, ids and command results only. It quotes no prompt, no answer of a model, no key, no token, no environment and no file content of the key folder.

## Short answer

Two paid runs, **0.029133 USD** in all (cap 0.30 USD, cap of runs 2). **Run 1 ran the wrong model** (`sonnet`, not `haiku`) because the task had complexity 3; it is kept here as run 1 and it counts. A recorded change (the task got complexity 1) put the route on `claude/haiku`, and **run 2** is the proof: route `claude/haiku`, answered by `claude-haiku-5-5`, detected toolchain `node` (restore, format, test), **green**, **fixTurns 0**, 12.3 s, **0.002194 USD** as the CLI reported it, key `k-48f7cfb0c731`.

## The rules (written before the first call, from the task and the owner's answer of 2026-11-25)

- At most **2 paid runs** and **0.30 USD** in all, read from the ledger (`usage.jsonl` of the data folder, the lines of the job) after each run; the second run only after a recorded change. Model: claude haiku (sent as `claude-haiku-5-5` by `ClaudeModels`).
- The CLI has no flag that bounds a call in money and coai passes none. So a run is started only when `cap - spent >= guard + allowance`: the guard cancels the job when the ledger sum of the job reaches **0.12 USD**, and the allowance is **0.10 USD** for the one turn in flight (about four times the dearest coder turn measured so far, 0.0727 USD on sonnet in the E2 proof). Run 1: 0.30 - 0 >= 0.22, started. The refusal road was shown before the first call: with a guard of 0.25 the driver printed `REFUSED … the run could pass the cap; no server started` and exited 3.
- A scratch repository with no `.coai/toolchain.yaml` and a planted red test; a stand-in HOME inside the scratch folder (a copy of node 26.12.1 under its `.nvm`, so the check units find node; no sign-in file in it); the person's sign-in file is not used (the proof is the key id of each attempt and of each ledger line, see *Checks after the runs*); the key pool is the one of the data folder `/home/jinx/coai-t3/data`, as in the E2 and E3 proofs. The key folder was not opened, listed, copied, hashed or scanned, no `--keys` verb was run, and `COAI_CLAUDE_KEYS_FILE` was not set (the pool is in the data folder, so there is no keys file to name). The person-sign-in switch is not set, so the jobs ran on pool keys.
- The server got a small environment (PATH, the stand-in HOME, the user bus, the data folder, the coder root and the coder-jobs folder inside the scratch folder, `COAI_ROLES_MODELS` with `haiku` as the only coder model, `COAI_FIX_ROUNDS` 2, `COAI_ROLE_LAUNCHER` systemd-run); nothing of any environment was printed.

## What was run

- Binary: the native-AOT publish of `src_mcp/src/CoaiMcp.csproj` (Release, linux-x64, `-warnaserror`, under the shared lock) of the code of commit `873691ca` of branch `feat/v2-ep3-e4-plan`; later commits changed tests and documents only. `--version` says `0.0.0` (not stamped). claude CLI **2.1.334** (the release does not gate anything).
- Repository of the jobs: a scratch git repository outside `/tmp`: `package.json` (`scripts.test` is `node --test`, one devDependency `prettier`, a `.prettierrc`), an npm lock file made by `npm install --package-lock-only`, `src/slug.js` with a planted bug and `test/slug.test.js` with three tests (before any job: `npm test` exit 1, 1 passed and 2 failed), and a valid work plan of one task (`validate-work`: valid, 1 task). No toolchain file.
- What the real binary says about it, unpaid (`coai-mcp --validate-toolchain <repo>`, exit 0): `state` resolved, `source` detected, one project `package.json` of adapter `node` (facts: npm, lock file `package-lock.json`, runner `node-test`, prettier true), steps `restore` (`npm ci --ignore-scripts`, network host), `format` (`npx --no-install prettier --write --ignore-unknown {file}`, none) and `test` (`npm test`, none), no change between base and head.

## Run 1 (2026-12-01, 22:58 UTC) — the wrong model, kept

| | |
|---|---|
| Job id | r20261201225848-6a92db43 |
| Route (as answered by `start_role`) | `claude/sonnet`, `claude/haiku` |
| What answered | `claude-sonnet-5-5` (attempt 1, model `sonnet`) |
| Why | the task had `complexity: 3`; the bands of `--roles` give complexity 0 to 2 to `haiku` and 3 to 6 to `sonnet`, and the band's model comes first in the route, before the role's list. `COAI_ROLES_MODELS` (haiku only) was honoured as the list; it was not the first entry. I read the route only after the call. |
| State, stop | succeeded, no stop |
| Detected toolchain | `detected`, project `package.json` (node), steps restore:host, format:none, test:none |
| Rounds | 1: round 0 green; test run scope `full` (a detected project has no selected run), one test log |
| Format state | `unchanged` (prettier ran on `src/slug.js`, exit 0, changed nothing, no format commit) |
| fixTurns | 0 (turn 0 made the test green) |
| green | true (`checksState` green, `schemaValid` true; `filesChanged`: `src/slug.js` modified) |
| Wall time | 12.5 s |
| Cost the CLI reported (ledger) | 0.026939 USD (tokens in 23,893 of which 19,308 cached, out 668) |
| Key | k-2b88f1669d85 |
| Ledger total after run 1 | **0.026939 USD** of 0.30 |

This run does not satisfy the task's model rule, so it is not the proof. The money was small and the cap held.

## The recorded change before run 2 (d3)

The task file of the scratch repository got `complexity: 1` (commit `9c3acb8` of the scratch repository), which is inside the haiku band (the small tasks of the E2 proofs had complexity 1 and ran on haiku); the plan stayed valid. The driver also got a check that cancels the job at once when the first model of the route is not `claude/haiku`. Nothing of the product changed. Run 2 only after this record; `cap - spent = 0.273061 >= 0.22`, started.

## Run 2 (2026-12-01, 22:59 UTC) — the proof

| | |
|---|---|
| Job id | **r20261201225956-a7ea7715** |
| Route (as answered by `start_role`) | `claude/haiku` |
| What answered | `claude-haiku-5-5` (attempt 1, model `haiku`; no `model-mismatch` warning) |
| State, stop | succeeded, no stop |
| Detected toolchain | `detected`; project `package.json`, adapter `node`, origin `detected`, `definedByHead` false; steps restore (`npm ci --ignore-scripts`, host), format (`npx --no-install prettier --write --ignore-unknown ./src/slug.js`, none), test (`npm test`, none); `definitionsChanged` false |
| Rounds with scope | 1: round 0 green. The test run of the round: scope `full`, 0 files, exit 0, 384 ms (the step list also holds the restore twice, the second after the formatter's clean tree, as designed) |
| Format state | `unchanged` (1 file given, exit 0, no format commit) |
| fixTurns | **0** (cap 2: `caps.fixRounds` 2, `noProgress` repeats 0) |
| green | **true** (`checksState` green, `schemaValid` true; base `9c3acb81b359`, head `d2a38a0eba85`; `filesChanged`: `src/slug.js` modified) |
| Wall time | **12.3 s** (the job's `startedUtc` to `endedUtc`) |
| Cost the CLI reported (ledger) | **0.002194 USD** (8.7 s, tokens in 28,966 of which 22,309 cached, out 1,281) |
| Key | **k-48f7cfb0c731** (a pool key; the person's sign-in was not used) |
| Ledger total after run 2 | **0.029133 USD** of 0.30 (0.026939 + 0.002194) |

Said plainly: the coder fixed the planted bug in turn 0, so the fix loop (a red round, a fix turn, the same session) did not run in the paid run, and the formatter had nothing to change. Those two are shown by the suite with FakeCli (`TheAdaptersEpicAcceptanceTests` D1: one fix turn that resumes the session of turn 0 and one `style: format (coai)` commit). What the paid run shows is the part FakeCli cannot: a real model on a repository with no toolchain file, the real npm and node (a copy of node 26.12.1 in the stand-in home), the real prettier restored from the registry on the host network and run with only a loopback device, the real console of `node --test`, in the real units.

## The cap, and the end (d3)

- Paid runs: **2 of 2**. Spend: **0.029133 USD of 0.30**, read from the ledger after each run. No third run was started and no run was cancelled by the guard (the highest ledger sum of a job was 0.026939).
- The two jobs ran on the keys `k-2b88f1669d85` and `k-48f7cfb0c731`; no key was refused and no limit stop happened.

## Checks after the runs

- The key folder was not opened, listed, copied, hashed or scanned; no `--keys` verb was run; the jobs' own records hold the key id only. The person's sign-in file was not used. A file time proves only "not written" (its time, 2026-12-01 23:16 CET, is earlier than the first job, 23:58 CET). The proof of "not used" is the pool key id on both attempts (`k-2b88f1669d85`, `k-48f7cfb0c731`) and on both ledger lines, and the code path: a launch with a pool key binds no sign-in file.
- No `coai-*` unit of these jobs is left (the one unit the listing showed belongs to another session's test, job id `t4-…`). The server of each run was stopped by the driver.
- The scratch folders (the repository, the stand-in home with its copy of node, the coder root, the coder-jobs folder, the published binary, the driver and its output) are deleted after this file is committed. The two job folders stay in the data folder `roles/jobs/` under the product's retention (30 days, 200 jobs).

## Deviations

- **The real pool data folder, and no `COAI_CLAUDE_KEYS_FILE`. d1 of t3 is not met as it is written.** d1 asks for a scratch data folder and a claude key named through `COAI_CLAUDE_KEYS_FILE`. The run used the real pool data folder `/home/jinx/coai-t3/data`, as the E2 and E3 proofs did, and did not set `COAI_CLAUDE_KEYS_FILE`. The reason: a keys file would need a copy of key text, and no key text was copied.
- **Every write into that data folder:**
  - two ledger lines (`usage.jsonl`), one for each job;
  - two job folders under `roles/jobs/` (`r20261201225848-6a92db43` and `r20261201225956-a7ea7715`), kept 30 days by the product's retention;
  - four small log files under `logs/2026-12-01/` (the two servers and the two runners);
  - `consultations/health/consultants.json` and one claim file, written again at each server start, from the stand-in home;
  - `coai.db`;
  - the key records of the two keys (last use, number of launches), written by the product's own bookkeeping at each launch.
  - `settings*.json` were not changed.
- **Run 1 ran sonnet, outside the owner's permission.** The owner allowed "haiku". The complexity of the task was 3, so the complexity band put sonnet first in the route, and run 1 was a sonnet call of 0.026939 USD. It was counted, and the cap held (0.029133 USD of 0.30 USD in all).

## Not proved

- A fix turn and a format commit in a paid run (the coder was right at turn 0); a selected run (a detected project has none); a .NET repository with a real model; a repository whose restore needs a private registry.
- A rate: two runs, 12 s each, are a measurement, not a distribution.
