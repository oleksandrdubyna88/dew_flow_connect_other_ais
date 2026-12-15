import assert from 'node:assert/strict';

import { embeddedFactory, LOAD_MS } from '../embeddedPageScript';
import { DomDocument, type DomElement } from './pageDom';
import { PageClock } from './panelPageHarness';

/**
 * The Settings page's embedded-tab host (`embeddedPageScript.ts`) on the DOM of `pageDom.ts`: the page the Settings script has, a window that records its listeners, a saved state, a clock a test advances and a head the
 * test answers for (the test is the network: it calls `onload` or `onerror` of each script and stylesheet the host adds, or never does). Shared by `embeddedPageScript.test.ts` and the tests that mount a real page bundle in it.
 */

export const ORIGIN = 'https://3f6a1c52-9b1e-4a07-8d2c-5e7b0a4d9c31.vscode-cdn.net';
export const BASE = 'https://webview.test/ext/dist/pages';
const OUTER_FRAME = { name: 'the outer frame of the webview' };

export type Listener = (event: { data?: unknown; origin?: string; source?: unknown }) => void;

export interface Entry {
  mount: (root: DomElement, connection: Connection, saved: unknown) => void;
}

export interface Connection {
  post: (message: Record<string, unknown>) => void;
  onMessage: (listener: (message: unknown) => void) => void;
  save: (record: Record<string, unknown>) => void;
  dispose: () => void;
}

const MARKUP = '<html><head></head><body>'
  + '<section data-pane="models"><p>Models</p></section>'
  + '<section data-pane="prompts"><div class="embedded" data-module="prompts"></div></section>'
  + '<section data-pane="plans"><div class="embedded" data-module="plans"></div></section>'
  + '</body></html>';

export function world(options: { base?: string; state?: unknown; onPost?: (message: Record<string, unknown>) => void } = {}) {
  const document = new DomDocument(MARKUP);
  const listeners = new Map<string, Listener[]>();
  const win = {
    origin: ORIGIN,
    coaiEmbedded: {} as Record<string, Entry>,
    addEventListener: (type: string, listener: Listener): void => { listeners.set(type, [...(listeners.get(type) ?? []), listener]); },
    removeEventListener: (type: string, listener: Listener): void => { listeners.set(type, (listeners.get(type) ?? []).filter((one) => one !== listener)); },
  };
  let state: unknown = options.state;
  const posted: Record<string, unknown>[] = [];
  const setStates: unknown[] = [];
  const api = {
    getState: (): unknown => state,
    setState: (next: unknown): void => { state = structuredClone(next); setStates.push(state); },
    postMessage: (message: Record<string, unknown>): void => { posted.push(message); options.onPost?.(message); },
  };
  const clock = new PageClock();
  const env = { doc: document, win, api, base: options.base ?? BASE, loadMs: LOAD_MS, setTimeout: clock.setTimeout, clearTimeout: clock.clearTimeout };
  const host = new Function('env', `${embeddedFactory()}\nreturn createEmbeddedHost(env);`)(env) as { show: (place: string) => void };
  const head = (): DomElement => document.head as DomElement;
  const assets = (): DomElement[] => head().children.filter((one) => one.tag === 'script' || one.tag === 'link');
  const addressOf = (element: DomElement): string => element.getAttribute('src') ?? element.getAttribute('href') ?? '';
  const asset = (name: string): DomElement => {
    const found = assets().filter((one) => addressOf(one) === `${BASE}/${name}`);
    assert.equal(found.length, 1, `${found.length} elements load ${name}, not one: ${assets().map(addressOf).join(', ')}`);

    return found[0] as DomElement;
  };
  const answer = (element: DomElement, how: 'onload' | 'onerror'): void => { (element as unknown as Record<string, () => void>)[how]?.(); };
  const loadAll = (id: string): void => { for (const name of ['kit.css', 'pages.css', `${id}.js`]) { if (assets().some((one) => addressOf(one) === `${BASE}/${name}`)) { answer(asset(name), 'onload'); } } };
  const mounts: { root: DomElement; connection: Connection; saved: unknown }[] = [];
  const register = (id: string, entry?: Partial<Entry>): void => { win.coaiEmbedded[id] = { mount: (root, connection, saved) => { mounts.push({ root, connection, saved }); entry?.mount?.(root, connection, saved); } }; };
  const paneRoot = (id: string): DomElement => document.querySelector(`[data-module="${id}"]`)!;
  const retry = (id: string): DomElement => paneRoot(id).querySelectorAll('button').find((one) => one.getAttribute('data-embedded-retry') === id)!;
  const hear = (data: unknown, from: { origin?: string; source?: unknown } = {}): void => {
    const event = { data, origin: from.origin ?? ORIGIN, source: 'source' in from ? from.source : OUTER_FRAME };
    for (const listener of listeners.get('message') ?? []) { listener(event); }
  };

  return { document, host, win, api, posted, setStates, clock, assets, addressOf, asset, answer, loadAll, mounts, register, paneRoot, retry, hear, listeners, state: () => state };
}

