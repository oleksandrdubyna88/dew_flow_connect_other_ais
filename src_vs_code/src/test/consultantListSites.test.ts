import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { claudeExecutableFor, claudeIsWanted } from '../claudeCli';
import { foldedWrite } from '../catalogEdit';
import { migrateLayer, type LayerWrite } from '../catalogMigration';
import { consultSettingsFrom, DEFAULT_CONSULT, isDefaultConsult, type ConsultSettings } from '../consultSettings';
import { endpointConflict } from '../consultantWrite';
import { referencesOf } from '../modelsTab';
import { DEFAULTS } from '../settingsShape';
import { DEFAULT_VENDORS, type Vendor } from '../vendors';
import { panelState } from './panelPageHarness';

/**
 * E2.S1.T3 of todo/PLAN_cons_asks_several_consultants.md: every site that read ONE consultant per caller, DECIDED. Each test
 * below is the decision of one site, with the sentence that would be true if the site still read the first alone.
 */

const row = (id: string, uses: Vendor['uses'], runtime: Vendor['runtime'] = 'codex'): Vendor =>
  ({ ...DEFAULT_VENDORS[0]!, id, runtime, plan: false, code: false, uses });

const settingsWith = (consultants: unknown, vendors: unknown = DEFAULT_VENDORS): ConsultSettings =>
  consultSettingsFrom((section) => ({ consultants, vendors } as Record<string, unknown>)[section]);

test('the reader holds a list per caller: the old shape is one, also adds the rest, and a caller with none is the shipped pair', () => {
  const settings = settingsWith({ claude: { vendor: 'codex-2', also: [{ vendor: 'antigravity-2' }] }, codex: { vendor: 'claude' } });

  assert.deepEqual(settings.stored['claude']!.map((one) => one.vendor), ['codex-2', 'antigravity-2']);
  assert.deepEqual(settings.stored['codex']!.map((one) => one.vendor), ['claude']);
  assert.deepEqual(settings.stored['gemini'], DEFAULT_CONSULT.stored['gemini']);
  assert.equal(settings.byCaller['claude']!.length, 2, 'every stored consultant is resolved, in order');
  assert.deepEqual(settings.byCaller['claude']!.map((one) => one.vendor), ['codex-2', 'antigravity-2']);
});

test('a caller with also is not the default, though its first consultant is the shipped pair', () => {
  const settings = settingsWith({ claude: { vendor: 'codex', also: [{ vendor: 'antigravity-2' }] } });

  assert.equal(isDefaultConsult(settings), false, 'a second consultant is a difference, and the wire must carry it');
  assert.equal(isDefaultConsult(settingsWith({ claude: { vendor: 'codex' } })), true, 'while the shipped pair alone is still the default');
});

test('the reader keeps what the list reader complained of, per caller, for the page to say', () => {
  const settings = settingsWith({ claude: { vendor: 'a', also: [{ vendor: 'A' }] }, other: { vendor: 'b', also: 'x' } });

  assert.equal(settings.complaints['claude']!.length, 1);
  assert.match(settings.complaints['other']![0]!, /also of other is not a list/);
  assert.deepEqual(settings.complaints['codex'] ?? [], []);
});

test('models tab: a row used as a SECOND consultant is a row something refers to — removing it must say so', () => {
  const consult = settingsWith({ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } }, [...DEFAULT_VENDORS, row('agy-2', ['consultant'])]);
  const state = panelState('models', { settings: { ...DEFAULTS, consult } });

  assert.deepEqual(referencesOf(state, 'agy-2'), ['the consultant for claude'],
    'a row named by an also entry showed no reference, so it could be removed under a caller that still asks it');
  assert.deepEqual(referencesOf(state, 'codex-2'), ['the consultant for claude']);
});

test('the Claude CLI probe: a Claude consultant in position two counts for the path and for being wanted', () => {
  const consult = settingsWith({ claude: { vendor: 'codex', also: [{ vendor: 'mine', runtime: 'claude', executablePath: '/opt/claude' }] } }, []);

  assert.equal(claudeIsWanted([], consult), true, 'a Claude consultant behind a first one nobody would call Claude is still asked');
  assert.equal(claudeExecutableFor([], consult), '/opt/claude');
});

test('the vault clash check counts every consultant\'s endpoint, the first and the further ones', () => {
  const consultants = { claude: { vendor: 'codex-2', also: [{ vendor: 'mistral', runtime: 'codex', baseUrl: 'https://one.example/v1' }] } };

  assert.match(endpointConflict('mistral', 'https://two.example/v1', [], consultants), /already another caller's consultant at https:\/\/one\.example\/v1/);
  assert.equal(endpointConflict('mistral', 'https://one.example/v1', [], consultants), '');
});

/** The one write a fold or a migration makes to `consultants`. */
const consultantsOf = (writes: readonly LayerWrite[]): unknown => writes.find((one) => one.key === 'consultants')?.value;

test('the catalog fold rewrites the row a SECOND consultant refers to, and keeps the reference and the list', () => {
  const owned = { id: 'agy-2', runtime: 'antigravity', model: 'old', uses: ['consultant'], plan: false, code: false, enabled: true };
  const before = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } };
  const after = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2', runtime: 'antigravity', model: 'new', baseUrl: '', executablePath: '' }] } };
  const folded = foldedWrite('consultants', after, (key) => ({ vendors: [owned], consultants: before } as Record<string, unknown>)[key]);

  assert.deepEqual(folded.value, { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } }, 'the entry is a reference again, at its place in the list');
  assert.equal((folded.vendors![0] as { model: string }).model, 'new', 'and its row took the edit');
});

test('the catalog fold counts a row named in an also list: shared with another caller it is nobody\'s to rewrite alone', () => {
  const shared = { id: 'agy-2', runtime: 'antigravity', model: 'old', uses: ['consultant'], plan: false, code: false, enabled: true };
  const before = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] }, codex: { vendor: 'agy-2' } };
  const after = { ...before, codex: { vendor: 'agy-2', runtime: 'antigravity', model: 'new', baseUrl: '', executablePath: '' } };
  const folded = foldedWrite('consultants', after, (key) => ({ vendors: [shared], consultants: before } as Record<string, unknown>)[key]);

  assert.equal(folded.vendors, undefined, 'two callers name the row, one of them as an also, so an edit of one must not change it under the other');
});

test('the migration turns a definition in an also list into a catalog row too, and keeps the list around it', () => {
  const layer = {
    vendors: [],
    consultants: {
      claude: {
        vendor: 'mistral', runtime: 'codex', model: 'large', baseUrl: 'https://m.example/v1', executablePath: '',
        also: [{ vendor: 'keep-me' }, { vendor: 'beta', runtime: 'claude', model: 'opus', baseUrl: '', executablePath: '' }],
      },
    },
  };
  const outcome = migrateLayer(layer);

  assert.equal(outcome.kind, 'migrate');
  const written = consultantsOf((outcome as { writes: readonly LayerWrite[] }).writes) as Record<string, { vendor: string; also?: { vendor: string }[] }>;
  assert.match(written['claude']!.vendor, /^consult-claude/, 'the first became a reference');
  assert.deepEqual(written['claude']!.also!.map((one) => one.vendor).slice(0, 1), ['keep-me'], 'the reference at position two is left alone');
  assert.match(written['claude']!.also![1]!.vendor, /^consult-claude-/, 'the definition at position three became a reference to its own row');
  assert.deepEqual(Object.keys(written['claude']!.also![1]!), ['vendor'], 'a reference carries the id and nothing else');
});

test('the migration reads an also reference as a reference to a row, so the row keeps its use', () => {
  const layer = {
    // A migrated row: it reviews nothing, lost its `uses`, and its key is filed under another name (what the repair looks for).
    vendors: [{ id: 'agy-2', runtime: 'antigravity', model: '', plan: false, code: false, enabled: true, vaultKeyName: 'antigravity' }],
    consultants: { claude: { vendor: 'codex', also: [{ vendor: 'agy-2' }] } },
  };
  const outcome = migrateLayer(layer);
  const vendors = (outcome as { writes?: readonly LayerWrite[] }).writes?.find((one) => one.key === 'vendors')?.value as { id: string; uses?: string[] }[] | undefined;

  assert.equal(vendors?.find((one) => one.id === 'agy-2')?.uses?.includes('consultant'), true,
    'an also reference was not read, so its row lost the consultant tick the migration repairs');
});
