import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { test } from 'node:test';

import {
  currentFileIn,
} from '../openAtRevision';
import { revisionActions, RevisionRow } from '../revisionActions';
import { readable } from './readableHtml';
import { ownedTemp } from './ownedTemp';

/**
 * Reaching the code, honestly about which revision — the host's decisions, as values.
 *
 * <p>Two things the panel does that no page test can see: what it REMEMBERS per repository so that
 * one process answers for every row of a checkout that is gone, and how it GUARDS the one action
 * that touches the live filesystem. Both are pure here; `bugzReviewWiring.test.ts` pins that the
 * panel calls them, and `bugzReviewPage.test.ts` that the page renders what they decide.</p>
 */

const row = (findingId: number, repoPath = 'D:/repo', file = 'src/Totals.cs'): RevisionRow =>
  ({ findingId, repoPath, headSha: 'aaaa111bbbb2222cccc3333dddd4444eeee5555f', file });

test('a note or a path full of markup renders as text', () => {
  const hostile = { ...row(1), file: '<img src=x onerror=alert(1)>.cs', repoPath: '<b>D:/repo</b>' };
  const html = revisionActions(hostile, { offered: false, note: '</script><style>.pair{display:none}</style>', currentNote: '' });

  assert.ok(!html.includes('</script>'), 'a note could end the page\'s own script early');
  assert.ok(!/<style[\s>]/iu.test(html), 'a note could hide the rows around it');
  assert.ok(!/<img[\s>]/iu.test(html), 'a path could add an element');
  assert.ok(readable(html).includes('<style>.pair{display:none}</style>'), 'and the text is still all there');
});

// --------------------------------------------------------------------------------------------
// The guard on the one action that touches the live filesystem — over real directories.
// --------------------------------------------------------------------------------------------

/** A workspace folder holding a checkout holding a file, and a checkout OUTSIDE the workspace beside it. */
function scene(): { readonly folder: string; readonly repo: string; readonly elsewhere: string; readonly done: () => void } {
  const root = ownedTemp('coai-current');
  const folder = path.join(root, 'workspace');
  const repo = path.join(folder, 'repo');
  const elsewhere = path.join(root, 'elsewhere');
  fs.mkdirSync(path.join(repo, 'src'), { recursive: true });
  fs.mkdirSync(path.join(elsewhere, 'src'), { recursive: true });
  fs.writeFileSync(path.join(repo, 'src', 'Totals.cs'), 'class Totals { }', 'utf8');
  fs.writeFileSync(path.join(elsewhere, 'src', 'Totals.cs'), 'class Elsewhere { }', 'utf8');

  return { folder, repo, elsewhere, done: () => fs.rmSync(root, { recursive: true, force: true }) };
}

test('a checkout outside every workspace folder is refused before anything is opened, naming why', async () => {
  const { folder, elsewhere, done } = scene();
  try {
    const found = await currentFileIn([folder], elsewhere, 'src/Totals.cs');

    assert.equal(found.ok, false, 'a pair naming /etc would otherwise open a system file');
    assert.match(found.ok ? '' : found.why, /is not a folder of this workspace/u);
  } finally {
    done();
  }
});

/**
 * A file that leads outside its checkout is refused, even from a checkout the workspace holds.
 *
 * <p>The escaping path points at a file that EXISTS — `elsewhere` sits beside the workspace, two
 * levels up from the checkout — so the only thing that can refuse it is containment. The first
 * version pointed one level up, at a path that did not exist, and passed through the "not in the
 * checkout any more" branch with the containment guard deleted: a fixture the code rejects for
 * another reason proves nothing, and the break-it check is what found it.</p>
 */
test('a file that leads outside its checkout is refused, even from a checkout the workspace holds', async () => {
  const { folder, repo, elsewhere, done } = scene();
  try {
    assert.ok(fs.existsSync(path.join(repo, '..', '..', 'elsewhere', 'src', 'Totals.cs')), 'the fixture must escape to a file that IS there');
    assert.equal(path.resolve(repo, '..', '..', 'elsewhere'), elsewhere);

    const found = await currentFileIn([folder], repo, '../../elsewhere/src/Totals.cs');

    assert.equal(found.ok, false);
    assert.match(found.ok ? '' : found.why, /leads outside/u, 'refused by containment, not by absence');
  } finally {
    done();
  }
});
