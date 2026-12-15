import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CATALOG_TABS, placeOf } from '../catalogPlaces';
import { EDITOR_PLACES, PAGE_IDS, editorRedirects, placeOfPage } from '../editorRedirects';
import { sourceOf } from './sourceReading';

/**
 * E5.1 step 4 of research/PLAN_one_model_catalog.md: the Review roles, Gate commands and Chat presets tabs are deleted, and
 * the commands that opened them stay (the Gate commands one went with the commands in v2 E3.S2) for one more release as REDIRECTS — each opens the Settings page at the
 * place that holds its editor now, so a keybinding or a habit of somebody's still lands somewhere useful (the plan
 * round's finding 0).
 *
 * <p>One row per command, naming ITS OWN place: a table that checked only "some Settings place opened" would pass with
 * the wires crossed. (Until step 5 removed the preview switch, each redirect also made the slot paint the new page.)</p>
 */

const ROWS: readonly (readonly [command: string, place: string])[] = [
  ['coai.editRoles', 'reviews/roles'],
  ['coai.editChatPresets', 'chat'],
  ['coai.openPromptsPage', 'promptsCommands'],
  ['coai.showPlans', 'plans'],
];

/** The redirects registered against a recording opener. */
function registered() {
  const handlers = new Map<string, (...args: unknown[]) => void>();
  const opened: string[] = [];
  editorRedirects((command, run) => { handlers.set(command, run); return command; }, (place) => { opened.push(place); });

  return { handlers, opened };
}

for (const [command, place] of ROWS) {
  test(`${command} opens the Settings page at ${place}`, () => {
    const { handlers, opened } = registered();
    const run = handlers.get(command);
    assert.ok(run !== undefined, `${command} is not registered as a redirect`);

    run();

    assert.deepEqual(opened, [place], `${command} did not open its own place`);
  });
}

test('exactly these commands are redirected — none added, none dropped', () => {
  assert.deepEqual([...registered().handlers.keys()].sort(), [...ROWS.map(([command]) => command), 'coai.openPage'].sort());
});

test('coai.openPage opens the Settings tab of the page its argument names, and refuses any other id with the legal ones', () => {
  const { handlers, opened } = registered();
  const run = handlers.get('coai.openPage');
  assert.ok(run !== undefined);

  run('plans');
  run('prompts');

  assert.deepEqual(opened, ['plans', 'promptsCommands']);
  for (const stray of [undefined, 'nonsense', '', 42, 'constructor', '__proto__']) {
    assert.throws(() => { run(stray); }, /legal pages: prompts, plans/, `${JSON.stringify(stray)} was not refused`);
  }
  assert.deepEqual(opened, ['plans', 'promptsCommands'], 'a refused id opened a place');
  assert.equal(placeOfPage('plans'), 'plans');
});

test('the extension registers these commands through the redirects, never through a page of their own', () => {
  const extension = sourceOf('extension.ts');

  // `ok` over `match`: a failure names the wiring, not the whole of `extension.ts`.
  assert.ok(extension.includes('editorRedirects('), 'the extension does not register the redirects');
  for (const [command] of ROWS) {
    assert.ok(!extension.includes(`registerCommand('${command}'`), `${command} is still registered to open a page of its own`);
  }
});

test('the page ids are derived from the tab rows: every tab that names a module maps that module to its own place, and nothing else is a page', () => {
  const rows = CATALOG_TABS.filter((tab) => tab.module !== undefined);

  assert.deepEqual(PAGE_IDS, Object.fromEntries(rows.map((tab) => [tab.module, tab.id])));
  assert.ok(rows.length >= 2, 'the tab list names no page, so nothing was compared');
  for (const [id, place] of Object.entries(PAGE_IDS)) {
    assert.equal(placeOf(place, 'models'), place, `the place of the page ${id} is not a place of the Settings page`);
    assert.equal(placeOfPage(id), place);
  }
  assert.equal(EDITOR_PLACES['coai.openPromptsPage'], PAGE_IDS['prompts']);
  assert.equal(EDITOR_PLACES['coai.showPlans'], PAGE_IDS['plans']);
});
