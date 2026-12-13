import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { createContext, Script } from 'node:vm';
import { build, type Plugin } from 'esbuild';

import { DomDocument, type DomElement } from './pageDom';
import { compileScript, mappedBundle } from './mappedScript';

/**
 * Runs a page of the kit as it SHIPS (v2 epoch 4 E4 s1 t3): the minified browser bundle of its row in `scripts/bundle-entries.json` — built with the options of that row, the
 * ones `npm run bundle` uses, and written where `npm run bundle` writes it — against a DOM. A test clicks, types, presses a key, delivers a message from the host and reads
 * what a person would read; it never reads the page's source. The DOM is `pageDom.ts`, the one every page test of this package shares. A page is a tab of the Settings page
 * (research/PLAN_settings_tabs.md): its bundle registers `window.coaiEmbedded[id]`, and this harness does what the Settings page's script does — calls `mount(root, connection, saved)` with a
 * connection of its own, so `posted` is what the page said, `deliver` is what the host says to it and `states` is what it asked to keep. It follows `bundledPage.test.ts`: bundled and minified, not compiled.
 *
 * <p>E5 uses this for its page. The page is given three names, `document`, `window` and `acquireVsCodeApi` (which THROWS: a page never takes the editor's API), and models nothing else of a browser. It runs in the test's own
 * process and realm (`new Function`, or `vm.compileFunction` for the mapped bundle: `mappedScript.ts`), so a global of Node is still reachable from it: that is not a sandbox, and a page script is the repository's own code.</p>
 *
 * <p><b>Every step has a ceiling of time that THROWS</b> ({@link bounded}): starting the page, a message, a click, a text typed, a key — and every scenario that
 * {@link behaviour} runs. A page that loops does not give the event loop back, so no timeout of the test runner can stop it, and a loop that allocates takes the machine's
 * memory first (2026-12-05: 13.5 GB, twice, and the out-of-memory killer took WSL down). `aRunawayPageIsStopped.test.ts` proves each bound trips.</p>
 */

export const ROOT = process.cwd();

/** The longest ONE step of a page may run: its start, a message delivered, a click, a text typed, a key pressed. A step of the Plans page over 355 items takes milliseconds. */
export const PAGE_STEP_MS = 5_000;

/** The longest one scenario of {@link behaviour} may run on one page. The longest of the Plans page took about 180 ms on 2026-12-05. */
export const SCENARIO_MS = 10_000;

const CALL = new Script('call()');
const holder: { call: () => unknown } = { call: (): unknown => undefined };
createContext(holder);

/**
 * Runs `work` with a ceiling of `ms` milliseconds, and THROWS an error that names `what` and the ceiling when it runs past it. The ceiling is Node's own: a script run in a
 * `vm` context with `timeout` is stopped by a watchdog that ends whatever JavaScript is running in the isolate — functions of this realm that the script called included —
 * so a loop that never gives the event loop back IS stopped. A ceiling inside another works; the one that ran out is the one that throws. What `work` throws comes out as it
 * was thrown. Only what runs before `work` returns is bounded: a promise it returns is not followed.
 */
export function bounded<T>(what: string, ms: number, work: () => T): T {
  const outer = holder.call;
  holder.call = work;
  try {
    return CALL.runInContext(holder, { timeout: ms }) as T;
  } catch (error) {
    if ((error as { code?: unknown } | null)?.code === 'ERR_SCRIPT_EXECUTION_TIMEOUT') {
      throw new Error(`${what} ran longer than ${ms} ms and was stopped (a bound of runPage.ts): a loop that does not end, or an assertion that prints a whole page`, { cause: error });
    }
    throw error;
  } finally {
    holder.call = outer;
  }
}

interface Row {
  readonly id: string;
  readonly entry: string;
  readonly out: string;
  readonly budgetBytes?: number;
  readonly options?: Record<string, unknown>;
}

interface Config {
  readonly common: Record<string, unknown>;
  readonly bundles: readonly Row[];
}

const config = (): Config => JSON.parse(readFileSync(join(ROOT, 'scripts', 'bundle-entries.json'), 'utf8')) as Config;

/** The row of a page (`page-<id>`), or a failure that names the rows there are. */
export function pageRow(id: string): Row {
  const all = config().bundles;
  const row = all.find((one) => one.id === `page-${id}`);
  if (row === undefined) {
    throw new Error(`bundle-entries.json has no row page-${id}; the page rows are ${all.filter((one) => one.id.startsWith('page-')).map((one) => one.id).join(', ') || '(none)'}`);
  }

  return row;
}

/** The options `npm run bundle` builds a row with (`scripts/bundle-lib.mjs` `optionsFor`). */
const optionsOf = (row: Row, all: Config) => ({ absWorkingDir: ROOT, entryPoints: [row.entry], outfile: row.out, bundle: true, metafile: true, logLevel: 'silent' as const, ...all.common, ...row.options });

/**
 * The page's bundle text. With no `plugins` it is the bundle `npm run bundle` makes: built with the row's options, WRITTEN to the row's `out`, and read back from there.
 * With `plugins` (a test planting a defect to see its own check fail) it is built in memory and written nowhere.
 */
export async function pageBundle(id: string, plugins: readonly Plugin[] = []): Promise<string> {
  const all = config();
  const row = pageRow(id);
  if (plugins.length === 0) {
    await build({ ...optionsOf(row, all), write: true });

    return readFileSync(join(ROOT, row.out), 'utf8');
  }
  const result = await build({ ...optionsOf(row, all), write: false, plugins: [...plugins] });
  const file = result.outputFiles.find((one) => one.path.endsWith('.js'));
  assert.ok(file !== undefined, 'esbuild produced no output');

  return file.text;
}

/** The bundle of a page as `npm run bundle` makes it, written (with an inline source map) where the coverage tool can map it back to the page's sources; see `mappedScript.ts`. */
export function pageBundleMapped(id: string): { readonly text: string; readonly url: string } {
  const row = pageRow(id);

  return mappedBundle(ROOT, row.id, row.entry, optionsOf(row, config()));
}

export interface PageRun {
  readonly document: DomDocument;
  /** Everything the page posted to the host, in order. */
  readonly posted: Record<string, unknown>[];
  /** What the page asked to keep (`connection.save`), in order, each as the page gave it. */
  readonly states: Record<string, unknown>[];
  /** What the Settings page would hand the NEXT mount of this page: every record kept so far, merged the way `connection.save` merges (a key given again replaces the one before; `null` clears a key). */
  saved: () => Record<string, unknown>;
  /** How many listeners the page has asked the connection to hear the host with. */
  listening: () => number;
  /** The host says something to the page, as the Settings page hands it on. */
  deliver: (message: unknown) => void;
  /** A press, as a browser delivers it: the element, every ancestor, then the document. */
  click: (element: DomElement) => void;
  /** Sets the value of an input and fires `input`. */
  type: (element: DomElement, text: string) => void;
  /** A key press at an element: the element and every ancestor hear a `keydown` with the key. Answers the event, so a test can see whether the page took it (`defaultPrevented`). */
  key: (element: DomElement, key: string) => { readonly defaultPrevented: boolean };
  /** Every element of the page matching a selector (a tag, `#id`, `.class`, `[attr]` or `[attr="v"]`, compounded). */
  all: (selector: string) => DomElement[];
  /** The one element matching a selector, or a failure that says how many did. */
  one: (selector: string) => DomElement;
  /** The one button whose text is exactly `label`, or a failure that names the buttons there are. */
  button: (label: string) => DomElement;
  /** Everything a person can read in the page. */
  text: () => string;
}

/**
 * Runs the page. `plugins` plants a defect into the build (see {@link pageBundle}); `script` runs a bundle you already have; `stepMs` is the ceiling of each step
 * ({@link PAGE_STEP_MS} when not given; a test of the bound gives a short one).
 */
export async function runPage(id: string, options: { readonly plugins?: readonly Plugin[]; readonly script?: string; readonly stepMs?: number; readonly saved?: unknown } = {}): Promise<PageRun> {
  // The bundle `npm run bundle` makes runs from a file with a source map, so the coverage reaches the page's sources; a defect planted in memory, or a script handed in, has no file.
  const mapped = options.script === undefined && (options.plugins ?? []).length === 0 ? pageBundleMapped(id) : undefined;
  const script = options.script ?? mapped?.text ?? await pageBundle(id, options.plugins ?? []);
  const document = new DomDocument('<html><body><div id="root"></div></body></html>');
  const posted: Record<string, unknown>[] = [];
  const states: Record<string, unknown>[] = [];
  const listeners: ((message: unknown) => void)[] = [];
  const win: { coaiEmbedded?: Record<string, { mount: (root: unknown, connection: unknown, saved: unknown) => void }> } = {};
  const acquireVsCodeApi = (): never => { throw new Error('a page must never call acquireVsCodeApi: the Settings page hands it a connection'); };
  const kept: Record<string, unknown> = typeof options.saved === 'object' && options.saved !== null ? structuredClone(options.saved) as Record<string, unknown> : {};
  const connection = {
    post: (message: Record<string, unknown>): void => { posted.push(message); },
    onMessage: (listener: (message: unknown) => void): void => { listeners.push(listener); },
    save: (record: Record<string, unknown>): void => {
      states.push(structuredClone(record));
      for (const [key, value] of Object.entries(record)) {
        if (value === null) { delete kept[key]; } else { kept[key] = structuredClone(value); }
      }
    },
  };

  const stepMs = options.stepMs ?? PAGE_STEP_MS;
  const step = <T>(what: string, work: () => T): T => bounded(what, stepMs, work);
  step('starting the page', () => compileScript(script, ['document', 'window', 'acquireVsCodeApi'], mapped?.url)(document, win, acquireVsCodeApi));
  const entry = win.coaiEmbedded?.[id];
  assert.ok(entry !== undefined, `the bundle of page-${id} registered no window.coaiEmbedded.${id}`);
  const root = document.getElementById('root');
  assert.ok(root !== null);
  step('mounting the page', () => { entry.mount(root, connection, options.saved); });

  const all = (selector: string): DomElement[] => document.querySelectorAll(selector);
  const one = (selector: string): DomElement => {
    const found = all(selector);
    assert.equal(found.length, 1, `${found.length} elements match ${selector}, not one`);

    return found[0] as DomElement;
  };
  const press = (element: DomElement, event: Record<string, unknown>): { readonly defaultPrevented: boolean } => {
    const heard = { ...event, target: element, defaultPrevented: false, preventDefault(): void { heard.defaultPrevented = true; } };
    for (let at: DomElement | undefined = element; at !== undefined; at = at.parent) {
      at.hear(heard as never);
    }

    return heard;
  };

  return {
    document, posted, states,
    saved: () => structuredClone(kept),
    listening: () => listeners.length,
    deliver: (message) => {
      step('delivering a message to the page', () => { for (const listener of listeners) { listener(message); } });
    },
    click: (element) => { step('a click on the page', () => { element.click(); }); },
    type: (element, text) => { step('typing into the page', () => { element.value = text; document.dispatch('input', element); }); },
    key: (element, key) => step('a key press on the page', () => press(element, { type: 'keydown', key })),
    all, one,
    button: (label) => {
      const buttons = all('button');
      const found = buttons.filter((button) => button.textContent === label);
      assert.equal(found.length, 1, `${found.length} buttons say "${label}"; the buttons say: ${buttons.map((button) => JSON.stringify(button.textContent)).join(', ')}`);

      return found[0] as DomElement;
    },
    text: () => document.root.textContent,
  };
}

/** Builds the page again with one line taken out: `from` must be in the source of a file that matches `file`, or the test is stale. Nothing is written. */
export const without = (file: RegExp, from: string, to: string): Plugin => ({
  name: 'without',
  setup(b) {
    b.onLoad({ filter: file }, (args) => {
      const source = readFileSync(args.path, 'utf8');
      const changed = source.replace(from, to);
      assert.notEqual(changed, source, `the line this test takes out is not where it expects it: ${from.slice(0, 60)}`);

      return { contents: changed, loader: 'ts', resolveDir: join(ROOT, 'pages') };
    });
  },
});

/** The scenario on one page, inside its ceiling; a scenario that answers a promise is refused, because what it awaits would run outside the ceiling. */
function runScenario(what: string, ms: number, scenario: (page: PageRun) => void, page: PageRun): void {
  const answer: unknown = bounded(what, ms, () => scenario(page));
  if (typeof (answer as { then?: unknown } | null)?.then === 'function') {
    throw new Error(`${what} answered a promise: a scenario of behaviour() is synchronous, so all of it runs inside its ceiling`);
  }
}

/**
 * Runs `scenario` on the real bundle of page `id` (it must pass) and on the bundle without its behaviour (it must fail), and writes what the second one saw into the result
 * (`diagnostic`), so a run says what each check sees when its behaviour is gone.
 *
 * <p>Each run of the scenario has a ceiling of time ({@link SCENARIO_MS}, or `scenarioMs`). On the real page, running into it is a failure of the test. On the planted page
 * it is the defect being CAUGHT — a page without its behaviour may well loop, and so may an assertion that prints what it found — and the result says the ceiling stopped it.</p>
 */
export async function behaviour(t: { diagnostic(message: string): void }, id: string, name: string, defect: Plugin, scenario: (page: PageRun) => void, bounds: { readonly scenarioMs?: number } = {}): Promise<void> {
  const ms = bounds.scenarioMs ?? SCENARIO_MS;
  runScenario('the scenario on the real page', ms, scenario, await runPage(id));
  const planted = await runPage(id, { plugins: [defect] });
  let seen: string | undefined;
  try {
    runScenario(`the scenario on the page without ${name}`, ms, scenario, planted);
  } catch (error) {
    seen = error instanceof Error ? error.message : String(error);
  }
  assert.notEqual(seen, undefined, `the scenario passed on a page without ${name}: it does not test it`);
  t.diagnostic(`without ${name} the test saw: ${(seen ?? '').split('\n')[0]}`);
}
