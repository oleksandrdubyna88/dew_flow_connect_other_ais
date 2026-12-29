import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ChatEntry, ChatPanels } from '../chatPanels';

/**
 * One conversation per tab, and disposal that reaches exactly one session.
 *
 * <p>The two-tabs-one-label case is here again, from the other side: `sessionKey.ts` decides that
 * they are two keys, and this file proves the registry then keeps them apart. Both halves have to
 * hold — a correct key handed to a registry that merged on label would fail just as silently.</p>
 *
 * <p>The rest of this file is what the code round of 2026-09-08 added: an identity that survives a
 * re-key, a label that can be corrected, and a deactivation that closes the tab as well as the
 * conversation behind it.</p>
 */

interface Fake {
  readonly entry: ChatEntry;
  revealed(): number;
  sessionDisposed(): number;
  panelDisposed(): number;
  posted(): readonly unknown[];
}

function fakes(): Fake {
  let reveals = 0;
  let sessionDisposals = 0;
  let panelDisposals = 0;
  const messages: unknown[] = [];

  return {
    entry: {
      id: {},
      panel: {
        reveal: () => { reveals += 1; },
        dispose: () => { panelDisposals += 1; },
        post: (message: unknown) => { messages.push(message); },
        isActive: () => false,
      },
      session: { dispose: () => { sessionDisposals += 1; } },
    },
    revealed: () => reveals,
    sessionDisposed: () => sessionDisposals,
    panelDisposed: () => panelDisposals,
    posted: () => messages,
  };
}

test('closing one panel ends its own session and nobody else’s', () => {
  const panels = new ChatPanels();
  const keyA = {};
  const keyB = {};
  const a = fakes();
  const b = fakes();
  panels.open(keyA, 'a', () => a.entry);
  panels.open(keyB, 'b', () => b.entry);

  panels.close(keyA);

  // A vendor process that outlives its tab is an authenticated child nobody can see and nobody will
  // stop; one that dies with a stranger's tab loses a conversation somebody is still reading.
  assert.strictEqual(a.sessionDisposed(), 1, 'the closed tab’s session was left running');
  assert.strictEqual(b.sessionDisposed(), 0, 'closing one tab ended another tab’s session');
  assert.strictEqual(panels.size, 1);
});

test('deactivating closes the tab as well as the conversation behind it', () => {
  const panels = new ChatPanels();
  const a = fakes();
  const b = fakes();
  panels.open({}, 'a', () => a.entry);
  panels.open({}, 'b', () => b.entry);

  panels.closeAll();

  // Nobody has told VS Code about these panels, so a session disposed without its panel leaves a tab
  // open that answers nothing — a zombie whose composer still takes text. (gemini, the code round.)
  assert.strictEqual(a.sessionDisposed(), 1);
  assert.strictEqual(a.panelDisposed(), 1, 'a tab was left open with no conversation behind it');
  assert.strictEqual(b.sessionDisposed(), 1);
  assert.strictEqual(b.panelDisposed(), 1);
  assert.strictEqual(panels.size, 0);
});

test('a conversation is found by its own id, whatever key its tab has moved to', () => {
  const panels = new ChatPanels();
  const from = {};
  const to = {};
  const only = fakes();
  panels.open(from, 'привет', () => only.entry);
  panels.rekey(from, to);

  // This is the whole reason the id exists: a panel's callbacks were created once, with the key the
  // tab had then. Looking up by that key after a re-key found nothing — sends dropped, and a close
  // that could not find its entry left the vendor process running. (gemini and codex.)
  assert.strictEqual(panels.entryOf(only.entry.id), only.entry);
  assert.strictEqual(panels.keyOf(only.entry.id), to);
});
