import { readFileSync, readdirSync } from 'node:fs';
import { readFile, readdir } from 'node:fs/promises';

/**
 * Who is whose child, read from `/proc` — the half of a tree kill that a process GROUP cannot reach.
 *
 * <p>A group signal ends every member that stayed in the group. A member that called `setsid` (a daemonising helper, `setsid sleep`,
 * a CLI that detaches its worker) left it, and only its PARENT chain still names it: `Process.Kill(entireProcessTree: true)` of .NET
 * walks that chain for the same reason. So the walk happens BEFORE the first signal — a parent that dies hands its children to
 * `init`, and the chain is gone with it.</p>
 *
 * <p><b>Linux only.</b> The snapshot reads `/proc/<pid>/stat` of every process (field 4 is the parent, 5 the group, 22 the start time),
 * not `/proc/<pid>/task/<tid>/children`, which exists only when the kernel was built with `CONFIG_PROC_CHILDREN`. Elsewhere
 * (macOS has no `/proc`) the snapshot is EMPTY and the caller falls back to the group alone; that limit is stated in
 * `research/module_extension.md`. A process that vanishes between the listing and the read (`ENOENT`, `ESRCH`) is skipped, which is the
 * normal state of a busy machine and not an error. **Every other failure to read is an error and is thrown** (`EACCES` under `hidepid`,
 * an unparsable line): a table that silently lacks a process would let a termination report a tree it never saw as clean. The caller
 * (`processTermination.ts`) turns the throw into a sentence in the answer.</p>
 *
 * <p>No `spawn` lives here: reading a directory is not launching a child.</p>
 */

/** What `/proc/<pid>/stat` says about one process. */
export interface ProcEntry {
  readonly pid: number;
  readonly ppid: number;
  readonly pgid: number;
  /** One letter: `R`, `S`, `D`, `T`, … and `Z` for a zombie, which has finished and only waits for its parent's `wait`. */
  readonly state: string;
  /** The kernel's start tick: a pid that comes back with another start is another process. */
  readonly start: number;
}

/** Where the entries are read from — `/proc` by default, a fake in a test. */
export interface ProcSource {
  readonly names: () => readonly string[];
  readonly stat: (name: string) => string;
}

const REAL_SOURCE: ProcSource = {
  names: () => readdirSync('/proc'),
  stat: (name) => readFileSync(`/proc/${name}/stat`, 'utf8'),
};

/** The two errnos that mean "that process is gone": the only read failures that are not failures. */
const VANISHED: ReadonlySet<string> = new Set(['ENOENT', 'ESRCH']);

const vanished = (reason: unknown): boolean => VANISHED.has(String((reason as NodeJS.ErrnoException).code));

/** A read that failed for a reason other than "the process is gone". */
export class ProcReadError extends Error {
  constructor(what: string, reason: unknown) {
    super(`${what}: ${reason instanceof Error ? reason.message : String(reason)}`);
    this.name = 'ProcReadError';
  }
}

/**
 * One `stat` line as an entry, or `undefined` for text that is not one.
 *
 * <p>The fields are counted from the LAST `)`: field 2 is the process's own name in parentheses and may hold spaces and brackets.</p>
 */
export function parseStat(pid: number, text: string): ProcEntry | undefined {
  const fields = text.slice(text.lastIndexOf(')') + 2).split(' ');
  const [state, ppid, pgid] = [fields[0], Number(fields[1]), Number(fields[2])];
  const start = Number(fields[19]);

  return state === undefined || [ppid, pgid, start].some(Number.isNaN) ? undefined : { pid, ppid, pgid, state, start };
}

/** Whether this platform has a `/proc` to read a tree from. */
export const canWalkTree = (): boolean => process.platform === 'linux';

/** Every process now, by pid; EMPTY where there is no `/proc`. Throws a {@link ProcReadError} for a read that failed for any reason but "gone". */
export function snapshot(source: ProcSource = REAL_SOURCE): ReadonlyMap<number, ProcEntry> {
  return new Map(listed(source).flatMap((name) => entryOf(source, name)).map((entry) => [entry.pid, entry]));
}

/** The pids in a directory listing; none when there is no directory (`ENOENT`: macOS, Windows). */
function listed(source: ProcSource): readonly string[] {
  try {
    return source.names().filter((name) => /^\d+$/u.test(name));
  } catch (reason) {
    if (vanished(reason)) {
      return [];
    }
    throw new ProcReadError('the process list could not be read', reason);
  }
}

/** The text of one `stat` file: empty when the process is gone (`ENOENT`, `ESRCH`); any other failure to read throws. */
function statText(source: ProcSource, name: string): string {
  try {
    return source.stat(name);
  } catch (reason) {
    if (vanished(reason)) {
      return '';
    }
    throw new ProcReadError(`/proc/${name}/stat could not be read`, reason);
  }
}

/** One process as a list of at most one entry: a process that exited while the listing was read (or answered nothing) is none; any other failure throws. */
function entryOf(source: ProcSource, name: string): readonly ProcEntry[] {
  return entryFromText(name, statText(source, name));
}

/** The entry a `stat` text names: none for an empty text (the process is gone); text that is no stat line throws. */
function entryFromText(name: string, text: string): readonly ProcEntry[] {
  if (text.length === 0) {
    return [];
  }
  const entry = parseStat(Number(name), text);
  if (entry === undefined) {
    throw new ProcReadError(`/proc/${name}/stat could not be parsed`, text.slice(0, 40));
  }

  return [entry];
}

/** Where the entries are read from WITHOUT blocking the event loop — `/proc` by default, a fake in a test. */
export interface AsyncProcSource {
  readonly names: () => Promise<readonly string[]>;
  readonly stat: (name: string) => Promise<string>;
}

const REAL_ASYNC_SOURCE: AsyncProcSource = {
  names: () => readdir('/proc'),
  stat: (name) => readFile(`/proc/${name}/stat`, 'utf8'),
};

/** How many `stat` files are read at once: a table of thousands is not thousands of open files. */
export const SNAPSHOT_CONCURRENCY = 32;

/**
 * {@link snapshot} for the termination, which AWAITS: the same table with the same rules (a process that is gone is skipped, any other failed read throws a
 * {@link ProcReadError}), read with `fs/promises` in batches of {@link SNAPSHOT_CONCURRENCY}, so that a table of thousands of entries never holds the extension
 * host's event loop — the sync {@link snapshot} reads them all in one turn, and stays only for the exit path, where nothing can be awaited.
 */
export async function snapshotAsync(source: AsyncProcSource = REAL_ASYNC_SOURCE, concurrency: number = SNAPSHOT_CONCURRENCY): Promise<ReadonlyMap<number, ProcEntry>> {
  const names = await listedAsync(source);
  const entries: ProcEntry[] = [];
  for (let from = 0; from < names.length; from += concurrency) {
    const batch = await Promise.all(names.slice(from, from + concurrency).map((name) => entryOfAsync(source, name)));
    entries.push(...batch.flat());
  }

  return new Map(entries.map((one) => [one.pid, one]));
}

async function listedAsync(source: AsyncProcSource): Promise<readonly string[]> {
  try {
    return (await source.names()).filter((name) => /^\d+$/u.test(name));
  } catch (reason) {
    if (vanished(reason)) {
      return [];
    }
    throw new ProcReadError('the process list could not be read', reason);
  }
}

async function entryOfAsync(source: AsyncProcSource, name: string): Promise<readonly ProcEntry[]> {
  let text: string;
  try {
    text = await source.stat(name);
  } catch (reason) {
    if (vanished(reason)) {
      return [];
    }
    throw new ProcReadError(`/proc/${name}/stat could not be read`, reason);
  }

  return entryFromText(name, text);
}

/** One process as it is now, or `undefined` when it is gone; any other failure to read throws a {@link ProcReadError}. */
export const entryOfPid = (pid: number, source: ProcSource = REAL_SOURCE): ProcEntry | undefined => entryOf(source, String(pid))[0];

/** The processes by their parent's pid. */
function byParent(processes: ReadonlyMap<number, ProcEntry>): ReadonlyMap<number, readonly ProcEntry[]> {
  const index = new Map<number, ProcEntry[]>();
  for (const one of processes.values()) {
    const siblings = index.get(one.ppid) ?? [];
    siblings.push(one);
    index.set(one.ppid, siblings);
  }

  return index;
}

/**
 * Every descendant of `root` by parent pid, children before their own children; `root` itself is not in the answer.
 *
 * <p>Each pid is visited ONCE. The table is a snapshot taken while processes start and end, and it is not atomic: a pid that was reused between two reads can
 * make A the parent of B and B the parent of A, and a walk with no memory of where it has been would never finish.</p>
 */
export function descendantsOf(root: number, processes: ReadonlyMap<number, ProcEntry>): readonly ProcEntry[] {
  const children = byParent(processes);
  const visited = new Set<number>([root]);
  const found: ProcEntry[] = [];
  const waiting = [root];
  for (let next = waiting.shift(); next !== undefined; next = waiting.shift()) {
    const fresh = (children.get(next) ?? []).filter((one) => !visited.has(one.pid));
    fresh.forEach((one) => visited.add(one.pid));
    found.push(...fresh);
    waiting.push(...fresh.map((one) => one.pid));
  }

  return found;
}

/** The members of one process group, zombies included — the caller decides whether a zombie counts. */
export const membersOfGroup = (pgid: number, processes: ReadonlyMap<number, ProcEntry>): readonly ProcEntry[] =>
  [...processes.values()].filter((one) => one.pgid === pgid);

/** Whether the entry is a process that still RUNS: there is one, and it is not a zombie. */
export const running = (entry: ProcEntry | undefined): boolean => entry !== undefined && entry.state !== 'Z';
