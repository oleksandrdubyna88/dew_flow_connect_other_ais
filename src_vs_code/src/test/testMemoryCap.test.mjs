import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import { spawnSync } from 'node:child_process';
import { totalmem } from 'node:os';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

import { discover, nodeTestArgs, runNodeTests, TEST_CONCURRENCY, testEnv } from '../../scripts/run-tests.mjs';
import heapCapReporter, { lineFor, report } from '../../scripts/heapCapReporter.mjs';
import { capOf, heapCapMb, MAX_HEAP_MB, MIN_HEAP_MB, testEnv as sharedTestEnv } from '../../scripts/testHeapCap.mjs';

/**
 * Every test process runs under a heap cap, and a process that reaches it FAILS (owner rule, 2026-12-05).
 *
 * <p>The day: one node test grew to 13.5 GB, the OOM killer ran, and WSL went down twice. A cap on V8's old space makes the runaway die small, with
 * "JavaScript heap out of memory"; `heapCapReporter` names that death as the failure of its FILE, with the cap, and nothing runs the file again.
 * What is proven here: the arithmetic and the environment it makes (A); the line the reporter writes for each way a file can die, and the ones it must NOT write (B);
 * that the real runner path, given a small cap, ends a real runaway as exactly that failure, quickly (C); that the runaway cannot be started by anything else (D);
 * and that every runner that starts `node --test` makes its environment through the one helper (E).</p>
 */

const pkg = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const fixture = path.join(pkg, 'src', 'test', 'fixtures', 'heapRunaway.test.mjs');
const plainFixture = path.join(pkg, 'src', 'test', 'fixtures', 'plainFailure.test.mjs');
const read = (...parts) => fs.readFileSync(path.join(...parts), 'utf8').replace(/\r\n/g, '\n');
const MB = 1024 * 1024;

// ---- A. the cap and the environment

test('A1 the cap is half the memory shared among the workers, clamped to 256..4096 MB at both ends, and never above its share on a small host', () => {
  assert.equal(heapCapMb({ totalMb: 32_000, concurrency: 4 }), 4000, 'in the middle: floor(32000 / (2 * 4))');
  assert.equal(heapCapMb({ totalMb: 24_000, concurrency: 8 }), 1500, 'in the middle: floor(24000 / 16)');
  assert.equal(heapCapMb({ totalMb: 4000, concurrency: 8 }), 256, 'floor(4000 / 16) = 250 is below the floor, so the floor');
  assert.equal(heapCapMb({ totalMb: 4608, concurrency: 8 }), 288, 'above the floor the share itself');
  assert.equal(heapCapMb({ totalMb: 2048, concurrency: 8 }), 256, 'a low-memory 2 GB host with 8 workers: the share is 128 MB, so the floor of 256 — and never the 1024 an earlier floor would have given (eight times that is the whole machine)');
  assert.ok(heapCapMb({ totalMb: 8192, concurrency: 8 }) <= 8192 / (2 * 8), 'with a share of 512 the cap is not lifted above it');
  assert.equal(heapCapMb({ totalMb: 1_000_000, concurrency: 1 }), MAX_HEAP_MB, 'a large one stops at the ceiling');
  assert.equal(heapCapMb({ totalMb: 512, concurrency: 1 }), 256, 'a share of exactly 256 is the floor');
  assert.equal(heapCapMb({ totalMb: 100, concurrency: 1 }), MIN_HEAP_MB, 'a share below the floor is lifted to it — the one case where the cap exceeds the share');
  assert.deepEqual([MIN_HEAP_MB, MAX_HEAP_MB], [256, 4096]);
  assert.throws(() => heapCapMb({ totalMb: 8000 }), /worker count/, 'the worker count is required, never guessed');
  assert.throws(() => heapCapMb({ totalMb: 8000, concurrency: 0 }), /worker count/);
});

test('A2 the runner binds the cap to ITS worker count and the real memory of the machine', () => {
  const env = testEnv({});
  assert.equal(capOf(env.NODE_OPTIONS), heapCapMb({ totalMb: totalmem() / MB, concurrency: TEST_CONCURRENCY }));
  assert.ok(capOf(env.NODE_OPTIONS) >= MIN_HEAP_MB && capOf(env.NODE_OPTIONS) <= MAX_HEAP_MB);
});

test('A3 testEnv appends the flag to NODE_OPTIONS and answers a NEW object — process.env and the base are untouched', () => {
  const processBefore = JSON.stringify(process.env);
  const base = Object.freeze({ PATH: '/bin', NODE_OPTIONS: '--no-warnings --import ./x.mjs' });
  const made = sharedTestEnv(base, { totalMb: 16_000, concurrency: 8 });
  assert.equal(made.NODE_OPTIONS, '--no-warnings --import ./x.mjs --max-old-space-size=1000');
  assert.equal(made.PATH, '/bin', 'the rest of the environment comes along');
  assert.notEqual(made, base);
  assert.equal(base.NODE_OPTIONS, '--no-warnings --import ./x.mjs');
  assert.equal(JSON.stringify(process.env), processBefore, 'process.env is not mutated');
  const fromProcess = testEnv();
  assert.notEqual(fromProcess, process.env);
  assert.equal(JSON.stringify(process.env), processBefore, 'not even when it is the base');
  assert.equal(sharedTestEnv({}, { capMb: 300 }).NODE_OPTIONS, '--max-old-space-size=300', 'with no NODE_OPTIONS the flag stands alone, no leading space');
});

test('A4 a smaller cap already in NODE_OPTIONS stays; a larger one is lowered; the flag is written once', () => {
  const smaller = sharedTestEnv({ NODE_OPTIONS: '--max-old-space-size=512 --no-warnings' }, { totalMb: 16_000, concurrency: 8 });
  assert.equal(capOf(smaller.NODE_OPTIONS), 512, 'the existing 512 is smaller than 1000');
  assert.equal(smaller.NODE_OPTIONS, '--no-warnings --max-old-space-size=512');
  const larger = sharedTestEnv({ NODE_OPTIONS: '--max-old-space-size=8192 --no-warnings' }, { totalMb: 16_000, concurrency: 8 });
  assert.equal(larger.NODE_OPTIONS, '--no-warnings --max-old-space-size=1000', 'a limit somebody set is only ever LOWERED');
  const spellings = sharedTestEnv({ NODE_OPTIONS: '--max_old_space_size=9000 --max-old-space-size=700' }, { capMb: 800 });
  assert.equal(spellings.NODE_OPTIONS, '--max-old-space-size=700', 'both spellings are seen, the smallest wins, and one flag is left');
  const separate = sharedTestEnv({ NODE_OPTIONS: '--no-warnings --max-old-space-size 700' }, { capMb: 800 });
  assert.equal(separate.NODE_OPTIONS, '--no-warnings --max-old-space-size 700 --max-old-space-size=800', 'node refuses a SEPARATE value for this flag ("illegal value"), so it is not a cap and its bytes are not ours to change');
  assert.equal(sharedTestEnv({ NODE_OPTIONS: '--max-old-space-size=700' }, { capMb: 64 }).NODE_OPTIONS, '--max-old-space-size=64', 'an explicit smaller cap lowers it');
  assert.equal(capOf('--max-old-space-size=abc'), undefined, 'a value that is not a number names no cap');
  assert.equal(capOf(undefined), undefined);
});

test('A4b NODE_OPTIONS keeps every other byte, and follows node\'s own quoting: a quoted value is a value, never a flag', () => {
  const spaced = '--require "/tmp/my  setup.cjs" --no-warnings';
  assert.equal(sharedTestEnv({ NODE_OPTIONS: spaced }, { capMb: 300 }).NODE_OPTIONS, `${spaced} --max-old-space-size=300`, 'a quoted path with two spaces survives exactly');
  const inside = '--require "/tmp/a --max-old-space-size=1 b.cjs"';
  assert.equal(sharedTestEnv({ NODE_OPTIONS: inside }, { capMb: 300 }).NODE_OPTIONS, `${inside} --max-old-space-size=300`, 'flag-like text inside a quoted value is not a flag: not removed, not counted');
  assert.equal(capOf(inside), undefined);
  const escaped = '--require "/tmp/q\\" --max-old-space-size=1 x"';
  assert.equal(capOf(escaped), undefined, 'a backslash-escaped quote does not end the string (node\'s rule)');
  assert.equal(sharedTestEnv({ NODE_OPTIONS: escaped }, { capMb: 300 }).NODE_OPTIONS, `${escaped} --max-old-space-size=300`);
  assert.equal(capOf('--max-old-space-size="100"'), 100, 'node strips the quotes of a token: a quoted flag is still the flag');
  assert.equal(sharedTestEnv({ NODE_OPTIONS: '--a  --max-old-space-size=900   --b' }, { capMb: 300 }).NODE_OPTIONS, '--a  --b --max-old-space-size=300', 'the spacing of what stays is kept');
  assert.equal(sharedTestEnv({ NODE_OPTIONS: '--a --max-old-space-size=900' }, { capMb: 300 }).NODE_OPTIONS, '--a --max-old-space-size=300', 'a flag at the end takes its leading space with it');
});

test('A4c an existing --max-old-space-size=0 is V8\'s default, not a cap: it is replaced, never kept as the "smaller"', () => {
  assert.equal(capOf('--max-old-space-size=0'), undefined);
  assert.equal(sharedTestEnv({ NODE_OPTIONS: '--max-old-space-size=0 --no-warnings' }, { capMb: 300 }).NODE_OPTIONS, '--no-warnings --max-old-space-size=300');
  assert.equal(capOf('--max-old-space-size=0 --max-old-space-size=500'), 500, 'a zero beside a real cap leaves the real cap');
  assert.equal(sharedTestEnv({ NODE_OPTIONS: '--max-old-space-size=0 --max-old-space-size=500' }, { capMb: 300 }).NODE_OPTIONS, '--max-old-space-size=300');
});

test('A5 an explicit cap must be a whole number of at least 1 MB', () => {
  for (const bad of [0, -5, 1.5, Number.NaN]) {
    assert.throws(() => sharedTestEnv({}, { capMb: bad }), /whole number/, String(bad));
  }
});

// ---- B. what the reporter says

const fileFail = (name, error) => ({ type: 'test:fail', data: { name, nesting: 0, file: path.join('/x', name), details: { type: 'test', error } } });
const stderrOf = (name, message) => ({ type: 'test:stderr', data: { file: path.join('/x', name), message } });
async function collect(events, env) {
  const out = [];
  for await (const chunk of report((async function* () { yield* events; })(), env)) out.push(chunk);
  return out.join('');
}

test('B1 a file V8 aborted names the file and the cap only when V8 said it ran out of heap', async () => {
  const env = { NODE_OPTIONS: '--max-old-space-size=2048' };
  const expected = 'plansPage.test.js: stopped at the 2048 MB heap cap — a test that grows without bound fails';
  const heapWords = stderrOf('plansPage.test.js', 'FATAL ERROR: Ineffective mark-compacts near heap limit Allocation failed - JavaScript heap out of memory\\n');
  for (const [how, error] of [['by signal', { failureType: 'testCodeFailure', exitCode: undefined, signal: 'SIGABRT' }], ['by exit code', { failureType: 'testCodeFailure', exitCode: 134, signal: undefined }], ['with another code (Windows)', { failureType: 'testCodeFailure', exitCode: 1, signal: undefined }]]) {
    const said = await collect([heapWords, fileFail('plansPage.test.js', error)], env);
    assert.ok(said.startsWith(`${expected}\n`), `${how}: ${said}`);
  }
});

test('B1b an abort WITHOUT V8\'s heap words is not called a heap cap — it gets a line of its own', async () => {
  const env = { NODE_OPTIONS: '--max-old-space-size=2048' };
  const bySignal = await collect([fileFail('crash.test.js', { failureType: 'testCodeFailure', exitCode: undefined, signal: 'SIGABRT' })], env);
  assert.ok(bySignal.startsWith('crash.test.js: aborted (SIGABRT) without a heap-limit message\n'), bySignal);
  const byCode = await collect([fileFail('crash.test.js', { failureType: 'testCodeFailure', exitCode: 134, signal: undefined })], env);
  assert.ok(byCode.startsWith('crash.test.js: aborted (exit code 134) without a heap-limit message\n'), byCode);
  assert.doesNotMatch(bySignal + byCode, /heap cap/, 'neither names a cap');
  assert.equal(lineFor(fileFail('crash.test.js', { signal: 'SIGABRT', exitCode: undefined }).data, { cap: 64 }), 'crash.test.js: aborted (SIGABRT) without a heap-limit message');
});

test('B2 the lines are said again at the end, where the reader of a long log looks', async () => {
  const said = await collect([
    stderrOf('a.test.js', 'JavaScript heap out of memory\n'), fileFail('a.test.js', { signal: 'SIGABRT', exitCode: undefined }),
    stderrOf('b.test.js', 'JavaScript heap out of memory\n'), fileFail('b.test.js', { signal: 'SIGABRT', exitCode: undefined }),
  ], { NODE_OPTIONS: '--max-old-space-size=64' });
  const lines = said.split('\n').filter((line) => line.includes('heap cap'));
  assert.equal(lines.length, 4, said);
  assert.match(said, /2 test file\(s\) stopped by a limit:/);
});

test('B3 a file the runner\'s timeout stopped, and one the machine killed, are each a line of their own', async () => {
  const timeout = await collect([fileFail('slow.test.js', { failureType: 'testTimeoutFailure', code: 'ERR_TEST_FAILURE' })], {});
  assert.match(timeout, /^slow\.test\.js: stopped by the runner's timeout — a test that does not end fails\n/);
  const killed = await collect([fileFail('big.test.js', { failureType: 'testCodeFailure', exitCode: undefined, signal: 'SIGKILL' })], { NODE_OPTIONS: '--max-old-space-size=1024' });
  assert.match(killed, /^big\.test\.js: killed \(SIGKILL\) beyond the heap cap/);
});

test('B4 a failure that is NOT a limit says nothing — an ordinary failing file, a failing test, a heap message with no dead process', async () => {
  const env = { NODE_OPTIONS: '--max-old-space-size=1024' };
  assert.equal(await collect([fileFail('a.test.js', { failureType: 'testCodeFailure', exitCode: 1, signal: undefined })], env), '', 'a file that exited 1');
  assert.equal(await collect([{ type: 'test:fail', data: { name: 'one assertion', nesting: 1, file: '/x/a.test.js', details: { type: 'test', error: new Error('boom') } } }], env), '', 'a failing test inside a file');
  assert.equal(await collect([
    stderrOf('a.test.js', 'a test printed: JavaScript heap out of memory\n'),
    { type: 'test:pass', data: { name: 'a.test.js', nesting: 0, file: '/x/a.test.js' } },
  ], env), '', 'the words alone are not a death');
  assert.equal(lineFor({ name: 'x', details: {} }), null, 'an event with no file');
  // The teeth: with the heap words the same exit-1 file IS named — so the silence above is not a reporter that never speaks.
  assert.notEqual(await collect([stderrOf('a.test.js', 'JavaScript heap out of memory\n'), fileFail('a.test.js', { exitCode: 1, signal: undefined })], env), '');
});

test('B5 the cap in the line is the one this process was started with, and the reporter is a node reporter', async () => {
  assert.equal(typeof heapCapReporter, 'function');
  assert.match(lineFor(fileFail('c.test.js', { signal: 'SIGABRT', exitCode: undefined }).data, { cap: 4096, seenHeapText: true }), /stopped at the 4096 MB heap cap/);
  assert.match(lineFor(fileFail('c.test.js', { signal: 'SIGABRT', exitCode: undefined }).data, { seenHeapText: true }), /stopped at its heap cap/, 'with no cap known it does not invent a number');
  const args = nodeTestArgs(['a.test.js'], ['--test-timeout=5']);
  const index = args.findIndex((arg) => arg.startsWith('--test-reporter=file:'));
  assert.ok(index > 0, JSON.stringify(args));
  assert.deepEqual(args.slice(index - 2, index + 2), ['--test-reporter=spec', '--test-reporter-destination=stdout', args[index], '--test-reporter-destination=stderr']);
  const module = await import(args[index].slice('--test-reporter='.length));
  assert.equal(module.default, heapCapReporter, 'the URL the runner passes loads this very reporter');
});

// ---- C. the real runner path, over a real runaway

/** The environment the nested `node --test` needs: this process is itself under `node --test`, and a child that inherits its context takes itself for a worker and runs nothing. */
function nestedBase(extra = {}) {
  const env = { ...process.env, ...extra };
  delete env.NODE_TEST_CONTEXT;
  return env;
}
/** The cap the child will really have: the explicit one, or a smaller one `env` already carries (the helper only ever lowers a limit). */
const effectiveCap = (env, capMb) => Math.min(capMb, capOf(env.NODE_OPTIONS) ?? capMb);
const bounded = { encoding: 'utf8', stdio: 'pipe', timeout: 60_000, killSignal: 'SIGKILL', maxBuffer: 16 * MB };

test('C1 a runaway file stops at a SMALL cap through the real runner path: one failed file, the message names it and the cap, no retry, quickly', () => {
  const calls = [];
  const started = Date.now();
  const base = nestedBase({ COAI_HEAP_RUNAWAY_FIXTURE: '1' });
  const cap = effectiveCap(base, 64);
  const result = runNodeTests([fixture], {
    capMb: 64, env: base, spawnOptions: bounded,
    spawn: (...args) => { calls.push(args); return spawnSync(...args); },
  });
  const seconds = (Date.now() - started) / 1000;
  const said = `${result.stdout}\n${result.stderr}`;

  assert.equal(result.status, 1, `the run FAILS (status ${result.status}, signal ${result.signal}):\n${said.slice(-1500)}`);
  assert.match(result.stderr, new RegExp(`heapRunaway\\.test\\.mjs: stopped at the ${cap} MB heap cap — a test that grows without bound fails`), said.slice(-1800));
  assert.match(said, /JavaScript heap out of memory/, 'V8 itself gave up: the cap, not a thrown error, ended the file');
  assert.match(result.stdout, /✖ \S*heapRunaway\.test\.mjs/, 'spec still reports the file as failed beside the line');
  assert.equal(calls.length, 1, 'the child was started once — a cap hit is never retried');
  assert.equal(capOf(calls[0][2].env.NODE_OPTIONS), cap, 'the child had the effective cap in its environment (64, or a smaller one the parent already carried)');
  assert.ok(seconds < 30, `it ended in ${seconds} s`);
});


test('C1b a smaller cap the parent already carries is the one the child has and the line names — the helper only lowers', () => {
  const base = nestedBase({ COAI_HEAP_RUNAWAY_FIXTURE: '1', NODE_OPTIONS: '--max-old-space-size=48' });
  const result = runNodeTests([fixture], { capMb: 64, env: base, spawnOptions: bounded });
  assert.equal(result.status, 1, `${result.stdout}\n${result.stderr}`.slice(-1500));
  assert.match(result.stderr, /heapRunaway\.test\.mjs: stopped at the 48 MB heap cap — a test that grows without bound fails/, result.stderr.slice(-1500));
});

test('C2 a file that dies of something else is not called a heap death — a COMMITTED fixture that just throws, no code is generated', () => {
  assert.ok(fs.existsSync(plainFixture), 'the committed fixture is there to be run');
  const result = runNodeTests([plainFixture], { capMb: 64, env: nestedBase(), spawnOptions: bounded });
  assert.equal(result.status, 1, result.stdout + result.stderr);
  assert.doesNotMatch(result.stderr, /heap cap|aborted/, 'a thrown error is a failure of a test, not a cap hit');
  assert.match(result.stdout, /✖ fails/);
});

test('C3 the runaway REFUSES when it is not asked for, and when the heap cap is not small — nothing allocated', () => {
  const unasked = runNodeTests([fixture], { capMb: 64, env: nestedBase({ COAI_HEAP_RUNAWAY_FIXTURE: '' }), spawnOptions: bounded });
  assert.equal(unasked.status, 1);
  assert.match(unasked.stdout + unasked.stderr, /refused to start: COAI_HEAP_RUNAWAY_FIXTURE=1 is not set/);
  assert.doesNotMatch(unasked.stdout + unasked.stderr, /out of memory|stopped at the/);

  const uncapped = runNodeTests([fixture], { capMb: 4096, env: nestedBase({ COAI_HEAP_RUNAWAY_FIXTURE: '1', NODE_OPTIONS: '' }), spawnOptions: bounded });
  assert.equal(uncapped.status, 1);
  assert.match(uncapped.stdout + uncapped.stderr, /refused to start: V8's heap limit here is \d+ MB, above 512 MB/);
  assert.doesNotMatch(uncapped.stdout + uncapped.stderr, /out of memory|stopped at the/);
});

// ---- D. the runaway is reachable by nothing else

test('D1 the runaway is outside every glob and discovery of the runner, and it still carries the guard import', () => {
  const found = discover(pkg);
  for (const file of [...found.compiled, ...found.sources]) {
    assert.notEqual(path.basename(file), 'heapRunaway.test.mjs', file);
    assert.notEqual(path.dirname(file), path.dirname(fixture), file);
  }
  assert.ok(found.sources.some((file) => file.endsWith('testMemoryCap.test.mjs')), 'the scan sees the sources beside the fixtures folder (it can find a known file)');
  assert.ok(fs.existsSync(fixture));
  assert.match(read(fixture).split('\n')[0], /^import '\.\.\/\.\.\/\.\.\/scripts\/inRunFolder\.cjs';$/);
  const packageJson = JSON.parse(read(pkg, 'package.json'));
  assert.doesNotMatch(JSON.stringify(packageJson.scripts), /fixtures|heapRunaway/, 'no npm script names it');
});

// ---- E. every runner makes its environment through the one helper

test('E1 each runner that starts node --test gives the child the helper\'s environment, and none makes a copy of it', () => {
  const sources = {
    'run-tests.mjs': read(pkg, 'scripts', 'run-tests.mjs'),
    'run-contract.mjs': read(pkg, 'scripts', 'run-contract.mjs'),
    'run-lib-tests.mjs': read(pkg, '..', 'scripts', 'run-lib-tests.mjs'),
  };
  assert.match(sources['run-tests.mjs'], /env: testEnv\(env, \{ capMb \}\)/, 'the runner\'s own spawn');
  assert.equal((sources['run-tests.mjs'].match(/spawnSync\(/g) ?? []).length, 0, 'run-tests.mjs spawns through runNodeTests only (spawnSync is its default seam, never called bare)');
  assert.match(sources['run-contract.mjs'], /env: testEnv\(\{ \.\.\.process\.env, \.\.\.env \}\)/);
  assert.match(sources['run-lib-tests.mjs'], /nodeTestArgs\([^\n]*\{ cwd: repoRoot, stdio: 'inherit', env: testEnv\(\) \}/);
  for (const [name, source] of Object.entries(sources)) {
    assert.equal((source.match(/--max-old-space-size=/g) ?? []).length, 0, `${name} writes no heap flag of its own`);
  }
  assert.equal((read(pkg, 'scripts', 'testHeapCap.mjs').match(/--max-old-space-size=\$/g) ?? []).length, 1, 'the flag is written in exactly one place');
});
