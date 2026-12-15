import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { catalogHtml } from '../catalogPage';
import type { PromptPreset } from '../chatPresets';
import type { ChatSettings } from '../chatSettings';
import type { PanelFocus, PanelState } from '../panelView';
import { TYPING_QUIET_MS, TYPING_REPORT_MS } from '../typingHold';
import { PageClock, panelState } from './panelPageHarness';
import { bubbled, pageTree, selectorsOf, PageNode } from './pageTree';
import { runPageHtml, type Page } from './pageScriptHarness';

/**
 * The page's half of the typing hold (`typingScript.ts`, `research/PLAN_typing_keeps_the_text.md`, points 2, 3 and 6): every text control says
 * when somebody types in it, the page has the last word before a repaint, and the caret comes back into the right box — the
 * page's script RUN over the page as drawn.
 */

const prompt = (id: string, name: string, text: string, main = false): PromptPreset => ({ id, name, text, main });

function stateWith(prompts: readonly PromptPreset[], focus?: PanelFocus): PanelState {
  const chat: ChatSettings = {
    prompt: 'Explain', promptChoice: '', models: [], conflicts: [], unreadable: [], language: 'en', autoSend: 'keyboard', model: '', modelName: '', prompts,
  };

  return { ...panelState('reviewers'), chat, roles: { rows: [], texts: {}, serverVersion: '', perSide: false, stranded: [] }, ...(focus === undefined ? {} : { focus }) };
}

const AT_LOAD = ['[data-setting]', '[data-prompt]', '[data-command]', '[data-tab]', '[data-pane]'];

/** A box a test adds to the page beside what it drew: a password, a number, a command's own box. */
function box(type: string, id: string): PageNode {
  return new PageNode('input', { type, id });
}

interface Running {
  readonly page: Page;
  readonly tree: PageNode;
  readonly clock: PageClock;
  readonly answers: () => readonly Record<string, unknown>[];
}

/** The Settings page on `place`, running on a clock, with extra boxes in its document. */
function run(state: PanelState, place: string, extras: readonly PageNode[] = []): Running {
  const html = catalogHtml(state, 'test-nonce', place);
  const tree = pageTree(html);
  const clock = new PageClock();
  const texts = [...tree.find((node) => node.tagName === 'TEXTAREA' || node.tagName === 'INPUT'), ...extras];
  const page = runPageHtml(html, { ...selectorsOf(tree, AT_LOAD), 'textarea, input': texts }, clock, { value: undefined });

  return { page, tree, clock, answers: () => page.posted.filter((one) => one['type'] === 'repaintAnswer') };
}

const PROMPTS = [prompt('p1', 'Explain', 'The first.', true), prompt('p2', 'Review', 'The second.')];

const textOf = (tree: PageNode, id: string): PageNode =>
  tree.one((node) => node.tagName === 'TEXTAREA' && node.dataset.chpField === 'text' && node.parent?.dataset.chpId === id, `the text of ${id}`);

const typings = (page: Page): readonly Record<string, unknown>[] => page.posted.filter((one) => one['type'] === 'typing');

function ask(running: Running, n: number): boolean {
  running.page.message({ type: 'mayRepaint', n });

  return running.answers().at(-1)?.['busy'] === true;
}

test('a key just before the question gives busy, and two quiet seconds later it gives clear', () => {
  const running = run(stateWith(PROMPTS), 'chat');
  const text = textOf(running.tree, 'p1');
  bubbled(running.page, 'input', text);

  running.clock.advance(TYPING_QUIET_MS - 1);
  assert.equal(ask(running, 1), true, 'a key 1999 ms ago is typing');
  assert.equal(running.answers().at(-1)?.['n'], 1, 'the answer carries the number it answers');
  running.clock.advance(1);
  assert.equal(ask(running, 2), false);
  assert.equal(running.answers().at(-1)?.['n'], 2);
});

test('a password field takes part: the same report and the same busy answer', () => {
  const password = box('password', 'secret');
  const running = run(stateWith(PROMPTS), 'chat', [password]);

  bubbled(running.page, 'input', password);

  assert.deepEqual(typings(running.page).map((one) => one['id']), ['ctl|secret||']);
  assert.equal(ask(running, 1), true);
});

test('an input method\'s composition is busy for as long as it is open, however long that is', () => {
  const running = run(stateWith(PROMPTS), 'chat');
  const text = textOf(running.tree, 'p1');

  bubbled(running.page, 'compositionstart', text);
  running.clock.advance(10 * TYPING_QUIET_MS);
  assert.equal(ask(running, 1), true, 'a candidate still being chosen after ten quiet times is typing');

  bubbled(running.page, 'compositionend', text);
  assert.equal(ask(running, 2), true, 'the composition ending is the key that committed it');
  running.clock.advance(TYPING_QUIET_MS);
  assert.equal(ask(running, 3), false);
});

test('the first key after a pause is reported at once, and then at most every half second — the last key is never left unreported', () => {
  const running = run(stateWith(PROMPTS), 'chat');
  const text = textOf(running.tree, 'p1');

  bubbled(running.page, 'input', text);
  assert.equal(typings(running.page).length, 1, 'the first key waits for nothing');
  for (let key = 0; key < 4; key += 1) {
    running.clock.advance(50);
    bubbled(running.page, 'input', text);
  }
  assert.equal(typings(running.page).length, 1, 'keys inside the window are not each a message');

  running.clock.advance(TYPING_REPORT_MS);
  assert.equal(typings(running.page).length, 2, 'what was typed inside the window is reported when it closes');
  running.clock.advance(TYPING_REPORT_MS * 4);
  assert.equal(typings(running.page).length, 2, 'and nothing is sent while nobody types');
  bubbled(running.page, 'input', text);
  assert.equal(typings(running.page).length, 3, 'the next key after a pause is at once again');
});

test('a report owed to a box is dropped when focus leaves that box: it must not name the box the person has left', () => {
  const running = run(stateWith(PROMPTS), 'chat');
  const first = textOf(running.tree, 'p1');
  const second = textOf(running.tree, 'p2');

  bubbled(running.page, 'input', first);
  running.clock.advance(50);
  bubbled(running.page, 'input', first);
  running.page.fire('focusout', first, { relatedTarget: second });
  running.clock.advance(TYPING_REPORT_MS * 2);

  assert.equal(typings(running.page).length, 1, 'a trailing report for the box left was sent after the focus moved on');
});

test('a typing report names the control and the caret and carries no text', () => {
  const running = run(stateWith(PROMPTS), 'chat');
  const text = textOf(running.tree, 'p2');
  Object.assign(text, { selectionStart: 3, selectionEnd: 7, selectionDirection: 'backward', scrollTop: 88.4 });
  text.value = 'a very secret passphrase';

  bubbled(running.page, 'input', text);

  assert.deepEqual(typings(running.page), [{ type: 'typing', id: 'chatPresets|p2|prompt|text', start: 3, end: 7, direction: 'backward', scroll: 88 }]);
  assert.ok(!JSON.stringify(typings(running.page)).includes('passphrase'), 'the report carried the text');
});

/** What a control of each kind is called, and the box that holds it. */
const KINDS: readonly (readonly [string, string, (running: Running) => PageNode])[] = [
  ['a preset\'s words', 'chatPresets|p2|prompt|text', (running) => textOf(running.tree, 'p2')],
  ['a preset\'s name', 'chatPresets|p2|prompt|name', (running) => running.tree.one((node) => node.dataset.chpField === 'name' && node.parent?.parent?.dataset.chpId === 'p2', 'a preset name')],
];

for (const [what, id, boxOf] of KINDS) {
  test(`${what} reports its typing and focus under its own name, and the caret comes back into it`, () => {
    const first = run(stateWith(PROMPTS), 'chat');
    const there = boxOf(first);
    Object.assign(there, { selectionStart: 1, selectionEnd: 3 });
    bubbled(first.page, 'input', there);
    bubbled(first.page, 'focusin', there);
    assert.deepEqual(typings(first.page).map((one) => one['id']), [id]);
    assert.deepEqual(first.page.posted.filter((one) => one['type'] === 'focus').map((one) => one['id']), [id]);

    const back = run(stateWith(PROMPTS, { id, start: 1, end: 3 }), 'chat');
    assert.equal(boxOf(back).focused, true, `${what}: the caret did not come back`);
  });
}

test('a text area comes back with its selection\'s direction and how far it was scrolled', () => {
  const html = catalogHtml(stateWith(PROMPTS, { id: 'chatPresets|p1|prompt|text', start: 2, end: 6, direction: 'backward', scroll: 140 }), 'test-nonce', 'chat');
  const tree = pageTree(html);
  const text = textOf(tree, 'p1');
  const selections: unknown[][] = [];
  Object.assign(text, { setSelectionRange: (...args: unknown[]) => selections.push(args) });
  runPageHtml(html, { ...selectorsOf(tree, AT_LOAD), 'textarea, input': [text] }, new PageClock(), { value: undefined });

  assert.equal(text.focused, true);
  assert.deepEqual(selections, [[2, 6, 'backward']]);
  assert.equal(text.scrollTop, 140);
});

test('a number field is focused and nothing more: its caret is never read or set, because Chromium throws on both', () => {
  const number = box('number', 'counted');
  for (const name of ['selectionStart', 'selectionEnd', 'selectionDirection']) {
    Object.defineProperty(number, name, { get: () => { throw new Error(`the page read ${name} of a number field`); } });
  }
  Object.assign(number, { setSelectionRange: () => { throw new Error('the page set a caret in a number field'); } });
  const html = catalogHtml(stateWith(PROMPTS, { id: 'ctl|counted||', start: 2, end: 2 }), 'test-nonce', 'chat');
  const tree = pageTree(html);

  const page = runPageHtml(html, { ...selectorsOf(tree, AT_LOAD), 'textarea, input': [number] }, new PageClock(), { value: undefined });

  assert.equal(number.focused, true, 'a number field did not get its focus back');
  bubbled(page, 'input', number);
  bubbled(page, 'focusin', number);
  assert.deepEqual(typings(page).map(({ type, id, start, end }) => ({ type, id, start, end })), [{ type: 'typing', id: 'ctl|counted||', start: 0, end: 0 }]);
});

test('a removed or reordered preset never gets another one\'s focus: a row is found by its id, not its place', () => {
  const swapped = run(stateWith([PROMPTS[1]!, PROMPTS[0]!], { id: 'chatPresets|p1|prompt|text', start: 0, end: 0 }), 'chat');
  assert.equal(textOf(swapped.tree, 'p1').focused, true);
  assert.equal(textOf(swapped.tree, 'p2').focused, false, 'the first box of the list got the caret of the one that was first before');

  const removed = run(stateWith([PROMPTS[0]!], { id: 'chatPresets|p2|prompt|text', start: 0, end: 0 }), 'chat');
  assert.equal(textOf(removed.tree, 'p1').focused, false, 'the caret of a removed preset went to the one that took its place');
});

test('a command\'s own box reports under its id, and with no id it has no name to restore into', () => {
  const named = box('text', 'security-sample');
  const nameless = box('text', '');
  const running = run(stateWith(PROMPTS), 'chat', [named, nameless]);

  bubbled(running.page, 'input', named);
  bubbled(running.page, 'input', nameless);
  running.clock.advance(TYPING_REPORT_MS);

  assert.deepEqual(typings(running.page).map((one) => one['id']), ['ctl|security-sample||', '']);
  const back = catalogHtml(stateWith(PROMPTS, { id: 'ctl|security-sample||', start: 0, end: 0 }), 'test-nonce', 'chat');
  const tree = pageTree(back);
  runPageHtml(back, { ...selectorsOf(tree, AT_LOAD), 'textarea, input': [nameless, named] }, new PageClock(), { value: undefined });
  assert.equal(named.focused, true);
  assert.equal(nameless.focused, false);
});

test('a saved box is saved before the page answers: a text box in a setting saves when it is left, and a question may come first', () => {
  const html = catalogHtml(stateWith(PROMPTS), 'test-nonce', 'models');
  const tree = pageTree(html);
  const named = tree.find((node) => node.dataset.setting !== undefined && node.tagName === 'INPUT' && node.type === 'text')[0];
  assert.ok(named !== undefined, 'the Models tab draws no text setting to type in');
  const clock = new PageClock();
  const page = runPageHtml(html, { ...selectorsOf(tree, AT_LOAD), 'textarea, input': [named] }, clock, { value: undefined });
  named.value = 'typed, not yet left';

  page.message({ type: 'mayRepaint', n: 4 });

  const kinds = page.posted.map((one) => one['type']);
  assert.ok(kinds.indexOf('setting') >= 0, 'the typed value was not written before the answer');
  assert.ok(kinds.indexOf('setting') < kinds.indexOf('repaintAnswer'), 'the answer overtook the save it was waiting for');
});

test('a role\'s prompt box reports under its role and its prompt, and the caret comes back into that box and no other', () => {
  const first = run(stateWith(PROMPTS), 'reviews/roles');
  const promptBox = (running: Running, role: string): PageNode => running.tree.one(
    (node) => node.tagName === 'TEXTAREA' && node.dataset.field === 'text' && node.closest('[data-id]')?.dataset.id === role, `the prompt box of ${role}`);
  const there = promptBox(first, 'Architecture');
  const promptId = there.closest('[data-role-prompt]')?.dataset.rolePrompt ?? '';
  assert.notEqual(promptId, '', 'a role\'s prompt box carries no prompt id');

  bubbled(first.page, 'input', there);
  bubbled(first.page, 'focusin', there);

  const id = `roles|Architecture|${promptId}|text`;
  assert.deepEqual(typings(first.page).map((one) => one['id']), [id]);
  assert.deepEqual(first.page.posted.filter((one) => one['type'] === 'focus').map((one) => one['id']), [id]);
  const back = run(stateWith(PROMPTS, { id, start: 0, end: 0 }), 'reviews/roles');
  assert.equal(promptBox(back, 'Architecture').focused, true);
  assert.equal(promptBox(back, 'PlanCritique').focused, false, 'another role\'s box got the caret');
});

test('C a composition that opens in a box focused for a long time is reported at once, before any input event', () => {
  const running = run(stateWith(PROMPTS), 'chat');
  const text = textOf(running.tree, 'p1');
  running.clock.advance(60_000);

  bubbled(running.page, 'compositionstart', text);

  assert.equal(typings(running.page).length, 1, 'the host heard nothing of a composition, so it painted without asking');
  running.clock.advance(10 * TYPING_QUIET_MS);
  assert.equal(ask(running, 1), true, 'and the page still says busy when it is asked');
});
