import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { presetEndpoint, vaultKeyRow } from '../apiKeyVendors';
import { parseProviderNotes } from '../providers';
import { vendorsFrom } from '../vendors';
import { vendorsEnv } from '../vendorsWire';

/**
 * S3.6 of the "feature review" plan: the vault's keys are vendors in "Add a reviewer".
 *
 * <p>The operator's words: list every provider that is available, plus one entry per key name in the
 * vault's config entry, shown with a leading `!` because it is an API key — `!grok`, `!qwen`. The
 * server reports the NAMES; the values never leave it, and nothing on this side could hold one.</p>
 */

const KEY_VALUE = 'sk-live-0123456789abcdefghijklmnopqrstuv';

test('no key value ever crosses: only names are read off the providers answer', () => {
  // What a defective or hostile server might send: a map of names to values, and junk beside a name.
  const notes = parseProviderNotes(JSON.stringify({
    providers: [],
    vaultNote: '2 vendor key(s) loaded',
    vaultRead: true,
    vaultKeyNames: ['Grok', 'qwen', { grok: KEY_VALUE }, KEY_VALUE.replace(/-/gu, ' '), 42, 'qwen'],
  }));

  assert.deepEqual(notes.vaultKeys, ['grok', 'qwen']);
  assert.ok(!JSON.stringify(notes).includes('0123456789abcdef'), 'nothing value-shaped is kept');
});

test('choosing !qwen writes an api row whose key is qwen, and the key name crosses to the server', () => {
  const chosen = vaultKeyRow('qwen', presetEndpoint('qwen'), 'qwen3.8-max', new Set(['codex']));

  assert.equal(chosen.id, 'qwen');
  assert.equal(chosen.runtime, 'api');
  assert.equal(chosen.vaultKeyName, 'qwen');
  assert.equal(chosen.model, 'qwen3.8-max');
  assert.equal(chosen.baseUrl, 'https://token-plan.ap-southeast-1.maas.aliyuncs.com/compatible-mode/v1');

  const [stored] = vendorsFrom([chosen]);
  assert.equal(stored?.vaultKeyName, 'qwen', 'the key name survives being saved and read back');
  const wire = JSON.parse(vendorsEnv([chosen])) as Record<string, unknown>[];
  assert.equal(wire[0]?.['key'], 'qwen');
});
