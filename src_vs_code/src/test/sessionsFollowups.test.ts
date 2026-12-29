import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { join } from 'node:path';
import { test } from 'node:test';
import { CredsMcpClient, type CredsArgs } from '../credsMcpClient';
import type { CredsOutcome } from '../credsMcpWire';
import { NAMED_START_FIELDS, serverVersionOf, updateCredsNamedSentence } from '../credsSessionContract';
import { SPIKE_FACTS } from '../credsSpikeFacts';
import { createCallArgs, createSession, GREET_SKIPPED_SENTENCE, recordOfInput, resumeSession, type CommandResult, type CredsPort, type SessionTarget } from '../sessionCommands';
import { endSession, endThenRemove, readEndAnswer } from '../sessionEnd';
import { SAVED_RECORDS_KEY, SavedRecords, type RecordMemento } from '../sessionRecords';
import { resumeAllPlan, runBatch, SessionsLane, type BatchItem } from '../sessionsLane';
import type { SessionLeaf } from '../sessionsTree';

/**
 * The follow-ups of the E2 pass (issue #1141), the tests whose failure should block a PR (owner 2026-12-29): the record's mark and its migration, the lane's per-session exclusivity and its busy retries,
 * the stop rules of "resume all", the end adapter's outcomes and its older-creds degrade, Remove that keeps the record when the end did not end the session, and the made id in the start.
 */

const UUID = '123e4567-e89b-12d3-a456-426614174000';
const OTHER = '9f0e8d7c-6b5a-4c3d-8e2f-1a0b9c8d7e6f';
const FAKE = join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs');

function memento(initial: unknown): RecordMemento & { readonly held: () => unknown } {
  let value = initial;

  return { get: <T>() => value as T, update: (_key, next) => { value = next; return Promise.resolve(); }, held: () => value };
}

test('records: an old record (no mark) is in resume all; only true is a mark; mark and unmark round trip; a re-create keeps the mark, the id and a field of a newer coai', async () => {
  const old = { hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1', claudeSessionId: UUID, future: 7 };
  const store = memento([old, { hostEntryId: 'h-1', sessionName: 'odd', hostName: 'AI1', excluded: 'yes' }]);
  const records = new SavedRecords(store);
  assert.deepEqual(records.list().map((one) => one.excluded), [undefined, undefined], 'no mark, and a mark that is not true, read as included');

  assert.equal(await records.mark({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1' }, true), true);
  assert.equal(records.list()[0].excluded, true);
  assert.equal(await records.mark({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1' }, true), false, 'the same mark writes nothing');

  assert.equal(await records.add({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1 renamed' }), true, 'a re-create of the same session');
  assert.deepEqual((store.held() as unknown[])[0], { ...old, hostName: 'AI1 renamed', excluded: true }, 'the id, the mark and the unknown field stay');

  assert.equal(await records.mark({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1' }, false), true);
  assert.deepEqual((store.held() as unknown[])[0], { ...old, hostName: 'AI1 renamed' }, 'put back drops the field, nothing else');

  assert.equal(await records.mark({ hostEntryId: 'h-2', sessionName: 'cred', hostName: 'AI2' }, false), false, 'putting back a session with no record writes nothing');
  assert.equal(await records.mark({ hostEntryId: 'h-2', sessionName: 'cred', hostName: 'AI2' }, true), true, 'a row saved only in creds gets a record that holds its mark');
  assert.deepEqual(records.list().find((one) => one.hostEntryId === 'h-2'), { hostEntryId: 'h-2', sessionName: 'cred', hostName: 'AI2', excluded: true });
  assert.equal(SAVED_RECORDS_KEY, 'coai.sessions.saved', 'the key is unchanged: no migration writes');
});

/** A clock whose timers are run by the test. */
function manualClock(): { readonly clock: { readonly setTimeout: (action: () => void, ms: number) => unknown }; readonly waits: number[]; readonly fire: () => void } {
  const pending: (() => void)[] = [];
  const waits: number[] = [];

  return { clock: { setTimeout: (action, ms) => { pending.push(action); waits.push(ms); return pending.length; } }, waits, fire: () => { pending.splice(0).forEach((action) => { action(); }); } };
}

const settle = (): Promise<void> => new Promise((resolve) => { setImmediate(resolve); });

test('lane: one call per session (a second press sends nothing), the calls of different sessions one after another in order, a busy answer tried again after 5, 10 and 20 s and then given up', async () => {
  const { clock, waits, fire } = manualClock();
  const lane = new SessionsLane(clock);
  const order: string[] = [];
  let release: () => void = () => undefined;
  const first = lane.run('h/a', () => new Promise<CommandResult>((resolve) => { order.push('a'); release = () => { resolve({ sentence: 'a', changed: false }); }; }));
  assert.equal(lane.run('h/a', () => Promise.resolve<CommandResult>({ sentence: 'again', changed: false })), undefined, 'a second call of the same session while the first is in flight');
  const second = lane.run('h/b', () => { order.push('b'); return Promise.resolve<CommandResult>({ sentence: 'b', changed: false }); });
  await settle();
  assert.deepEqual(order, ['a'], 'b waits until a has been answered');
  release();
  await first;
  await second;
  assert.deepEqual(order, ['a', 'b']);
  assert.equal(lane.holds('h/a'), false);

  let calls = 0;
  const busy = lane.run('h/c', () => { calls += 1; return Promise.resolve<CommandResult>({ sentence: 'busy', changed: false, busy: true }); });
  for (let round = 0; round < 3; round += 1) {
    await settle();
    fire();
  }
  const ended = await busy;
  assert.equal(calls, 4, 'the first try and three more');
  assert.deepEqual(waits, [5_000, 10_000, 20_000]);
  assert.equal(ended?.busy, true, 'given up with creds own answer');
});

const leaf = (name: string, more: Partial<SessionLeaf> = {}): SessionLeaf => ({
  kind: 'session', id: `record:h-1/${name}`, name, entryName: '', entryId: '', hostEntryId: 'h-1', hostMissing: false, source: 'coai', vm: 'AI1', terminal: `AI1 [${name}]`, saved: { kind: 'claude' }, state: 'not-known', ...more,
});

test('resume all: excluded, host-missing, already open and hostless rows are skipped; a refusal goes on; an older creds, no creds MCP or a give-up stops; a cancel stops before the next', async () => {
  const plan = resumeAllPlan([leaf('a'), leaf('x', { excluded: true }), leaf('m', { hostMissing: true }), leaf('o', { state: 'open-here' }), leaf('n', { hostEntryId: '' }), leaf('b')], (one) => one.hostEntryId !== '');
  assert.deepEqual(plan.resume.map((one) => one.name), ['a', 'b']);
  assert.deepEqual(plan.skipped, [{ name: 'x', why: 'excluded' }, { name: 'm', why: 'host-missing' }, { name: 'o', why: 'open' }, { name: 'n', why: 'no-host' }]);

  const item = (name: string, result: CommandResult): BatchItem => ({ key: `h-1/${name}`, name, run: () => Promise.resolve(result) });
  const opened: CommandResult = { sentence: 'ok', changed: false, opened: true };
  const refused: CommandResult = { sentence: 'No.', changed: false };
  for (const stop of [{ update: true }, { noCreds: true }, { gaveUp: true }]) {
    const lane = new SessionsLane(manualClock().clock);
    const outcome = await runBatch(lane, [item('a', opened), item('b', refused), item('c', { sentence: 'stop', changed: false, ...stop }), item('d', opened)], () => undefined, () => false);
    assert.deepEqual(outcome, { opened: ['a'], failed: [{ name: 'b', sentence: 'No.' }, { name: 'c', sentence: 'stop' }], notTried: ['d'], stoppedBy: 'stop' }, JSON.stringify(stop));
  }
  let asked = 0;
  const cancelled = await runBatch(new SessionsLane(manualClock().clock), [item('a', opened), item('b', opened)], () => undefined, () => { asked += 1; return asked > 2; });
  assert.deepEqual(cancelled.notTried, ['b']);

  // A cancel while the batch's session waits in the lane behind another call: it is not sent when its turn comes.
  const lane = new SessionsLane(manualClock().clock);
  let release: () => void = () => undefined;
  const holder = lane.run('h-1/other', () => new Promise<CommandResult>((resolve) => { release = () => { resolve(opened); }; }));
  let stop = false;
  let sent = 0;
  const waiting = runBatch(lane, [{ key: 'h-1/a', name: 'a', run: () => { sent += 1; return Promise.resolve(opened); } }], () => undefined, () => stop);
  await settle();
  stop = true;
  release();
  await holder;
  const outcome = await waiting;
  assert.equal(sent, 0, 'nothing is sent after the cancel');
  assert.deepEqual(outcome.notTried, ['a']);
});

/** A port that answers one tool with one outcome and records what it was sent. */
function stub(outcome: CredsOutcome): { readonly port: CredsPort; readonly sent: { readonly tool: string; readonly args: CredsArgs }[] } {
  const sent: { readonly tool: string; readonly args: CredsArgs }[] = [];

  return { sent, port: { call: (tool, args) => { sent.push({ tool, args }); return { result: Promise.resolve(outcome) }; } } };
}

test('end: the call names the entry and the session; each outcome is read; an answer of another session is unreadable; an older creds-mcp (no such tool) and an older window are "update creds"', async () => {
  for (const outcome of ['ended', 'not_there', 'declined', 'unreachable', 'failed'] as const) {
    const one = stub({ kind: 'ok', body: { session: 'work', outcome, exitCode: outcome === 'ended' ? 0 : null, ...(outcome === 'ended' ? {} : { reason: 'why' }) } });
    const result = await endSession(one.port, { hostEntryId: 'h-1', session: 'work' });
    assert.equal(result.outcome, outcome);
    assert.deepEqual(one.sent, [{ tool: 'creds_end_session', args: { entry: 'h-1', session: 'work' } }]);
  }
  assert.equal(readEndAnswer({ session: 'other', outcome: 'ended', exitCode: 0 }, 'work').outcome, undefined, 'never "ended" for another session');
  assert.equal(readEndAnswer({ session: 'work', outcome: 'gone', exitCode: 0 }, 'work').outcome, undefined);
  const refused = stub({ kind: 'ok', body: {} });
  assert.equal((await endSession(refused.port, { hostEntryId: 'h-1', session: '-x' })).outcome, undefined);
  assert.deepEqual(refused.sent, [], 'a name that fails its class sends nothing');

  const oldWindow = await endSession(stub({ kind: 'refused', error: 'Unknown action.', hint: 'If the entry is already open for use, that window\'s CredsForDevs may be older than creds_end_session: ask the person to update the extension.' }).port, { hostEntryId: 'h-1', session: 'work' });
  assert.equal(oldWindow.update, true);

  const client = new CredsMcpClient({ facts: { ...SPIKE_FACTS, road: { target: process.execPath, args: [FAKE] } } });
  try {
    const old = await endSession(client, { hostEntryId: 'h-1', session: 'work' });
    assert.equal(old.update, true, 'a creds-mcp whose tools/list has no creds_end_session: refused before it is sent');
    assert.equal(old.outcome, undefined);
  } finally {
    await client.stop();
  }
});

test('remove: the record goes only when the tmux session ended or was not there; declined, unreachable, failed and an older creds keep it', async () => {
  for (const [outcome, removes] of [['ended', true], ['not_there', true], ['declined', false], ['unreachable', false], ['failed', false], [undefined, false]] as const) {
    let removed = 0;
    const result = await endThenRemove(() => Promise.resolve({ sentence: 'end.', changed: false, ...(outcome === undefined ? { update: true } : { outcome }) }), () => { removed += 1; return Promise.resolve({ sentence: 'removed.', changed: true }); });
    assert.equal(removed, removes ? 1 : 0, String(outcome));
    assert.equal(result.kept === true, !removes, String(outcome));
  }
});

test('the made id: a named create starts Claude with it (resume if saved, else start with it) and the coai name, and the record keeps it; a Resume after /exit sends the same id; an older creds gets the start of E2', async () => {
  const input = { hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1', madeId: UUID };
  assert.deepEqual(createCallArgs(input)?.start, { program: 'claude', sessionId: UUID, resumeIfSaved: true, name: 'work' });
  assert.equal(recordOfInput(input)?.claudeSessionId, UUID);
  assert.deepEqual(createCallArgs({ ...input, resumeId: OTHER })?.start, { program: 'claude', sessionId: OTHER, resumeIfSaved: true, name: 'work' }, 'a typed id is the one');
  const old = { hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1' };
  assert.deepEqual(createCallArgs(old)?.start, { program: 'claude' }, 'no made id: the start of E2');
  assert.equal(recordOfInput(old)?.claudeSessionId, undefined);

  const opened = (args: CredsArgs): CredsOutcome => ({ kind: 'ok', body: { opened: true, session: args.session, sessionMode: args.sessionMode, reused: false, terminal: 'AI1 [work]', window: { pid: 1, remote: '' }, start: args.start } });
  const sent: CredsArgs[] = [];
  const port: CredsPort = { call: (_tool, args) => { sent.push(args); return { result: Promise.resolve(opened(args)) }; } };
  const target: SessionTarget = { hostEntryId: 'h-1', session: 'work', saved: { kind: 'claude' }, recordId: UUID, recordKept: true, named: true };
  const resumed = await resumeSession(port, { target, readId: () => Promise.resolve(undefined), newId: () => OTHER });
  assert.deepEqual(sent[0].start, { program: 'claude', name: 'work', sessionId: UUID, resumeIfSaved: true }, 'the record id, never a new one');
  assert.equal(resumed.learnedId, undefined);
  const first = await resumeSession(port, { target: { ...target, recordId: undefined }, readId: () => Promise.resolve(undefined), newId: () => OTHER });
  assert.deepEqual(sent[1].start, { program: 'claude', name: 'work', sessionId: OTHER, resumeIfSaved: true });
  assert.equal(first.learnedId, OTHER, 'a record with no id learns the made one');
  await resumeSession(port, { target: { ...target, named: false }, readId: () => Promise.resolve(undefined), newId: () => OTHER });
  assert.deepEqual(sent[2].start, { program: 'claude', resume: UUID }, 'an older creds: the start of E2');
  const shown: CredsPort = { call: (_tool, args) => ({ result: Promise.resolve({ kind: 'ok', body: { ...(opened(args) as { body: object }).body, reused: true } } as CredsOutcome) }) };
  const reused = await resumeSession(shown, { target: { ...target, recordId: undefined }, readId: () => Promise.resolve(undefined), newId: () => OTHER });
  assert.equal(reused.learnedId, undefined, 'a terminal that was already open did not use the made id: it is not kept');
});

test('the client: a start with the new fields is refused BEFORE it is sent when tools/list does not declare them (creds-mcp 0.13.0); with 0.14.0 they are declared and the named create opens', async () => {
  const older = new CredsMcpClient({ facts: { ...SPIKE_FACTS, road: { target: process.execPath, args: [FAKE] } } });
  try {
    assert.equal((await older.startFields()).size, 0);
    const outcome = await older.call('creds_open_terminal', { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', sessionId: UUID } }).result;
    assert.deepEqual(outcome.kind === 'failed' ? outcome.why : outcome.kind, 'too-old-argument');
  } finally {
    await older.stop();
  }
  const newer = new CredsMcpClient({ facts: { ...SPIKE_FACTS, road: { target: process.execPath, args: [FAKE, '--named-start=true'] } } });
  try {
    const fields = await newer.startFields();
    assert.ok(NAMED_START_FIELDS.every((field) => fields.has(field)));
    const created = await createSession(newer, { hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1', madeId: UUID });
    assert.equal(created.opened, true, created.sentence);
    assert.equal(created.pending?.record.claudeSessionId, UUID);
  } finally {
    await newer.stop();
  }
});

test('the note of a creds-mcp without the named start: it names the version the child gave, never a text that is not a version, and says what to install and to reload', () => {
  const old = serverVersionOf({ serverInfo: { name: 'creds-mcp', version: '0.13.0' } });
  assert.equal(old, '0.13.0');
  const sentence = updateCredsNamedSentence(old, true);
  assert.match(sentence, /no Claude session id/u);
  assert.match(sentence, /runs is 0\.13\.0, which is too old for the named start\. Install creds-mcp 0\.14\.0 or newer/u);
  const now = sentence.indexOf('Type one message');
  assert.ok(now >= 0 && now < sentence.indexOf('Install'), 'what to do now is said, and before the update and the reload');
  assert.match(sentence, /Then reload this window\.$/u);
  for (const bad of ['0.13.0\nrm -rf ~', '<b>9.9.9</b>', '0', 13, undefined]) {
    assert.equal(serverVersionOf({ serverInfo: { version: bad } }), undefined, String(bad));
  }
  assert.doesNotMatch(updateCredsNamedSentence(undefined, false), /no Claude session id|Type one message|runs is/u, 'no version and an id: neither is claimed');
  assert.match(updateCredsNamedSentence('0.14.0', true), /says it is 0\.14\.0, but it does not have the named start\. Check that the creds-mcp you updated/u, 'a new enough version is not told to install itself');
});

test('greet: a named create asks creds for the first message only when its creds-mcp declares greet; an echo without it opens and tells the person to type; any other echo is not understood', async () => {
  const input = { hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1', madeId: UUID, greet: true as const };
  assert.deepEqual(createCallArgs(input)?.start, { program: 'claude', sessionId: UUID, resumeIfSaved: true, name: 'work', greet: true });
  assert.deepEqual(createCallArgs({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'AI1', greet: true })?.start, { program: 'claude' }, 'no named start: no greet');

  const echoing = (edit: (start: Record<string, unknown>) => Record<string, unknown>): CredsPort => ({
    call: (_tool, args) => ({ result: Promise.resolve({ kind: 'ok', body: { opened: true, session: args.session, sessionMode: args.sessionMode, reused: false, terminal: 'AI1 [work]', window: { pid: 1, remote: '' }, start: edit(args.start as Record<string, unknown>) } } as CredsOutcome) }),
  });
  const greeted = await createSession(echoing((start) => start), input);
  assert.equal(greeted.opened, true, greeted.sentence);
  assert.ok(!greeted.sentence.includes(GREET_SKIPPED_SENTENCE));
  const skipped = await createSession(echoing(({ greet: _dropped, ...rest }) => rest), input);
  assert.equal(skipped.opened, true, skipped.sentence);
  assert.ok(skipped.sentence.endsWith(GREET_SKIPPED_SENTENCE), skipped.sentence);
  const other = await createSession(echoing(({ greet: _dropped, ...rest }) => ({ ...rest, name: 'else' })), input);
  assert.notEqual(other.opened, true, 'an echo that differs in another field is not an opened session');
  const sent: CredsArgs[] = [];
  const recording: CredsPort = { call: (tool, args) => { sent.push(args); return echoing((start) => start).call(tool, args); } };
  await resumeSession(recording, { target: { hostEntryId: 'h-1', session: 'work', saved: { kind: 'claude' }, recordId: UUID, recordKept: true, named: true }, readId: () => Promise.resolve(undefined), newId: () => OTHER });
  assert.equal('greet' in (sent[0].start as object), false, 'a Resume never asks for the first message');

  const without = new CredsMcpClient({ facts: { ...SPIKE_FACTS, road: { target: process.execPath, args: [FAKE, '--named-start=true'] } } });
  try {
    assert.equal((await without.startFields()).has('greet'), false);
    const outcome = await without.call('creds_open_terminal', { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', sessionId: UUID, greet: true } }).result;
    assert.deepEqual(outcome.kind === 'failed' ? outcome.why : outcome.kind, 'too-old-argument', 'a creds-mcp that does not declare greet is never sent it');
  } finally {
    await without.stop();
  }
});
