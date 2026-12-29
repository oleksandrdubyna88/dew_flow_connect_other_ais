import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  restoreDecision,
} from '../chatRestore';
import { ConversationRecord } from '../chatStore';
import { SavedTab } from '../chatTabs';

/**
 * What a reload does about each of the store's four answers — the decision as values, the two pages
 * as text, and the `vscode` half read as source.
 *
 * <p>Story A2 made the store's read typed for exactly one consumer: the serializer, which disposed a
 * panel over "no record" and must not do that over a permissions error or a record a newer build
 * wrote. This is where that consumer is held to it. The two answers that keep the tab get a DEFINED
 * tab — a sentence, the id preserved for the next reload, and a retry where one makes sense — not an
 * undisposed panel with no handlers, which is a blank tab with no explanation. And a tab is never
 * blank while the migration runs: it says it is restoring, and it waits only so long.</p>
 */

const AT = Date.UTC(2026, 8, 13, 12, 0, 0);

const legacy: SavedTab = { id: 'a1', savedAt: AT - 500, title: 'main', passage: 'p', modelId: 'codex', messages: [{ role: 'you', text: 'hi' }] };

test('absent in the store AND in the memento disposes; absent in the store alone restores the memento copy at baseline 0', () => {
  assert.deepEqual(restoreDecision({ kind: 'absent' }, undefined, 'D:\\rsd\\coai'), { kind: 'dispose' });

  const decision = restoreDecision({ kind: 'absent' }, legacy, 'D:\\rsd\\coai');

  assert.equal(decision.kind, 'restore');
  const restored = (decision as { record: ConversationRecord }).record;
  assert.equal(restored.id, 'a1');
  assert.equal(restored.rev, 0, 'a memento copy has no disk revision; anything else makes the first save a swap against a number nobody read');
  assert.deepEqual(restored.messages, legacy.messages);
  assert.equal(restored.modelId, 'codex');
  assert.equal(restored.workspace, 'D:\\rsd\\coai');
  assert.deepEqual(restored.source, { kind: 'none' });
  assert.equal(restored.createdAt, legacy.savedAt);
});

// ---------------------------------------------------------------------------------------------
// The `vscode` half, which can only be read.
// ---------------------------------------------------------------------------------------------
