import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Clock } from '../credsMcpSession';
import type { TitleHost } from '../credsSessionContract';
import { armAfterRefresh, CONFIRM_MS, droppedMessage, notWrittenMessage, ProvisionalRecords, savedButMessage, type Confirmed } from '../sessionRecordConfirm';
import { removeSession } from '../sessionCommands';
import { SavedRecords, type RecordMemento, type SavedRecord } from '../sessionRecords';
import type { SessionLeaf } from '../sessionsTree';
import { EXIT_REASON_USER, type TerminalLike, type TerminalWindow } from '../sessionsReconnector';

/**
 * Re-review finding 4 (2026-12-12): "opened" says that the editor made a terminal, not that ssh connected or that Claude started. A new session's record is PROVISIONAL: it is written when its terminal
 * has stayed up CONFIRM_MS, or ended without a failing number; it is dropped, with the reason, when the terminal ends with a failing number sooner. The clock and the window are fakes.
 */

class FakeClock implements Clock {
  private now = 0;
  private nextHandle = 1;
  private readonly timers = new Map<number, { at: number; action: () => void }>();

  public setTimeout = (action: () => void, ms: number): unknown => {
    const handle = this.nextHandle;
    this.nextHandle += 1;
    this.timers.set(handle, { at: this.now + ms, action });

    return handle;
  };

  public clearTimeout = (handle: unknown): void => { this.timers.delete(handle as number); };

  public get pending(): number { return this.timers.size; }

  public advance(ms: number): void {
    const target = this.now + ms;
    for (;;) {
      const due = [...this.timers.entries()].filter(([, timer]) => timer.at <= target).sort((a, b) => a[1].at - b[1].at)[0];
      if (due === undefined) { break; }
      this.timers.delete(due[0]);
      this.now = due[1].at;
      due[1].action();
    }
    this.now = target;
  }
}

const flush = async (): Promise<void> => { for (let turn = 0; turn < 6; turn += 1) { await Promise.resolve(); } };

const RECORD: SavedRecord = { hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', user: 'deploy' };
const TERMINAL = 'prod [work]';
const TITLE = 'Creds SSH: ssh connections / prod [work]';

function rig(add?: (record: SavedRecord) => Promise<boolean>, confirmed?: (info: Confirmed) => void | Promise<void>, hosts: readonly TitleHost[] = []) {
  const clock = new FakeClock();
  const closes = new Set<(terminal: TerminalLike) => void>();
  const window: TerminalWindow = { onDidCloseTerminal: (listener) => { closes.add(listener); return { dispose: () => closes.delete(listener) }; } };
  const added: SavedRecord[] = [];
  const said: string[] = [];
  let redraws = 0;
  const alive: boolean[] = [];
  const order: string[] = [];
  const delivered: TerminalLike[] = [];
  const records = new ProvisionalRecords({
    window, clock, add: add ?? ((record) => { added.push(record); return Promise.resolve(true); }), say: (message) => { said.push(message); },
    confirmed: (info) => { redraws += 1; alive.push(info.alive); order.push('confirmed'); return confirmed?.(info); },
    hosts: () => hosts,
    closedWhileConfirming: (terminal) => { delivered.push(terminal); order.push('closed'); },
  });
  const close = (name: string, exitStatus?: TerminalLike['exitStatus']): void => { closes.forEach((listener) => { listener({ name, exitStatus }); }); };

  return { clock, records, added, said, close, alive, order, delivered, redraws: () => redraws, listeners: () => closes.size };
}

test('a terminal that stays up for the confirm time confirms the record: it is written ONCE, the view is drawn again, nothing is said', async () => {
  const r = rig();
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

  r.clock.advance(CONFIRM_MS - 1);
  await flush();
  assert.deepEqual(r.added, [], 'not yet');
  r.clock.advance(1);
  await flush();

  assert.deepEqual(r.added, [RECORD]);
  assert.equal(r.redraws(), 1);
  assert.deepEqual(r.said, []);
  r.close(TITLE, { code: 255, reason: 2 });
  await flush();
  assert.equal(r.added.length, 1, 'a close after the confirmation changes nothing here');
});

test('a terminal that creds only showed (reused) confirms at once', async () => {
  const r = rig();

  r.records.start({ record: RECORD, reused: true, started: true }, TERMINAL);
  await flush();

  assert.deepEqual(r.added, [RECORD]);
  assert.equal(r.clock.pending, 0);
});

test('a terminal that ends with a failing number before the confirm time drops the record and says why: 255 ssh could not connect, 127 claude was not found, any other number with its code', async () => {
  for (const [code, words] of [[255, /ssh/u], [-1, /ssh/u], [127, /Claude Code/u], [1, /exit code 1\b/u], [2, /exit code 2\b/u]] as const) {
    const r = rig();
    r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

    r.close(TITLE, { code, reason: 2 });
    r.clock.advance(CONFIRM_MS * 4);
    await flush();

    assert.deepEqual(r.added, [], `code ${code}`);
    assert.equal(r.said.length, 1, `code ${code}`);
    assert.match(r.said[0], words, `code ${code}`);
    assert.match(r.said[0], /work/u);
    assert.match(r.said[0], /not saved/u);
    assert.equal(r.clock.pending, 0, 'the timer is gone');
  }
  assert.match(droppedMessage('work', 255, true), new RegExp(String(255), 'u'));
});

test('a terminal that ends cleanly (code 0), or by the person with no number, before the confirm time confirms the record: the tmux session exists', async () => {
  for (const status of [{ code: 0, reason: 2 }, { code: undefined, reason: EXIT_REASON_USER }, undefined]) {
    const r = rig();
    r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

    r.close(TITLE, status);
    await flush();

    assert.deepEqual(r.added, [RECORD], JSON.stringify(status));
    assert.deepEqual(r.said, []);
  }
});

test('the close of another session\'s terminal is not this one\'s; a window that ends before the confirmation writes nothing and leaves no timer or listener', async () => {
  const r = rig();
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

  r.close('Creds SSH: other [work]', { code: 255, reason: 2 });
  await flush();
  assert.deepEqual(r.said, []);
  r.records.dispose();
  r.clock.advance(CONFIRM_MS * 2);
  await flush();

  assert.deepEqual(r.added, []);
  assert.equal(r.clock.pending, 0);
  assert.equal(r.listeners(), 0);
});

test('a second create of the same session while the first is provisional keeps one record in the end', async () => {
  const r = rig();
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

  r.clock.advance(CONFIRM_MS);
  await flush();

  assert.deepEqual(r.added, [RECORD]);
});

test('a record that cannot be written (a rejected write, or a store that refuses it) is said as not saved, once, and is never confirmed: no unhandled rejection, no reconnect', async () => {
  for (const failure of [() => Promise.reject(new Error('the store refused the write')), () => Promise.resolve(false)]) {
    for (const reused of [true, false]) {
      const r = rig(failure);
      r.records.start({ record: RECORD, reused, started: true }, TERMINAL);
      r.clock.advance(CONFIRM_MS);
      await flush();

      assert.deepEqual(r.said, [notWrittenMessage('work', true)], `reused ${reused}: the person is told that the session was not saved`);
      assert.equal(r.redraws(), 0, 'an unsaved record is not confirmed, so the reconnect is never armed for it');
    }
  }
});

test('the not-saved message follows the real state of the terminal: it says the terminal stays open only while it is open, and says it has closed after a close before or during the write', async () => {
  assert.match(notWrittenMessage('work', true), /terminal stays open/u);
  assert.doesNotMatch(notWrittenMessage('work', false), /stays open/u);
  assert.match(notWrittenMessage('work', false), /terminal has closed/u);

  const early = rig(() => Promise.resolve(false));
  early.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);
  early.close(TITLE, { code: 0, reason: 2 });
  await flush();
  assert.deepEqual(early.said, [notWrittenMessage('work', false)], 'a clean close before the confirm time, then a write that fails');

  let finish: (written: boolean) => void = () => undefined;
  const during = rig(() => new Promise<boolean>((resolve) => { finish = resolve; }));
  during.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);
  during.clock.advance(CONFIRM_MS);
  await flush();
  during.close(TITLE, { code: 255, reason: 2 });
  finish(false);
  await flush();
  assert.deepEqual(during.said, [notWrittenMessage('work', false)], 'a close during the write, then a write that fails');
});

test('a close that arrives while the record is being written is kept and delivered after the confirmation, so the reconnect that is armed then sees it', async () => {
  let finish: (written: boolean) => void = () => undefined;
  const r = rig(() => new Promise<boolean>((resolve) => { finish = resolve; }));
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);
  r.clock.advance(CONFIRM_MS);
  await flush();

  r.close(TITLE, { code: 255, reason: 2 });
  await flush();
  assert.equal(r.delivered.length, 0, 'not before the record is written and the reconnect armed');
  finish(true);
  await flush();

  assert.deepEqual(r.order, ['confirmed', 'closed']);
  assert.deepEqual(r.alive, [true], 'the terminal was up when the record was confirmed');
  assert.equal(r.delivered[0]?.exitStatus?.code, 255);
  assert.equal(r.said.length, 0, 'the close is not a failure to start: the session lived through the confirm time');
});

test('a record that WAS written is never said to be missing: when the step after the write rejects (the view refresh, the arming), the person gets another sentence, and a close that came meanwhile is still delivered', async () => {
  let finish: () => void = () => undefined;
  const r = rig(undefined, () => new Promise<void>((_resolve, reject) => { finish = () => { reject(new Error('the view could not be read')); }; }));
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);
  r.clock.advance(CONFIRM_MS);
  await flush();
  r.close(TITLE, { code: 255, reason: 2 });
  finish();
  await flush();

  assert.deepEqual(r.added, [RECORD], 'the record was written');
  assert.deepEqual(r.said, [savedButMessage('work')], 'one sentence, and it is not the one of a missing record');
  assert.doesNotMatch(r.said[0], /not saved|create the session again/u);
  assert.equal(r.delivered.length, 1, 'the close that came during the write is handed to the reconnect all the same');
});

test('the reconnect is armed when only the view refresh failed, and when it worked', async () => {
  const info: Confirmed = { record: RECORD, terminal: TERMINAL, alive: true, started: true };
  const armed: string[] = [];
  const arm = (key: string, session: string): void => { armed.push(`${key}/${session}`); };

  await armAfterRefresh(info, Promise.resolve([]), () => 'row-1', arm);
  assert.deepEqual(armed, ['row-1/work']);
  await assert.rejects(armAfterRefresh(info, Promise.reject(new Error('the view failed')), () => 'row-2', arm), /the view failed/, 'the failure is passed on, so that the person is told');
  assert.deepEqual(armed, ['row-1/work', 'row-2/work'], 'and the reconnect is armed all the same');

  const closed: string[] = [];
  await armAfterRefresh({ ...info, alive: false }, Promise.resolve([]), () => 'row-1', (key) => { closed.push(key); });
  assert.deepEqual(closed, [], 'a terminal that has ended is not armed');
});

// ── SESSIONS-3: a removal calls off the save that is still waiting for the proof of its terminal ───────────────────────────────────────────────────────────────

/** A memento in memory: what `globalState` is to the store. */
class Memory implements RecordMemento {
  private readonly values = new Map<string, unknown>();
  public get<T>(key: string, fallback?: T): T | undefined { return this.values.has(key) ? this.values.get(key) as T : fallback; }
  public update(key: string, value: unknown): Thenable<void> { this.values.set(key, value); return Promise.resolve(); }
}

function storedRig() {
  const store = new SavedRecords(new Memory());
  const r = rig((record) => store.add(record));
  const leafOf = (over: Partial<SessionLeaf> = {}): SessionLeaf => ({ kind: 'session', id: 'record:h-1/work', name: 'work', entryName: '', entryId: '', hostEntryId: 'h-1', hostMissing: false, source: 'coai', vm: 'prod', terminal: TERMINAL, saved: { kind: 'claude' }, state: 'not-known', ...over });

  return { ...r, store, leafOf, remove: (over: Partial<SessionLeaf> = {}) => removeSession(store, leafOf(over), r.records) };
}

test('SESSIONS-3: a record that was created again and removed within the confirm time stays removed: the pending save is called off with it', async () => {
  const r = storedRig();
  await r.store.add(RECORD);
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

  const removed = await r.remove();
  r.clock.advance(CONFIRM_MS);
  await flush();

  assert.equal(removed.changed, true);
  assert.deepEqual(r.store.list(), [], 'the confirmation does not put the record back');
  assert.equal(r.redraws(), 0, 'and the view is not drawn again for a save that did not happen');
});

test('SESSIONS-3: the removal calls off only the session it removed: another session\'s pending save is still written, and a create after the removal is a new pending save that is written too', async () => {
  const r = storedRig();
  const other: SavedRecord = { ...RECORD, sessionName: 'other' };
  await r.store.add(RECORD);
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);
  r.records.start({ record: other, reused: false, started: true }, 'prod [other]');

  await r.remove();
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);
  r.clock.advance(CONFIRM_MS);
  await flush();

  assert.deepEqual(r.store.list().map((one) => one.sessionName).sort(), ['other', 'work'], 'the other session and the later create were written');
});

test('SESSIONS-3: a removal that removed nothing (a creds-only row, or no record) leaves the pending save alone', async () => {
  const r = storedRig();
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

  const removed = await r.remove({ source: 'creds', entryName: 'e', entryId: 't-1' });
  r.clock.advance(CONFIRM_MS);
  await flush();

  assert.equal(removed.changed, false);
  assert.deepEqual(r.store.list(), [RECORD]);
});

// ── SESSIONS-4: a terminal title is not a host entry id ────────────────────────────────────────────────────────────────────────────────────────────────────────

test('SESSIONS-4: two new sessions of host entries that share a name and a session name wait together: the close of one terminal drops only the record of the host entry whose folder is in its title', async () => {
  const r = rig();
  const staging: SavedRecord = { hostEntryId: 'h-s', sessionName: 'work', hostName: 'prod' };
  const live: SavedRecord = { hostEntryId: 'h-l', sessionName: 'work', hostName: 'prod' };
  r.records.start({ record: staging, reused: false, started: true, hostFolder: 'staging' }, TERMINAL);
  r.records.start({ record: live, reused: false, started: true, hostFolder: 'live' }, TERMINAL);

  r.close('Creds SSH: live / prod [work]', { code: 255, reason: 2 });
  await flush();
  assert.equal(r.said.length, 1, 'the live record was dropped, with its reason');
  r.clock.advance(CONFIRM_MS);
  await flush();

  assert.deepEqual(r.added, [staging], 'only the staging session stayed up and was written');
});

test('SESSIONS-4: a close that cannot be told apart (the folders are not known) drops nobody\'s record; the timers decide as for any session that was not seen to end', async () => {
  const r = rig();
  const staging: SavedRecord = { hostEntryId: 'h-s', sessionName: 'work', hostName: 'prod' };
  const live: SavedRecord = { hostEntryId: 'h-l', sessionName: 'work', hostName: 'prod' };
  r.records.start({ record: staging, reused: false, started: true }, TERMINAL);
  r.records.start({ record: live, reused: false, started: true }, TERMINAL);

  r.close('Creds SSH: live / prod [work]', { code: 255, reason: 2 });
  await flush();

  assert.deepEqual(r.said, []);
  assert.equal(r.clock.pending, 2, 'both still wait for their proof');
});

test('the close of a terminal of ANOTHER host entry of the same name does not drop the one new session that waits', async () => {
  const r = rig(undefined, undefined, [{ id: 'h-1', name: 'prod', folder: 'eu' }, { id: 'h-2', name: 'prod', folder: 'us' }]);
  r.records.start({ record: RECORD, reused: false, started: true, hostFolder: 'eu' }, TERMINAL);

  r.close('Creds SSH: us / prod [work]', { code: 255, reason: 2 });
  await flush();
  assert.deepEqual(r.said, [], 'not its terminal');
  r.close('Creds SSH: eu / prod [work]', { code: 255, reason: 2 });
  await flush();

  assert.equal(r.said.length, 1, 'its own terminal drops it');
  assert.deepEqual(r.added, []);
});

test('a record that is removed while its confirmation is being written stays removed: the store takes a write at once, and the removal comes after it', async () => {
  let held: unknown;
  const memento: RecordMemento = { get: <T>() => held as T, update: (_key, value) => { held = value; return new Promise((resolve) => { setImmediate(resolve); }); } };
  const store = new SavedRecords(memento);
  const r = rig((record) => store.add(record));
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

  r.clock.advance(CONFIRM_MS); // the write has begun and has not ended
  assert.equal(store.list().length, 1, 'the write began');
  r.records.cancel(RECORD.hostEntryId, RECORD.sessionName);
  assert.equal(await store.remove(RECORD.hostEntryId, RECORD.sessionName), true);
  await new Promise((resolve) => { setImmediate(resolve); });
  await flush();

  assert.deepEqual(store.list(), []);
});

test('FLOW-1: a window that ended while the view was read arms nothing; one that is still the window does, also after a failed read', async () => {
  const info: Confirmed = { record: RECORD, terminal: TERMINAL, alive: true, started: true };
  const armed: string[] = [];
  const arm = (key: string): void => { armed.push(key); };
  let open = true;
  let finish: () => void = () => undefined;
  const refresh = new Promise<void>((resolve) => { finish = resolve; });

  const waiting = armAfterRefresh(info, refresh, () => 'row-1', arm, () => open);
  open = false;
  finish();
  await waiting;
  assert.deepEqual(armed, [], 'the window ended during the wait: no machine, no timer');

  open = true;
  await assert.rejects(armAfterRefresh(info, Promise.reject(new Error('the view failed')), () => 'row-2', arm, () => open), /the view failed/);
  assert.deepEqual(armed, ['row-2'], 'the window is still the window: armed after a failed read');
});

test('a terminal that creds only showed again does not put the id that was typed now into the record: that terminal runs the Claude session it had', async () => {
  const r = rig();

  r.records.start({ record: { ...RECORD, claudeSessionId: '11111111-2222-3333-4444-555555555555' }, reused: true, started: true }, TERMINAL);
  await flush();

  assert.deepEqual(r.added.map((one) => [one.hostEntryId, one.sessionName, one.claudeSessionId]), [[RECORD.hostEntryId, RECORD.sessionName, undefined]], 'a save with no id keeps the stored one');
});

test('a second New that only shows the terminal of a first one that still waits for its proof does not save the session early: a 255 in that time still drops it', async () => {
  const r = rig();
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);
  r.records.start({ record: RECORD, reused: true, started: true }, TERMINAL);
  await flush();
  assert.deepEqual(r.added, [], 'nothing is proved yet');

  r.close(TITLE, { code: 255, reason: 2 });
  await flush();
  assert.deepEqual(r.added, []);
  assert.equal(r.said.length, 1);
});

test('a new session\'s terminal is "proving" while it waits for its proof and while it is confirmed, so an Attach that reuses it does not arm the reconnect; after the confirmation, and for another terminal, it is not', async () => {
  let release: (value: boolean) => void = () => undefined;
  const r = rig((record) => new Promise<boolean>((resolve) => { release = resolve; void record; }));
  assert.equal(r.records.proving('h-1', 'work', TERMINAL), false, 'nothing started yet');
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

  assert.equal(r.records.proving('h-1', 'work', TERMINAL), true, 'waiting for its proof');
  assert.equal(r.records.proving('h-1', 'work', 'prod [other]'), false, 'another terminal');
  assert.equal(r.records.proving('h-2', 'work', TERMINAL), false, 'another host entry with the same terminal text');
  assert.equal(r.records.proving('h-1', 'other', TERMINAL), false, 'another session');
  r.clock.advance(CONFIRM_MS);
  await flush();
  assert.equal(r.records.proving('h-1', 'work', TERMINAL), true, 'its record is being written');
  assert.equal(r.records.proving('h-2', 'work', TERMINAL), false, 'another host entry while this one is written');
  release(true);
  await flush();

  assert.equal(r.records.proving('h-1', 'work', TERMINAL), false, 'confirmed: an Attach arms it as usual');
});
