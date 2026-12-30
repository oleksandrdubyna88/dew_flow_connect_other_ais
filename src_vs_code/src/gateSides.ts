/**
 * The gate files of the OTHER sides of this window (issue #1217): a session in a WSL distro writes its gate file there, so this window's own `coai-mcp` never lists it.
 *
 * <p>The `coai-mcp` of the side that owns a file answers for it: the list, the page and the choice. How a side is reached is its ROAD, and only that differs: `gateRoadWsl.ts` is the one road today, and a server
 * over SSH (issue #1218) is another object of the same shape. Everything here is the same for each of them.</p>
 *
 * <p>No import of `vscode`, and nothing here starts by itself: the sidebar asks, and a side that hangs holds neither the sidebar nor another side.</p>
 */
import { chooseArgs, chooseResult, type GateChooseResult } from './gatePanelPage';
import { GATES_ARGS, type GateRow, type GateSideName, type OtherGates, readGates, sideDataDir, type SideGates } from './gatesList';

/** Asks a mode of `coai-mcp` to read the data folder that Claude Code uses on ITS side. */
export const CLAUDE_FOLDER = '--claude-folder';

/** What one call on another side came to: `code` is -1 when it did not end by itself, and `ended` says why. */
export interface SideRun {
  readonly code: number;
  readonly output: string;
  readonly ended?: string | undefined;
  readonly stderrTail?: string | undefined;
}

export interface SideCall {
  /** What the server reads on stdin: a note, never an argument. */
  readonly input?: string;
  readonly ms: number;
  readonly maxBytes: number;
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

/** The only words that may follow the script: modes, flags, a file id, a hash and a variant. */
const WORD = /^[A-Za-z0-9_.-]{1,80}$/;

/** The `/bin/sh` command of one call, or nothing when a word is not one that may be sent. */
export const sideCommand = (args: readonly string[]): readonly string[] | undefined =>
  (args.every((one) => WORD.test(one)) ? ['/bin/sh', '-c', SIDE_SCRIPT, 'coai-gates', ...args] : undefined);

const LIST: SideCall = { ms: 15_000, maxBytes: 1024 * 1024 };
const PAGE: SideCall = { ms: 15_000, maxBytes: 16 * 1024 * 1024 };
const CHOICE: SideCall = { ms: 30_000, maxBytes: 64 * 1024 };
/** The data folder, or a page, could not be read (`GatesMode.NotRead`): the last line of stderr says why. */
const EX_NOT_READ = 74;
const LAST_LINE_MAX = 300;

const lastLineOf = (text: string): string => (text.trim().split('\n').at(-1) ?? '').replace(/\p{Cc}/gu, '').replace(/^\[coai-mcp\]\s*/, '').trim().slice(0, LAST_LINE_MAX);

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
  if (run.output.trim() === NOT_FOUND) {
    return 'no coai-mcp was found there';
  }

  return run.code === EX_NOT_READ ? serverSaid(run) : endedWith(run, call) ?? exitOf(run.code);
}

const failed = (error: unknown): SideRun => ({ code: -1, output: '', ended: `failed: ${String(error)}` });
const ask = (side: GateSide, args: readonly string[], call: SideCall): Promise<SideRun> => side.run(args, call).catch(failed);

const noRows = (run: SideRun): string => (run.code === 0 ? 'its answer could not be read' : whyNot(run, LIST));

/** A listing of another side. Without its `dataDir` the server passed the flag over, so the list may be of another folder: that server needs the update. */
function listed(side: GateSideName, run: SideRun): SideGates {
  const read = readGates(run.code, run.output);
  if (read.kind === 'none') {
    return { side, rows: [], unread: noRows(run) };
  }

  return read.kind === 'old' || sideDataDir(run.output) === undefined
    ? { side, rows: [], old: true }
    : { side, rows: read.rows.map((row) => ({ ...row, side })) };
}

/** Failed once: the last files stay on screen, with the reason beside them. An older server always lands. */
const kept = (now: SideGates, last: SideGates | undefined): SideGates => (now.unread === undefined ? now : { ...now, rows: last?.rows ?? [] });

/** The sides of a road that could not say which are up: what they said before, and the reason. */
function unlisted(road: GateSideName, answer: NotListed, last: readonly SideGates[]): readonly SideGates[] {
  const known = last.filter((one) => one.side.key !== road.key);

  return answer.maybeNone === true && known.length === 0 ? [] : [...known, { side: road, rows: [], unread: answer.why }];
}

const named = (side: GateSideName): GateSideName => ({ key: side.key, label: side.label });

/** The other sides of this window, what each said last, and the calls that open and choose a file of one. */
export class GateSides {
  /** One entry per road: the failure of the road itself, or its sides in the road's order. */
  private known: ReadonlyMap<string, readonly SideGates[]> = new Map();
  /** The newest read of each side: an older one that ends later is dropped, so a list from before a choice never lands after it. */
  private readonly turns = new Map<string, number>();
  private looking: Promise<void> | undefined;
  private lastLook = Number.NEGATIVE_INFINITY;

  /** @param landed called each time a side answered with something new, with that side's state */
  constructor(private readonly roads: readonly GateRoad[], private readonly landed: (one?: SideGates) => void, private readonly now: () => number = Date.now) {}

  /** What the lists show, or `reading` until the first look brought something: until then nobody may say that there are no files. */
  state(): OtherGates {
    return this.roads.every((road) => this.known.has(road.name.key)) ? this.roads.flatMap((road) => this.known.get(road.name.key) ?? []) : 'reading';
  }

  /** Asks every side now. While a look runs, a second one is that same look. */
  look(): Promise<void> {
    if (this.looking === undefined) {
      this.lastLook = this.now();
      this.looking = Promise.all(this.roads.map((road) => this.lookAlong(road))).then(() => { this.looking = undefined; });
    }

    return this.looking;
  }

  /** {@link look}, unless the last one started less than `everyMs` ago. */
  lookIfDue(everyMs: number): void {
    if (this.now() - this.lastLook >= everyMs) {
      void this.look();
    }
  }

  /** The page of a file, from its own side; a refusal is the sentence for the person. */
  async page(row: OtherRow): Promise<{ readonly html: string } | { readonly why: string }> {
    const run = await this.onSideOf(row, ['--gate-page', CLAUDE_FOLDER, '--file', row.fileId, '--sha256', row.sha256], PAGE);
    if ('why' in run) {
      return run;
    }
    if (run.code !== 0) {
      return { why: run.code === 75 ? 'it changed since the list was read; look for gate files again' : whyNot(run, PAGE) };
    }

    return { html: run.output };
  }

  /** The person's click, recorded by the side that owns the file; then that side is read again. */
  async choose(row: OtherRow, choice: string, note: string): Promise<GateChooseResult> {
    const [mode, ...rest] = chooseArgs(row, choice, '-');
    const run = await this.onSideOf(row, [mode!, CLAUDE_FOLDER, ...rest], { ...CHOICE, input: note });
    if ('why' in run) {
      return { type: 'result', done: false, sentence: `Not sent: ${run.why}.` };
    }

    return run.code === EX_NOT_READ ? { type: 'result', done: false, sentence: `Not recorded: ${whyNot(run, CHOICE)}` } : chooseResult(run.code, run.output);
  }

  /** Reads the side of one file again: the read that runs now may be from before the choice, so it is dropped. */
  async again(row: OtherRow): Promise<void> {
    this.turnOf(row.side.key);
    const side = await this.sideOf(row);
    if ('run' in side) {
      await this.read(side);
    }
  }

  private async onSideOf(row: OtherRow, args: readonly string[], call: SideCall): Promise<SideRun | { readonly why: string }> {
    const side = await this.sideOf(row);

    return 'run' in side ? ask(side, args, call) : side;
  }

  /** The side of a file, when it is up now. */
  private async sideOf(row: OtherRow): Promise<GateSide | { readonly why: string }> {
    const sides = await this.roadOf(row.side.key).sides();

    return 'why' in sides ? sides : sides.find((one) => one.key === row.side.key) ?? { why: `${row.side.label} is not running` };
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
    const answers = sides.map((side) => this.read(side));
    // A side that is not up leaves the lists at once, before the others have answered. On the first look nothing is known yet, and that is said by landing nothing.
    if (last.length > 0) {
      this.land(road, last.filter((one) => sides.some((side) => side.key === one.side.key)));
    }
    await Promise.all(answers);
    this.settle(road, sides);
  }

  /** The look is over: the sides in the road's order, and an empty road as "no other sides". */
  private settle(road: GateRoad, sides: readonly GateSide[]): void {
    const known = this.known.get(road.name.key) ?? [];
    this.land(road, sides.flatMap((side) => known.filter((one) => one.side.key === side.key)));
  }

  private async read(side: GateSide): Promise<void> {
    const turn = this.turnOf(side.key);
    const run = await ask(side, [...GATES_ARGS, CLAUDE_FOLDER], LIST);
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
