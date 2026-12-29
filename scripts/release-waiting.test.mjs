// node scripts/run-lib-tests.mjs scripts/release-waiting.test.mjs — what the daily full run decides from (#1185, #1191).
//
// When the count changes (the tag's shape, the manifest key, the git range or the path filter), it could answer
// "nothing waits" every day: daily-full.yml would end green without running one suite, and main would go unchecked
// between two releases with nothing saying so. These cases run the real script against a throwaway repository with two
// release lines and read the decision it hands the workflow ($GITHUB_OUTPUT).
import '../src_vs_code/scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const SCRIPTS = resolve(dirname(fileURLToPath(import.meta.url)), '..', '.github', 'scripts');
const SCRIPT = join(SCRIPTS, 'release-waiting.mjs');
const GIT = ['-c', 'user.name=test', '-c', 'user.email=test@example.invalid', '-c', 'commit.gpgsign=false', '-c', 'tag.gpgsign=false'];

/** Two lines, `alpha` in a/ and `beta` in b/, both tagged at the first commit; `after` runs in the repository next. */
function repository(after) {
  const dir = mkdtempSync(join(tmpdir(), 'release-waiting-'));
  const git = (...args) => execFileSync('git', [...GIT, ...args], { cwd: dir, stdio: 'pipe' });
  const write = (file, text) => {
    mkdirSync(dirname(join(dir, file)), { recursive: true });
    writeFileSync(join(dir, file), text);
  };
  const commit = (file, text) => {
    write(file, text);
    git('add', '-A');
    git('commit', '-q', '-m', `change ${file}`);
  };
  git('init', '-q', '-b', 'main');
  write('release-please-config.json', JSON.stringify({ packages: { a: { component: 'alpha' }, b: { component: 'beta' } } }));
  write('.release-please-manifest.json', JSON.stringify({ a: '1.0.0', b: '2.0.0' }));
  write('a/one.txt', 'a');
  commit('b/one.txt', 'b');
  git('tag', 'alpha-v1.0.0');
  git('tag', 'beta-v2.0.0');
  after({ git, write, commit });
  return dir;
}

function decide(dir) {
  const output = join(dir, '..', `${dir.split(/[\\/]/).pop()}.output`);
  writeFileSync(output, '');
  const run = spawnSync(process.execPath, [SCRIPT, '--repo', dir],
    { encoding: 'utf8', env: { ...process.env, GITHUB_OUTPUT: output, GITHUB_STEP_SUMMARY: '' } });
  return { status: run.status, lines: run.stdout.trim().split('\n'), output: readFileSync(output, 'utf8') };
}

const CASES = [
  {
    name: 'a commit outside every package since the tags: nothing waits',
    after: ({ commit }) => commit('docs/readme.md', 'docs'),
    lines: ['alpha-v1.0.0: 0 commit(s) under a/ since the tag.', 'beta-v2.0.0: 0 commit(s) under b/ since the tag.', 'waiting: false'],
  },
  {
    name: 'a commit under one package since its tag: that line waits',
    after: ({ commit }) => { commit('docs/readme.md', 'docs'); commit('b/two.txt', 'b2'); },
    lines: ['alpha-v1.0.0: 0 commit(s) under a/ since the tag.', 'beta-v2.0.0: 1 commit(s) under b/ since the tag.', 'waiting: true'],
  },
  {
    name: 'a line whose tag is not cut yet waits',
    after: ({ git }) => git('tag', '-d', 'beta-v2.0.0'),
    lines: ['alpha-v1.0.0: 0 commit(s) under a/ since the tag.', 'beta-v2.0.0: not cut yet — counts as waiting.', 'waiting: true'],
  },
  {
    name: 'a line with no version in the manifest waits',
    after: ({ commit }) => commit('.release-please-manifest.json', JSON.stringify({ a: '1.0.0' })),
    lines: ['alpha-v1.0.0: 0 commit(s) under a/ since the tag.', 'beta: no version in the manifest yet — waits for its first release.', 'waiting: true'],
  },
];

for (const { name, after, lines } of CASES) {
  test(name, () => {
    const result = decide(repository(after));

    assert.deepEqual(result.lines, lines);
    assert.equal(result.output, `waiting=${lines.at(-1).endsWith('true')}\n`);
    assert.equal(result.status, 0);
  });
}

// It cannot tell what waits: the run must go red. A "nothing waits" here would be the same silent green as a wrong count.
const UNREADABLE = [
  { name: 'a config with no packages is refused', file: 'release-please-config.json', text: '{}' },
  { name: 'a manifest that is not JSON is refused', file: '.release-please-manifest.json', text: '{' },
];

for (const { name, file, text } of UNREADABLE) {
  test(name, () => {
    const result = decide(repository(({ commit }) => commit(file, text)));

    assert.deepEqual([result.status, result.output], [2, '']);
  });
}

// When the proof of "every suite already passed on this commit" is read too widely, a night that skipped its suites could
// count as a pass: each skip would then prove the next, and main would go unchecked behind green runs. The check runs are
// the ones GitHub listed for c4c1d85f3 (a daily run with skipped suites) with a fast run's verdict beside them.
test('skipped suites and a fast run are no proof that every suite passed; the verdict of a full run is', () => {
  const dir = mkdtempSync(join(tmpdir(), 'full-run-passed-'));
  const check = (name, conclusion) => ({ app: { slug: 'github-actions' }, name, status: 'completed', conclusion, started_at: '2026-12-29T19:40:15Z' });
  const passed = (checkRuns) => {
    const [answer, output] = [join(dir, 'check-runs.json'), join(dir, 'output')];
    writeFileSync(answer, JSON.stringify([{ total_count: checkRuns.length, check_runs: checkRuns.map((run, id) => ({ ...run, id })) }]));
    writeFileSync(output, '');
    execFileSync(process.execPath, [join(SCRIPTS, 'full-run-passed.mjs'), answer], { env: { ...process.env, GITHUB_OUTPUT: output }, stdio: 'pipe' });
    return readFileSync(output, 'utf8');
  };
  const skippedNight = [check('waiting for a release', 'success'), check('suites', 'skipped'), check('build · test · family checks', 'success')];

  assert.equal(passed(skippedNight), 'passed=false\n');
  assert.equal(passed([...skippedNight, check('suites / build · test · family checks', 'success')]), 'passed=true\n');
});
