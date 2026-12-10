import { readFileSync, readdirSync } from 'node:fs';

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
 * `research/module_extension.md`. A process that vanishes between the listing and the read is skipped, which is the normal state of a
 * busy machine and not an error.</p>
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

/** Every process now, by pid; EMPTY where there is no `/proc`. Never throws. */
export function snapshot(source: ProcSource = REAL_SOURCE): ReadonlyMap<number, ProcEntry> {
  return new Map(listed(source).flatMap((name) => entryOf(source, name)).map((entry) => [entry.pid, entry]));
}

/** The pids in a directory listing; none when there is no directory. */
function listed(source: ProcSource): readonly string[] {
  try {
    return source.names().filter((name) => /^\d+$/u.test(name));
  } catch {
    return [];
  }
}

/** One process as a list of at most one entry: a process that exited while the listing was read is none. */
function entryOf(source: ProcSource, name: string): readonly ProcEntry[] {
  try {
    const entry = parseStat(Number(name), source.stat(name));

    return entry === undefined ? [] : [entry];
  } catch {
    return [];
  }
}

/** Every descendant of `root` by parent pid, children before their own children; `root` itself is not in the answer. */
export function descendantsOf(root: number, processes: ReadonlyMap<number, ProcEntry>): readonly ProcEntry[] {
  const found: ProcEntry[] = [];
  const queue = [root];
  for (let next = queue.shift(); next !== undefined; next = queue.shift()) {
    const children = [...processes.values()].filter((one) => one.ppid === next && one.pid !== root);
    found.push(...children);
    queue.push(...children.map((one) => one.pid));
  }

  return found;
}

/** The members of one process group, zombies included — the caller decides whether a zombie counts. */
export const membersOfGroup = (pgid: number, processes: ReadonlyMap<number, ProcEntry>): readonly ProcEntry[] =>
  [...processes.values()].filter((one) => one.pgid === pgid);

/** Whether the entry is a process that still RUNS: there is one, and it is not a zombie. */
export const running = (entry: ProcEntry | undefined): boolean => entry !== undefined && entry.state !== 'Z';
