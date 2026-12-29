import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { FEATURES } from '../binaryFeatures';
import { envBlock, settingsFrom } from '../settingsShape';
import { vendorsFrom } from '../vendors';

/**
 * A consultant carries its WHOLE catalog row to coai-mcp — effort, system prompt, timeout, key name — not only the five
 * launch fields (the cadence consultation for epics 1–3 of research/PLAN_one_model_catalog.md, finding C2).
 *
 * <p>The row crosses beside the entry as `row`, exactly as `COAI_VENDORS` would write it, and only to a binary whose
 * `--features` lists `consultantRow` — an older one would skip the member without a word. The entry's `vendor` does
 * not change: an open consultation resumes by it.</p>
 */

const ALL = [FEATURES.consultantRow, FEATURES.systemPrompt, FEATURES.timeoutMinutes, FEATURES.cliEffort, FEATURES.apiConsultant];

const ROWS = [
  { id: 'codex', runtime: 'codex', model: 'gpt-x', enabled: true },
  {
    id: 'consult-claude', runtime: 'claude', model: 'opus', enabled: false, uses: ['consultant'], vaultKeyName: 'claude',
    effort: 'high', systemPrompt: 'Answer in plain English.', timeoutMinutes: 9,
  },
];

function consultantsOnTheWire(features: readonly string[]): Record<string, Record<string, unknown>> {
  const stored: Record<string, unknown> = { vendors: ROWS, consultants: { codex: { vendor: 'consult-claude' } } };
  const read = (key: string): unknown => stored[key];
  const env = envBlock(settingsFrom(read), vendorsFrom(read('vendors')), '0.50.0', undefined, features);

  return JSON.parse(env['COAI_CONSULTANTS'] ?? '{}') as Record<string, Record<string, unknown>>;
}

test('a consultant\'s row crosses whole beside its entry, to a binary that lists consultantRow', () => {
  const entry = consultantsOnTheWire(ALL)['codex'];

  assert.equal(entry?.['vendor'], 'claude', 'the id a consultation resumes by did not change');
  const row = entry?.['row'] as Record<string, unknown> | undefined;
  assert.ok(row !== undefined, `the entry carries no row: ${JSON.stringify(entry)}`);
  assert.equal(row['runtime'], 'claude');
  assert.equal(row['effort'], 'high');
  assert.equal(row['systemPrompt'], 'Answer in plain English.');
  assert.equal(row['timeoutMinutes'], 9);
});
