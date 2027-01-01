// The loader: one `require` per module id, memoised, with a timing mark. It reads no file itself —
// `require` does, when a command or a view first needs the module — and this file imports only `node:path`.
// Allowed inputs of the entry bundle: shell/entry.ts, lazy.ts, ids.ts, measure.ts, startMarks.ts (scripts/entry-firewall.mjs).
import { join } from 'node:path';
import type * as vscode from 'vscode';
import { LOADING, mark } from './measure';
import type { StartClaim } from './startMarks';
import { MODULE_LEGACY, MODULE_RUNTIME, MODULE_SESSIONS, SHELL_KEY_NAME } from './ids';

/** What the person did on the menu the sidebar module drew first, handed to the old code with the view (v2 E4). */
export interface SidebarHandOver {
  /** The sections they opened. */
  readonly opened: readonly string[];
  /** The sections they closed again. */
  readonly closed: readonly string[];
}

/** What every module under `dist/modules/<id>.js` exports; the shell calls these and nothing else. */
export interface ShellModule {
  /** Runs a command the shell registered; the answer goes back to `executeCommand`. */
  readonly command: (context: vscode.ExtensionContext, id: string, args: readonly unknown[]) => unknown;
  /** Resolves a view the shell registered a provider for. */
  readonly resolveView: (
    context: vscode.ExtensionContext,
    view: vscode.WebviewView,
    resolveContext: vscode.WebviewViewResolveContext,
    token: vscode.CancellationToken,
    /** Only the sidebar module gives it. */
    handOver?: SidebarHandOver,
  ) => void | Thenable<void>;
  /** Answers a `vscode://` link addressed to this extension. */
  readonly handleUri: (context: vscode.ExtensionContext, uri: vscode.Uri) => void | Thenable<void>;
  /** What `activate` hands to a test host: the module's own start-up, run once. */
  readonly start: (context: vscode.ExtensionContext) => unknown;
  /** What `deactivate` forwards, when the module was loaded. */
  readonly deactivate: () => Thenable<void> | undefined;
}

/**
 * What the sidebar module exports (v2 E4): it draws the sidebar's real menu at once, and hands the SAME view to the legacy module
 * (`legacy().resolveView`) after the page has said the menu is ready. `legacy` is the entry's own loader, so there is one copy of the old code and one
 * registration. `startChat` loads the chat module and starts it (the entry's own loader again): the sidebar module asks for it once the menu is ready, so the
 * chat's context keys appear without anybody opening a chat. `startInstall` does the same for the install module (binary check, `--setup-clients`): asked
 * once, after `menuReady`, never before it. `startSessions` attaches the SSH sessions again that were open in this window (issue #1221), at the same moment and once.
 */
export interface SidebarModule {
  readonly resolveSidebar: (
    context: vscode.ExtensionContext,
    view: vscode.WebviewView,
    resolveContext: vscode.WebviewViewResolveContext,
    token: vscode.CancellationToken,
    legacy: () => Promise<ShellModule>,
    startChat: () => Promise<unknown>,
    startInstall: () => Promise<unknown>,
    startSessions: () => Promise<unknown>,
  ) => void;
}

/**
 * What the chat module exports (v2 E4): the part of `ShellModule` that chat answers, and the one call other modules make into it.
 * The shell registers the chat commands and the `coaiChat` serializer once; their thunks load THIS module, not the legacy one.
 */
export interface ChatModule extends Pick<ShellModule, 'command' | 'start' | 'deactivate'> {
  /** Restores a `coaiChat` tab after a reload, from the chat store, without the sidebar and without the legacy module; once it has settled, asks (on a timer, once per host) for the install start. */
  readonly restorePanel: (context: vscode.ExtensionContext, panel: vscode.WebviewPanel, state: unknown) => void | Thenable<void>;
  /** The review page's `Chat` on a bug (the legacy sidebar's callback): puts the bug into a chat through the one chat registry. */
  readonly chooseFromBug: (context: vscode.ExtensionContext, chat: unknown) => Promise<void>;
}

/**
 * What the install module exports (v2 E4 story s5-install-module): the part of `ShellModule` the install work answers. `command` runs `coai.installServer`;
 * `start` is the once-per-activation work — the binary check and `coai-mcp --setup-clients` — which the shell asks for only after the sidebar's first
 * `menuReady` or the first command, never inside the cold start's M2 window.
 */
export type InstallModule = Pick<ShellModule, 'command' | 'start' | 'deactivate'>;

/** What the pages module gives the Settings host (`src/embeddedPages.ts` uses it; it is declared here because the shell may import nothing of `src`). */
export interface EmbeddedDoor {
  /** Takes what a page posted: the page id and the raw message; the answer goes through `send`. A handler's own failure is answered to the page; this rejects only for a defect. */
  readonly hear: (page: unknown, raw: unknown, send: (message: Readonly<Record<string, unknown>>) => void) => Promise<void>;
  /** Which page is the shown tab of a visible Settings panel — its id (`plans`, `prompts`) — or `undefined` when none is; the module tells the hosts that care. */
  readonly shown: (activePage: string | undefined) => void;
}

/**
 * What the pages module exports. The pages are tabs of the Settings page (v2 epoch 4 E4 and E5, moved by the "settings tabs" plan): `embedded` gives the Settings page the door to their hosts, and
 * `restorePanel` takes a `coaiPage` editor tab that an older window left behind, closes it and opens Settings on its tab. There is no `command` and no `start`: nothing of the pages runs until a tab is shown.
 */
export interface PagesModule extends Pick<ShellModule, 'deactivate'> {
  readonly restorePanel: (context: vscode.ExtensionContext, panel: vscode.WebviewPanel, state: unknown) => void | Thenable<void>;
  readonly embedded: (context: vscode.ExtensionContext) => EmbeddedDoor;
}

/**
 * What the sessions module exports (v2 epoch 4 E2): the part of `ShellModule` that the view of the SAVED sessions answers (its two commands), the rows of the
 * view, and the `TreeItem` of a row. A row is an opaque object here: the module makes it, and the entry only hands it back.
 */
export interface SessionsModule extends Pick<ShellModule, 'command' | 'deactivate'> {
  /** The rows under `element` (the root rows when it is `undefined`). `changed` asks the view to read its rows again; it is the same function every call. */
  readonly children: (element: object | undefined, changed: () => void, context: vscode.ExtensionContext) => Thenable<object[]>;
  /** Attaches the SSH sessions again that were open in this window before it was reloaded; once for each start of the window. */
  readonly restore: (context: vscode.ExtensionContext) => Promise<void>;
  /** The `TreeItem` of a row this module made. */
  readonly item: (element: object) => vscode.TreeItem;
}

/** What the start module exports (issue #1260). `claim` is there only in the first window of a start of VS Code. */
export interface StartModule {
  /**
   * Keeps the workspace of this window in the list of the last ones, or opens the chosen workspace when this is the first, empty window of a start. `hadSessions`: the window remembered saved sessions before the sessions
   * module started, which may forget them meanwhile.
   */
  readonly atStart: (context: vscode.ExtensionContext, claim: StartClaim | undefined, hadSessions: boolean) => Promise<void>;
}

/**
 * The provider of the saved-sessions view, made by the entry and loaded on its FIRST call: building it reads nothing and starts nothing, and the sessions
 * module (the creds MCP client, the controller) loads when the view first asks for its rows. `onDidChangeTreeData` only keeps the listeners, so the editor's
 * subscription at registration loads nothing either; the module fires them through the `changed` it is given.
 */
export function sessionsProvider(context: vscode.ExtensionContext): vscode.TreeDataProvider<object> {
  let listeners: readonly ((row: undefined) => void)[] = [];
  const changed = (): void => { for (const listener of listeners) { listener(undefined); } };
  const module = (): Promise<SessionsModule> => lazy<SessionsModule>(MODULE_SESSIONS);

  return {
    onDidChangeTreeData: (listener) => {
      listeners = [...listeners, listener];

      return { dispose: () => { listeners = listeners.filter((known) => known !== listener); } };
    },
    getChildren: (element) => module().then((loaded) => loaded.children(element, changed, context)),
    getTreeItem: (element) => module().then((loaded) => loaded.item(element)),
  };
}

/** What a `runtime` module exports: the one `HostRuntime` of the host (`src/runtimeState.ts`); this file never names its type. */
export interface RuntimeModule {
  readonly runtime: unknown;
}

/** What the loader publishes on `globalThis` under `Symbol.for(SHELL_KEY_NAME)`; `src/hostRuntime.ts` is the reader. */
export interface ShellHandle {
  /** The host's one runtime, from the memoised `runtime` module: the same object for every caller in every bundle. */
  readonly runtime: () => unknown;
  /** Loads a module by id through the loader, so a bundle that needs another module (the legacy sidebar's bug chat → chat) never requires it itself. */
  readonly module: <M>(id: string) => Promise<M>;
}

/** How long each module took to load: the measurement story (S2) reads this list. */
export interface LoadMark {
  readonly id: string;
  /** `performance.now()` when the load began. */
  readonly startedAt: number;
  /** Milliseconds `require` took. */
  readonly ms: number;
}

export const loadMarks: LoadMark[] = [];

const loading = new Map<string, Promise<unknown>>();
const loaded = new Map<string, unknown>();

/** The legacy module's marks keep their names (the measurement's table reads them); another module's carry its id, so two loads are two rows. */
const label = (name: string, id: string): string => (id === MODULE_LEGACY ? name : `${name}:${id}`);

/** Puts the loader's handle on `globalThis` once; bundles reach shared state through it (`src/hostRuntime.ts`). Nothing runs until a module is first loaded. */
function publish(): void {
  const holder = globalThis as unknown as Record<symbol, ShellHandle | undefined>;
  const key = Symbol.for(SHELL_KEY_NAME);
  if (holder[key] === undefined) {
    holder[key] = { runtime: () => loadNow<RuntimeModule>(MODULE_RUNTIME).runtime, module: lazy };
  }
}

/** The module, required now and memoised: a later call answers the same object. A load that threw is not remembered, so the next call tries again. */
function loadNow<M>(id: string): M {
  if (loaded.has(id)) {
    return loaded.get(id) as M;
  }
  publish();
  const startedAt = performance.now();
  mark(label('moduleRequire', id));
  // The module's own copy of measure.ts reads this when it evaluates, to name its `moduleEval` mark.
  const holder = globalThis as unknown as Record<symbol, string | undefined>;
  const outer = holder[LOADING];
  holder[LOADING] = id;
  let module: M;
  try {
    module = require(join(__dirname, 'modules', `${id}.js`)) as M;
  } finally {
    holder[LOADING] = outer;
  }
  mark(label('moduleLoaded', id));
  loadMarks.push({ id, startedAt, ms: performance.now() - startedAt });
  loaded.set(id, module);

  return module;
}

/** The module, loaded once; every later call answers the same promise. A load that failed is forgotten, so the next call tries again. */
export function lazy<M = ShellModule>(id: string): Promise<M> {
  let pending = loading.get(id) as Promise<M> | undefined;
  if (pending === undefined) {
    pending = new Promise<M>((resolve) => { resolve(loadNow<M>(id)); });
    pending.catch(() => { loading.delete(id); });
    loading.set(id, pending);
  }

  return pending;
}

/** The module when it has been loaded, else `undefined`: `deactivate` must not load what was never used. */
export function loadedModule<M = ShellModule>(id: string): M | undefined {
  return loaded.get(id) as M | undefined;
}
