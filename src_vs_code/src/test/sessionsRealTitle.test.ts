import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { sourceOfTerminal } from '../chatStore';
import { credsSession } from '../credsSession';
import { readOpenAnswer, terminalMatches } from '../credsSessionContract';
import { reattachPlan, type HeldTerminal, type Orphan } from '../terminalReattach';
import { readsKey, remoteRoad } from '../remoteRead';
import { refusal, world } from './remoteRoadFakes';

/**
 * Re-review findings 0 and 6 (2026-12-12): creds 1.28.0 titles the terminal of a session `Creds SSH: [folder / ]<entry> [<session>]`, and answers `terminal` as `<entry> [<session>]`.
 * The title below is BUILT from a creds-shaped answer, the way creds builds it (a folder, a separator, the answer's `terminal`), and then driven through every consumer that reads a terminal's name:
 * the match of the editor's terminal with the answer, the name reader, the chat source of a terminal, the reattach plan after a reload, and the road of the resume reader.
 */

const ASKED = { session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude' } } as const;
const ANSWER = { opened: true, session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude' }, reused: false, terminal: 'vm1 [work]', window: { pid: 4242, remote: 'wsl' } } as const;

/** The tab title as creds builds it: the fixed words, the folder when the entry is in one, and the `terminal` of the answer. */
const titleOf = (terminal: string, folder?: string): string => `Creds SSH: ${folder === undefined ? '' : `${folder} / `}${terminal}`;

test('the 1.28.0 answer is read, and its terminal matches the tab titled by creds, with and without a folder', () => {
  const read = readOpenAnswer(ANSWER, ASKED);

  assert.equal(read.kind, 'opened');
  assert.ok(read.kind === 'opened');
  for (const title of [titleOf(read.terminal, 'ssh connections'), titleOf(read.terminal), titleOf(read.terminal, 'a / b')]) {
    assert.equal(terminalMatches(title, read.terminal), true, title);
    const named = credsSession(title);
    assert.equal(named.kind, 'creds-ssh', title);
    assert.ok(named.kind === 'creds-ssh' && named.session === 'work' && named.title.endsWith('vm1'), title);
  }
  assert.equal(terminalMatches(titleOf('vm1 [other]', 'ssh connections'), read.terminal), false);
});

test('the real title is a creds terminal for the reattach plan: one restored conversation and one live terminal bind, and a terminal that already holds a conversation does not', () => {
  const title = titleOf('vm1 [work]', 'ssh connections');
  const orphan: Orphan = { key: { orphan: title }, name: title };
  const live: HeldTerminal = { key: { terminal: title }, name: title, exited: false, holds: 'nothing' };

  assert.deepEqual(reattachPlan([orphan], [live], title), { kind: 'bind', from: orphan.key, to: live.key });
  assert.equal(reattachPlan([orphan], [{ ...live, holds: 'final' }], title).kind, 'leave');
  assert.equal(sourceOfTerminal(title).kind, 'terminal');
});

test('the real title is refused by the resume reader\'s road with its own sentence before any consent or ssh, and its overflow items are not shown', async () => {
  const title = titleOf('vm1 [work]', 'ssh connections');
  const held = world({ list: [] });

  const said = refusal(await remoteRoad(held.seams, title, 'question'));

  assert.match(said, /opened by creds over its own connection/u);
  assert.equal(held.w.asks.length + held.w.runs.length + held.w.view.updates.length, 0, 'it asked, wrote or spawned');
  assert.equal(readsKey(title, []), false);
});
