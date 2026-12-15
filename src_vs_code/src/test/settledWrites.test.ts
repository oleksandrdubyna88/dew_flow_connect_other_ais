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

test('a field somebody is typing in is stored once, when they stop — not once per keystroke', async () => {
  const { writes, recorded } = harness();

  for (const value of ['d', 'de', 'dep', 'depl', 'deplo', 'deploy']) {
    void writes.queue(`type:text=${value}`);
  }

  assert.deepStrictEqual(recorded.applied, [], 'a keystroke was stored while the person was still typing');
  recorded.fire();
  await writes.flush();
  assert.deepStrictEqual(recorded.applied, ['type:text=deploy'],
    'six keystrokes were six writes, and each one is a configuration change every window reacts to');
});

test('two fields both survive — the settling is keyed by field, not by the last thing typed', async () => {
  const { writes, recorded } = harness();

  void writes.queue('type:name=Ship');
  void writes.queue('type:text=make a pr');
  recorded.fire();
  await writes.flush();

  assert.deepStrictEqual(recorded.applied.sort(), ['type:name=Ship', 'type:text=make a pr'],
    'typing in one field and then another stored only one of them');
});

test('a structural command stores what is still settling first, in the order it was typed', async () => {
  const { writes, recorded } = harness();

  void writes.queue('type:name=Ship');
  void writes.queue('type:text=deploy');
  void writes.queue('remove');
  await writes.flush();

  assert.deepStrictEqual(recorded.applied, ['type:name=Ship', 'type:text=deploy', 'remove'],
    'a redraw replaced a half-typed field with what the file still said');
  assert.equal(recorded.pending(), 0, 'a timer was left to fire after the command it belonged before');
});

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

test('closing the tab stores what was still settling, rather than dropping it', async () => {
  const { writes, recorded } = harness();

  void writes.queue('type:text=half a sentence');
  await writes.flush();

  assert.deepStrictEqual(recorded.applied, ['type:text=half a sentence'],
    'text somebody typed was lost because they closed the tab before it settled');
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

test('the page is redrawn only when the command asked for it', async () => {
  const { writes, recorded } = harness({ apply: async (command) => command === 'add' });

  void writes.queue('type:text=typing');
  recorded.fire();
  await writes.flush();
  assert.equal(recorded.rendered(), 0, 'typing redrew the page, which moves the caret out of the box');

  void writes.queue('add');
  await writes.flush();
  assert.equal(recorded.rendered(), 1, 'adding a row did not redraw the list it changed');
});

test('a redraw that reads from disk finishes before the next write begins', async () => {
  // rolesPanel's render is asynchronous — it reads prompt files. Extracting this module typed
  // `render` as synchronous, so the chain stopped awaiting it and a later write could run while a
  // redraw was still reading. (Code round 2026-09-14, gemini, Major.)
  const order: string[] = [];
  let finish = (): void => { /* replaced below */ };
  const drawing = new Promise<void>((resolve) => { finish = resolve; });
  const { writes } = harness({
    apply: async (command) => { order.push(`apply ${command}`); return command === 'add'; },
    render: async () => { order.push('render start'); await drawing; order.push('render end'); },
  });

  void writes.queue('add');
  await new Promise<void>((resolve) => { setImmediate(resolve); });
  void writes.queue('remove');
  await new Promise<void>((resolve) => { setImmediate(resolve); });
  assert.ok(!order.includes('apply remove'), 'a write began while the redraw before it was still reading');
  finish();
  await writes.flush();

  assert.deepStrictEqual(order, ['apply add', 'render start', 'render end', 'apply remove'],
    'the redraw and the write after it overlapped');
});

// ---- When a write is DONE (research/PLAN_busy_marks_on_every_webview.md §4.4, E3) ----
// The roles and commands tabs show a busy mark for a structural change, held until that change has been applied and
// the tab redrawn. `queue` used to answer nothing, so the host could not know when that was.

test('a structural command answers when IT has been applied and the tab redrawn', async () => {
  let finishRender: () => void = () => undefined;
  const { writes, recorded } = harness({ render: () => new Promise<void>((done) => { finishRender = done; }) });
  let landed = false;

  const done = writes.queue('add').then(() => { landed = true; });
  await new Promise((resolve) => { setImmediate(resolve); });
  assert.deepStrictEqual(recorded.applied, ['add']);
  assert.equal(landed, false, 'applied is not done: the redraw is still reading');
  finishRender();
  await done;
  assert.equal(landed, true);
});

test('a write that fails still answers — reported, never left hanging', async () => {
  const { writes, recorded } = harness({ apply: () => Promise.reject(new Error('the settings file is read-only')) });

  await writes.queue('remove');

  assert.match(String(recorded.reported()[0]), /read-only/u, 'the failure is said');
});

test('a typed field answers when the write that carries it lands, even after later keystrokes replaced it', async () => {
  const { writes, recorded } = harness();
  let first = false;
  let last = false;

  void writes.queue('type:text=d').then(() => { first = true; });
  const carried = writes.queue('type:text=deploy').then(() => { last = true; });
  await new Promise((resolve) => { setImmediate(resolve); });
  assert.equal(first, false, 'nothing is written while the person is typing');
  recorded.fire();
  await carried;

  assert.deepStrictEqual(recorded.applied, ['type:text=deploy'], 'still one write for the field');
  assert.equal(first, true, 'the earlier keystroke landed with the write that replaced it');
  assert.equal(last, true);
});

test('a structural command drains what is settling, and answers after its own write, not theirs', async () => {
  const { writes, recorded } = harness();
  void writes.queue('type:text=deploy');

  await writes.queue('add');

  assert.deepStrictEqual(recorded.applied, ['type:text=deploy', 'add'], 'the typing is stored first, in order');
});

test('a paint settles what is typed and waits for it, so the settings it then reads hold the typed text', async () => {
  const { writes, recorded } = harness();
  void writes.queue('type:text=typed so far');
  assert.deepStrictEqual(recorded.applied, [], 'the write was not supposed to have landed yet');

  await writes.settleForPaint();

  assert.deepStrictEqual(recorded.applied, ['type:text=typed so far'], 'a paint went on to read the settings with a typed field still waiting for its timer');
  assert.equal(recorded.pending(), 0, 'the timer of the settled field was left running');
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

test('B a paint that is not the queue\'s own redraw waits for the writes even while a command awaits its redraw', async () => {
  let open: () => void = () => undefined;
  const gate = new Promise<void>((resolve) => { open = resolve; });
  const { writes, recorded } = harness({ render: () => gate });
  const added = writes.queue('add');
  await new Promise((wake) => setImmediate(wake));
  void writes.queue('type:text=newer');
  let done = false;

  const paint = writes.settleForPaint().then(() => { done = true; });
  await new Promise((wake) => setTimeout(wake, 20));

  assert.equal(done, false, 'an unrelated paint went on to read the settings while a typed field was still to be written');
  assert.deepStrictEqual(recorded.applied, ['add']);
  open();
  await paint;
  await added;
  assert.deepStrictEqual(recorded.applied, ['add', 'type:text=newer']);
});
