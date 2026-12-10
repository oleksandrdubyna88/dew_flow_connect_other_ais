import { basename, isAbsolute, join, relative } from 'node:path';

/**
 * The host of the Plans page (v2 epoch 4 E5 s2 t1): it finds the plans of the open folders, starts `coai-mcp --plan-tree` for the plan the page shows, and reads it again when a plan file
 * changes or on a poll — while the page is visible, and never otherwise. The editor's own objects (the folders, the disk, git, the server, the clock, the file watcher, the folder dialog) arrive
 * through {@link PlansPorts}, so everything here runs in a test with a fake of each.
 *
 * <p><b>Nothing here starts until a page says `ready`.</b> The module that holds this class is loaded by the first open of the page (never at activation), and a page that has never said
 * `ready` has no watcher, no timer and no process. A hidden page is the same: the panel's `visible` is read, and a panel that is not shown has everything stopped.</p>
 *
 * <p><b>Security (SPEC section E).</b> A folder is one element of an argument list, never a part of a shell line; and a folder is read only when this host listed it (found in a workspace folder, or
 * chosen by the person in the folder dialog), so a page cannot make the server read a folder it names itself. A plan's own text is data: it is passed on as it came, and the page shows it as text.</p>
 */

export const PLANS_PAGE_ID = 'plans';
export const PLANS_TITLE = 'Plans';

/** How deep the search goes below an open folder (the folder itself is level 0), and how many plans it lists. */
export const MAX_DEPTH = 3;
export const MAX_PLANS = 20;
/** The most paths of the person's own choosing that the workspace keeps. */
export const MAX_KEPT = 20;
/** The server's time to answer, the quiet time after a change of a plan file, and the poll of a visible page. */
export const READ_TIMEOUT_MS = 20_000;
export const QUIET_MS = 2_000;
export const POLL_MS = 30_000;

const FEATURE_FILE = 'feature.yaml';
/** Folders the search never enters, whatever git says. */
const SKIPPED = new Set(['node_modules', '.git']);

export const UPDATE_THE_SERVER = 'The server is too old for the Plans page: this coai-mcp does not know the mode --plan-tree (exit 64). Update the server: install the newer coai from the ConnectOtherAIs menu, then read the plan again.';
export const NO_SERVER = 'The server (coai-mcp) is not installed here, so the plan cannot be read. Install it from the ConnectOtherAIs menu, then open this page again.';
export const TIMED_OUT = `The server did not answer within ${READ_TIMEOUT_MS / 1000} seconds. The plan may be very large or the machine busy; the page asks again at the next poll.`;

/** One entry of a folder. */
export interface Entry {
  readonly name: string;
  readonly directory: boolean;
}

export interface Disposable {
  dispose(): void;
}

/** What a run of the server answers: its exit code, what it printed, and (when it has no exit code) why. */
export interface RunResult {
  readonly code: number;
  readonly output: string;
  readonly ended?: string;
}

/** The part of a panel this host reads: whether it is shown, and when that changes or it is closed. */
export interface Tracked {
  readonly visible: boolean;
  onDidChangeViewState(listener: () => unknown): Disposable;
  onDidDispose(listener: () => unknown): Disposable;
}

export interface PlansPorts {
  /** The open folders of the workspace, as absolute paths. */
  roots(): readonly string[];
  /** The entries of a folder; a folder that cannot be read has none. */
  list(folder: string): Promise<readonly Entry[]>;
  /** Which of `candidates` (absolute folders under `root`) git ignores. Nothing is ignored when git cannot say. */
  ignored(root: string, candidates: readonly string[]): Promise<ReadonlySet<string>>;
  /** This side's `coai-mcp`, or empty when there is none. */
  executable(): string;
  /** One run of the server: `args` is an argument list, never a shell line. */
  run(executable: string, args: readonly string[], timeoutMs: number): Promise<RunResult>;
  /** The paths the person chose with the folder dialog, newest first, as the workspace keeps them. */
  kept(): readonly string[];
  keep(folders: readonly string[]): Promise<void>;
  /** The folder dialog of the editor; `undefined` when it was closed. */
  chooseFolder(): Promise<string | undefined>;
  /** Tells `onChange` about every change of a YAML file under `folder`. */
  watch(folder: string, onChange: () => void): Disposable;
  every(ms: number, fire: () => void): Disposable;
  after(ms: number, fire: () => void): Disposable;
  log(message: string, error: unknown): void;
}

export interface Plan {
  readonly path: string;
  readonly label: string;
  readonly kept: boolean;
}

/** A limit the search met: `depth` (levels below an open folder) or `count` (plans listed). */
export interface Cut {
  readonly kind: 'depth' | 'count';
  readonly limit: number;
}

export type Say = (message: Readonly<Record<string, unknown>>) => void;

/** The messages a page may post, as the host of the pages module checks them. */
export const PLANS_MESSAGES = {
  ready: {},
  select: { folder: { kind: 'string', max: 4096 } },
  rescan: {},
  openByPath: {},
} as const;

interface Found {
  readonly plans: readonly string[];
  readonly cuts: readonly Cut[];
}

const hasFeature = (entries: readonly Entry[]): boolean => entries.some((one) => one.name === FEATURE_FILE && !one.directory);

/** Code-unit order, the same on every machine and locale. */
const ordinal = (left: string, right: string): number => Number(left > right) - Number(left < right);

/** The folders below `dir` a search may enter: not a file, not `node_modules` or `.git`, in a fixed order. */
const subfolders = (dir: string, entries: readonly Entry[]): string[] => entries
  .filter((one) => one.directory && !SKIPPED.has(one.name))
  .map((one) => join(dir, one.name))
  .sort(ordinal);

async function listAll(ports: PlansPorts, folders: readonly string[]): Promise<(readonly Entry[])[]> {
  return Promise.all(folders.map((folder) => ports.list(folder).catch(() => [] as readonly Entry[])));
}

/** Whether the search may go on: false once the page that asked for it is hidden or a newer search started, and then the search asks git nothing more. */
export type Live = () => boolean;

/**
 * One level of the search of one open folder: the plans of `level`, and the folders of the next level that git does not ignore. The search also enters a folder that holds a plan, since a plan
 * may hold another (a plan at the top of a repository and the plans below it). `undefined` when the search was stopped before its git question.
 */
async function level(ports: PlansPorts, root: string, folders: readonly string[], live: Live): Promise<{ plans: string[]; next: string[]; any: boolean } | undefined> {
  const entries = await listAll(ports, folders);
  const plans = folders.filter((_folder, at) => hasFeature(entries[at] ?? []));
  const below = folders.flatMap((folder, at) => subfolders(folder, entries[at] ?? []));
  if (below.length > 0 && !live()) {
    return undefined;
  }
  const ignored = below.length === 0 ? new Set<string>() : await ports.ignored(root, below);
  const next = below.filter((one) => !ignored.has(one));

  return { plans, next, any: next.length > 0 };
}

/** A plan found, and the level it was found at (the open folder itself is 0). */
interface Placed {
  readonly path: string;
  readonly depth: number;
}

/** The plans of one open folder, level by level, and whether the depth limit cut the search; `undefined` when it was stopped. */
async function searchRoot(ports: PlansPorts, root: string, live: Live): Promise<{ plans: Placed[]; cut: boolean } | undefined> {
  const plans: Placed[] = [];
  let folders = [root];
  for (let depth = 0; depth <= MAX_DEPTH; depth += 1) {
    const here = await level(ports, root, folders, live);
    if (here === undefined) {
      return undefined;
    }
    plans.push(...here.plans.map((path) => ({ path, depth })));
    if (depth === MAX_DEPTH) {
      return { plans, cut: here.any };
    }
    folders = here.next;
  }

  return { plans, cut: false };
}

/**
 * The plans of every open folder: at most {@link MAX_PLANS}, shallow ones first ACROSS the open folders (a plan at the top of the second folder comes before the deep plans of the first),
 * in the order of the folders within one level, and the limits that cut the search. `undefined` when `live` said to stop: a hidden page starts no git.
 */
export async function findPlans(ports: PlansPorts, live: Live): Promise<Found | undefined> {
  const searched: { plans: Placed[]; cut: boolean }[] = [];
  for (const root of ports.roots()) {
    const found = await searchRoot(ports, root, live);
    if (found === undefined) {
      return undefined;
    }
    searched.push(found);
  }
  // A stable sort: within one level the folders keep their order.
  const unique = [...new Set(searched.flatMap((one) => one.plans).sort((left, right) => left.depth - right.depth).map((one) => one.path))];

  return { plans: unique.slice(0, MAX_PLANS), cuts: cutsOf(searched.some((one) => one.cut), unique.length) };
}

/** The limits a search met: the depth, when a level below the last was left unsearched, and the count, when more plans were found than are listed. */
function cutsOf(deep: boolean, found: number): Cut[] {
  return [...(deep ? [{ kind: 'depth', limit: MAX_DEPTH } as const] : []), ...(found > MAX_PLANS ? [{ kind: 'count', limit: MAX_PLANS } as const] : [])];
}

/** The sentence a failed run of the server is shown as. */
export function sentenceOf(result: RunResult): string {
  return ENDED_SENTENCES[result.ended ?? ''] ?? CODE_SENTENCES[result.code] ?? `The server stopped with exit code ${result.code}, so the plan could not be read.`;
}

const ENDED_SENTENCES: Readonly<Record<string, string>> = { timeout: TIMED_OUT, 'not-started': NO_SERVER };

const CODE_SENTENCES: Readonly<Record<number, string>> = {
  64: UPDATE_THE_SERVER,
  65: 'The server says this folder is not a work plan it can read (exit 65): it needs a feature.yaml inside a git checkout.',
  74: 'The server could not read the plan files or its database (exit 74). Check that they are readable, then read the plan again.',
};

/** Text as JSON, or `undefined` when it is not JSON. */
function parsed(output: string): unknown {
  try {
    return JSON.parse(output);
  } catch {
    return undefined;
  }
}

/** The answer as an object, or `undefined` when it is not the answer of `--plan-tree`. */
function treeOf(output: string): Record<string, unknown> | undefined {
  const tree = parsed(output) as { mode?: unknown; items?: unknown } | null | undefined;

  return tree?.mode === 'plan-tree' && Array.isArray(tree.items) ? tree as Record<string, unknown> : undefined;
}

/** The label a plan has in the list: its path under the open folder that holds it, or its whole path. */
function labelOf(ports: PlansPorts, path: string): string {
  const root = ports.roots().find((one) => path === one || path.startsWith(one + '/') || path.startsWith(one + '\\'));
  if (root === undefined) {
    return path;
  }

  return path === root ? basename(root) : relative(root, path);
}

export class PlansHost {
  private readonly panels = new Set<Tracked>();
  private say: Say | undefined;
  private ready = false;
  private plans: Plan[] = [];
  private cuts: Cut[] = [];
  private selected = '';
  private reading = 0;
  private again = false;
  /** The number of the newest read started: only the newest read tells the page, so an older read that ends later never replaces a newer answer. */
  private issued = 0;
  private sentText = new Map<string, string>();
  /** The number of the newest search: only the newest search tells the page, so a slow one that ends later never replaces the list or the selection of a newer one. */
  private scans = 0;
  /** A search that the hiding of the page stopped: it runs again when the page is shown. */
  private owed = false;
  /** The plan the person just opened by path: the search that lists it selects it, in the same step that tells the page. */
  private wanted: string | undefined;
  private watcher: Disposable | undefined;
  private poll: Disposable | undefined;
  private quiet: Disposable | undefined;

  constructor(private readonly ports: PlansPorts) {}

  /** Tells the host of a panel of the page: it is read for `visible`, and a change of it or its closing stops or restarts the watching. */
  track(panel: Tracked): void {
    this.panels.add(panel);
    const changed = panel.onDidChangeViewState(() => { this.viewChanged(); });
    const closed = panel.onDidDispose(() => {
      this.panels.delete(panel);
      changed.dispose();
      closed.dispose();
      this.viewChanged();
    });
  }

  private visible(): boolean {
    return [...this.panels].some((one) => one.visible);
  }

  private viewChanged(): void {
    if (!this.ready) {
      return;
    }
    if (!this.visible()) {
      this.disarm();

      return;
    }
    if (this.owed) {
      this.owed = false;
      void this.rescan();

      return;
    }
    this.arm();
    void this.reread(false);
  }

  /** What the page posts. */
  async handle(message: Readonly<Record<string, unknown>>, say: Say): Promise<void> {
    this.say = say;
    const act = this.actions(message)[String(message['type'])];
    if (act === undefined) {
      // The pages module lets only the messages of PLANS_MESSAGES through; one that is not there is a defect, never a press of "open a plan by path".
      throw new Error(`the Plans host has no message ${JSON.stringify(message['type'])}; it takes ${Object.keys(PLANS_MESSAGES).join(', ')}`);
    }
    await act();
  }

  /** What each message of the page does. An own-property lookup: a type such as 'toString' is no message. */
  private actions(message: Readonly<Record<string, unknown>>): Readonly<Record<string, (() => Promise<void>) | undefined>> {
    return Object.assign(Object.create(null) as Record<string, () => Promise<void>>, {
      ready: () => this.start(),
      select: () => this.select(String(message['folder'])),
      rescan: () => this.rescan(),
      openByPath: () => this.openByPath(),
    });
  }

  private async start(): Promise<void> {
    this.ready = true;
    this.sentText = new Map();
    await this.rescan();
  }

  /**
   * Makes `folder` the plan shown. The page clears its tree when the plan changes, so what was sent of `folder` before is forgotten and its next answer is sent again, forced or not;
   * an answer the page already has is still not sent twice.
   */
  private choose(folder: string): void {
    if (folder !== this.selected) {
      this.selected = folder;
      this.sentText.delete(folder);
    }
  }

  private knows(folder: string): boolean {
    return this.plans.some((one) => one.path === folder);
  }

  private async select(folder: string): Promise<void> {
    if (!this.knows(folder)) {
      return;
    }
    this.choose(folder);
    // The page learns the new selection before its tree comes, so it takes that tree and drops the old plan's.
    this.tell();
    this.arm();
    // Through the visibility check: a selection that comes while the page is hidden starts no process; the page reads it when it is shown again.
    await this.reread(true);
  }

  /** Looks for the plans again, tells the page, and reads the plan it shows. Only the newest search tells the page; one stopped because the page was hidden runs again when it is shown. */
  private async rescan(): Promise<void> {
    this.scans += 1;
    const scan = this.scans;
    const newest = (): boolean => scan === this.scans;
    const found = await findPlans(this.ports, () => newest() && this.visible());
    if (found === undefined) {
      this.owed ||= newest();

      return;
    }
    const kept = await this.keptPlans(new Set(found.plans));
    if (!newest()) {
      return;
    }
    this.publish(found, kept);
    this.arm();
    await this.reread(true);
  }

  /** Takes the plans a search found and tells the page the list and the selection in one step, before any read of the plan selected can answer. */
  private publish(found: Found, kept: readonly Plan[]): void {
    this.plans = [...found.plans.map((path) => ({ path, label: labelOf(this.ports, path), kept: false })), ...kept];
    this.cuts = [...found.cuts];
    const wanted = this.wanted;
    this.wanted = undefined;
    this.choose(this.nextSelection(wanted));
    this.tell();
  }

  /** The plan to show after a search: the one the person just opened by path, else the one shown when it is still listed, else the first. */
  private nextSelection(wanted: string | undefined): string {
    const listed = [wanted, this.selected].find((one) => one !== undefined && this.knows(one));

    return listed ?? this.plans[0]?.path ?? '';
  }

  /** The paths the person chose that still hold a plan and that the workspace search did not list. */
  private async keptPlans(listed: ReadonlySet<string>): Promise<Plan[]> {
    const own = this.ports.kept().filter((path) => !listed.has(path));
    const entries = await listAll(this.ports, own);

    return own.filter((_path, at) => hasFeature(entries[at] ?? [])).map((path) => ({ path, label: path, kept: true }));
  }

  private tell(): void {
    this.say?.({ type: 'plans', plans: this.plans, cuts: this.cuts, selected: this.selected });
  }

  /** The folder the person chose when it holds a plan; otherwise nothing, and the page is told why when it was a folder. */
  private async chosenPlan(): Promise<string | undefined> {
    const chosen = await this.ports.chooseFolder();
    if (chosen === undefined || !isAbsolute(chosen)) {
      return undefined;
    }

    return (await this.holdsPlan(chosen)) ? chosen : undefined;
  }

  /** Whether `folder` holds a feature.yaml; when it does not, the page is told. */
  private async holdsPlan(folder: string): Promise<boolean> {
    const holds = hasFeature(await this.ports.list(folder).catch(() => [] as readonly Entry[]));
    if (!holds) {
      this.say?.({ type: 'problem', folder: '', text: `The folder ${folder} holds no feature.yaml, so it is not a plan.` });
    }

    return holds;
  }

  private async openByPath(): Promise<void> {
    const chosen = await this.chosenPlan();
    if (chosen === undefined) {
      return;
    }
    await this.ports.keep([chosen, ...this.ports.kept().filter((one) => one !== chosen)].slice(0, MAX_KEPT));
    // Not chosen here: a poll during the search would read it before the page knows it is shown. The search selects it in the step that tells the page.
    this.wanted = chosen;
    await this.rescan();
  }

  private async reread(force: boolean): Promise<void> {
    if (this.selected.length > 0 && this.visible()) {
      await this.read(this.selected, force);
    }
  }

  /** One read of `folder`; a change that comes while it runs is not lost, it makes one more read after it. */
  private async read(folder: string, force: boolean): Promise<void> {
    this.reading += 1;
    this.issued += 1;
    const ticket = this.issued;
    try {
      await this.ask(folder, force, ticket);
    } catch (error) {
      this.failed(folder, error, force, ticket);
    } finally {
      this.reading -= 1;
      this.afterRead();
    }
  }

  /**
   * A read that threw: logged, and told to the page by the same road as a failure the server answered, so the page keeps its last tree marked stale and the next good answer, also the
   * same tree, clears the mark.
   */
  private failed(folder: string, error: unknown, force: boolean, ticket: number): void {
    this.ports.log(`the plan ${folder} could not be read`, error);
    this.problem(folder, `The plan could not be read: ${error instanceof Error ? error.message : String(error)}`, force, ticket);
  }

  private afterRead(): void {
    if (this.again && this.reading === 0) {
      this.again = false;
      void this.reread(false);
    }
  }

  private async ask(folder: string, force: boolean, ticket: number): Promise<void> {
    const executable = this.ports.executable();
    if (executable.length === 0) {
      this.problem(folder, NO_SERVER, force, ticket);

      return;
    }
    this.shown(folder, await this.ports.run(executable, ['--plan-tree', folder, '--json'], READ_TIMEOUT_MS), force, ticket);
  }

  /** What the page is told of one run of the server: the tree, or the sentence of what went wrong. */
  private shown(folder: string, result: RunResult, force: boolean, ticket: number): void {
    const tree = result.code === 0 ? treeOf(result.output) : undefined;
    if (tree === undefined) {
      this.problem(folder, result.code === 0 ? 'The server answered with text that is not a plan tree.' : sentenceOf(result), force, ticket);

      return;
    }
    this.answer(folder, `tree:${result.output.trim()}`, { type: 'tree', folder, tree }, force, ticket);
  }

  private problem(folder: string, text: string, force: boolean, ticket: number): void {
    this.answer(folder, `problem:${text}`, { type: 'problem', folder, text }, force, ticket);
  }

  /** Whether the page need not be told: the plan is not the one shown, the page is hidden, or it already has this answer (and the send is not forced). */
  private skipped(folder: string, text: string, force: boolean): boolean {
    return folder !== this.selected || !this.visible() || (!force && this.sentText.get(folder) === text);
  }

  /** Sends `message` unless a newer read was started after this one, or {@link skipped}. */
  private answer(folder: string, text: string, message: Readonly<Record<string, unknown>>, force: boolean, ticket: number): void {
    if (ticket !== this.issued || this.skipped(folder, text, force)) {
      return;
    }
    this.sentText.set(folder, text);
    this.say?.(message);
  }

  /** Starts watching the plan shown and the poll, when the page is ready and visible; does nothing twice. */
  private arm(): void {
    if (this.ready && this.visible()) {
      this.poll ??= this.ports.every(POLL_MS, () => { this.tick(); });
      this.watchSelected();
    }
  }

  private watchSelected(): void {
    this.watcher?.dispose();
    this.watcher = this.selected.length === 0 ? undefined : this.ports.watch(this.selected, () => { this.changed(); });
  }

  /** Stops every watcher and timer. */
  private disarm(): void {
    for (const one of [this.watcher, this.poll, this.quiet]) {
      one?.dispose();
    }
    this.watcher = undefined;
    this.poll = undefined;
    this.quiet = undefined;
  }

  /** The poll: a read, unless one is running. */
  private tick(): void {
    if (this.reading === 0) {
      void this.reread(false);
    }
  }

  /** A change of a plan file: one read after {@link QUIET_MS} with no other change. */
  private changed(): void {
    this.quiet?.dispose();
    this.quiet = this.ports.after(QUIET_MS, () => {
      if (this.reading > 0) {
        this.again = true;

        return;
      }
      void this.reread(false);
    });
  }
}
