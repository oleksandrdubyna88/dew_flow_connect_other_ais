import assert from 'node:assert/strict';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

import { DATA, NEVER, panel, type Page, type Rig, turn, until } from './panelRig';
import { DomDocument, type DomElement } from './pageDom';
import type { Catalog, CliOperation } from '../teamServerApi';
import { tokenFactKey } from '../teamServerAuth';
import { tokenFileName } from '../teamServers';

/**
 * Setup › Team servers from end to end, without a network: a made-up Team server that answers the real requests, the real `PanelProvider`, and the document it
 * gives VS Code run with its own script in the DOM of `pageDom.ts`. A test presses what a person presses and reads what a person reads (issue #1292).
 */

export const SERVER = { id: 'garden', name: 'Garden server', url: 'https://review.garden.example' };
const TOKEN = 'made-up-token';

const SLOTS = { total: 2, ready: 2, coolingDown: 0, needsSignIn: 0 };
const health = (version: string) => ({ cliFound: true, version, note: '' });

/** A server with all three CLIs, whose admins may change everything. */
export const CATALOG: Catalog = {
  serverVersion: '0.18.0', isAdmin: true, error: '', platform: 'linux-x64', modelsRevision: 'R1',
  vendors: [
    { id: 'claude', runtime: 'claude', models: ['opus', 'sonnet'], slots: SLOTS, health: health('2.1.358 (Claude Code)') },
    { id: 'codex', runtime: 'codex', models: ['gpt-6.3-astra', 'gpt-6.3-mini'], slots: SLOTS, health: health('codex-cli 0.180.0') },
    { id: 'antigravity', runtime: 'antigravity', models: ['gemini-4-neon-low'], slots: SLOTS, health: health('1.6.7') },
  ],
  manage: { models: true, modelsNote: '', clis: true, clisNote: '', previous: { codex: '0.179.0' } },
};

export interface Asked {
  readonly method: string;
  readonly route: string;
  readonly body: unknown;
}

/** What the made-up server answers a request that changes something: a status and a body, or nothing ever. */
type Answer = { readonly status: number; readonly body: unknown } | typeof NEVER;

export class FakeServer {
  readonly asked: Asked[] = [];
  /** How often the catalog was asked for. */
  looks = 0;
  /** The catalog is not answered before this ends. */
  silence: Promise<void> = Promise.resolve();
  /** The next answer to a change; each test says it. */
  answer: (asked: Asked) => Answer | Promise<Answer> = () => ({ status: 500, body: { error: 'the test said nothing about this request' } });

  constructor(public catalog: Catalog) {}

  async hear(route: string, init: RequestInit | undefined): Promise<Response> {
    const method = init?.method ?? 'GET';
    assert.equal((init?.headers as Record<string, string>)['Authorization'], `Bearer ${TOKEN}`);
    if (method === 'GET') {
      this.looks += route === 'api/catalog' ? 1 : 0;
      await this.silence;

      return Response.json(route === 'api/catalog' ? this.catalog : { window: 'week', vendors: [] });
    }
    const asked = { method, route, body: init?.body === undefined ? undefined : JSON.parse(String(init.body)) as unknown };
    this.asked.push(asked);
    const answer = await this.answer(asked);

    return answer === NEVER ? new Promise(() => undefined) : Response.json(answer.body, { status: answer.status });
  }
}

export const NEWEST: Readonly<Record<string, string>> = { 'claude-code': '2.1.358', codex: '0.181.0', antigravity: '1.6.7' };

/** The vendors' own version files. */
function published(url: string): Response | undefined {
  const name = Object.keys(NEWEST).find((one) => url.includes(one));

  return name === undefined ? undefined : Response.json({ version: NEWEST[name] });
}

/** The page as the editor shows it: each document runs its script, a message reaches it, and what it keeps is handed to the next document. */
export class Browser {
  document = new DomDocument('');
  /** How many documents were loaded: a change that is patched in place loads none. */
  loaded = 0;
  private heard = 0;
  private state: unknown;
  private listeners: ((event: { data: unknown }) => void)[] = [];

  constructor(private readonly page: Page) {}

  /** Brings the page up to what the provider has given it so far. */
  catchUp(): void {
    while (this.loaded < this.page.documents.length) {
      this.load(this.page.documents[this.loaded]!);
      this.loaded += 1;
      this.heard = this.page.posted.length;
    }
    while (this.heard < this.page.posted.length) {
      const data = this.page.posted[this.heard]!;
      this.heard += 1;
      this.listeners.forEach((listener) => { listener({ data }); });
    }
  }

  private load(html: string): void {
    this.document = new DomDocument(html);
    this.listeners = [];
    const api = {
      getState: () => this.state,
      setState: (next: unknown) => { this.state = structuredClone(next); },
      postMessage: (message: Record<string, unknown>) => { this.page.say(message); },
    };
    const window = { addEventListener: (kind: string, listener: (event: { data: unknown }) => void) => { if (kind === 'message') { this.listeners.push(listener); } } };
    const script = html.slice(html.indexOf('>', html.lastIndexOf('<script')) + 1, html.lastIndexOf('</script>'));
    new Function('acquireVsCodeApi', 'document', 'window', script)(() => api, this.document, window);
  }

  /** The tab as a person reads it. */
  text(): string {
    this.catchUp();

    return this.tab().textContent.replace(/\s+/g, ' ');
  }

  tab(): DomElement {
    return this.document.querySelector('[data-pane="setup/team"]')!;
  }

  button(label: string): DomElement {
    this.catchUp();
    const found = this.tab().querySelectorAll('button').filter((one) => one.textContent === label);
    assert.equal(found.length, 1, `${found.length} buttons say "${label}": ${this.labels().join(' | ')}`);

    return found[0]!;
  }

  /** What every button of the tab says. */
  labels(): readonly string[] {
    this.catchUp();

    return this.tab().querySelectorAll('button').map((one) => one.textContent);
  }

  press(label: string): void {
    const button = this.button(label);
    assert.equal(button.disabled, false, `"${label}" cannot be pressed`);
    button.click();
  }

  /** The box of one model in the open list. */
  box(model: string): DomElement {
    this.catchUp();
    const label = this.tab().querySelectorAll('label').find((one) => one.textContent.trim() === model);
    assert.ok(label !== undefined, `no model ${model} on the page`);

    return label.querySelector('input')!;
  }

  ticked(): readonly string[] {
    this.catchUp();

    return this.tab().querySelectorAll('.ts-models label').filter((one) => one.querySelector('input')!.checked).map((one) => one.textContent.trim());
  }

  name(): DomElement {
    this.catchUp();

    return this.tab().querySelector('[data-team-name]')!;
  }

  type(text: string): void {
    const box = this.name();
    box.focus();
    box.value = text;
    this.document.dispatch('input', box);
  }
}

export interface World {
  readonly rig: Rig;
  readonly server: FakeServer;
  readonly page: Page;
  readonly browser: Browser;
  /** Turns until the tab shows the words. */
  readonly shows: (words: string) => Promise<void>;
  readonly until: (what: string, done: () => boolean) => Promise<void>;
  /** Lets everything that is under way come to rest. */
  readonly rest: () => Promise<void>;
}

/** The Settings page open on a server this side is signed in to. */
export async function teamWorld(catalog: Catalog = CATALOG, says: Parameters<typeof panel>[0] = () => undefined): Promise<World> {
  const rig = panel(says, { teamServers: [SERVER] });
  mkdirSync(join(DATA, 'servers'), { recursive: true });
  writeFileSync(join(DATA, 'servers', tokenFileName(SERVER.url)), TOKEN);
  const fact = { email: 'mia@garden.example', expiresUtc: new Date(Date.now() + 30 * 86_400_000).toISOString(), mintedAtMs: Date.now() };
  await rig.memory.update(tokenFactKey(SERVER.id, rig.provider['sideKeyHere']()), fact);
  await rig.memory.update(`teamServer:${SERVER.id}`, fact);
  const server = new FakeServer(catalog);
  global.fetch = (async (url: unknown, init?: RequestInit) => {
    const address = String(url);
    if (address.startsWith(SERVER.url)) {
      return server.hear(address.slice(SERVER.url.length + 1).split('?')[0]!, init);
    }

    return published(address) ?? Promise.reject(new Error('no network in a test'));
  }) as typeof fetch;
  const page = rig.openSettings();
  const browser = new Browser(page);
  const world: World = {
    rig, server, page, browser,
    until: (what, done) => until(what, () => { browser.catchUp(); return done(); }),
    shows: (words) => until(`"${words}"`, () => page.documents.length > 0 && browser.text().includes(words)),
    rest: async () => { for (let one = 0; one < 60; one += 1) { await turn(); browser.catchUp(); } },
  };

  return world;
}

/** An update of codex, somewhere on its way. */
export const updating = (more: Partial<CliOperation> = {}): CliOperation => ({
  id: 'op-1', runtime: 'codex', kind: 'update', by: 'mia@garden.example', startedUtc: new Date(Date.now()).toISOString(), step: 'waiting', from: '0.180.0', to: '', reason: '', ...more,
});

export const withOperation = (operation: CliOperation, catalog: Catalog = CATALOG): Catalog => ({ ...catalog, manage: { ...catalog.manage!, operation } });
