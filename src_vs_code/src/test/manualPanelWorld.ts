import { createContext, Script } from 'node:vm';
import type { GateRow } from '../gatesList';
import { ManualDrafts } from '../manualDraft';
import type { ManualPanelHost, ManualRun } from '../manualPanel';
import { type ClipFile, ClipReader } from './gatePanelWorld';
import { FakeWindow } from './gateKitWorld';
import { compileScript, mappedBundle } from './mappedScript';
import { DomDocument, type DomElement } from './pageDom';

/** What the fake `coai-mcp` was asked, and what went to its stdin. */
interface Asked {
  readonly args: readonly string[];
  readonly input?: string | undefined;
}

/**
 * The panel of the manual tests whole (issue #1264): the real host `manualPanel.ts` over real drafts on the disk, with the page it writes really run. Only VS Code and `coai-mcp` are not
 * real; `server` answers for the latter.
 */
export class ManualWorld {
  doc!: DomDocument;
  readonly asked: Asked[] = [];
  /** The answer to the next question "are you sure?". */
  sure: string | undefined;
  private win!: FakeWindow;
  private state: unknown;
  private heard: (message: unknown) => void = () => undefined;
  private disposed: () => void = () => undefined;
  private busy = 0;
  private readonly panels: typeof import('../manualPanel');
  private readonly host: ManualPanelHost;

  constructor(folder: string, private readonly server: (args: readonly string[], input: string | undefined) => ManualRun, host: Partial<ManualPanelHost> = {}) {
    const bundle = mappedBundle(process.cwd(), 'manualPanel', 'src/manualPanel.ts', { format: 'cjs', platform: 'node', external: ['vscode'] });
    const shim = { exports: {} as Record<string, unknown> };
    const vscode = { ViewColumn: { Active: -1 }, env: { clipboard: { writeText: () => Promise.resolve() } },
      window: { createWebviewPanel: () => this.panel(), showWarningMessage: () => Promise.resolve(this.sure), showErrorMessage: (said: string) => { throw new Error(said); } } };
    const real = require;
    compileScript(bundle.text, ['module', 'exports', 'require', '__dirname'], bundle.url)(shim, shim.exports, (name: string) => (name === 'vscode' ? vscode : real(name)), __dirname);
    this.panels = shim.exports as unknown as typeof import('../manualPanel');
    this.host = {
      run: (_row, args, _ms, input) => this.during(() => { this.asked.push({ args, input }); return this.server(args, input); }),
      drafts: new ManualDrafts(folder), latest: () => undefined, session: () => undefined, copyNumber() { /* not here */ }, goTo() { /* not here */ }, onSent() { /* not here */ },
      wide: () => true, keepWide() { /* not here */ }, ...host,
    };
  }

  private async during(work: () => ManualRun): Promise<ManualRun> {
    this.busy += 1;
    await new Promise((resolve) => { setImmediate(resolve); });
    this.busy -= 1;

    return work();
  }

  /** A panel as VS Code makes it: a new webview, whose state is empty. */
  private panel(): object {
    this.state = undefined;
    const write = (html: string): void => { this.write(html); };
    const webview = { set html(html: string) { write(html); }, onDidReceiveMessage: (hear: (message: unknown) => void) => { this.heard = hear; },
      postMessage: (message: object) => { this.win.fire('message', { source: {}, data: structuredClone(message) }); return Promise.resolve(true); } };

    return { webview, title: '', reveal() { /* shown */ }, onDidDispose: (gone: () => void) => { this.disposed = gone; } };
  }

  private write(html: string): void {
    this.doc = new DomDocument(html);
    this.win = new FakeWindow();
    const open = /<script nonce="[^"]+">/.exec(html)![0];
    const start = html.indexOf(open) + open.length;
    const context = createContext({
      document: this.doc, window: this.win, FileReader: ClipReader,
      acquireVsCodeApi: () => ({
        postMessage: (data: object) => { const sent = structuredClone(data); setImmediate(() => { this.heard(sent); }); },
        getState: () => this.state, setState: (kept: unknown) => { this.state = structuredClone(kept); },
      }),
    });
    new Script(html.slice(start, html.indexOf('</script>', start))).runInContext(context);
  }

  async open(row: GateRow): Promise<void> { await this.panels.openManualPanel(row, this.host); await this.settled(); }

  async listed(rows: readonly GateRow[]): Promise<void> { this.panels.refreshManualPanels(rows); await this.settled(); }

  close(): void { this.disposed(); }

  one(query: string): DomElement { return this.doc.querySelector(query)!; }

  /** The step that is open. */
  get step(): DomElement { return this.doc.querySelectorAll('[data-step]').find((one) => !one.hidden)!; }

  async to(step: number): Promise<void> { this.one(`.rail [data-to="${step}"]`).click(); await this.settled(); }

  async answers(word: string, text = ''): Promise<void> {
    this.step.querySelector(`[data-answer="${word}"]`)!.click();
    if (text !== '') {
      const field = this.step.querySelector('textarea')!;
      field.value = text;
      this.doc.dispatch('input', field);
    }
    await this.settled();
  }

  async paste(...files: readonly ClipFile[]): Promise<void> {
    const items = files.map((file) => ({ kind: 'file', type: 'image/png', getAsFile: () => file }));
    this.doc.dispatch('paste', this.step, { clipboardData: { getData: () => '', items } });
    await this.settled();
  }

  async sends(): Promise<void> { this.one('#send').click(); await this.settled(); }

  /** The messages, the calls and the disk have come to rest. */
  async settled(): Promise<void> {
    for (let quiet = 0; quiet < 3;) {
      await new Promise((resolve) => { setTimeout(resolve, 5); });
      quiet = this.busy > 0 ? 0 : quiet + 1;
    }
    await this.host.drafts.read(''); // waits for every write before it
    await new Promise((resolve) => { setImmediate(resolve); });
  }
}
