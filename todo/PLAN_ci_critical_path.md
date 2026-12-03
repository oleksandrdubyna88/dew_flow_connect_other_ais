# PLAN — a push is all green in about half the time: the MCP suite runs in shards and the serial jobs are split

> Status: **plan only, nothing implemented yet, 2026-12-03.** Scope: `.github/workflows/ci.yml`, new
> `scripts/test-shards.mjs`, `scripts/ci-times.mjs` and `.github/test-shards.json`, and the guard tests that read `ci.yml`.

Source: proposal P1 of `dew_flow_conventions · research/2026-12-03_speed_up_study.md` (§ 2.1, § 6 row P1, § 7:
this repository first). The owner accepted the study on 2026-12-03. Every `file:line` is `origin/main` at
`67f678f5`. Not changed: `release.yml`, `deploy-*.yml`, branch protection, product code.

Decided while drafting (2026-12-03): the extension job tests once (D2; it keeps every check and is the order of
`release.yml`); caches are a trial with a keep rule (D7, step 5), because they are the smallest lever here;
`SonarCloud Scan` is a follow-up plan if it is the last check (step 6), not part of this one.

## 1. The symptom (measured 2026-12-03)

15 successful `ci` runs on pull requests, first attempts (ids in § 6):

| Job (`ci.yml`) | Median / p90, min | Queue median / p90 | Largest steps (median, min) |
|---|---|---|---|
| macOS · mcp · server · bench (:298) | 39.6 / 46.2 | 5.1 / 8.5 | Test, the whole MCP suite (:365) 35.2; Build 2.2 |
| Windows · mcp (:404) | 38.8 / 42.7 | 0.2 / 4.4 | Test (:475) 35.1; Build 2.7 |
| build · test · family checks (:18) | 22.0 / 23.3 | 1.0 / 11.1 | Test (:57) 11.4; AOT publish 2.1; Formatted 1.9; Build 1.8; Seam 1.5 |
| extension · typecheck · test · package (:537) | 12.4 / 14.0 | 0.6 / 8.7 | Test (:597) 5.5; Package (:603) 5.5 |

- A run takes 47.2 / 51.7 min (p50 / p90, created to last job done) and 114.7 job-minutes.
- One executable takes the time: `CoaiMcp.Tests`, 20,771 tests in one process (12 min on Linux, 39 on Windows,
  43 on macOS; run 47169439927). Restore takes 5 s, 6 s and 39 s. Caches are not where the time is.
- The extension job runs its suite twice: `npm run package` starts `npm run test` again
  (`src_vs_code/package.json:1254`). `release.yml:759-767` tests once, then bundles and packages.
- The family checks run last in a 22-minute job. On main, 6 of 11 Linux failures were `Pin check` (:240).
- `concurrency` (:10-12) cancels a superseded run on a pull request. It also cancels a run on main when the next
  merge comes (runs 47161218254, 46072377938), so that merge has no result.
- Required checks from this workflow: `build · test · family checks`, `extension · typecheck · test · package`,
  `workflows · actionlint` (`.github/branch-protection.json:26-34`; no rulesets). The Windows and macOS jobs are
  not required.

## 2. Design

**D1. Cancel only pull-request runs** (replaces :10-12). A run on main or a manual run has its own group:

```yaml
concurrency:
  group: ci-${{ github.event_name == 'pull_request' && github.ref || github.run_id }}
  cancel-in-progress: ${{ github.event_name == 'pull_request' }}
```

**D2. The extension job tests once.** Job id and name stay. The `Package` step becomes `npm run bundle`, then
`./node_modules/.bin/vsce package --no-dependencies`, after `npm test` in the same job (the order of
`release.yml:759-767`). The local `package` script does not change. Predicted job time: about 7 min.

**D3. The Linux job becomes three parallel jobs and one aggregate.** No step is removed.

| Job id | Name | Steps of today's `build-test` |
|---|---|---|
| `linux-mcp` (matrix `shard`) | `linux · mcp (shard N of 2)` | submodule, node, `npm ci` of the mount, dotnet, Build, Test with the shard file. Shard 1 also: the proof of D5 and the audit self-test (:62) |
| `linux-suites` | `linux · suites · publish · seams` | rules check, Formatted, Build, bench, Team server, old ingest server + ingest suite, AOT publish, `npm ci`, Contract, Seam, Parity |
| `linux-family` | `linux · family checks` | the three ratchets (:171-217), Plan lifecycle, probe script tests, branch-protection selftest, Pin check, Adapter, Gate snippet, Build flags, Workflows parse. A step that needs the .NET build stays in `linux-suites` |
| `build-test` | `build · test · family checks` | the aggregate below |

```yaml
  build-test:
    name: build · test · family checks
    needs: [linux-mcp, linux-suites, linux-family]
    if: always()
    runs-on: ubuntu-latest
    timeout-minutes: 5
    steps:
      - name: Every part succeeded
        env:
          MCP: ${{ needs.linux-mcp.result }}
          SUITES: ${{ needs.linux-suites.result }}
          FAMILY: ${{ needs.linux-family.result }}
        run: '[ "$MCP" = success ] && [ "$SUITES" = success ] && [ "$FAMILY" = success ]'
```

`if: always()` is necessary. Without it, a failed part makes this job *skipped*, and GitHub accepts a skipped
required check. A failed, cancelled or skipped part makes the aggregate red. It does not `need` the Windows or
macOS jobs: that would make them required, which is the owner's separate decision.

**D4. The MCP suite runs in shards on every OS it runs on today.** The job ids `windows` and `macos` stay and get
`strategy: { fail-fast: false, matrix: { shard: [...] } }`. Start values: Windows 4, macOS 3, Linux 2 (the
smallest count with a predicted job of 17 min or less, with 20 % imbalance). `timeout-minutes: 40`. Each shard is
its own runner, so EVERY shard runs checkout, submodules, the SDK and node setup, dependency install, Build, the
response-file step and `Test`, and the steps that state runner facts (Step 0, :418; Arm64, :339). Only a check
that proves something once per run, not per test process, runs in shard 1 (`if: matrix.shard == 1`): bench, Team
server, the audit self-test and the proof of D5. Step 1 of § 7 lists each step of today's job with its place.

`node scripts/test-shards.mjs rsp --os <os> --shard <i> --out "$RUNNER_TEMP/shard.rsp"` writes a response file:

- Input: the base names of `src_mcp/tests/**/*.cs` (a test file `<Name>.cs` holds the class `<Name>`,
  `.coai/toolchain.yaml:29`), and `shards` and `salt` for that OS from `.github/test-shards.json`.
- `bucket = sha256(salt + name) mod N`. Shard i (1 to N−1) gets `--filter-class *.<name>` for bucket i.
  Shard N gets `--filter-not-class *.<name>` for every name in buckets 1 to N−1. So shard N runs bucket 0 and
  every class that has no file of its name. A new class always runs.
- The `Test` step stays in today's shell (pwsh on Windows, :490-493) and runs `CoaiMcp.Tests "@<file>"`.

**D5. The proof that every test runs exactly once**, in CI, in shard 1 of each OS:
`node scripts/test-shards.mjs prove --exe <path> --os <os>` runs `--list-tests` with no filter and once for each
shard file. It fails unless the shard lists, joined, equal the full list and no name is in two lists. It prints
the count for each shard.

**D6. Guards change in the same pull request:**
- `src_vs_code/src/test/sonarExclusions.test.ts:173`: accept the shard form of the run line;
- `src_vs_code/src/test/workflowsStartTestsThroughARunner.test.mjs:52`: unchanged, because the job ids stay;
- `scripts/run-lib-tests.test.mjs:80`: keep the exact run line;
- `src_vs_code/src/test/workflowGuards.test.ts:110`: every new job has a timeout;
- the new guards of § 4.

**D7. Caches: a trial, then a decision** (§ 7 step 5). Rules if one is kept:
- `actions/cache/restore` on every event; exact key, no `restore-keys`.
- Key `ci-npm-<runner.os>-<runner.arch>-node22-<hash of src_vs_code/package-lock.json>`. For NuGet (Windows
  only): `ci-nuget-<os>-<arch>-<hash of global.json, Directory.Packages.props, nuget.config, **/*.csproj>`. There
  is no `packages.lock.json`.
- `actions/cache/save` only on a push to main, and only after a miss.
- Both steps have `continue-on-error: true`, so a miss or a cache-service error never fails a run.
- The paths hold only public packages (`~/.npm`, `~/.nuget/packages`). A fork pull request never saves.
- `release.yml:735` reads another key family, so it never reads a cache this workflow wrote.

## 3. What does not change

Every check of today runs before merge on the same OS. Nothing moves to main or to a schedule. Required check
names, `release.yml`, `deploy-*.yml`, the thread count of a test process (`CoaiMcp.Tests.csproj:47`), the serial
collections, and the start-of-run sweep and end-of-run audit (each shard is one process on its own runner,
`RunTempStart.cs:4-6`).

## 4. Test plan

- `scripts/test-shards.test.mjs` (found by `run-lib-tests.mjs`): for N = 1 to 6, every name is in exactly one
  bucket; shard N excludes exactly the others; N = 1 writes no filter; the result is the same on every OS; `prove`
  with a stand-in program goes red for a name in two shards and for a missing name, and names it.
- New guard: the `shard` matrix of `linux-mcp`, `windows` and `macos` equals `1..shards` of
  `.github/test-shards.json`, and each `Test` step uses the shard file. Watched failing with one shard removed.
- New guard: each required context of `.github/branch-protection.json` that `ci.yml` makes is a job name. If that
  job has `needs`, it has `if: always()` and tests every needed result. Watched failing without `if: always()`.
- New guard: in the `extension` job, `npm test` comes before the bundle and package commands.
- On the pull request, each with its run id in the PR text: a test that fails in one shard makes the aggregate
  red; a shard job cancelled by hand makes it red, not skipped; two pushes in one minute cancel the first run; the
  proof is green on three OS; the sum of the shards' `total:` lines equals the total of the one-process run of the
  same commit.
- After the merge: two merges close together both finish on main.

## 5. Growth budget

| What grows | Size | Who retires it | If interrupted |
|---|---|---|---|
| Jobs for each run | 17, was 8. Predicted 132 job-minutes, was 114.7 | the end of the run; `timeout-minutes` 40 (shards) and 5 (aggregate); D1 cancels superseded PR runs | a cancelled part makes the aggregate red; `gh run rerun --failed` repeats one shard |
| Step-1 reports (`--report-xunit`) | 3 files, under 10 MB each | `retention-days: 3`; the step is removed before the merge | none left |
| Caches, only if step 5 keeps one | npm: 150 MB × 2 OS × 5 live keys = 1.5 GB at most (the lockfile changed 15 times in 30 days). NuGet on Windows: 385 MB × 2 = 0.8 GB | GitHub: 7 days with no read; least recently used first past 10 GB. The store holds 11.1 GB today (28 `Linux-nuget-*` entries of 385 MB from GitHub's dependency submission), so new entries replace those | an interrupted save leaves no entry; the next run on main saves |

## 6. Measures, and the stop rule

Harness: `scripts/ci-times.mjs` (new; it wraps the calls below and prints p50 and p90).

```bash
R=oleksandrdubyna88/dew_flow_connect_other_ais
gh run list -R $R --workflow ci.yml --event pull_request --status success --limit 30 --json databaseId,attempt,createdAt
gh api "repos/$R/actions/runs/<id>/jobs?per_page=100"             # M1: last completed_at − run created_at; queue = started_at − created_at
gh pr list -R $R --state merged --limit 15 --json number,headRefName,createdAt,mergedAt
gh api "repos/$R/actions/runs/<id>/jobs?filter=all&per_page=100"  # M2: sum of completed_at − started_at, all runs and attempts of the PR
gh run list -R $R --workflow ci.yml --branch main --event push --limit 40 --json databaseId,conclusion   # M3, then the jobs call
```

| Measure | Before | Predicted after |
|---|---|---|
| M1 push to all green, ci run wall p50 / p90 | 47.2 / 51.7 min | 22 / 30 min. `SonarCloud Scan` (24.8 min + 1.7 queue) is then the last check: all green about 27 min |
| M2 job-minutes for each merged PR, p50 / p90 (PRs #1072–#1090); for each successful run | 323 / 758; 114.7 | about +15 %: 370 / 870; 132 |
| M3 failures after merge by job, 39 runs on main (2026-11-24 to 12-03) | Linux 11 (6 Pin check, 5 Test); Windows mcp 3 failed, 2 cancelled; macOS 1 failed, 5 cancelled (2 with zero steps); Windows cold start 7 | no new kind of failure; no run on main cancelled by a later merge |

Before ids: 47169439927 47164309978 47161267476 47150983850 47093295757 46990553589 46990512238 46932036462
46928193524 46906790226 46895063414 46841043035 46832010375 46826592061 46806512071.

M4, the share of pull-request `ci` runs (every attempt) that end failed or cancelled for a reason other than a newer
push (a run cancelled by D1 does not count): measured by the harness on the 30 PR runs before step 3 and on all PR
runs of the after-window.

**Stop rule**, after 15 successful pull-request runs and 10 merged pull requests on the new workflow. The change
stays if M1 p50 is 28 min or less, p90 is 36 min or less, the job-minutes of a successful run are 143 or less
(+25 %), M2 for each merged PR (all runs and attempts) is at most +25 % at p50 and p90, and M4 is not higher than
before by more than 5 points. If not: lower the shard count by one on the OS whose queue grew, and measure 15 more runs. If it is still
not better, revert the commit of D3–D5 (D1, D2 and the harness stay) and record the numbers here.

## 7. Build order

1. **Measure on a branch, one push.** Add the tool and its tests. On three OS, show that `--list-tests` obeys the
   filters and `@file` behind `RunTemp.Gate` (`TestEntryPoint.cs:7-10`); if it does not, each shard writes
   `--report-xunit` and one more job compares the reports. Run the suite once for each OS with `--report-xunit`.
   Record here the 20 slowest classes and the predicted time of each shard, and choose `shards` and `salt`.
2. D1 and D2, with their guards.
3. D3, D4, D5, D6 in one pull request, with the red runs of § 4.
4. Measure (§ 6), apply the stop rule, record. Update `research/module_tests.md`.
5. Caches (D7): one trial pull request. Keep a cache only if, over 5 runs, the restore step plus the install or
   build step is 20 s or more shorter. Record the numbers and the decision.
6. If `SonarCloud Scan` is the last check in half or more of the runs of step 4: write a plan for
   `sonarcloud.yml` (coverage in parallel jobs, the scan job keeps its name and uses the same aggregate rule).

## 8. Risks

- **Tests that depend on order or on load.** A shard has fewer classes in one process, so the timing changes. A
  test that needs another class's state then fails: that is a defect to fix, not a reason to move the test. The
  shard of a class is fixed, so the failure repeats with the same response file. Related:
  `todo/PLAN_two_equal_deadlines_race_on_macos.md`.
- **macOS runners.** 2 of 39 runs on main had a macOS job cancelled with zero steps. Three jobs meet this more
  often; a re-run then repeats one shard (about 17 min), not 40.
- **Queue.** The ubuntu queue was 9.9 min or more in 4 of 15 runs. 17 jobs for each run and +15 % minutes can
  make it longer. The aggregate adds one more queue wait to the required Linux check. M1 includes queue time.
- **A shard dropped from the matrix** would lose tests. The matrix guard and D5 stop this.

## 9. Boundary with `PLAN_the_macos_job_fits_its_time_limit.md`

| Item | This plan | That plan |
|---|---|---|
| Durations by test on macOS | step 1, all three OS | uses the report (its step 1) |
| The macOS job inside its limit | D4: three shards, limit 40 | its 10-run check |
| Make slow tests faster; the timing-test todo | no | yes |

Order: this plan first. The same boundary is written in that plan in the pull request of step 1.

## 10. Definition of Done

- [ ] Step 1's numbers are recorded here; `shards` and `salt` come from them.
- [ ] D1–D6 are merged; every guard of § 4 is green and was watched failing; the runs of § 4 are in the PR text.
- [ ] The before and after table of § 6 is filled with the same harness; the stop rule is applied and its result
      is written here.
- [ ] No change to branch protection was necessary: `node .github/scripts/branch-protection.mjs` reports no drift.
- [ ] Steps 5 and 6 are decided from their numbers, and the decisions are recorded.
- [ ] `research/module_tests.md` describes the jobs; the boundary is in both plans; `plan-lifecycle.mjs` is green.

## Changes
