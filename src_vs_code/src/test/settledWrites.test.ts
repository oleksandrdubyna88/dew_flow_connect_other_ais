import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { settledWrites } from '../settledWrites';

/**
 * The two rules that keep a tab from losing what somebody typed into it.
 *
 * <p>They shipped inside `rolesPanel.ts`, where nothing could reach them: driving them needed a
 * webview, and this suite has no extension host. Moving them into `settledWrites.ts` for the phrases
 * tab is what made them testable, and these are the tests that were owed.</p>
 *
 * <p>The timers are injected, so a test does not wait 300 ms to find out what a timer would have
 * done — it fires it.</p>
 */

interface Recorded {
  readonly applied: string[];
  readonly rendered: () => number;
  readonly reported: () => unknown[];
  readonly fire: () => void;
  readonly pending: () => number;
}

/** A writer with hand-driven timers, recording what it did. */
function harness(options: { readonly apply?: (command: string) => Promise<boolean>; readonly render?: () => Promise<void> } = {}) {
  const applied: string[] = [];
  const reported: unknown[] = [];
  let rendered = 0;
  const timers = new Map<number, () => void>();
  let next = 1;

  const writes = settledWrites<string>({
    apply: async (command) => {
      applied.push(command);

      return options.apply === undefined ? true : options.apply(command);
    },
    render: () => { rendered += 1; return options.render?.(); },
    report: (error) => { reported.push(error); },
    // A command beginning `type:` is somebody typing in a field: `type:<field>=<value>`. The key is
    // the FIELD alone — keying it by the whole command would make every keystroke its own field, and
    // the test would then prove nothing while appearing to.
    fieldOf: (command) => (command.startsWith('type:') ? command.slice('type:'.length).split('=')[0] : undefined),
    setTimer: (run) => {
      const id = next++;
      timers.set(id, run);

      return id;
    },
    clearTimer: (timer) => { timers.delete(timer as number); },
  });

  const recorded: Recorded = {
    applied,
    rendered: () => rendered,
    reported: () => reported,
    fire: () => {
      const due = [...timers.entries()];
      timers.clear();
      for (const [, run] of due) {
        run();
      }
    },
    pending: () => timers.size,
  };

  return { writes, recorded };
}

test('writes land one at a time, so an earlier keystroke cannot overwrite a later one', async () => {
  const order: string[] = [];
  // Made BEFORE anything is queued: capturing it inside `apply` would leave it undefined at the
  // moment the test releases it, and the test would then wait for itself forever.
  let release = (): void => { /* replaced below */ };
  const held = new Promise<void>((resolve) => { release = resolve; });
  const { writes } = harness({
    apply: async (command) => {
      order.push(`start ${command}`);
      if (command === 'first') {
        await held;
      }
      order.push(`end ${command}`);

      return false;
    },
  });

  void writes.queue('first');
  void writes.queue('second');
  await new Promise<void>((resolve) => { setImmediate(resolve); });
  assert.deepStrictEqual(order, ['start first'], 'the second write began while the first was still in flight');
  release();
  await writes.flush();

  assert.deepStrictEqual(order, ['start first', 'end first', 'start second', 'end second'],
    'two writes overlapped, so whichever resolved last wins and a field reverts under the person');
});

test('a write that fails is reported, and the next one still runs', async () => {
  const { writes, recorded } = harness({
    apply: async (command) => {
      if (command === 'bad') {
        throw new Error('the settings file is read-only');
      }

      return true;
    },
  });

  void writes.queue('bad');
  void writes.queue('good');
  await writes.flush();

  assert.equal(recorded.reported().length, 1, 'a failed save was swallowed');
  assert.deepStrictEqual(recorded.applied, ['bad', 'good'], 'one failure stopped every write after it');
});

test('a paint made BY the redraw of a command does not wait for the queue it is part of: no deadlock, and the typed text still lands after it', async () => {
  const later: { writes?: ReturnType<typeof harness>['writes']; painted?: Promise<void> | undefined } = {};
  const { writes, recorded } = harness({
    render: () => {
      // The redraw of the structural command is the paint: it asks to settle, and must not wait for the queue that is waiting for it.
      later.painted = later.writes?.settleForPaint();

      return later.painted ?? Promise.resolve();
    },
  });
  later.writes = writes;
  void writes.queue('type:text=typed before the press');

  await Promise.race([
    writes.queue('add'),
    new Promise<void>((_, rejected) => { setTimeout(() => { rejected(new Error('the paint waited for the queue that was waiting for it')); }, 1000); }),
  ]);
  await writes.flush();

  assert.equal(later.painted !== undefined, true, 'the redraw never ran');
  assert.deepStrictEqual(recorded.applied.slice().sort(), ['add', 'type:text=typed before the press']);
});
