import type { SessionFile } from './rounds';
import { withinTheClock } from './withinTheClock';

/**
 * The session files of the window's folder, kept in memory (issue #1291).
 *
 * <p>The Review rounds page used to read and parse every one of them, one after another, before it was on the screen and again at each refresh. Here
 * {@link SessionFiles.state} answers at once with what was read so far, and {@link SessionFiles.look} reads what changed, a few files side by side; a file with a running round and one written just before it was read are read once more.</p>
 *
 * <p>No `vscode` here: the disk and the clock are handed in, so a test drives all of it.</p>
 */
export interface SessionFilesPorts {
  readonly folder: () => string;
  /** The names in the folder; none when it is not there yet. It throws when nobody can say. */
  readonly list: (folder: string) => Promise<readonly string[]>;
  /** Nothing when the file is gone by now. */
  readonly stat: (folder: string, name: string) => Promise<FileStamp | undefined>;
  /** Nothing when the file is no session; it throws on a text that is not whole. */
  readonly read: (folder: string, name: string) => Promise<SessionFile | undefined>;
  /** More is known than before: said while files land, and when a look ends. */
  readonly changed: () => void;
}

export interface FileStamp {
  readonly size: number;
  readonly mtime: number;
}

/** `reading` until the first whole look ended; `unread` when something of the folder could not be read then; empty when everything is known. */
export type Filling = 'reading' | 'unread' | '';

export interface SessionsNow {
  readonly sessions: readonly SessionFile[];
  readonly filling: Filling;
}

/** Node has four file threads, and the rest of the window needs one of them. */
const SIDE_BY_SIDE = 3;
/** A call that takes longer hangs: it keeps the thread of its worker, which ends, and the other workers go on. */
const HANGS_MS = 10_000;
/** Each call that hangs keeps one of the four threads. With so many in one folder nothing more is asked of it. */
const HANGING_AT_MOST = 2;
/** A file written so shortly before it was read may be written again in the same tick of its disk's clock: some shares count in two seconds. */
const TICK_MS = 2_000;
/** How often the owner is told while files land. */
const TELL_MS = 2_000;

interface Kept {
  readonly session: SessionFile;
  /** Nothing when the file may not be what was read: it is read again. */
  readonly stamp: FileStamp | undefined;
}

/** What is known of one folder. Another folder begins anew, and what the old one still answers lands here and is seen by nobody. */
interface Folder {
  readonly path: string;
  readonly kept: Map<string, Kept>;
  /** What the last listing had. */
  there: ReadonlySet<string>;
  /** The names of it that were not read yet, or whose last read failed. */
  readonly unread: Set<string>;
  /** As the last look left it. */
  filling: Filling;
  endedAt: number;
}

interface Look {
  readonly of: Folder;
  done: Promise<void>;
  again: boolean;
}

const begin = (path: string): Folder => ({ path, kept: new Map(), there: new Set(), unread: new Set(), filling: 'reading', endedAt: Number.NEGATIVE_INFINITY });

export class SessionFiles {
  private of = begin('');
  private looking: Look | undefined;
  /** The calls that hang, over all looks and folders: they hold threads of the one process. */
  private readonly hanging = new Set<string>();
  private toldAt = Number.NEGATIVE_INFINITY;
  /** Something changed that the owner was not told of. */
  private news = false;

  constructor(private readonly ports: SessionFilesPorts) {}

  state(): SessionsNow {
    const of = this.here();

    return { sessions: [...of.kept.values()].map((one) => one.session), filling: of.filling };
  }

  /** Reads what changed. One look at a time; who asks while one runs may mean a file that it has passed already, so it goes round once more. */
  look(): Promise<void> {
    const of = this.here();
    if (this.looking?.of === of) {
      this.looking.again = true;

      return this.looking.done;
    }
    const before = this.looking?.done;
    const mine: Look = { of, again: false, done: Promise.resolve() };
    this.looking = mine;
    mine.done = this.rounds(mine, before);

    return mine.done;
  }

  /** {@link look}, unless the last one ended less than `everyMs` ago. */
  lookIfDue(everyMs: number): void {
    const of = this.here();
    if (this.looking?.of !== of && Date.now() - of.endedAt >= everyMs) {
      void this.look();
    }
  }

  /** {@link look}, when nobody has looked at this folder yet: the window may have got another one. */
  lookOnce(): void {
    this.lookIfDue(Number.POSITIVE_INFINITY);
  }

  /** The look at the folder before this one ends first: what it still asks holds threads too. */
  private async rounds(mine: Look, before: Promise<void> | undefined): Promise<void> {
    await before;
    do {
      mine.again = false;
      await this.lookAt(mine.of);
      this.tell();
    } while (mine.again && this.of === mine.of);
    mine.of.endedAt = Date.now();
    if (this.looking === mine) {
      this.looking = undefined;
    }
  }

  private here(): Folder {
    const path = this.ports.folder();
    if (this.of.path !== path) {
      this.of = begin(path);
    }

    return this.of;
  }

  private async lookAt(of: Folder): Promise<void> {
    const isWhole = this.goesOn(of) && await this.readListed(of);
    this.fills(of, isWhole ? '' : 'unread');
  }

  /** Whether everything of the folder is known now. */
  private async readListed(of: Folder): Promise<boolean> {
    const { value: names } = await this.bounded(`${of.path}/`, () => this.ports.list(of.path));
    if (names === undefined) {
      return false;
    }
    this.follow(of, names);
    await this.readAll(of, [...names]);

    return of.unread.size === 0;
  }

  private fills(of: Folder, filling: Filling): void {
    this.news ||= of.filling !== filling;
    of.filling = filling;
  }

  private forget(of: Folder, name: string): void {
    this.news = of.kept.delete(name) || this.news;
  }

  /** What left the folder is forgotten, and what came is not read yet. */
  private follow(of: Folder, names: readonly string[]): void {
    of.there = new Set(names);
    [...of.kept.keys()].filter((name) => !of.there.has(name)).forEach((name) => { this.forget(of, name); });
    of.unread.clear();
    names.filter((name) => !of.kept.has(name)).forEach((name) => of.unread.add(name));
  }

  /** The first file alone: of a disk that is gone it holds one thread, not three. What hangs already counts among the three. */
  private async readAll(of: Folder, names: string[]): Promise<void> {
    await this.work(of, names.splice(0, this.workers() > 0 ? 1 : 0));
    await Promise.all(Array.from({ length: this.workers() }, () => this.work(of, names)));
  }

  /** One while anything hangs, and none when that would take the last thread. */
  private workers(): number {
    return this.hanging.size === 0 ? SIDE_BY_SIDE : Number(this.hanging.size < SIDE_BY_SIDE);
  }

  /** One file after another, until there is none left or one of them hangs: that call keeps the thread this was using. */
  private async work(of: Folder, names: string[]): Promise<void> {
    let hangs = false;
    while (names.length > 0 && !hangs && this.goesOn(of)) {
      const name = names.shift()!;
      of.unread.add(name);
      hangs = (await this.bounded(`${of.path}/${name}`, () => this.one(of, name))).hangs;
      this.tellSometimes();
    }
  }

  private goesOn(of: Folder): boolean {
    return this.of === of && this.workers() > 0 && [...this.hanging].filter((what) => what.startsWith(`${of.path}/`)).length < HANGING_AT_MOST;
  }

  /** The answer of one call, or nothing when it failed or hangs. One that hangs stays noted until it ends and is not asked a second time; what it still brings is taken. */
  private async bounded<T>(what: string, call: () => Promise<T>): Promise<{ readonly value?: T | undefined; readonly hangs: boolean }> {
    if (this.hanging.has(what)) {
      return { hangs: false };
    }
    let ended = false;
    const answer = call().catch(() => undefined).finally(() => { ended = true; this.freed(what); });
    await withinTheClock(answer, HANGS_MS);
    if (ended) {
      return { value: await answer, hangs: false };
    }
    this.hanging.add(what);

    return { hangs: true };
  }

  /** What hung has ended. The look that it stopped goes on. */
  private freed(what: string): void {
    if (this.hanging.delete(what) && this.of.filling === 'unread') {
      void this.look();
    }
  }

  private async one(of: Folder, name: string): Promise<void> {
    const stamp = await this.ports.stat(of.path, name);
    if (stamp === undefined) {
      this.forget(of, name);
    } else {
      await this.readIfOther(of, name, stamp);
    }
    of.unread.delete(name);
  }

  private async readIfOther(of: Folder, name: string, stamp: FileStamp): Promise<void> {
    if (!isSame(of.kept.get(name)?.stamp, stamp)) {
      const begun = Date.now();
      const session = await this.ports.read(of.path, name);
      this.news = true;
      keep(of, name, session, begun - stamp.mtime > TICK_MS ? stamp : undefined);
    }
  }

  private tellSometimes(): void {
    if (Date.now() - this.toldAt >= TELL_MS) {
      this.tell();
    }
  }

  /** A look that found nothing new is nobody's news: every row would be made again for it. */
  private tell(): void {
    if (this.news) {
      this.news = false;
      this.toldAt = Date.now();
      this.ports.changed();
    }
  }
}

/** What was read, unless the file left the folder meanwhile: a late answer does not bring it back. A whole text that is no session any more takes the old one away. */
function keep(of: Folder, name: string, session: SessionFile | undefined, stamp: FileStamp | undefined): void {
  if (session === undefined) {
    of.kept.delete(name);
  } else if (of.there.has(name)) {
    of.kept.set(name, { session, stamp: session.rounds.some((round) => round.status === 'running') ? undefined : stamp });
  }
}

const isSame = (kept: FileStamp | undefined, now: FileStamp): boolean => kept !== undefined && kept.size === now.size && kept.mtime === now.mtime;
