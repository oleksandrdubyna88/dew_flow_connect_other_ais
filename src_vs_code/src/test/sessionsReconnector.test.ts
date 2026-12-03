import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Clock } from '../credsMcpSession';
import type { DropSignal } from '../credsSpikeFacts';
import { ALIVE_RESET_MS, BACKOFF_MS, giveUpMessage, MAX_TRIES, type AttachResult } from '../sessionReconnect';
import { EXIT_REASON_USER, SessionsReconnector, type TerminalLike, type TerminalWindow } from '../sessionsReconnector';

/**
 * The wiring of the reconnect machines to a window's terminals (epoch 4 E2, story s3, tasks t2 and t3), with a fake window and a fake clock: a drop (code 255)
 * of a saved session attaches once after the first delay; code 0, a close by the person and a session that is no longer saved never do; ten drops end with one message.
 */

class FakeClock implements Clock {
  private now = 0;
  private nextHandle = 1;
  public readonly requested: number[] = [];
  private readonly timers = new Map<number, { at: number; action: () => void }>();

  public setTimeout = (action: () => void, ms: number): unknown => {
    this.requested.push(ms);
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

const flush = async (): Promise<void> => { for (let turn = 0; turn < 6; turn += 1) { await Promise.resolve(); } };

const NAME = 'Creds: vm1 / work';

function rig(options: { readonly answers?: readonly AttachResult[]; readonly signal?: DropSignal; readonly saved?: () => boolean } = {}) {
  const clock = new FakeClock();
  const opens = new Set<(terminal: TerminalLike) => void>();
  const closes = new Set<(terminal: TerminalLike) => void>();
  const window: TerminalWindow = {
    onDidOpenTerminal: (listener) => { opens.add(listener); return { dispose: () => opens.delete(listener) }; },
    onDidCloseTerminal: (listener) => { closes.add(listener); return { dispose: () => closes.delete(listener) }; },
  };
  const attaches: string[] = [];
  const messages: string[] = [];
  let saved = options.saved ?? (() => true);
  const reconnector = new SessionsReconnector({
    window, clock, isSaved: (name) => name === NAME && saved(), signal: () => options.signal ?? 'non-zero-code', say: (message) => { messages.push(message); },
    attach: async (name) => { attaches.push(name); return options.answers?.[attaches.length - 1] ?? 'opened'; },
  });
  const terminal = (name: string, exitStatus?: TerminalLike['exitStatus']): TerminalLike => ({ name, exitStatus });
  const open = (one: TerminalLike): void => { opens.forEach((listener) => { listener(one); }); };
  const close = (one: TerminalLike): void => { closes.forEach((listener) => { listener(one); }); };

  return { clock, reconnector, attaches, messages, open, close, terminal, setSaved: (next: () => boolean) => { saved = next; }, listeners: () => opens.size + closes.size };
}

test('a drop (code 255) of a saved session attaches once after the first delay; the attach opens a terminal and the machine is alive', async () => {
  const r = rig();
  const first = r.terminal(NAME);
  r.open(first);
  r.close(r.terminal(NAME, { code: 255, reason: 2 }));
  r.clock.advance(BACKOFF_MS[0] - 1);
  await flush();
  assert.deepEqual(r.attaches, []);
  r.clock.advance(1);
  await flush();
  assert.deepEqual(r.attaches, [NAME], 'one attach, through the one action');
  assert.equal(r.reconnector.stateOf(NAME)?.phase, 'alive');
  r.open(r.terminal(NAME));
  r.close(r.terminal(NAME, { code: 0, reason: 2 }));
  r.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(r.attaches, [NAME], 'code 0: no attach follows');
  assert.deepEqual(r.reconnector.tracked(), []);
});

test('a close by the person, a terminal that is not a saved session, and a session that is no longer saved start no try', async () => {
  const person = rig();
  person.open(person.terminal(NAME));
  person.close(person.terminal(NAME, { code: 255, reason: EXIT_REASON_USER }));
  person.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(person.attaches, []);

  const other = rig();
  other.open(other.terminal('bash'));
  other.open(other.terminal('Creds: vm1 / other'));
  assert.deepEqual(other.reconnector.tracked(), []);
  other.close(other.terminal('Creds: vm1 / other', { code: 255, reason: 2 }));
  other.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(other.attaches, []);

  const removed = rig();
  removed.open(removed.terminal(NAME));
  removed.setSaved(() => false);
  removed.close(removed.terminal(NAME, { code: 255, reason: 2 }));
  removed.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(removed.attaches, [], 'a session removed in creds is not attached again');
});

test('a session removed while its try waits: the tree read again cancels the try', async () => {
  const r = rig();
  r.open(r.terminal(NAME));
  r.close(r.terminal(NAME, { code: 255, reason: 2 }));
  r.setSaved(() => false);
  r.reconnector.sessionsChanged();
  r.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(r.attaches, []);
  assert.deepEqual(r.reconnector.tracked(), []);
});

test('two failed attaches and one that works: the delays are 1, 2 and 4 seconds', async () => {
  const r = rig({ answers: ['failed', 'failed', 'opened'] });
  r.open(r.terminal(NAME));
  r.close(r.terminal(NAME, { code: 255, reason: 2 }));
  for (const wait of [1000, 2000, 4000]) {
    r.clock.advance(wait);
    await flush();
  }
  assert.equal(r.attaches.length, 3);
  assert.deepEqual(r.clock.requested.filter((ms) => ms !== ALIVE_RESET_MS).slice(0, 3), [1000, 2000, 4000], 'the delays asked of the clock, apart from the 30 s of "it held"');
  assert.equal(r.reconnector.stateOf(NAME)?.phase, 'alive');
  assert.deepEqual(r.messages, []);
});

test('ten drops in a row end with the one message', async () => {
  const r = rig();
  r.open(r.terminal(NAME));
  for (let drop = 1; drop <= MAX_TRIES + 1; drop += 1) {
    r.close(r.terminal(NAME, { code: 255, reason: 2 }));
    // Exactly the delay of this try: a longer wait would let the 30 s of "it held" pass and reset the count.
    r.clock.advance(BACKOFF_MS[Math.min(drop, BACKOFF_MS.length) - 1]);
    await flush();
    r.open(r.terminal(NAME));
  }
  assert.equal(r.attaches.length, MAX_TRIES);
  assert.deepEqual(r.messages, [giveUpMessage('work')]);
});

test('the spike signal "none" (rule R1): a cut connection reattaches nothing by itself', async () => {
  const r = rig({ signal: 'none' });
  r.open(r.terminal(NAME));
  r.close(r.terminal(NAME, { code: 255, reason: 2 }));
  r.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(r.attaches, []);
});

test('the spike signal "unknown" (not measured yet) acts as "none": a cut connection reattaches nothing by itself (security verify N-6)', async () => {
  const r = rig({ signal: 'unknown' });
  r.open(r.terminal(NAME));
  r.close(r.terminal(NAME, { code: 255, reason: 2 }));
  r.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(r.attaches, []);
});

test('dispose removes the listeners and the timers', async () => {
  const r = rig();
  r.open(r.terminal(NAME));
  r.close(r.terminal(NAME, { code: 255, reason: 2 }));
  r.reconnector.dispose();
  assert.equal(r.listeners(), 0);
  r.clock.advance(10 * 60_000);
  await flush();
  assert.deepEqual(r.attaches, []);
});
