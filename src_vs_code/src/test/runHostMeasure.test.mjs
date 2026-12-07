import '../../scripts/inRunFolder.cjs';
import * as fs from 'node:fs';
import * as path from 'node:path';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { owned } from '../../scripts/owned.mjs';

/**
 * `run-host.mjs measure` (v2 extension.md § 2, epic E2 story S2 task t1): one editor launch per sample, each with a user-data directory, an extensions
 * directory, a workspace and a data directory of its own; COAI_MEASURE=1 and the record file in the launch's environment; a failing sample, a missing
 * ack, a slow activation or an extension that was already active fails the run; the folders are gone before `measure` returns. A sample whose M1 is over
 * its limit is launched again (owner decision 2026-12-07; M8 to M12).
 *
 * The editor is a fake `launch` that writes the record `measureScenario.ts` would write. Whether the real scenario drives a real editor right is what
 * CI's measure jobs prove; what is asserted here is everything the launcher itself decides.
 */

const here = path.dirname(fileURLToPath(import.meta.url));
const script = path.join(here, '..', '..', 'scripts', 'run-host.mjs');
const quiet = () => {};
const T0 = 5_000_000;

/** What the scenario writes for one sample; `m2: null` is a launch whose ack never came. */
function record(sample, { m1 = 15, m2 = 900, startedActive = false, platform = 'linux', hostDelay = 0 } = {}) {
  const marks = [{ name: 'eval', at: T0 - 3000 - hostDelay }, { name: 'activateStart', at: T0 - 3000 }, { name: 'activateReturn', at: T0 - 3000 + m1 }, ...(m2 === null ? [] : [{ name: 'firstData', at: T0 + 700 }, { name: 'ready', at: T0 + m2 - 10 }, { name: 'menuReady', at: T0 + m2 }])];

  return { schema: 1, sample, t0: T0, startedActive, marks, host: { remoteName: null, platform, vscodeVersion: '1.99.0', appName: 'Code' } };
}

/** A launch that behaves as `plan(sample, attempt)` says (`attempt` counts the launches of that sample from 1): a record to write, an error to throw, or both. */
function fakeLaunch(plan, seen = []) {
  return async (options) => {
    const env = options.extensionTestsEnv;
    const sample = Number(env.COAI_MEASURE_SAMPLE);
    const attempt = seen.filter((one) => one.sample === sample).length + 1;
    const arg = (name) => options.launchArgs.find((one) => one.startsWith(`${name}=`))?.slice(name.length + 1);
    seen.push({ options, sample, attempt, profile: arg('--user-data-dir'), extensions: arg('--extensions-dir'), workspace: options.launchArgs[0], data: env.COAI_DATA_DIR, record: env.COAI_MEASURE_OUT, existed: [arg('--user-data-dir'), arg('--extensions-dir'), options.launchArgs[0], env.COAI_DATA_DIR].map((one) => fs.existsSync(one)) });
    const step = plan(sample, attempt);
    if (step.write !== undefined) {
      fs.mkdirSync(path.dirname(env.COAI_MEASURE_OUT), { recursive: true });
      fs.writeFileSync(env.COAI_MEASURE_OUT, JSON.stringify(step.write));
    }
    if (step.fail !== undefined) {
      throw new Error(step.fail);
    }
  };
}

async function run(t, argv, plan, extra = {}) {
  const { measure } = await import(pathToFileURL(script).href);
  const root = owned.ownedDir(t, 'hm');
  const seen = [];
  const errors = [];
  const logs = [];
  const exits = [];
  const realExit = process.exit;
  process.exit = (code) => { exits.push(code); };
  try {
    const code = await measure({ argv, launch: fakeLaunch(plan, seen), bundle: quiet, env: {}, root, onExit: quiet, log: (line) => logs.push(line), error: (line) => errors.push(line), socketLimit: 10_000, ...extra });
    return { code, seen, errors, logs, exits, root };
  } finally {
    process.exit = realExit;
  }
}

test('M1 three samples, three launches: each with its own profile, extensions, workspace and data folder, COAI_MEASURE=1 and its own record; all gone after', async (t) => {
  const out = path.join(owned.ownedDir(t, 'hm-out'), 'result.json');
  const results = path.join(owned.ownedDir(t, 'hm-res'), 'RESULTS.md');
  fs.writeFileSync(results, '| header |\n');
  const { code, seen, errors, exits, root } = await run(t, ['--json', out, '--row', '--label', 'unit', '--commit', 'abc12345'], (sample) => ({ write: record(sample) }),
    { output: { resultsFile: results, now: () => new Date('2026-11-22T10:00:00Z') } });

  assert.equal(code, 0, errors.join('\n'));
  assert.deepEqual(exits, [], 'measure returns the code; only the command line exits');
  assert.equal(seen.length, 3);
  assert.deepEqual(seen.map((one) => one.sample), [1, 2, 3]);
  for (const key of ['profile', 'extensions', 'workspace', 'data', 'record']) {
    assert.equal(new Set(seen.map((one) => one[key])).size, 3, `${key} is new for every sample`);
  }
  for (const one of seen) {
    assert.ok(one.existed.every(Boolean), 'the four folders existed during the launch');
    assert.equal(one.options.extensionTestsEnv.COAI_MEASURE, '1');
    assert.equal(one.options.extensionTestsEnv.COAI_MEASURE_RECORD_ONLY, '0');
    assert.ok(one.options.extensionTestsPath.endsWith(path.join('out', 'test', 'host', 'measureScenario.js')));
    assert.ok(one.options.launchArgs.includes('--disable-extensions'));
    for (const folder of [one.profile, one.extensions, one.workspace, one.data]) assert.equal(path.dirname(folder), path.dirname(one.profile), 'every folder is inside the one run folder');
  }
  const result = JSON.parse(fs.readFileSync(out, 'utf8'));
  assert.equal(result.pass, true);
  assert.equal(result.samples.length, 3);
  assert.deepEqual(result.m2, { min: 900, median: 900, max: 900 });
  assert.equal(fs.readFileSync(results, 'utf8'), '| header |\n| 2026-11-22 | abc12345 | unit | local | linux | 15 | 900 / 900 / 900 | 700 / 700 / 700 | pass |\n');
  assert.deepEqual(fs.readdirSync(root), [], 'the run folder and every claim are gone before measure returns');
});

test('M2 a planted 3 s sleep in activation fails the launch, naming M1', async (t) => {
  const { code, errors } = await run(t, [], (sample) => ({ write: record(sample, { m1: sample === 2 ? 3000 : 15 }) }));

  assert.equal(code, 1);
  assert.match(errors.join('\n'), /M1 max 3000 ms is over the 100 ms limit/);
});

test('M3 an M2 over 2000 ms (Linux) in any one sample fails, a missing ack fails, and the others still ran', async (t) => {
  const slow = await run(t, [], (sample) => ({ write: record(sample, { m2: sample === 3 ? 2400 : 500 }) }));
  assert.equal(slow.code, 1);
  assert.match(slow.errors.join('\n'), /M2 max 2400 ms is over the 2000 ms limit \(linux\)/);

  const missing = await run(t, [], (sample) => ({ write: record(sample, { m2: sample === 1 ? null : 500 }) }));
  assert.equal(missing.code, 1);
  assert.equal(missing.seen.length, 3, 'a sample without an ack does not stop the rest');
  assert.match(missing.errors.join('\n'), /sample 1: no menuReady/);
});

test('M3b the M2 limit is that of the platform, read from the record the editor wrote: Windows 3000 ms, Linux 2000 ms, whatever machine runs this script (owner 2026-11-23)', async (t) => {
  const windows = await run(t, [], (sample) => ({ write: record(sample, { platform: 'win32', m2: sample === 2 ? 3000 : 500 }) }));
  assert.equal(windows.code, 0, windows.errors.join('\n'));
  const windowsSlow = await run(t, [], (sample) => ({ write: record(sample, { platform: 'win32', m2: sample === 2 ? 3000.1 : 500 }) }));
  assert.equal(windowsSlow.code, 1);
  assert.match(windowsSlow.errors.join('\n'), /M2 max 3000\.1 ms is over the 3000 ms limit \(win32\)/);

  const linux = await run(t, [], (sample) => ({ write: record(sample, { platform: 'linux', m2: sample === 2 ? 2000 : 500 }) }));
  assert.equal(linux.code, 0, linux.errors.join('\n'));
  const linuxSlow = await run(t, [], (sample) => ({ write: record(sample, { platform: 'linux', m2: sample === 2 ? 2000.1 : 500 }) }));
  assert.equal(linuxSlow.code, 1);
  assert.match(linuxSlow.errors.join('\n'), /M2 max 2000\.1 ms is over the 2000 ms limit \(linux\)/);
});

test('M4 an extension that was already active is not a cold start', async (t) => {
  const { code, errors } = await run(t, [], (sample) => ({ write: record(sample, { startedActive: sample === 1 }) }));

  assert.equal(code, 1);
  assert.match(errors.join('\n'), /sample 1: the extension was already active/);
});

test('M5 a launch that fails and leaves no record is a failed sample; one that fails after writing its record is read, and still fails', async (t) => {
  const none = await run(t, [], (sample) => (sample === 2 ? { fail: 'the editor did not start' } : { write: record(sample) }));
  assert.equal(none.code, 1);
  assert.match(none.errors.join('\n'), /sample 2: the editor did not start/);
  assert.match(none.errors.join('\n'), /sample 2: the launch left no record/);
  assert.equal(none.seen.length, 3);

  const after = await run(t, [], (sample) => ({ write: record(sample, { m2: null }), fail: 'no fresh menuReady' }));
  assert.equal(after.code, 1);
  assert.match(after.errors.join('\n'), /no menuReady from the sidebar/);
});

test('M6 --record-only is the v1 baseline: no limit, the extension may have been active, and the scenario is told', async (t) => {
  const { code, seen } = await run(t, ['--record-only'], (sample) => ({ write: { ...record(sample, { m2: 7000, startedActive: true }), marks: [{ name: 'ready', at: T0 + 7000 }] } }));

  assert.equal(code, 0);
  assert.equal(seen[0].options.extensionTestsEnv.COAI_MEASURE_RECORD_ONLY, '1');
});

test('M7 --samples chooses how many launches, and a bad flag is refused before any folder is made', async (t) => {
  const two = await run(t, ['--samples', '2'], (sample) => ({ write: record(sample) }));
  assert.equal(two.seen.length, 2);
  assert.equal(two.code, 0);

  const bad = await run(t, ['--sample', '2'], () => ({}));
  assert.equal(bad.code, 64);
  assert.equal(bad.seen.length, 0);
  assert.match(bad.errors.join('\n'), /unknown flag --sample/);
});

/** The slow launch of a sample is one with a stall in it; every other launch is clean. */
const slow = (sample, attempt, which, m1 = 316.9) => record(sample, { m1: sample === which.sample && attempt <= which.slowLaunches ? m1 : 12, hostDelay: 40 });

test('M8 a sample whose first launch was slowed by the host is launched again; the fast launch counts, both are printed, and the verdict is about the counted launches (owner decision 2026-12-07)', async (t) => {
  const out = path.join(owned.ownedDir(t, 'hm-out'), 'result.json');
  const { code, seen, errors, logs, root } = await run(t, ['--json', out], (sample, attempt) => ({ write: slow(sample, attempt, { sample: 1, slowLaunches: 1 }) }));

  assert.equal(code, 0, errors.join('\n'));
  assert.deepEqual(seen.map((one) => [one.sample, one.attempt]), [[1, 1], [1, 2], [2, 1], [3, 1]], 'sample 1 was launched twice, the others once, and no launch comes before sample 1');
  for (const key of ['profile', 'extensions', 'workspace', 'data', 'record']) {
    assert.equal(new Set(seen.map((one) => one[key])).size, 4, `${key} is new for every launch, a re-launch included`);
  }
  assert.ok(seen.every((one) => one.existed.every(Boolean)), 'the four folders existed during every launch');
  const text = logs.join('\n');
  assert.match(text, /sample 1 attempt 1\/3: M1 316\.9 ms, host delay 40 ms, M2 900 ms .*over the 100 ms limit, launched again/);
  assert.match(text, /sample 1 attempt 2\/3: M1 12 ms, host delay 40 ms, M2 900 ms .*counted/);
  assert.match(text, /sample 2 attempt 1\/3: M1 12 ms/);
  assert.match(text, /M1 12 ms max/, 'the summary line is about the counted launches');
  const result = JSON.parse(fs.readFileSync(out, 'utf8'));
  assert.equal(result.samples.length, 3, 'a re-launched sample is still one sample');
  assert.deepEqual(result.samples.map((one) => one.m1), [12, 12, 12]);
  assert.equal(result.m1.max, 12);
  assert.deepEqual(fs.readdirSync(root), [], 'every launch\'s folders are gone');

  const twice = await run(t, [], (sample, attempt) => ({ write: slow(sample, attempt, { sample: 2, slowLaunches: 2 }) }));
  assert.equal(twice.code, 0, twice.errors.join('\n'));
  assert.deepEqual(twice.seen.map((one) => one.sample), [1, 2, 2, 2, 3], 'the third launch is the last one and it counts when it is within the limit');
});

test('M9 three launches of one sample over the M1 limit fail it, as before: three launches, no fourth, all three printed, the last one is judged', async (t) => {
  const { code, seen, errors, logs } = await run(t, [], (sample, attempt) => ({ write: record(sample, { m1: sample === 2 ? 100 + 50 * attempt : 12 }) }));

  assert.equal(code, 1);
  assert.deepEqual(seen.map((one) => one.sample), [1, 2, 2, 2, 3], 'at most three launches per sample');
  const text = logs.join('\n');
  assert.match(text, /sample 2 attempt 1\/3: M1 150 ms/);
  assert.match(text, /sample 2 attempt 2\/3: M1 200 ms/);
  assert.match(text, /sample 2 attempt 3\/3: M1 250 ms, .*over the 100 ms limit on all 3 launches/);
  assert.match(errors.join('\n'), /M1 max 250 ms is over the 100 ms limit/);
});

test('M10 only an M1 over its limit is launched again: exactly 100 ms is within it, a failed launch, a record without marks, an M2 over its limit and an extension that was already active are not', async (t) => {
  const edge = await run(t, [], (sample, attempt) => ({ write: record(sample, { m1: attempt === 1 && sample === 1 ? 100 : 12 }) }));
  assert.equal(edge.code, 0, edge.errors.join('\n'));
  assert.equal(edge.seen.length, 3, 'M1 equal to the limit is not over it');
  const over = await run(t, [], (sample, attempt) => ({ write: record(sample, { m1: attempt === 1 && sample === 1 ? 100.1 : 12 }) }));
  assert.equal(over.seen.length, 4, 'M1 just over the limit is launched again');

  const failedWithoutRecord = await run(t, [], (sample) => (sample === 1 ? { fail: 'the editor did not start' } : { write: record(sample) }));
  assert.equal(failedWithoutRecord.code, 1);
  assert.equal(failedWithoutRecord.seen.length, 3, 'a launch that fails is a failure, not a re-launch');
  assert.match(failedWithoutRecord.errors.join('\n'), /sample 1: the editor did not start/);

  const failedAfterASlowRecord = await run(t, [], (sample) => ({ write: record(sample, { m1: sample === 1 ? 300 : 12 }), ...(sample === 1 ? { fail: 'the scenario failed' } : {}) }));
  assert.equal(failedAfterASlowRecord.code, 1);
  assert.equal(failedAfterASlowRecord.seen.length, 3, 'a launch that fails after a slow M1 is not launched again either');
  assert.match(failedAfterASlowRecord.errors.join('\n'), /sample 1: the scenario failed/);
  assert.match(failedAfterASlowRecord.errors.join('\n'), /M1 max 300 ms is over the 100 ms limit/);

  const noMarks = await run(t, [], (sample) => ({ write: { ...record(sample), marks: [{ name: 'eval', at: T0 - 3000 }] } }));
  assert.equal(noMarks.code, 1);
  assert.equal(noMarks.seen.length, 3, 'a record in which M1 cannot be read is a failure, not a re-launch');
  assert.match(noMarks.errors.join('\n'), /M1 cannot be read/);

  const slowM2 = await run(t, [], (sample) => ({ write: record(sample, { m2: sample === 3 ? 2400 : 500 }) }));
  assert.equal(slowM2.code, 1);
  assert.equal(slowM2.seen.length, 3, 'an M2 over its limit is not launched again');
  assert.match(slowM2.errors.join('\n'), /M2 max 2400 ms is over the 2000 ms limit/);

  const slowBoth = await run(t, [], (sample, attempt) => ({ write: record(sample, { m1: sample === 1 && attempt === 1 ? 300 : 12, m2: sample === 1 ? 2400 : 500 }) }));
  assert.equal(slowBoth.seen.length, 4, 'a launch with a slow M1 and a slow M2 is launched again for the M1');
  assert.equal(slowBoth.code, 1, 'and the launch that counts is still judged on its M2');
  assert.match(slowBoth.errors.join('\n'), /M2 max 2400 ms/);

  const active = await run(t, [], (sample) => ({ write: record(sample, { startedActive: sample === 1 }) }));
  assert.equal(active.seen.length, 3);
  assert.match(active.errors.join('\n'), /sample 1: the extension was already active/);

  const activeAndSlow = await run(t, [], (sample, attempt) => ({ write: record(sample, { startedActive: sample === 1 && attempt === 1, m1: sample === 1 && attempt === 1 ? 300 : 12 }) }));
  assert.equal(activeAndSlow.seen.length, 3, 'a record of an extension that was already active is not a stall: no re-launch hides it');
  assert.equal(activeAndSlow.code, 1);
  assert.match(activeAndSlow.errors.join('\n'), /sample 1: the extension was already active/);
});

test('M11 --record-only never launches again: it has no limit to be over', async (t) => {
  const { code, seen } = await run(t, ['--record-only'], (sample) => ({ write: record(sample, { m1: 3000 }) }));

  assert.equal(code, 0);
  assert.equal(seen.length, 3);
});

test('M12 there is no uncounted launch before sample 1 (the warm-up of the first version of this fix was dropped when the re-launch came: it is the re-launch, only when needed)', async (t) => {
  const { seen } = await run(t, [], (sample) => ({ write: record(sample) }));

  assert.equal(seen.length, 3);
  assert.equal(seen[0].sample, 1);
  assert.equal(seen[0].options.extensionTestsEnv.COAI_MEASURE_SAMPLE, '1');
});
