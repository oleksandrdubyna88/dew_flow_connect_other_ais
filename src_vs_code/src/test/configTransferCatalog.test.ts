import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { backupFileName, backupSettings, staleBackups, type Declared } from '../configTransfer';

/**
 * Export/import format v2 (the "one model catalog" plan E1.5): a file carries the catalog's rows and references; a v1
 * file — definitions, from a build before the catalog — still imports, and the migration then moves its
 * definitions into the catalog like any other. An import that replaces the models says what it replaces, names
 * every row whose key this machine's vault does not hold, and saves the current setup to a file first.
 */

const declared: Declared = {
  vendors: { default: [], type: 'array' },
  consultants: { default: {}, type: 'object' },
  migratedFrom: { type: 'object' },
  catalogMigration: { type: 'string' },
};

test('the backup before an import is named by its moment and a suffix of its own, and only the newest ten are kept', () => {
  // Two imports in one second must not share a file, or the second backup replaces the first (CodeRabbit, PR #681).
  assert.equal(backupFileName(new Date('2026-10-04T18:30:05.123Z'), 'a1b2c3d4'), 'before-import-2026-10-04T18-30-05-123Z-a1b2c3d4.json');
  assert.notEqual(backupFileName(new Date('2026-10-04T18:30:05.123Z'), 'a1b2c3d4'), backupFileName(new Date('2026-10-04T18:30:05.123Z'), 'e5f6a7b8'));
  const names = Array.from({ length: 12 }, (_, i) => `before-import-2026-10-${String(i + 1).padStart(2, '0')}T00-00-00-000Z-0000000${i % 10}.json`);

  assert.deepEqual(staleBackups([...names, 'notes.txt', 'before-import-x.json']), names.slice(0, 2));
});

test('the backup names the models even at their defaults, so importing it really puts them back', () => {
  // An export leaves out a setting at its default, and an import leaves a setting it does not name alone — so a
  // backup taken while `vendors` was the shipped default would not undo an import that replaced it (CodeRabbit).
  const settings = backupSettings(declared, (key) => (key === 'consultants' ? { codex: { vendor: 'glm', runtime: 'codex', executablePath: '/x' } } : undefined));

  assert.deepEqual(settings['vendors'], [], 'the shipped default, said out loud');
  assert.deepEqual(settings['consultants'], { codex: { vendor: 'glm', runtime: 'codex' } }, 'still without a machine path');
  assert.equal('migratedFrom' in settings, false, 'and still never the catalog backup');
});
