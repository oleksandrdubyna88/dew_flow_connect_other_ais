import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { CredsOutcome } from '../credsMcpWire';
import type { PendingRecord } from '../sessionRecordConfirm';
import { createBusySentence, LateOpens, type Late } from '../sessionsLate';

/**
 * Re-review finding 5 (2026-12-12): creds can answer "opened" after coai stopped waiting (a local cancel or deadline does not cancel the dialog in creds). What coai does with such an answer:
 * a create that was waited for becomes a PROVISIONAL record with its terminal (so a terminal is never opened and forgotten); an attach of a known row is tracked by the reconnect; any other
 * terminal is said. A late answer that is not an opened session is not a terminal and says nothing.
 */

const OPEN_ARGS = { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude' } } as const;
const answer = (over: Record<string, unknown> = {}): CredsOutcome => ({
  kind: 'ok', body: { opened: true, session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude' }, reused: false, terminal: 'prod [work]', window: { pid: 4242, remote: 'wsl' }, ...over },
});
const late = (outcome: CredsOutcome, args: Late['args'] = OPEN_ARGS): Late => ({ tool: 'creds_open_terminal', args, outcome });

function rig(rowKey: string | undefined = undefined) {
  const lingering = { now: false };
  const started: [PendingRecord, string][] = [];
  const tracked: [string, string, string, boolean][] = [];
  const said: string[] = [];
  const opens = new LateOpens({
    provisional: { start: (pending, terminal) => { started.push([pending, terminal]); } },
    rowKeyOf: () => rowKey,
    lingering: () => lingering.now,
    attached: (key, session, terminal, startedWithClaude) => { tracked.push([key, session, terminal, startedWithClaude]); },
    say: (message) => { said.push(message); },
  });

  return { opens, started, tracked, said, lingering };
}

test('a late "opened" for a create that was waited for becomes a provisional record with its terminal, and the person is told that a terminal opened after they stopped waiting', () => {
  const r = rig();
  r.opens.expectCreate({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', user: 'deploy' });

  r.opens.answer(late(answer()));

  assert.deepEqual(r.started, [[{ record: { hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', user: 'deploy' }, reused: false, started: true }, 'prod [work]']]);
  assert.equal(r.said.length, 1);
  assert.match(r.said[0], /after you stopped waiting/u);
  assert.deepEqual(r.tracked, []);
  r.opens.answer(late(answer()));
  assert.equal(r.started.length, 1, 'the create is reconciled once');
});

test('a late "opened" for a create that had a typed Claude session id keeps the id in the provisional record', () => {
  const r = rig();
  r.opens.expectCreate({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: '123E4567-E89B-12D3-A456-426614174000' });

  r.opens.answer(late(answer()));

  assert.equal(r.started[0][0].record.claudeSessionId, '123e4567-e89b-12d3-a456-426614174000');
});

test('a late "opened" for an attach of a known row is tracked by the reconnect, so its drop is seen; for a session coai does not know it is only said', () => {
  const known = rig('record:h-1/work');
  known.opens.answer(late(answer()));
  assert.deepEqual(known.tracked, [['record:h-1/work', 'work', 'prod [work]', true]]);
  assert.equal(known.said.length, 1);
  assert.deepEqual(known.started, []);

  const unknown = rig(undefined);
  unknown.opens.answer(late(answer()));
  assert.deepEqual(unknown.tracked, []);
  assert.equal(unknown.said.length, 1);
  assert.match(unknown.said[0], /prod \[work\]/u);
});

test('a late answer that is not an opened session of the call (a refusal, an old creds, a closed child, another tool, another session) is not a terminal: nothing is recorded, tracked or said', () => {
  const r = rig('record:h-1/work');
  r.opens.expectCreate({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' });

  r.opens.answer(late({ kind: 'refused', error: 'No.', hint: '' }));
  r.opens.answer(late({ kind: 'ok', body: { opened: true } }));
  r.opens.answer(late({ kind: 'failed', why: 'closed', sentence: 'ended' }));
  r.opens.answer({ tool: 'creds_list', args: {}, outcome: answer() });
  r.opens.answer(late(answer({ session: 'other' })));

  assert.deepEqual([r.started, r.tracked, r.said], [[], [], []]);
});

test('a create that was given up is forgotten: a late answer after forget is said, never recorded', () => {
  const r = rig();
  r.opens.expectCreate({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' });
  r.opens.forgetCreate('h-1', 'work');

  r.opens.answer(late(answer()));

  assert.deepEqual(r.started, []);
  assert.equal(r.said.length, 1);
});

test('a retry of a create that is still lingering does not replace the expectation of the first: the late answer of the first saves the id that was SENT, not the id of the refused retry', () => {
  const r = rig();
  const first = '123e4567-e89b-12d3-a456-426614174001';
  const retry = '123e4567-e89b-12d3-a456-426614174002';
  r.opens.expectCreate({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: first });
  r.lingering.now = true;

  r.opens.expectCreate({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: retry });
  r.opens.answer(late(answer()));

  assert.equal(r.started.length, 1);
  assert.equal(r.started[0][0].record.claudeSessionId, first, 'the request that creds got carried the first id');
});

test('a late refusal of a create retires its expectation: a later late attach of the same host and session is tracked as an attach, not taken for the refused create', () => {
  const r = rig('record:h-1/work');
  r.opens.expectCreate({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: '123e4567-e89b-12d3-a456-426614174001' });

  r.opens.answer(late({ kind: 'refused', error: 'The person declined.', hint: '' }));
  r.opens.answer(late(answer(), { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach' }));

  assert.deepEqual(r.started, [], 'no provisional record from the old create');
  assert.deepEqual(r.tracked, [['record:h-1/work', 'work', 'prod [work]', false]], 'the attach is tracked by the reconnect');
});

test('a second create of the same host and session while the first still waits is refused and sends nothing; the late answer of the first saves the id that the FIRST sent', async () => {
  const r = rig();
  const first = '123e4567-e89b-12d3-a456-426614174001';
  const second = '123e4567-e89b-12d3-a456-426614174002';
  const sent: string[] = [];
  let release: () => void = () => undefined;
  const waiting = new Promise<void>((resolve) => { release = resolve; });

  const one = r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: first }, async () => { sent.push('first'); await waiting; r.lingering.now = true; return 'timed out'; });
  const refused = await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: second }, () => { sent.push('second'); return Promise.resolve('sent'); });
  const other = await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'other', hostName: 'prod' }, () => { sent.push('other'); return Promise.resolve('sent'); });
  release();
  assert.equal(await one, 'timed out');
  r.opens.answer(late(answer()));

  assert.equal(refused, undefined, 'the second create is refused');
  assert.match(createBusySentence('work'), /"work" is already being made.*Nothing was sent/u);
  assert.equal(other, 'sent', 'another session of the host is not held back');
  assert.deepEqual(sent, ['first', 'other'], 'the second create sent nothing');
  assert.equal(r.started.length, 1);
  assert.equal(r.started[0][0].record.claudeSessionId, first);
});

test('a create that ended in time leaves nothing expected, and the next create of the same host and session goes through', async () => {
  const r = rig();

  assert.equal(await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' }, () => Promise.resolve('one')), 'one');
  assert.equal(await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' }, () => Promise.resolve('two')), 'two');
  await assert.rejects(r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' }, () => Promise.reject(new Error('boom'))), /boom/u);
  assert.equal(await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' }, () => Promise.resolve('three')), 'three', 'a create that threw is not in flight any more');
  r.opens.answer(late(answer()));
  assert.deepEqual(r.started, [], 'nothing is left to reconcile');
});
