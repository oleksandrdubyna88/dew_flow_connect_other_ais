import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CLAUDE_PANEL_VIEW_TYPE, KnownPanel, TabSnapshot, sourceSession } from '../sessionKey';

/**
 * The test the gate asked for by name, twice, from two different vendors.
 *
 * <p>`twoTabsOneLabel` is the whole reason this module exists: the first version of the plan keyed a
 * conversation by the tab's LABEL and called the collision an accepted risk. Two reviewers refused
 * that independently, and the failure they described is the worst kind — a follow-up that is
 * answered, correctly, about somebody else's question.</p>
 */

let made = 0;
function tab(label: string, viewType: string = CLAUDE_PANEL_VIEW_TYPE): TabSnapshot {
  // A fresh object every call: identity is the point, so two tabs must never accidentally be one.
  made += 1;
  return { key: { tab: made }, label, viewType };
}

function panelFor(t: TabSnapshot): KnownPanel {
  return { key: t.key, label: t.label };
}

test('two tabs sharing one label are two sessions, not one', () => {
  const first = tab('main');
  const second = tab('main');
  const known = [panelFor(first)];

  const match = sourceSession(second, [first, second], known);

  assert.strictEqual(match?.kind, 'new', 'the second tab was collapsed into the first tab’s panel');
  assert.strictEqual(match?.key, second.key);
  assert.notStrictEqual(match?.key, first.key);
});
