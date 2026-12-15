import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdirSync, symlinkSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { type TestContext, test } from 'node:test';

import { backupHomeInside, backupOfferAfterMove, backupOfferOf, deleteRefusalForBackup, deleteRefusalForRealPaths } from '../dataMove';

/**
 * E4.S4 of `research/PLAN_data_folder_backup.md` (D17): after a move, the last notice offers **Back up to the old drive**; and the delete of the old folder refuses while a backup home is inside it. Both are
 * pure rules over paths, tested with the platform's own comparison handed in.
 */

/** The platform's own comparison stands in as a slash-folded prefix test, so the same table holds on Windows, where `join` answers backslashes. */
const fold = (path: string): string => path.replaceAll('\\', '/');
const within = (outer: string, inner: string): boolean => fold(inner) === fold(outer) || fold(inner).startsWith(`${fold(outer)}/`);

test('an old folder with a side: the offer is the old ROOT, so the backup home sits beside the data, not inside it', () => {
  // The data was in /mnt/v/connectOtherAis/wsl-ubuntu, the root is /mnt/v/connectOtherAis.
  const offer = backupOfferAfterMove('/mnt/v/connectOtherAis', '/mnt/v/connectOtherAis/wsl-ubuntu', within);

  assert.deepEqual(offer, { kind: 'folder', folder: '/mnt/v/connectOtherAis' });
});

test('an old folder with no side: the home would sit inside the folder to delete, so the person picks one beside it', () => {
  const offer = backupOfferAfterMove('/mnt/v/old', '/mnt/v/old', within);

  assert.equal(offer.kind, 'pick');
  assert.equal(offer.kind === 'pick' ? offer.start : '', '/mnt/v');
});

test('an old default location (no named root) is a pick too, starting where the old data was', () => {
  const offer = backupOfferAfterMove('', '/home/jinx/.local/share/coai-mcp', within);

  assert.equal(offer.kind, 'pick');
  assert.equal(offer.kind === 'pick' ? offer.start : '', '/home/jinx/.local/share');
});

test('the home of a backup folder is <folder>/coai-backups: inside the old folder or not', () => {
  assert.equal(backupHomeInside('/mnt/v/old', '/mnt/v/old', within), true, 'a backup folder that is the old folder');
  assert.equal(backupHomeInside('/mnt/v/old', '/mnt/v/old/inner', within), true, 'inside it');
  assert.equal(backupHomeInside('/mnt/v/old/wsl', '/mnt/v', within), false, 'beside it: the root above the side');
  assert.equal(backupHomeInside('/mnt/v/old', '/mnt/w', within), false);
  assert.equal(backupHomeInside('/mnt/v/old', '', within), false, 'no backup folder, no home');
  assert.equal(backupHomeInside(join('/mnt/v/old'), join('/mnt/v/old/coai-backups'), within), true);
});

test('the delete refuses while a backup home is inside the folder it would delete, and says what to do', () => {
  const refusal = deleteRefusalForBackup('/mnt/v/old', '/mnt/v/old', within);

  assert.match(refusal, /backup/u);
  assert.match(refusal, /\/mnt\/v\/old/u);
  assert.match(refusal, /Choose the backup folder/u, 'the cure is named: move the backup first');
  assert.equal(deleteRefusalForBackup('/mnt/v/old/wsl', '/mnt/v', within), '');
  assert.equal(deleteRefusalForBackup('/mnt/v/old', '', within), '');
});

test('a command argument is an offer only when it is exactly one of the two shapes', () => {
  assert.deepEqual(backupOfferOf({ kind: 'folder', folder: '/mnt/v/root' }), { kind: 'folder', folder: '/mnt/v/root' });
  assert.deepEqual(backupOfferOf({ kind: 'pick', start: '/mnt/v' }), { kind: 'pick', start: '/mnt/v' });
  for (const bad of [undefined, null, 'folder', 7, {}, { kind: 'folder' }, { kind: 'folder', folder: '  ' }, { kind: 'folder', folder: 3 }, { kind: 'pick' }, { kind: 'other', folder: '/x' }]) {
    assert.equal(backupOfferOf(bad), undefined, JSON.stringify(bad));
  }
});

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

test('a coai-backups that is itself a link into the old folder is refused, and so is an old folder reached through a link', { skip: !linkable }, async (t) => {
  await inScratch(t, async (root) => {
    const old = join(root, 'old');
    mkdirSync(join(old, 'keep'), { recursive: true });
    const folder = join(root, 'b');
    mkdirSync(folder);
    symlinkSync(join(old, 'keep'), join(folder, 'coai-backups'));
    const viaLink = join(root, 'door');
    symlinkSync(old, viaLink);
    mkdirSync(join(old, 'b2'));

    assert.match(await deleteRefusalForRealPaths(old, folder, within), /would delete the backup/u);
    assert.match(await deleteRefusalForRealPaths(viaLink, join(old, 'b2'), within), /would delete the backup/u, 'the old folder named through a link');
  });
});

test('a backup folder really beside the old folder is allowed, with or without a home yet', async (t) => {
  await inScratch(t, async (root) => {
    const old = join(root, 'old');
    const beside = join(root, 'beside');
    mkdirSync(old);
    mkdirSync(join(beside, 'coai-backups'), { recursive: true });
    writeFileSync(join(beside, 'coai-backups', 'x'), 'x');
    const fresh = join(root, 'fresh');
    mkdirSync(fresh);

    assert.equal(await deleteRefusalForRealPaths(old, beside, within), '');
    assert.equal(await deleteRefusalForRealPaths(old, fresh, within), '', 'no home yet: the folder alone is looked at');
    assert.equal(await deleteRefusalForRealPaths(old, '', within), '', 'no backup folder set: nothing to protect');
  });
});

test('when either folder cannot be resolved the delete is refused with the reason, never allowed', async () => {
  const gone = (): Promise<string> => Promise.reject(new Error('ENOENT: the drive is not there'));
  const oldOnly = (path: string): Promise<string> => (path === '/old' ? Promise.resolve('/old') : gone());

  assert.match(await deleteRefusalForRealPaths('/old', '/b', within, gone), /could not be looked at \(ENOENT: the drive is not there\)/u);
  assert.match(await deleteRefusalForRealPaths('/old', '/b', within, oldOnly), /could not be looked at/u);
});
