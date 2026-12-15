import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { REPAINT_HOLD_MS, withholdsRepaint } from '../panelView';
import { SurfaceSlot, type SurfaceView } from '../surfaceSlot';
import { ANSWER_WAIT_MS, BUSY_RETRY_MS, TYPING_QUIET_MS, UNANSWERED_RETRY_MS } from '../typingHold';
import { PageClock } from './panelPageHarness';

/**
 * The hold that follows the typing, and the question before a paint (`research/PLAN_typing_keeps_the_text.md`, points 1 and 3): the pure rule, and the
 * slot on a clock the test moves.
 */

test('the pure rule: an old focus plus a recent key withholds; two quiet seconds release it; a focus nobody types in releases at half a minute', () => {
  const since = 1_000;
  const old = since + REPAINT_HOLD_MS + 5_000;

  assert.equal(withholdsRepaint(since, old, old - 100), true, 'a key 100 ms ago, in a focus older than the cap, must hold');
  assert.equal(withholdsRepaint(since, old, old - TYPING_QUIET_MS + 1), true);
  assert.equal(withholdsRepaint(since, old, old - TYPING_QUIET_MS), false, 'two quiet seconds release the hold');
  assert.equal(withholdsRepaint(since, since + REPAINT_HOLD_MS - 1, 0), true);
  assert.equal(withholdsRepaint(since, since + REPAINT_HOLD_MS, 0), false, 'focus without typing is released at the cap, as before');
  assert.equal(withholdsRepaint(0, old, old - 100), false, 'nobody is editing: nothing to hold');
});

interface RigView extends SurfaceView {
  visible: boolean;
  readonly writes: string[];
  readonly posted: Record<string, unknown>[];
}

function view(): RigView {
  const writes: string[] = [];
  const posted: Record<string, unknown>[] = [];

  return {
    visible: true,
    writes,
    posted,
    webview: {
      set html(value: string) { writes.push(value); },
      get html(): string { return writes.at(-1) ?? ''; },
      postMessage: (message: unknown): Thenable<boolean> => { posted.push(message as Record<string, unknown>); return Promise.resolve(true); },
    },
  };
}

/** A slot on a clock, with the times it was told "you may paint" recorded. */
function rig() {
  const clock = new PageClock();
  clock.advance(1_000);
  const cleared: number[] = [];
  const slot = new SurfaceSlot<RigView>(() => clock.time, {
    timers: { set: (run, ms) => clock.setTimeout(run, ms), clear: (timer) => { clock.clearTimeout(timer as number); } },
    onCleared: () => { cleared.push(clock.time); },
  });
  const held = view();
  slot.attach(held);
  slot.paint('first', () => 'first');

  return { clock, slot, held, cleared, questions: () => held.posted.filter((one) => one['type'] === 'mayRepaint') };
}

/** Focus gained, half a minute passes, and a key is pressed: the case of the report. */
function typingAfterALongFocus() {
  const it = rig();
  it.slot.edited(true, 'chatPresets|p1|prompt|text', 0, 0);
  it.clock.advance(REPAINT_HOLD_MS + 1_000);
  it.slot.typed('chatPresets|p1|prompt|text', 5, 5);

  return it;
}

test('a paint waits while the last key is younger than the quiet time, whatever the age of the focus, and asks the page after it', () => {
  const { clock, slot, held, questions } = typingAfterALongFocus();

  assert.equal(slot.paint('second', () => 'second'), 'patch');
  clock.advance(TYPING_QUIET_MS - 1);
  assert.equal(slot.paint('second', () => 'second'), 'patch');
  assert.deepEqual(questions(), [], 'a page somebody is typing in must not be asked anything');

  clock.advance(1);
  assert.equal(slot.paint('second', () => 'second'), 'patch', 'asked, not painted');
  assert.deepEqual(questions(), [{ type: 'mayRepaint', n: 1 }]);
  assert.deepEqual(held.writes, ['first']);
});

test('a page that says busy is asked again; one that says clear is painted — once, and only after it said so', () => {
  const { clock, slot, held, cleared, questions } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  slot.paint('second', () => 'second');

  slot.answered(1, true);
  assert.deepEqual(cleared, [], 'busy is not an answer to paint on');
  clock.advance(BUSY_RETRY_MS);
  assert.deepEqual(questions().map((one) => one['n']), [1, 2], 'a busy page is asked again soon');

  slot.answered(2, false);
  assert.equal(cleared.length, 1, 'clear tells the host to render again');
  assert.equal(slot.paint('second', () => 'second'), 'painted');
  assert.deepEqual(held.writes, ['first', 'second']);

  slot.edited(true, 'chatPresets|p1|prompt|text', 0, 0);
  slot.typed('chatPresets|p1|prompt|text', 6, 6);
  clock.advance(TYPING_QUIET_MS);
  assert.equal(slot.paint('third', () => 'third'), 'patch', 'one clearance allows one paint');
});

test('a slow page that is on screen is never painted over: the document is kept and the page is asked again, after longer each time', () => {
  const { clock, slot, held, questions } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  slot.paint('second', () => 'second');

  const asks: number[] = [clock.time];
  for (let round = 0; round < UNANSWERED_RETRY_MS.length + 2; round += 1) {
    clock.advance(ANSWER_WAIT_MS + (UNANSWERED_RETRY_MS[Math.min(round, UNANSWERED_RETRY_MS.length - 1)] ?? 0));
    asks.push(clock.time);
    assert.equal(slot.paint('second', () => 'second'), 'patch', 'a page that does not answer is slow, not gone');
  }

  assert.deepEqual(held.writes, ['first']);
  assert.ok(questions().length >= UNANSWERED_RETRY_MS.length, `the page was asked ${questions().length} times`);
  const gaps = questions().length;
  clock.advance(60_000);
  assert.ok(questions().length - gaps <= 8, 'the back-off is bounded, so a minute of silence is a few questions, not a flood');
});

test('a page somebody typed in that went out of sight while it was asked is NOT painted: its flush may not have reached the host', () => {
  const { clock, slot, held } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  slot.paint('second', () => 'second');
  held.visible = false;

  clock.advance(ANSWER_WAIT_MS * 20);

  assert.equal(slot.paint('second', () => 'second'), 'patch', 'a hidden document that was typed in was replaced before the page flushed');
  assert.deepEqual(held.writes, ['first']);
});

test('a hidden page with no focused control is painted as before, and is not asked', () => {
  const it = rig();
  it.clock.advance(REPAINT_HOLD_MS + 1_000);
  it.held.visible = false;

  assert.equal(it.slot.paint('second', () => 'second'), 'painted');
  assert.deepEqual(it.questions(), []);
});

test('a hidden page with a focused control is not painted even before its first typing report arrives', () => {
  const it = rig();
  it.slot.edited(true, 'chatPresets|p1|prompt|text', 0, 0);
  it.clock.advance(REPAINT_HOLD_MS + 1_000);
  it.held.visible = false;

  assert.equal(it.slot.paint('second', () => 'second'), 'patch', 'the report of the last key had not arrived, and the hidden document was replaced');
  it.slot.edited(false, '', 0, 0);
  assert.equal(it.slot.paint('second', () => 'second'), 'painted', 'the focus ended: nothing waits for the page any more');
  assert.deepEqual(it.questions(), []);
});

test('late flush: hidden during a render, the page then reports its last key and leaves the box: the paint lands then, not before', () => {
  const { clock, slot, held, cleared } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  held.visible = false;
  assert.equal(slot.paint('second', () => 'second'), 'patch');

  slot.typed('chatPresets|p1|prompt|text', 12, 12);
  assert.equal(slot.paint('second', () => 'second'), 'patch', 'the flush brought a key and the hidden document was still painted over');
  slot.edited(false, '', 0, 0);

  assert.equal(slot.paint('second', () => 'second'), 'painted', 'the page has left the box and flushed: nothing is typed in it now');
  assert.deepEqual(cleared, []);
});

test('hidden and shown again: the paint comes then, through the normal question', () => {
  const { clock, slot, held, questions } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  held.visible = false;
  assert.equal(slot.paint('second', () => 'second'), 'patch');
  clock.advance(60_000);
  assert.deepEqual(questions(), [], 'a hidden page was asked');

  held.visible = true;

  assert.equal(slot.paint('second', () => 'second'), 'patch', 'asked, not painted');
  assert.deepEqual(questions().map((one) => one['n']), [1]);
  slot.answered(1, false);
  assert.equal(slot.paint('second', () => 'second'), 'painted');
});

test('a discarded document: the new one is painted at once, not held behind the old typing state', () => {
  const { clock, slot, held } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  held.visible = false;
  assert.equal(slot.paint('second', () => 'second'), 'patch');

  slot.detach(held);
  const fresh = view();
  slot.attach(fresh);

  assert.equal(slot.paint('second', () => 'second'), 'painted');
  assert.deepEqual(fresh.writes, ['second']);
});

test('the answer to an older question says nothing about the page now', () => {
  const { clock, slot, cleared, questions } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  slot.paint('second', () => 'second');
  slot.answered(1, true);
  clock.advance(BUSY_RETRY_MS);
  assert.equal(questions().length, 2);

  slot.answered(1, false);

  assert.deepEqual(cleared, [], 'question 1 was answered already; the clear that came after question 2 was asked is not its answer');
  slot.answered(99, false);
  assert.deepEqual(cleared, []);
});

test('letting go of the view, replacing it, or leaving the box cancels every question and wait', () => {
  for (const end of ['detach', 'attach', 'blur'] as const) {
    const { clock, slot, held, cleared, questions } = typingAfterALongFocus();
    clock.advance(TYPING_QUIET_MS);
    slot.paint('second', () => 'second');
    slot.answered(1, true);

    if (end === 'detach') { slot.detach(held); } else if (end === 'attach') { slot.attach(view()); } else { slot.edited(false, '', 0, 0); }
    clock.advance(120_000);

    assert.equal(questions().length, 1, `${end}: a question was asked after the page was let go of`);
    assert.deepEqual(cleared, [], `${end}: a cancelled question cleared`);
  }
});

test('a key pressed while the host awaits the flush takes the clearance back: the paint waits, and the page is asked again', () => {
  const { clock, slot, held, questions } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  slot.paint('second', () => 'second');
  slot.answered(1, false);

  slot.typed('chatPresets|p1|prompt|text', 9, 9);

  assert.equal(slot.paint('second', () => 'second'), 'patch', 'the page said clear, and then a key was pressed');
  clock.advance(TYPING_QUIET_MS);
  assert.equal(slot.paint('second', () => 'second'), 'patch');
  assert.deepEqual(held.writes, ['first']);
  assert.equal(questions().length, 2, 'after the quiet time the page is asked afresh');
});

test('a refused typed write keeps the person\'s text held until focus leaves or a write of that box is stored', () => {
  const { clock, slot, held } = typingAfterALongFocus();
  slot.refused('rounds|codex||');
  clock.advance(REPAINT_HOLD_MS * 2);
  assert.equal(slot.paint('second', () => 'second'), 'patch', 'a refused write and the quiet time must not paint over the words');

  slot.stored('rounds|other||');
  assert.equal(slot.paint('second', () => 'second'), 'patch', 'a write of another box stores nothing of this one');
  slot.stored('rounds|codex||');
  // The release is looked at at once: the page, which was typed in, is asked, and says clear.
  slot.answered(1, false);
  assert.equal(slot.paint('second', () => 'second'), 'painted');
  assert.equal(held.writes.length, 2);

  slot.edited(true, 'x|||', 0, 0);
  slot.refused('rounds|codex||');
  slot.edited(false, '', 0, 0);
  assert.equal(slot.paint('third', () => 'third'), 'painted', 'leaving the box ends the hold');
});

test('the caret comes back with its direction and its scroll when the page reported them', () => {
  const { slot } = rig();

  slot.typed('chatPresets|p1|prompt|text', 4, 9, { direction: 'backward', scroll: 120 });

  assert.deepEqual(slot.focus(), { id: 'chatPresets|p1|prompt|text', start: 4, end: 9, direction: 'backward', scroll: 120 });
});

// ---------- one rule for "held" and "ask" (the code review's A1 to A5) ----------

test('A1 typed inside the focus cap: the paint that was held still comes, once the focus cap has run out, with nobody to prod it', () => {
  const clock = new PageClock();
  clock.advance(1_000);
  const painted: number[] = [];
  const answeredUpTo = { n: 0 };
  const held = view();
  const slot: SurfaceSlot<RigView> = new SurfaceSlot<RigView>(() => clock.time, {
    timers: { set: (run, ms) => clock.setTimeout(run, ms), clear: (timer) => { clock.clearTimeout(timer as number); } },
    onCleared: () => { if (slotOf().paint('second', () => 'second') === 'painted') { painted.push(clock.time); } },
  });
  const slotOf = (): SurfaceSlot<RigView> => slot;
  slot.attach(held);
  slot.paint('first', () => 'first');
  const focused = clock.time;
  slot.edited(true, 'chatPresets|p1|prompt|text', 0, 0);
  clock.advance(5_000);
  slot.typed('chatPresets|p1|prompt|text', 5, 5);
  assert.equal(slot.paint('second', () => 'second'), 'patch');

  for (let second = 0; second < 60 && painted.length === 0; second += 1) {
    clock.advance(1_000);
    const asked = held.posted.filter((one) => one['type'] === 'mayRepaint');
    const last = asked.at(-1);
    if (last !== undefined && last['n'] !== answeredUpTo.n) {
      answeredUpTo.n = last['n'] as number;
      slot.answered(answeredUpTo.n, false);
    }
  }

  assert.equal(painted.length, 1, 'the paint was held by the focus cap after the page said clear, and nothing was left to bring it');
  assert.ok((painted[0] ?? 0) - focused >= REPAINT_HOLD_MS, 'painted before the focus cap ran out');
  assert.ok((painted[0] ?? 0) - focused <= REPAINT_HOLD_MS + 3_000, `painted ${((painted[0] ?? 0) - focused)} ms after the focus, long after the cap`);
});
test('A1 a focus nobody typed in is painted at its cap too, without a question', () => {
  const { clock, slot, held, cleared } = rig();
  slot.edited(true, 'chatPresets|p1|prompt|text', 0, 0);
  assert.equal(slot.paint('second', () => 'second'), 'patch');

  clock.advance(REPAINT_HOLD_MS);

  assert.equal(cleared.length, 1, 'a held paint of a focus nobody typed in never came');
  assert.equal(slot.paint('second', () => 'second'), 'painted');
  assert.deepEqual(held.posted.filter((one) => one['type'] === 'mayRepaint'), [], 'nobody typed here: the page has nothing to say');
});

test('A2 a key pressed while a question is out takes the question back: a late clear paints nothing', () => {
  const { clock, slot, held, cleared } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  slot.paint('second', () => 'second');
  slot.typed('chatPresets|p1|prompt|text', 9, 9);

  slot.answered(1, false);

  assert.deepEqual(cleared, [], 'a clear that was given before the key came was taken for one after it');
  assert.equal(slot.paint('second', () => 'second'), 'patch', 'a later render painted without asking');
  assert.deepEqual(held.writes, ['first']);
});

test('A3 a clearance is given only while nothing holds, and does not survive into the next hold', () => {
  const { clock, slot, held, cleared } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  slot.paint('second', () => 'second');
  slot.refused('rounds|codex||');
  slot.answered(1, false);
  assert.deepEqual(cleared, [], 'a page was cleared while a refused write holds');
  slot.stored('rounds|codex||');
  clock.advance(TYPING_QUIET_MS);
  slot.typed('chatPresets|p1|prompt|text', 3, 3);

  assert.equal(slot.paint('second', () => 'second'), 'patch', 'an old clearance painted into a new hold');
  assert.deepEqual(held.writes, ['first']);
});

test('A4 while a refused typed write holds nothing is asked and nothing is armed; the release renders', () => {
  const { clock, slot, held, cleared } = typingAfterALongFocus();
  assert.equal(slot.paint('second', () => 'second'), 'patch');
  slot.refused('rounds|codex||');

  clock.advance(120_000);

  assert.deepEqual(held.posted.filter((one) => one['type'] === 'mayRepaint'), [], 'the page was asked while the refused words were held');
  assert.deepEqual(cleared, []);
  assert.equal(slot.paint('second', () => 'second'), 'patch');

  slot.stored('rounds|codex||');
  clock.advance(TYPING_QUIET_MS);
  assert.ok(held.posted.some((one) => one['type'] === 'mayRepaint') || cleared.length > 0, 'the release of the hold brought nothing: the outside edit stays invisible until blur');
});

test('A5 no question in the middle of typing: keys every half second for twenty seconds ask nothing', () => {
  const { clock, slot, held, cleared } = typingAfterALongFocus();
  assert.equal(slot.paint('second', () => 'second'), 'patch');

  for (let key = 0; key < 40; key += 1) {
    clock.advance(500);
    slot.typed('chatPresets|p1|prompt|text', key, key);
    slot.paint('second', () => 'second');
  }

  assert.deepEqual(held.posted.filter((one) => one['type'] === 'mayRepaint'), [], 'the page was asked "may I repaint?" while a person was typing');
  assert.deepEqual(cleared, []);
  assert.deepEqual(held.writes, ['first']);
});

test('A6 the page is back to what is painted: nothing is wanted any more, so the question and its timers are dropped', () => {
  const { clock, slot, held, cleared, questions } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  slot.paint('second', () => 'second');
  assert.equal(questions().length, 1);

  assert.equal(slot.paint('first', () => 'first'), 'patch', 'what is drawn is what is wanted');
  slot.answered(1, false);
  clock.advance(60_000);

  assert.equal(questions().length, 1, 'a question went on being asked after nothing was wanted');
  assert.deepEqual(cleared, [], 'a late answer made the host render for nothing');
  assert.deepEqual(held.writes, ['first']);
});

test('A6 a clearance that nobody used does not survive the page coming back to what is painted', () => {
  const { clock, slot, held, questions } = typingAfterALongFocus();
  clock.advance(TYPING_QUIET_MS);
  slot.paint('second', () => 'second');
  slot.answered(1, false);

  assert.equal(slot.paint('first', () => 'first'), 'patch');

  assert.equal(slot.paint('third', () => 'third'), 'patch', 'an old clearance let a later, different paint through unasked');
  assert.equal(questions().length, 2, 'the new paint was not asked of the page');
  assert.deepEqual(held.writes, ['first']);
});

test('hasPainted: a new document is unpainted, a paint makes it painted, a forced repaint does not undo it', () => {
  const { slot } = rig();
  assert.equal(slot.hasPainted(), true, 'the rig painted its first page');

  slot.forceRepaint();
  assert.equal(slot.hasPainted(), true);
  slot.attach(view());
  assert.equal(slot.hasPainted(), false, 'a new document was taken for a painted one and never got its first paint');
  slot.paint('again', () => 'again');
  assert.equal(slot.hasPainted(), true);
  slot.detach(slot.view as RigView);
  assert.equal(slot.hasPainted(), false, 'a slot with no document claims a paint');
});
