import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { chatModelEdit, type ChatModelStores } from '../chatModelEdits';
import { DEFAULT_VENDORS } from '../vendors';

/**
 * E4.6a of research/PLAN_one_model_catalog.md: the chat presets page edits ONE store. A model that is a catalog row is
 * edited on the row — so a moved preset can never be edited in `chatModelPresets` again — and a preset the move has not
 * taken (before the move, after a refused one, in a restored layer) keeps its own path. Main is the chat model.
 */

const chatRow = { id: 'chat-a', name: 'A', runtime: 'claude', model: 'opus', enabled: true, plan: false, code: false, document: false, baseUrl: '', executablePath: '', uses: ['chat'], vaultKeyName: 'a' };
const reviewer = { ...DEFAULT_VENDORS[0]!, uses: ['chat'] } as Record<string, unknown>;
const stores = (extra: Partial<ChatModelStores> = {}): ChatModelStores => ({
  rows: [...DEFAULT_VENDORS.map((row) => ({ ...row })), chatRow, reviewer].filter((row, at, all) => all.findIndex((one) => one['id'] === row['id']) === at),
  presets: [{ id: 'old', name: 'Old', runtime: 'claude', model: 'haiku', main: false }],
  chatModel: 'chat-a',
  ...extra,
});

test('removing a chat-only row removes it; removing a reviewer from the chat only unticks Chat', () => {
  const gone = chatModelEdit({ kind: 'remove', list: 'model', id: 'chat-a' }, stores())[0]!.value as readonly Record<string, unknown>[];
  assert.ok(!gone.some((row) => row['id'] === 'chat-a'));

  const unticked = chatModelEdit({ kind: 'remove', list: 'model', id: reviewer['id'] as string }, stores())[0]!.value as readonly Record<string, unknown>[];
  const still = unticked.find((row) => row['id'] === reviewer['id'])!;
  assert.deepEqual(still['uses'], [], 'a reviewer was deleted for leaving the chat');
});
