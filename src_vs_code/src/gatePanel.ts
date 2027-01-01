/**
 * The panel of one gate file, `coai.gateView` (issue #1174, plan section 11): one panel per file, revealed when it is
 * already open. It shows the page the server built and sends the person's click to `coai-mcp --gate-choose`.
 */
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import * as vscode from 'vscode';
import { decidedRow, GATE_CHANGED, GATE_GONE, type GateRow, gateKey, isDecided, whenText } from './gatesList';
import { type GateSides, isOther } from './gateSides';
import { type GateLanguage } from './gateLanguage';
import { GATE_VIEW_SETTINGS, gateViewChange, type GateView, type GateViewChange } from './gateView';
import { gateWords } from './gatePanelWords';
import { chooseArgs, chooseResult, type GateChooseResult, gatePanelHtml } from './gatePanelPage';
import { type GateSession } from './gateSession';
import { serverRun } from './roundsDbRead';
import { webviewNonce } from './webviewNonce';

/** The view type of the panel. */
export const GATE_VIEW_TYPE = 'coai.gateView';

const CHOOSE_CAP_MS = 30_000;
/** One open panel: its webview, the row it was last drawn from, and the page it frames. */
interface OpenPanel {
  readonly panel: vscode.WebviewPanel;
  row: GateRow;
  /** True while this panel's `--gate-choose` runs. */
  sending: boolean;
  /** True once an answer ended the choice without recording it here (it was made elsewhere): the page says so and offers nothing. */
  ended: boolean;
  readonly gateHtml: string;
  /** The language the words around the drawing were last drawn in: the setting's, as it was when the file was opened. */
  language: GateLanguage;
  /** The session the button was last drawn for: a press leads there, and not to another one that is known since. */
  session: GateSession | undefined;
  readonly sessionOf: GatePanelHost['session'];
  readonly view: GatePanelHost['view'];
}

const panels = new Map<string, OpenPanel>();
/** The files being opened: the page of another side takes a while, and a second press meanwhile is the same Open. */
const opening = new Map<string, Promise<void>>();
/** Hears a change of the two gate settings, wherever it was made, while any gate is open. */
let watching: vscode.Disposable | undefined;

interface ChooseMessage {
  readonly type?: unknown;
  readonly fileId?: unknown;
  readonly sha256?: unknown;
  readonly choice?: unknown;
  readonly note?: unknown;
  readonly set?: unknown;
  readonly value?: unknown;
}


export interface GatePanelHost {
  /** The installed `coai-mcp`, or '' when none is. */
  readonly executable: () => string;
  /** Called after a click was answered, so the sidebar reads the files again. */
  readonly onChoice: (row: GateRow) => void;
  /** The row of a file as the last listing had it. */
  readonly latest: (key: string) => GateRow | undefined;
  /** The setting `coai.gateLanguage`. */
  readonly language: () => GateLanguage;
  /** How the person likes a gate page, as the settings say now (issue #1263). */
  readonly view: () => GateView;
  /** Keeps one choice of the gear menu. A refusal is said there; it never rejects. */
  readonly keepView: (change: GateViewChange) => Promise<unknown>;
  /** The other sides: a file of one is read and chosen there (issue #1217). */
  readonly others: Pick<GateSides, 'page' | 'choose'>;
  /** The terminal session that asks at a file, when it is known (issue #1254). */
  readonly session: (row: GateRow) => GateSession | undefined;
  /** Puts the number of a file on the clipboard. */
  readonly copyNumber: (fileId: string) => void;
  /** Copies the number and shows the session's terminal. */
  readonly goTo: (fileId: string, session: GateSession) => void;
}

/** Reveals the open panel of this file, drawn for this row and in the language of now, when there is one. */
function revealed(row: GateRow, language: GateLanguage): boolean {
  const existing = panels.get(gateKey(row));
  if (existing === undefined) {
    return false;
  }
  drawAgain(existing, row, language);
  existing.panel.reveal();
  return true;
}

/** Opens the panel of one file, or reveals it when it is open. */
const panelTitle = (row: GateRow, language: GateLanguage): string => `${gateWords(language)[row.gate]} · ${row.title}`;

/** Writes the whole page of a panel, and its tab's title. */
function draw(open: OpenPanel): void {
  open.session = open.sessionOf(open.row);
  open.panel.title = panelTitle(open.row, open.language);
  open.panel.webview.html = gatePanelHtml({ nonce: webviewNonce(), row: open.row, gateHtml: open.gateHtml, language: open.language, session: open.session?.name, view: open.view() });
}

/** The page the server built for this file, or nothing (and a message) when it cannot be read. */
async function pageOf(row: GateRow, others: GatePanelHost['others']): Promise<string | undefined> {
  if (isOther(row)) {
    const page = await others.page(row);
    if ('why' in page) {
      void vscode.window.showErrorMessage(`ConnectOtherAIs: the gate page of ${row.side.label} could not be read: ${page.why}`);
    }
    return 'html' in page ? page.html : undefined;
  }
  return readFile(row.path, 'utf8').catch((error: unknown) => {
    void vscode.window.showErrorMessage(`ConnectOtherAIs: the gate page ${row.path} could not be read: ${String(error)}`);
    return undefined;
  });
}

export function openGatePanel(row: GateRow, host: GatePanelHost): Promise<void> {
  const key = gateKey(row);
  const running = opening.get(key) ?? openPanel(row, host).finally(() => { opening.delete(key); });
  opening.set(key, running);

  return running;
}

async function openPanel(row: GateRow, host: GatePanelHost): Promise<void> {
  const language = host.language();
  if (revealed(row, language)) {
    return;
  }
  const gateHtml = await pageOf(row, host.others);
  if (gateHtml === undefined) {
    return;
  }
  const panel = vscode.window.createWebviewPanel(
    GATE_VIEW_TYPE,
    panelTitle(row, language),
    vscode.ViewColumn.Active,
    { enableScripts: true, retainContextWhenHidden: true, localResourceRoots: [] },
  );
  const open: OpenPanel = { panel, row, gateHtml, language, sending: false, ended: false, session: undefined, sessionOf: host.session, view: host.view };
  panels.set(gateKey(row), open);
  watchGateView(host.view);
  draw(open);
  // A listing that landed while the page was read found no panel to redraw, and the next one may say nothing new.
  redraw(open, host.latest(gateKey(row)) ?? row);
  // The row a click is checked against is the one the panel was LAST drawn from: a redrawn panel takes clicks for its new state.
  const handlers: Readonly<Record<string, (message: ChooseMessage) => void>> = {
    choose: (message) => { void choose(message, open, host); },
    save: () => { void saveCopy(open.row, gateHtml); },
    copyNumber: () => { host.copyNumber(open.row.fileId); },
    view: (message) => { keepView(message, host); },
    goToSession: () => { if (open.session !== undefined) { host.goTo(open.row.fileId, open.session); } },
  };
  panel.webview.onDidReceiveMessage((message: ChooseMessage | undefined) => { handlers[String(message?.type)]?.(message!); });
  panel.onDidDispose(() => {
    if (panels.get(gateKey(row)) === open) {
      panels.delete(gateKey(row));
    }
    if (panels.size === 0) {
      watching?.dispose();
      watching = undefined;
    }
  });
}

function watchGateView(view: () => GateView): void {
  watching ??= vscode.workspace.onDidChangeConfiguration((change) => {
    if (Object.values(GATE_VIEW_SETTINGS).some((setting) => change.affectsConfiguration(`coai.${setting}`))) {
      void tellGateViews(view);
    }
  });
}

/** Whether a listing says the decision's time otherwise than the panel, which drew its own clock right after Send. */
const otherTime = (shown: GateRow, row: GateRow): boolean => row.decided !== undefined && whenText(row.decided) !== whenText(shown.decided);

/** Whether a panel stays as it is drawn. */
const leaves = (shown: GateRow, row: GateRow): boolean => (shown.state === row.state ? !otherTime(shown, row) : isDecided(shown) && row.state !== GATE_CHANGED);

/**
 * A panel drawn from an older row is drawn again when the file's state changed (a file the models were picking now waits
 * for the person, or was chosen elsewhere). A row whose state is the same leaves the panel alone, so a note being typed stays. A choice is
 * for good: a listing from before it, or a short one that does not hold the file any more, takes nothing back.
 */
function redraw(open: OpenPanel, fresh: GateRow): void {
  const row = rowToShow(open, fresh);
  if (row !== open.row) {
    open.row = row;
    draw(open);
  }
}

/** The row the panel is to show: its own when it stays as it is drawn. */
function rowToShow(open: OpenPanel, fresh: GateRow): GateRow {
  // The page this panel frames was read for the first hash: a new hash is a page it never read, so it takes no clicks.
  const row = fresh.sha256 === open.row.sha256 ? fresh : { ...open.row, state: GATE_CHANGED };

  return leaves(open.row, row) ? open.row : row;
}

const staysDrawn = (open: OpenPanel): boolean => open.sending || open.ended;

/**
 * The panel of a file that is opened again: drawn once, also when only the language is another one. While a choice is being
 * recorded, and after an answer that ended it, the page stays as it is: a new one would offer Send again.
 */
function drawAgain(open: OpenPanel, fresh: GateRow, language: GateLanguage): void {
  if (staysDrawn(open) || open.language === language) {
    redraw(open, fresh);
    return;
  }
  open.row = rowToShow(open, fresh);
  open.language = language;
  draw(open);
}

/** Every open panel of ONE side is reconciled with that side's fresh listing: a listing of another side says nothing about it. */
export function refreshGatePanels(rows: readonly GateRow[], side?: string): void {
  for (const open of [...panels.values()].filter((one) => one.row.side?.key === side)) {
    redraw(open, rows.find((row) => row.fileId === open.row.fileId) ?? { ...open.row, state: GATE_GONE });
  }
}

/** Whether any gate panel is open: the sidebar keeps reading the files for it while the sidebar itself is hidden. */
export const gatePanelsOpen = (): boolean => panels.size > 0;

/** The answer to one click: a recorded choice is drawn at once (issue #1228), anything else is a sentence on the page. A panel that was closed meanwhile is told nothing. */
function answer(open: OpenPanel, row: GateRow, click: Click, said: GateChooseResult): void {
  if (panels.get(gateKey(row)) !== open) {
    return;
  }
  if (said.recorded) {
    redraw(open, decidedRow(row, click.choice, click.note, new Date()));
  } else {
    open.ended = said.done;
    tell(open, said);
  }
}

/** Posts to a panel that may have been closed meanwhile: a closed panel's answer goes nowhere, and that is fine. */
function tell(open: OpenPanel, message: GateChooseResult | ({ readonly type: 'kept' } & GateView)): void {
  try {
    void Promise.resolve(open.panel.webview.postMessage(message)).catch(() => undefined);
  } catch {
    // disposed
  }
}

/** The saves of the gear menus, one after another: two quick presses must not write in the other order. */
let saves: Promise<void> = Promise.resolve();
let unsaved = 0;

/**
 * What is kept may have changed: after the saves that are under way every open page is told what is kept now, so no menu shows a
 * choice that was refused or that the Settings page or another page changed since. No page is drawn again for it: a note that is
 * being written stays.
 */
function tellGateViews(view: () => GateView, save: () => Promise<unknown> = () => Promise.resolve()): Promise<void> {
  unsaved += 1;
  saves = saves.then(save).catch(() => undefined).then(() => {
    unsaved -= 1;
    // Only after the last one: an answer between two presses would take the second one back on the page.
    if (unsaved === 0) {
      const kept = { type: 'kept', ...view() } as const;
      panels.forEach((open) => { tell(open, kept); });
    }
  });
  return saves;
}

/** A choice in the gear menu: kept, when its words are known. */
function keepView(message: ChooseMessage, host: GatePanelHost): void {
  const change = gateViewChange(message.set, message.value);
  if (change !== undefined) {
    void tellGateViews(() => host.view(), () => host.keepView(change));
  }
}

interface Click {
  readonly choice: string;
  readonly note: string;
}

/** The choice this click names, when it is this file's: the page sends what it was drawn with, and anything else is not a click on it. */
function clickOf(row: GateRow, message: ChooseMessage): Click | undefined {
  const choice = String(message.choice);
  if (!isFileOf(row, message) || !isChoiceOf(row, choice)) {
    return undefined;
  }
  return { choice, note: noteOf(message.note) };
}

const isFileOf = (row: GateRow, message: ChooseMessage): boolean => message.fileId === row.fileId && message.sha256 === row.sha256;
const isChoiceOf = (row: GateRow, choice: string): boolean => choice === 'neither' || row.cards.some((one) => one.id === choice);
const noteOf = (note: unknown): string => (typeof note === 'string' ? note : '');

/** Why a click cannot be sent, said to the person; nothing when it can. */
function refusal(row: GateRow, message: ChooseMessage, host: GatePanelHost): string | undefined {
  if (clickOf(row, message) === undefined) {
    return 'This click was for a page that is no longer shown. Choose again.';
  }
  return row.side === undefined && host.executable().length === 0 ? 'No coai-mcp is installed on this side.' : undefined;
}

/** One click, one `--gate-choose`: a second Send while the first runs is not sent. */
async function choose(message: ChooseMessage, open: OpenPanel, host: GatePanelHost): Promise<void> {
  const row = open.row;
  const refused = refusal(row, message, host);
  if (open.sending) {
    return;
  }
  if (refused !== undefined) {
    tell(open, { type: 'result', done: false, sentence: refused });
    return;
  }
  open.sending = true;
  try {
    const click = clickOf(row, message)!;
    answer(open, row, click, await (isOther(row) ? host.others.choose(row, click.choice, click.note) : send(row, click, host.executable())));
  } finally {
    open.sending = false;
    host.onChoice(row);
  }
}

/** Runs `--gate-choose` with the note in a temporary file (never an argument), and deletes the file whatever happens. */
const NOTE_NOT_WRITTEN: GateChooseResult = { type: 'result', done: false, sentence: 'The note could not be written to a temporary file. Try again.' };

/** One `--gate-choose`, as the sentence the person reads. */
async function run(executable: string, args: string[]): Promise<GateChooseResult> {
  const done = await serverRun(executable)(args, CHOOSE_CAP_MS).catch(() => ({ code: -1, output: '' }));
  return chooseResult(done.code, done.output);
}

async function send(row: GateRow, click: Click, executable: string): Promise<GateChooseResult> {
  const folder = await mkdtemp(join(tmpdir(), 'coai-gate-note-')).catch(() => undefined);
  if (folder === undefined) {
    return NOTE_NOT_WRITTEN;
  }
  try {
    const noteFile = join(folder, 'note.txt');
    const written = await writeFile(noteFile, click.note, 'utf8').then(() => true, () => false);
    return written ? await run(executable, chooseArgs(row, click.choice, noteFile)) : NOTE_NOT_WRITTEN;
  } finally {
    await rm(folder, { recursive: true, force: true }).catch(() => undefined);
  }
}

/** Where Save a copy starts: the first workspace folder, else the temp folder. */
const saveFolder = (): string => vscode.workspace.workspaceFolders?.[0]?.uri.fsPath ?? tmpdir();

async function saveCopy(row: GateRow, gateHtml: string): Promise<void> {
  const target = await vscode.window.showSaveDialog({
    defaultUri: vscode.Uri.file(join(saveFolder(), `${row.fileId}.html`)),
    filters: { 'Web page': ['html'] },
    saveLabel: 'Save a copy',
  });
  if (target === undefined) {
    return;
  }
  await vscode.workspace.fs.writeFile(target, new TextEncoder().encode(gateHtml)).then(
    () => undefined,
    (error: unknown) => { void vscode.window.showErrorMessage(`ConnectOtherAIs: the copy was not saved: ${String(error)}`); },
  );
}
