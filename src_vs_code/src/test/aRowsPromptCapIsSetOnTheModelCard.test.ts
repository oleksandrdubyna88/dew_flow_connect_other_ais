import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { FEATURES } from '../binaryFeatures';
import { DEFAULT_VENDORS, vendorsFrom, type Vendor } from '../vendors';
import { vendorsEnv } from '../vendorsWire';

/**
 * A row's `maxPromptKib` is set on its Models card (research/PLAN_a_reviewer_is_not_sent_more_than_it_can_read.md S4, D1 and D6):
 * one number input, a setting and not an action — and the field crosses to coai-mcp only when the installed binary lists
 * `maxPromptKib` in `--features`, because an older one skips the member and would launch the reviewer the cap was meant to
 * leave out while the card said the row was capped.
 *
 * <p>The card is RUN (`runPanel`) and read back as the tree it drew; the typed value goes the way the panel routes it
 * (`settingMessageFrom` → `vendorFieldWrite` → `vendorsFrom`) and the card is drawn again from the stored row. Nothing
 * here asserts over the page's source text.</p>
 */

/** A stored row, through the parser — what a person typed is a raw value, so the overrides are not typed as a `Vendor`. */
const ROW = (over: Record<string, unknown> = {}): Vendor =>
  vendorsFrom([{ ...DEFAULT_VENDORS[0]!, id: 'codex-a', runtime: 'codex', model: 'gpt-6.1-sol', enabled: true, ...over }])[0]!;

const crossed = (rows: readonly Vendor[], features: readonly string[]): readonly unknown[] =>
  (JSON.parse(vendorsEnv(rows, '', () => undefined, features)) as Record<string, unknown>[]).map((row) => row['maxPromptKib']);

test('a binary that lists maxPromptKib is sent the cap — of a CLI row and of an api row alike — and one that does not is sent none', () => {
  const rows = [ROW({ maxPromptKib: 180 }), ROW({ id: 'qwen', runtime: 'api', model: 'qwen-max', baseUrl: 'https://q.example/v1', maxPromptKib: 150 })];

  assert.deepEqual(crossed(rows, [FEATURES.maxPromptKib]), [180, 150], 'the server leaves an over-cap reviewer out whatever the row runs on');
  assert.deepEqual(crossed(rows, []), [undefined, undefined], 'an older binary would skip the member and launch the reviewer anyway');
  assert.deepEqual(crossed([ROW()], [FEATURES.maxPromptKib]), [undefined], 'a row with no cap sends nothing');
});
