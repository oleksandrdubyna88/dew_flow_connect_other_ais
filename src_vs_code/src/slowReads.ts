import { isDeepStrictEqual } from 'node:util';

/**
 * The reads a page must never wait for (issue #1291): a CLI, the network, a file on a slow disk.
 *
 * <p>A render used to await about twenty of them one after another, so the slowest decided when the page appeared. Here each one has a name, runs on its
 * own and lands on its own. A render only LOOKS: it gets what landed, or is told that the answer is still on its way.</p>
 *
 * <p>Looking at a value that landed never reads it again. That is the rule which keeps a saved setting quick, for every caller of `render()` at once. A value
 * is read again only when a page asks afresh and the value is older than its `ttlMs`, or when somebody asks by name ({@link SlowReads.refresh}).</p>
 *
 * <p>No `vscode` here, and the clock and the timers are handed in, so a test drives all of it.</p>
 */
export interface SlowRead<T> {
  readonly name: string;
  /** Everything the answer depends on. A new key is a new question: an answer for the old one is dropped. */
  readonly key: string;
  /** What the answer depends on without becoming untrue at once: when it changes, the answer is asked again behind the known one. */
  readonly also?: string;
  /** How long a page is told "still reading" at most. */
  readonly limitMs: number;
  /** How old an answer may be when a page is opened or shown again. 0 for an answer that is only a failure, so the next look at the page asks again. */
  readonly ttlMs: number | ((value: T) => number);
  readonly read: () => Promise<T>;
}

/**
 * What is known now. `reading` is true only until the first answer for this key: reading again behind a known value is nobody's concern.
 * `undefined` with `reading` false means that the read failed or ran out of time, and the page has to say so.
 */
export interface Known<T> {
  readonly value: T | undefined;
  readonly reading: boolean;
}

export interface SlowReadsPorts {
  /** Something a page draws has changed. Called once for everything that lands within {@link JOIN_MS}. */
  readonly repaint: () => void;
  /** The first answer of a name landed: the cold-start measurement names the moment. */
  readonly landed?: (name: string) => void;
  readonly now?: () => number;
  readonly later?: (run: () => void, ms: number) => unknown;
  readonly stop?: (timer: unknown) => void;
}

/** Answers that land this close together are one repaint. Counted from the first of them, so a steady trickle cannot put the repaint off. */
export const JOIN_MS = 250;

/** One run of a read. It ends for those who wait when it answered, failed or ran out of time; `settled` is only the first two. */
interface Flight {
  readonly done: Promise<void>;
  settled: boolean;
}

interface Entry {
  spec: SlowRead<unknown>;
  value: unknown;
  landed: boolean;
  atMs: number;
  /** The number of the newest question. An answer with an older one is dropped. */
  number: number;
  /** Ask again the next time a page asks afresh, whatever the age. */
  stale: boolean;
  flight: Flight | undefined;
}

export class SlowReads {
  private readonly entries = new Map<string, Entry>();
  private readonly seen = new Set<string>();
  private joined: unknown;
  private readonly now: () => number;
  private readonly later: (run: () => void, ms: number) => unknown;
  private readonly stop: (timer: unknown) => void;

  constructor(private readonly ports: SlowReadsPorts) {
    this.now = ports.now ?? Date.now;
    this.later = ports.later ?? ((run, ms) => { const timer = setTimeout(run, ms); timer.unref(); return timer; });
    this.stop = ports.stop ?? ((timer) => { clearTimeout(timer as NodeJS.Timeout); });
  }

  /** What is known about `spec`, at once. Starts the read when nobody knows the answer yet, or when `afresh` and the answer is old. */
  look<T>(spec: SlowRead<T>, afresh = false): Known<T> {
    const changed = this.entries.get(spec.name)?.spec.also !== spec.also;
    const entry = this.entryFor(spec);
    if (this.isDue(entry, afresh, changed)) {
      void this.start(entry);
    }

    return { value: entry.value as T | undefined, reading: !entry.landed };
  }

  /** Reads these again whatever their age; ends when each has answered or run out of time. A name nobody has looked at is nobody's question. */
  async refresh(...names: readonly string[]): Promise<void> {
    await Promise.all(this.named(names).map((entry) => this.start(entry)));
  }

  /** Ends when what runs of these now has answered or run out of time; starts nothing. */
  async settled(...names: readonly string[]): Promise<void> {
    await Promise.all(this.named(names).map((entry) => entry.flight?.done));
  }

  /** The answer itself, for the few who cannot go on without it. Bounded by the read's own limit. */
  async value<T>(spec: SlowRead<T>, afresh = false): Promise<T | undefined> {
    this.look(spec, afresh);
    const entry = this.entryFor(spec);
    await entry.flight?.done;

    return entry.value as T | undefined;
  }

  /** The answer will soon be old (a CLI is being updated in a terminal): it stays, and the next page that asks afresh gets it read again. */
  stale(...names: readonly string[]): void {
    for (const entry of this.named(names)) {
      entry.stale = true;
    }
  }

  /**
   * This window has just written what is read here: the known answer is changed the same way. A read that is under way may have seen the old
   * text, so its answer is dropped and it begins again.
   */
  amend<T>(name: string, change: (known: T) => T): void {
    for (const entry of this.named([name])) {
      entry.value = entry.value === undefined ? undefined : change(entry.value as T);
      if (isRunning(entry)) {
        void this.start(entry);
      }
    }
  }

  dispose(): void {
    this.stop(this.joined);
    this.joined = undefined;
    for (const entry of this.entries.values()) {
      entry.number += 1;
    }
  }

  /** The entries of these names; a name that ends in a colon stands for all that begin with it (`engine:`). */
  private named(names: readonly string[]): readonly Entry[] {
    return [...this.entries].filter(([name]) => names.some((one) => (one.endsWith(':') ? name.startsWith(one) : name === one))).map(([, entry]) => entry);
  }

  private entryFor<T>(spec: SlowRead<T>): Entry {
    const known = this.entries.get(spec.name);
    if (known !== undefined && known.spec.key === spec.key) {
      known.spec = spec as SlowRead<unknown>;

      return known;
    }
    const entry: Entry = { spec: spec as SlowRead<unknown>, value: undefined, landed: false, atMs: 0, number: 0, stale: false, flight: undefined };
    this.entries.set(spec.name, entry);

    return entry;
  }

  /** A read that has not ended is not started a second time while its key and its `also` stay the same, however long it hangs: on a dead disk each one holds one of Node's four file threads. */
  private isDue(entry: Entry, afresh: boolean, changed: boolean): boolean {
    return isRunning(entry) ? changed : changed || this.isWanted(entry, afresh);
  }

  private isWanted(entry: Entry, afresh: boolean): boolean {
    return !entry.landed || (afresh && this.isOld(entry));
  }

  private isOld({ spec, value, stale, atMs }: Entry): boolean {
    if (stale || value === undefined) {
      return true;
    }

    return this.now() - atMs >= (typeof spec.ttlMs === 'number' ? spec.ttlMs : spec.ttlMs(value));
  }

  private start(entry: Entry): Promise<void> {
    entry.number += 1;
    const number = entry.number;
    let ended: () => void = () => undefined;
    const flight: Flight = { settled: false, done: new Promise((resolve) => { ended = resolve; }) };
    entry.flight = flight;
    entry.stale = false;
    const limit = this.later(() => { this.giveUp(entry, number); ended(); }, entry.spec.limitMs);
    void begun(entry.spec)
      .then((value) => { this.land(entry, number, value); }, () => { this.giveUp(entry, number); })
      .finally(() => { flight.settled = true; this.stop(limit); ended(); });

    return flight.done;
  }

  /** It failed, or took too long: what is known stands, and where nothing is known the page is told so. An answer that still comes is taken. */
  private giveUp(entry: Entry, number: number): void {
    if (!entry.landed) {
      this.land(entry, number, undefined);
    }
  }

  private land(entry: Entry, number: number, value: unknown): void {
    const newest = entry.number === number && this.entries.get(entry.spec.name) === entry;
    if (newest) {
      const news = !entry.landed || !isDeepStrictEqual(value, entry.value);
      Object.assign(entry, { value, landed: true, atMs: this.now() });
      this.noteFirst(entry.spec.name);
      this.repaintIf(news);
    }
  }

  /** One repaint for everything that lands from now until {@link JOIN_MS} has passed. */
  repaintSoon(): void {
    this.joined ??= this.later(() => { this.joined = undefined; this.ports.repaint(); }, JOIN_MS);
  }

  private repaintIf(news: boolean): void {
    if (news) {
      this.repaintSoon();
    }
  }

  private noteFirst(name: string): void {
    if (!this.seen.has(name)) {
      this.seen.add(name);
      this.ports.landed?.(name);
    }
  }
}

const isRunning = (entry: Entry): boolean => entry.flight?.settled === false;

/** A read that throws before its first await is a read that failed, like any other. */
async function begun(spec: SlowRead<unknown>): Promise<unknown> {
  return spec.read();
}
