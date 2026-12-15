import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { PROMPT_ID, TypingRig } from './typingRig';

/**
 * The report of 2026-12-15 (extension 2.5.0, Settings, Chat, Prompt presets): while text is typed or pasted into the large
 * prompt box, pieces of it disappear and later come back — and if the person types on over the rolled-back text, that
 * version is saved and the rest is lost for good (research/typing-repaint.md).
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
