import '../../scripts/inRunFolder.cjs';
import * as fs from 'node:fs';
import * as path from 'node:path';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { owned } from '../../scripts/owned.mjs';

// testsToDelete-baseline-proof: src_vs_code/src/test/
/**
 * The PROOF FILE of the scope `src_vs_code/src/test/` (E5 S4, `todo/PLAN_test_leftovers_E5_S4_brief.md` § 5; the rule's baseline names it as the scope's proof):
 * `TEMP` names the run folder, and a run that cannot make or claim its folder, or whose temp variables disagree with it, fails BEFORE any test.
 *
 * P-T asserts what a test sees; P-1..P-5 start the scope's RUNNER (never `node --test`) on a fixture tree whose one test file has no guard and writes a sentinel
 * when it LOADS: an exit 78 with the sentinel absent is "fails before discovery". The five forced failures: no folder, no claim, and each of TEMP, TMP and
 * TMPDIR disagreeing alone (the self-test seam `COAI_RUNTEMP_SELFTEST`).
 */

const here = path.dirname(fileURLToPath(import.meta.url));
const pkg = path.join(here, '..', '..');
const runner = path.join(pkg, 'scripts', 'run-tests.mjs');
const MARKER = 'COAI_TEST_RUN_FOLDER';
const SENTINEL = 'COAI_S4_SENTINEL';
const PREFIX = 'coai tests: no test ran — ';

/** A fixture `ext` whose compiled test has no guard and notes that it ran. */
function fixture(t) {
  const base = owned.ownedDir(t, 'proof');
  const ext = path.join(base, 'ext');
  fs.mkdirSync(path.join(ext, 'out', 'test'), { recursive: true });
  fs.writeFileSync(path.join(ext, 'out', 'test', 'sentinel.test.js'), `require('node:fs').appendFileSync(process.env.${SENTINEL}, 'ran\\n');\n`);
  const root = path.join(base, 'root');
  fs.mkdirSync(root);
  return { ext, root, sentinel: path.join(base, 'sentinel.txt') };
}

function forced(t, { env = (root) => ({ TEMP: root, TMP: root, TMPDIR: root }), selfTest }) {
  const f = fixture(t);
  const base = { ...process.env };
  for (const name of ['NODE_TEST_CONTEXT', MARKER, 'TESTSTODELETE_RUN', 'COAI_RUNTEMP_SELFTEST']) delete base[name];
  const result = spawnSync(process.execPath, [runner], {
    cwd: f.ext, encoding: 'utf8', timeout: 120_000, env: { ...base, ...env(f.root), [SENTINEL]: f.sentinel, ...(selfTest ? { COAI_RUNTEMP_SELFTEST: selfTest } : {}) },
  });
  assert.equal(result.status, 78, `${result.stdout}${result.stderr}`);
  const lines = result.stderr.trimEnd().split('\n');
  assert.equal(lines.length, 1, `stderr holds ONLY the refusal: ${result.stderr}`);
  assert.ok(lines[0].startsWith(PREFIX), lines[0]);
  assert.equal(fs.existsSync(f.sentinel), false, 'no test file was loaded: the run failed before discovery');
  return { ...f, line: lines[0] };
}

test('P-1 a folder that cannot be made fails before any test', (t) => {
  let missing;
  const { line, root } = forced(t, { env: (root) => { missing = path.join(root, 'missing'); return { TEMP: missing, TMP: missing, TMPDIR: missing }; } });
  assert.ok(line.includes(missing), line);
  assert.equal(fs.existsSync(missing), false);
  assert.deepEqual(fs.readdirSync(root), []);
});
