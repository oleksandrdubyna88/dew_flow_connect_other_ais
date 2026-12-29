import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { resumedPick } from '../chatCatalogModels';
import { catalogUsing, EMPTY_DISCOVERY } from '../chatDiscovery';
import { chatProvidersFromPresets } from '../chatModels';
import { chatRunSpec, type ModelPreset } from '../chatPresets';
import type { MovedPreset } from '../chatPresetMove';
import { CONVERSATION_VERSION, recordFrom } from '../chatStore';

/**
 * E4.6a of research/PLAN_one_model_catalog.md, the guarantee the move exists to keep: a conversation resumed after its
 * preset moved into the catalog opens on the SAME model — the row it was spoken to when that row is still there, and an
 * old preset id followed to the row it became — never the first model in the list, which is somebody else's model,
 * prompt and effort.
 */

const model = (id: string, extra: Partial<ModelPreset> = {}): ModelPreset => ({
  id, name: id, runtime: 'claude', model: 'opus', main: false, executablePath: '', baseUrl: '', ...extra,
});

/** Two rows that offer the same model name: a model name alone cannot tell them apart. */
const MODELS = [model('chat-fast', { model: 'sonnet' }), model('chat-deep', { model: 'sonnet' })];
const RECORD: readonly MovedPreset[] = [{ presetId: 'preset-7', runtime: 'claude', model: 'sonnet', name: 'Deep', rowId: 'chat-deep' }];

test('a recorded row that is gone stays the row the conversation names — refused by name, never quietly replaced', () => {
  // Falling back to the model name resumed it on whichever row still offered that model — somebody else's row, prompt
  // and effort, unasked (the risk consultation of epic 4, R1). The chat's own rule is that a row a person named and
  // which cannot answer is refused BY NAME (readyToChat), and the person picks another.
  const onlyFast = chatProvidersFromPresets([MODELS[0]!], catalogUsing(EMPTY_DISCOVERY, []));

  assert.deepEqual(resumedPick(onlyFast, [chatRunSpec(MODELS[0]!)], RECORD, 'chat-removed', 'sonnet'), { providerId: 'chat-removed', modelId: 'sonnet', candidates: [] });
});

test('the record keeps the row it was spoken to; one written before it existed reads as it did', () => {
  const base = {
    version: CONVERSATION_VERSION, rev: 1, id: 'c1', title: 't', passage: '', modelId: 'sonnet', messages: [], fromSession: false, carryFrom: 0,
    source: { kind: 'none' }, workspace: '', createdAt: 1, updatedAt: 1,
  };
  const at = base;

  assert.equal(recordFrom({ ...at, providerId: 'chat-deep' })?.providerId, 'chat-deep');
  assert.equal(recordFrom(at)?.providerId, undefined);
  assert.ok(recordFrom({ ...at, providerId: 42 }) !== undefined, 'a malformed field threw the whole conversation away');
  assert.equal(recordFrom({ ...at, providerId: 42 })?.providerId, undefined);
});
