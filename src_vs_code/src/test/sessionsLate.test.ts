import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { CredsArgs } from '../credsMcpClient';
import type { CredsOutcome } from '../credsMcpWire';
import type { PendingRecord } from '../sessionRecordConfirm';
import { createSession, type CommandResult } from '../sessionCommands';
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

/** The arguments that a create of 'h-1' / 'work' sends, with the Claude session id it typed (none: no `resume`). A test below proves that this is what the real create sends. */
const createArgs = (resume?: string): Late['args'] => ({ entry: 'h-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', ...(resume === undefined ? {} : { resume }) } });
/** The arguments of an attach of the same session that sent no start (a saved command that starts nothing). */
const ATTACH_ARGS = { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach' } as const;
const ended = (sentence: string, gaveUp = false): CommandResult => ({ sentence, changed: false, ...(gaveUp ? { gaveUp: true } : {}) });

function rig(rowKey: string | undefined = undefined, provingTerminal: string | undefined = undefined) {
  const lingering = { now: false };
  const started: [PendingRecord, string][] = [];
  const tracked: [string, string, string, boolean][] = [];
  const said: string[] = [];
  const opens = new LateOpens({
    provisional: { start: (pending, terminal) => { started.push([pending, terminal]); }, proving: (entry, session, terminal) => entry === 'h-1' && session === 'work' && terminal === provingTerminal },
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

  r.opens.answer(late(answer({ start: { program: 'claude', resume: '123e4567-e89b-12d3-a456-426614174000' } }), createArgs('123e4567-e89b-12d3-a456-426614174000')));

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
  r.opens.answer(late(answer({ start: { program: 'claude', resume: first } }), createArgs(first)));

  assert.equal(r.started.length, 1);
  assert.equal(r.started[0][0].record.claudeSessionId, first, 'the request that creds got carried the first id');
});

test('a late refusal of a create retires its expectation: a later late attach of the same host and session is tracked as an attach, not taken for the refused create', () => {
  const r = rig('record:h-1/work');
  r.opens.expectCreate({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: '123e4567-e89b-12d3-a456-426614174001' });

  r.opens.answer(late({ kind: 'refused', error: 'The person declined.', hint: '' }, createArgs('123e4567-e89b-12d3-a456-426614174001')));
  r.opens.answer(late(answer({ start: undefined }), ATTACH_ARGS));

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

  const one = r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: first }, async () => { sent.push('first'); await waiting; r.lingering.now = true; return ended('timed out', true); });
  const refused = await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: second }, () => { sent.push('second'); return Promise.resolve(ended('sent')); });
  const other = await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'other', hostName: 'prod' }, () => { sent.push('other'); return Promise.resolve(ended('sent')); });
  release();
  assert.equal((await one)?.sentence, 'timed out');
  r.opens.answer(late(answer({ start: { program: 'claude', resume: first } }), createArgs(first)));

  assert.equal(refused, undefined, 'the second create is refused');
  assert.match(createBusySentence('work'), /"work" is already being made.*Nothing was sent/u);
  assert.equal(other?.sentence, 'sent', 'another session of the host is not held back');
  assert.deepEqual(sent, ['first', 'other'], 'the second create sent nothing');
  assert.equal(r.started.length, 1);
  assert.equal(r.started[0][0].record.claudeSessionId, first);
});

test('a create that ended in time leaves nothing expected, and the next create of the same host and session goes through', async () => {
  const r = rig();

  assert.equal((await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' }, () => Promise.resolve(ended('one'))))?.sentence, 'one');
  assert.equal((await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' }, () => Promise.resolve(ended('two'))))?.sentence, 'two');
  await assert.rejects(r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' }, () => Promise.reject(new Error('boom'))), /boom/u);
  assert.equal((await r.opens.expecting({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' }, () => Promise.resolve(ended('three'))))?.sentence, 'three', 'a create that threw is not in flight any more');
  r.opens.answer(late(answer()));
  assert.deepEqual(r.started, [], 'nothing is left to reconcile');
});

// ── SESSIONS-6: an expectation belongs to the request that made it ─────────────────────────────────────────────────────────────────────────────────────────────

/** A create that coai gave up waiting for: the client lingers it (the flag flips while the create runs) and the result says it gave up. */
const givesUp = (r: ReturnType<typeof rig>, input: Parameters<LateOpens['expecting']>[0]): Promise<CommandResult | undefined> =>
  r.opens.expecting(input, () => { r.lingering.now = true; return Promise.resolve(ended('timed out', true)); });

const B = '123e4567-e89b-12d3-a456-4266141740b0';
const inputB = { hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', resumeId: B } as const;

test('SESSIONS-6: the arguments that these tests give a late answer for a create are the ones the real create sends', async () => {
  const sent: CredsArgs[] = [];
  const port = { call: (_tool: string, args: CredsArgs) => { sent.push(args); return { result: Promise.resolve<CredsOutcome>({ kind: 'failed', why: 'deadline', sentence: 'late' }) }; } };

  await createSession(port, inputB);
  await createSession(port, { hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' });

  assert.deepEqual(sent, [createArgs(B), createArgs()]);
});

test('SESSIONS-6: a create that was refused in time keeps no expectation although ANOTHER open of the same session lingers, so that open\'s late answer is not taken for the create', async () => {
  const r = rig('record:h-1/work');

  // An attach X of this host and session gave up while the create ran, so it lingers when the create ends: the create itself was answered in time.
  const result = await r.opens.expecting(inputB, () => { r.lingering.now = true; return Promise.resolve(ended('refused by creds, in time')); });
  r.opens.answer(late(answer({ start: undefined }), ATTACH_ARGS));

  assert.equal(result?.sentence, 'refused by creds, in time');
  assert.deepEqual(r.started, [], 'the refused create left no record behind');
  assert.deepEqual(r.tracked, [['record:h-1/work', 'work', 'prod [work]', false]], 'the late answer is the attach that it was');
});

test('SESSIONS-6: a late answer of another open (no start, or another resume id) does not consume the expectation of a create that is still lingering: the create\'s own late answer still saves ITS record', async () => {
  const r = rig('record:h-1/work');
  await givesUp(r, inputB);

  r.opens.answer(late(answer({ start: undefined }), ATTACH_ARGS));
  r.opens.answer(late(answer({ start: { program: 'claude', resume: '123e4567-e89b-12d3-a456-4266141740b1' } }), createArgs('123e4567-e89b-12d3-a456-4266141740b1')));
  assert.equal(r.started.length, 0, 'neither of the others made a record');

  r.opens.answer(late(answer({ start: { program: 'claude', resume: B } }), createArgs(B)));

  assert.equal(r.started.length, 1);
  assert.equal(r.started.at(0)?.[0].record.claudeSessionId, B);
});

test('SESSIONS-6: an unrelated late refusal does not retire the expectation of a lingering create; the refusal of the create itself does', async () => {
  const r = rig('record:h-1/work');
  await givesUp(r, inputB);

  r.opens.answer(late({ kind: 'refused', error: 'The person declined another open.', hint: '' }, ATTACH_ARGS));
  r.opens.answer(late(answer({ start: { program: 'claude', resume: B } }), createArgs(B)));
  assert.equal(r.started.length, 1, 'the create is still expected after an unrelated refusal');

  const own = rig('record:h-1/work');
  await givesUp(own, inputB);
  own.opens.answer(late({ kind: 'refused', error: 'The person declined.', hint: '' }, createArgs(B)));
  own.opens.answer(late(answer({ start: { program: 'claude', resume: B } }), createArgs(B)));
  assert.deepEqual(own.started, [], 'its own refusal retired it');
});

test('SESSIONS-6: a create that gave up and lingers keeps its expectation (the late answer is the create\'s), and one that did not give up never does', async () => {
  const gaveUp = rig();
  await givesUp(gaveUp, inputB);
  gaveUp.opens.answer(late(answer({ start: { program: 'claude', resume: B } }), createArgs(B)));
  assert.equal(gaveUp.started.length, 1);

  const answered = rig();
  await answered.opens.expecting(inputB, () => { answered.lingering.now = true; return Promise.resolve(ended('refused')); });
  answered.opens.answer(late(answer({ start: { program: 'claude', resume: B } }), createArgs(B)));
  assert.deepEqual(answered.started, []);
});

test('a late "opened" for an attach of a known row whose terminal is a new session\'s still being confirmed is not armed by the attach: the confirmation arms it; it is still said', () => {
  const r = rig('record:h-1/work', 'prod [work]');
  r.opens.answer(late(answer()));

  assert.deepEqual(r.tracked, []);
  assert.equal(r.said.length, 1);
});
