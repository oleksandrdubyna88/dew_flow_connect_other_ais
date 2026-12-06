import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import { fakeEditor, fakePanel, heardByTheFixture, loadPagesModule, pagesContext } from './pagesHarness';

/**
 * The pages module, RUN as it ships (v2 epoch 4 E4 s1 t2): one command `coai.openPage` with a page id from a fixed list, one panel for each page id, a strict content
 * policy, and a message from a page that is checked by type and by field before the host acts on it. The fake editor records what the module asked of it.
 */

const OPEN = 'coai.openPage';
const manifest = JSON.parse(readFileSync(join(process.cwd(), 'package.json'), 'utf8')) as { contributes: { commands: { command: string }[] }; activationEvents: string[] };

test('an unknown page id is refused with the legal ids, and no panel is made; so is a call with no id or a thing that is not text', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);

  for (const wrong of ['nope', '', 7, undefined, null, { id: 'demo' }, 'DEMO', 'demo ', '../demo']) {
    await assert.rejects(async () => pages.command(pagesContext(), OPEN, [wrong]), (error: Error) => /demo/.test(error.message) && /second/.test(error.message), `the id ${JSON.stringify(wrong)} was not refused with the legal ids`);
  }
  await assert.rejects(async () => pages.command(pagesContext(), OPEN, []), /demo, second/);
  assert.equal(editor.panels.length, 0, 'a panel was made for an id that is not on the list');
});

test('a page that is open is shown again, not opened a second time; a closed page opens again', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);
  const context = pagesContext();

  await pages.command(context, OPEN, ['demo']);
  await pages.command(context, OPEN, ['demo']);
  await pages.command(context, OPEN, ['demo']);
  assert.equal(editor.panels.length, 1, 'the same page was opened more than once');
  assert.equal(editor.panels[0]?.reveals, 2, 'an open page was not shown again');

  await pages.command(context, OPEN, ['second']);
  assert.equal(editor.panels.length, 2, 'a second page id did not get a panel of its own');

  editor.panels[0]?.dispose();
  await pages.command(context, OPEN, ['demo']);
  assert.equal(editor.panels.length, 3, 'a page that was closed did not open again');
  assert.equal(editor.panels[2]?.title, 'Demo page');
});

test('the panel is the one type coaiPage with scripts on and the one folder dist/pages as its only local resource root', async () => {
  const editor = fakeEditor();
  await (await loadPagesModule(editor)).command(pagesContext(), OPEN, ['demo']);
  const panel = editor.panels[0];

  assert.ok(panel !== undefined);
  assert.equal(panel.viewType, 'coaiPage');
  assert.equal(panel.options.enableScripts, true);
  assert.deepEqual((panel.options.localResourceRoots as { fsPath: string }[]).map((one) => one.fsPath), [join('/ext', 'dist', 'pages')]);
  assert.notEqual(panel.options.retainContextWhenHidden, true, 'a hidden page keeps its context, which a page of text does not need');
});

test('the page html has a content policy with one nonce for the one script and the two stylesheets, and allows nothing else; every address is the extension\'s own', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);
  await pages.command(pagesContext(), OPEN, ['demo']);
  const html = editor.panels[0]?.webview.html ?? '';

  const policy = /<meta http-equiv="Content-Security-Policy" content="([^"]*)">/.exec(html)?.[1] ?? '';
  const nonce = /script-src 'nonce-([A-Za-z0-9_-]{22,})'/.exec(policy)?.[1] ?? '';
  assert.notEqual(nonce, '', `no nonce in the policy: ${policy}`);
  assert.equal(policy, `default-src 'none'; script-src 'nonce-${nonce}'; style-src 'nonce-${nonce}'`);
  assert.ok(!/unsafe-inline|unsafe-eval|\*|https?:|data:/.test(policy), `the policy allows too much: ${policy}`);

  const scripts = [...html.matchAll(/<script\b([^>]*)>/gi)].map((one) => one[1] ?? '');
  assert.equal(scripts.length, 1, 'the page has more than one script');
  assert.match(scripts[0] ?? '', new RegExp(`nonce="${nonce}"`));
  assert.match(scripts[0] ?? '', /src="https:\/\/webview\.test\/ext\/dist\/pages\/demo\.js"/);
  const links = [...html.matchAll(/<link\b([^>]*)>/gi)].map((one) => one[1] ?? '');
  assert.equal(links.length, 2, 'the page does not link exactly two stylesheets');
  assert.deepEqual(links.map((one) => /href="([^"]*)"/.exec(one)?.[1]).sort(), ['https://webview.test/ext/dist/pages/kit.css', 'https://webview.test/ext/dist/pages/pages.css']);
  for (const link of links) {
    assert.match(link, new RegExp(`nonce="${nonce}"`));
    assert.match(link, /rel="stylesheet"/);
  }
  assert.ok(!/<style\b|\sstyle=|\son[a-z]+=|<iframe|<img|<form|<base/i.test(html), 'the page has an inline style, an inline handler or an element that loads');
  assert.equal([...html.matchAll(/\s(?:src|href)=/g)].length, 3, 'the page has an address besides the script and the two stylesheets');

  await pages.command(pagesContext(), OPEN, ['second']);
  const other = /script-src 'nonce-([^']+)'/.exec(editor.panels[1]?.webview.html ?? '')?.[1];
  assert.notEqual(other, nonce, 'two pages share a nonce');
});

test('a message from a page is acted on only when its type is known and its fields are the right fields of the right kind; everything else does nothing', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);
  await pages.command(pagesContext(), OPEN, ['demo']);
  const panel = editor.panels[0];
  assert.ok(panel !== undefined);

  const refused: unknown[] = [
    undefined, null, 'ready', 5, true, [], ['ready'], {}, { type: 5 }, { type: 'nope' }, { type: 'constructor' }, { type: '__proto__' }, { type: 'toString' },
    { type: 'ready', extra: 1 },
    { type: 'echo' }, { type: 'echo', text: 5 }, { type: 'echo', text: 'x'.repeat(13) }, { type: 'echo', text: 'ok', more: 'no' },
    { type: 'count', n: '1', on: true }, { type: 'count', n: 1 }, { type: 'count', n: Number.NaN, on: true }, { type: 'count', n: Infinity, on: true }, { type: 'count', n: 1, on: 'yes' },
  ];
  for (const message of refused) {
    await panel.say(message);
  }
  assert.deepEqual(heardByTheFixture(), [], 'a message that should have done nothing was acted on');
  assert.deepEqual(panel.posted, []);

  await panel.say({ type: 'ready' });
  await panel.say({ type: 'echo', text: 'x'.repeat(12) });
  await panel.say({ type: 'count', n: 2.5, on: false });
  assert.deepEqual(heardByTheFixture(), [{ type: 'ready' }, { type: 'echo', text: 'xxxxxxxxxxxx' }, { type: 'count', n: 2.5, on: false }]);
  assert.deepEqual(panel.posted, [{ type: 'echoed', text: 'xxxxxxxxxxxx' }]);
});

test('a handler that fails does not break the panel: the page is told in one fixed sentence, and the next message is heard', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);
  await pages.command(pagesContext(), OPEN, ['demo']);
  const panel = editor.panels[0];
  assert.ok(panel !== undefined);

  await panel.say({ type: 'count', n: -1, on: true });
  assert.equal(panel.posted.length, 1);
  assert.deepEqual(Object.keys(panel.posted[0] as object).sort(), ['text', 'type']);
  assert.equal((panel.posted[0] as { type: string }).type, 'failed');
  assert.ok(!/the handler fails/.test(JSON.stringify(panel.posted)), 'the text of the error went to the page');
  await panel.say({ type: 'ready' });
  assert.equal(heardByTheFixture().at(-1)?.type, 'ready');
});

test('a restored panel is taken over when its state names a legal page, and closed when it names none', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);
  const context = pagesContext();

  const good = fakePanel('coaiPage', 'old title');
  await pages.restorePanel(context, good, { page: 'second' });
  assert.equal(good.disposed, false);
  assert.match(good.webview.html, /Content-Security-Policy/);
  assert.equal(good.title, 'Second page');
  assert.equal(editor.panels.length, 0, 'a restore made a panel of its own');
  await pages.command(context, OPEN, ['second']);
  assert.equal(editor.panels.length, 0, 'a page that was restored was opened a second time');
  assert.equal(good.reveals, 1);

  for (const state of [undefined, null, {}, { page: 'nope' }, { page: 7 }, 'second', ['second']]) {
    const bad = fakePanel('coaiPage', 'old title');
    await pages.restorePanel(context, bad, state);
    assert.equal(bad.disposed, true, `a restored panel with the state ${JSON.stringify(state)} was kept`);
  }
});

test('the real list of pages holds only ids with a page bundle in bundle-entries.json, and the manifest declares the command and the activation event', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor, false);
  const rows = (JSON.parse(readFileSync(join(process.cwd(), 'scripts', 'bundle-entries.json'), 'utf8')) as { bundles: { id: string; out: string }[] }).bundles;
  let legal: string[] = [];
  try {
    await pages.command(pagesContext(), OPEN, ['no-such-page']);
  } catch (error) {
    legal = (/legal pages: (.*)$/.exec((error as Error).message)?.[1] ?? '').split(', ').filter((one) => one !== '');
  }
  for (const id of legal) {
    assert.ok(rows.some((row) => row.out === `dist/pages/${id}.js`), `the page ${id} has no bundle row writing dist/pages/${id}.js`);
  }
  assert.ok(manifest.contributes.commands.some((one) => one.command === OPEN), 'package.json declares no coai.openPage');
  assert.ok(manifest.activationEvents.includes('onWebviewPanel:coaiPage'), 'a restored page would not start the extension');
});

test('the module loads no other module of the extension and starts nothing: it only answers the command', async () => {
  const editor = fakeEditor();
  const pages = await loadPagesModule(editor);

  assert.equal(typeof pages.command, 'function');
  assert.equal(typeof pages.restorePanel, 'function');
  assert.equal(pages.deactivate(), undefined);
  assert.equal(editor.panels.length, 0, 'loading the module opened a page');
});
