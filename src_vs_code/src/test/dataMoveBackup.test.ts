import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { join } from 'node:path';

import { backupHomeInside, backupOfferAfterMove, backupOfferOf, deleteRefusalForBackup } from '../dataMove';

/**
 * E4.S4 of `todo/PLAN_data_folder_backup.md` (D17): after a move, the last notice offers **Back up to the old drive**; and the delete of the old folder refuses while a backup home is inside it. Both are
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
