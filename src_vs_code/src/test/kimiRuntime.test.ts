import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import { KIMI_MODELS, KIMI_MODELS_SEEN_ON } from '../models';

const repo = (...parts: string[]): string => join(__dirname, '..', '..', '..', ...parts);

test('theCuratedListMatchesTheServers: the same ids, in the same order, seen on the same Kimi', () => {
  // reads-another-program: the server's list IS shared/kimi-model-blocks.json (KimiModels.Curated is its ids, in order —
  // KimiModels.cs), so a renamed, dropped or reordered id there fails here loudly instead of the panel offering a model
  // every round would refuse. It derives nothing from the file but the claim it checks.
  const table = JSON.parse(readFileSync(repo('shared', 'kimi-model-blocks.json'), 'utf8')) as { seenOn: string; blocks: { id: string }[] };
  const server = readFileSync(repo('src_mcp', 'runners', 'Kimi', 'KimiModels.cs'), 'utf8');

  assert.ok(table.blocks.length > 0, 'an empty table would pass the comparison having checked nothing');
  assert.deepEqual(KIMI_MODELS.map((one) => one.id), table.blocks.map((block) => block.id));
  assert.equal(KIMI_MODELS_SEEN_ON, table.seenOn, 'the caption names the Kimi version the server list was seen on');
  assert.ok(server.includes(`Default = "${KIMI_MODELS[0]!.id}"`), 'the first curated model is what coai-mcp launches a row that names none on');
});

// ---------------------------------------------------------------- the card, RUN (new UI)

// ---------------------------------------------------------------- S5.13 the version warning
