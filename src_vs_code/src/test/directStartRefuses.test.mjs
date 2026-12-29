import '../../scripts/inRunFolder.cjs';
import * as fs from 'node:fs';
import * as path from 'node:path';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { owned } from '../../scripts/owned.mjs';

/**
 * A test file started DIRECTLY refuses (E5 S4, `todo/PLAN_test_leftovers_E5_S4_brief.md` § 4.3, G1-G6; plan P1): its FIRST import checks the marker the runner sets
 * (`COAI_TEST_RUN_FOLDER`, K1) and the three temp variables against it (K6), and ends the process with ONE line and exit 78 before the file's other imports
 * and its tests run. `node --test x` reports that file as failed, so no direct start passes quietly.
 *
 * Every folder here is a private root of the wrap; the children run with TEMP, TMP and TMPDIR pointed at it, the marker removed, and must leave it empty.
 */

const here = path.dirname(fileURLToPath(import.meta.url));
const pkg = path.join(here, '..', '..');
const repoRoot = path.join(pkg, '..');
const MARKER = 'COAI_TEST_RUN_FOLDER';
const PREFIX = 'coai tests: no test ran — ';

function childEnv(root) {
  const env = { ...process.env };
  for (const name of ['NODE_TEST_CONTEXT', MARKER, 'TESTSTODELETE_RUN']) delete env[name];
  return { ...env, TEMP: root, TMP: root, TMPDIR: root };
}

function lineCount(result) {
  return `${result.stdout}${result.stderr}`.split('\n').filter((line) => line.includes(PREFIX)).length;
}

test('G2 a compiled test started with node --test refuses before its tests', (t) => {
  const root = owned.ownedDir(t, 'g2');
  const file = path.join('out', 'test', 'aQuestionCanWait.test.js');
  assert.ok(fs.existsSync(path.join(pkg, file)), `${file} is not compiled — run npm run compile first`);

  const result = spawnSync(process.execPath, ['--test', file], { cwd: pkg, encoding: 'utf8', env: childEnv(root), timeout: 60_000 });

  assert.equal(result.status, 1, `${result.stdout}${result.stderr}`.slice(0, 1500));
  assert.ok(lineCount(result) >= 1, 'the refusal line is in the output');
  const passed = /(?:ℹ|#) pass (\d+)/.exec(result.stdout);
  assert.ok(passed === null || Number(passed[1]) === 0, `no test passed: ${passed?.[0]}`);
  assert.deepEqual(fs.readdirSync(root), [], 'nothing was created');
});

test('G4 a scripts/lib test started directly refuses', (t) => {
  const root = owned.ownedDir(t, 'g4');
  const result = spawnSync(process.execPath, ['--test', path.join('scripts', 'lib', 'native-run.test.mjs')], { cwd: repoRoot, encoding: 'utf8', env: childEnv(root), timeout: 60_000 });

  assert.equal(result.status, 1, `${result.stdout}${result.stderr}`.slice(0, 1500));
  assert.ok(lineCount(result) >= 1);
  assert.deepEqual(fs.readdirSync(root), []);
});
