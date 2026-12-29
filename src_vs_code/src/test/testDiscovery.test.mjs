import '../../scripts/inRunFolder.cjs';
import * as fs from 'node:fs';
import * as path from 'node:path';
import assert from 'node:assert/strict';
import { after, test } from 'node:test';
import { owned } from '../../scripts/owned.mjs';
import { discover } from '../../scripts/run-tests.mjs';

/**
 * That a test file which EXISTS is a test file which RUNS.
 *
 * <p><b>Why this test exists, precisely.</b> It was not true. `npm test` named five `.test.mjs`
 * files by hand, then `theBundleLoads.test.mjs` by hand, then ran `run-tests.mjs` — which reads
 * `out/test` for `.test.js`, and a `.test.mjs` never arrives there because tsc has no reason to
 * touch it. A SEVENTH `.mjs` test was therefore run by nothing at all, and the only thing standing
 * between the repository and a silently dead test was whether somebody remembered to edit a list in
 * `package.json`.</p>
 *
 * <p><b>Measured, on a checkout of main before the fix.</b> A file
 * `src/test/ciDiscoveryProbe.test.mjs` containing nothing but
 * `throw new Error('CI_DISCOVERY_PROBE')` left `npm test` at <b>3530 passed, 0 failed, exit 0</b>,
 * without so much as naming it; `node --test` on that same path exited 1. A suite that answers
 * "all green" for a file it cannot even import is not reporting on the repository — it is
 * reporting on the list.</p>
 *
 * <p>So the cases below are about the DIRECTORY being the source of truth. The last one pins the
 * `test` script itself, because the defect was never in the runner: it was in a human-maintained
 * list next to it, and a list can grow back.</p>
 */

// The file's ONE scope: every folder is an owned folder of the wrap inside the run folder, removed with its claim when the file ends; none is made at module load.
const scope = owned.cleanupScope();
after(() => scope.close());
const folder = (what) => owned.ownedDir(scope, what);

function fixture() {
  const root = folder('coai-discovery');
  fs.mkdirSync(path.join(root, 'out', 'test'), { recursive: true });
  fs.mkdirSync(path.join(root, 'src', 'test'), { recursive: true });
  return root;
}

test('a source .mjs test is discovered without being named — the defect this file exists for', () => {
  const root = fixture();
  fs.writeFileSync(path.join(root, 'src', 'test', 'beta.test.mjs'), '');

  const found = discover(root);

  assert.deepEqual(found.sources, [path.join(root, 'src', 'test', 'beta.test.mjs')]);
  assert.deepEqual(found.compiled, []);
});
