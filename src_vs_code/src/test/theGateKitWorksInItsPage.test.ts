import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { builtPage, GateWorld } from './gateKitWorld';
import { DomElement } from './pageDom';

/*
 * The gate page's own controls, RUN (issue #1174, plan test 2, its second half). The page allows scripts only by hash, and
 * the .NET half proves the hashes; this half proves that what those hashes let run does its job on the page the builder
 * really writes: the tabs and the Show switch put the right view in the right pane, "Show change marks" reaches every
 * frame, a data-toggle and a data-goto inside a frame work, zoom moves every pane together, and the hover text appears.
 * A miss is a page that opens and does nothing — the person cannot compare what they are asked to choose between.
 */

const caption = (pane: DomElement): string => pane.querySelector('.coai-cap')!.textContent;

const visiblePanes = (world: GateWorld): DomElement[] => world.doc.querySelectorAll('.coai-pane').filter((pane) => !pane.hidden);

const screenOf = (world: GateWorld, index: number): string =>
  world.frame(index).doc!.querySelectorAll('.coai-screen').filter((screen) => !screen.hidden).map((screen) => screen.getAttribute('data-screen')).join(',');

test('design page (layout A): the tabs, the screens, the change marks, a data-toggle and a data-goto do what they say', () => {
  const world = new GateWorld(builtPage('gate-design.html'), 'design.js');
  const [first, second] = world.doc.querySelectorAll('.coai-pane');

  // It opens on variant 1, alone, with its two screens as buttons above it.
  assert.equal(caption(first!), 'Variant 1 · Variant v1');
  assert.equal(second!.hidden, true);
  assert.equal(world.one('[data-tab="v1"]').getAttribute('aria-selected'), 'true');
  assert.equal(screenOf(world, 0), 'Main');
  const buttons = first!.querySelectorAll('.coai-screens button');
  assert.deepEqual(buttons.map((button) => button.textContent), ['Main', 'Details']);

  // A screen button switches the frame, and the frame says so back.
  world.click(buttons[1]!);
  assert.equal(screenOf(world, 0), 'Details');
  assert.equal(first!.querySelector('.coai-screens button.on')!.textContent, 'Details');

  // A data-goto inside the frame switches the screen too.
  world.click(world.one('[data-tab="v2"]'));
  assert.equal(caption(first!), 'Variant 2 · Variant v2');
  const goto = world.frame(0).doc!.querySelector('[data-goto="Details"]')!;
  world.inFrame(0, goto, 'click');
  assert.equal(screenOf(world, 0), 'Details');

  // A data-toggle shows what it names, and hides it again.
  world.click(world.one('[data-tab="v1"]'));
  const toggle = world.frame(0).doc!.querySelector('[data-toggle]')!;
  const target = world.frame(0).doc!.getElementById(toggle.getAttribute('data-toggle')!)!;
  assert.equal(target.hidden, true);
  world.inFrame(0, toggle, 'click');
  assert.equal(target.hidden, false);
  world.inFrame(0, toggle, 'click');
  assert.equal(target.hidden, true);

  // "Show change marks" reaches the frame: off, then on.
  const marks = world.one('#coai-marks');
  const marked = (): boolean => world.frame(0).doc!.body!.classList.contains('coai-marks');
  assert.equal(marked(), true);
  marks.checked = false;
  world.at(marks, 'change');
  assert.equal(marked(), false);
  marks.checked = true;
  world.at(marks, 'change');
  assert.equal(marked(), true);

  // Today has no variant card; Compare shows two panes side by side, each with its own picker.
  world.click(world.one('[data-tab="today"]'));
  assert.equal(caption(first!), 'Today');
  assert.equal(world.doc.querySelectorAll('[data-card]').filter((card) => card.hidden).length, 0);
  world.click(world.one('[data-tab="compare"]'));
  assert.deepEqual(visiblePanes(world).map(caption), ['Today', 'Variant 1 · Variant v1'], 'Compare opens on Today beside the first variant');
  assert.equal(world.doc.body!.classList.contains('coai-comparing'), true);
  const right = second!.querySelector('.coai-pick')!;
  right.value = 'v2';
  world.at(right, 'change');
  assert.deepEqual(visiblePanes(world).map(caption), ['Today', 'Variant 2 · Variant v2']);
  assert.equal(marked(), true, 'a frame loaded again gets the change marks as the switch stands');
});

test('the zoom of every pane moves together, by button, key and wheel, and a drag moves the view', () => {
  const world = new GateWorld(builtPage('gate-design.html'), 'design.js');
  world.click(world.one('[data-tab="compare"]'));
  const value = world.one('#coai-zoom-value');
  const scales = (): string[] => world.frames.map((frame) => (frame.iframe.style['transform'] ?? '').split(' ')[0]!);

  world.click(world.one('[data-zoom="in"]'));
  assert.equal(value.textContent, '115%');
  assert.deepEqual(scales(), ['scale(1.15)', 'scale(1.15)']);
  world.click(world.one('[data-zoom="out"]'));
  assert.equal(value.textContent, '100%');
  world.at(world.doc.body!, 'keydown', { key: '+' });
  assert.equal(value.textContent, '115%');
  world.at(world.doc.body!, 'keydown', { key: '-' });
  world.at(world.doc.body!, 'keydown', { key: '0' });
  assert.equal(value.textContent, '100%');
  world.at(world.one('#coai-marks'), 'keydown', { key: '+' });
  assert.equal(value.textContent, '100%', 'a key typed into a control is not a zoom');
  world.click(world.one('[data-zoom="reset"]'));

  // Fit: the largest scale at which every shown drawing is whole in its viewport, but never one too small to read.
  const width = Number(world.doc.querySelector('.coai-pane')!.getAttribute('data-width'));
  const viewports = world.doc.querySelectorAll('.coai-viewport');
  for (const viewport of viewports) { Object.assign(viewport, { clientWidth: width * 0.8 + 4, clientHeight: 2000 }); }
  world.click(world.one('[data-zoom="fit"]'));
  assert.equal(value.textContent, '80%');
  for (const viewport of viewports) { Object.assign(viewport, { clientWidth: 304 }); }
  world.win.fire('resize');
  assert.equal(value.textContent, '60%');
  world.click(world.one('[data-zoom="reset"]'));

  // Compare shows both drawings whole in width; leaving it goes back to the zoom the person had.
  world.click(world.one('[data-tab="v1"]'));
  world.click(world.one('[data-zoom="out"]'));
  const own = value.textContent;
  world.click(world.one('[data-tab="compare"]'));
  assert.equal(value.textContent, '60%');
  world.click(world.one('[data-tab="v1"]'));
  assert.equal(value.textContent, own);
  assert.notEqual(own, '100%');
  world.click(world.one('[data-tab="compare"]'));
  world.click(world.one('[data-zoom="reset"]'));

  // The wheel zooms only in "Move and zoom" mode, or with Ctrl.
  const [left, rightViewport] = viewports;
  world.at(left!, 'wheel', { deltaY: -1, clientX: 0, clientY: 0 });
  assert.equal(value.textContent, '100%');
  world.at(left!, 'wheel', { deltaY: -1, clientX: 0, clientY: 0, ctrlKey: true });
  assert.equal(value.textContent, '110%');
  world.click(world.one('[data-mode="move"]'));
  assert.equal(world.doc.body!.classList.contains('coai-moving'), true);
  world.at(left!, 'wheel', { deltaY: 1, clientX: 0, clientY: 0 });
  assert.equal(value.textContent, '100%');

  // A drag on the shield moves the view, and the other pane follows it.
  const shield = world.doc.querySelector('.coai-shield')!;
  world.at(shield, 'pointerdown', { clientX: 100, clientY: 100, pointerId: 7 });
  world.at(shield, 'pointermove', { clientX: 80, clientY: 90, pointerId: 7 });
  world.at(shield, 'pointerup', { pointerId: 7 });
  assert.deepEqual([left!.scrollLeft, left!.scrollTop], [20, 10]);
  world.at(left!, 'scroll');
  assert.deepEqual([rightViewport!.scrollLeft, rightViewport!.scrollTop], [20, 10]);
  world.at(shield, 'pointermove', { clientX: 0, clientY: 0, pointerId: 7 });
  assert.equal(left!.scrollLeft, 20, 'after the button is up, a move is no drag');

  // The scroll the other pane got arrives later in a browser; a shorter pane clamped it, and it must not pull this one back.
  let rightTop = rightViewport!.scrollTop;
  Object.defineProperty(rightViewport!, 'scrollTop', {
    configurable: true,
    get: () => rightTop,
    set: (value: number) => { rightTop = Math.min(value, 15); }, // a shorter pane: its position stops at 15
  });
  left!.scrollTop = 30;
  world.at(left!, 'scroll');
  assert.equal(rightViewport!.scrollTop, 15);
  world.at(rightViewport!, 'scroll');
  assert.equal(left!.scrollTop, 30, 'the echo of a clamped scroll does not pull the taller pane back');
  rightViewport!.scrollTop = 2;
  world.at(rightViewport!, 'scroll');
  assert.equal(left!.scrollTop, 2, 'a scroll of its own is passed on');

  // A drag the browser cancels (a context menu, Alt+Tab) ends like one whose button went up.
  world.at(shield, 'pointerdown', { clientX: 100, clientY: 100, pointerId: 8 });
  world.at(shield, 'pointercancel', { pointerId: 8 });
  world.at(shield, 'pointermove', { clientX: 0, clientY: 0, pointerId: 8 });
  assert.equal(left!.scrollLeft, 20, 'after a cancel, a move is no drag');
});

test('a frame grows its pane by its size, and the page heeds only its own frames and the window around it', () => {
  const world = new GateWorld(builtPage('gate-design.html'), 'design.js');
  const frame = world.frame(0);
  Object.assign(frame.doc!.body!, { scrollWidth: 2000, scrollHeight: 1500 });
  world.at(frame.iframe, 'load');
  assert.equal(frame.iframe.style['width'], '2000px');
  assert.equal(frame.iframe.style['height'], '1500px');

  world.fromStranger({ coai: 'size', w: 10, h: 10 });
  world.fromStranger('size');
  world.fromFrameOfAnotherSite(0, { coai: 'size', w: 10, h: 10 });
  assert.equal(frame.iframe.style['width'], '2000px', 'a stranger cannot resize a pane, nor another site in its frame');

  // The frame follows its content when that changes on its own: the owner opened a fold and got half a list and a scrollbar.
  Object.assign(frame.doc!.body!, { scrollWidth: 960, scrollHeight: 700 });
  frame.win!.contentResized();
  world.settle();
  assert.deepEqual([frame.iframe.style['width'], frame.iframe.style['height']], ['960px', '700px']);
  // ... and after a click, for a part that opens outside the flow.
  Object.assign(frame.doc!.body!, { scrollHeight: 290 });
  world.inFrame(0, frame.doc!.body!, 'click');
  assert.equal(frame.iframe.style['height'], '290px', 'and it shrinks with it');

  // The pane shows the drawing without the empty margin around it, and Fit measures the drawing.
  const viewport = world.doc.querySelector('.coai-viewport')!;
  const zoom = world.doc.querySelector('.coai-zoom')!;
  Object.assign(viewport, { clientWidth: 504, clientHeight: 2000 });
  Object.assign(frame.doc!.body!, { scrollHeight: 700 });
  frame.doc!.querySelector('button')!.box = { left: 100, top: 50, right: 576, bottom: 326, width: 476, height: 276 };
  world.inFrame(0, frame.doc!.body!, 'click');
  world.click(world.one('[data-zoom="fit"]'));
  assert.equal(world.one('#coai-zoom-value').textContent, '100%');
  assert.equal(frame.iframe.style['transform'], 'scale(1) translate(-88px,-38px)');
  assert.deepEqual([zoom.style['width'], zoom.style['height']], ['500px', '300px']);

  // Two such drawings have no readable place side by side in a narrow window: the panes stand one above the other.
  const stacked = (): boolean => world.doc.body!.classList.contains('coai-stacked');
  world.click(world.one('[data-tab="compare"]'));
  for (const [stage, expected] of [[500, true], [2000, false]] as const) {
    Object.assign(world.one('.coai-stage'), { clientWidth: stage });
    world.win.fire('resize');
    assert.equal(stacked(), expected);
  }
  world.fromHost({ coai: 'embedded' });
  assert.equal(world.doc.body!.classList.contains('coai-embedded'), false, 'a page with no window around it takes no "embedded"');

  // A saved copy opened on its own offers full screen, both ways.
  const full = world.one('#coai-full');
  assert.equal(full.hidden, false);
  world.click(full);
  Object.assign(world.doc, { fullscreenElement: world.doc.documentElement });
  world.click(full);
  assert.deepEqual(world.fullscreen, ['enter', 'exit']);
});

test('in the VS Code panel the page takes "embedded" from the window around it, and offers no full screen of its own', () => {
  const world = new GateWorld(builtPage('gate-design.html'), 'design.js', true);
  world.fromHost({ coai: 'embedded' });
  assert.equal(world.doc.body!.classList.contains('coai-embedded'), true);
  assert.equal(world.one('#coai-full').hidden, true);

  assert.equal(world.one('[data-tab="v1"]').getAttribute('aria-selected'), 'true', 'no choice, no other tab');

  // "Neither", and a layout without tabs, change nothing.
  for (const [page, layout, chosen] of [['gate-design.html', 'design.js', 'neither'], ['gate-architecture.html', 'architecture.js', 'v2']] as const) {
    const [asked, plain] = [chosen, undefined].map((one) => {
      const opened = new GateWorld(builtPage(page), layout, true);
      opened.fromHost({ coai: 'embedded', ...(one === undefined ? {} : { chosen: one }) });
      assert.equal(opened.doc.body!.classList.contains('coai-embedded'), true);
      return visiblePanes(opened).map(caption);
    });
    assert.deepEqual(asked, plain);
  }

  // A decided file opens on the chosen variant; the word said again takes nobody back to it.
  const decided = new GateWorld(builtPage('gate-design.html'), 'design.js', true);
  decided.fromHost({ coai: 'embedded', chosen: 'v2' });
  assert.equal(decided.one('[data-tab="v2"]').getAttribute('aria-selected'), 'true');
  decided.click(decided.one('[data-tab="today"]'));
  decided.fromHost({ coai: 'embedded', chosen: 'v2' });
  assert.equal(decided.one('[data-tab="today"]').getAttribute('aria-selected'), 'true');

  // The first word can come late, on load: a tab that was pressed before it stays too.
  const pressed = new GateWorld(builtPage('gate-design.html'), 'design.js', true);
  pressed.click(pressed.one('[data-tab="today"]'));
  pressed.fromHost({ coai: 'embedded', chosen: 'v2' });
  assert.equal(pressed.one('[data-tab="today"]').getAttribute('aria-selected'), 'true');
});

test('architecture page (layout B): the Show switch and the variant cards put the right views side by side; blocks explain themselves', () => {
  const world = new GateWorld(builtPage('gate-architecture.html'), 'architecture.js');
  const switches = world.doc.querySelectorAll('[data-show]');

  // It opens comparing Today with every variant.
  assert.deepEqual(visiblePanes(world).map(caption), ['Today', 'Variant 1 · Variant v1', 'Variant 2 · Variant v2']);
  assert.equal(switches[0]!.classList.contains('on'), true);

  // A card shows Today beside that variant, and marks the card.
  const card = world.one('[data-card="v2"]');
  world.click(card);
  assert.deepEqual(visiblePanes(world).map(caption), ['Today', 'Variant 2 · Variant v2']);
  assert.equal(card.classList.contains('on'), true);
  assert.equal(world.one('[data-card="v1"]').classList.contains('on'), false);

  world.click(switches[0]!);
  assert.deepEqual(visiblePanes(world).map(caption), ['Today', 'Variant 1 · Variant v1', 'Variant 2 · Variant v2']);

  // Hover text: a block's name in bold and what it is; it goes when the pointer leaves.
  const doc = world.frame(1).doc!;
  const tip = doc.getElementById('coai-tip')!;
  const block = doc.querySelector('[data-block="gates"]')!;
  world.inFrame(1, block, 'mousemove', { clientX: 10, clientY: 10 });
  assert.equal(tip.hidden, false);
  assert.equal(tip.querySelector('b')!.textContent, 'gates');
  assert.match(tip.textContent, /keeps the gate files/);
  world.inFrame(1, doc.body!, 'mousemove', { clientX: 10, clientY: 10 });
  assert.equal(tip.hidden, true);
  world.inFrame(1, block, 'focusin');
  assert.equal(tip.hidden, false);
  world.inFrame(1, block, 'focusout');
  assert.equal(tip.hidden, true);
  assert.equal(block.getAttribute('tabindex'), '0', 'a block can be reached with Tab');
});
