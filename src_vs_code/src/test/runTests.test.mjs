import '../../scripts/inRunFolder.cjs';
import * as fs from 'node:fs';
import * as path from 'node:path';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { owned } from '../../scripts/owned.mjs';

/**
 * The extension's test runner (`scripts/run-tests.mjs`) in the contract's grammar (E5 S4, `todo/PLAN_test_leftovers_E5_S4_brief.md` § 4.1, R1-R7; it replaces
 * `runTemp.test.mjs`, whose legacy-name run folder and "as before" fallback are gone). The runner makes ONE run folder through the wrap — claim first, naming the
 * runner — moves TEMP, TMP and TMPDIR there, sets the marker its test files check, exports its own record as TESTSTODELETE_RUN, and fails closed before any test.
 *
 * Each case runs the real runner as a CHILD on a fixture tree in a private root of the wrap (`owned.ownedDir`). The child's `NODE_TEST_CONTEXT` is dropped
 * (or its own `node --test` sees itself nested and skips every file) and so is the marker; TESTSTODELETE_RUN only where the case sets it.
 */

const here = path.dirname(fileURLToPath(import.meta.url));
const pkg = path.join(here, '..', '..');
const runner = path.join(pkg, 'scripts', 'run-tests.mjs');
const MARKER = 'COAI_TEST_RUN_FOLDER';

/**
 * A compiled fixture test: it notes what it sees to `$SEEN`, runs a grandchild that does the same, and may fail. The OS call that names the temp root is written with a
 * tilde inside and the tilde is taken out when the fixture is built: the text is data for the child to run (the PlantedLines precedent), not a call of this file.
 */
const compiledBody = (name, outcome) => `
const fs = require('node:fs'); const os = require('node:os'); const { spawnSync } = require('node:child_process');
const test = require('node:test');
test(${JSON.stringify(name)}, () => {
  const folder = os.tmp~dir();
  fs.appendFileSync(process.env.SEEN, ['child', folder, fs.existsSync(folder + '.owner'), process.env.${MARKER}, process.env.TESTSTODELETE_RUN].join('|') + '\\n');
  fs.appendFileSync(process.env.SEEN, 'claim|' + fs.readFileSync(folder + '.owner', 'utf8').trim() + '\\n');
  spawnSync(process.execPath, ['-e', "require('node:fs').appendFileSync(process.env.SEEN, 'grandchild|' + require('node:os').tmp~dir() + '\\\\n')"], { stdio: 'inherit' });
  ${outcome === 'fails' ? 'throw new Error("on purpose");' : ''}
});
`.replaceAll('~', '');

function fixtureTree(root, { compiled = ['passes', 'fails'], sources = {} } = {}) {
  const ext = path.join(root, 'ext');
  fs.mkdirSync(path.join(ext, 'out', 'test'), { recursive: true });
  fs.mkdirSync(path.join(ext, 'src', 'test'), { recursive: true });
  for (const name of compiled) fs.writeFileSync(path.join(ext, 'out', 'test', `${name}.test.js`), compiledBody(name, name === 'fails' ? 'fails' : 'passes'));
  for (const [name, body] of Object.entries(sources)) fs.writeFileSync(path.join(ext, 'src', 'test', name), body);
  const machinesTemp = path.join(root, 'machines-temp');
  fs.mkdirSync(machinesTemp);
  return { ext, machinesTemp, seen: path.join(root, 'seen.txt') };
}

function runTheRunner({ ext, machinesTemp, seen, args = [], env = {} }) {
  const base = { ...process.env };
  for (const name of ['NODE_TEST_CONTEXT', MARKER, 'TESTSTODELETE_RUN']) delete base[name];
  return spawnSync(process.execPath, [runner, ...args], {
    cwd: ext, encoding: 'utf8', timeout: 120_000, env: { ...base, TEMP: machinesTemp, TMP: machinesTemp, TMPDIR: machinesTemp, SEEN: seen, ...env },
  });
}

const rowsOf = (seen) => fs.readFileSync(seen, 'utf8').trim().split('\n').map((line) => line.split('|'));

test('R1 the runner\'s children and grandchildren share ONE run folder of the owner form, and it is gone with its claim after the run — pass or fail', (t) => {
  const fixture = fixtureTree(owned.ownedDir(t, 'r1'));

  const result = runTheRunner(fixture);

  assert.notEqual(result.status, 0, `one test fails, so the runner fails: ${result.stdout}${result.stderr}`);
  const rows = rowsOf(fixture.seen);
  const children = rows.filter(([who]) => who === 'child');
  assert.equal(children.length, 2, 'both tests ran');
  assert.equal(rows.filter(([who]) => who === 'grandchild').length, 2, 'both grandchildren ran');
  const folders = new Set(rows.filter(([who]) => who === 'child' || who === 'grandchild').map(([, folder]) => folder));
  assert.equal(folders.size, 1, `every process saw the same folder: ${[...folders].join(', ')}`);
  const [folder] = folders;
  assert.equal(path.dirname(folder), fixture.machinesTemp);
  assert.ok(path.basename(folder).startsWith(owned.ownedPrefix('run')), path.basename(folder));
  assert.match(path.basename(folder).slice(owned.ownedPrefix('run').length), /^[A-Za-z0-9]{6}$/);
  assert.ok(children.every(([, , claim, marker]) => claim === 'true' && marker === folder), 'the claim existed and the marker named the folder while the children ran');
  assert.deepEqual(fs.readdirSync(fixture.machinesTemp), [], 'the folder and its claim are gone');
});
