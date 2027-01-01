import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { builtPage, GateWorld, inlineScripts } from './gateKitWorld';
import { DomElement } from './pageDom';

/*
 * The gate page's own controls, RUN (issue #1174, plan test 2, its second half). The page allows scripts only by hash, and
 * the .NET half proves the hashes; this half proves that what those hashes let run does its job on the page the builder
 * really writes: the tabs put the right view in the right pane at both gates, "Marks" reaches every frame,
 * a data-toggle and a data-goto inside a frame work, zoom moves every pane together, and the hover text appears.
 * A miss is a page that opens and does nothing — the person cannot compare what they are asked to choose between.
 */

const caption = (pane: DomElement): string => pane.querySelector('.coai-cap')!.textContent;

const visiblePanes = (world: GateWorld): DomElement[] => world.doc.querySelectorAll('.coai-pane').filter((pane) => !pane.hidden);

const screenOf = (world: GateWorld, index: number): string =>
  world.frame(index).doc!.querySelectorAll('.coai-screen').filter((screen) => !screen.hidden).map((screen) => screen.getAttribute('data-screen')).join(',');

/** The two built pages, and what is different between the gates: the tab that opens. */
const PAGES = [['gate-design.html', 'v1'], ['gate-architecture.html', 'all']] as const;

const shown = (world: GateWorld): string[] => visiblePanes(world).map(caption);
const tabOn = (world: GateWorld): string[] => world.doc.querySelectorAll('[data-tab]').filter((tab) => tab.getAttribute('aria-selected') === 'true').map((tab) => tab.getAttribute('data-tab')!);
/** The width of the texts that is pressed; none while they are hidden. */
const widthOn = (world: GateWorld): string | undefined => world.doc.querySelectorAll('[data-texts]').find((one) => one.getAttribute('aria-pressed') === 'true')?.getAttribute('data-texts') ?? undefined;
const width = (world: GateWorld, name: string): void => { world.click(world.one(`[data-texts="${name}"]`)); };
const pick = (world: GateWorld, pane: number, view: string): void => {
  const list = world.doc.querySelectorAll('.coai-pane')[pane]!.querySelector('.coai-pick')!;
  list.value = view;
  world.at(list, 'change');
};

for (const [page, first] of PAGES) {
  test(`${page}: the same tabs at both gates, each shows what it names, Compare any two, All every drawing`, () => {
    const world = new GateWorld(builtPage(page));
    const [today, one, two] = ['Today', 'Variant 1 · Variant v1', 'Variant 2 · Variant v2'];
    assert.deepEqual(world.doc.querySelectorAll('[data-tab]').map((tab) => tab.textContent), ['Today', '1', '2', 'Compare', 'All']);
    assert.deepEqual(tabOn(world), [first]);
    assert.deepEqual(shown(world), first === 'all' ? [today, one, two] : [one]);

    for (const [tab, views] of [['today', [today]], ['v2', [two]], ['all', [today, one, two]], ['v1', [one]], ['compare', [today, one]]] as const) {
      world.click(world.one(`[data-tab="${tab}"]`));
      assert.deepEqual(tabOn(world), [tab]);
      assert.deepEqual(shown(world), views, tab);
      const on = world.doc.querySelectorAll('[data-card]').filter((card) => card.classList.contains('on')).map((card) => card.getAttribute('data-card'));
      assert.deepEqual(on, tab.startsWith('v') ? [tab] : [], 'the card of the one variant that is shown is marked');
    }
    pick(world, 0, 'v2');
    assert.deepEqual(shown(world), [two, one]);
  });
}

test('the design page: the list of screens, the change marks, a data-toggle and a data-goto do what they say', () => {
  const world = new GateWorld(builtPage('gate-design.html'));
  const screens = world.one('#coai-screens');
  const choose = (name: string): void => { screens.value = name; world.at(screens, 'change'); };

  assert.equal(screenOf(world, 0), 'Main');
  assert.equal(screens.hidden, false);
  assert.deepEqual(screens.querySelectorAll('option').map((option) => option.textContent), ['Main', 'Details']);
  choose('Details');
  assert.equal(screenOf(world, 0), 'Details');
  assert.equal(screens.value, 'Details');

  // One list for every drawing that is shown: in All and in Compare each one that has the screen follows; Today has only the first.
  for (const [tab, details] of [['all', ['Main', 'Details', 'Details']], ['compare', ['Main', 'Details']]] as const) {
    const where = (): string[] => details.map((_screen, index) => screenOf(world, index));
    world.click(world.one(`[data-tab="${tab}"]`));
    choose('Details');
    assert.deepEqual(where(), details);
    assert.equal(screens.value, 'Details');
    choose('Main');
    assert.deepEqual(where(), details.map(() => 'Main'));
  }

  // A data-goto inside the frame switches the screen too.
  world.click(world.one('[data-tab="v2"]'));
  const goto = world.frame(0).doc!.querySelector('[data-goto="Details"]')!;
  world.inFrame(0, goto, 'click');
  assert.equal(screenOf(world, 0), 'Details');
  assert.equal(screens.value, 'Details', 'the list says where the drawing went');

  // A data-toggle shows what it names, and hides it again.
  world.click(world.one('[data-tab="v1"]'));
  const toggle = world.frame(0).doc!.querySelector('[data-toggle]')!;
  const target = world.frame(0).doc!.getElementById(toggle.getAttribute('data-toggle')!)!;
  assert.equal(target.hidden, true);
  world.inFrame(0, toggle, 'click');
  assert.equal(target.hidden, false);
  world.inFrame(0, toggle, 'click');
  assert.equal(target.hidden, true);

  // "Marks" reaches the frame: off, then on.
  const marks = world.one('#coai-marks');
  const marked = (): boolean => world.frame(0).doc!.body!.classList.contains('coai-marks');
  assert.equal(marked(), true);
  marks.checked = false;
  world.at(marks, 'change');
  assert.equal(marked(), false);
  marks.checked = true;
  world.at(marks, 'change');
  assert.equal(marked(), true);

  world.click(world.one('[data-tab="compare"]'));
  pick(world, 1, 'v2');
  assert.equal(marked(), true, 'a frame loaded again gets the change marks as the switch stands');
});

test('the zoom of every pane moves together, by button, key and wheel, and a drag moves the view', () => {
  const world = new GateWorld(builtPage('gate-design.html'));
  world.click(world.one('[data-tab="compare"]'));
  const value = world.one('#coai-zoom-value');
  const scales = (): string[] => world.frames.map((frame) => (frame.iframe.style['transform'] ?? '').split(' ')[0]!);

  world.click(world.one('[data-zoom="in"]'));
  assert.equal(value.textContent, '115%');
  assert.deepEqual(scales(), ['scale(1.15)', 'scale(1.15)', 'scale(1.15)']);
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
  const world = new GateWorld(builtPage('gate-design.html'));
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
  // Three of them: in one row while each is readable there, then two and two, then one above the other.
  world.click(world.one('[data-tab="all"]'));
  const grid = (): boolean => world.doc.body!.classList.contains('coai-grid');
  for (const [stage, expected] of [[3000, [false, false]], [1400, [true, false]], [700, [false, true]]] as const) {
    Object.assign(world.one('.coai-stage'), { clientWidth: stage });
    world.win.fire('resize');
    assert.deepEqual([grid(), stacked()], expected, String(stage));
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
  const world = new GateWorld(builtPage('gate-design.html'), true);
  world.fromHost({ coai: 'embedded' });
  assert.equal(world.doc.body!.classList.contains('coai-embedded'), true);
  assert.equal(world.one('#coai-full').hidden, true);

  assert.deepEqual(tabOn(world), ['v1'], 'no choice, no other tab');

  // "Neither" changes nothing at either gate.
  for (const [page] of PAGES) {
    const [asked, plain] = ['neither', undefined].map((one) => {
      const opened = new GateWorld(builtPage(page), true);
      opened.fromHost({ coai: 'embedded', ...(one === undefined ? {} : { chosen: one }) });
      assert.equal(opened.doc.body!.classList.contains('coai-embedded'), true);
      return shown(opened);
    });
    assert.deepEqual(asked, plain);
  }

  // A decided file opens on the chosen variant; the word said again takes nobody back to it.
  for (const [page] of PAGES) {
    const decided = new GateWorld(builtPage(page), true);
    decided.fromHost({ coai: 'embedded', chosen: 'v2' });
    assert.deepEqual(tabOn(decided), ['v2'], page);
    decided.click(decided.one('[data-tab="today"]'));
    decided.fromHost({ coai: 'embedded', chosen: 'v2' });
    assert.deepEqual(tabOn(decided), ['today'], page);
  }

  // The first word can come late, on load: a tab that was pressed before it stays too.
  const pressed = new GateWorld(builtPage('gate-design.html'), true);
  pressed.click(pressed.one('[data-tab="today"]'));
  pressed.fromHost({ coai: 'embedded', chosen: 'v2' });
  assert.equal(pressed.one('[data-tab="today"]').getAttribute('aria-selected'), 'true');
});

for (const [page] of PAGES) {
  test(`${page}: who shows the title and the texts — a panel of 3.3, a panel that shows the title, and a saved copy`, () => {
    const says = (world: GateWorld): unknown => ({ hidesTitle: world.doc.body!.classList.contains('coai-titled'), texts: !world.one('#coai-notes').hidden, pressed: widthOn(world) });
    const old = new GateWorld(builtPage(page), true);
    old.fromHost({ coai: 'embedded' });
    assert.deepEqual(says(old), { hidesTitle: false, texts: true, pressed: 'narrow' }, 'a panel of 3.3 shows no title: the page keeps it, and its texts');
    assert.deepEqual(says(new GateWorld(builtPage(page))), { hidesTitle: false, texts: true, pressed: 'narrow' }, 'a saved copy hears nothing');

    const now = new GateWorld(builtPage(page), true);
    now.fromHost({ coai: 'embedded', titled: true });
    assert.deepEqual(says(now), { hidesTitle: true, texts: false, pressed: undefined }, 'the drawing has the whole width');
    width(now, 'narrow');
    assert.deepEqual(says(now), { hidesTitle: true, texts: true, pressed: 'narrow' });
    now.fromHost({ coai: 'embedded', titled: true });
    assert.deepEqual(says(now), { hidesTitle: true, texts: true, pressed: 'narrow' }, 'the word said again, on load, closes nothing the person opened');
    width(now, 'narrow');
    assert.deepEqual(says(now), { hidesTitle: true, texts: false, pressed: undefined });
  });
}

test('a page in German works the same, and no word of it is written by the script', () => {
  const world = new GateWorld(builtPage('gate-architecture-de.html'), true);
  world.fromHost({ coai: 'embedded', titled: true });
  assert.equal(world.doc.documentElement!.getAttribute('lang'), 'de');
  assert.deepEqual(world.doc.querySelectorAll('[data-tab]').map((tab) => tab.textContent), ['Heute', '1', '2', 'Vergleich', 'Alle']);
  world.click(world.one('[data-tab="compare"]'));
  assert.deepEqual(shown(world), ['Heute', 'Variante 1 · Variant v1']);
  assert.deepEqual(world.doc.querySelectorAll('.coai-pick')[0]!.querySelectorAll('option').map((option) => option.textContent), ['Heute', 'Variante 1 · Variant v1', 'Variante 2 · Variant v2']);
  assert.equal(inlineScripts(builtPage('gate-architecture-de.html'))[0], inlineScripts(builtPage('gate-design.html'))[0], 'one script for both gates and every language');
});

test('the blocks of a diagram explain themselves, by the pointer and by the keyboard', () => {
  const world = new GateWorld(builtPage('gate-architecture.html'));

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

for (const [page] of PAGES) {
  test(`${page}: the texts begin with the problem, before what changes`, () => {
    const texts = new GateWorld(builtPage(page)).one('#coai-notes');
    assert.deepEqual(texts.querySelectorAll('h2').slice(0, 2).map((one) => one.textContent), ['The problem', 'What changes']);
    // The variants and their comparison are the block that the wide view puts beside the rest. What is recommended, and why, is on its card.
    assert.deepEqual(texts.querySelector('.coai-options')!.querySelectorAll('h2').map((one) => one.textContent), ['Variants', 'Comparison']);
    assert.deepEqual(texts.querySelectorAll('.coai-badge').map((one) => one.closest('[data-card]')!.querySelector('b')?.textContent), ['Why:']);
  });
}

for (const [page] of PAGES) {
  test(`${page}: narrow, wide and hidden texts, and the gear keeps one thing at a time`, () => {
    const world = new GateWorld(builtPage(page), true);
    const [notes, gear, menu] = ['#coai-notes', '#coai-gear', '#coai-menu'].map((one) => world.one(one)) as [DomElement, DomElement, DomElement];
    const texts = (): string => (notes.hidden ? 'hidden' : notes.classList.contains('coai-wide') ? 'wide' : 'narrow');
    const answer = (question: string, value: string): DomElement => world.doc.querySelectorAll('[data-keep]').find((one) => one.getAttribute('data-keep') === question && one.value === value)!;
    const checked = (): string[] => world.doc.querySelectorAll('[data-keep]').filter((one) => one.checked).map((one) => one.value);

    world.fromHost({ coai: 'embedded', titled: true, texts: 'wide', screens: 'list' });
    assert.deepEqual([texts(), widthOn(world), gear.hidden, menu.hidden], ['wide', 'wide', false, true], 'it opens as it is kept');
    width(world, 'narrow');
    assert.equal(texts(), 'narrow');
    width(world, 'narrow');
    assert.deepEqual([texts(), widthOn(world)], ['hidden', undefined], 'the width that is on hides the texts');
    assert.deepEqual(world.toHost, [], 'the widths are for this page only');

    // The menu shows what is kept, not what this page shows now, and a choice changes and sends its own part only.
    world.click(gear);
    assert.deepEqual([menu.hidden, checked()], [false, ['wide', 'list']]);
    width(world, 'narrow');
    const buttons = answer('screens', 'buttons');
    buttons.checked = true;
    world.at(buttons, 'change');
    assert.equal(texts(), 'narrow');
    assert.deepEqual(world.toHost, [{ coai: 'view', set: 'screens', value: 'buttons' }]);
    world.at(answer('texts', 'wide'), 'change');
    assert.equal(texts(), 'wide');
    assert.deepEqual(world.toHost.at(-1), { coai: 'view', set: 'texts', value: 'wide' });
    world.fromHost({ coai: 'kept', texts: 'hidden', screens: 'list' });
    assert.deepEqual([checked(), texts()], [['hidden', 'list'], 'wide'], 'what is kept changes the menu, never the page');
    world.fromHost({ coai: 'kept', texts: 'huge', screens: 'list' });
    assert.deepEqual(checked(), ['hidden', 'list']);

    // It closes on Escape, which gives the focus back, on a press elsewhere, and when the press was in a drawing.
    for (const [close, back] of [
      [(): void => world.at(menu, 'keydown', { key: 'Escape' }), true],
      [(): void => world.at(world.one('.coai-stage'), 'pointerdown'), false],
      [(): void => { world.win.fire('blur'); }, false],
    ] as const) {
      if (menu.hidden) { world.click(gear); }
      world.at(menu, 'pointerdown');
      assert.equal(menu.hidden, false, 'a press in the menu leaves it open');
      world.doc.activeElement = null;
      close();
      assert.deepEqual([menu.hidden, world.doc.activeElement === gear], [true, back]);
    }
  });
}

test('no gear where nothing keeps a choice: a saved copy, and a panel that does not say what it keeps', () => {
  const older = new GateWorld(builtPage('gate-design.html'), true);
  older.fromHost({ coai: 'embedded', titled: true });
  for (const world of [older, new GateWorld(builtPage('gate-design.html'))]) {
    assert.equal(world.one('#coai-gear').hidden, true);
    assert.equal(world.one('#coai-screens').hidden, false);
  }
});

test('the screens as buttons choose, follow a drawing, and press none when two drawings differ', () => {
  const world = new GateWorld(builtPage('gate-design.html'), true);
  world.fromHost({ coai: 'embedded', titled: true, texts: 'hidden', screens: 'buttons' });
  const row = world.one('#coai-screen-buttons');
  const button = (name: string): DomElement => row.querySelectorAll('button').find((one) => one.textContent === name)!;
  const pressed = (): string[] => row.querySelectorAll('button').filter((one) => one.getAttribute('aria-pressed') === 'true').map((one) => one.textContent);

  assert.deepEqual([world.one('#coai-screens').hidden, row.hidden, pressed()], [true, false, ['Main']]);
  world.click(button('Details'));
  assert.deepEqual([screenOf(world, 0), pressed()], ['Details', ['Details']]);

  world.click(world.one('[data-tab="all"]'));
  world.click(button('Main'));
  world.inFrame(2, world.frame(2).doc!.querySelector('[data-goto="Details"]')!, 'click');
  assert.deepEqual(pressed(), [], 'one drawing went on alone');
  world.click(world.one('[data-tab="today"]'));
  assert.equal(row.hidden, true, 'one screen needs no buttons');
});
