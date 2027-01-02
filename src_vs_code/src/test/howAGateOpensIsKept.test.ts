import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { catalogHtml } from '../catalogPage';
import { DEFAULT_GATE_VIEW, GATE_VIEW_WORDS, gateViewChange, gateViewFrom } from '../gateView';
import { storedPage } from '../gatePageShown';
import type { GatePanelHost } from '../gatePanel';
import type { GateRow } from '../gatesList';
import { GateWorld, builtPage } from './gateKitWorld';
import { compileScript, mappedBundle } from './mappedScript';
import { DomDocument } from './pageDom';
import { panelState } from './panelPageHarness';
import { bubbled, pageTree, selectorsOf } from './pageTree';
import { runPageHtml } from './pageScriptHarness';

/**
 * Issue #1263: what the person says about a gate page, in the gear menu or on the Settings page, is how the NEXT gate opens. A
 * miss is a setting that works until the page is closed, one page that writes an old answer over a newer one, or a note that is
 * lost because a page was drawn again.
 */

const ROW: GateRow = {
  fileId: 'abc123.design-1', gate: 'design', repo: '/work/repo', branch: 'feat/beds', title: 'Beds', created: '2026-12-29T10:00:00Z', state: 'waiting',
  path: '/data/gate.html', sha256: 'a'.repeat(64), pageScriptHash: 'sha256-x', frameScriptHash: 'sha256-y', recommended: 'v1', cards: [],
  side: { key: 'server:one', label: 'one' },
};

test('a choice in the gear is how the next gate opens; a refused one is not, and no page is drawn again for it', async () => {
  const bundle = mappedBundle(process.cwd(), 'gatePanel', 'src/gatePanel.ts', { format: 'cjs', platform: 'node', external: ['vscode'] });
  const shim = { exports: {} as Record<string, unknown> };
  const opened: { html: string; drawn: number; heard: (message: unknown) => void; told: unknown[]; close: () => void }[] = [];
  const listeners = new Set<(change: unknown) => void>();
  const workspace = { onDidChangeConfiguration: (hear: (change: unknown) => void) => { listeners.add(hear); return { dispose: () => { listeners.delete(hear); } }; } };
  const createWebviewPanel = (): unknown => {
    const one = { html: '', drawn: 0, heard: (_message: unknown): void => undefined, told: [] as unknown[], close: (): void => undefined };
    opened.push(one);
    return {
      webview: {
        get html() { return one.html; },
        set html(html: string) { one.html = html; one.drawn += 1; },
        onDidReceiveMessage: (hear: (message: unknown) => void) => { one.heard = hear; },
        postMessage: (message: unknown) => { one.told.push(message); return Promise.resolve(true); },
      },
      reveal() { /* shown */ },
      onDidDispose: (closed: () => void) => { one.close = closed; },
    };
  };
  const real = require;
  compileScript(bundle.text, ['module', 'exports', 'require'], bundle.url)(shim, shim.exports,
    (name: string) => (name === 'vscode' ? { ViewColumn: { Active: -1 }, workspace, window: { createWebviewPanel } } : real(name) as unknown));
  const { openGatePanel } = shim.exports as unknown as typeof import('../gatePanel');

  const kept: Record<string, unknown> = {};
  const saved: unknown[] = [];
  let refuses = false;
  let slow = Promise.resolve();
  const host: GatePanelHost = {
    executable: () => '', latest: () => undefined, onChoice() { /* nothing is chosen here */ }, language: () => 'en', session: () => undefined,
    copyNumber() { /* not here */ }, goTo() { /* not here */ }, others: { page: (of) => Promise.resolve(storedPage(of, builtPage('gate-design.html'))), choose: () => assert.fail('nothing is chosen') },
    view: () => gateViewFrom((setting) => kept[setting]),
    keepView: async (change) => {
      saved.push(change);
      await slow;
      if (!refuses) { kept[change.setting] = change.value; }
    },
  };
  const open = async (fileId: string): Promise<{ texts: string | null; screens: string | null }> => {
    await openGatePanel({ ...ROW, fileId }, host);
    const body = new DomDocument(opened.at(-1)!.html).body!;
    return { texts: body.getAttribute('data-texts'), screens: body.getAttribute('data-screens') };
  };
  const say = async (page: number, set: unknown, value: unknown): Promise<void> => {
    opened[page]!.heard({ type: 'view', set, value });
    await new Promise((resolve) => { setImmediate(resolve); });
  };

  assert.deepEqual(await open('a.design-1'), DEFAULT_GATE_VIEW);
  assert.deepEqual(await open('b.design-1'), DEFAULT_GATE_VIEW);
  const drawn = (): number[] => opened.slice(0, 2).map((one) => one.drawn);
  assert.deepEqual(drawn(), [1, 1]);
  // Two pages that were opened with the same view: the second one's answer takes nothing of the first one's back.
  await say(0, 'texts', 'wide');
  await say(1, 'screens', 'buttons');
  assert.deepEqual(saved, [{ setting: 'gateTexts', value: 'wide' }, { setting: 'gateScreens', value: 'buttons' }]);
  assert.deepEqual(await open('c.design-1'), { texts: 'wide', screens: 'buttons' });
  for (const page of [0, 1]) {
    assert.deepEqual(opened[page]!.told.at(-1), { type: 'kept', texts: 'wide', screens: 'buttons' }, 'every open menu says what is kept');
  }

  refuses = true;
  const heardBefore = [0, 1].map((page) => opened[page]!.told.length);
  await say(0, 'texts', 'narrow');
  assert.deepEqual([0, 1].map((page) => opened[page]!.told.slice(heardBefore[page])), [0, 1].map(() => [{ type: 'kept', texts: 'wide', screens: 'buttons' }]), 'the menu goes back to what is kept');
  assert.deepEqual(await open('d.design-1'), { texts: 'wide', screens: 'buttons' });
  const before = saved.length;
  await say(0, 'texts', 'huge');
  await say(0, 'gateLanguage', 'ru');
  assert.equal(saved.length, before, 'a word nobody knows is never saved');

  // Two quick presses: the second waits for the first, and no menu is told anything between them.
  refuses = false;
  let done = (): void => undefined;
  slow = new Promise((resolve) => { done = resolve; });
  const told = opened.map((one) => one.told.length);
  await say(0, 'texts', 'narrow');
  await say(0, 'texts', 'hidden');
  assert.equal(saved.length, before + 1);
  done();
  await say(0, 'none', 'none');
  opened.forEach((one, page) => { assert.deepEqual(one.told.slice(told[page]), [{ type: 'kept', texts: 'hidden', screens: 'buttons' }], `gate ${page}`); });

  // The same settings were changed on the Settings page or in VS Code's own settings; another setting is no news for a gate.
  const changed = async (setting: string): Promise<void> => {
    listeners.forEach((hear) => { hear({ affectsConfiguration: (asked: string) => asked === setting }); });
    await new Promise((resolve) => { setImmediate(resolve); });
  };
  for (const [setting, value, now] of [['gateTexts', 'wide', { texts: 'wide', screens: 'buttons' }], ['gateScreens', 'list', { texts: 'wide', screens: 'list' }]] as const) {
    kept[setting] = value;
    const count = opened[1]!.told.length;
    await changed(`coai.${setting}`);
    assert.deepEqual(opened[1]!.told.slice(count), [{ type: 'kept', ...now }]);
  }
  const quiet = opened[1]!.told.length;
  await changed('coai.gateLanguage');
  assert.equal(opened[1]!.told.length, quiet);
  assert.deepEqual(drawn(), [1, 1], 'no page was drawn again through all of it: a note being written stays');
  opened.slice(1).forEach((one) => { one.close(); });
  assert.equal(listeners.size, 1, 'a gate is still open');
  opened[0]!.close();
  assert.equal(listeners.size, 0, 'with the last gate the settings are no longer listened to');
});

test('the Settings page asks the same two questions, and its press says the setting and the value', () => {
  const html = catalogHtml(panelState('reviewers', { gateView: { texts: 'narrow', screens: 'list' } }), 'test-nonce', 'reviews/stages');
  const tree = pageTree(html);
  const page = runPageHtml(html, selectorsOf(tree, ['[data-setting]', '[data-prompt]', '[data-command]', '[data-tab]', '[data-pane]']), undefined, { value: undefined });
  for (const [setting, now, next] of [['gateTexts', 'narrow', 'wide'], ['gateScreens', 'list', 'buttons']] as const) {
    const radio = (value: string) => tree.one((node) => node.dataset.setting === setting && node.value === value, `${setting} ${value}`);
    assert.equal(radio(now).checked, true);
    radio(next).checked = true;
    bubbled(page, 'change', radio(next));
    const { key, value } = page.posted.filter((one) => one['type'] === 'setting').at(-1)!;
    assert.deepEqual([key, value], [setting, next]);
  }
});

test('a page shows exactly the words the settings know, and an unknown one is the default', () => {
  const menu = new GateWorld(builtPage('gate-design.html')).doc.querySelectorAll('[data-keep]');
  for (const question of ['texts', 'screens'] as const) {
    const offered = menu.filter((one) => one.getAttribute('data-keep') === question).map((one) => one.value);
    assert.deepEqual(offered, GATE_VIEW_WORDS[question]);
    assert.ok(offered.every((one) => gateViewChange(question, one)?.value === one));
  }
  assert.deepEqual(gateViewFrom(() => 'Wide '), DEFAULT_GATE_VIEW);
});
