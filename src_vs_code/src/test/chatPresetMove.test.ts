import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { chatMove } from '../chatPresetMove';
import type { ModelPreset } from '../chatPresets';
import { DEFAULT_VENDORS } from '../vendors';

/**
 * E4.6a of research/PLAN_one_model_catalog.md, the move's pure core: each chat model preset becomes a catalog row of its
 * own, recorded by its fingerprint — the record, never the row's key name, is what a later run skips by (the design
 * review of 2026-10-06).
 */

const preset = (id: string, extra: Partial<ModelPreset> = {}): ModelPreset => ({
  id, name: `Name of ${id}`, runtime: 'claude', model: 'opus', main: false, executablePath: '', baseUrl: '', ...extra,
});

const BASE = DEFAULT_VENDORS.map((row) => ({ ...row })) as readonly Record<string, unknown>[];

test('a preset becomes a chat row of its own, with every field and its vault key name', () => {
  const moved = chatMove({ presets: [preset('preset-lw3-1', { startingPrompt: 'You are an architect.', executablePath: 'C:\\claude.exe' })], rows: BASE, record: [] });

  const row = moved.rows.at(-1)!;
  assert.deepEqual(row, {
    id: 'chat-preset-lw3-1', name: 'Name of preset-lw3-1', runtime: 'claude', model: 'opus', enabled: true,
    plan: false, code: false, document: false, baseUrl: '', executablePath: 'C:\\claude.exe', uses: ['chat'],
    chatStartingPrompt: 'You are an architect.', vaultKeyName: 'preset-lw3-1',
  });
  assert.deepEqual(moved.record, [{
    presetId: 'preset-lw3-1', runtime: 'claude', model: 'opus', name: 'Name of preset-lw3-1', rowId: 'chat-preset-lw3-1',
    // R7: the snapshot of everything moved, what an older build's later edit is compared with.
    copied: {
      name: 'Name of preset-lw3-1', runtime: 'claude', model: 'opus', baseUrl: '', executablePath: 'C:\\claude.exe',
      chatStartingPrompt: 'You are an architect.', vaultKeyName: 'preset-lw3-1',
    },
  }]);
  assert.equal(moved.changed, true);
});

test('a row of the same id that is not this preset\'s is never adopted — it is somebody else\'s model', () => {
  const theirs = { ...BASE[0], id: 'chat-p-1', name: 'Mine', model: 'sonnet', uses: ['chat'] };
  const moved = chatMove({ presets: [preset('p-1')], rows: [...BASE, theirs], record: [] });

  assert.deepEqual(moved.rows.map((row) => row['id']).slice(-2), ['chat-p-1', 'chat-p-1-2']);
  assert.equal(moved.record[0]!.rowId, 'chat-p-1-2');
});
