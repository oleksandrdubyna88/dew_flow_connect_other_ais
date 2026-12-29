import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { ModelPreset } from '../chatPresets';
import { chatMove, COPIED_FIELDS, movedRecordFrom } from '../chatPresetMove';
import {
  applyRevisionChoice, presetConflicts, revisionStoresReading, type RevisionPorts, type RevisionStores,
} from '../chatPresetRevision';
import { DEFAULT_VENDORS } from '../vendors';
import { type SettingsFile } from './settingsFileFixture';

/**
 * Epic 5 prerequisite (a) of research/PLAN_one_model_catalog.md, R7: a chat preset an OLDER build edits after the move is a
 * conflicting revision of the same preset — never a second row, never silently lost. The record keeps a snapshot of
 * everything the move copied; a preset that differs from it is raised on Chat with two choices, and the choice is
 * written to the record, so it holds across a reload.
 */

type RawRow = Readonly<Record<string, unknown>>;

const BASE: readonly RawRow[] = DEFAULT_VENDORS.map((row) => ({ ...row }));

/** A Team-server preset with every field the move copies set, so an edit of any one of them has something to change. */
const preset = (extra: Partial<ModelPreset> = {}): ModelPreset => ({
  id: 'p-1', name: 'Deep', runtime: 'remote', model: 'gpt-5', main: false, executablePath: 'C:\\coai\\codex.exe',
  baseUrl: 'https://llm.example.test/v1', startingPrompt: 'You review APIs.', teamServerId: 'acme', remoteVendor: 'codex', ...extra,
});

/** One edit per field a person can change on a preset in an older build. */
const EDITS: readonly Partial<ModelPreset>[] = [
  { name: 'Deeper' }, { runtime: 'codex' }, { model: 'gpt-5-mini' }, { baseUrl: 'https://other.example.test/v1' },
  { executablePath: 'D:\\tools\\codex.exe' }, { startingPrompt: 'You review schemas.' }, { teamServerId: 'beta' }, { remoteVendor: 'gemini' },
];

/** The row the move writes for one preset — what `rowOf` copies, observed rather than restated. */
const rowFor = (one: ModelPreset): RawRow => chatMove({ presets: [one], rows: BASE, record: [] }).rows.at(-1)!;

/** The settings once this build has moved `moved`. */
function afterMove(...moved: readonly ModelPreset[]): SettingsFile {
  const run = chatMove({ presets: moved, rows: BASE, record: [] });

  return { vendors: run.rows, chatPresetsMoved: run.record };
}

/** What a side reads, given the presets as the chat reads them now. */
const storesOf = (file: SettingsFile, presets: readonly ModelPreset[]): RevisionStores => revisionStoresReading(presets, (key) => file[key]);

test('an older build\'s edit of EACH copied field is a revision: no second row, the row untouched, the conflict names the field', () => {
  const moved = afterMove(preset());
  for (const field of COPIED_FIELDS) {
    if (field === 'vaultKeyName') {
      // The key name IS the preset's id, and the id is what matches a preset to its entry: no edit of one preset reaches it.
      continue;
    }
    const edit = EDITS.find((one) => rowFor(preset(one))[field] !== rowFor(preset())[field]);
    assert.ok(edit !== undefined, `no edit in the fixture changes ${field}`);
    const edited = preset(edit);
    const run = chatMove({ presets: [edited], rows: storesOf(moved, []).rows, record: movedRecordFrom(moved['chatPresetsMoved']) });

    assert.deepEqual(run.rows, moved['vendors'], `${field}: the edit made a second row, or touched the row`);
    assert.equal(run.changed, false, `${field}: the edit was moved`);
    const conflicts = presetConflicts(storesOf(moved, [edited]));
    assert.deepEqual(conflicts.map((one) => [one.presetId, one.rowId]), [['p-1', 'chat-p-1']], `${field}: no conflict raised`);
    assert.ok(conflicts[0]!.fields.some((one) => one.field === field), `${field}: the conflict does not name it`);
  }
});

// ---------------------------------------------------------------- R7's code round (2026-10-07), findings 2–8

/** The window a choice is made in, held in memory: what it saved, and what it was refused. */
function windowOver(file: SettingsFile, presets: readonly ModelPreset[], refuse = ''): { ports: RevisionPorts; saved: string[]; refused: string[] } {
  const saved: string[] = [];
  const refused: string[] = [];
  const ports: RevisionPorts = {
    presets: () => presets,
    reader: () => (key) => file[key],
    save: (key) => (key === refuse ? Promise.reject(new Error(`refused ${key}`)) : Promise.resolve().then(() => { saved.push(key); })),
    refused: (key) => { refused.push(key); },
    turn: (work) => work(),
  };

  return { ports, saved, refused };
}

test('a choice always redraws — one on a conflict already settled ends its busy mark and drops the stale card (finding 7)', async () => {
  const file = afterMove(preset());
  const stale = windowOver(file, [preset()]);

  assert.equal(await applyRevisionChoice({ presetId: 'p-1', choice: 'use' }, stale.ports), true, 'a settled conflict\'s card stays on Chat');
  assert.deepEqual(stale.saved, []);

  const refusing = windowOver(file, [preset({ name: 'Deeper' })], 'vendors');
  assert.equal(await applyRevisionChoice({ presetId: 'p-1', choice: 'use' }, refusing.ports), true);
  assert.deepEqual([refusing.saved, refusing.refused], [[], ['vendors']], 'a refused row went on to write the record');
});
