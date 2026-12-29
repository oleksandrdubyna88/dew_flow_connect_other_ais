/**
 * The panel of one gate file, `coai.gateView` (issue #1174, plan section 11): one panel per file, revealed when it is
 * already open. It shows the page the server built and sends the person's click to `coai-mcp --gate-choose`.
 */
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import * as vscode from 'vscode';
import { type GateRow, type GatesRead } from './gatesList';
import { chooseArgs, chooseResult, type GateChooseResult, gatePanelHtml } from './gatePanelPage';
import { serverRun } from './roundsDbRead';
import { webviewNonce } from './webviewNonce';

/** The view type of the panel. */
export const GATE_VIEW_TYPE = 'coai.gateView';

const CHOOSE_CAP_MS = 30_000;
/** The state of an open file that a fresh listing no longer holds (its folder went, or it aged out of the chosen ones). */
const GONE = 'gone';
/** One open panel: its webview, the row it was last drawn from, and the page it frames. */
interface OpenPanel {
  readonly panel: vscode.WebviewPanel;
  row: GateRow;
  /** True while this panel's `--gate-choose` runs. */
  sending: boolean;
  readonly gateHtml: string;
}

const panels = new Map<string, OpenPanel>();

interface ChooseMessage {
  readonly type?: unknown;
  readonly fileId?: unknown;
  readonly sha256?: unknown;
  readonly choice?: unknown;
  readonly note?: unknown;
}


export interface GatePanelHost {
  /** The installed `coai-mcp`, or '' when none is. */
  readonly executable: () => string;
  /** Called after a click was answered, so the sidebar reads the files again. */
  readonly onChoice: () => void;
}

/** Opens the panel of one file, or reveals it when it is open. */
export async function openGatePanel(row: GateRow, host: GatePanelHost): Promise<void> {
  const existing = panels.get(row.fileId);
  if (existing !== undefined) {
    redraw(existing, row);
    existing.panel.reveal();
    return;
  }
  let gateHtml: string;
  try {
    gateHtml = await readFile(row.path, 'utf8');
  } catch (error) {
    void vscode.window.showErrorMessage(`ConnectOtherAIs: the gate page ${row.path} could not be read: ${String(error)}`);
    return;
  }

  const panel = vscode.window.createWebviewPanel(
    GATE_VIEW_TYPE,
    `${row.gate === 'design' ? 'Design gate' : 'Architecture gate'} · ${row.title}`,
    vscode.ViewColumn.Active,
    { enableScripts: true, retainContextWhenHidden: true, localResourceRoots: [] },
  );
  const open: OpenPanel = { panel, row, gateHtml, sending: false };
  panels.set(row.fileId, open);
  panel.webview.html = gatePanelHtml({ nonce: webviewNonce(), row, gateHtml });
  // The row a click is checked against is the one the panel was LAST drawn from: a redrawn panel takes clicks for its new state.
  const handlers: Readonly<Record<string, (message: ChooseMessage) => void>> = {
    choose: (message) => { void choose(message, open, host); },
    save: () => { void saveCopy(open.row, gateHtml); },
  };
  panel.webview.onDidReceiveMessage((message: ChooseMessage | undefined) => { handlers[String(message?.type)]?.(message!); });
  panel.onDidDispose(() => { panels.delete(row.fileId); });
}

/**
 * A panel drawn from an older row is drawn again when the file's state changed (a file the models were picking now waits
 * for the person, or was chosen elsewhere). A row whose state is the same leaves the panel alone, so a note being typed stays.
 */
function redraw(open: OpenPanel, row: GateRow): void {
  if (open.row.state === row.state && open.row.sha256 === row.sha256) {
    return;
  }
  open.row = row;
  open.panel.webview.html = gatePanelHtml({ nonce: webviewNonce(), row, gateHtml: open.gateHtml });
}

/** Every open panel is reconciled with a fresh listing (the sidebar's 5-second read). */
export function refreshGatePanels(read: GatesRead): void {
  if (read.kind !== 'rows') {
    return;
  }
  const rows = read.rows;
  for (const open of panels.values()) {
    redraw(open, rows.find((row) => row.fileId === open.row.fileId) ?? { ...open.row, state: GONE });
  }
}

/** Whether any gate panel is open: the sidebar keeps reading the files for it while the sidebar itself is hidden. */
export const gatePanelsOpen = (): boolean => panels.size > 0;

/** Posts to a panel that may have been closed meanwhile: a closed panel's answer goes nowhere, and that is fine. */
function tell(open: OpenPanel, message: GateChooseResult): void {
  try {
    void Promise.resolve(open.panel.webview.postMessage(message)).catch(() => undefined);
  } catch {
    // disposed
  }
}

/** The choice this click names, when it is this file's: the page sends what it was drawn with, and anything else is not a click on it. */
function clickOf(row: GateRow, message: ChooseMessage): { readonly choice: string; readonly note: string } | undefined {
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
function refusal(row: GateRow, message: ChooseMessage, executable: string): string | undefined {
  if (clickOf(row, message) === undefined) {
    return 'This click was for a page that is no longer shown. Choose again.';
  }
  return executable.length === 0 ? 'No coai-mcp is installed on this side.' : undefined;
}

/** One click, one `--gate-choose`: a second Send while the first runs is not sent. */
async function choose(message: ChooseMessage, open: OpenPanel, host: GatePanelHost): Promise<void> {
  const row = open.row;
  const executable = host.executable();
  const refused = refusal(row, message, executable);
  if (open.sending) {
    return;
  }
  if (refused !== undefined) {
    tell(open, { type: 'result', done: false, sentence: refused });
    return;
  }
  open.sending = true;
  try {
    await send(open, row, clickOf(row, message)!, executable);
  } finally {
    open.sending = false;
    host.onChoice();
  }
}

/** Runs `--gate-choose` with the note in a temporary file (never an argument), and deletes the file whatever happens. */
async function send(open: OpenPanel, row: GateRow, click: { readonly choice: string; readonly note: string }, executable: string): Promise<void> {
  const folder = await mkdtemp(join(tmpdir(), 'coai-gate-note-')).catch(() => undefined);
  if (folder === undefined) {
    tell(open, { type: 'result', done: false, sentence: 'The note could not be written to a temporary file. Try again.' });
    return;
  }
  try {
    const noteFile = join(folder, 'note.txt');
    await writeFile(noteFile, click.note, 'utf8');
    const run = await serverRun(executable)(chooseArgs(row, click.choice, noteFile), CHOOSE_CAP_MS).catch(() => ({ code: -1, output: '' }));
    tell(open, chooseResult(run.code, run.output));
  } finally {
    await rm(folder, { recursive: true, force: true });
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
