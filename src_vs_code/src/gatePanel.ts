/**
 * The panel of one gate file, `coai.gateView` (issue #1174, plan section 11): one panel per file, revealed when it is
 * already open. It shows the page the server built and sends the person's click to `coai-mcp --gate-choose`.
 */
import { mkdtemp, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import * as vscode from 'vscode';
import { decidedRow, GATE_CHANGED, GATE_GONE, type GateRow, gateKey, isDecided, whenText } from './gatesList';
import { type GateSides, isOther } from './gateSides';
import { type GateLanguage } from './gateLanguage';
import { GATE_VIEW_SETTINGS, gateViewChange, type GateView, type GateViewChange } from './gateView';
import { filled, gateWords } from './gatePanelWords';
import { chooseArgs, chooseResult, type GateChooseResult } from './gateChoose';
import { sideName } from './gateNotePage';
import { type GatePageRead, type GatePageShown, ownPage } from './gatePageShown';
import { gatePanelHtml } from './gatePanelPage';
import { picturesOnDisk, type ShownPicture } from './gatePictureFiles';
import { choosePicturesArgs, choosePicturesInput, choosePicturesResult, dataUrl, type GatePicture, type GateSentPicture, PICTURES_MS, sentPictures, withPicture } from './gatePictures';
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
  /** The page in the frame, as it was when the file was opened: an update, or the choice, does not draw it anew. */
  readonly page: GatePageShown;
  /** The language the words around the drawing were last drawn in: the setting's, as it was when the file was opened. */
  language: GateLanguage;
  /** The session the button was last drawn for: a press leads there, and not to another one that is known since. */
  session: GateSession | undefined;
  readonly sessionOf: GatePanelHost['session'];
  readonly view: GatePanelHost['view'];
  /** The pictures of the note that is being written here; after a choice made here, the ones that were sent. They go with the panel. */
  pictures: readonly GatePicture[];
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
  readonly pictures?: unknown;
  readonly id?: unknown;
  readonly data?: unknown;
  readonly n?: unknown;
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
  open.panel.webview.html = gatePanelHtml({ nonce: webviewNonce(), row: open.row, page: open.page, language: open.language, session: open.session?.name, view: open.view(), pictures: picturesFor(open) });
}

/** How many pictures the page can ask for: those of this panel, or those of a sent note on this side's own disk. */
function picturesFor({ row, pictures }: OpenPanel): number {
  return pictures.length > 0 || row.side !== undefined ? pictures.length : (row.images ?? []).length;
}

const readPage = (row: GateRow, { others }: GatePanelHost, program: string): Promise<GatePageRead> =>
  (isOther(row) ? others.page(row) : ownPage(row, program === '' ? undefined : serverRun(program)));

/** The page of this file, or nothing (and a message) when it cannot be read. */
async function pageOf(row: GateRow, host: GatePanelHost): Promise<GatePageShown | undefined> {
  const page = await readPage(row, host, host.executable());
  if ('why' in page) {
    void vscode.window.showErrorMessage(`ConnectOtherAIs: the gate page ${isOther(row) ? `of ${row.side.label}` : row.path} could not be read: ${page.why}`);
    return undefined;
  }
  return page;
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
  const page = await pageOf(row, host);
  if (page === undefined) {
    return;
  }
  const panel = vscode.window.createWebviewPanel(
    GATE_VIEW_TYPE,
    panelTitle(row, language),
    vscode.ViewColumn.Active,
    { enableScripts: true, retainContextWhenHidden: true, localResourceRoots: [] },
  );
  const open: OpenPanel = { panel, row, page, language, sending: false, ended: false, session: undefined, sessionOf: host.session, view: host.view, pictures: [] };
  panels.set(gateKey(row), open);
  watchGateView(host.view);
  draw(open);
  // A listing that landed while the page was read found no panel to redraw, and the next one may say nothing new.
  redraw(open, host.latest(gateKey(row)) ?? row);
  // The row a click is checked against is the one the panel was LAST drawn from: a redrawn panel takes clicks for its new state.
  const handlers: Readonly<Record<string, (message: ChooseMessage) => void>> = {
    choose: (message) => { void choose(message, open, host); },
    picture: (message) => { if (isWriting(open)) { addPicture(message, open, host); } },
    removePicture: (message) => { if (isWriting(open)) { removePicture(message, open); } },
    pictures: () => { void showPictures(open); },
    save: () => { void saveCopy(open.row, page.html); },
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
function redraw(open: OpenPanel, fresh: GateRow, sent: readonly GatePicture[] = []): void {
  const row = rowToShow(open, fresh);
  if (row !== open.row) {
    forgetPictures(open, row, sent);
    open.row = row;
    draw(open);
  }
}

/** The file is decided: the pictures of a note that was being written here go, also while that note is on its way. Only the ones of the choice made here stay. */
function forgetPictures(open: OpenPanel, row: GateRow, sent: readonly GatePicture[]): void {
  if (open.row.state === 'waiting' && row.state !== 'waiting') {
    open.pictures = sent;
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
  const row = rowToShow(open, fresh);
  forgetPictures(open, row, []);
  open.row = row;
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
    redraw(open, decidedRow(row, click.choice, click.note, new Date(), click.pictures), click.pictures);
  } else {
    open.ended = said.done;
    tell(open, { ...said, sentence: inWords(open, said) });
  }
}

/** What an answer says, in the panel's language where it has words for it. */
function inWords({ row, language }: OpenPanel, { say, sentence }: GateChooseResult): string {
  const words = gateWords(language);
  const said = { oldServer: `${filled(words.oldServer, sideName(row, words))} ${words.nothingSent}`, notKnown: words.notKnown };

  return say === undefined ? sentence : said[say];
}

/** What the panel's page is told. */
type Told = GateChooseResult | ({ readonly type: 'kept' } & GateView) | { readonly type: 'pictures'; readonly images: readonly ShownPicture[] }
  | { readonly type: 'pictured'; readonly id: unknown; readonly n?: number; readonly problem?: string };

/** Posts to a panel that may have been closed meanwhile: a closed panel's answer goes nowhere, and that is fine. */
function tell(open: OpenPanel, message: Told): void {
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

/** Why this file's side takes no pictures, in the panel's language; nothing when it does. The newest listing knows: a server may have been updated since the file was opened. */
function noPictures(open: OpenPanel, host: GatePanelHost): string | undefined {
  const words = gateWords(open.language);
  const row = host.latest(gateKey(open.row)) ?? open.row;
  const refusals: readonly (readonly [boolean, string])[] = [[row.side?.textOnly === true, words.textOnly], [row.takesPictures !== true, words.oldServer]];

  return refusals.filter(([refused]) => refused).map(([, why]) => filled(why, sideName(row, words)))[0];
}

/** A picture that was pasted in the page: taken into this panel's note, or refused with the reason. */
function addPicture({ id, data }: ChooseMessage, open: OpenPanel, host: GatePanelHost): void {
  const refused = noPictures(open, host);
  if (refused === undefined) {
    tell(open, { type: 'pictured', id, ...taken(open, data) });
  } else {
    tell(open, { type: 'pictured', id, problem: refused });
  }
}

function taken(open: OpenPanel, data: unknown): { readonly n: number } | { readonly problem: string } {
  const answer = withPicture(open.pictures, data);
  if ('problem' in answer) {
    return { problem: gateWords(open.language)[answer.problem] };
  }
  open.pictures = [...open.pictures, answer.added];

  return { n: answer.added.n };
}

/** Whether a note is being written in this panel: only then its pictures change. */
const isWriting = (open: OpenPanel): boolean => !staysDrawn(open) && open.row.state === 'waiting';

function removePicture({ n }: ChooseMessage, open: OpenPanel): void {
  open.pictures = open.pictures.filter((one) => one.n !== n);
}

/** The pictures for a page that was just written: this panel's own, or the files of a sent note. */
async function showPictures(open: OpenPanel): Promise<void> {
  const images = open.pictures.length > 0 ? open.pictures.map((one) => ({ n: one.n, src: dataUrl(one) })) : await picturesOnDisk(open.row);
  tell(open, { type: 'pictures', images });
}

interface Click {
  readonly choice: string;
  readonly note: string;
  readonly pictures: readonly GateSentPicture[];
}

/** The choice this click names, when it is this file's: the page sends what it was drawn with, and anything else is not a click on it. */
function clickOf({ row, pictures: held }: OpenPanel, message: ChooseMessage): Click | undefined {
  const choice = String(message.choice);
  const pictures = sentPictures(held, message.pictures);
  if (!isFileOf(row, message) || !isChoiceOf(row, choice) || pictures === undefined) {
    return undefined;
  }
  return { choice, note: noteOf(message.note), pictures };
}

const isFileOf = (row: GateRow, message: ChooseMessage): boolean => message.fileId === row.fileId && message.sha256 === row.sha256;
const isChoiceOf = (row: GateRow, choice: string): boolean => choice === 'neither' || row.cards.some((one) => one.id === choice);
const noteOf = (note: unknown): string => (typeof note === 'string' ? note : '');

/** Why a click cannot be sent, said to the person; nothing when it can. */
function refusal(open: OpenPanel, message: ChooseMessage, host: GatePanelHost): string | undefined {
  const { row } = open;
  if (clickOf(open, message) === undefined) {
    return 'This click was for a page that is no longer shown. Choose again.';
  }
  return row.side === undefined && host.executable().length === 0 ? 'No coai-mcp is installed on this side.' : undefined;
}

/** One click, one `--gate-choose`: a second Send while the first runs is not sent. */
async function choose(message: ChooseMessage, open: OpenPanel, host: GatePanelHost): Promise<void> {
  const row = open.row;
  const refused = refusal(open, message, host);
  if (open.sending) {
    return;
  }
  if (refused !== undefined) {
    tell(open, { type: 'result', done: false, sentence: refused });
    return;
  }
  open.sending = true;
  try {
    const click = clickOf(open, message)!;
    answer(open, row, click, await (isOther(row) ? host.others.choose(row, click.choice, click.note, click.pictures) : sendHere(row, click, host.executable())));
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

/** A note with pictures goes through stdin whole: no screenshot stands in a temporary folder. */
async function sendWithPictures(row: GateRow, click: Click, executable: string): Promise<GateChooseResult> {
  const run = serverRun(executable, undefined, choosePicturesInput(click.note, click.pictures));
  const done = await run(choosePicturesArgs(row, click.choice), PICTURES_MS).catch(() => ({ code: -1, output: '' }));

  return choosePicturesResult(done.code, done.output);
}

const sendHere = (row: GateRow, click: Click, executable: string): Promise<GateChooseResult> =>
  (click.pictures.length === 0 ? send : sendWithPictures)(row, click, executable);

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
