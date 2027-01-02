import assert from 'node:assert/strict';
import { join } from 'node:path';
import { createContext, Script } from 'node:vm';
import { storedPage } from '../gatePageShown';
import type { GatePanelHost } from '../gatePanel';
import type { GateRow } from '../gatesList';
import { FakeWindow, builtPage } from './gateKitWorld';
import { compileScript, mappedBundle } from './mappedScript';
import { DomDocument, type DomElement } from './pageDom';

/** A file on the clipboard. The page's reader gives its `data` once `ready` has come. */
export interface ClipFile {
  readonly size: number;
  readonly data: string;
  readonly ready?: Promise<void>;
  readonly broken?: true;
}

/** The reader of the page, over {@link ClipFile}. */
export class ClipReader {
  result = '';
  onload: () => void = () => undefined;
  onerror: () => void = () => undefined;
  readAsDataURL(file: ClipFile): void {
    void (file.ready ?? Promise.resolve()).then(() => { this.result = file.data; (file.broken ? this.onerror : this.onload)(); });
  }
}

/**
 * One gate panel whole (issue #1255): the real host `gatePanel.ts`, with the page it writes really run, and the messages going both ways. Each page that the
 * host writes is a new one in the same webview, whose state stays, as in VS Code.
 */
export class PanelWorld {
  doc!: DomDocument;
  /** How many times the host wrote the page. */
  written = 0;
  /** What the host told the person in place of a page. */
  readonly errors: string[] = [];
  readonly posted: { readonly type: string }[] = [];
  private win!: FakeWindow;
  private state: unknown;
  private heard: (message: unknown) => void = () => undefined;
  private disposed: () => void = () => undefined;
  private readonly panels: typeof import('../gatePanel');
  private readonly host: GatePanelHost;
  /** What the page asked about a picture and the host has not answered yet. */
  private waits = 0;
  private answered: () => void = () => undefined;

  constructor(readonly row: GateRow, host: Partial<GatePanelHost>) {
    const bundle = mappedBundle(process.cwd(), 'gatePanel', 'src/gatePanel.ts', { format: 'cjs', platform: 'node', external: ['vscode'] });
    const shim = { exports: {} as Record<string, unknown> };
    const write = (html: string): void => { this.write(html); };
    const tell = (message: { readonly type: string }): void => { this.waits -= ['pictures', 'pictured'].includes(message.type) ? 1 : 0; this.win.fire('message', { source: {}, data: structuredClone(message) }); };
    const webview = { set html(html: string) { write(html); }, onDidReceiveMessage: (hear: (message: unknown) => void) => { this.heard = hear; }, postMessage: (message: { readonly type: string }) => { tell(message); return Promise.resolve(true); } };
    const panel = { webview, reveal() { /* shown */ }, onDidDispose: (gone: () => void) => { this.disposed = gone; } };
    const real = require;
    compileScript(bundle.text, ['module', 'exports', 'require', '__dirname'], bundle.url)(shim, shim.exports,
      (name: string) => (name === 'vscode' ? { ViewColumn: { Active: -1 }, window: { createWebviewPanel: () => panel, showErrorMessage: (said: string) => { this.errors.push(said); } }, workspace: { onDidChangeConfiguration: () => ({ dispose() { /* no setting changes here */ } }) } } : real(name) as unknown), join(process.cwd(), 'out'));
    this.panels = shim.exports as unknown as typeof import('../gatePanel');
    this.host = {
      executable: () => '', latest: () => undefined, language: () => 'en', session: () => undefined, copyNumber() { /* not here */ }, goTo() { /* not here */ },
      view: () => ({ texts: 'narrow', screens: 'list' }), keepView: () => Promise.resolve(),
      others: { page: (of) => Promise.resolve(storedPage(of, builtPage('gate-design.html'))), choose: () => Promise.reject(new Error('no side is asked here')) },
      ...host, onChoice: () => { this.answered(); },
    };
  }

  async open(): Promise<void> { await this.panels.openGatePanel(this.row, this.host); await this.settled(); }

  async listed(row: GateRow): Promise<void> { this.panels.refreshGatePanels([row], row.side?.key); await this.settled(); }

  close(): void { this.disposed(); }

  /** A message as the page would send it. */
  async posts(message: object): Promise<void> { this.heard(message); await this.settled(); }

  private write(html: string): void {
    this.written += 1;
    this.doc = new DomDocument(html);
    this.win = new FakeWindow();
    Object.assign(this.doc.getElementById('gate')!, { contentWindow: { postMessage() { /* the frame */ } } });
    const open = /<script nonce="[^"]+">/.exec(html)![0];
    const start = html.indexOf(open) + open.length;
    const context = createContext({
      document: this.doc, window: this.win, FileReader: ClipReader,
      acquireVsCodeApi: () => ({
        // A message takes a turn, as between two processes: the host may not have a page that is still being written.
        postMessage: (data: { type: string }) => { const sent = structuredClone(data); this.posted.push(sent); this.waits += ['pictures', 'picture'].includes(sent.type) ? 1 : 0; setImmediate(() => { this.heard(sent); }); },
        getState: () => this.state, setState: (kept: unknown) => { this.state = structuredClone(kept); },
      }),
    });
    new Script(html.slice(start, html.indexOf('</script>', start))).runInContext(context);
  }

  id(id: string): DomElement { return this.doc.getElementById(id)!; }

  get send(): DomElement { return this.id('send'); }

  get said(): string { return this.id('said').textContent; }

  get cards(): DomElement[] { return this.doc.querySelectorAll('#note-row .picture'); }

  /** The pictures on the page, as their addresses. */
  get shown(): (string | null)[] { return this.doc.querySelectorAll('#note-row img').map((one) => one.getAttribute('src')); }

  words(card: number): DomElement { return this.cards[card]!.querySelector('textarea')!; }

  type(field: DomElement, text: string): void { field.value = text; this.doc.dispatch('input', field); }

  pick(choice: string): void { this.doc.querySelector(`[data-choice="${choice}"]`)!.click(); }

  /** Ctrl+V in the page. Answers whether the page took it, in place of the editor's own paste. */
  async paste(files: readonly ClipFile[], text = ''): Promise<boolean> {
    const items = files.map((file) => ({ kind: 'file', type: 'image/png', getAsFile: () => file }));
    const event = this.doc.dispatch('paste', this.id('note'), { clipboardData: { getData: () => text, items } });
    await this.settled();

    return event.defaultPrevented;
  }

  /** Opens the note of a decided file. */
  async opensNote(): Promise<void> { this.id('add-note').click(); await this.settled(); }

  /** Presses Send and waits for the answer of the side that owns the file. */
  async sends(): Promise<void> {
    const answered = new Promise<void>((resolve) => { this.answered = resolve; });
    this.send.click();
    await answered;
    await this.settled();
  }

  /** A few turns for the messages, and then until every question about a picture is answered. */
  async settled(): Promise<void> {
    const until = Date.now() + 10_000;
    for (let turn = 0; turn < 5 || this.waits > 0; turn += 1) {
      assert.ok(Date.now() < until, 'the host never answered about a picture');
      await new Promise((resolve) => { setImmediate(resolve); });
    }
  }
}
