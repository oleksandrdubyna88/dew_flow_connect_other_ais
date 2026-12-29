import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Clock } from '../credsMcpSession';
import { BACKOFF_MS } from '../sessionReconnect';
import { armWhenAlive, CONFIRM_MS, ProvisionalRecords } from '../sessionRecordConfirm';
import type { SavedRecord } from '../sessionRecords';
import { SessionsReconnector, type TerminalLike } from '../sessionsReconnector';

/**
 * Re-review round 2, finding 0 (2026-12-12; SPEC sections E and F): the reconnect does not arm for a newly created terminal until its provisional record is confirmed (the terminal has stayed up
 * for CONFIRM_MS, or creds only showed it). A create whose terminal exits 255 within CONFIRM_MS drops the record and makes NO reconnect try: nothing was a session that dropped, it never started.
 * The real ProvisionalRecords and the real SessionsReconnector run over one fake window and one fake clock, wired the way the module wires them.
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

const flush = async (): Promise<void> => { for (let turn = 0; turn < 8; turn += 1) { await Promise.resolve(); } };

const RECORD: SavedRecord = { hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod' };
const TERMINAL = 'prod [work]';
const TITLE = 'Creds SSH: ssh connections / prod [work]';
const KEY = 'record:h-1/work';

function rig(add?: (record: SavedRecord) => Promise<boolean>) {
  const clock = new FakeClock();
  const closes = new Set<(terminal: TerminalLike) => void>();
  const window = { onDidCloseTerminal: (listener: (terminal: TerminalLike) => void) => { closes.add(listener); return { dispose: () => closes.delete(listener) }; } };
  const added: SavedRecord[] = [];
  const said: string[] = [];
  const attaches: string[] = [];
  const reconnector = new SessionsReconnector({ hosts: () => [],
    window, clock, isSaved: (key) => key === KEY && added.length > 0, hostOf: () => undefined, rowKeyOf: () => undefined, say: () => undefined,
    attach: (key) => { attaches.push(key); return Promise.resolve({ kind: 'opened', terminal: TERMINAL }); },
  });
  const records = new ProvisionalRecords({ hosts: () => [],
    window, clock, add: add ?? ((record) => { added.push(record); return Promise.resolve(true); }), say: (message) => { said.push(message); },
    closedWhileConfirming: (terminal) => { reconnector.terminalClosed(terminal); },
    confirmed: (info) => { armWhenAlive(info, () => KEY, (key, session, terminal, started) => { reconnector.attached(key, session, terminal, started); }); },
  });
  const close = (code: number | undefined): void => { closes.forEach((listener) => { listener({ name: TITLE, exitStatus: code === undefined ? undefined : { code, reason: 2 } }); }); };

  return { clock, records, reconnector, added, said, attaches, close };
}

test('a create whose terminal exits 255 within the confirm time drops the record, says why, and makes NO reconnect try', async () => {
  const r = rig();
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

  r.clock.advance(CONFIRM_MS - 1000);
  assert.deepEqual(r.reconnector.tracked(), [], 'armed before the confirmation');
  r.close(255);
  r.clock.advance(BACKOFF_MS[0] * 10);
  await flush();

  assert.deepEqual(r.added, [], 'the record was written');
  assert.equal(r.said.length, 1);
  assert.deepEqual(r.attaches, [], 'a reconnect try was made for a session that never started');
});

test('a create whose terminal stays up for the confirm time is confirmed and ARMED: a later 255 attaches once after the first delay', async () => {
  const r = rig();
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

  r.clock.advance(CONFIRM_MS);
  await flush();
  assert.deepEqual(r.added, [RECORD]);
  r.close(255);
  r.clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.deepEqual(r.attaches, [KEY]);
});

test('a terminal that creds only showed (reused) is confirmed and armed at once', async () => {
  const r = rig();
  r.records.start({ record: RECORD, reused: true, started: true }, TERMINAL);
  await flush();

  r.close(255);
  r.clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.deepEqual(r.added, [RECORD]);
  assert.deepEqual(r.attaches, [KEY]);
});

test('a create whose terminal ends cleanly (code 0) or by the person within the confirm time is confirmed and NOT armed: the terminal is gone, nothing drops', async () => {
  for (const code of [0, undefined]) {
    const r = rig();
    r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);

    r.close(code);
    await flush();
    r.close(255);
    r.clock.advance(BACKOFF_MS[0] * 10);
    await flush();

    assert.deepEqual(r.added, [RECORD], `code ${String(code)}`);
    assert.deepEqual(r.attaches, [], `code ${String(code)}`);
  }
});

test('a create whose terminal exits 255 while its record is being written is still a drop: the reconnect is armed, then told, and tries once', async () => {
  let finish: (written: boolean) => void = () => undefined;
  const r = rig((record) => new Promise<boolean>((resolve) => { r.added.push(record); finish = resolve; }));
  r.records.start({ record: RECORD, reused: false, started: true }, TERMINAL);
  r.clock.advance(CONFIRM_MS);
  await flush();
  assert.deepEqual(r.added, [RECORD], 'the write has started and has not ended');

  r.close(255);
  finish(true);
  await flush();
  r.clock.advance(BACKOFF_MS[0]);
  await flush();

  assert.deepEqual(r.attaches, [KEY], 'the drop that came during the write made a reconnect try');
});
