/**
 * The panel of the manual tests of one piece of work (issue #1264): one panel, in which the tabs change the round. It holds what the person answers until it is sent, keeps it on the disk,
 * and sends it once to the `coai-mcp` that owns the round, here or on another side.
 */
import * as vscode from 'vscode';
import { filled } from './gatePanelWords';
import { dataUrl, type GatePicture, type GateSentPicture, PICTURES_MS, sentPictures, withPicture } from './gatePictures';
import type { GateSession } from './gateSession';
import { EX_UNKNOWN_MODE, type GateRow } from './gatesList';
import { type DraftAnswer, type ManualDraft, type ManualDrafts, NO_ANSWER } from './manualDraft';
import { earlierSlot, hasPictures, manualPageHtml } from './manualPage';
import { MANUAL_ANSWERS, manualAnswerArgs, manualImageArgs, type ManualPage, manualPageArgs, type ManualPicture, readManualPage } from './manualTests';
import { type ManualWords, manualWords } from './manualWords';
import { webviewNonce } from './webviewNonce';

/** The view type of the panel. */
export const MANUAL_VIEW_TYPE = 'coai.manualTests';
const READ_MS = 30_000;
const EX_NO_ROUND = 66;
const EX_STALE = 75;

/** What one call of `coai-mcp` came to. `why`: there is no answer of the server at all, and this is the reason in words. */
export interface ManualRun {
  readonly code: number;
  readonly output: string;
  readonly why?: string | undefined;
}

export interface ManualPanelHost {
  /** Runs a mode of the `coai-mcp` that owns the row. Never rejects. */
  readonly run: (row: GateRow, args: readonly string[], ms: number, input?: string) => Promise<ManualRun>;
  readonly drafts: ManualDrafts;
  /** The row of a round as the last listing had it. */
  readonly latest: (row: GateRow) => GateRow | undefined;
  readonly session: (row: GateRow) => GateSession | undefined;
  readonly copyNumber: (fileId: string) => void;
  readonly goTo: (fileId: string, session: GateSession) => void;
  /** Called after a round was sent, so the lists are read again. */
  readonly onSent: (row: GateRow) => void;
  /** Whether the answer stands beside the test; remembered for every round. */
  readonly wide: () => boolean;
  readonly keepWide: (wide: boolean) => void;
}

interface OpenPanel {
  readonly panel: vscode.WebviewPanel;
  readonly host: ManualPanelHost;
  row: GateRow;
  page: ManualPage;
  draft: ManualDraft;
  session: GateSession | undefined;
  sending: boolean;
  /** The newest thing that is being read for this panel: an older one that ends later is dropped. */
  turn: number;
}

const panels = new Map<string, OpenPanel>();
const opening = new Map<string, Promise<void>>();
const sideKey = (row: GateRow): string => row.side?.key ?? '';
const recordOf = (row: GateRow): string => row.manual?.record ?? row.fileId;
const panelKey = (row: GateRow): string => `${sideKey(row)}/${recordOf(row)}`;
/** A draft belongs to one text of one round on one side. */
const draftKey = (row: GateRow, page: ManualPage): string => `${sideKey(row)}/${page.fileId} ${page.sha256}`;
const wordsFor = (open: OpenPanel): ManualWords => manualWords(open.page.language);
const sideWord = (open: OpenPanel): string => open.row.side?.label ?? wordsFor(open).gate.thisSide;

/** Opens the panel of a round's work, or shows that round in the one that is open. */
export function openManualPanel(row: GateRow, host: ManualPanelHost): Promise<void> {
  const key = panelKey(row);
  const running = opening.get(key) ?? openPanel(row, host).finally(() => { opening.delete(key); });
  opening.set(key, running);

  return running;
}

async function openPanel(row: GateRow, host: ManualPanelHost): Promise<void> {
  const existing = panels.get(panelKey(row));
  if (existing !== undefined) {
    existing.panel.reveal();
    await showRound(existing, row);
    return;
  }
  const page = await readRound(row, host);
  if (typeof page === 'string') {
    void vscode.window.showErrorMessage(`ConnectOtherAIs: these manual tests could not be read: ${page}`);
    return;
  }
  const draft = await draftOf(row, page, host);
  const panel = vscode.window.createWebviewPanel(MANUAL_VIEW_TYPE, page.title, vscode.ViewColumn.Active, { enableScripts: true, retainContextWhenHidden: true, localResourceRoots: [] });
  const open: OpenPanel = { panel, host, row, page, draft, session: undefined, sending: false, turn: 0 };
  panels.set(panelKey(row), open);
  panel.webview.onDidReceiveMessage((message: PageMessage | undefined) => { HANDLERS[String(message?.type)]?.(open, message!); });
  panel.onDidDispose(() => { panels.delete(panelKey(row)); });
  draw(open);
  void host.drafts.prune().catch(() => undefined);
}

/** The round as its server tells it now, or why there is none. */
async function readRound(row: GateRow, host: ManualPanelHost): Promise<ManualPage | string> {
  const run = await host.run(row, manualPageArgs(row.fileId), READ_MS);

  return run.code === 0 ? readManualPage(run.output) ?? 'the answer of coai-mcp could not be read.' : run.why ?? exitText(run.code);
}

const exitText = (code: number): string => READ_EXITS[code] ?? `coai-mcp ended with exit ${code}.`;

const READ_EXITS: Readonly<Record<number, string>> = {
  [EX_NO_ROUND]: 'this round is no longer in the data folder.',
  [EX_UNKNOWN_MODE]: 'this coai-mcp does not know manual tests. Update it, then open them again.',
};

/** Only a round that was not sent has a draft to show; once it was sent, the draft goes. */
async function draftOf(row: GateRow, page: ManualPage, host: ManualPanelHost): Promise<ManualDraft> {
  if (page.state === 'answered') {
    void host.drafts.drop(draftKey(row, page)).catch(() => undefined);
    return {};
  }

  return host.drafts.read(draftKey(row, page));
}

function draw(open: OpenPanel): void {
  const { panel, page, row, host } = open;
  const words = wordsFor(open).gate;
  open.session = host.session(row);
  panel.title = `${words.manual} · ${page.title}`;
  panel.webview.html = manualPageHtml({ nonce: webviewNonce(), page, draft: open.draft, side: row.side?.label, session: open.session?.name, wide: host.wide(), noPictures: noPicturesOn(row, words.textOnly) });
}

/** Why no picture can go to the row's side, when its road takes none. */
const noPicturesOn = ({ side }: GateRow, words: string): string | undefined => (side?.textOnly === true ? filled(words, side.label) : undefined);

/** Reads a round of this work and shows it. What was typed in the round before is kept already. */
async function showRound(open: OpenPanel, row: GateRow): Promise<void> {
  const turn = open.turn += 1;
  const page = await readRound(row, open.host);
  if (typeof page === 'string') {
    say(open, page);
    return;
  }
  const draft = await draftOf(row, page, open.host);
  if (isCurrent(open, turn) && !isSame(open, page)) {
    Object.assign(open, { row, page, draft });
    draw(open);
  }
}

/** Nothing newer is being read for the panel, and nobody closed it. */
const isCurrent = (open: OpenPanel, turn: number): boolean => open.turn === turn && panels.get(panelKey(open.row)) === open;

/** Nothing of it would be drawn otherwise: the page stays, with the caret where it is. */
const isSame = (open: OpenPanel, page: ManualPage): boolean => JSON.stringify(open.page) === JSON.stringify(page);

/** What a listing of one side says about the open panels: a round that was sent or replaced elsewhere, or a new one of the same work, is read again. */
export function refreshManualPanels(rows: readonly GateRow[], side?: string): void {
  for (const open of [...panels.values()].filter((one) => sideKey(one.row) === (side ?? '') && !one.sending)) {
    const mine = rows.filter((row) => row.gate === 'manual' && recordOf(row) === recordOf(open.row));
    if (mine.some((row) => isNews(open.page, row))) {
      void showRound(open, mine.find((row) => row.fileId === open.page.fileId) ?? open.row);
    }
  }
}

/** The page does not know this round yet, or it shows the round in another state. */
const isNews = (page: ManualPage, row: GateRow): boolean => (row.fileId === page.fileId ? row.state !== page.state : page.rounds.every((one) => one.fileId !== row.fileId));

export const manualPanelsOpen = (): boolean => panels.size > 0;

// ---- what the page says

interface PageMessage {
  readonly type?: unknown;
  readonly id?: unknown;
  readonly answer?: unknown;
  readonly words?: unknown;
  readonly pictures?: unknown;
  readonly n?: unknown;
  readonly key?: unknown;
  readonly data?: unknown;
  readonly fileId?: unknown;
  readonly wide?: unknown;
}

const HANDLERS: Readonly<Record<string, (open: OpenPanel, message: PageMessage) => void>> = {
  draft: (open, message) => { writes(open, message, (now) => answered(now, message)); },
  picture: (open, message) => { addPicture(open, message); },
  removePicture: (open, message) => { writes(open, message, (now) => ({ ...now, pictures: now.pictures.filter((one) => one.n !== message.n) })); },
  pictures: (open) => { void showPictures(open); },
  send: (open) => { void send(open); },
  clear: (open) => { void clear(open); },
  copyNumber: ({ host, page }) => { host.copyNumber(page.fileId); },
  goToSession: ({ host, page, session }) => { if (session !== undefined) { host.goTo(page.fileId, session); } },
  copyPrepare: (open) => { void copyPrepare(open); },
  width: ({ host }, { wide }) => { host.keepWide(wide === true); },
  round: (open, { fileId }) => { toRound(open, String(fileId)); },
  newer: (open) => { toRound(open, open.page.replacedBy); },
};

function toRound(open: OpenPanel, fileId: string): void {
  if (open.page.rounds.some((one) => one.fileId === fileId)) {
    const row = { ...open.row, fileId };
    void showRound(open, open.host.latest(row) ?? row);
  }
}

const isWriting = (open: OpenPanel): boolean => open.page.state === 'waiting' && !open.sending;
/** Whether this is a test of the round, and its answer may still change. */
const takes = (open: OpenPanel, id: unknown): id is string => isWriting(open) && open.page.tests.some((one) => one.id === id);
const answerOf = (open: OpenPanel, id: string): DraftAnswer => open.draft[id] ?? NO_ANSWER;

/** One change of an answer that is being written: held here, and kept on the disk at once. */
function writes(open: OpenPanel, { id }: PageMessage, change: (now: DraftAnswer) => DraftAnswer): void {
  if (takes(open, id)) {
    keep(open, { ...open.draft, [id]: change(answerOf(open, id)) });
  }
}

function keep(open: OpenPanel, draft: ManualDraft): void {
  open.draft = draft;
  open.host.drafts.write(draftKey(open.row, open.page), draft).catch(() => { tell(open, { type: 'notKept' }); });
}

/** The answer as the page says it. Of the pictures it says only the words: their bytes are held here. */
function answered(now: DraftAnswer, { answer, words, pictures }: PageMessage): DraftAnswer {
  const said = sentPictures(now.pictures, pictures) ?? [];

  return {
    answer: MANUAL_ANSWERS.find((one) => one === answer) ?? '', words: typeof words === 'string' ? words : '',
    pictures: now.pictures.map((one) => said.find((other) => other.n === one.n) ?? one),
  };
}

const picturesOf = (draft: ManualDraft): readonly GatePicture[] => Object.values(draft).flatMap((one) => one.pictures);

function addPicture(open: OpenPanel, { id, key, data }: PageMessage): void {
  if (!takes(open, id)) {
    return;
  }
  const taken = withPictureOf(open, id, data);
  if ('problem' in taken) {
    tell(open, { type: 'pictured', key, problem: taken.problem });
    return;
  }
  writes(open, { id }, (now) => ({ ...now, pictures: [...now.pictures, taken.added] }));
  tell(open, { type: 'pictured', key, n: taken.added.n });
}

function withPictureOf(open: OpenPanel, id: string, data: unknown): { readonly added: GateSentPicture } | { readonly problem: string } {
  const words = wordsFor(open);
  const mine = answerOf(open, id).pictures;
  const taken = withPicture(mine, data, picturesOf(open.draft).filter((one) => !mine.some((other) => other.n === one.n)));
  if ('problem' in taken) {
    return { problem: taken.problem === 'tooMany' ? words.tooManyHere : words.gate[taken.problem] };
  }

  return { added: { ...taken.added, text: '' } };
}

// ---- the pictures

interface ShownImage {
  readonly n: number;
  readonly id?: string;
  readonly slot?: string;
  readonly text: string;
  readonly src?: string | undefined;
}

/** Every picture of a page that was just written: of the answers, and of an earlier round. The ones of a sent round are read from the server that has them. */
async function showPictures(open: OpenPanel): Promise<void> {
  const { page, draft } = open;
  if (!hasPictures({ page, draft })) {
    return;
  }
  const own = Object.entries(draft).flatMap(([id, one]) => one.pictures.map((picture) => ({ id, n: picture.n, text: picture.text, src: dataUrl(picture) })));
  const sent = page.answers.flatMap((one) => one.images.map((image) => imageOf(open, page.fileId, image, { id: one.id })));
  const earlier = page.tests.flatMap(({ earlier: was }) => (was === undefined ? [] : was.images.map((image) => imageOf(open, was.fileId, image, { slot: earlierSlot(was, image.n) }))));
  const images = [...own, ...await Promise.all([...sent, ...earlier])];
  if (open.page === page) {
    tell(open, { type: 'pictures', images });
  }
}

const IMAGE_SRC = /^data:image\/(?:png|jpeg|gif|webp);base64,[A-Za-z0-9+/=]+$/;

async function imageOf({ row, host }: OpenPanel, fileId: string, { n, text }: ManualPicture, where: Pick<ShownImage, 'id' | 'slot'>): Promise<ShownImage> {
  const run = await host.run({ ...row, fileId }, manualImageArgs(fileId, n), READ_MS);

  return { n, text, ...where, src: run.code === 0 ? imageSrc(run.output) : undefined };
}

function imageSrc(output: string): string | undefined {
  try {
    const src = dataUrl(JSON.parse(output) as GatePicture);

    return IMAGE_SRC.test(src) ? src : undefined;
  } catch {
    return undefined;
  }
}

// ---- Send

/** What goes to the server: every test, also the open ones, with the pictures in each answer. */
function toSend({ page, draft }: OpenPanel): string {
  const answers = page.tests.map(({ id }) => {
    const { answer, words, pictures } = draft[id] ?? NO_ANSWER;

    return { id, answer: answer === '' ? 'open' : answer, words, images: pictures.map(({ n, type, base64, text }) => ({ n, type, base64, text })) };
  });

  return JSON.stringify({ answers });
}

async function send(open: OpenPanel): Promise<void> {
  if (!isWriting(open)) {
    return;
  }
  const { row, page, host } = open;
  open.sending = true;
  try {
    const run = await host.run(row, manualAnswerArgs(page), PICTURES_MS, toSend(open));
    if (run.code === 0) {
      await host.drafts.drop(draftKey(row, page)).catch(() => undefined);
    }
    await afterSend(open, run);
  } finally {
    open.sending = false;
    host.onSent(row);
  }
}

/** Recorded, or too late: the round is drawn as its server has it now. Anything else is a sentence, and every answer stays. */
async function afterSend(open: OpenPanel, run: ManualRun): Promise<void> {
  if (run.code === 0 || run.code === EX_STALE) {
    await showRound(open, open.row);
  }
  if (run.code !== 0) {
    say(open, refusalOf(open, run));
  }
}

function refusalOf(open: OpenPanel, run: ManualRun): string {
  const words = wordsFor(open);
  if (run.code === EX_UNKNOWN_MODE) {
    return filled(words.updateServer, sideWord(open));
  }

  return run.why ?? (run.code < 0 ? words.answerNotKnown : sentenceOf(run));
}

/** The server's own sentence. */
function sentenceOf({ output, code }: ManualRun): string {
  const ended = `coai-mcp ended with exit ${code}.`;
  try {
    const said = Object(JSON.parse(output)) as { sentence?: unknown };

    return typeof said.sentence === 'string' ? said.sentence : ended;
  } catch {
    return ended;
  }
}

// ---- the small ones

async function clear(open: OpenPanel): Promise<void> {
  const words = wordsFor(open);
  if (isWriting(open) && await vscode.window.showWarningMessage(words.clearTip, { modal: true }, words.clear) === words.clear && isWriting(open)) {
    await open.host.drafts.drop(draftKey(open.row, open.page)).catch(() => undefined);
    open.draft = {};
    draw(open);
  }
}

async function copyPrepare(open: OpenPanel): Promise<void> {
  const ok = await vscode.env.clipboard.writeText(open.page.build.prepare).then(() => true, () => false);
  tell(open, { type: 'copied', ok });
}

/** What the panel's page is told. */
type Told = { readonly type: 'notKept' } | { readonly type: 'copied'; readonly ok: boolean } | { readonly type: 'result'; readonly sentence: string } | { readonly type: 'pictures'; readonly images: readonly ShownImage[] }
  | { readonly type: 'pictured'; readonly key: unknown; readonly n?: number; readonly problem?: string };

const say = (open: OpenPanel, sentence: string): void => { tell(open, { type: 'result', sentence }); };

/** Posts to a panel that may have been closed meanwhile: that message goes nowhere, and that is fine. */
function tell({ panel }: OpenPanel, message: Told): void {
  try {
    void Promise.resolve(panel.webview.postMessage(message)).catch(() => undefined);
  } catch {
    // disposed
  }
}
