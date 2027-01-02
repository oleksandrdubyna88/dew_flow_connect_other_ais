import assert from 'node:assert/strict';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';

import { type HelpPageOptions, renderHelpHtml } from '../helpPage';
import { type HelpArticle, type HelpCatalog, readHelp } from '../helpSource';
import { pageScript } from './pageScriptHarness';
import { type PageNode, pageTree } from './pageTree';

/**
 * The help page RUN (issue #1275): a press opens an article with its pictures, a press on a picture shows it large, and
 * Escape closes the picture first and the article second. The elements are the ones the page drew; only what this page's
 * own script asks of an element is added to them here.
 */

const body = { title: '', words: [], whatItIs: 'What.', why: 'Why.', setup: 'Setup.', usage: 'Usage.', whatCanGoWrong: 'Nothing.' };
const article = (id: string, group: string, over: Partial<HelpArticle> & { text?: Partial<HelpArticle['body']> } = {}): HelpArticle =>
  ({ id, group, oldIds: [], pictures: {}, fallback: false, ...over, body: { ...body, title: id, ...over.text } });

const CATALOG: HelpCatalog = {
  groups: [{ id: 'chat', title: 'Chat' }, { id: 'ai', title: 'For your AI' }],
  errors: [{ id: 'locked', seen: 'database is locked', means: 'Busy.', check: 'Look.', do: 'Wait.', askPersonWhen: 'Later.', article: 'phrases' }],
  articles: [
    article('phrases', 'chat', { oldIds: ['old-phrases'], pictures: { list: { width: 300, height: 200 }, press: { width: 300, height: 200, moving: true } }, text: { whatItIs: 'A <b>list</b>. **No `a*b` tool.** It is `**`.\n\n![list] The **list**.\n\n![press] A press.' } }),
    article('ai-errors', 'ai', { fallback: true }),
  ],
};

interface Live { readonly classes: Set<string>; inner: string; tree: PageNode | undefined }

class RunningHelp {
  private readonly live = new Map<PageNode, Live>();
  private readonly listeners = new Map<string, ((event: unknown) => void)[]>();
  private readonly tree: PageNode;

  constructor(options: Partial<HelpPageOptions> = {}) {
    const html = renderHelpHtml({ language: 'en', catalog: CATALOG, media: { base: 'https://media', cspSource: 'https://media' }, ...options });
    this.tree = pageTree(html);
    const document = {
      getElementById: (id: string) => this.element(this.tree.one((node) => node.id === id, `#${id}`)),
      addEventListener: (kind: string, run: (event: unknown) => void) => this.listeners.set(kind, [...(this.listeners.get(kind) ?? []), run]),
      querySelector: () => null, querySelectorAll: () => [], body: { style: {} }, documentElement: { style: {} },
    };
    const window = { scrollTo: () => undefined, addEventListener: () => undefined };
    new Function('acquireVsCodeApi', 'document', 'window', pageScript(html))(() => ({ postMessage: () => undefined }), document, window);
  }

  private of(node: PageNode): Live {
    const held = this.live.get(node) ?? { classes: new Set(node.className.split(' ').filter(Boolean)), inner: '', tree: undefined };
    this.live.set(node, held);

    return held;
  }

  /** The node as this page's script uses an element. */
  private element(node: PageNode): object {
    const live = this.of(node);

    return new Proxy(node, {
      set: (target, key, value) => {
        if (key === 'innerHTML') { live.inner = String(value); live.tree = pageTree(live.inner); return true; }

        return Reflect.set(target, key, value);
      },
      get: (target, key) => {
        if (key === 'innerHTML') { return live.inner; }
        if (key === 'classList') { return { toggle: (name: string, on: boolean) => (on ? live.classes.add(name) : live.classes.delete(name)), contains: (name: string) => live.classes.has(name) }; }
        if (key === 'querySelectorAll') { return (selector: string) => target.find((one) => (selector.startsWith('section') ? 'group' : 'open') in one.dataset).map((one) => this.element(one)); }

        return Reflect.get(target, key) as unknown;
      },
    });
  }

  shown(id: string): boolean { return !this.of(this.tree.one((node) => node.id === id, `#${id}`)).classes.has('hidden'); }

  /** What the page drew itself for the article that is open. */
  drawn(what: string, has: (node: PageNode) => boolean): PageNode {
    return this.of(this.tree.one((node) => node.id === 'article', '#article')).tree!.one(has, what);
  }

  html(id: string): string { return this.of(this.tree.one((node) => node.id === id, `#${id}`)).inner; }

  /** A press on what `selector` of the page's own table matches. */
  press(selector: string, found: object): void {
    this.fire('click', { target: { closest: (asked: string) => (asked === selector ? found : null) } });
  }

  fire(kind: string, event: object): void { for (const run of this.listeners.get(kind) ?? []) { run({ target: {}, ...event }); } }
}

test('a press opens the article with its pictures; Escape closes the large picture first, then the article', () => {
  const page = new RunningHelp();
  assert.deepEqual([page.shown('index'), page.shown('article')], [true, false]);

  page.press('li[data-open]', { dataset: { open: 'phrases' } });
  assert.deepEqual([page.shown('index'), page.shown('article')], [false, true]);
  const drawn = page.html('article');
  assert.match(drawn, /A &lt;b&gt;list&lt;\/b&gt;\. <strong>No <code>a\*b<\/code> tool\.<\/strong> It is <code>\*\*<\/code>\./, 'the text of an article is text, and bold may hold code');
  assert.match(drawn, /<img src="https:\/\/media\/phrases\/list\.webp" alt="The list\." width="300" height="200">/);
  assert.match(drawn, /<source media="\(prefers-reduced-motion: no-preference\)" srcset="https:\/\/media\/phrases\/press\.moving\.webp"><img src="https:\/\/media\/phrases\/press\.webp"/, 'a moving picture has a still for who wants no motion');

  let focused = 0;
  const button = page.drawn('the first picture to press', (node) => node.tagName === 'BUTTON' && 'picture' in node.dataset && /list/.test(node.find((one) => one.tagName === 'IMG')[0]?.attrs['src'] ?? ''));
  page.press('[data-picture]', { innerHTML: '<img src="list">', dataset: button.dataset, focus: () => { focused++; } });
  assert.deepEqual([page.shown('large'), page.html('large')], [true, '<img src="list">']);
  page.fire('keydown', { key: 'Escape' });
  assert.deepEqual([page.shown('large'), page.shown('article'), focused], [false, true, 1], 'the keyboard is back on the picture');
  page.fire('keydown', { key: 'Escape' });
  assert.deepEqual([page.shown('index'), page.shown('article')], [true, false]);
});

test('a link to an old id opens the article that took its place, and the errors stand under their article', () => {
  const page = new RunningHelp();
  page.press('[data-article-link]', { dataset: { articleLink: 'old-phrases' } });
  assert.match(page.html('article'), /data-article="phrases"/);
  page.press('[data-article-link]', { dataset: { articleLink: 'ai-errors' } });
  assert.match(page.html('article'), /<code>database is locked<\/code>/);
  assert.match(page.html('article'), /class="fallback">[^<]+</, 'a text without a translation says that it is English');
});

test('a text that cannot be read is said on the page with its cure', () => {
  const folder = mkdtempSync(join(tmpdir(), 'coai-help-'));
  mkdirSync(join(folder, 'dist/help'), { recursive: true });
  for (const damaged of ['', '{}', 'null', JSON.stringify({ ...CATALOG, articles: [{ id: 'phrases' }] })]) {
    writeFileSync(join(folder, 'dist/help/en.json'), damaged);
    assert.match(renderHelpHtml({ language: 'en', catalog: readHelp(folder, 'en') }), /role="alert">[^<]*Install the extension again/, damaged);
  }
  writeFileSync(join(folder, 'dist/help/en.json'), JSON.stringify(CATALOG));
  assert.match(renderHelpHtml({ language: 'en', catalog: readHelp(folder, 'en') }), /data-open="phrases"/);
  rmSync(folder, { recursive: true });
});
