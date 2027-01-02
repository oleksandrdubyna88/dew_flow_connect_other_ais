import fsp from 'node:fs/promises';
import { existsSync, mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, relative } from 'node:path';
import { mock } from 'node:test';
import type { PanelProvider } from '../panelProvider';
import type { RoundsLogPanel } from '../roundsLogPanel';
import type { RoundsPage } from '../roundsPage';
import type { ProcessHandle } from '../processLauncher';
import { ownedTemp } from './ownedTemp';
import { extensionContext, installEditor, recordingEditor } from './shellHarness';

/**
 * The real `PanelProvider` in a made-up editor whose slow things — files, processes, the network — answer only as a test says (issue #1291).
 *
 * <p>Nothing of the machine is read: the home and the data folder are fresh folders, a process is never started and a request never sent. Each of them is a
 * {@link World.says}: `file:` a path in the data folder, `run:` the program and its arguments, `net:` an address. Load this file FIRST: it puts the editor in
 * the place of `vscode` before the provider is required.</p>
 */

/** This question is never answered. */
export const NEVER = Symbol('never');

/** What a question is answered with: its text, an error, never, or — undefined — what the scratch disk holds (a file), nothing (a program, an address). */
type Answer = string | Error | typeof NEVER | Promise<string> | undefined;

export interface World {
  says: (what: string) => Answer;
  /** Every question asked so far, in order. */
  readonly asked: string[];
}

const HOME = ownedTemp('panel-home');
export const DATA = join(HOME, 'data');
mkdirSync(DATA);
Object.assign(process.env, { HOME, USERPROFILE: HOME, CODEX_HOME: join(HOME, 'codex'), COAI_DATA_DIR: DATA });

const world: World = { says: () => undefined, asked: [] };

const never = (): Promise<never> => new Promise(() => undefined);

/** The answer to one question; `otherwise` when the test says nothing about it. */
async function ask<T>(what: string, otherwise: () => T | Promise<T>, from: (text: string) => T): Promise<T> {
  world.asked.push(what);
  const said = world.says(what);
  if (said === NEVER) {
    return never();
  }
  if (said instanceof Error) {
    throw said;
  }

  return said === undefined ? otherwise() : from(await said);
}

const nameOf = (path: string): string => relative(HOME, path).replaceAll('\\', '/');

class FileSystemError extends Error {
  constructor(readonly code: string) { super(code); }
}

const gone = (): never => { throw new FileSystemError('FileNotFound'); };

/** `vscode.workspace.fs` over the scratch home; a file the test speaks for is there. */
const editorDisk = {
  readFile: ({ fsPath }: { fsPath: string }) => ask(`file:${nameOf(fsPath)}`, () => (existsSync(fsPath) ? new Uint8Array(readFileSync(fsPath)) : gone()), (text) => new TextEncoder().encode(text)),
  stat: ({ fsPath }: { fsPath: string }) => ask(`file:${nameOf(fsPath)}`, () => (existsSync(fsPath) ? { type: 1, mtime: 1, size: 1 } : gone()), () => ({ type: 1, mtime: 1, size: 1 })),
  readDirectory: ({ fsPath }: { fsPath: string }) => ask<[string, number][]>(`file:${nameOf(fsPath)}`, () => (existsSync(fsPath) ? readdirSync(fsPath).map((name) => [name, 1]) : []), () => []),
  writeFile: async ({ fsPath }: { fsPath: string }, bytes: Uint8Array) => { writeFileSync(fsPath, bytes); },
  createDirectory: async ({ fsPath }: { fsPath: string }) => { mkdirSync(fsPath, { recursive: true }); },
  rename: async (from: { fsPath: string }, to: { fsPath: string }) => { await fsp.rename(from.fsPath, to.fsPath); },
  delete: async ({ fsPath }: { fsPath: string }) => { await fsp.rm(fsPath, { recursive: true, force: true }); },
};

/** Node's own disk: what it is asked about the data folder goes through the same question. */
function holdNodesDisk(): void {
  const disk = fsp as unknown as Record<string, (path: unknown, ...rest: unknown[]) => Promise<unknown>>;
  for (const name of ['access', 'stat', 'readFile', 'readdir', 'open']) {
    const real = disk[name]!.bind(fsp);
    disk[name] = (path, ...rest) => (String(path).startsWith(DATA) ? ask<unknown>(`file:${nameOf(String(path))}`, () => real(path, ...rest), () => real(path, ...rest)) : real(path, ...rest));
  }
}

/** A program that prints what the test says and ends, with another code than 0 when that is `exit:<code>`; one the test does not speak for cannot be started. */
function program(target: string, args: readonly string[]): ProcessHandle {
  const answer = ask<string | undefined>(`run:${[target.split(/[\\/]/).at(-1), ...args].join(' ')}`, () => undefined, (text) => text).catch(() => undefined);
  const when = (then: (text: string) => void, otherwise = (): void => undefined): void => { void answer.then((text) => { (text === undefined ? otherwise : () => { then(text); })(); }); };
  const off = (): void => undefined;

  return {
    pid: 0, writeLine: () => true, writeAndEnd: () => true, stderrTail: () => '', kill: off,
    onStdout: (listener) => { when((text) => { listener(exitOf(text) === 0 ? text : ''); }); return off; }, onLine: (listener) => { when((text) => { text.split('\n').forEach(listener); }); return off; },
    onExit: (listener) => { when((text) => { listener(exitOf(text)); }); }, onError: (listener) => { when(off, () => { listener('not there'); }); },
    terminate: () => Promise.resolve({ clean: true } as Awaited<ReturnType<ProcessHandle['terminate']>>),
  };
}

const exitOf = (text: string): number => Number(/^exit:(\d+)$/.exec(text)?.[1] ?? 0);

const settings = new Map<string, unknown>();
const shipped = new Map(Object.entries((JSON.parse(readFileSync(join(process.cwd(), 'package.json'), 'utf8')) as { contributes: { configuration: unknown } }).contributes.configuration as object)
  .flatMap(([, part]) => Object.entries(((part as { properties?: Record<string, { default?: unknown }> }).properties ?? (part as Record<string, { default?: unknown }>))))
  .filter(([name]) => name.startsWith('coai.')).map(([name, one]) => [name.slice('coai.'.length), one.default]));
let changed: () => void = () => undefined;

const configuration = {
  get: (key: string, fallback?: unknown) => settings.get(key) ?? shipped.get(key) ?? fallback,
  has: (key: string) => settings.has(key),
  inspect: (key: string) => ({ key, defaultValue: shipped.get(key), globalValue: settings.get(key) }),
  update: async (key: string, value: unknown) => { settings.set(key, value); setImmediate(() => { changed(); }); },
};

const editor = recordingEditor();
Object.assign(editor.vscode, { FileSystemError, FileType: { Unknown: 0, File: 1, Directory: 2 } });
Object.assign(editor.vscode['workspace'] as object, { fs: editorDisk, getConfiguration: () => configuration });
Object.assign(editor.vscode['Disposable'] as object, { from: () => ({ dispose: () => undefined }) });
installEditor(editor);
holdNodesDisk();
global.fetch = (async (url: unknown) => ask(`net:${String(url)}`, () => { throw new Error('no network in a test'); }, (text) => new Response(text))) as typeof fetch;

/* eslint-disable @typescript-eslint/no-require-imports -- these load only after the editor stands in the place of `vscode` */
(require('../processLauncher') as { launch: unknown }).launch = program;
const { PanelProvider: Provider } = require('../panelProvider') as { PanelProvider: typeof PanelProvider };
const { RoundsPage: Rounds } = require('../roundsPage') as { RoundsPage: typeof RoundsPage };
const { RoundsLogPanel: LogPanel } = require('../roundsLogPanel') as { RoundsLogPanel: typeof RoundsLogPanel };
const { bindRoles } = require('../rolesHost') as { bindRoles: (context: unknown) => void };
const { bindChatPresets } = require('../chatPresetsHost') as { bindChatPresets: (context: unknown) => void };
const { FeaturesCache } = require('../binaryFeatures') as typeof import('../binaryFeatures');
/* eslint-enable @typescript-eslint/no-require-imports */

/** A page as VS Code would hold it: the documents it was given, what was posted to it, and a way to speak as it. */
export interface Page {
  readonly documents: string[];
  readonly posted: Record<string, unknown>[];
  say(message: Record<string, unknown>): void;
}

function page(): { readonly view: never; readonly page: Page } {
  const documents: string[] = [];
  const posted: Record<string, unknown>[] = [];
  let hear: (message: unknown) => void = () => undefined;
  const silent = (): { dispose(): void } => ({ dispose: () => undefined });
  const webview = {
    cspSource: 'test', options: {}, asWebviewUri: (one: unknown) => one, postMessage: async (one: Record<string, unknown>) => { posted.push(one); return true; },
    onDidReceiveMessage: (listener: typeof hear) => { hear = listener; return silent(); },
    get html() { return documents.at(-1) ?? ''; }, set html(text: string) { documents.push(text); },
  };
  const view = { visible: true, webview, reveal: silent, show: silent, onDidDispose: silent, onDidChangeViewState: silent, onDidChangeVisibility: silent };

  return { view: view as never, page: { documents, posted, say: (message) => { hear(message); } } };
}

export interface Rig {
  readonly provider: PanelProvider;
  readonly settings: Map<string, unknown>;
  readonly memory: { get(key: string): unknown; update(key: string, value: unknown): Promise<void> };
  openSettings(): Page;
  openSidebar(): Page;
  /** The Review rounds page, as the command opens it. */
  openRounds(): { readonly page: Page; readonly rounds: RoundsPage };
}

/** A provider of its own on a fresh editor's settings. `installed` is whether a coai-mcp file stands in this side's storage. */
export function panel(says: World['says'], own: Record<string, unknown> = {}): Rig {
  world.says = says;
  world.asked.length = 0;
  settings.clear();
  Object.entries(own).forEach(([key, value]) => settings.set(key, value));
  const context = extensionContext(HOME, 3);
  bindRoles(context);
  bindChatPresets(context);
  const provider = new Provider(context as never, { fsPath: DATA, path: DATA, scheme: 'file' } as never);
  provider.useFeatures(new FeaturesCache(() => undefined));
  changed = () => { void provider.render(); };

  return {
    provider, settings, memory: context['globalState'] as Rig['memory'],
    openSettings: () => { const one = page(); provider.attachSettings(one.view); return one.page; },
    openRounds: () => {
      const one = page();
      Object.assign(editor.vscode['window'] as object, { createWebviewPanel: () => one.view });
      const rounds = new Rounds(new LogPanel({ onVisible: () => undefined } as never), provider, () => DATA);
      rounds.show();
      one.page.say({ type: 'ready' });

      return { page: one.page, rounds };
    },
    openSidebar: () => { const one = page(); provider.resolveWebviewView(one.view); return one.page; },
  };
}

export const askedSoFar = (): readonly string[] => world.asked;

/** What a person reads on the page, without its tags, scripts and styles. */
export const words = (html: string): string => html.replace(/<(script|style)\b[\s\S]*?<\/\1>/g, ' ').replace(/<[^>]*>/g, ' ').replaceAll('&#39;', '\'').replace(/\s+/g, ' ');

const truly = globalThis.setTimeout;

// The clock of the code under test is the test's own, for the whole file: a read that hangs reaches its limit when a test says so, and no timer holds the process.
// Never given back between two tests: the made-up timers are numbered anew then, and what the last test still clears would be a timer of the next one.
mock.timers.enable({ apis: ['setTimeout', 'setInterval', 'Date'], now: 1_800_000_000_000 });

/** A few milliseconds for the code under test, and a real moment for the scratch disk. */
export async function turn(): Promise<void> {
  mock.timers.tick(5);
  await new Promise((resolve) => { truly(resolve, 1); });
}

/** Turns until `done`; a thing that never comes is a failure that says which. */
export async function until(what: string, done: () => boolean): Promise<void> {
  for (let turns = 0; turns < 1500; turns += 1) {
    if (done()) {
      return;
    }
    await turn();
  }
  throw new Error(`never came: ${what}`);
}
