import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { test } from 'node:test';
import { Grouped } from '../notificationsRead';
import {
  PageState,
  notificationsPageHtml,
} from '../notificationsPage';
import { textOf } from './renderedText';
import { pageOf } from './notificationsHarness';

/**
 * The notifications page, RUN — because a table that renders is not a table that filters.
 *
 * <p>An operator ruling stands behind this: a source-text assertion once passed a model picker that
 * matched every regex written about it while being wired to nothing, and four gate reviewers found
 * what no markup assertion could. So the shipped script is EXECUTED here and what it does to the
 * DOM is what gets asserted.</p>
 *
 * <p><b>The shim is built FROM the rendered markup</b>, never from a hand-written fixture. A fixture
 * handed to a shim passes with no row on the page at all — which is the second half of the same
 * ruling. And the shim <b>throws on a selector it does not understand</b>: a shim that answered
 * "the first element" to an unsupported selector once had page tests binding to the wrong node and
 * passing, which is worse than no test because it reads like one.</p>
 */

const AT = Date.UTC(2026, 8, 17, 9, 0, 0);

function row(over: Partial<Grouped> = {}): Grouped {
  const when = over.when ?? new Date(AT).toISOString();

  return {
    key: JSON.stringify(['failure', over.code ?? 'a-code', over.subject ?? '']),
    class: 'failure',
    code: 'a-code',
    subject: '',
    source: 'serverSettingsSync',
    when,
    first: when,
    title: 'The settings mirror stood down',
    cure: 'Reload the window',
    ledger: 'extension',
    repeats: 1,
    runs: [{ run: 'run-a', count: 1, ceilinged: false }],
    ratePerMin: undefined,
    read: false,
    ...over,
  };
}

const state = (rows: readonly Grouped[], over: Partial<PageState> = {}): PageState => ({
  rows,
  dataDir: 'V:/connectOtherAis',
  older: false,
  loaded: rows.length,
  generation: 7,
  ...over,
});

/** One element the script can read, write and hide. */
class Node {
  hidden = false;
  value = '';
  disabled = false;
  textContent = '';
  style: Record<string, string> = {};
  readonly children: Node[] = [];

  /** Set when this node is put into another. The script needs it to find a row's own tbody. */
  parentNode: Node | null = null;

  /**
   * The DOM's own semantics: appending a node that is ALREADY a child MOVES it to the end.
   *
   * <p>That is the whole mechanism a table sort uses, and modelling it as "push" would let a page
   * that never reorders anything pass. (CodeRabbit, on the pull request.)</p>
   */
  appendChild(child: Node): void {
    const already = this.children.indexOf(child);
    if (already >= 0) {
      this.children.splice(already, 1);
    }
    this.children.push(child);
    child.parentNode = this;
  }
  readonly dataset: Record<string, string>;
  private readonly listeners = new Map<string, Array<() => void>>();
  private readonly attributes = new Map<string, string>();

  constructor(dataset: Record<string, string> = {}, attributes: Record<string, string> = {}) {
    this.dataset = dataset;
    for (const [name, value] of Object.entries(attributes)) {
      this.attributes.set(name, value);
    }
  }

  addEventListener(kind: string, handler: () => void): void {
    this.listeners.set(kind, [...(this.listeners.get(kind) ?? []), handler]);
  }

  fire(kind: string): void {
    for (const handler of this.listeners.get(kind) ?? []) {
      handler();
    }
  }

  setAttribute(name: string, value: string): void {
    this.attributes.set(name, value);
  }

  getAttribute(name: string): string | null {
    return this.attributes.get(name) ?? null;
  }

  querySelector(selector: string): Node | null {
    if (selector === '.sort') {
      return this;
    }
    throw new Error(`the shim does not understand querySelector(${selector})`);
  }

  querySelectorAll(selector: string): readonly Node[] {
    if (selector === 'tbody tr') {
      return this.children;
    }
    throw new Error(`the shim does not understand querySelectorAll(${selector})`);
  }
}

/** Everything the page rendered, read back out of its own markup. */
function shimFor(html: string): {
  readonly html: string;
  readonly document: unknown;
  readonly window: unknown;
  readonly fromTheHost: (message: unknown) => void;
  readonly tabs: readonly Node[];
  readonly sections: readonly Node[];
  readonly heads: readonly Node[];
  readonly byId: Record<string, Node>;
  readonly posted: unknown[];
} {
  const tabs = [...html.matchAll(/<button type="button" role="tab"[^>]*data-tab="([^"]+)"/gu)]
    .map((hit) => new Node({ tab: hit[1] as string }, { 'aria-selected': 'false' }));
  const selected = /<button type="button" role="tab" id="tab-([a-z-]+)"[^>]*aria-selected="true"/u.exec(html);
  for (const tab of tabs) {
    if (tab.dataset['tab'] === selected?.[1]) {
      tab.setAttribute('aria-selected', 'true');
    }
  }

  const sections = [...html.matchAll(/<section (hidden )?id="section-([a-z-]+)"[\s\S]*?(?=<section |<p class="pager")/gu)]
    .map((hit) => {
      const node = new Node({ section: hit[2] as string });
      node.hidden = hit[1] !== undefined;
      for (const cells of [...(hit[0].match(/<tr [\s\S]*?<\/tr>/gu) ?? [])]) {
        const attrs: Record<string, string> = {};
        for (const attr of cells.matchAll(/data-(\w+)="([^"]*)"/gu)) {
          attrs[attr[1] as string] = attr[2] as string;
        }
        const tr = new Node(attrs);
        for (const cell of cells.matchAll(/<td[^>]*data-sort="([^"]*)"/gu)) {
          tr.children.push(new Node({ sort: cell[1] as string }));
        }
        node.appendChild(tr);
      }

      return node;
    });

  // The RENDERED aria-sort, not a constant: the page opens sorted by When and the header has to
  // say so, which a shim that hard-coded "none" could never catch.
  const heads = [...html.matchAll(/<th scope="col" data-key="(\w+)" aria-sort="(\w+)"/gu)]
    .map((hit) => new Node({ key: hit[1] as string }, { 'aria-sort': hit[2] as string }));

  const byId: Record<string, Node> = {};
  for (const id of ['find', 'source', 'from', 'to', 'clear', 'prev', 'next', 'where', 'range-note', 'ack-note', 'mark-all', 'notice']) {
    assert.ok(html.includes(`id="${id}"`), `the page did not render #${id}`);
    const node = new Node();
    // SEEDED from what the page really rendered, for the elements that have an opening and a
    // closing tag. An empty stub answers `hidden: false` and `textContent: ''` for everything, so a
    // test could assert a notice was visible on a page that rendered it hidden — matching the text
    // in the markup proves it is THERE, not that anybody can see it. (CodeRabbit, on the PR.)
    const rendered = new RegExp(`<(\\w+)([^>]*\\sid="${id}"[^>]*)>([\\s\\S]*?)</\\1>`, 'u').exec(html);
    if (rendered !== null) {
      node.hidden = /\shidden(\s|>|=)/u.test(`${rendered[2] as string}>`);
      node.textContent = textOf(rendered[3] ?? '');
    }
    byId[id] = node;
  }

  const posted: unknown[] = [];
  const document = {
    getElementById: (id: string): Node | null => byId[id] ?? null,
    querySelector: (selector: string): Node | null => {
      if (selector === '[role="tab"][aria-selected="true"]') {
        return tabs.find((tab) => tab.getAttribute('aria-selected') === 'true') ?? null;
      }
      const section = /^\[data-section="([a-z-]+)"\]$/u.exec(selector);
      if (section !== null) {
        return sections.find((one) => one.dataset['section'] === section[1]) ?? null;
      }
      throw new Error(`the shim does not understand querySelector(${selector})`);
    },
    querySelectorAll: (selector: string): readonly Node[] => {
      if (selector === '[role="tab"]') {
        return tabs;
      }
      if (selector === '[data-section]') {
        return sections;
      }
      if (selector === 'th[data-key]') {
        return heads;
      }
      if (selector === '[data-section]:not([hidden]) th') {
        return heads;
      }
      // The text controls: known, and pressed by the page census (everyPageHasBothTextControls), not here.
      if (selector === 'button[data-zoom]' || selector === 'button[data-tone]') {
        return [];
      }
      throw new Error(`the shim does not understand querySelectorAll(${selector})`);
    },
  };

  // The host answers the page through `window.addEventListener('message', …)`, so the shim has to
  // be able to deliver one — an acknowledgement the disk refused arrives this way and nothing else.
  const heard: Array<(event: { data: unknown }) => void> = [];
  const window = {
    addEventListener: (kind: string, handler: (event: { data: unknown }) => void): void => {
      if (kind !== 'message') {
        throw new Error(`the shim does not understand window.addEventListener(${kind})`);
      }
      heard.push(handler);
    },
  };
  const fromTheHost = (message: unknown): void => {
    for (const handler of heard) {
      handler({ data: message });
    }
  };

  return { html, document, window, fromTheHost, tabs, sections, heads, byId, posted };
}

/** The page, rendered and RUN. */
function run(pageState: PageState): ReturnType<typeof shimFor> {
  const html = notificationsPageHtml(pageState, 'a-nonce');
  const shim = shimFor(html);
  const script = /<script nonce="a-nonce">([\s\S]*?)<\/script>/u.exec(html)?.[1];
  assert.ok(script !== undefined, 'the page rendered no script');

  const body = new Function('document', 'window', 'acquireVsCodeApi', script);
  body(shim.document, shim.window, () => ({ postMessage: (m: unknown) => shim.posted.push(m) }));

  return shim;
}

const shown = (shim: ReturnType<typeof shimFor>, tab: string): readonly Node[] =>
  (shim.sections.find((one) => one.dataset['section'] === tab)?.children ?? []).filter((tr) => !tr.hidden);

test('every value that reaches the page is escaped, at every sink', () => {
  // These records are built from a vendor's stderr and a server's response body, which is the
  // definition of untrusted, and all of it goes into a webview. Naming the helper is not using it.
  const nasty = '"><img src=x onerror=alert(1)>';
  const shim = run(state([row({
    title: nasty,
    cure: nasty,
    source: nasty,
    subject: nasty,
    code: nasty,
  })]));

  assert.ok(!shim.html.includes('onerror=alert(1)>'), 'the payload never reaches the page as markup');
  assert.ok(shim.html.includes('&lt;img'), 'it is there, as text');
  // And RUN: a quote that broke out of an attribute would end the row's attribute list, so the row
  // would still be a row and the markup assertions above would still pass. The page working on it
  // is the assertion neither of them can make.
  assert.equal(shown(shim, 'failure').length, 1, 'one row, its attributes intact');
  const find = shim.byId['find'] as Node;
  find.value = 'img';
  find.fire('input');
  assert.equal(shown(shim, 'failure').length, 1, 'and searchable by what it actually says');
});

// ------------------------------------------------------------------------------------------------------------------------------------------------------
// v2 epoch 4 E4 s4 t2 to t4: the tab "Secret findings" and the row of the notice coder-tool-unknown, run against a notice ledger.
//
// The page is bundled and MINIFIED as the extension bundles it (esbuild, minify, one entry that exports what a test needs), its ledger text is parsed, grouped and rendered by that bundle, and
// what a person would read is taken out of the html it produced. The ledger is `fixtures/notices-secret-and-tool.jsonl`: two `instructions-secret` records (one with the contract's `findings`, one
// as an older server wrote it) and two `coder-tool-unknown` records (one for each reason). The secret record holds the words around a stand-in value and the mark the server puts in its place
// ("remote: ghp_[vendor-key]"), as the server test of t1 writes it (class vendor-key, line 2); it is written out by hand in that test's shape, because that test builds its record in a folder it removes. It
// also holds a value-like text in a field of no contract (`printed`), which the page must never show.

const FIXTURE = fs.readFileSync(path.join(process.cwd(), 'src', 'test', 'fixtures', 'notices-secret-and-tool.jsonl'), 'utf8');
const STAND_IN_TEXTS = ['ghp_StandInValueLikeText0123456789abcdef', 'StandInValueLikeText', 'abcdefghijklmnopqrstuvwxyz0123456789', 'StandInSecretValue99'];

/** One tab's section of the page: its markup, and the text of it. */
function sectionOf(html: string, tab: string): { readonly html: string; readonly text: string } {
  const start = html.indexOf(`data-section="${tab}"`);
  assert.ok(start >= 0, `the page has no section for the tab "${tab}"; its tabs are: ${[...html.matchAll(/data-tab="([^"]+)" /g)].map((one) => one[1]).join(', ')}`);
  const from = html.lastIndexOf('<section', start);
  const to = html.indexOf('</section>', start) + '</section>'.length;

  return { html: html.slice(from, to), text: textOf(html.slice(from, to)) };
}

test('the page never holds the value: not the stand-in value, not a value-like text in a field of no contract, anywhere in the page', () => {
  const html = pageOf(FIXTURE);

  for (const value of STAND_IN_TEXTS) {
    assert.ok(!html.includes(value), `the page holds "${value}"`);
  }
  // And a record whose finding the server could not write as a context line, or any other field the contract does not name, adds nothing.
  const odd = JSON.stringify({ utc: '2026-12-02T16:00:00.000Z', class: 'failure', source: 'role-jobs', code: 'instructions-secret', subject: 'r9', title: 'Role job r9 (coder): printed',
    findings: [{ class: 'labelled', line: 3, context: 'a [labelled]', value: 'ghp_StandInValueLikeText0123456789abcdef', raw: 'StandInSecretValue99' }, 'ghp_StandInValueLikeText0123456789abcdef', { class: 7 }] });
  const withOdd = pageOf(`${FIXTURE}${odd}\n`);
  assert.ok(!withOdd.includes('StandInValueLikeText') && !withOdd.includes('StandInSecretValue99'), 'a field outside the contract reached the page');
  assert.match(sectionOf(withOdd, 'secret-findings').text, /labelled, line 3: a \[labelled\]/);
});

/** The body of a tab's table: the rows. The header's sort buttons are the table's own and act on no job. */
const bodyOf = (section: { readonly html: string }): string => section.html.slice(section.html.indexOf('<tbody>'), section.html.indexOf('</tbody>'));

test('a value of a notice is escaped in the tab: a payload in the job, the class and the context never becomes markup', () => {
  const payload = '<img src=x onerror=alert(1)>';
  const record = JSON.stringify({ utc: '2026-12-02T16:00:00.000Z', class: 'failure', source: 'role-jobs', code: 'instructions-secret', subject: payload, title: payload,
    findings: [{ class: payload, line: 1, context: payload }] });
  const tab = sectionOf(pageOf(`${record}\n`), 'secret-findings');

  assert.ok(!tab.html.includes('<img'), 'the payload reached the tab as markup');
  assert.ok(tab.html.includes('&lt;img'), 'it is there as text');
});

test('the row of coder-tool-unknown offers no action on the job and every value is escaped, also a vendor and a name that is markup', () => {
  const failure = sectionOf(pageOf(FIXTURE), 'failure');
  assert.doesNotMatch(failure.html, /<(a|input|select|form|textarea)[ >]/);
  assert.ok(bodyOf(failure).includes('<tr '), 'the rows are there');
  assert.doesNotMatch(bodyOf(failure), /<(button|a|input|select|form|textarea)[ >]/, 'a control in a row of the failure tab');

  const payload = '<img src=x onerror=alert(1)>';
  const record = JSON.stringify({ utc: '2026-12-02T16:00:00.000Z', class: 'failure', source: 'role-jobs', code: 'coder-tool-unknown', subject: 'r5/x', title: payload,
    detail: `Vendor ${payload}; model as asked ${payload}, as resolved ${payload}; installed CLI release ${payload}; tool names outside the known set of 11: ${payload}. The coder was not started.` });
  const row = sectionOf(pageOf(`${record}\n`), 'failure');
  assert.ok(!row.html.includes('<img'), 'a value reached the row as markup');
  assert.ok(row.html.includes('&lt;img'));
});
