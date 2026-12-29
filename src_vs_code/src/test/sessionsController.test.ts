import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { CredsCall } from '../credsMcpClient';
import type { CredsOutcome } from '../credsMcpWire';
import type { SavedRecord } from '../sessionRecords';
import { SessionsController } from '../sessionsController';
import type { ViewItem } from '../sessionsView';

/**
 * What the controller of the saved-sessions view hands to the commands and to the reconnect (epoch 4 E2, story s3): the KEY of a session (the id of its row), whether it is still
 * saved, and its attach target — the host entry and the tmux session name that `creds_open_terminal` takes. The client is a stub; nothing is started.
 */

const HOSTS = [{ id: 'h1', name: 'vm1', kind: 'ssh', folder: 'f0', user: 'dev' }];
const SAVED = { id: 't1', name: 'work', kind: 'terminal', folder: 'f1', command: 'tmux new-session -A -s work claude', dependsOn: ['vm1'], user: 'dev' };
const FOLDERS = [{ id: 'f1', name: 'coai sessions' }];

function controller(entries: readonly unknown[]): SessionsController {
  const answer = (tool: string): CredsOutcome => ({ kind: 'ok', body: tool === 'creds_list' ? entries : FOLDERS });
  const call = (tool: string): CredsCall => ({ id: 1, tool, consent: false, result: Promise.resolve(answer(tool)), cancel: () => undefined });

  return new SessionsController({ call, waiting: () => [] }, { terminalNames: () => [] }, () => undefined);
}

test('a saved session has a key, an attach target (its host entry and its tmux name), and is saved until the list no longer has it', async () => {
  const one = controller([...HOSTS, SAVED]);
  await one.items();
  assert.equal(one.isSaved('session:t1'), true);
  assert.equal(one.isSaved('session:other'), false);
  assert.deepEqual(one.targetOf('session:t1'), { hostEntryId: 'h1', session: 'work', saved: { kind: 'claude' }, recordKept: false }, 'the saved command is read into what a new session starts');
  assert.equal(one.targetOf('session:other'), undefined);
});

test('two ssh entries with the host\'s name: the tree does not guess one, so the session is no leaf, is not saved for the reconnect, and has no attach target', async () => {
  const twins = controller([...HOSTS, { ...HOSTS[0], id: 'h2' }, SAVED]);
  await twins.items();
  assert.equal(twins.isSaved('session:t1'), false);
  assert.equal(twins.targetOf('session:t1'), undefined, 'two ssh entries are named vm1');
});

// ── The saved record in coai's own storage (owner decision 2026-12-12, option b) ────────────────────────────────────────────────────────────────────────────────

const RECORD: SavedRecord = { hostEntryId: 'h1', sessionName: 'mine', hostName: 'vm1', user: 'dev' };

function withRecords(answer: (tool: string) => CredsOutcome, records: readonly SavedRecord[]): { readonly one: SessionsController; readonly lists: () => number } {
  let lists = 0;
  const call = (tool: string): CredsCall => ({ id: 1, tool, consent: false, result: Promise.resolve(answer(tool)), cancel: () => undefined });

  return { one: new SessionsController({ call, waiting: () => [] }, { terminalNames: () => [] }, () => undefined, () => undefined, { list: () => { lists += 1; return records; } }), lists: () => lists };
}

const flat = (rows: readonly { readonly id: string; readonly children: readonly unknown[] }[]): string[] => rows.flatMap((row) => [row.id, ...flat(row.children as never)]);

test('a record is a row of the view, and its key, its attach target and "still saved" come from the record: the host entry id is the recorded one, not looked up by name', async () => {
  const { one } = withRecords((tool) => ({ kind: 'ok', body: tool === 'creds_list' ? HOSTS : FOLDERS }), [RECORD]);

  const rows = await one.items();

  assert.ok(flat(rows).includes('record:h1/mine'), 'the record has a row');
  assert.equal(one.isSaved('record:h1/mine'), true);
  assert.deepEqual(one.targetOf('record:h1/mine'), { hostEntryId: 'h1', session: 'mine', saved: { kind: 'claude' }, recordKept: true });
});

test('creds locked, refused or unreachable is not a reason to forget a record: the view shows the problem AND the record, and the record can still be asked for its target', async () => {
  const { one } = withRecords((tool) => (tool === 'creds_list' ? { kind: 'refused', error: 'No CredsForDevs window answered.', hint: 'Unlock the vault.' } : { kind: 'ok', body: FOLDERS }), [RECORD]);

  const rows = await one.items();

  assert.ok(flat(rows).includes('problem:load'), 'the problem is said');
  assert.ok(flat(rows).includes('record:h1/mine'), 'the record is still there');
  assert.equal(one.isSaved('record:h1/mine'), true, 'the reconnect does not see a locked creds as a removed session');
});

test('a partial list of creds, or a machine that lacks the host entry of a synced record (re-review 8): the row stays under the host name it was saved with, is marked "host not found on this machine", and has NO target: creds is never called with a stale id', async () => {
  const { one } = withRecords((tool) => ({ kind: 'ok', body: tool === 'creds_list' ? [SAVED] : FOLDERS }), [RECORD]);

  const rows = await one.items();

  assert.ok(flat(rows).includes('record:h1/mine'), 'the record is still a row (Remove works on it)');
  assert.equal(one.isSaved('record:h1/mine'), true);
  assert.equal(one.sessionOfRow('record:h1/mine')?.hostMissing, true);
  assert.equal(one.targetOf('record:h1/mine'), undefined, 'no host entry id of this machine: nothing to call with');
  const description = (rows: readonly { readonly id: string; readonly description: string; readonly children: readonly unknown[] }[]): string[] => rows.flatMap((row) => [row.id === 'record:h1/mine' ? row.description : '', ...description(row.children as never)]);
  assert.ok(description(rows).includes('host not found on this machine'));
});

test('a record and an entry of creds for the same host and session are ONE row, and it is the entry of creds', async () => {
  const { one } = withRecords((tool) => ({ kind: 'ok', body: tool === 'creds_list' ? [...HOSTS, SAVED] : FOLDERS }), [{ ...RECORD, sessionName: 'work' }]);

  const ids = flat(await one.items());

  assert.equal(ids.filter((id) => id.endsWith('/work') || id === 'session:t1').length, 1);
  assert.ok(ids.includes('session:t1'));
});

test('a record added or removed redraws the view from what creds answered and asks creds nothing more', async () => {
  const held: SavedRecord[] = [];
  const asked: string[] = [];
  const call = (tool: string): CredsCall => { asked.push(tool); return { id: 1, tool, consent: false, result: Promise.resolve<CredsOutcome>({ kind: 'ok', body: tool === 'creds_list' ? HOSTS : FOLDERS }), cancel: () => undefined }; };
  let drawn = 0;
  const one = new SessionsController({ call, waiting: () => [] }, { terminalNames: () => [] }, () => { drawn += 1; }, () => undefined, { list: () => held });
  await one.items();
  held.push(RECORD);

  one.recordsChanged();

  assert.equal(drawn, 1, 'the view is asked to draw again');
  assert.ok(flat(await one.items()).includes('record:h1/mine'));
  held.length = 0;
  assert.ok(!flat(await one.items()).includes('record:h1/mine'), 'a removed record is gone from the next drawing');
  assert.deepEqual(asked.sort(), ['creds_folders', 'creds_list'], 'creds was asked once for each');
  assert.equal(one.isSaved('record:h1/mine'), false);
});

test('a read that was overtaken by a refresh does not overwrite the newer one: its late failure is not shown, and the rows are the newer ones', async () => {
  const lists: ((outcome: CredsOutcome) => void)[] = [];
  const call = (tool: string): CredsCall => ({
    id: 1, tool, consent: false, cancel: () => undefined,
    result: tool === 'creds_list' ? new Promise<CredsOutcome>((resolve) => { lists.push(resolve); }) : Promise.resolve<CredsOutcome>({ kind: 'ok', body: FOLDERS }),
  });
  const one = new SessionsController({ call, waiting: () => [] }, { terminalNames: () => [] }, () => undefined, () => undefined, { list: () => [RECORD] });

  const older = one.items();
  one.refresh();
  const newer = one.items();
  lists[1]?.({ kind: 'ok', body: HOSTS });
  const newerRows = flat(await newer);
  lists[0]?.({ kind: 'refused', error: 'No CredsForDevs window answered.', hint: 'Unlock the vault.' });
  const olderRows = flat(await older);

  assert.equal(one.readFailure(), undefined, 'the older read\'s failure is not the state of the view');
  assert.ok(!olderRows.includes('problem:load'), 'the older call answers the newer rows, not its own failure');
  assert.deepEqual(olderRows, newerRows);
  assert.equal(one.isSaved('record:h1/mine'), true);
});

test('a removed record is gone for the reconnect also when the last read of creds failed after a good one: the retained tree is built again against the records now', async () => {
  const held: SavedRecord[] = [RECORD];
  let creds: CredsOutcome = { kind: 'ok', body: HOSTS };
  const call = (tool: string): CredsCall => ({ id: 1, tool, consent: false, cancel: () => undefined, result: Promise.resolve<CredsOutcome>(tool === 'creds_list' ? creds : { kind: 'ok', body: FOLDERS }) });
  const one = new SessionsController({ call, waiting: () => [] }, { terminalNames: () => [] }, () => undefined, () => undefined, { list: () => held });
  await one.items();
  assert.equal(one.isSaved('record:h1/mine'), true);
  creds = { kind: 'refused', error: 'No CredsForDevs window answered.', hint: 'Unlock the vault.' };
  one.refresh();
  assert.ok(flat(await one.items()).includes('problem:load'), 'the read failed after a good one');

  held.length = 0;
  one.recordsChanged();
  assert.equal(one.isSaved('record:h1/mine'), false, 'a removed session is not saved: an exit 255 does not reconnect it');
  assert.equal(one.targetOf('record:h1/mine'), undefined);
  assert.ok(!flat(await one.items()).includes('record:h1/mine'), 'the row is gone');
  assert.equal(one.hostChoices().length, 1, 'the cached creds entries are kept: a new session can still be bound to a host');
});

// ── SESSIONS-5: the create picker keeps the user of the host entry ───────────────────────────────────────────────────────────────────────────────────────────────

test('SESSIONS-5: a host choice carries the host entry\'s user when it is a nonempty text, and has no user field when it is missing, empty or not a text', async () => {
  const one = controller([
    { id: 'h1', name: 'with-user', kind: 'ssh', user: 'dev' },
    { id: 'h2', name: 'no-user', kind: 'ssh' },
    { id: 'h3', name: 'empty-user', kind: 'ssh', user: '' },
    { id: 'h4', name: 'number-user', kind: 'ssh', user: 7 },
  ]);
  await one.items();

  const choices = one.hostChoices();

  assert.deepEqual(choices, [{ id: 'h1', name: 'with-user', folder: '', user: 'dev' }, { id: 'h2', name: 'no-user', folder: '' }, { id: 'h3', name: 'empty-user', folder: '' }, { id: 'h4', name: 'number-user', folder: '' }]);
  assert.equal('user' in choices[1], false, 'an absent user is absent, not undefined');
});

test('SESSIONS-7: the host entry of a row is what keeps a session the same session when only its row key changes: a creds row and a record row of one session name the same host entry; an unknown row names none', async () => {
  const { one } = withRecords((tool) => ({ kind: 'ok', body: tool === 'creds_list' ? [...HOSTS, SAVED] : FOLDERS }), []);
  await one.items();

  assert.equal(one.hostOfRow('session:t1')?.hostEntryId, 'h1');
  assert.equal(one.hostOfRow('session:other'), undefined);

  const withRecord = withRecords((tool) => ({ kind: 'ok', body: tool === 'creds_list' ? HOSTS : FOLDERS }), [RECORD]);
  await withRecord.one.items();

  assert.equal(withRecord.one.hostOfRow('record:h1/mine')?.hostEntryId, 'h1');
  assert.equal(withRecord.one.rowKeyOf('h1', 'mine'), 'record:h1/mine');
});

/** A controller over a mutable list of records, a list of creds that a test can change, and a count of the times the trees were built. */
function mutable(initial: readonly SavedRecord[]) {
  const held = [...initial];
  const state = { entries: [...HOSTS] as unknown, trees: 0 };
  const call = (tool: string): CredsCall => ({ id: 1, tool, consent: false, result: Promise.resolve<CredsOutcome>({ kind: 'ok', body: tool === 'creds_list' ? state.entries : FOLDERS }), cancel: () => undefined });
  const one = new SessionsController({ call, waiting: () => [] }, { terminalNames: () => [] }, () => undefined, () => { state.trees += 1; }, { list: () => held });

  return { one, held, state };
}

test('FLOW-6: a removed record stops being a saved session at once, and the reconnect is told, without waiting for the view to read the rows again', async () => {
  const { one, held, state } = mutable([RECORD]);
  await one.items();
  assert.equal(one.isSaved('record:h1/mine'), true);
  const trees = state.trees;
  held.length = 0;

  one.recordsChanged();

  assert.equal(one.isSaved('record:h1/mine'), false, 'the last tree is the one without the record');
  assert.equal(one.targetOf('record:h1/mine'), undefined, 'a retry that asks for the target finds none');
  assert.equal(state.trees, trees + 1, 'the reconnect was told that the sessions changed');
});

test('FLOW-6: the same when the last read of creds failed: the records alone are built again', async () => {
  const held: SavedRecord[] = [RECORD];
  const call = (tool: string): CredsCall => ({ id: 1, tool, consent: false, result: Promise.resolve<CredsOutcome>(tool === 'creds_list' ? { kind: 'refused', error: 'Locked.', hint: 'Unlock.' } : { kind: 'ok', body: FOLDERS }), cancel: () => undefined });
  const one = new SessionsController({ call, waiting: () => [] }, { terminalNames: () => [] }, () => undefined, () => undefined, { list: () => held });
  await one.items();
  assert.equal(one.isSaved('record:h1/mine'), true);
  held.length = 0;

  one.recordsChanged();

  assert.equal(one.isSaved('record:h1/mine'), false);
  held.push({ ...RECORD, sessionName: 'later' });
  one.recordsChanged();
  assert.equal(one.isSaved('record:h1/later'), true, 'a record that was added when the list is unread is a row too');
});

test('FLOW-2/3: followRow resolves the row of a session when it is used: the key moves with the sources, the session stays, and a removed session has no row', async () => {
  const { one, held, state } = mutable([{ ...RECORD, sessionName: 'work' }]);
  state.entries = [...HOSTS, SAVED];
  await one.items();
  const follow = one.followRow('session:t1');
  assert.equal(follow(), 'session:t1');

  state.entries = HOSTS;
  one.refresh();
  await one.items();
  assert.equal(follow(), 'record:h1/work', 'the creds entry went and the record stayed: the same session, another row');

  held.length = 0;
  one.recordsChanged();
  assert.equal(follow(), undefined, 'the session was removed');
  assert.equal(one.followRow('session:other')(), undefined, 'a key that is no row has none');
});

test('FLOW-8: a list that is neither an array nor an object with entries is no read: the last good list is kept, and the new-session command is told that the list could not be read', async () => {
  const { one, state } = mutable([]);
  await one.items();
  assert.equal(one.hostChoices().length, 1);
  assert.equal(one.readFailure(), undefined);

  state.entries = { unexpected: [] };
  one.refresh();
  await one.items();

  assert.match(one.readFailure() ?? '', /shape that coai cannot read/u, 'said as a failed read');
  assert.equal(one.hostChoices().length, 1, 'the host entries of the last good read are still what a new session can be bound to');

  state.entries = [];
  one.refresh();
  await one.items();
  assert.equal(one.readFailure(), undefined, 'a real empty array is a list that holds nothing');
  assert.equal(one.hostChoices().length, 0);

  state.entries = { entries: [...HOSTS] };
  one.refresh();
  await one.items();
  assert.equal(one.hostChoices().length, 1, 'an object with entries is read');
});

test('FLOW-7: after a read that failed, the terminal of another host entry with the same title is not shown as the open terminal of a record: the last good list still names that entry', async () => {
  const state: { list: CredsOutcome } = { list: { kind: 'ok', body: [{ ...HOSTS[0], folder: 'ops' }, { ...HOSTS[0], id: 'h2', folder: 'lab' }] } };
  const call = (tool: string): CredsCall => ({ id: 1, tool, consent: false, result: Promise.resolve<CredsOutcome>(tool === 'creds_list' ? state.list : { kind: 'ok', body: FOLDERS }), cancel: () => undefined });
  const title = { name: 'Creds SSH: lab / vm1 [mine]' };
  const one = new SessionsController({ call, waiting: () => [] }, { terminalNames: () => [title.name] }, () => undefined, () => undefined, { list: () => [RECORD] });
  const stateOfRow = async (): Promise<string | undefined> => {
    const find = (rows: readonly ViewItem[]): ViewItem | undefined => rows.flatMap((row) => [row, find(row.children) ?? []].flat()).find((row) => row.id === 'record:h1/mine');

    return find(await one.items())?.description;
  };
  assert.equal(await stateOfRow(), 'state not known', 'control: the list was read, and the folder in the title is the one of the other entry');

  state.list = { kind: 'refused', error: 'Locked.', hint: 'Unlock.' };
  one.refresh();
  assert.equal(await stateOfRow(), 'state not known', 'the list is unread, and the terminal is still the other entry\'s');
});

test('shows() says whether a row is still the session that was tracked: an entry that was edited keeps its key and is another session', async () => {
  const { one, state } = mutable([]);
  state.entries = [...HOSTS, SAVED];
  await one.items();
  assert.equal(one.shows('session:t1', 'work', 'h1'), true);
  assert.equal(one.shows('session:t1', 'work', undefined), true, 'a session with no host entry id stands for its row and name');
  assert.equal(one.shows('session:t1', 'work', 'h2'), false, 'another host entry');

  state.entries = [...HOSTS, { ...SAVED, command: 'tmux new-session -A -s other claude' }];
  one.refresh();
  await one.items();
  assert.equal(one.isSaved('session:t1'), true);
  assert.equal(one.shows('session:t1', 'work', 'h1'), false);
  assert.equal(one.shows('session:gone', 'work', 'h1'), false);
});
