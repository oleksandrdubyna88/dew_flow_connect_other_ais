import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CatalogLayer, LayerWrite, migrateLayer, restoreLayer, RESTORED } from '../catalogMigration';
import { envBlock, settingsFrom } from '../settingsShape';
import { DEFAULT_VENDORS, vendorsFrom } from '../vendors';

/**
 * The one-time move of every model DEFINITION into the catalog (PLAN_one_model_catalog.md D3, E1.3).
 *
 * <p>A consultant or question-consultant entry that carries its own runtime becomes a catalog row, and the
 * entry becomes a reference to it. Judged where it matters: the env block coai-mcp reads must be the
 * same, byte for byte, before and after — that is the whole promise of an epic in which nothing changes
 * for the person.</p>
 */

/** A layer as a reader sees it: its own values, falling back to the shared vendors. */
function reader(layer: CatalogLayer): (key: string) => unknown {
  const own: Record<string, unknown> = { ...layer };

  return (key) => (key === 'vendors' ? own['vendors'] ?? layer.sharedVendors : own[key]);
}

function env(layer: CatalogLayer): Record<string, string> {
  const read = reader(layer);

  return envBlock(settingsFrom(read), vendorsFrom(read('vendors')));
}

/** Apply the writes the way the host does: in order, `undefined` removing the key. */
function apply(layer: CatalogLayer, writes: readonly LayerWrite[]): CatalogLayer {
  const next: Record<string, unknown> = { ...layer };
  for (const write of writes) {
    const field = write.key === 'migratedFrom' ? 'backup' : write.key === 'catalogMigration' ? 'marker' : write.key;
    if (write.value === undefined) {
      delete next[field];
    } else {
      next[field] = write.value;
    }
  }

  return next as CatalogLayer;
}

function migrated(layer: CatalogLayer): CatalogLayer {
  const outcome = migrateLayer(layer);
  assert.equal(outcome.kind, 'migrate', `expected a migration, got ${JSON.stringify(outcome)}`);

  return apply(layer, outcome.kind === 'migrate' ? outcome.writes : []);
}

const REVIEWERS = [
  { id: 'codex', runtime: 'codex', model: 'gpt-x', enabled: true },
  { id: 'claude', runtime: 'claude', model: '', enabled: true },
];

/** The operator's shape: overlapping reviewer, consultant and question entries. */
const OPERATOR: CatalogLayer = {
  vendors: REVIEWERS,
  consultants: {
    claude: { vendor: 'codex', runtime: 'codex', model: 'gpt-x', baseUrl: '', executablePath: '' },
    codex: { vendor: 'glm', runtime: 'codex', model: 'glm-5.3', baseUrl: 'https://glm.example/v1', executablePath: '' },
  },
  qconsultRows: [
    { id: 'q1', vendor: 'claude', runtime: 'claude', model: 'opus', prompt: 'p1', enabled: true, key: '' },
    { id: 'q2', vendor: 'codex', runtime: '', model: '', prompt: 'p2', enabled: true },
  ],
};

test('the env block coai-mcp reads is byte-identical after the migration', () => {
  assert.deepEqual(env(migrated(OPERATOR)), env(OPERATOR));
});

test('a row\'s per-side CLI paths survive the migration, and the env block still names only this side\'s one', () => {
  // research/PLAN_paths_per_side.md E3.1: the migration rewrites the rows it moves definitions into; every other field of
  // every row rides along, `executablePathBySide` included — and the wire carries the resolved `executablePath` alone.
  const bySide = { windows: 'C:\\tools\\codex.cmd', posix: '/opt/codex', mirrored: 'C:\\tools\\codex.cmd' };
  const layer: CatalogLayer = { ...OPERATOR, vendors: [{ ...REVIEWERS[0]!, executablePathBySide: bySide }, REVIEWERS[1]!] };
  const after = migrated(layer);
  const codex = vendorsFrom(after.vendors).find((row) => row.id === 'codex');

  assert.deepEqual(codex?.executablePathBySide, bySide);
  assert.deepEqual(env(after), env(layer));
  assert.equal(JSON.stringify(env(after)).includes('executablePathBySide'), false, 'nothing per-side crosses to coai-mcp');
});

test('a run stopped after any write is finished by the next run, never duplicated', () => {
  const outcome = migrateLayer(OPERATOR);
  assert.equal(outcome.kind, 'migrate');
  const writes = outcome.kind === 'migrate' ? outcome.writes : [];
  const whole = apply(OPERATOR, writes);

  for (let stop = 1; stop < writes.length; stop += 1) {
    const half = apply(OPERATOR, writes.slice(0, stop));
    const rerun = migrateLayer(half);
    const finished = rerun.kind === 'migrate' ? apply(half, rerun.writes) : half;

    assert.deepEqual(vendorsFrom(finished.vendors), vendorsFrom(whole.vendors), `stopped after write ${stop}`);
    assert.deepEqual(env(finished), env(OPERATOR), `stopped after write ${stop}`);
  }
});

test('the backup holds every key it rewrites, absence included, and is written once', () => {
  const layer: CatalogLayer = { consultants: OPERATOR.consultants, sharedVendors: REVIEWERS };
  const outcome = migrateLayer(layer);
  const first = outcome.kind === 'migrate' ? outcome.writes[0] : undefined;

  assert.equal(first?.key, 'migratedFrom', 'the backup is the first write');
  assert.deepEqual(first?.value, { keys: ['vendors', 'consultants', 'qconsultRows'], values: { consultants: OPERATOR.consultants } });
  const again = migrateLayer({ ...layer, backup: { keys: ['vendors'], values: {} } });
  assert.ok(again.kind === 'migrate' && again.writes.every((write) => write.key !== 'migratedFrom'), 'never overwritten');
});

test('restore puts every key back exactly, removes what was absent, and stops the migration', () => {
  const before: CatalogLayer = { consultants: OPERATOR.consultants, qconsultRows: OPERATOR.qconsultRows, sharedVendors: REVIEWERS };
  const after = migrated(before);
  const restore = restoreLayer(after);

  assert.equal(restore.kind, 'restore');
  const back = apply(after, restore.kind === 'restore' ? restore.writes : []);
  assert.equal(back.vendors, undefined, 'the layer had no vendors of its own, and has none again');
  assert.deepEqual(back.consultants, before.consultants);
  assert.deepEqual(back.qconsultRows, before.qconsultRows);
  assert.equal(back.marker, RESTORED);
  assert.deepEqual(migrateLayer(back), { kind: 'restored' }, 'reloading does not migrate it again');
});

test('a layer with no rows of its own starts from the shared ones', () => {
  const after = migrated({ consultants: OPERATOR.consultants, sharedVendors: REVIEWERS });

  assert.deepEqual(vendorsFrom(after.vendors).map((row) => row.id), ['codex', 'claude', 'consult-claude', 'consult-codex']);
});

test('a layer with no rows anywhere starts from the shipped ones', () => {
  const after = migrated({ consultants: OPERATOR.consultants });

  assert.deepEqual(vendorsFrom(after.vendors).slice(0, DEFAULT_VENDORS.length).map((row) => row.id), DEFAULT_VENDORS.map((row) => row.id));
});

// ---------------------------------------------------------------- the Bugz model (PLAN_one_model_catalog.md E2.1)
