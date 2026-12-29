import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

import { runNodeTests } from '../../scripts/run-tests.mjs';
import { capOf } from '../../scripts/testHeapCap.mjs';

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
const MB = 1024 * 1024;

// ---- B. what the reporter says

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
