import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { SurfaceSlot } from '../surfaceSlot';
import { snapBackAfter, TypedWrites } from '../typedWrite';
import { PageClock } from './panelPageHarness';
import { PROMPT_ID, TypingRig } from './typingRig';

/**
 * The report of 2026-12-15 (extension 2.5.0, Settings, Chat, Prompt presets): while text is typed or pasted into the large
 * prompt box, pieces of it disappear and later come back — and if the person types on over the rolled-back text, that
 * version is saved and the rest is lost for good (research/PLAN_typing_keeps_the_text.md).
 *
 * <p>The cause was two clocks that disagree. A repaint is withheld for half a minute from the FIRST focus, and a person who
 * has sat in a box for longer than that is no longer protected; and the page's paint key is the saved text, so every settled
 * write (300 ms after a pause) changes the key and repaints — with the text as it was SAVED, which is behind what has been
 * typed since. This runs the real page, slot and write queue on one clock; the person only ever types MORE at the end of
 * what the box shows.</p>
 */

const START = 'The prompt.';

test('focus for half a minute, then typing: the settled write repaints and the box never goes back (the 2026-12-15 report)', async () => {
  const rig = new TypingRig();
  rig.focusBox();
  await rig.wait(31_000);

  rig.type(' First sentence.');
  // A pause longer than the settle time: the host writes the text and the configuration listener's render begins.
  await rig.wait(320);
  rig.type(' A second one, typed while the render was still reading.');
  await rig.wait(120);
  assert.match(rig.shown, /A second one/u, 'a sentence the person had just typed disappeared from the box');
  rig.type(' And a third.');
  await rig.wait(10_000);

  const typed = `${START} First sentence. A second one, typed while the render was still reading. And a third.`;
  assert.equal(rig.shown, typed, 'the box went back to an older text under the person\'s hands');
  assert.equal(rig.saved[PROMPT_ID], typed, 'what was saved is not what was typed');
});

test('typing on over the rolled-back text must not be what gets saved', async () => {
  const rig = new TypingRig();
  rig.focusBox();
  await rig.wait(31_000);

  rig.type(' One.');
  await rig.wait(320);
  rig.type(' Two.');
  await rig.wait(200);
  rig.type(' Three.');
  await rig.wait(10_000);

  assert.equal(rig.saved[PROMPT_ID], `${START} One. Two. Three.`, 'a sentence typed while a repaint was landing is gone from what is saved');
  assert.equal(rig.shown, rig.saved[PROMPT_ID]);
});

test('an edit from another window waits while the person types, appears after, and the box they are in keeps what they typed', async () => {
  const rig = new TypingRig();
  rig.focusBox();
  await rig.wait(31_000);

  rig.type(' Typing.');
  rig.external('p2', 'Changed from outside.');
  await rig.wait(1_000);
  assert.equal(rig.shownOf('p2'), 'Another.', 'the page was repainted under a person who is typing');
  rig.type(' More.');
  await rig.wait(1_000);
  assert.equal(rig.shownOf('p2'), 'Another.');

  await rig.wait(10_000);
  assert.equal(rig.shownOf('p2'), 'Changed from outside.', 'an outside edit never appeared, even after the typing stopped');
  assert.equal(rig.shown, `${START} Typing. More.`, 'the box the person is in lost what they typed when the outside edit landed');
  assert.equal(rig.saved[PROMPT_ID], rig.shown);
});

test('leaving the box inside the settle time rolls nothing back: a paint that began before it waits for what is settling', async () => {
  const rig = new TypingRig();
  rig.focusBox();
  await rig.wait(31_000);
  rig.type(' Typed, not yet written.');
  await rig.wait(100);
  assert.equal(rig.saved[PROMPT_ID], START, 'the write was not supposed to have landed yet');

  // A render the host started for any other reason — a tick, a probe — and then the person leaves the box.
  void rig.render();
  await rig.wait(50);
  rig.blur();
  await rig.wait(400);

  assert.equal(rig.shown, `${START} Typed, not yet written.`, 'a paint read the settings before the typed text was written, and put the old text back');
  assert.equal(rig.saved[PROMPT_ID], rig.shown);
});

test('a slow page is not painted over: the answer is awaited, and the box keeps its text however late the page speaks', async () => {
  const rig = new TypingRig();
  rig.focusBox();
  await rig.wait(31_000);
  rig.type(' Typed.');
  await rig.wait(2_500);
  rig.silence = true;
  rig.external('p2', 'Changed from outside.');
  await rig.wait(5_000);

  assert.equal(rig.shownOf('p2'), 'Another.', 'a page that did not answer in time was painted over');
  rig.silence = false;
  await rig.wait(10_000);
  assert.equal(rig.shownOf('p2'), 'Changed from outside.', 'the outside edit never came once the page answered');
  assert.equal(rig.shown, `${START} Typed.`);
});

/** A typed write refused, and a dropdown's, as the provider's `snapBack` meets them — on a clock the test moves. */
function refusals() {
  const clock = new PageClock();
  clock.advance(1_000);
  const cleared: number[] = [];
  const slot = new SurfaceSlot(() => clock.time, {
    timers: { set: (run, ms) => clock.setTimeout(run, ms), clear: (timer) => { clock.clearTimeout(timer as number); } },
    onCleared: () => { cleared.push(clock.time); },
  });
  const typed = new TypedWrites<SurfaceSlot>();
  const repaints: string[] = [];
  const snapBack = (): void => {
    void snapBackAfter(typed, slot, () => { repaints.push('repainted'); return Promise.resolve(); });
  };

  return { slot, typed, repaints, snapBack, clock, cleared };
}

test('a refused typed write is said and never painted over; a valid one ends the hold; a dropdown snaps back', async () => {
  const { slot, typed, repaints, snapBack, clock, cleared } = refusals();
  const posted: unknown[] = [];
  slot.attach({ webview: { html: '', postMessage: (message: unknown): Thenable<boolean> => { posted.push(message); return Promise.resolve(true); } } });
  slot.paint('stored', () => 'stored');
  slot.edited(true, 'systemPrompt|codex||', 0, 0);
  clock.advance(40_000);
  slot.typed('systemPrompt|codex||', 5, 5);
  clock.advance(5_000);

  await typed.run({ key: 'systemPrompt', value: 'way too long', vendor: 'codex' }, slot, () => { snapBack(); return Promise.resolve(); });
  assert.deepEqual(repaints, [], 'a refusal of typed words repainted over them');
  assert.equal(slot.paint('other', () => 'other'), 'patch');
  clock.advance(60_000);
  assert.equal(slot.paint('other', () => 'other'), 'patch', 'the refused words are kept for as long as focus stays, however long ago the last key was');
  assert.deepEqual(cleared, [], 'a page was told it may paint while a refused write was held');

  await typed.run({ key: 'systemPrompt', value: 'short enough', vendor: 'codex' }, slot, () => Promise.resolve());
  slot.paint('other', () => 'other');
  slot.answered(1, false);
  assert.equal(cleared.length, 1, 'a valid write of the same box ends the hold, and an outside edit may show');

  await typed.run({ key: 'effort', value: 'turbo', vendor: 'codex', control: 'select' }, slot, () => { snapBack(); return Promise.resolve(); });
  assert.deepEqual(repaints, ['repainted'], 'a dropdown that was refused did not snap back');
});
