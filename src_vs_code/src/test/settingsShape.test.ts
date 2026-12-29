import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { vendorsEnv } from '../vendorsWire';

test('a switched-off reviewer is not sent at all', () => {
  const parsed = JSON.parse(
    vendorsEnv([
      { id: 'codex', runtime: 'codex', model: '', enabled: true, plan: true, code: true, baseUrl: '', executablePath: '', pricePerMillionIn: 0, pricePerMillionOut: 0 },
      { id: 'gemini', runtime: 'gemini', model: '', enabled: false, plan: true, code: true, baseUrl: '', executablePath: '', pricePerMillionIn: 0, pricePerMillionOut: 0 },
    ]),
  ) as { id: string }[];
  assert.deepEqual(
    parsed.map((v) => v.id),
    ['codex'],
  );
});
