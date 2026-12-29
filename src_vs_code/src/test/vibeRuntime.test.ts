import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import { VIBE_MODELS } from '../models';

const repo = (...parts: string[]): string => join(__dirname, '..', '..', '..', ...parts);

test('the curated list is the one coai-mcp checks a launch against', () => {
  // reads-another-program: each id the panel OFFERS is asserted positively to be one coai-mcp's
  // VibeModels.Curated holds — a renamed or dropped alias on the server fails here loudly instead of
  // the panel offering a model every round would refuse. It derives nothing from that source.
  const server = readFileSync(repo('src_mcp', 'runners', 'Vibe', 'VibeLaunch.cs'), 'utf8');

  assert.ok(VIBE_MODELS.length > 0, 'an empty list would pass the loop below having checked nothing');
  for (const { id } of VIBE_MODELS) {
    assert.ok(server.includes(`"${id}"`), `coai-mcp does not know '${id}' — the panel offers a model the server refuses`);
  }
  assert.match(server, /public const string SeenOn = "2\.26\.1";/u, 'the caption names the Vibe version the server list was seen on');
});

// ---------------------------------------------------------------- the card, RUN (new UI)
