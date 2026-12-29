import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ChatEntry, ChatPanels } from '../chatPanels';
import { sourceOfTerminal, type ConversationSource } from '../chatStore';
import { Thread, threads } from '../chatThread';
import {
  type Marks,
  type Reattach,
  type ReattachWindow,
  reattachIn,
  reattachRestoredIn,
} from '../terminalReattach';
import { type LiveTerminal } from '../terminalSource';

/**
 * Re-attach of a terminal's conversation after a reload (research/PLAN_the_chat_opens_from_a_terminal_E3.md, S1): the rule, the second look
 * before the re-key, the provisional bind and its undo.
 *
 * <p>Pure, like the module: no `vscode`. A `Terminal` is any object here — the key is the object, never its name. The orchestration
 * tests (S1-T10 and S1-T13…T18) run over a REAL `ChatPanels`, the real marks and a window whose terminals the test opens and
 * closes; what stands in for the editor is only the list of terminals.</p>
 */

const NAME = 'Creds: h / s';

/** The plan, with the answer a test names spelled out in its failure. */
const leaves = (answer: Reattach, why: string, message: string): void => {
  assert.deepEqual(answer, { kind: 'leave', why }, message);
};

/** A window the test opens and closes terminals in, over a REAL registry and the real marks. */
interface World {
  readonly panels: ChatPanels;
  readonly marks: Marks;
  readonly win: ReattachWindow;
  readonly list: LiveTerminal[];
  /** An open conversation keyed by a plain object, filed under this terminal name — what a reload leaves. */
  readonly orphan: (name: string) => { readonly key: object; readonly id: object };
  /** A terminal appears in the window. */
  readonly terminal: (name: string) => object;
  /** A conversation under this key. */
  readonly put: (key: object, source: ConversationSource) => { readonly id: object };
  readonly close: (terminal: object) => void;
  readonly disposed: object[];
}

function newWorld(): World {
  const panels = new ChatPanels();
  const marks: Marks = new WeakMap();
  const list: LiveTerminal[] = [];
  const disposed: object[] = [];
  const put = (key: object, source: ConversationSource): { readonly id: object } => {
    const id = {};
    // A thread with only the field the rules read (`source`): if they ever read another, it throws here.
    threads.set(id, { source } as unknown as Thread);
    const entry = (): ChatEntry => ({ id, panel: { reveal() {}, dispose() {}, post() {}, isActive: () => false }, session: { dispose() { disposed.push(id); } } });
    panels.open(key, 'label', entry);

    return { id };
  };

  return {
    panels,
    marks,
    list,
    disposed,
    win: { panels, marks, terminals: () => [...list] },
    orphan: (name) => {
      const key = {};

      return { key, id: put(key, sourceOfTerminal(name)).id };
    },
    terminal: (name) => {
      const key = { terminal: name };
      list.push({ key, name, exited: false });

      return key;
    },
    put,
    close: (terminal) => {
      list.splice(list.findIndex((one) => one.key === terminal), 1);
    },
  };
}

/** The two triggers a window has for a name, each as the host runs it: a terminal opens, a conversation is restored. */
function triggers(world: World): {
  readonly open: (name: string) => { readonly terminal: object; readonly answer: Reattach };
  readonly restore: (name: string) => { readonly orphan: { readonly key: object; readonly id: object }; readonly answer: Reattach };
} {
  return {
    // `bindReattach`: the terminal appears in the window, then `reattachByName(panels, opened.name)`.
    open: (name) => {
      const terminal = world.terminal(name);

      return { terminal, answer: reattachIn(world.win, name) };
    },
    // `restoreChatTab`: the conversation is registered under a key of its own, then `reattachRestored` over its source.
    restore: (name) => {
      const orphan = world.orphan(name);

      return { orphan, answer: reattachRestoredIn(world.win, sourceOfTerminal(name)) };
    },
  };
}

test('S1-T10: the race, in both orders, over a real registry, each trigger run as the host runs it', () => {
  // (a) the conversation was restored first (its trigger finds no terminal), then the terminal opens.
  const a = newWorld();
  const ta = triggers(a);
  const first = ta.restore(NAME);

  assert.equal(first.answer.kind, 'leave', 'a restored conversation bound a terminal that was not there');
  const opened = ta.open(NAME);

  assert.equal(opened.answer.kind, 'bind', 'a terminal that opened after its chat was restored did not find it');
  assert.equal(a.panels.get(opened.terminal)?.id, first.orphan.id, 'a terminal that opened after its chat was restored did not get it');
  assert.equal(a.panels.get(first.orphan.key), undefined, 'the conversation sits under two keys');

  // (b) the terminal opened first (its trigger finds no orphan), then the restore trigger for that record's name.
  const b = newWorld();
  const tb = triggers(b);
  const early = tb.open(NAME);

  leaves(early.answer, 'no orphan', 'a terminal bound a conversation that did not exist');
  const late = tb.restore(NAME);

  assert.equal(late.answer.kind, 'bind', 'a terminal that opened before its chat was restored stayed apart');
  assert.equal(b.panels.get(early.terminal)?.id, late.orphan.id, 'a terminal that opened before its chat was restored stayed apart');

  // (c) two terminals of the name and one conversation, the two triggers in every order the restore can fall in: whatever binds on the way
  // is undone when the second terminal opens, and nothing is left bound.
  const orders: readonly (readonly ('open' | 'restore')[])[] = [
    ['restore', 'open', 'open'],
    ['open', 'restore', 'open'],
    ['open', 'open', 'restore'],
  ];
  for (const order of orders) {
    const c = newWorld();
    const tc = triggers(c);
    const seen: Reattach[] = [];
    const terminals: object[] = [];
    let orphan: { readonly key: object; readonly id: object } | undefined;
    for (const step of order) {
      if (step === 'open') {
        const opened2 = tc.open(NAME);
        terminals.push(opened2.terminal);
        seen.push(opened2.answer);
      } else {
        const restored = tc.restore(NAME);
        orphan = restored.orphan;
        seen.push(restored.answer);
      }
    }
    const label = order.join(', ');

    for (const terminal of terminals) {
      assert.equal(c.panels.get(terminal), undefined, `a conversation stayed on one of two terminals of its name (${label})`);
    }
    assert.equal(seen[seen.length - 1]?.kind === 'bind', false, `the last trigger bound with two terminals of the name (${label})`);
    // An undo moves the conversation to a fresh key of its own, so it is found by its id, not by the key it was restored under.
    const own = c.panels.keyOf(orphan!.id);

    assert.ok(own !== undefined && !terminals.includes(own), `the conversation is not open on a key of its own (${label})`);
  }
});
