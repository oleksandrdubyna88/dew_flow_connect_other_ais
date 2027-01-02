/**
 * Which databases of rounds there are for this window, and which one the Review rounds page shows (issue #1256).
 *
 * <p><b>Why.</b> Two settings name a data folder, and nothing compared them: the AI client's own `coai` entry says where the server writes, and the window's setting says what the window reads. A window could show an old
 * database for weeks and say "nothing to show" for today. So the page asks every place where a `coai-mcp` of this person may write, opens on the one with the newest round, and always says whose rounds these are.</p>
 *
 * <p><b>The rule of the page.</b> The label, the rows, the road of the next reads and the presses that write change TOGETHER, after the whole log of a store was read. A read that fails leaves the store that is shown. Until the
 * person has touched the page a newer store takes its place by itself; after that it is only offered.</p>
 *
 * <p>The other side's `coai.db` is never opened from here: it is in WAL mode, and its locks do not reach across the boundary. Its own `coai-mcp` is asked. No import of `vscode`.</p>
 */
import { createHash } from 'node:crypto';
import { isPlace, type OpenServer } from './gateRoadServers';
import type { GateRoad, GateSide, SideCall, SideRun } from './gateSides';
import type { SessionFile } from './rounds';
import { type DbLog } from './roundsDb';
import { type Found, type FoundRound, MAX_LIMIT, readFindings, readManyFindings, type RoundKey, type Run } from './roundsDbRead';
import { type FolderFlag, readStore, type StoreRead, type StoreRun } from './roundStoreRead';

/** `ask`: a server, asked only at a press. `stopped`: a WSL distro that is not running. `unreached`: a side that no road of this window leads to. */
export type StoreState = 'reading' | 'ready' | 'old' | 'unread' | 'stopped' | 'unreached' | 'ask';

/** One database, as the page and Setup name it. */
export interface RoundStore {
  readonly key: string;
  readonly label: string;
  readonly folder: string;
  /** When its newest round started (UTC), or nothing. */
  readonly newest: string;
  readonly state: StoreState;
  /** The folder of this window: only its database can be changed here. */
  readonly own?: true;
  /** Whether Claude Code writes into it; absent when its `coai-mcp` is too old to say. */
  readonly claude?: boolean;
  /** On the side of this window. */
  readonly here?: true;
  /** A folder that this window used before "Use one folder": it stays as it is. */
  readonly kept?: true;
  readonly why?: string;
}

export const OWN = 'own';
const CLAUDE_HERE = 'claude';

/** What the page draws: a store, and its log when the window's own files do not hold it. */
export interface ShownStore {
  readonly store: RoundStore;
  /** Names the store AND the folder it had: what the page sends back with every read. */
  readonly token: string;
  /** Another number when the rows have to be drawn again; only the cards change without it. */
  readonly version: number;
  readonly read?: { readonly log: DbLog; readonly sessions: readonly SessionFile[] };
}

export interface StorePorts {
  /** This side, as Setup names it: `Windows`, `WSL: Ubuntu`. */
  readonly here: string;
  readonly ownFolder: () => string;
  /** This side's `coai-mcp` without the folder of the window's setting. */
  readonly claude: StoreRun;
  /** This side's `coai-mcp` in the folder that is named. */
  readonly inFolder: (folder: string) => StoreRun;
  readonly samePlace: (one: string, other: string) => Promise<boolean>;
  /** The roads that may be asked at any time. */
  readonly roads: readonly GateRoad[];
  /** The servers in the open terminals: to name them costs nothing, a call is made only at a press. */
  readonly servers: { readonly open: () => readonly OpenServer[]; readonly road: GateRoad };
  /** The sides this profile was used on. */
  readonly seen: () => readonly string[];
  /** The folders that this window used before. */
  readonly kept: () => readonly string[];
  /** The start of the period that *What it keeps missing* is counted over. */
  readonly since: () => string;
  readonly now?: () => number;
}

/** A store with the way to read it. */
interface Known extends RoundStore {
  readonly run?: StoreRun;
  readonly flag?: FolderFlag;
  /** creds takes a short command only, so the keys of an export go in parts. */
  readonly keysAtOnce?: number;
}

/** The token of the window's own rows: another one as soon as the window uses another folder. */
const ownToken = (folder: string): string => `${OWN}#${createHash('sha256').update(folder).digest('hex').slice(0, 12)}`;

export const isOwnToken = (token: string): boolean => token === OWN || token.startsWith(`${OWN}#`);

/** The reads of what a round found, from the database that its row was drawn from. */
export interface FindingsReader {
  readonly one: (key: RoundKey) => Promise<Found>;
  readonly many: (keys: readonly RoundKey[], stop?: () => boolean) => Promise<readonly FoundRound[]>;
}

/** The window's own reader knows no folder: it reads the one of this moment. So its answer counts only when the window used the folder of the rows before the read and after it. */
export const whileOwn = (isOwn: () => boolean, { one, many }: FindingsReader): FindingsReader => ({
  one: async (key) => {
    const found = isOwn() ? await one(key) : FAILED;

    return isOwn() ? found : FAILED;
  },
  many: async (keys, stop) => {
    const found = isOwn() ? await many(keys, stop) : [];

    return isOwn() ? found : keys.map((key) => ({ key, found: FAILED }));
  },
});

const KEYS_THROUGH_CREDS = 40;
const KEEP_ROWS_BYTES = 16 * 1024 * 1024;
const CHANGED = 75;

const plain = ({ run: _run, flag: _flag, keysAtOnce: _keys, ...store }: Known): RoundStore => store;

/** What a probe said, as the store's own fields. */
function told(read: StoreRead): Pick<RoundStore, 'state' | 'newest' | 'why'> & { readonly folder?: string; readonly claude?: boolean } {
  switch (read.kind) {
    case 'read': return { state: 'ready', newest: read.store.newest, folder: read.store.dataDir, claude: read.store.claude };
    case 'unread': return { state: 'unread', newest: '', why: read.why };
    case 'none': return { state: 'ready', newest: '' };
    default: return { state: 'old', newest: '' };
  }
}

const unreadWhy = (read: StoreRead): string => told(read).why ?? 'its coai-mcp needs the update';

/** A store that does not answer now keeps what it said before, with the reason beside it. */
const kept = (before: Known | undefined, now: Known): Known => (before === undefined || now.state !== 'unread' ? now : { ...now, ...plain(before), state: 'unread', ...(now.why === undefined ? {} : { why: now.why }) });

/** Claude Code has no entry on that side: its default folder is nobody's. */
const hasNoClient = (read: StoreRead): boolean => read.kind === 'read' && !read.store.claude;

/** The newest first; those with no round, and those that cannot be shown, last. */
export const newestStore = (stores: readonly RoundStore[]): RoundStore | undefined =>
  stores.filter((one) => one.state === 'ready' && one.newest !== '').reduce<RoundStore | undefined>((best, one) => (best === undefined || one.newest > best.newest ? one : best), undefined);

/** Claude Code does not write into the store that is shown, and it has a newer round elsewhere. */
export const isLeftBehind = (shown: RoundStore, stores: readonly RoundStore[]): boolean =>
  shown.claude === false && stores.some((one) => one.claude === true && one.key !== shown.key && one.newest > shown.newest);

/** The folder that Claude Code uses on this side, when it is another one than the window's. */
export const claudeFolderHere = (stores: readonly RoundStore[]): RoundStore | undefined =>
  stores.find((one) => one.key === CLAUDE_HERE && one.state === 'ready');

/** The problem of the last press or look that the page tells of. */
export interface StoreProblem {
  readonly key: string;
  readonly label: string;
  readonly why: string;
}

export class RoundStores {
  /** The stores of each way to them: this side, a road, the kept folders, the servers that were pressed. */
  private readonly groups = new Map<string, readonly Known[]>();
  /** The roads that said which of their sides are up. */
  private readonly listed = new Set<string>();
  private current: Omit<ShownStore, 'version'>;
  private version = 0;
  /** The road of each token the page may still hold. */
  private readonly bound = new Map<string, Known>();
  /** Whole logs are read only while the page is open; Setup needs no more than how new each store is. */
  private pageOpen = false;
  private touched = false;
  /** The newest round that the person knew of: only a later one is offered. */
  private mark = '';
  private turn = 0;
  /** The store that is being read to be shown. */
  private opening: string | undefined;
  private looking: Promise<void> | undefined;
  private lastLook = Number.NEGATIVE_INFINITY;
  private failed: StoreProblem | undefined;

  constructor(private readonly ports: StorePorts, private readonly landed: () => void) {
    const own = this.ownStore({ state: 'reading', newest: '' });
    this.groups.set('here', [own]);
    ['kept', ...ports.roads.map((road) => road.name.key)].forEach((key) => this.groups.set(key, []));
    this.current = { store: plain(own), token: OWN };
  }

  // ---- what there is

  /** Every store in a fixed order, so that none moves under the pointer. A side that cannot be asked is named too. */
  list(): readonly RoundStore[] {
    return this.all().map(plain);
  }

  /** {@link list} as it stands above the rows: the card of the shown store has the folder that the rows were read from, also when a later look found another one there. */
  cards(): readonly RoundStore[] {
    const { store } = this.shown();

    return this.list().map((one) => (one.key === store.key ? { ...store, state: one.state, ...(one.why === undefined ? {} : { why: one.why }) } : one));
  }

  shown(): ShownStore {
    return { ...this.current, token: this.tokenNow(), version: this.version, store: { ...this.ofTheRows(), state: 'ready' } };
  }

  /** What is known now of the shown store, unless that is another folder than the one of the rows. */
  private ofTheRows(): RoundStore {
    const { store, token } = this.current;
    const now = this.list().find((one) => one.key === store.key)!; // the shown one is always listed

    return token === OWN || now.folder === store.folder ? now : store;
  }

  private tokenNow(): string {
    return this.current.token === OWN ? ownToken(this.ports.ownFolder()) : this.current.token;
  }

  /** Whether rows with this token are the window's own AND of the folder that it uses now: only then may a press change something, or the window's own reader answer for them. */
  isOwnNow(token: string): boolean {
    return token === ownToken(this.ports.ownFolder());
  }

  problem(): StoreProblem | undefined {
    return this.failed;
  }

  /** A store that got a newer round after the person touched the page. */
  offer(): RoundStore | undefined {
    const shown = this.shown().store;
    const newest = newestStore(this.list().filter((one) => one.key !== shown.key));
    if (!this.touched || newest === undefined) {
      return undefined;
    }

    return [this.mark, shown.newest].every((known) => newest.newest > known) ? newest : undefined;
  }

  private all(): readonly Known[] {
    const found = [...this.groups.values()].flat();
    // The side of the shown rounds may have stopped: they stay on the page, so its name does too.
    const gone: readonly Known[] = found.some((one) => one.key === this.current.store.key) ? [] : [{ ...this.current.store, state: 'stopped' }];

    return [...found, ...gone, ...this.unasked([...found, ...gone])];
  }

  /** The servers that nobody pressed yet, and the sides that were used before and cannot be asked now. */
  private unasked(found: readonly Known[]): readonly Known[] {
    const servers = this.ports.servers.open().filter(({ key }) => !found.some((one) => one.key === SERVER + key))
      .map(({ key, label }): Known => ({ key: SERVER + key, label, folder: '', newest: '', state: 'ask' }));
    const sides = this.ports.seen().filter((label) => label !== this.ports.here && ![...found, ...servers].some((one) => one.label === label))
      .map((label): Known => ({ key: `seen:${label}`, label, folder: '', newest: '', state: this.stateOfSeen(label) }));

    return [...sides, ...servers];
  }

  /** Only a road to WSL that listed the running distros can say that one is not running. */
  private stateOfSeen(label: string): StoreState {
    return label.startsWith('WSL: ') && this.listed.has('wsl') ? 'stopped' : 'unreached';
  }

  // ---- the looks

  /** The page opens: it starts with this window's own rounds, and the newest store takes their place as soon as it answered. */
  pageOpened(): void {
    this.pageOpen = true;
    this.touched = false;
    this.failed = undefined;
    this.startWithOwn();
    void this.look();
  }

  pageClosed(): void {
    this.pageOpen = false;
    this.startWithOwn();
  }

  /** What is still being read for the page lands nowhere. */
  private startWithOwn(): void {
    this.turn += 1;
    this.opening = undefined;
    this.version += 1;
    this.current = { store: this.list().find((one) => one.key === OWN)!, token: OWN };
  }

  /** Asks every store that may be asked without a press how new it is, and reads the shown one again. While one runs, a second look is that same one. */
  look(): Promise<void> {
    if (this.looking === undefined) {
      this.lastLook = this.now();
      const mine = Promise.all([this.lookHere(), this.lookKept(), ...this.ports.roads.map((road) => this.lookAlong(road))])
        .then(() => this.again()).finally(() => { this.looking = undefined; });
      this.looking = mine;
    }

    return this.looking;
  }

  /** {@link look}, unless the last one started less than `everyMs` ago. */
  lookIfDue(everyMs: number): void {
    if (this.now() - this.lastLook >= everyMs) {
      void this.look();
    }
  }

  private now(): number {
    return (this.ports.now ?? Date.now)();
  }

  private ownStore(told_: Partial<RoundStore> & Pick<RoundStore, 'state' | 'newest'>): Known {
    return { key: OWN, label: this.ports.here, own: true, here: true, flag: '--given-folder', run: (args, call) => this.ports.inFolder(this.ports.ownFolder())(args, call), ...told_, folder: this.ports.ownFolder() };
  }

  /** The folder that Claude Code uses on this side NOW, when it is another one than the window's: asked again, because its entry may have been changed since the last look. */
  async claudeHere(): Promise<RoundStore | undefined> {
    await this.lookHere();

    return claudeFolderHere(this.list());
  }

  /** This side: one store when the window and Claude Code use one folder, else two. */
  private async lookHere(): Promise<void> {
    const folder = this.ports.ownFolder();
    const claude = await readStore(this.ports.claude, '--claude-folder', 1);
    if (claude.kind === 'read' && await this.ports.samePlace(claude.store.dataDir, folder)) {
      await this.landHere([this.ownStore(told(claude))]);

      return;
    }
    const own = await readStore(this.ports.inFolder(folder), '--given-folder', 1);
    await this.landHere(this.apart(claude, own));
  }

  private landHere(stores: readonly Known[]): Promise<void> {
    const last = this.groups.get('here') ?? [];

    return this.land('here', stores.map((now) => kept(last.find((one) => one.key === now.key), now)));
  }

  /** The window's folder is not that of Claude Code, or nobody can say which one that is. */
  private apart(claude: StoreRead, own: StoreRead): readonly Known[] {
    const { claude: _unasked, ...said } = told(own);
    if (['none', 'old'].includes(claude.kind)) {
      return [this.ownStore(said)];
    }
    const elsewhere = this.ownStore({ ...said, ...(claude.kind === 'read' ? { claude: false } : {}) });

    return hasNoClient(claude) ? [elsewhere] : [
      { ...elsewhere, label: 'This window' },
      { key: CLAUDE_HERE, label: this.ports.here, folder: '', here: true, flag: '--claude-folder', run: this.ports.claude, ...told(claude), claude: true },
    ];
  }

  private async lookKept(): Promise<void> {
    const folders = this.ports.kept();
    const stores = await Promise.all(folders.map(async (folder): Promise<Known> => {
      const run = this.ports.inFolder(folder);

      return { key: `kept:${folder}`, label: 'The old folder', here: true, kept: true, run, flag: '--given-folder', ...told(await readStore(run, '--given-folder', 1)), claude: false, folder };
    }));
    await this.land('kept', stores);
  }

  private async lookAlong(road: GateRoad): Promise<void> {
    const sides = await road.sides();
    if ('why' in sides) {
      return; // nobody can say which are up: what they said last stays
    }
    this.listed.add(road.name.key);
    const last = this.groups.get(road.name.key) ?? [];
    await this.land(road.name.key, last.filter((one) => sides.some((side) => side.key === one.key)));
    await Promise.all(sides.map((side) => this.lookAt(road.name.key, side)));
  }

  /** One side of a road, landed as soon as it answered: a side that hangs does not delay the others. */
  private async lookAt(group: string, side: GateSide): Promise<void> {
    const read = await readStore(side.run, '--claude-folder', 1);
    if (read.kind === 'none') {
      return; // a distro without coai holds no rounds
    }
    const known = this.groups.get(group) ?? [];
    const before = known.find((one) => one.key === side.key);
    const store: Known = { key: side.key, label: side.label, run: side.run, flag: '--claude-folder', folder: '', ...told(read) };
    await this.land(group, before === undefined ? [...known, store] : known.map((one) => (one.key === side.key ? kept(before, store) : one)));
  }

  private async land(group: string, stores: readonly Known[]): Promise<void> {
    const before = JSON.stringify(this.list());
    this.groups.set(group, stores);
    if (JSON.stringify(this.list()) !== before) {
      this.landed();
    }
    const newer = this.changesByItself() ? this.newerThanShown() : undefined;
    if (newer !== undefined) {
      await this.open(newer.key, () => !this.touched);
    }
  }

  private changesByItself(): boolean {
    return this.pageOpen && !this.touched;
  }

  /** The newest store of all, unless it is the one that is shown or is being read already: an older one never takes its turn. */
  private newerThanShown(): RoundStore | undefined {
    const shown = this.shown().store;
    const newest = newestStore(this.list().filter((one) => one.newest > shown.newest));

    return [shown.key, this.opening].includes(newest?.key) ? undefined : newest;
  }

  // ---- the store that is shown

  /** The person opened a row, typed a filter or turned a page: from now on nothing changes by itself. */
  touch(): void {
    if (!this.touched) {
      this.touched = true;
      this.mark = this.shown().store.newest;
    }
  }

  /** The press on a store. The store that is shown stays until the whole log of the other one is here. */
  async choose(key: string): Promise<void> {
    this.touched = true;
    this.mark = newestStore(this.list())?.newest ?? '';
    await (key.startsWith(SERVER) ? this.openServer(key) : this.open(key, () => true));
  }

  /** Reads the shown store again, unless it is the window's own or one that only a press may ask. */
  private async again(): Promise<void> {
    const { key } = this.current.store;
    if (this.goesOnShowing() && key !== OWN && !key.startsWith(SERVER)) {
      await this.open(key, () => this.current.store.key === key);
    }
  }

  /** With another store on its way the shown one is not read again: that would take its turn. */
  private goesOnShowing(): boolean {
    return this.pageOpen && this.opening === undefined;
  }

  /** The period of *What it keeps missing* changed: the shown store, or the one on its way, counts it again. */
  async recount(): Promise<void> {
    const key = this.opening ?? this.current.store.key;
    if (key !== OWN) {
      await this.open(key, () => true);
    }
  }

  private async open(key: string, wanted: () => boolean): Promise<void> {
    const store = this.all().find((one) => one.key === key && one.run !== undefined);
    if (store === undefined) {
      return;
    }
    const turn = ++this.turn;
    if (key === OWN) {
      this.opening = undefined;
      this.show({ store: plain(store), token: OWN }, store);

      return;
    }
    this.opening = key;
    const read = await readStore(store.run!, store.flag!, MAX_LIMIT, this.ports.since());
    if (turn === this.turn) {
      this.opening = undefined;
      this.opened(store, read, wanted());
    }
  }

  private opened(store: Known, read: StoreRead, isWanted: boolean): void {
    if (!isWanted) {
      return;
    }
    if (read.kind === 'read') {
      this.show({ store: plain({ ...store, ...told(read) }), token: `${store.key}#${read.store.id}`, read }, store);
    } else {
      this.failed = { key: store.key, label: nameOf(store), why: unreadWhy(read) };
      this.landed();
    }
  }

  private show(shown: Omit<ShownStore, 'version'>, road: Known): void {
    this.version += 1;
    this.current = shown;
    if (shown.token !== OWN) {
      this.bound.set(shown.token, road); // the window reads its own database itself
    }
    this.failed = undefined;
    this.groups.forEach((stores, group) => { this.groups.set(group, stores.map((one) => (one.key === shown.store.key ? { ...one, ...shown.store } : one))); });
    this.landed();
  }

  // ---- the map of the gates

  /**
   * One question to the database that the map of the gates counts (issue #1274): the one whose rounds are shown while the page is open, else the one
   * that the page would open with. Never a server: that one is asked at a press only, so the window's own database answers in its place.
   */
  async askForTheMap(args: readonly string[], call: SideCall): Promise<{ readonly store: RoundStore; readonly run: SideRun }> {
    if (!this.pageOpen) {
      await this.look();
    }
    const first = await this.countedBy(args, call);
    if (first.run.code !== CHANGED) {
      return first;
    }
    await this.look(); // another folder by now: the page gets its rounds, and the map its numbers

    return this.countedBy(args, call);
  }

  /** The rows that are shown are of one folder, and only that one is counted: its id goes along. */
  private async countedBy(args: readonly string[], call: SideCall): Promise<{ readonly store: RoundStore; readonly run: SideRun }> {
    const store = this.ofTheMap();
    const { token } = this.current;
    const bind = this.pageOpen && token.startsWith(`${store.key}#`) ? ['--store', token.slice(store.key.length + 1)] : [];

    return { store: plain(store), run: await store.run!([...args, store.flag!, ...bind], call).catch((error: unknown): SideRun => ({ code: -1, output: '', why: String(error) })) };
  }

  private ofTheMap(): Known {
    const asked = this.all().filter((one) => one.run !== undefined && !one.key.startsWith(SERVER));
    const key = this.pageOpen ? this.current.store.key : newestStore(asked)?.key;

    return asked.find((one) => one.key === key) ?? asked.find((one) => one.key === OWN)!; // the window's own is always there
  }

  /** The road to a server is looked for at the press, and only then. The press has its turn from the start: a later press, or the end of the page, wins over it. */
  private async openServer(key: string): Promise<void> {
    const turn = ++this.turn;
    this.opening = key;
    const server = this.serverOf(key);
    const sides = await this.ports.servers.road.sides();
    if (turn === this.turn) {
      const known = (this.groups.get('servers') ?? []).filter((one) => one.key !== key);
      this.groups.set('servers', [...known, { key, label: server.label, folder: '', newest: '', state: 'ask', run: wayTo(server, this.whyNoWay(server), sides), flag: '--claude-folder', keysAtOnce: KEYS_THROUGH_CREDS }]);
      await this.open(key, () => true);
    }
  }

  /** The server of a card: of the terminals that are open, or one that was found before and whose terminal is closed by now. */
  private serverOf(key: string): OpenServer {
    const place = key.slice(SERVER.length);
    const label = (): string => this.all().find((one) => one.key === key)?.label ?? place;

    return this.ports.servers.open().find((one) => one.key === place) ?? { key: place, label: label() };
  }

  private whyNoWay(server: OpenServer): string {
    return this.ports.servers.open().some((one) => one.key === server.key)
      ? 'its terminal does not say for certain which server it is; that server may have a card of its own'
      : 'no open terminal leads there now';
  }

  // ---- the reads of a round

  /** What one round found, read from the store that its row was drawn from: never from the one that is shown by now. Not for {@link OWN}: the window reads its own database as it always did. */
  async findings(token: string, key: RoundKey): Promise<Found> {
    const road = this.roadOf(token);

    return road === undefined ? FAILED : readFindings('coai-mcp', key, road.run());
  }

  /** The findings of a selection. When the folder changed meanwhile none of them counts: half an export of another folder is no export. */
  async findingsMany(token: string, keys: readonly RoundKey[], stop?: () => boolean): Promise<readonly FoundRound[]> {
    const road = this.roadOf(token);
    const answers = road === undefined ? [] : await inParts(road, keys, stop);

    return answers.length < keys.length ? keys.map((key) => ({ key, found: FAILED })) : answers;
  }

  /** The consultations of a store that is not the window's own, counted over another period or for one work (issue #1266), or why not. The answer of another folder is none: that side uses another one by now. */
  async consultations(token: string, since: string, words: readonly string[]): Promise<DbLog | string> {
    const store = this.bound.get(token);
    if (store?.run === undefined) {
      return 'its database is not shown any more';
    }
    const read = await readStore(store.run, store.flag!, 1, since, ...words);

    return read.kind === 'read' ? this.sameFolder(token, read.store.id, read.log) : unreadWhy(read);
  }

  private sameFolder(token: string, id: string, log: DbLog): DbLog | string {
    if (token.endsWith(`#${id}`)) {
      return log;
    }
    void this.look(); // the page gets the rounds of the folder of now

    return 'that side uses another folder now';
  }

  /** The calls of one read, bound to the folder that the page listed. */
  private roadOf(token: string): BoundRoad | undefined {
    const store = this.bound.get(token);
    if (store?.run === undefined) {
      return undefined;
    }
    const { run: start, flag, keysAtOnce } = store;
    const bind = [flag!, '--store', token.slice(token.lastIndexOf('#') + 1)];
    let changed = false;

    return {
      keysAtOnce: keysAtOnce ?? MAX_LIMIT,
      changed: () => changed,
      run: (input, stop) => async (args, ms) => {
        const answer = await start([...args, ...bind], callOf(ms, input, stop));
        changed ||= answer.code === CHANGED;
        if (answer.code === CHANGED) {
          void this.look(); // another folder by now: the page gets its rounds
        }

        return { code: answer.code, output: answer.output };
      },
    };
  }
}

const callOf = (ms: number, input?: () => string, stop?: () => boolean): SideCall =>
  ({ ms, maxBytes: KEEP_ROWS_BYTES, ...(input === undefined ? {} : { input: input() }), ...(stop === undefined ? {} : { stop }) });

interface BoundRoad {
  readonly run: (input?: () => string, stop?: () => boolean) => Run;
  readonly changed: () => boolean;
  readonly keysAtOnce: number;
}

const FAILED: Found = { state: 'failed', findings: [] };

/** The keys travel on stdin: a path of this side means nothing on another one. */
function manyOf(road: BoundRoad, keys: readonly RoundKey[], stop?: () => boolean): Promise<readonly FoundRound[]> {
  let asked = '';

  return readManyFindings('coai-mcp', keys, (json, use) => { asked = json; return use('-'); }, road.run(() => asked, stop), readFindings, stop);
}

/** Every part, or nothing when the folder changed on the way. */
async function inParts(road: BoundRoad, keys: readonly RoundKey[], stop?: () => boolean): Promise<readonly FoundRound[]> {
  const answers: FoundRound[] = [];
  const goesOn = (): boolean => !road.changed() && stop?.() !== true;
  for (let at = 0; at < keys.length && goesOn(); at += road.keysAtOnce) {
    answers.push(...await manyOf(road, keys.slice(at, at + road.keysAtOnce), stop));
  }

  return road.changed() ? [] : answers;
}

/** The way to that server, or one that says why there is none. */
function wayTo(server: OpenServer, whyNone: string, sides: Awaited<ReturnType<GateRoad['sides']>>): StoreRun {
  const none = (why: string): StoreRun => () => Promise.resolve({ code: -1, output: '', why });
  if ('why' in sides) {
    return none(sides.why);
  }

  return sides.find((one) => isPlace(server, one))?.run ?? none(whyNone);
}

const SERVER = 'server:';

/** A store as a sentence names it. */
export const nameOf = (store: Pick<RoundStore, 'label'>): string => (store.label === 'This window' ? 'this window' : store.label === 'The old folder' ? 'the old folder' : store.label);
