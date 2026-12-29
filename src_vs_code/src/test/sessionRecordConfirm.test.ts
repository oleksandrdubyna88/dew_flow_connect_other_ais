import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Clock } from '../credsMcpSession';
import type { TitleHost } from '../credsSessionContract';
import { CONFIRM_MS, ProvisionalRecords, type Confirmed } from '../sessionRecordConfirm';
import { type SavedRecord } from '../sessionRecords';
import { type TerminalLike, type TerminalWindow } from '../sessionsReconnector';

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

// ── SESSIONS-3: a removal calls off the save that is still waiting for the proof of its terminal ───────────────────────────────────────────────────────────────
