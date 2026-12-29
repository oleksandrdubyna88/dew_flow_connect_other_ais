import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { migrateLayer, type LayerWrite } from '../catalogMigration';

/** The one write a fold or a migration makes to `consultants`. */
const consultantsOf = (writes: readonly LayerWrite[]): unknown => writes.find((one) => one.key === 'consultants')?.value;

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
