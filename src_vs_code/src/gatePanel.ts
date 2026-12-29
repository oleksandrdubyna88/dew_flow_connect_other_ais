/**
 * The panel of one gate file, `coai.gateView` (issue #1174, plan section 11): one panel per file, revealed when it is
 * already open. It shows the page the server built and sends the person's click to `coai-mcp --gate-choose`.
 */
import { mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import * as vscode from 'vscode';
import { type GateRow } from './gatesList';
import { chooseArgs, chooseResult, type GateChooseResult, gatePanelHtml } from './gatePanelPage';
import { serverRun } from './roundsDbRead';
import { webviewNonce } from './webviewNonce';

/** The view type of the panel. */
export const GATE_VIEW_TYPE = 'coai.gateView';

const CHOOSE_CAP_MS = 30_000;
const panels = new Map<string, vscode.WebviewPanel>();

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
    existing.reveal();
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
  panels.set(row.fileId, panel);
  panel.webview.html = gatePanelHtml({ nonce: webviewNonce(), row, gateHtml });
  const handlers: Readonly<Record<string, (message: ChooseMessage) => void>> = {
    choose: (message) => { void choose(row, message, panel, host); },
    save: () => { void saveCopy(row, gateHtml); },
  };
  panel.webview.onDidReceiveMessage((message: ChooseMessage | undefined) => { handlers[String(message?.type)]?.(message!); });
  panel.onDidDispose(() => { panels.delete(row.fileId); });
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

async function choose(row: GateRow, message: ChooseMessage, panel: vscode.WebviewPanel, host: GatePanelHost): Promise<void> {
  const click = clickOf(row, message);
  const executable = host.executable();
  if (click === undefined) {
    return;
  }
  if (executable.length === 0) {
    void panel.webview.postMessage({ type: 'result', done: false, sentence: 'No coai-mcp is installed on this side.' } satisfies GateChooseResult);
    return;
  }
  const { choice, note } = click;
  const folder = await mkdtemp(join(tmpdir(), 'coai-gate-note-'));
  try {
    const noteFile = join(folder, 'note.txt');
    await writeFile(noteFile, note, 'utf8');
    const run = await serverRun(executable)(chooseArgs(row, choice, noteFile), CHOOSE_CAP_MS).catch(() => ({ code: -1, output: '' }));
    void panel.webview.postMessage(chooseResult(run.code, run.output));
  } finally {
    await rm(folder, { recursive: true, force: true });
    host.onChoice();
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
  if (target !== undefined) {
    await vscode.workspace.fs.writeFile(target, new TextEncoder().encode(gateHtml));
  }
}
