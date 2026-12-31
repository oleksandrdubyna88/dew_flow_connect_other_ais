import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as nodeCrypto from 'node:crypto';
import { readFileSync } from 'node:fs';
import * as nodePath from 'node:path';
import { join } from 'node:path';
import { test } from 'node:test';
import { build } from 'esbuild';
import { MENU_SECTIONS } from '../sidebarMenu';
import { type DomElement } from './pageDom';
import { runMenuPage } from './menuPageHarness';

/**
 * The sidebar draws its REAL MENU before the old code loads, and the cold start ends when that menu works (v2 E4; owner rule 2026-11-23).
 *
 * <p><b>RUN, not read.</b> The sidebar module is BUNDLED the way `npm run bundle` builds it and called with a fake view. Every page it writes is RUN on the
 * shared DOM shim (`pageDom.ts`, through `menuPageHarness.ts`), and what the page posts is delivered to the module's listener as the webview delivers it. The
 * old code and chat are fakes whose loads are held open: a menu that waited for either would leave these tests with nothing to look at.</p>
 */

const ROOT = process.cwd();
const MARKS = Symbol.for('coai.measure.marks');

interface Config {
  readonly common: Record<string, unknown>;
  readonly bundles: readonly { readonly id: string; readonly entry: string }[];
}

/** One of `bundle-entries.json`'s bundles, built in memory with the options `npm run bundle` uses, and evaluated with the Node modules a module may require. */
async function bundled(id: string, require_: (name: string) => unknown): Promise<Record<string, unknown>> {
  const config = JSON.parse(readFileSync(join(ROOT, 'scripts', 'bundle-entries.json'), 'utf8')) as Config;
  const bundle = config.bundles.find((one) => one.id === id);
  assert.ok(bundle !== undefined, `bundle-entries.json has no ${id} bundle`);
  const result = await build({ absWorkingDir: ROOT, entryPoints: [bundle.entry], outfile: 'unused.js', bundle: true, write: false, logLevel: 'silent', ...config.common });
  const file = result.outputFiles[0];
  assert.ok(file !== undefined, 'esbuild produced no output');
  const holder = { exports: {} as Record<string, unknown> };
  new Function('module', 'exports', 'require', '__dirname', file.text)(holder, holder.exports, require_, join(ROOT, 'dist', 'modules'));

  return holder.exports;
}

const realRequire = (name: string): unknown => {
  if (name === 'node:crypto' || name === 'crypto') {
    return nodeCrypto;
  }
  throw new Error(`the sidebar module may not load ${name}`);
};

type Listener = (message: unknown) => void;

/** A view as the host hands one over: html and options to write, one message listener to add, one disposal to hear. */
function fakeView() {
  const listeners: Listener[] = [];
  const disposals: (() => void)[] = [];
  const webview = {
    html: '',
    options: undefined as unknown,
    onDidReceiveMessage: (listener: Listener) => {
      listeners.push(listener);

      return { dispose: () => { listeners.splice(listeners.indexOf(listener), 1); } };
    },
    postMessage: () => Promise.resolve(true),
  };
  const view = { webview, onDidDispose: (listener: () => void) => { disposals.push(listener); return { dispose: () => undefined }; } };

  return {
    view,
    listening: () => listeners.length,
    hear: (message: unknown) => { for (const listener of [...listeners]) listener(message); },
    dispose: () => { for (const listener of disposals) listener(); },
  };
}

type Fake = ReturnType<typeof fakeView>;

/** Runs the menu the view now holds; what the page posts reaches the view's listener at once, as the webview delivers it. */
function showMenu(fake: Fake) {
  return runMenuPage(fake.view.webview.html, (message) => { fake.hear(message); });
}

/** Timers a test runs by hand, so "the moment after menuReady" and "the fallback" are moments the test chooses. */
function manualTimers() {
  const pending: { readonly run: () => void; readonly ms: number; cancelled: boolean }[] = [];

  return {
    setTimeout: (run: () => void, ms: number) => { const timer = { run, ms, cancelled: false }; pending.push(timer); return timer; },
    clearTimeout: (timer: unknown) => { if (timer !== undefined) (timer as { cancelled: boolean }).cancelled = true; },
    /** Runs every live timer whose delay is at most `ms`, shortest first, and the ones they start. */
    advance: (ms: number) => {
      for (let again = true; again;) {
        const due = pending.filter((one) => !one.cancelled && one.ms <= ms).sort((a, b) => a.ms - b.ms);
        again = due.length > 0;
        for (const timer of due) { timer.cancelled = true; timer.run(); }
      }
    },
    live: () => pending.filter((one) => !one.cancelled).length,
  };
}

const marksNow = (): string[] => ((globalThis as unknown as Record<symbol, { name: string }[] | undefined>)[MARKS] ?? []).map((one) => one.name);

type HandOver = { readonly opened: readonly string[]; readonly closed: readonly string[] } | undefined;

interface Sidebar {
  readonly resolveWith: (seams: unknown, context: unknown, view: unknown, resolveContext: unknown, token: unknown, legacy: () => Promise<unknown>, chat: () => Promise<unknown>, install: () => Promise<unknown>, sessions: () => Promise<unknown>) => void;
  readonly resolveSidebar: (context: unknown, view: unknown, resolveContext: unknown, token: unknown, legacy: () => Promise<unknown>, chat: () => Promise<unknown>, install: () => Promise<unknown>, sessions: () => Promise<unknown>) => void;
  readonly FALLBACK_MS: number;
}

const loadSidebar = async (): Promise<Sidebar> => (await bundled('sidebar', realRequire)) as unknown as Sidebar;

/** The old code as a fake: loading it is a promise the test holds open, and it records what it was handed and which marks existed when it was asked for. */
function heldLegacy() {
  const calls: { view: unknown; handOver: HandOver }[] = [];
  const askedAfter: string[][] = [];
  let loads = 0;
  let load!: (module: unknown) => void;
  let fail!: (error: unknown) => void;
  const loading = new Promise<unknown>((resolve, reject) => { load = resolve; fail = reject; });

  return {
    legacy: () => { loads += 1; askedAfter.push(marksNow()); return loading; },
    loads: () => loads,
    askedAfter,
    calls,
    finish: () => { load({ resolveView: (_context: unknown, view: unknown, _resolve: unknown, _token: unknown, handOver: HandOver) => { calls.push({ view, handOver }); } }); },
    fail: (error: unknown) => { fail(error); },
  };
}

/** Chat as a fake: it records that it was started, and which marks existed when it was. */
function fakeChat(outcome: 'starts' | 'throws' = 'starts') {
  const startedAfter: string[][] = [];

  return {
    chat: () => { startedAfter.push(marksNow()); return outcome === 'starts' ? Promise.resolve({}) : Promise.reject(new Error('chat is broken')); },
    started: () => startedAfter.length,
    startedAfter,
  };
}

const settle = (): Promise<void> => new Promise((resolve) => { setImmediate(resolve); });
const SEAMS = (timers: ReturnType<typeof manualTimers>, logged: string[] = []) => ({ setTimeout: timers.setTimeout, clearTimeout: timers.clearTimeout, log: (message: string) => { logged.push(message); } });
const CONTEXT = {};
/** The install work as a fake that is never asked for in the tests that are not about it. */
const NO_INSTALL = (): Promise<unknown> => Promise.resolve({});

/** The ids and visible words of the section headers a page drew, in order. */
const headersOf = (sections: readonly DomElement[]): { id: string | null; title: string }[] => sections.map((one) => ({ id: one.getAttribute('data-section'), title: one.querySelector('summary')?.textContent.trim() ?? '' }));

/* ---------------------------------------------------------------------------------------------- *
 * The module: paints the menu, hands the view to the old code AFTER menuReady, starts chat after it.
 * ---------------------------------------------------------------------------------------------- */

test('the menu is written before anything is loaded; menuReady is marked before the old code is asked for, and neither the old code nor chat runs inside the message handler', async () => {
  const sidebar = await loadSidebar();
  const fake = fakeView();
  const old = heldLegacy();
  const chat = fakeChat();
  const timers = manualTimers();
  const before = marksNow().length;

  sidebar.resolveWith(SEAMS(timers), CONTEXT, fake.view, {}, {}, old.legacy, chat.chat, NO_INSTALL, NO_INSTALL);

  assert.deepEqual(fake.view.webview.options, { enableScripts: true }, 'the options are the old provider\'s own, so its later assignment is no change');
  assert.deepEqual(headersOf(runMenuPage(fake.view.webview.html).sections()), MENU_SECTIONS.map((one) => ({ id: one.id, title: one.title })), 'the page the view holds is the menu');
  assert.equal(old.loads() + chat.started(), 0, 'nothing else is loaded while the menu is being written');

  const page = showMenu(fake);
  assert.deepEqual(page.posted.map((one) => one['type']), ['ready', 'menuReady']);
  assert.equal(old.loads() + chat.started(), 0, 'the message handler loaded nothing: the work is on a timer after it');
  assert.deepEqual(marksNow().slice(before), ['firstPaint', 'ready', 'menuReady'], 'first paint, ready, menuReady — nothing of the old code before the end of the start');

  timers.advance(0);
  assert.equal(old.loads(), 1, 'the old code is loaded in the background once the menu is ready');
  assert.equal(chat.started(), 1, 'and so is chat, so its context keys appear without anyone opening a chat');
  assert.ok(old.askedAfter[0]?.includes('menuReady') && chat.startedAfter[0]?.includes('menuReady'), 'both were asked for AFTER the menuReady mark existed');
  assert.equal(fake.listening(), 1, 'the module still listens until the old code has the view, so a press in between is not lost');
  old.finish();
  await settle();
  assert.equal(old.calls.length, 1);
  assert.equal(old.calls[0]?.view, fake.view, 'the SAME view, not a copy: there is no second registration');
  assert.equal(fake.listening(), 0, 'now the old provider is the view\'s only reader');
});

/* ---------------------------------------------------------------------------------------------- *
 * The shell's entry: the sidebar module first, the old code as the fallback, chat through its own loader.
 * ---------------------------------------------------------------------------------------------- */

async function entryProvider(modules: Record<string, unknown>) {
  const config = JSON.parse(readFileSync(join(ROOT, 'scripts', 'bundle-entries.json'), 'utf8')) as Config;
  const bundle = config.bundles.find((one) => one.id === 'extension');
  assert.ok(bundle !== undefined);
  const code = (await build({ absWorkingDir: ROOT, entryPoints: [bundle.entry], outfile: 'unused.js', bundle: true, write: false, logLevel: 'silent', ...config.common })).outputFiles[0]?.text ?? '';
  let provider: { resolveWebviewView: (view: unknown, resolveContext: unknown, token: unknown) => Promise<unknown> } | undefined;
  const disposable = { dispose: () => undefined };
  const api = {
    commands: { registerCommand: () => disposable },
    window: { registerTreeDataProvider: () => disposable, registerWebviewViewProvider: (_id: string, given: typeof provider) => { provider = given; return disposable; }, registerWebviewPanelSerializer: () => disposable, registerUriHandler: () => disposable },
    env: {}, version: '1',
  };
  const fakeRequire = (name: string): unknown => {
    if (name === 'vscode') return api;
    if (name === 'node:path' || name === 'path') return nodePath;
    const found = Object.entries(modules).find(([id]) => name.endsWith(`${id}.js`));
    if (found === undefined) throw new Error(`no module ${name}`);
    if (found[1] instanceof Error) throw found[1];

    return found[1];
  };
  const holder = { exports: {} as { activate?: (context: unknown) => unknown } };
  new Function('module', 'exports', 'require', '__dirname', 'process', code)(holder, holder.exports, fakeRequire, join(ROOT, 'dist'), { env: {}, platform: 'linux' });
  const subscriptions: { readonly dispose: () => unknown }[] = [];
  holder.exports.activate?.({ subscriptions });
  // The window of this test ends at once: the timer of the window's start (issue #1221) must not outlive the test.
  subscriptions.forEach((one) => { one.dispose(); });
  assert.ok(provider !== undefined, 'the entry registered no view provider');

  return provider;
}

test('the entry resolves the sidebar through the sidebar module and gives it the entry\'s own loaders of the old code and of chat; it loads neither itself', async () => {
  const calls: string[] = [];
  const legacyModule = { resolveView: () => { calls.push('legacy.resolveView'); } };
  const chatModule = { start: (context: unknown) => { calls.push(`chat.start:${String(context !== undefined)}`); return {}; } };
  let handed: (() => Promise<unknown>) | undefined;
  let startChat: (() => Promise<unknown>) | undefined;
  const provider = await entryProvider({
    sidebar: {
      resolveSidebar: (_c: unknown, view: unknown, _r: unknown, _t: unknown, legacy: () => Promise<unknown>, chat: () => Promise<unknown>) => {
        calls.push(`sidebar.resolveSidebar:${String((view as { id: string }).id)}`);
        handed = legacy;
        startChat = chat;
      },
    },
    legacy: legacyModule,
    chat: chatModule,
  });
  await provider.resolveWebviewView({ id: 'view-1' }, {}, {});

  assert.deepEqual(calls, ['sidebar.resolveSidebar:view-1'], 'the old code and chat are not touched by the entry: the sidebar module decides when');
  assert.equal(await handed?.(), legacyModule, 'the loader it was given is the entry\'s own, and answers the one legacy module');
  await startChat?.();
  assert.deepEqual(calls, ['sidebar.resolveSidebar:view-1', 'chat.start:true'], 'the chat loader loads the chat module and STARTS it, which is what puts its context keys in place');
});

/* ---------------------------------------------------------------------------------------------- *
 * The install work (v2 E4 story s5-install-module): never inside the start, once after the first menuReady.
 * ---------------------------------------------------------------------------------------------- */

/** The install work as a fake: it records that it was started, and which marks existed when it was. */
function fakeInstall(outcome: 'starts' | 'throws' = 'starts') {
  const startedAfter: string[][] = [];

  return {
    install: () => { startedAfter.push(marksNow()); return outcome === 'starts' ? Promise.resolve({}) : Promise.reject(new Error('install is broken')); },
    started: () => startedAfter.length,
    startedAfter,
  };
}

test('the install work, and the SSH sessions that come back (issue #1221), start AFTER menuReady, on a timer, never inside the message handler, and only once', async () => {
  const sidebar = await loadSidebar();
  const fake = fakeView();
  const old = heldLegacy();
  const install = fakeInstall();
  const sessions = fakeInstall();
  const timers = manualTimers();

  sidebar.resolveWith(SEAMS(timers), CONTEXT, fake.view, {}, {}, old.legacy, fakeChat().chat, install.install, sessions.install);
  assert.equal(install.started() + sessions.started(), 0, 'nothing of either while the menu is written');

  showMenu(fake);
  assert.equal(install.started() + sessions.started(), 0, 'the message handler that carries menuReady started neither: they are on a timer after it');
  timers.advance(0);
  assert.equal(install.started(), 1, 'the install work starts once the menu is ready');
  assert.equal(sessions.started(), 1, 'and so do the sessions');
  assert.ok([install, sessions].every((one) => one.startedAfter[0]?.includes('menuReady')), 'they were asked for AFTER the menuReady mark existed, so they are outside the M2 window');

  // A second menuReady (a page that says it twice) and the fallback timer start nothing more.
  fake.hear({ type: 'menuReady' });
  timers.advance(sidebar.FALLBACK_MS + 1000);
  assert.deepEqual([install.started(), sessions.started()], [1, 1], 'each runs once per activation, not once per message');
});
