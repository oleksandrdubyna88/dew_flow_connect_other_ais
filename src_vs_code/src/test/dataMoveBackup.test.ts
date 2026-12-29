import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdirSync, symlinkSync } from 'node:fs';
import { join } from 'node:path';
import { type TestContext, test } from 'node:test';

import { deleteRefusalForBackup, deleteRefusalForRealPaths } from '../dataMove';

/**
 * E4.S4 of `research/PLAN_data_folder_backup.md` (D17): after a move, the last notice offers **Back up to the old drive**; and the delete of the old folder refuses while a backup home is inside it. Both are
 * pure rules over paths, tested with the platform's own comparison handed in.
 */

/** The platform's own comparison stands in as a slash-folded prefix test, so the same table holds on Windows, where `join` answers backslashes. */
const fold = (path: string): string => path.replaceAll('\\', '/');
const within = (outer: string, inner: string): boolean => fold(inner) === fold(outer) || fold(inner).startsWith(`${fold(outer)}/`);

// ---- the delete on REAL paths (a link is no way round the guard) ----

/** The part of the owned wrap (`scripts/owned.mjs`) this file uses: a folder claimed first and removed with the test, never a raw temp folder. */
interface OwnedWrap {
  ownedDir: (scope: TestContext, what: string) => string;
}

// eslint-disable-next-line @typescript-eslint/no-require-imports -- the wrap is an ES module; a static import cannot be compiled to CommonJS here
const { owned } = require('../../scripts/owned.mjs') as { owned: OwnedWrap };

async function inScratch(t: TestContext, body: (root: string) => Promise<void>): Promise<void> {
  await body(owned.ownedDir(t, 'realpath'));
}

const linkable = process.platform !== 'win32';

test('a backup folder that is a LINK into the old folder is refused, though its spelled path is elsewhere', { skip: !linkable }, async (t) => {
  await inScratch(t, async (root) => {
    const old = join(root, 'old');
    mkdirSync(join(old, 'inner'), { recursive: true });
    mkdirSync(join(root, 'elsewhere'));
    symlinkSync(join(old, 'inner'), join(root, 'elsewhere', 'backups'));
    const spelled = join(root, 'elsewhere', 'backups');

    assert.equal(deleteRefusalForBackup(old, spelled, within), '', 'the spelled paths say nothing: the pure rule alone would let it go');
    assert.match(await deleteRefusalForRealPaths(old, spelled, within), /would delete the backup with it/u);
  });
});

test('when either folder cannot be resolved the delete is refused with the reason, never allowed', async () => {
  const gone = (): Promise<string> => Promise.reject(new Error('ENOENT: the drive is not there'));
  const oldOnly = (path: string): Promise<string> => (path === '/old' ? Promise.resolve('/old') : gone());

  assert.match(await deleteRefusalForRealPaths('/old', '/b', within, gone), /could not be looked at \(ENOENT: the drive is not there\)/u);
  assert.match(await deleteRefusalForRealPaths('/old', '/b', within, oldOnly), /could not be looked at/u);
});
