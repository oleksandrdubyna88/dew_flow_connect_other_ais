import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CatalogState, editThroughCatalog } from '../catalogEdit';
import { isRecord } from '../catalogLaunch';
import { storedForThisSide, type PathFamily } from '../pathFamily';
import { CatalogLayer, migrateLayer } from '../catalogMigration';
import { qconsultSettingsFrom } from '../qconsultSettings';
import { envBlock, settingsFrom } from '../settingsShape';
import { vendorsFrom } from '../vendors';

/**
 * A write of `consultants` or `qconsultRows` goes through the catalog (PLAN_one_model_catalog.md E1.4).
 *
 * <p>The old Settings page edited a consultant as a DEFINITION — it resolved the reference, changed one field, and
 * wrote the whole entry back; the question tab still writes every row back resolved. Left alone, the migration would
 * then fork a new row for every edit and orphan the one before. So an edit of an entry that refers to a catalog row
 * nothing else uses rewrites THAT row, and the entry stays a reference; a reference the edit removes takes its row
 * with it. The consultant definitions below are what the old page wrote (E5.3 removed it): no page writes one now,
 * and the fold is held here until it is decided whether it goes too.</p>
 */

const REVIEWERS = [{ id: 'codex', runtime: 'codex', model: 'gpt-x', enabled: true }];
const GLM = { vendor: 'glm', runtime: 'codex', model: 'glm-5.3', baseUrl: 'https://glm.example/v1', executablePath: '' };

/** The state with one catalog row given more raw fields — through a type guard, where a cast would stop the compiler checking. */
function withRowFields(state: CatalogState, id: string, extra: Record<string, unknown>): CatalogState {
  const rows: readonly unknown[] = Array.isArray(state.vendors) ? state.vendors : [];

  return { ...state, vendors: rows.map((raw) => (isRecord(raw) && raw['id'] === id ? { ...raw, ...extra } : raw)) };
}

/** A layer after the migration: what every test starts from. */
function migrated(layer: CatalogLayer): CatalogState {
  const outcome = migrateLayer(layer);
  assert.equal(outcome.kind, 'migrate');
  const next: Record<string, unknown> = { ...layer };
  for (const write of outcome.kind === 'migrate' ? outcome.writes : []) {
    next[write.key] = write.value;
  }

  return { vendors: next['vendors'], consultants: next['consultants'], qconsultRows: next['qconsultRows'] };
}

function env(state: CatalogState): Record<string, string> {
  const read = (key: string): unknown => (state as Record<string, unknown>)[key];

  return envBlock(settingsFrom(read), vendorsFrom(read('vendors')));
}

/** Apply one fold the way the panel does: the rows first, then the key — written by a window of `family`, or this host's. */
function saved(state: CatalogState, key: 'consultants' | 'qconsultRows', value: unknown, family?: PathFamily): CatalogState {
  const fold = family === undefined ? editThroughCatalog(key, value, state) : editThroughCatalog(key, value, state, family);

  return { ...state, ...(fold.vendors === undefined ? {} : { vendors: fold.vendors }), [key]: fold.value };
}

/** The CLI path a WSL window saved on a row (cliPathSave): the legacy value and `mirrored` are its, Windows' own is empty. */
const WSL_CLI = '/home/u/.local/bin/codex';
const SAVED_IN_WSL = { executablePath: WSL_CLI, executablePathBySide: { windows: '', posix: WSL_CLI, mirrored: WSL_CLI } };

/** What each side runs of one catalog row. */
function runs(state: CatalogState, id: string): Readonly<Record<PathFamily, string>> {
  const row = vendorsFrom(state.vendors).find((one) => one.id === id);
  assert.ok(row !== undefined, `no row ${id}`);

  return { windows: storedForThisSide(row, 'windows'), posix: storedForThisSide(row, 'posix') };
}

// research/PLAN_paths_per_side.md, E3 as built — the code round's own review: a definition comes back RESOLVED for the side
// that wrote it (`storedForThisSide`), so comparing or writing it as the LEGACY value let one side's edit of a switch
// or a prompt take the other side's CLI path away, silently (the member stayed, so no keeper notice either).

test('a question-row edit in a Windows window never changes the CLI path the WSL side runs', () => {
  const q1 = { id: 'q1', vendor: 'qwen', runtime: 'codex', model: 'qwen-max', prompt: 'p', enabled: true, key: '', executablePath: '' };
  const state = withRowFields(migrated({ vendors: REVIEWERS, qconsultRows: [q1] }), 'ask-q1', SAVED_IN_WSL);
  // The Windows tab writes every row back resolved for ITS side — the path it runs is '' — with one switch flipped.
  const resolved = qconsultSettingsFrom((key) => (state as Record<string, unknown>)[key]).rows;
  const edited = resolved.map((one) => ({ ...one, executablePath: '', enabled: false }));
  const after = saved(state, 'qconsultRows', edited, 'windows');

  assert.deepEqual(runs(after, 'ask-q1'), { windows: '', posix: WSL_CLI }, 'a Windows edit of a switch took the WSL side\'s CLI path away');
});

test('a row a Security lane run names is never rewritten or removed', () => {
  const state = { ...migrated({ vendors: REVIEWERS, consultants: { codex: GLM } }), securityLane: { runs: [{ vendor: 'consult-codex', prompt: 'p' }] } };
  const after = saved(state, 'consultants', {});

  assert.equal(vendorsFrom(after.vendors).some((row) => row.id === 'consult-codex'), true);
});

test('the question tab writing every row back resolved changes no row it did not edit', () => {
  const row = { id: 'q1', vendor: 'qwen', runtime: 'codex', model: 'qwen-max', prompt: 'p', enabled: true, key: '' };
  const other = { id: 'q2', vendor: 'kimi', runtime: 'codex', model: 'k2', prompt: 'p', enabled: true, key: '' };
  const state = migrated({ vendors: REVIEWERS, qconsultRows: [row, other] });
  // What the tab writes: the resolved rows, with one model edited.
  const resolved = qconsultSettingsFrom((key) => (state as Record<string, unknown>)[key]).rows;
  const edited = resolved.map((one) => (one.id === 'q1' ? { ...one, model: 'qwen-3' } : one));
  const after = saved(state, 'qconsultRows', edited);
  const rows = after.qconsultRows as Record<string, unknown>[];

  assert.deepEqual(rows.map((one) => one['vendor']), ['ask-q1', 'ask-q2'], 'both stay references');
  assert.equal(vendorsFrom(after.vendors).find((one) => one.id === 'ask-q1')?.model, 'qwen-3');
  assert.equal(vendorsFrom(after.vendors).find((one) => one.id === 'ask-q2')?.model, 'k2');
  assert.match(env(after)['COAI_CONSASK_ROWS'] ?? '', /"model":"qwen-3"/u);
});
