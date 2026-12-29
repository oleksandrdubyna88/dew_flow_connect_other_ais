import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { rmSync } from 'node:fs';
import { test } from 'node:test';
import { Tombstone } from '../roleDeletion';
import { deletionFile, tombstonesIn } from '../roleDeletionStore';
import { ownedTemp } from './ownedTemp';

/**
 * The tombstone on disk: it is a real directory of real files, so these tests use one.
 *
 * <p>What is NOT tested here is the coordinator — that takes its store by parameter and runs against
 * a map, which is the whole point. This file is about the two things only a filesystem can answer:
 * an id that may not become a path, and a file that does not parse.</p>
 */

function inATempDir(): { readonly dir: string; readonly dispose: () => void } {
  const dir = ownedTemp('coai-deletions');

  return { dir, dispose: () => rmSync(dir, { recursive: true, force: true }) };
}

const ONE: Tombstone = {
  roleId: 'Role2',
  name: 'Role 2',
  promptIds: ['role2-general'],
  askedAt: '2026-09-18T12:00:00.000Z',
  nonce: 'n1',
  reason: '',
  failedAt: '',
};

test('an id that may not become a path is REFUSED rather than sanitised', () => {
  // Nothing rather than a cleaned-up path, the answer `promptFile` gives and for the same reason: an
  // id this refuses came from somewhere it should not have, and quietly writing `....escaped.json`
  // would hide that. Rewriting would be worse still — the tombstone would then be about a different
  // role than the one being deleted. (antigravity, the plan round.)
  for (const bad of ['../escape', 'a/b', 'a\\b', '.', '', '2Role', 'con', 'NUL', 'role-2', 'a:b']) {
    assert.equal(deletionFile('/data', bad), undefined, `a path was built for ${JSON.stringify(bad)}`);
  }
  // And the companion every prohibition in this repository needs: the scan still matches what is
  // sanctioned, or it has stopped checking anything at all.
  assert.equal(deletionFile('/data', 'Role2'), '/data/deletions/Role2.json');
  assert.equal(deletionFile('/data', 'A_role_9'), '/data/deletions/A_role_9.json');
});

test('a claim is refused when the id has come back under a NEW deletion', async () => {
  const held = inATempDir();
  try {
    const store = tombstonesIn(() => held.dir);

    await store.put({ ...ONE, nonce: 'LATER' });

    assert.equal(await store.claim('Role2', 'n1'), false,
      'a stale worker took a claim on a deletion that is not the one it read');
  } finally {
    held.dispose();
  }
});
