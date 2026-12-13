import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import { PAGE_IDS } from '../editorRedirects';
import { fakeEditor, fakePanel, heardByTheFixture, loadPagesModule, pagesContext } from './pagesHarness';

/**
 * The pages module, RUN as it ships (v2 epoch 4 E4 s1 t2; its pages became tabs of the Settings page in research/PLAN_settings_tabs.md): it makes no panel and no html — it HEARS the pages. A message from a page is checked by type and by
 * field before the host acts on it, and a page that is not on the list is not heard. The fake editor records what the module asked of it.
 */

const manifest = JSON.parse(readFileSync(join(process.cwd(), 'package.json'), 'utf8')) as { contributes: { commands: { command: string }[] }; activationEvents: string[] };

/** A page id and a raw message, heard by the module; what the page was answered. */
async function heard(module: Awaited<ReturnType<typeof loadPagesModule>>, page: unknown, raw: unknown): Promise<Record<string, unknown>[]> {
  const answers: Record<string, unknown>[] = [];
  await module.embedded(pagesContext()).hear(page, raw, (message) => { answers.push(message); });

  return answers;
}

test('a page id that is not on the list is not heard: nothing reaches a handler and nothing is answered, whatever the id is made of', async () => {
  const pages = await loadPagesModule(fakeEditor());

  for (const wrong of ['nope', '', 7, undefined, null, { id: 'demo' }, 'DEMO', 'demo ', '../demo', 'constructor', '__proto__']) {
    assert.deepEqual(await heard(pages, wrong, { type: 'ready' }), [], `the id ${JSON.stringify(wrong)} was answered`);
  }
  assert.deepEqual(heardByTheFixture(), [], 'a handler heard a message of a page that is not on the list');
});

test('the module makes no panel of its own: hearing a page opens nothing', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);

  await heard(pages, 'demo', { type: 'ready' });
  await heard(pages, 'second', { type: 'ready' });

  assert.equal(editor.panels.length, 0, 'hearing a page made a panel');
});

test('a message from a page is acted on only when its type is known and its fields are the right fields of the right kind; everything else does nothing', async () => {
  const pages = await loadPagesModule(fakeEditor());

  const refused: unknown[] = [
    undefined, null, 'ready', 5, true, [], ['ready'], {}, { type: 5 }, { type: 'nope' }, { type: 'constructor' }, { type: '__proto__' }, { type: 'toString' },
    { type: 'ready', extra: 1 },
    { type: 'echo' }, { type: 'echo', text: 5 }, { type: 'echo', text: 'x'.repeat(13) }, { type: 'echo', text: 'ok', more: 'no' },
    { type: 'count', n: '1', on: true }, { type: 'count', n: 1 }, { type: 'count', n: Number.NaN, on: true }, { type: 'count', n: Infinity, on: true }, { type: 'count', n: 1, on: 'yes' },
  ];
  for (const message of refused) {
    assert.deepEqual(await heard(pages, 'demo', message), []);
  }
  assert.deepEqual(heardByTheFixture(), [], 'a message that should have done nothing was acted on');

  await heard(pages, 'demo', { type: 'ready' });
  const echoed = await heard(pages, 'demo', { type: 'echo', text: 'x'.repeat(12) });
  await heard(pages, 'demo', { type: 'count', n: 2.5, on: false });
  assert.deepEqual(heardByTheFixture(), [{ type: 'ready' }, { type: 'echo', text: 'xxxxxxxxxxxx' }, { type: 'count', n: 2.5, on: false }]);
  assert.deepEqual(echoed, [{ type: 'echoed', text: 'xxxxxxxxxxxx' }]);
});

test('a handler that fails does not break the host: the page is told in one fixed sentence, the detail goes to the log, and the next message is heard', async () => {
  const pages = await loadPagesModule(fakeEditor());
  const logged: unknown[][] = [];
  const log = console.error;
  console.error = (...args: unknown[]): void => { logged.push(args); };
  try {
    const answers = await heard(pages, 'demo', { type: 'count', n: -1, on: true });

    assert.equal(answers.length, 1);
    assert.deepEqual(Object.keys(answers[0] as object).sort(), ['text', 'type']);
    assert.equal(answers[0]?.type, 'failed');
    assert.ok(!/the handler fails/.test(JSON.stringify(answers)), 'the text of the error went to the page');
    assert.ok(logged.some((line) => /the page demo failed on a count message/.test(String(line[0]))), 'the failure was not logged');
  } finally {
    console.error = log;
  }
  await heard(pages, 'demo', { type: 'ready' });
  assert.equal(heardByTheFixture().at(-1)?.type, 'ready');
});

test('a restored coaiPage tab of an older window is closed and Settings opens on the tab that holds its page; a tab that names no page is only closed', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);
  const context = pagesContext();

  for (const [page, place] of [['prompts', 'promptsCommands'], ['plans', 'plans']] as const) {
    const old = fakePanel('coaiPage', 'old title');
    await pages.restorePanel(context, old, { page });
    assert.equal(old.disposed, true, `a restored ${page} tab was kept`);
    assert.deepEqual(editor.executed.at(-1), ['coai.openSettings', place], `the ${page} tab did not open Settings at ${place}`);
  }
  const before = editor.executed.length;
  for (const state of [undefined, null, {}, { page: 'nope' }, { page: 7 }, 'plans', ['plans'], { page: 'constructor' }]) {
    const bad = fakePanel('coaiPage', 'old title');
    await pages.restorePanel(context, bad, state);
    assert.equal(bad.disposed, true, `a restored panel with the state ${JSON.stringify(state)} was kept`);
  }
  assert.equal(editor.executed.length, before, 'a tab that names no page opened Settings');
  assert.equal(editor.panels.length, 0, 'a restore made a panel of its own');
});

test('the pages of the real list are the ones coai.openPage redirects, each has a bundle row writing dist/pages/<id>.js, and the manifest keeps the command and the restore event', () => {
  const rows = (JSON.parse(readFileSync(join(process.cwd(), 'scripts', 'bundle-entries.json'), 'utf8')) as { bundles: { id: string; out: string }[] }).bundles;
  for (const id of Object.keys(PAGE_IDS)) {
    assert.ok(rows.some((row) => row.out === `dist/pages/${id}.js`), `the page ${id} has no bundle row writing dist/pages/${id}.js`);
  }
  assert.deepEqual(Object.keys(PAGE_IDS), ['prompts', 'plans']);
  for (const command of ['coai.openPage', 'coai.openPromptsPage', 'coai.showPlans']) {
    assert.ok(manifest.contributes.commands.some((one) => one.command === command), `package.json declares no ${command}`);
  }
  assert.ok(manifest.activationEvents.includes('onWebviewPanel:coaiPage'), 'a restored page tab would not start the extension');
});

test('the module starts nothing: it only answers; and it has no command', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);

  assert.equal(typeof pages.embedded, 'function');
  assert.equal(typeof pages.restorePanel, 'function');
  assert.equal((pages as unknown as Record<string, unknown>)['command'], undefined, 'the pages module still runs a command');
  assert.equal(pages.deactivate(), undefined);
  assert.equal(editor.panels.length, 0, 'loading the module opened a page');
});
