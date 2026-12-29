import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Clock } from '../credsMcpSession';
import { classifyClose, delayOfTry, giveUpMessage, MAX_TRIES, SessionReconnect, type AttachResult, type ReconnectState } from '../sessionReconnect';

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
