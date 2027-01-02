/**
 * The gate files of the OTHER sides of this window (issue #1217): a session in a WSL distro writes its gate file there, so this window's own `coai-mcp` never lists it.
 *
 * <p>The `coai-mcp` of the side that owns a file answers for it: the list, the page and the choice. How a side is reached is its ROAD, and only that differs: `gateRoadWsl.ts` for the running distros, `gateRoadServers.ts`
 * for the servers that are open in this window's terminals (issue #1218). Everything here is the same for each of them, but one thing: a server is asked only when the person presses for it.</p>
 *
 * <p>No import of `vscode`, and nothing here starts by itself: the sidebar asks, and a side that hangs holds neither the sidebar nor another distro. Servers are asked in turn: each waits for the one before
 * it to answer or to run out of time.</p>
 */
import { chooseArgs, chooseResult, type GateChooseResult } from './gateChoose';
import { choosePicturesArgs, choosePicturesInput, choosePicturesResult, type GateSentPicture, PICTURES_MS } from './gatePictures';
import { CHANGED, drawnPage, EX_STALE, type GatePageRead, isDrawn, pageArgs, storedPage } from './gatePageShown';
import { decidedRow, type GateRow, gatesArgs, type GateSideName, type OtherGates, readGates, sideDataDir, type SideGates } from './gatesList';

/** Asks a mode of `coai-mcp` to read the data folder that Claude Code uses on ITS side. */
export const CLAUDE_FOLDER = '--claude-folder';

/** What one call on another side came to: `code` is -1 when it did not end by itself, and `ended` says why. */
export interface SideRun {
  readonly code: number;
  readonly output: string;
  readonly ended?: string | undefined;
  readonly stderrTail?: string | undefined;
  /** The road's own words for why there is no answer (`Permission denied`, a declined window). They follow "was not read: ". */
  readonly why?: string | undefined;
}

export interface SideCall {
  /** What the server reads on stdin: a note, never an argument. */
  readonly input?: string;
  readonly ms: number;
  readonly maxBytes: number;
  /** Asked while the call runs: true ends it. */
  readonly stop?: () => boolean;
}

/** One side that can be asked NOW: good for the call right after the road named it, because a side may stop. */
export interface GateSide extends GateSideName {
  readonly run: (args: readonly string[], call: SideCall) => Promise<SideRun>;
}

/** Why a road could not say which sides are up. `maybeNone`: a PC that has no such sides at all answers the same, so it is said only when sides were known before. */
export interface NotListed {
  readonly why: string;
  readonly maybeNone?: true;
}

/** One way to other sides. */
export interface GateRoad {
  /** The road itself, for the line that says that its sides could not even be listed. */
  readonly name: GateSideName;
  /** Its sides are asked only by {@link GateSides.request}, one after another: a call may open a window of CredsForDevs. No timer, no view and no choice reads them. */
  readonly onRequest?: true;
  /** The sides that are up now, or why nobody can say. Never starts one. Never rejects. */
  readonly sides: () => Promise<readonly GateSide[] | NotListed>;
}

/** A file of another side. */
export type OtherRow = GateRow & { readonly side: GateSideName };
export const isOther = (row: GateRow): row is OtherRow => row.side !== undefined;

/**
 * Runs the `coai-mcp` that Claude Code uses on a POSIX side, with the words given after it. Fixed text: the `command` of the user-level `mcpServers.coai` entry in Claude Code's user file, when it is an absolute path that
 * ends in `/coai-mcp` (only that path is taken out), else the one that the extension of a VS Code server installed. The entry is found by the two-space indent Claude Code writes the file with: no JSON string holds a line
 * break, so a line at that indent IS that key, and the entry of a project or of another server is never taken. With `IFS` empty and globbing off no word is split, so the text needs no double quote and stays the same through every command line it passes.
 */
export const SIDE_SCRIPT = [
  'IFS=; set -f; cd',
  "b=$(sed -n '/^  .mcpServers.: {$/,/^  }/{/^    .coai.: {$/,/^    }/s/^      .command.: .\\(\\/.*\\/coai-mcp\\).,\\{0,1\\}$/\\1/p;}' .claude.json 2>/dev/null)",
  'if ! [ -f $b ] || ! [ -x $b ]; then b=; fi',
  'for d in .vscode-server .vscode-server-insiders; do p=$HOME/$d/data/User/globalStorage/remsoftdev.connect-other-ais/coai-mcp; case $b in ?*) ;; *) if [ -x $p ]; then b=$p; fi ;; esac; done',
  'case $b in ?*) exec $b $@ ;; esac',
  'echo coai-mcp-not-found; exit 127',
].join('\n');

const NOT_FOUND = 'coai-mcp-not-found';

/** The only words that may follow the script: modes, flags, a file id, a hash, a variant, and a moment (`2026-12-31T22:00:00.000Z`). No shell gives any of these characters a meaning. */
const WORD = /^[A-Za-z0-9_.:+-]{1,80}$/;

/** The `/bin/sh` command of one call, or nothing when a word is not one that may be sent. */
export const sideCommand = (args: readonly string[]): readonly string[] | undefined =>
  (args.every((one) => WORD.test(one)) ? ['/bin/sh', '-c', SIDE_SCRIPT, 'coai-gates', ...args] : undefined);

const LIST: SideCall = { ms: 15_000, maxBytes: 1024 * 1024 };
const PAGE: SideCall = { ms: 15_000, maxBytes: 16 * 1024 * 1024 };
const CHOICE: SideCall = { ms: 30_000, maxBytes: 64 * 1024 };
/** How a choice goes to another side: with a note alone, and with pictures in it. */
const PLAIN = { ms: CHOICE.ms, args: (row: GateRow, choice: string): string[] => chooseArgs(row, choice, '-'), input: (note: string): string => note, result: chooseResult };
const WITH_PICTURES = { ms: PICTURES_MS, args: choosePicturesArgs, input: choosePicturesInput, result: choosePicturesResult };
/** The data folder, or a page, could not be read (`GatesMode.NotRead`): the last line of stderr says why. */
const EX_NOT_READ = 74;
const LAST_LINE_MAX = 300;

export const lastLineOf = (text: string): string => (text.trim().split('\n').at(-1) ?? '').replace(/\p{Cc}/gu, '').replace(/^\[coai-mcp\]\s*/, '').trim().slice(0, LAST_LINE_MAX);

const ENDS: Readonly<Record<string, (call: { readonly ms: number }) => string>> = {
  timeout: (call) => `it did not answer in ${call.ms / 1000} seconds`,
  capped: () => 'its answer was too large',
  'not-started': () => 'the program that reaches it could not be started',
};

/** What the server said on stderr when it could not read its folder or a page. */
const serverSaid = (run: SideRun): string => lastLineOf(run.stderrTail ?? '') || 'its data folder could not be read';
const endedWith = (run: SideRun, call: { readonly ms: number }): string | undefined => ENDS[String(run.ended)]?.(call);
const exitOf = (code: number): string => (code < 0 ? 'it did not answer' : `coai-mcp ended with exit ${code}`);

/** Why a call gave no answer, in words that follow "was not read: ". */
export function whyNot(run: SideRun, call: { readonly ms: number }): string {
  return run.why ?? unsaid(run, call);
}

function unsaid(run: SideRun, call: { readonly ms: number }): string {
  if (run.output.trim() === NOT_FOUND) {
    return 'no coai-mcp was found there';
  }

  return run.code === EX_NOT_READ ? serverSaid(run) : endedWith(run, call) ?? exitOf(run.code);
}

const failed = (error: unknown): SideRun => ({ code: -1, output: '', ended: `failed: ${String(error)}` });
const ask = (side: GateSide, args: readonly string[], call: SideCall): Promise<SideRun> => side.run(args, call).catch(failed);

const noRows = (run: SideRun): string => (run.code === 0 ? 'its answer could not be read' : whyNot(run, LIST));

const moreIn = ({ more, features }: Pick<SideGates, 'more' | 'features'>): Pick<SideGates, 'more' | 'features'> => ({ ...(more === undefined ? {} : { more }), ...(features === undefined ? {} : { features }) });

/** A listing of another side. Without its `dataDir` the server passed the flag over, so the list may be of another folder: that server needs the update. */
function listed(side: GateSideName, run: SideRun): SideGates {
  const read = readGates(run.code, run.output);
  if (read.kind === 'none') {
    return { side, rows: [], unread: noRows(run) };
  }

  return read.kind === 'old' || sideDataDir(run.output) === undefined
    ? { side, rows: [], old: true }
    : { side, rows: read.rows.map((row) => ({ ...row, side })), ...moreIn(read) };
}

/** Failed once: the last files stay on screen, with the reason beside them. An older server always lands. */
const kept = (now: SideGates, last: SideGates | undefined): SideGates => (now.unread === undefined ? now : { ...now, rows: last?.rows ?? [] });

/** The sides of a road that could not say which are up: what they said before, and the reason. */
function unlisted(road: GateSideName, answer: NotListed, last: readonly SideGates[]): readonly SideGates[] {
  const known = last.filter((one) => one.side.key !== road.key);

  return answer.maybeNone === true && known.length === 0 ? [] : [...known, { side: road, rows: [], unread: answer.why }];
}

const notUp = (road: GateRoad, side: GateSideName): { readonly why: string } => ({ why: `${side.label} ${road.onRequest ? 'was not found by the last look; look for gate files again' : 'is not running'}` });

/** Why no page came. */
const notShown = (run: SideRun): string => run.why ?? { 0: 'its answer was not a page', [EX_STALE]: CHANGED }[run.code] ?? whyNot(run, PAGE);

/**
 * Whether the stored page is asked for after a drawing that gave none. The server gives the stored page itself when it cannot draw, so this is for an answer that broke. Not for a file that changed or a side that
 * could not be reached, and not through CredsForDevs: every call there may ask the person again.
 */
const triesStored = ({ side }: OtherRow, { code, why }: SideRun): boolean => code !== EX_STALE && why === undefined && side.textOnly !== true;

/** The side of a file is not there to be asked: nothing was sent. */
const NOT_UP = 'not-up';

/** What the person reads when the server did not answer a choice. Whether a call that was cut off had recorded it is not known, so only a side that is not up is "not sent". */
function unanswered(side: GateSideName, run: SideRun): GateChooseResult | undefined {
  if (run.why === undefined && run.code !== EX_NOT_READ) {
    return undefined;
  }

  return { type: 'result', done: false, sentence: `${leadOf(side, run)}: ${whyNot(run, CHOICE).replace(/\.$/, '')}.` };
}

/** A call of the manual tests, with the words for a side that did not answer itself. */
function ranManual(row: OtherRow, run: SideRun): { readonly code: number; readonly output: string; readonly why?: string } {
  const said = unanswered(row.side, run);

  return { code: run.code, output: run.output, ...(said === undefined ? {} : { why: said.sentence }) };
}

function leadOf(side: GateSideName, run: SideRun): string {
  if (run.ended === NOT_UP) {
    return 'Not sent';
  }

  return run.why === undefined ? 'Not recorded' : side.label;
}

/** Only the very file that was chosen: a newer one may have taken its id meanwhile. */
const withChoice = (side: SideGates, row: GateRow): SideGates =>
  ({ ...side, rows: side.rows.map((one) => (one.fileId === row.fileId && one.sha256 === row.sha256 ? row : one)) });

const named = ({ key, label, server, textOnly }: GateSideName): GateSideName => ({ key, label, ...(server === undefined ? {} : { server }), ...(textOnly === undefined ? {} : { textOnly }) });

/** The other sides of this window, what each said last, and the calls that open and choose a file of one. */
export class GateSides {
  /** One entry per road: the failure of the road itself, or its sides in the road's order. */
  private known: ReadonlyMap<string, readonly SideGates[]> = new Map();
  /** The newest read of each side: an older one that ends later is dropped, so a list from before a choice never lands after it. */
  private readonly turns = new Map<string, number>();
  private looking: Promise<void> | undefined;
  /** Whether the look that runs now asks for the long lists. */
  private lookingLong = false;
  /** The press that runs now. It is not {@link looking}: a window of CredsForDevs may stay open for minutes, and WSL does not wait for it. */
  private requested: Promise<void> | undefined;
  /** The sides of the last press: a file of one is opened and chosen along the road that found it. */
  private asked: readonly GateSide[] = [];
  private lastLook = Number.NEGATIVE_INFINITY;

  /**
   * @param landed called each time a side answered with something new, with that side's state
   * @param history whether the log page is open, which shows the finished files too. A side that is read only on a press always gives the long list: one press serves the sidebar and the page.
   */
  constructor(private readonly roads: readonly GateRoad[], private readonly landed: (one?: SideGates) => void, private readonly history: () => boolean = () => false, private readonly now: () => number = Date.now) {}

  /** What the lists show, or `reading` until the first look brought something: until then nobody may say that there are no files. */
  state(): OtherGates {
    return this.timed().every((road) => this.known.has(road.name.key)) ? this.roads.flatMap((road) => this.known.get(road.name.key) ?? []) : 'reading';
  }

  /** Asks every side that may be asked without a press now. While a look runs, a second one is that same look, unless it asks for the long lists and the first did not: then the first one's answers are dropped. */
  look(): Promise<void> {
    const long = this.history();
    if (this.looking !== undefined && (this.lookingLong || !long)) {
      return this.looking;
    }
    this.lastLook = this.now();
    this.lookingLong = long;
    const mine: Promise<void> = Promise.all(this.timed().map((road) => this.lookAlong(road))).then(() => { this.looking = this.looking === mine ? undefined : this.looking; });
    this.looking = mine;

    return mine;
  }

  /** The person's press: asks the sides that are read only then. While one runs, a second press is that same one. */
  request(): Promise<void> {
    this.requested ??= Promise.all(this.roads.filter((road) => road.onRequest).map((road) => this.lookAlong(road))).then(() => undefined).finally(() => { this.requested = undefined; });

    return this.requested;
  }

  private timed(): readonly GateRoad[] {
    return this.roads.filter((road) => road.onRequest === undefined);
  }

  /** {@link look}, unless the last one started less than `everyMs` ago. */
  lookIfDue(everyMs: number): void {
    if (this.now() - this.lastLook >= everyMs) {
      void this.look();
    }
  }

  /** The page of a file, from its own side and drawn there when its server can; a refusal is the sentence for the person. */
  async page(row: OtherRow): Promise<GatePageRead> {
    if (!isDrawn(row)) {
      return this.stored(row);
    }
    const run = await this.askedFor('--gate-draw', row);

    return drawnPage(run) ?? (triesStored(row, run) ? this.stored(row) : { why: notShown(run) });
  }

  private async stored(row: OtherRow): Promise<GatePageRead> {
    const run = await this.askedFor('--gate-page', row);

    return run.code === 0 ? storedPage(row, run.output) : { why: notShown(run) };
  }

  private askedFor(mode: '--gate-draw' | '--gate-page', row: OtherRow): Promise<SideRun> {
    const [word, ...rest] = pageArgs(mode, row);

    return this.onSideOf(row, [word!, CLAUDE_FOLDER, ...rest], PAGE);
  }

  /** The person's click, recorded by the side that owns the file. */
  async choose(row: OtherRow, choice: string, note: string, images: readonly GateSentPicture[]): Promise<GateChooseResult> {
    const way = images.length === 0 ? PLAIN : WITH_PICTURES;
    const [mode, ...rest] = way.args(row, choice);
    const run = await this.onSideOf(row, [mode!, CLAUDE_FOLDER, ...rest], { ...CHOICE, ms: way.ms, input: way.input(note, images) });
    if (run.code === 0) {
      this.decide(decidedRow(row, choice, note, new Date(this.now()), images) as OtherRow);
    }

    return unanswered(row.side, run) ?? way.result(run.code, run.output);
  }

  /**
   * One call of the manual tests (issue #1264) on the side that owns the round. `why` is there when that side gave no answer of its own.
   *
   * @param input what goes to its stdin: the person's answers, and only they. A recorded answer is shown at once, like a choice
   */
  async manual(row: OtherRow, args: readonly string[], ms: number, input?: string): Promise<{ readonly code: number; readonly output: string; readonly why?: string }> {
    const [mode, ...rest] = args;
    if (input === undefined) {
      return ranManual(row, await this.onSideOf(row, [mode!, CLAUDE_FOLDER, ...rest], { ms, maxBytes: PAGE.maxBytes }));
    }
    const run = await this.onSideOf(row, [mode!, CLAUDE_FOLDER, ...rest], { ms, maxBytes: PAGE.maxBytes, input });
    if (run.code === 0) {
      this.decide({ ...row, state: 'answered', decided: new Date(this.now()).toISOString() });
    }

    return ranManual(row, run);
  }

  /** A side that is read only on a press shows the recorded choice at once; any other side is read again ({@link again}). */
  private decide(row: OtherRow): void {
    const road = this.roadOf(row.side.key);
    if (road.onRequest) {
      this.turnOf(row.side.key);
      const known = (this.known.get(road.name.key) ?? []).map((one) => (one.side.key === row.side.key ? withChoice(one, row) : one));
      this.land(road, known, known.find((one) => one.side.key === row.side.key));
    }
  }

  /** Reads the side of one file again: the read that runs now may be from before the choice, so it is dropped. A side that is read only on a press is left alone. */
  async again(row: OtherRow): Promise<void> {
    if (this.roadOf(row.side.key).onRequest) {
      return;
    }
    this.turnOf(row.side.key);
    const side = await this.sideOf(row);
    if ('run' in side) {
      await this.read(side);
    }
  }

  private async onSideOf(row: OtherRow, args: readonly string[], call: SideCall): Promise<SideRun> {
    const side = await this.sideOf(row);

    return 'run' in side ? ask(side, args, call) : { code: -1, output: '', ended: NOT_UP, why: side.why };
  }

  /** The side of a file, when it is up now; of a road that is asked only on a press, as the last press found it. */
  private async sideOf(row: OtherRow): Promise<GateSide | { readonly why: string }> {
    const road = this.roadOf(row.side.key);
    const sides = road.onRequest ? this.asked : await road.sides();

    return 'why' in sides ? sides : sides.find((one) => one.key === row.side.key) ?? notUp(road, row.side);
  }

  /** A side's key starts with its road's. */
  private roadOf(key: string): GateRoad {
    return this.roads.find((one) => key.startsWith(`${one.name.key}:`))!;
  }

  private async lookAlong(road: GateRoad): Promise<void> {
    const sides = await road.sides();
    const last = this.known.get(road.name.key) ?? [];
    if ('why' in sides) {
      // Nobody can say which sides are up: what they said last stays, and the road says why.
      this.land(road, unlisted(road.name, sides, last));

      return;
    }
    const answers = road.onRequest ? [this.inTurn(sides)] : sides.map((side) => this.read(side));
    this.keepOnly(road, sides);
    await Promise.all(answers);
    this.settle(road, sides);
  }

  /** A side that is not up leaves the lists at once, before the others have answered. On the first look nothing is known yet, and that is said by landing nothing. */
  private keepOnly(road: GateRoad, sides: readonly GateSide[]): void {
    const last = this.known.get(road.name.key) ?? []; // of now: a choice may have been recorded while the road looked for its sides
    if (last.length > 0) {
      this.land(road, last.filter((one) => sides.some((side) => side.key === one.side.key)));
    }
  }

  /** One after another: two windows of CredsForDevs at once would be two questions at once. */
  private async inTurn(sides: readonly GateSide[]): Promise<void> {
    this.asked = sides;
    for (const side of sides) {
      await this.read(side);
    }
  }

  /** The look is over: the sides in the road's order, and an empty road as "no other sides". */
  private settle(road: GateRoad, sides: readonly GateSide[]): void {
    const known = this.known.get(road.name.key) ?? [];
    this.land(road, sides.flatMap((side) => known.filter((one) => one.side.key === side.key)));
  }

  private async read(side: GateSide): Promise<void> {
    const turn = this.turnOf(side.key);
    const long = this.roadOf(side.key).onRequest === true || this.history();
    const run = await ask(side, [...gatesArgs(long), CLAUDE_FOLDER], LIST);
    if (this.turns.get(side.key) === turn) {
      this.landSide(listed(named(side), run));
    }
  }

  /** One side's answer, in the place it had, or as the newest one. */
  private landSide(answer: SideGates): void {
    const road = this.roadOf(answer.side.key);
    const known = this.known.get(road.name.key) ?? [];
    const place = known.findIndex((one) => one.side.key === answer.side.key);
    const now = kept(answer, known[place]);
    this.land(road, place < 0 ? [...known, now] : known.map((one, index) => (index === place ? now : one)), now);
  }

  /** The next read's number: every read of this side that started before it is dropped. */
  private turnOf(key: string): number {
    const turn = (this.turns.get(key) ?? 0) + 1;
    this.turns.set(key, turn);

    return turn;
  }

  private land(road: GateRoad, sides: readonly SideGates[], one?: SideGates): void {
    const before = this.known.get(road.name.key);
    this.known = new Map(this.known).set(road.name.key, sides);
    if (JSON.stringify(before) !== JSON.stringify(sides)) {
      this.landed(one);
    }
  }
}
