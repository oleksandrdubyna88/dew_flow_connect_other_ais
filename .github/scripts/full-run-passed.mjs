#!/usr/bin/env node
// full-run-passed.mjs — did every suite already pass on this commit? (daily-full.yml, issue #1191)
//
//   gh api --method GET --paginate --slurp "repos/<owner>/<repo>/commits/<sha>/check-runs" \
//     -f check_name='suites / build · test · family checks' -f filter=all -f per_page=100 > runs.json && node .github/scripts/full-run-passed.mjs runs.json
//
// Exit 0  a decision: `passed: true|false` with its reason; under Actions also `passed=true|false` in $GITHUB_OUTPUT.
// Exit 2  the answer is not what it should be, or not all of it. Nothing is written, and the workflow runs the suites.
//
// THE PROOF is one check run: ci.yml's verdict, under the job `suites` that called it. daily-full.yml and release.yml
// both call it from a job of that name, always FULL, and in a FULL run the verdict is red when any job failed, was
// cancelled or was skipped. Nothing else counts: a fast run's verdict has no `suites / ` in front, and a daily run that
// skipped its suites leaves a skipped `suites` and no verdict at all, however green the run itself is. If one of these
// names changes, the proof is not found and the suites run.

import * as fs from 'node:fs';

const VERDICT = 'suites / build · test · family checks';

/** The decision over the commit's check runs. The verdict that started last decides, and every doubt answers false. */
function decide(checkRuns) {
  const verdicts = checkRuns.filter((run) => run.app?.slug === 'github-actions' && run.name === VERDICT);
  if (verdicts.length === 0) {
    return { passed: false, why: 'no full run on this commit' };
  }
  if (verdicts.some((run) => run.status !== 'completed' || Number.isNaN(Date.parse(run.started_at)))) {
    return { passed: false, why: 'a full run on this commit has not finished' };
  }
  const latest = Math.max(...verdicts.map((run) => Date.parse(run.started_at)));
  const last = verdicts.filter((run) => Date.parse(run.started_at) === latest);

  return {
    passed: last.every((run) => run.conclusion === 'success'),
    why: `the last full run on this commit: ${last.map((run) => `${run.conclusion} ${run.html_url ?? ''}`.trim()).join(', ')}`,
  };
}

/** Every check run of the slurped pages; throws when the answer has another shape or is not complete. */
function checkRunsOf(pages) {
  if (!Array.isArray(pages) || pages.length === 0 || pages.some((page) => !Array.isArray(page?.check_runs))) {
    throw new TypeError('not a list of check-run pages');
  }
  const all = pages.flatMap((page) => page.check_runs);
  // Distinct ones: a list that changed between two pages can repeat a check run and lose another.
  const distinct = new Set(all.map((run) => run.id)).size;
  if (distinct !== all.length || pages.some((page) => page.total_count !== distinct)) {
    throw new RangeError(`${distinct} distinct check runs in ${all.length}, of ${pages.map((page) => page.total_count).join(', ')}`);
  }

  return all;
}

try {
  const { passed, why } = decide(checkRunsOf(JSON.parse(fs.readFileSync(process.argv[2], 'utf8'))));
  console.log(`passed: ${passed} — ${why}`);
  if (process.env.GITHUB_OUTPUT) {
    fs.appendFileSync(process.env.GITHUB_OUTPUT, `passed=${passed}\n`);
  }
} catch (error) {
  console.error(`full-run-passed: could not read the commit's check runs: ${error.message}`);
  process.exitCode = 2;
}
