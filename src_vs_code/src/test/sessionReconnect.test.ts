import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Clock } from '../credsMcpSession';
import { ALIVE_RESET_MS, BACKOFF_MS, classifyClose, delayOfTry, giveUpMessage, MAX_TRIES, SessionReconnect, type AttachResult, type CloseInfo, type ReconnectState } from '../sessionReconnect';

/**
 * The reconnect state machine (epoch 4 E2, story s3, task t2). The clock is a FAKE: a test advances it by hand and waits no real second. The `attach` it is
 * given is a counter, so what the machine may call is exactly what is asserted: attach, with no argument.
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

  public get pending(): number {
    return this.timers.size;
  }

  public advance(ms: number): void {
    const target = this.now + ms;
    for (;;) {
      const due = [...this.timers.entries()].filter(([, timer]) => timer.at <= target).sort((a, b) => a[1].at - b[1].at)[0];
      if (due === undefined) {
        break;
      }
      this.timers.delete(due[0]);
      this.now = due[1].at;
      due[1].action();
    }
    this.now = target;
  }
}

const flush = async (): Promise<void> => { for (let turn = 0; turn < 5; turn += 1) { await Promise.resolve(); } };

function rig(answers: readonly AttachResult[] | ((call: number) => AttachResult)) {
  const clock = new FakeClock();
  const calls: number[] = [];
  const messages: string[] = [];
  const states: ReconnectState[] = [];
  const machine = new SessionReconnect({
    clock,
    label: 'work',
    attach: async () => {
      calls.push(calls.length + 1);

      return typeof answers === 'function' ? answers(calls.length) : (answers[calls.length - 1] ?? 'opened');
    },
    onGiveUp: (message) => { messages.push(message); },
    onState: (state) => { states.push(state); },
  });

  return { clock, machine, calls, messages, states };
}

const DROP: CloseInfo = { code: 255, byPerson: false };

test('the delays are 1, 2, 4, 8, 16, 30 and 60 s, then 60 s again', () => {
  assert.deepEqual(BACKOFF_MS, [1000, 2000, 4000, 8000, 16000, 30000, 60000]);
  assert.deepEqual(Array.from({ length: MAX_TRIES }, (_, index) => delayOfTry(index + 1)), [1000, 2000, 4000, 8000, 16000, 30000, 60000, 60000, 60000, 60000]);
});

test('a drop asks for an attach after the first delay, and not before', async () => {
  const { clock, machine, calls } = rig([]);
  machine.opened();
  machine.closed(classifyClose(DROP));
  clock.advance(999);
  await flush();
  assert.equal(calls.length, 0);
  clock.advance(1);
  await flush();
  assert.equal(calls.length, 1);
  assert.equal(machine.state().phase, 'alive');
});

test('ten drops in a row: ten tries by the backoff, then ONE message and no more tries', async () => {
  const { clock, machine, calls, messages } = rig([]);
  machine.opened();
  const seen: number[] = [];
  for (let drop = 1; drop <= MAX_TRIES; drop += 1) {
    machine.closed('drop');
    const wanted = delayOfTry(drop);
    clock.advance(wanted - 1);
    await flush();
    assert.equal(calls.length, drop - 1, `try ${drop} is not due yet`);
    clock.advance(1);
    await flush();
    seen.push(calls.length);
    assert.equal(machine.state().phase, 'alive');
  }
  assert.deepEqual(seen, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]);
  assert.equal(messages.length, 0);
  machine.closed('drop');
  assert.equal(messages.length, 1);
  assert.equal(messages[0], giveUpMessage('work'));
  assert.equal(machine.state().phase, 'gave-up');
  clock.advance(10 * 60_000);
  await flush();
  assert.equal(calls.length, MAX_TRIES, 'no eleventh try');
  machine.closed('drop');
  assert.equal(messages.length, 1, 'a machine that gave up says it once');
});

test('two failed attaches and then one that works: each failure is a try, the delays are 1, 2, 4 s', async () => {
  const { clock, machine, calls, messages } = rig(['failed', 'failed', 'opened']);
  machine.opened();
  machine.closed('drop');
  clock.advance(1000);
  await flush();
  assert.deepEqual(machine.state(), { phase: 'waiting', tries: 2, inMs: 2000 });
  clock.advance(2000);
  await flush();
  assert.deepEqual(machine.state(), { phase: 'waiting', tries: 3, inMs: 4000 });
  clock.advance(3999);
  await flush();
  assert.equal(calls.length, 2);
  clock.advance(1);
  await flush();
  assert.equal(calls.length, 3);
  assert.deepEqual(machine.state(), { phase: 'alive', tries: 3 });
  assert.equal(messages.length, 0);
});

test('attaches that always fail use the same limit of 10 and give the one message', async () => {
  const { clock, machine, calls, messages } = rig(() => 'failed');
  machine.opened();
  machine.closed('drop');
  for (let step = 0; step < 30; step += 1) {
    clock.advance(60_000);
    await flush();
  }
  assert.equal(calls.length, MAX_TRIES);
  assert.equal(messages.length, 1);
  assert.equal(machine.state().phase, 'gave-up');
});

test('an attach that throws counts like a failed one', async () => {
  const clock = new FakeClock();
  let calls = 0;
  const machine = new SessionReconnect({ clock, label: 'x', attach: () => { calls += 1; return Promise.reject(new Error('creds is gone')); }, onGiveUp: () => undefined });
  machine.opened();
  machine.closed('drop');
  clock.advance(1000);
  await flush();
  assert.equal(calls, 1);
  assert.deepEqual(machine.state(), { phase: 'waiting', tries: 2, inMs: 2000 });
});

test('a session that stayed alive 30 s resets the count; one that closed sooner does not', async () => {
  const { clock, machine, calls } = rig([]);
  machine.opened();
  machine.closed('drop');
  clock.advance(1000);
  await flush();
  machine.closed('drop');
  clock.advance(2000);
  await flush();
  assert.deepEqual(machine.state(), { phase: 'alive', tries: 2 });
  clock.advance(ALIVE_RESET_MS - 1);
  assert.equal(machine.state().phase === 'alive' && (machine.state() as { tries: number }).tries, 2);
  clock.advance(1);
  assert.deepEqual(machine.state(), { phase: 'alive', tries: 0 });
  machine.closed('drop');
  assert.deepEqual(machine.state(), { phase: 'waiting', tries: 1, inMs: 1000 });
  assert.equal(calls.length, 2);
});

test('exit code 0, a close by the person and a removed session never start a try', async () => {
  for (const [info, kind] of [
    [{ code: 0, byPerson: false }, 'clean'],
    [{ code: 255, byPerson: true }, 'person'],
    [{ code: undefined, byPerson: true }, 'person'],
    [{ code: 255, byPerson: false, removed: true }, 'removed'],
  ] as const) {
    const { clock, machine, calls } = rig([]);
    machine.opened();
    assert.equal(classifyClose(info), kind);
    machine.closed(classifyClose(info));
    assert.deepEqual(machine.state(), { phase: 'idle' });
    assert.equal(clock.pending, 0, 'no timer is left');
    clock.advance(10 * 60_000);
    await flush();
    assert.equal(calls.length, 0);
  }
});

test('the exit code of ssh is the signal (creds plan: the terminal of a session call is ssh itself): 255 and -1 (ssh.exe on Windows) are a drop, 0 a clean end, any other number a failure with no try, no number no signal', () => {
  assert.equal(classifyClose({ code: 255, byPerson: false }), 'drop');
  // ssh.exe on Windows: the owner's pass of 2026-12-28 cut the connection on the server and the terminal closed with -1.
  assert.equal(classifyClose({ code: -1, byPerson: false }), 'drop');
  assert.equal(classifyClose({ code: -1, byPerson: true }), 'person');
  assert.equal(classifyClose({ code: 0, byPerson: false }), 'clean');
  for (const code of [1, 2, 127, 130, 254, 256, -2]) {
    assert.equal(classifyClose({ code, byPerson: false }), 'failed', `code ${code}`);
  }
  assert.equal(classifyClose({ code: undefined, byPerson: false }), 'no-signal');
  // The person and the removed session win over any code.
  assert.equal(classifyClose({ code: 255, byPerson: true }), 'person');
  assert.equal(classifyClose({ code: 0, byPerson: true }), 'person');
  assert.equal(classifyClose({ code: 255, byPerson: false, removed: true }), 'removed');
});

test('the person closes or removes the session while a try waits: the try is cancelled and the count forgotten', async () => {
  const { clock, machine, calls } = rig([]);
  machine.opened();
  machine.closed('drop');
  machine.cancel();
  assert.deepEqual(machine.state(), { phase: 'idle' });
  clock.advance(60_000);
  await flush();
  assert.equal(calls.length, 0);
});

test('an attach that answers after a cancel is ignored: no terminal is announced, no new try is planned', async () => {
  const clock = new FakeClock();
  let release: (value: AttachResult) => void = () => undefined;
  const machine = new SessionReconnect({ clock, label: 'x', attach: () => new Promise<AttachResult>((resolve) => { release = resolve; }), onGiveUp: () => undefined });
  machine.opened();
  machine.closed('drop');
  clock.advance(1000);
  await flush();
  assert.equal(machine.state().phase, 'attaching');
  machine.cancel();
  release('failed');
  await flush();
  assert.deepEqual(machine.state(), { phase: 'idle' });
  assert.equal(clock.pending, 0);
});

test('a second signal of the same drop does not plan a second try', async () => {
  const { clock, machine, calls } = rig([]);
  machine.opened();
  machine.closed('drop');
  machine.closed('drop');
  clock.advance(1000);
  await flush();
  assert.equal(calls.length, 1);
  assert.equal(clock.pending, 1, 'only the clock of "it held" is left');
});

test('an attach by the person starts from zero', async () => {
  const { clock, machine } = rig(() => 'failed');
  machine.opened();
  machine.closed('drop');
  for (let step = 0; step < 30; step += 1) {
    clock.advance(60_000);
    await flush();
  }
  assert.equal(machine.state().phase, 'gave-up');
  machine.openedByPerson();
  assert.deepEqual(machine.state(), { phase: 'alive', tries: 0 });
  machine.closed('drop');
  assert.deepEqual(machine.state(), { phase: 'waiting', tries: 1, inMs: 1000 });
});

test('the machine only attaches: its attach takes no argument, and dispose leaves no timer', async () => {
  const clock = new FakeClock();
  const argumentCounts: number[] = [];
  const machine = new SessionReconnect({ clock, label: 'x', attach: async (...args: unknown[]) => { argumentCounts.push(args.length); return 'opened'; }, onGiveUp: () => undefined });
  machine.opened();
  machine.closed('drop');
  clock.advance(1000);
  await flush();
  assert.deepEqual(argumentCounts, [0]);
  machine.dispose();
  assert.equal(clock.pending, 0);
});

// ── Re-review finding 2 (2026-12-12): a failure that no retry mends stops the loop at once ──────────────────────────────────────────────────────────────────────

test('an attach that answers "stopped" (a refusal, a decline, a cancel, no creds MCP, an update of creds) ends the tries at once: ONE call of onStopped, no timer left, the phase is stopped', async () => {
  const clock = new FakeClock();
  let calls = 0;
  let stopped = 0;
  const gaveUp: string[] = [];
  const machine = new SessionReconnect({
    clock, label: 'work', attach: async () => { calls += 1; return 'stopped' as AttachResult; }, onGiveUp: (message) => { gaveUp.push(message); }, onStopped: () => { stopped += 1; },
  });

  machine.closed('drop');
  clock.advance(BACKOFF_MS[0]);
  await flush();
  clock.advance(60 * 60_000);
  await flush();

  assert.equal(calls, 1, 'one attach, and no second try');
  assert.equal(stopped, 1);
  assert.deepEqual(gaveUp, [], 'it is not the message of the tries that ran out');
  assert.equal(machine.state().phase, 'stopped');
  machine.closed('drop');
  clock.advance(60 * 60_000);
  await flush();
  assert.equal(calls, 1, 'a second drop signal of a stopped machine changes nothing');
});

test('a transient failure still retries by the backoff, and then a "stopped" ends it', async () => {
  const clock = new FakeClock();
  const seen: AttachResult[] = [];
  const answers: AttachResult[] = ['failed', 'failed', 'stopped'];
  let stopped = 0;
  const machine = new SessionReconnect({ clock, label: 'work', attach: async () => { const next = answers[seen.length] ?? 'failed'; seen.push(next); return next; }, onGiveUp: () => undefined, onStopped: () => { stopped += 1; } });

  machine.closed('drop');
  for (const ms of BACKOFF_MS.slice(0, 3)) {
    clock.advance(ms);
    await flush();
  }
  clock.advance(60 * 60_000);
  await flush();

  assert.deepEqual(seen, ['failed', 'failed', 'stopped']);
  assert.equal(stopped, 1);
});
