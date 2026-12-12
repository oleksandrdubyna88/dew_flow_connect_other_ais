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
const STEP = JSON.stringify({ event: 'step_update', step_update: { step_index: 0 } });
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

test('a turn is exactly one NDJSON line, in the schema the CLI actually accepts', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering } = await asking(session, child, 'why is it pinned?');
  child.say(STEP);
  child.say(ok('because a worktree is cheap'));

  assert.deepStrictEqual(await answering, { ok: true, answer: 'because a worktree is cheap' });
  assert.strictEqual(child.written.length, 1, 'a turn wrote more than one line');
  // The shape came out of the binary's own refusal: `stream input message is missing the "event"
  // field`. `type:` was the first guess and it was wrong.
  assert.deepStrictEqual(JSON.parse(child.written[0]!), {
    event: 'user',
    message: { role: 'user', content: 'why is it pinned?' },
  });
});

test('a second turn is answered by the same process', async () => {
  // The regression test a REJECTED finding earned. A reviewer called `--mode plan` Blocking on the
  // claim that a planning mode is a single-prompt batch which exits after one turn; three measured
  // turns down one pipe said otherwise. A CLI upgrade could still make the reviewer right, and this
  // is what would notice.
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering: first } = await asking(session, child, 'one');
  child.say(ok('answer one'));
  await first;

  const second = session.send('two');
  await flush();
  child.say(ok('answer two'));

  assert.deepStrictEqual(await second, { ok: true, answer: 'answer two' });
  assert.strictEqual(child.written.length, 2);
  assert.strictEqual(session.running, true, 'the process did not survive its first turn');
});

test('one launch, however many turns', async () => {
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

  const { answering: first } = await asking(session, child, 'one');
  child.say(ok('a'));
  await first;
  const second = session.send('two');
  await flush();
  child.say(ok('b'));
  await second;

  assert.strictEqual(launches, 1, 'the startup cost was paid twice');
});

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

test('an ERROR result is an error, not an empty answer', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering } = await asking(session, child, 'hello');
  child.say(JSON.stringify({ event: 'result', result: { status: 'ERROR', response: '', error: 'the model refused' } }));

  // A page showing nothing would look like a model with nothing to say.
  assert.deepStrictEqual(await answering, { ok: false, failure: 'the model refused' });
});

test('a line that is not JSON is skipped rather than fatal', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  child.say('a CLI may log wherever it pleases');
  const { answering } = await asking(session, child, 'hello');
  child.say('[warn] and it does');
  child.say(ok('still fine'));

  assert.deepStrictEqual(await answering, { ok: true, answer: 'still fine' });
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

test('a process that exits mid-turn fails that turn and says what it left behind', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering } = await asking(session, child, 'hello');
  child.setStderr('out of tokens');
  child.exit();

  const result = await answering as { ok: boolean; failure?: string };
  assert.strictEqual(result.ok, false);
  assert.match(result.failure ?? '', /out of tokens/);
});

test('the next turn after a death starts a new process rather than writing into a closed pipe', async () => {
  let launches = 0;
  let current = fakeChild();
  const session = new CliChatSession(
    () => {
      launches += 1;

      return current.handle;
    },
    BUDGETS,
    fakeTimers(),
  );

  const { answering: first } = await asking(session, current, 'one');
  current.exit();
  await first;

  current = fakeChild();
  const second = session.send('two');
  current.say(INIT);
  await flush();
  current.say(ok('back again'));

  // The dead process took the first question with it, so this answer says the thread restarted.
  assert.deepStrictEqual(await second, { ok: true, answer: 'back again', contextLost: true });
  assert.strictEqual(launches, 2, 'the dead process was asked a second question');
});

test('a launch that fails at all is a sentence, not a rejection', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const answering = session.send('hello');
  await flush();
  child.fail('spawn agy ENOENT');

  const result = await answering as { ok: boolean; failure?: string };
  assert.strictEqual(result.ok, false);
  assert.match(result.failure ?? '', /ENOENT/);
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

test('disposing twice is not an error', () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  session.dispose();

  assert.doesNotThrow(() => session.dispose());
});

/* ------------------------------------------------------------------------------------------------
 * What the plan round of story 1.3 asked for. Seven findings accepted, five rejected; these are the
 * seven, as assertions.
 * ---------------------------------------------------------------------------------------------- */

test('an answer from a process that never heard the earlier turns says so', async () => {
  // A vendor CLI that died takes the conversation with it. The session cannot prevent that; what it
  // must not do is hide it, or the next answer reads as a model being obtuse rather than as a
  // conversation that restarted. (gemini, the plan round.)
  let current = fakeChild();
  const session = new CliChatSession(() => current.handle, BUDGETS, fakeTimers());

  const { answering: first } = await asking(session, current, 'one');
  current.say(ok('answer one'));
  assert.deepStrictEqual(await first, { ok: true, answer: 'answer one' });

  current.exit();
  current = fakeChild();
  const second = session.send('two');
  current.say(INIT);
  await flush();
  current.say(ok('answer two'));

  assert.deepStrictEqual(await second, { ok: true, answer: 'answer two', contextLost: true });
});

test('a first answer is never reported as having lost a context', async () => {
  // Nothing was there to lose. Saying so would be noise where the real news is elsewhere.
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering } = await asking(session, child, 'one');
  child.say(ok('answer one'));

  assert.deepStrictEqual(await answering, { ok: true, answer: 'answer one' });
});

test('the loss is reported once, not for ever after', async () => {
  let current = fakeChild();
  const session = new CliChatSession(() => current.handle, BUDGETS, fakeTimers());
  const { answering: first } = await asking(session, current, 'one');
  current.say(ok('a'));
  await first;
  current.exit();

  current = fakeChild();
  const second = session.send('two');
  current.say(INIT);
  await flush();
  current.say(ok('b'));
  await second;

  const third = session.send('three');
  await flush();
  current.say(ok('c'));

  assert.deepStrictEqual(await third, { ok: true, answer: 'c' }, 'the restart was announced twice');
});

test('only the startup budget is armed before a turn is written', async () => {
  // The two budgets are separate and never run together: one guards reaching `init`, the other
  // guards being answered. A reviewer feared they overlapped and that a turn budget could fire
  // during startup; this is the assertion that they do not. (local, the plan round.)
  const child = fakeChild();
  const timers = fakeTimers();
  const session = new CliChatSession(() => child.handle, BUDGETS, timers);

  void session.send('hello');
  await flush();
  assert.strictEqual(timers.armed(), 1, 'more than one budget was armed at once');

  child.say(INIT);
  await flush();
  assert.strictEqual(timers.armed(), 1, 'the startup budget outlived the start');
});

test('a turn queued behind a killed one starts a new process rather than a dead pipe', async () => {
  let current = fakeChild();
  const timers = fakeTimers();
  const session = new CliChatSession(() => current.handle, BUDGETS, timers);

  const { answering: first } = await asking(session, current, 'one');
  current.say(ok('answer one'));
  await first;

  const second = session.send('two');
  await flush();
  timers.expire();
  await second;

  current = fakeChild();
  const third = session.send('three');
  current.say(INIT);
  await flush();
  current.say(ok('from the new one'));

  // The killed process took the conversation with it, so this answer is honest about that too.
  assert.deepStrictEqual(await third, { ok: true, answer: 'from the new one', contextLost: true });
});

test('a turn queued behind a disposal is answered rather than left hanging', async () => {
  // Every send must settle. A queued turn that never resolves leaves the page disabled for ever,
  // which is worse than a refusal. (codex, the plan round.)
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering: first } = await asking(session, child, 'one');
  const second = session.send('two');
  session.dispose();

  const a = await first as { ok: boolean };
  const b = await second as { ok: boolean };
  assert.strictEqual(a.ok, false);
  assert.strictEqual(b.ok, false);
});

test('a result with a status nobody knows is a failure that names it', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering } = await asking(session, child, 'hello');
  child.say(JSON.stringify({ event: 'result', result: { status: 'CANCELLED', response: '', error: '' } }));

  const result = await answering as { ok: boolean; failure?: string };
  assert.strictEqual(result.ok, false);
  assert.match(result.failure ?? '', /CANCELLED/);
});

test('a process that dies before init says what it left on stderr', async () => {
  // "Not installed" and "installed, and refusing your sign-in" are different problems, and the
  // sentence has to tell them apart. (local, the plan round.)
  const child = fakeChild();
  const timers = fakeTimers();
  const session = new CliChatSession(() => child.handle, BUDGETS, timers);

  const answering = session.send('hello');
  await flush();
  child.setStderr('IneligibleTierError: this client is no longer supported');
  timers.expire();

  const result = await answering as { ok: boolean; failure?: string };
  assert.strictEqual(result.ok, false);
  assert.match(result.failure ?? '', /IneligibleTierError/);
});

/* ------------------------------------------------------------------------------------------------
 * The code round of story 1.3. Seventeen findings accepted; these are the three that were defects
 * rather than wording, and each fails against the version reviewed.
 * ---------------------------------------------------------------------------------------------- */

test('a launcher that throws is a failure, not a rejection', async () => {
  // `send` promises never to reject. The launcher is injected - somebody else's code - and node
  // refuses a `.cmd` without a shell with a synchronous EINVAL, so this is not hypothetical.
  // (Four reviewers, one finding.)
  const session = new CliChatSession(
    () => {
      throw new Error('spawn EINVAL');
    },
    BUDGETS,
    fakeTimers(),
  );

  const result = await session.send('hello') as { ok: boolean; failure?: string };

  assert.strictEqual(result.ok, false);
  assert.match(result.failure ?? '', /EINVAL/);
});

test('closing the tab during a start settles the wait at once, not in thirty seconds', async () => {
  // dispose() cancelled the process but never the START, so a caller waited the whole startup budget
  // for an answer nobody was going to read. (codex, the code round, twice.)
  const child = fakeChild();
  const timers = fakeTimers();
  const session = new CliChatSession(() => child.handle, BUDGETS, timers);

  const answering = session.send('hello');
  await flush();
  session.dispose();

  const result = await answering as { ok: boolean; failure?: string };
  assert.strictEqual(result.ok, false);
  assert.match(result.failure ?? '', /closed/);
  assert.strictEqual(timers.armed(), 0, 'the startup budget was left running after the close');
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

test('a process that ends saying nothing does not end a sentence with a colon', async () => {
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering } = await asking(session, child, 'hello');
  child.exit();

  const result = await answering as { ok: boolean; failure?: string };
  assert.strictEqual(result.ok, false);
  assert.doesNotMatch(result.failure ?? '', /ended: *($|\.)/, 'the failure ends in a bare colon');
  assert.match(result.failure ?? '', /unexpectedly/);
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

test('a turn stopped on a vendor that keeps the conversation says the next question re-sends it', async () => {
  // The trap this plan is really about. `claude` and `agy` hold the conversation IN the process, so
  // the kill that stops the turn takes the memory with it. The caller must be TOLD, because it is
  // the caller that carries the transcript into the next turn.
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering } = await asking(session, child, 'why is it pinned?');
  session.stop();

  const result = await answering;
  assert.strictEqual(result.ok, false);
  assert.strictEqual(
    result.ok === false ? result.contextLost : undefined,
    true,
    'a persistent vendor loses the conversation with the process; the caller carries it or it is gone',
  );
  assert.strictEqual(
    result.ok === false ? result.stopped : undefined,
    true,
    'the caller has to tell a stop from a crash: one is the person, the other is a defect',
  );
});

test('the turn after a stop is answered by a new process', async () => {
  const first = fakeChild();
  const second = fakeChild();
  let handed = 0;
  const session = new CliChatSession(
    () => {
      handed += 1;

      return handed === 1 ? first.handle : second.handle;
    },
    BUDGETS,
    fakeTimers(),
  );

  const { answering } = await asking(session, first, 'one');
  session.stop();
  await answering;

  const next = session.send('two');
  await flush();
  second.say(INIT);
  await flush();
  second.say(ok('answer two'));

  assert.deepStrictEqual(
    await next,
    { ok: true, answer: 'answer two', contextLost: true },
    'the next turn must work, and must still say the process answering it never heard the first',
  );
  assert.strictEqual(handed, 2, 'a stop must not leave the session unable to start again');
});

test('a stop with nothing running kills nothing', async () => {
  // A stop can arrive late — a queued bridge message, a second press, a keybinding while the turn
  // has just landed. Killing a healthy idle process for it would cost the conversation for nothing.
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  session.stop();
  assert.strictEqual(child.killed(), 0, 'nothing was running, so nothing should have been killed');

  const { answering } = await asking(session, child, 'one');
  child.say(ok('answer one'));
  await answering;

  session.stop();
  assert.strictEqual(child.killed(), 0, 'the turn had already finished; a late stop must be a no-op');
});

test('a stop that arrives after the next turn has started does not stop that one', async () => {
  // The guarantee the plan states as "a double press cannot stop the NEXT turn". The page disables
  // its button, but a keybinding does not go through the button and a bridge message can be late.
  const child = fakeChild();
  const session = new CliChatSession(() => child.handle, BUDGETS, fakeTimers());

  const { answering: one } = await asking(session, child, 'one');
  child.say(ok('answer one'));
  await one;

  const { answering: two } = await asking(session, child, 'two');
  session.stop();
  const result = await two;

  assert.strictEqual(result.ok, false, 'this stop names the turn that IS running, and stops it');
  assert.strictEqual(child.killed(), 1, 'exactly one kill, for the turn that was actually running');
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

test('a stop during startup does not leave the next question waiting on the dead one', async () => {
  const first = fakeChild();
  const second = fakeChild();
  let handed = 0;
  const session = new CliChatSession(
    () => {
      handed += 1;

      return handed === 1 ? first.handle : second.handle;
    },
    BUDGETS,
    fakeTimers(),
  );

  const stopped = session.send('one');
  await flush();
  session.stop();
  await stopped;

  const next = session.send('two');
  await flush();
  second.say(INIT);
  await flush();
  second.say(ok('answer two'));

  assert.strictEqual((await next).ok, true, 'the session must still answer after a stop during startup');
  assert.strictEqual(handed, 2, 'the next question must start its own process');
});
