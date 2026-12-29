import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { REPAINT_HOLD_MS } from '../panelView';
import { SurfaceSlot, type SurfaceView } from '../surfaceSlot';
import { TYPING_QUIET_MS } from '../typingHold';
import { PageClock } from './panelPageHarness';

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
