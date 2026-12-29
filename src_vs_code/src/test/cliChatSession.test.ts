import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CliChatSession, Timers } from '../cliChatSession';
import { ProcessHandle } from '../processLauncher';
import { TurnBudgets, TurnResult } from '../chatSession';

/**
 * The four ways a long-lived vendor process ends, and the one way it answers.
 *
 * <p>Nothing here starts a real process. What is being asserted is the STATE MACHINE — what happens
 * when `init` never comes, when a turn goes unanswered, when the child dies mid-sentence — and every
 * one of those would otherwise need a real failure to reproduce, or a suite that waits three minutes
 * for a budget. The launcher itself is tested against real children in `processLauncher.test.ts`;
 * this file tests what is built on top of it.</p>
 *
 * <p><b>The fake replays, and that is not a convenience.</b> The first version of it appended
 * listeners and delivered nothing that had arrived before them — and every test in this file timed
 * out, because a session subscribes on a microtask while a real child can have spoken already. The
 * REAL launcher buffers until its first subscriber for exactly that reason (it was a finding on its
 * own code round). A fake weaker than the thing it stands for does not simplify a test; it tests a
 * program that does not exist.</p>
 */

const BUDGETS: TurnBudgets = { startupMs: 1000, turnMs: 2000 };

/** Let every queued microtask and immediate run, so the session gets as far as it can. */
const flush = (): Promise<void> => new Promise((resolve) => setImmediate(resolve));

interface FakeChild {
  readonly handle: ProcessHandle;
  readonly written: readonly string[];
  say(line: string): void;
  exit(): void;
  fail(reason: string): void;
  killed(): number;
  setStderr(text: string): void;
}

/** A launcher's child that says what the test tells it to — with the real one's replay contract. */
function fakeChild(): FakeChild {
  const written: string[] = [];
  let lineListeners: ((line: string) => void)[] = [];
  const held: string[] = [];
  let opened = false;
  let exitListeners: ((code: number) => void)[] = [];
  let errorListeners: ((reason: string) => void)[] = [];
  let ended: { kind: 'exit'; code: number } | { kind: 'error'; reason: string } | undefined;
  let kills = 0;
  let stderr = '';
  let alive = true;

  const deliver = (line: string): void => {
    if (!opened) {
      held.push(line);

      return;
    }
    for (const listener of lineListeners) {
      listener(line);
    }
  };

  return {
    handle: {
      pid: 1234,
      writeAndEnd: (text: string) => {
      written.push(text);

      return alive;
    },
    writeLine: (line: string) => {
        if (!alive) {
          return false;
        }
        written.push(line);

        return true;
      },
      onStdout: () => () => undefined,
      onLine: (listener) => {
        opened = true;
        lineListeners = [...lineListeners, listener];
        const pending = held.splice(0, held.length);
        for (const line of pending) {
          listener(line);
        }

        return () => {
          lineListeners = lineListeners.filter((known) => known !== listener);
        };
      },
      onExit: (listener) => {
        if (ended?.kind === 'exit') {
          listener(ended.code);

          return;
        }
        exitListeners = [...exitListeners, listener];
      },
      onError: (listener) => {
        if (ended?.kind === 'error') {
          listener(ended.reason);

          return;
        }
        errorListeners = [...errorListeners, listener];
      },
      stderrTail: () => stderr,
      terminate: () => Promise.resolve({ clean: true }),
      kill: () => {
        kills += 1;
        alive = false;
      },
    },
    written,
    say: deliver,
    exit: () => {
      alive = false;
      ended = { kind: 'exit', code: 0 };
      for (const listener of exitListeners) {
        listener(0);
      }
    },
    fail: (reason) => {
      alive = false;
      ended = { kind: 'error', reason };
      for (const listener of errorListeners) {
        listener(reason);
      }
    },
    killed: () => kills,
    setStderr: (text) => {
      stderr = text;
    },
  };
}

/** Timers the test drives by hand: nothing here ever waits for a real millisecond. */
function fakeTimers(): Timers & { expire(): void; armed(): number } {
  let pending: (() => void)[] = [];

  return {
    after: (_ms, run) => {
      pending = [...pending, run];

      return () => {
        pending = pending.filter((known) => known !== run);
      };
    },
    expire: () => {
      const due = pending;
      pending = [];
      for (const run of due) {
        run();
      }
    },
    armed: () => pending.length,
  };
}

const INIT = JSON.stringify({ event: 'init', conversation_id: 'c1' });
const ok = (answer: string): string =>
  JSON.stringify({ event: 'result', result: { status: 'SUCCESS', response: answer } });

/**
 * Start a turn, let the session get as far as writing it, and hand the promise back UNAWAITED.
 *
 * <p>Wrapped in an object on purpose. An `async` function that returns a promise ADOPTS it, so a
 * helper declared `Promise<Promise<T>>` silently waits for the turn it was supposed to hand over -
 * and every test here deadlocked on an answer that could not be said until the helper returned. The
 * wrapper is what stops the flattening.</p>
 */
async function asking(
  session: CliChatSession,
  child: FakeChild,
  text: string,
): Promise<{ answering: Promise<TurnResult> }> {
  const answering = session.send(text);
  child.say(INIT);
  await flush();

  return { answering };
}

test('a turn sent while one is in flight waits, and never interleaves', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering: first } = await asking(session, child, 'one');
  const second = session.send('two');
  await flush();

  // Nothing of the second turn may be on the wire while the first is unanswered.
  assert.strictEqual(child.written.length, 1, 'two turns went down one pipe at once');

  child.say(ok('answer one'));
  assert.deepStrictEqual(await first, { ok: true, answer: 'answer one' });

  await flush();
  assert.strictEqual(child.written.length, 2, 'the queued turn never went out');
  child.say(ok('answer two'));
  assert.deepStrictEqual(await second, { ok: true, answer: 'answer two' });
});

test('a process that never says init fails with its own sentence, and is killed', async () => {
  const child = fakeChild();
  const timers = fakeTimers();
  const session = new CliChatSession(() => child.handle, BUDGETS, timers);

  const answering = session.send('hello');
  await flush();
  timers.expire();

  const result = await answering as { ok: boolean; failure?: string };
  assert.strictEqual(result.ok, false);
  // "It would not start" and "it will not answer" send a person to different places.
  assert.match(result.failure ?? '', /did not start/);
  assert.strictEqual(child.killed(), 1, 'a process that would not start was left running');
});

test('a turn that is never answered fails at its budget, and the process is killed', async () => {
  const child = fakeChild();
  const timers = fakeTimers();
  const session = new CliChatSession(() => child.handle, BUDGETS, timers);

  const { answering } = await asking(session, child, 'hello');
  timers.expire();

  const result = await answering as { ok: boolean; failure?: string };
  assert.strictEqual(result.ok, false);
  assert.match(result.failure ?? '', /did not answer in time/);
  assert.strictEqual(child.killed(), 1, 'a process that stopped answering was handed the next turn');
  assert.strictEqual(session.running, false);
});

test('disposal kills the process and ends the turn that was waiting', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering } = await asking(session, child, 'hello');
  session.dispose();

  const result = await answering as { ok: boolean; failure?: string };
  assert.strictEqual(result.ok, false);
  assert.match(result.failure ?? '', /closed/);
  assert.strictEqual(child.killed(), 1, 'a vendor process outlived its tab');
});

test('a disposed conversation refuses politely rather than starting a process', async () => {
  let launches = 0;
  const child = fakeChild();
  const session = new CliChatSession(
    () => {
      launches += 1;

      return child.handle;
    },
    BUDGETS,
    fakeTimers(),
  );
  session.dispose();

  const result = await session.send('anybody there?');

  assert.strictEqual(result.ok, false);
  assert.strictEqual(launches, 0, 'a closed conversation started a vendor process');
});

test('a killed child cannot disturb the process that replaced it', async () => {
  // A killed child delivers its exit event LATER. Without a generation on the subscription, that
  // stale callback cleared the new child and failed its turn. (codex, the code round.)
  let current = fakeChild();
  const stale = current;
  const session = new CliChatSession(() => current.handle, BUDGETS, fakeTimers());

  const { answering: first } = await asking(session, current, 'one');
  current.say(ok('answer one'));
  await first;

  current.exit();
  current = fakeChild();
  const second = session.send('two');
  current.say(INIT);
  await flush();

  // The old child speaks up after its replacement is already listening.
  stale.exit();
  current.say(ok('answer two'));

  const result = await second as { ok: boolean; answer?: string };
  assert.strictEqual(result.ok, true, 'a dead child killed the conversation that replaced it');
  assert.strictEqual(result.answer, 'answer two');
});

test('a death after a question, before any answer, still counts as a lost conversation', async () => {
  // everAnswered was the wrong gate: a process that died before replying still swallowed a turn,
  // and the replacement never heard it. (codex, the code round.)
  let current = fakeChild();
  const session = new CliChatSession(() => current.handle, BUDGETS, fakeTimers());

  const { answering: first } = await asking(session, current, 'one');
  current.exit();
  await first;

  current = fakeChild();
  const second = session.send('two');
  current.say(INIT);
  await flush();
  current.say(ok('answer two'));

  assert.deepStrictEqual(await second, { ok: true, answer: 'answer two', contextLost: true });
});

/**
 * Stopping a turn, and what the conversation looks like afterwards.
 *
 * <p>A turn is 9.4 s measured and a long one is much more, so a question sent by accident is waited
 * out and billed. The kill was always built — `dispose` has used it since the first version. What was
 * missing is a stop that ends the TURN without ending the CONVERSATION, and for a vendor that holds
 * the conversation inside its own process those are the same kill with two different sequels.</p>
 */

test('a turn stopped while it runs ends as stopped rather than waiting out its budget', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering } = await asking(session, child, 'why is it pinned?');
  session.stop();

  const result = await answering;
  assert.strictEqual(result.ok, false, 'a stopped turn is not an answer');
  assert.match(
    result.ok === false ? result.failure : '',
    /stopped/i,
    'the sentence must say the person stopped it, not that something went wrong',
  );
  assert.strictEqual(child.killed(), 1, 'the process must actually be killed, not merely abandoned');
});

test('a stop while the process is still starting ends the turn instead of being ignored', async () => {
  // The code round's clearest signal: four reviewers across three vendors, independently. Startup is
  // 3.6-6.6 s measured — a large share of the wait a person presses stop to end — and the first
  // version installed the stop handle only AFTER the question was written, so a stop during launch
  // was a silent no-op: the process went on starting, took the question and answered it.
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const answering = session.send('why is it pinned?');
  await flush();
  // Deliberately NO init: the child is still starting, which is the whole case.
  session.stop();

  const result = await answering;
  assert.strictEqual(result.ok, false, 'a stop during startup must end the turn');
  assert.strictEqual(result.ok === false ? result.stopped : undefined, true);
  assert.strictEqual(child.killed(), 1, 'the starting process must be killed, not left to run on');
  assert.strictEqual(child.written.length, 0, 'the question must never be written after a stop');
});
