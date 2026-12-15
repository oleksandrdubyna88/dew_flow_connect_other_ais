import { createRequire } from 'node:module';
import { join } from 'node:path';
import { build, type Plugin } from 'esbuild';

import { bundleText, ROOT } from './shellHarness';

/**
 * The pages module as it SHIPS, run against a fake editor (v2 epoch 4 E4 s1 t2).
 *
 * <p>The module is bundled with the options of its row in `scripts/bundle-entries.json` (`bundleText`), its list of pages replaced by a fixture, loaded with a
 * `require` that answers `vscode` with {@link fakeEditor}, and its `embedded`, `restorePanel` and `deactivate` are what the tests call. Nothing here reads the module's
 * source text: a panel that was opened twice, a message that was acted on and a policy that allows too much are all seen in what the fake editor was asked to do.</p>
 */

/** What a page definition is, as the module's own host file declares it; the fixture below is written against it. */
const FIXTURE = `
import type { PageDefinition } from './host';
export const heard: Record<string, unknown>[] = [];
(globalThis as Record<symbol, unknown>)[Symbol.for('coai.test.heard')] = heard;
const PAGES: readonly PageDefinition[] = [
  {
    id: 'demo',
    title: 'Demo page',
    messages: { ready: {}, echo: { text: { kind: 'string', max: 12 } }, count: { n: { kind: 'number' }, on: { kind: 'boolean' } } },
    handle: (message, send) => {
      heard.push(message);
      if (message.type === 'echo') {
        send({ type: 'echoed', text: message.text });
      }
      if (message.type === 'count' && message.n === -1) {
        throw new Error('the handler fails');
      }
    },
  },
  { id: 'second', title: 'Second page', messages: { ready: {} }, handle: () => undefined },
];
export const pagesFor = (_context: unknown): readonly PageDefinition[] => PAGES;
`;

export const fixtureRegistry = (): Plugin => ({
  name: 'fixture-registry',
  setup(b) {
    b.onResolve({ filter: /[/]registry$/ }, () => ({ path: 'registry', namespace: 'fixture' }));
    b.onLoad({ filter: /.*/, namespace: 'fixture' }, () => ({ contents: FIXTURE, loader: 'ts', resolveDir: join(ROOT, 'shell', 'modules', 'pages') }));
  },
});

export interface Disposable { dispose: () => void }

export interface FakePanel {
  readonly viewType: string;
  title: string;
  readonly options: Record<string, unknown>;
  readonly webview: {
    html: string;
    options: Record<string, unknown>;
    readonly cspSource: string;
    asWebviewUri: (uri: { fsPath: string }) => { fsPath: string; toString: () => string };
    onDidReceiveMessage: (listener: (message: unknown) => unknown) => Disposable;
    postMessage: (message: unknown) => Promise<boolean>;
  };
  /** Everything the host posted to the page. */
  readonly posted: unknown[];
  reveals: number;
  disposed: boolean;
  reveal: () => void;
  dispose: () => void;
  onDidDispose: (listener: () => unknown) => Disposable;
  /** The page says something to the host, as the webview delivers it. */
  say: (message: unknown) => Promise<void>;
}

export interface FakeEditor {
  readonly vscode: Record<string, unknown>;
  /** Every panel the editor was asked to create, in order. */
  readonly panels: FakePanel[];
  /** Every command the module ran, with its arguments, in order. */
  readonly executed: unknown[][];
}

const uri = (fsPath: string) => ({ fsPath, path: fsPath, scheme: 'file', toString: () => `file://${fsPath}` });

export function fakePanel(viewType: string, title: string, options: Record<string, unknown> = {}): FakePanel {
  const listeners: ((message: unknown) => unknown)[] = [];
  const disposers: (() => unknown)[] = [];
  const panel: FakePanel = {
    viewType,
    title,
    options,
    webview: {
      html: '',
      options: {},
      cspSource: 'https://csp-source.test',
      asWebviewUri: (one) => ({ fsPath: one.fsPath, toString: () => `https://webview.test${one.fsPath}` }),
      onDidReceiveMessage: (listener) => { listeners.push(listener); return { dispose: () => undefined }; },
      postMessage: async (message) => { if (panel.disposed) { return false; } panel.posted.push(message); return true; },
    },
    posted: [],
    reveals: 0,
    disposed: false,
    reveal: () => { panel.reveals += 1; },
    dispose: () => { if (!panel.disposed) { panel.disposed = true; for (const run of disposers) { run(); } } },
    onDidDispose: (listener) => { disposers.push(listener); return { dispose: () => undefined }; },
    say: async (message) => { for (const listener of listeners) { await listener(message); } },
  };

  return panel;
}

export function fakeEditor(): FakeEditor {
  const panels: FakePanel[] = [];
  const executed: unknown[][] = [];
  const vscode = {
    commands: { executeCommand: async (...args: unknown[]) => { executed.push(args); } },
    Uri: { file: uri, joinPath: (base: { fsPath: string }, ...rest: string[]) => uri(join(base.fsPath, ...rest)) },
    ViewColumn: { One: 1, Two: 2, Active: -1, Beside: -2 },
    window: {
      createWebviewPanel: (viewType: string, title: string, _column: unknown, options: Record<string, unknown>) => {
        const panel = fakePanel(viewType, title, options);
        panels.push(panel);

        return panel;
      },
      showErrorMessage: async () => undefined,
    },
  };

  return { vscode, panels, executed };
}

export interface PagesModule {
  readonly embedded: (context: unknown) => { readonly hear: (page: unknown, raw: unknown, send: (message: Record<string, unknown>) => void) => Promise<void>; readonly shown: (activePage: string | undefined) => void };
  readonly restorePanel: (context: unknown, panel: unknown, state: unknown) => unknown;
  readonly deactivate: () => unknown;
}

/** The pages module, bundled as it ships (its list of pages replaced by the fixture when `fixture` is true), loaded against `editor`. */
export async function loadPagesModule(editor: FakeEditor, fixture = true): Promise<PagesModule> {
  const code = await bundleText('pages', fixture ? [fixtureRegistry()] : []);
  const real = createRequire(join(ROOT, 'package.json'));
  const exported = { exports: {} as unknown };
  const run = new Function('module', 'exports', 'require', code);
  run(exported, exported.exports, (name: string) => (name === 'vscode' ? editor.vscode : real(name)));

  return exported.exports as PagesModule;
}

/** An `ExtensionContext` of the fake editor: the extension is at `/ext`. */
export const pagesContext = (): Record<string, unknown> => ({ subscriptions: [], extensionUri: uri('/ext'), extensionMode: 1 });

/** What the fixture's handler heard, in order. */
export const heardByTheFixture = (): Record<string, unknown>[] => ((globalThis as Record<symbol, unknown>)[Symbol.for('coai.test.heard')] as Record<string, unknown>[] | undefined) ?? [];

/** For a test that bundles something of its own with the options of a row. */
export { build };
