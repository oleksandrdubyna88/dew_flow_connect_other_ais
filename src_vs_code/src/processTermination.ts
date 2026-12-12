import { setTimeout as sleep } from 'node:timers/promises';
import { type ProcEntry, canWalkTree, descendantsOf, entryOfPid, membersOfGroup, running, snapshot, snapshotAsync } from './processTree';

/**
 * Ending a child's WHOLE tree off Windows, and saying how it went (`common/security.md`, External processes).
 *
 * <p>The launcher gives every child a process group of its own, so `kill(-pid)` reaches every member that stayed in the group; the
 * members that left it (`setsid`) are found by the parent chain BEFORE any signal and signalled one by one (`processTree.ts`; Linux
 * only, the group alone elsewhere). SIGTERM first, so a member can close what it holds, SIGKILL after {@link KILL_GRACE_MS} for one that
 * ignores it, and then the termination WAITS until nothing of the tree still runs — so a caller that awaited it has a tree that is
 * gone, not one that was asked to go.</p>
 *
 * <p>The answer is a value. A refusal of any signal (`EPERM` above all) is `{ clean: false, failed }` even when the child itself ended
 * by the fallback, because a tree that had to be left to a single-pid kill is not a tree kill.</p>
 */

/** How long a tree that was asked to end (SIGTERM) may take before it is forced (SIGKILL). */
export const KILL_GRACE_MS = 1500;

/** How long after SIGKILL the tree is waited for; past it the termination answers that something still runs. */
export const CONFIRM_MS = 2000;

/**
 * How often the tree is looked at while it is waited for: the first look after 20 ms, then every look twice as late, up to 200 ms.
 *
 * <p>A tree that obeys SIGTERM is gone within a few milliseconds and is answered at the first look; one that does not is waited on for the grace, and
 * looking fifty times a second for that long is what the doubling saves. Each look is a signal-0 probe of the group and one read of `/proc/<pid>/stat` for each
 * member that left it — never a read of the whole table.</p>
 */
const POLL_MIN_MS = 20;
const POLL_MAX_MS = 200;

/** What one signal came to: delivered, nobody left to signal, or the refusal in words. */
export type GroupSignal = 'sent' | 'gone' | { readonly failed: string };

/** How a termination ended: the whole tree confirmed gone with every signal accepted, or the reasons it was not. */
export type Termination = { readonly clean: true } | { readonly clean: false; readonly failed: string };

/** A clean termination — also the answer for a child that never started, which has no tree. */
export const CLEAN: Termination = { clean: true };

type Send = (target: number, signal: NodeJS.Signals | 0) => true;

/** The outside world of a termination, injected so every branch is a test. */
export interface TreeOps {
  readonly send: Send;
  /**
   * Every process now; `undefined` when there is no `/proc` to read (macOS, a container without one) and only the group probe is left. THROWS for a read
   * that failed for a reason other than "gone" — the termination then says so in its answer instead of reporting a table it could not read as empty.
   */
  readonly snapshot: () => ReadonlyMap<number, ProcEntry> | undefined;
  /**
   * {@link snapshot} that does not hold the event loop: what the AWAITED termination reads its table with. The synchronous one is for the exit path
   * (`killTreesNow`, `endVerifiedTree`), where nothing can be awaited; a termination that ran it would stop the extension host for as long as the table takes.
   */
  readonly snapshotAsync: () => Promise<ReadonlyMap<number, ProcEntry> | undefined>;
  /** One process as it is NOW (`/proc/<pid>/stat`): `undefined` when it is gone or there is no `/proc`; throws as `snapshot` does. The start-tick check before a pid is signalled. */
  readonly entry: (pid: number) => ProcEntry | undefined;
  readonly pause: (ms: number) => Promise<void>;
  /** Milliseconds on a MONOTONIC clock (only differences are used): a wall clock that is set back would stretch a grace or a confirmation by as much. */
  readonly now: () => number;
}

/** The real thing. `send` looks `process.kill` up at each call, so a test that replaces it is seen. */
export const REAL_OPS: TreeOps = {
  send: (target, signal) => process.kill(target, signal),
  snapshot: () => (canWalkTree() ? nonEmpty(snapshot()) : undefined),
  snapshotAsync: async () => (canWalkTree() ? nonEmpty(await snapshotAsync()) : undefined),
  entry: (pid) => (canWalkTree() ? entryOfPid(pid) : undefined),
  pause: (ms) => sleep(ms),
  now: () => performance.now(),
};

/** A snapshot that has processes in it: a `/proc` that answered nothing at all is no `/proc`, because there is always an `init`. */
const nonEmpty = (processes: ReadonlyMap<number, ProcEntry>): ReadonlyMap<number, ProcEntry> | undefined => (processes.size === 0 ? undefined : processes);

const messageOf = (reason: unknown): string => (reason instanceof Error ? reason.message : String(reason));

/** The processes as far as they can be read — none when there is no `/proc` — and the sentence when the table could not be read at all. */
interface Table {
  readonly processes: ReadonlyMap<number, ProcEntry>;
  readonly unreadable: readonly string[];
  /** Whether the table was really read: false where there is no `/proc` and where the read failed — what is not known cannot say that nothing runs. */
  readonly known: boolean;
}

const unreadableTable = (reason: unknown): Table => ({
  processes: new Map(),
  unreadable: [`the process table could not be read, so descendants that left the group were not looked for: ${messageOf(reason)}`],
  known: false,
});

const tableFrom = (processes: ReadonlyMap<number, ProcEntry> | undefined): Table => ({ processes: processes ?? new Map(), unreadable: [], known: processes !== undefined });

/** One read of the table, never throwing: a table that could not be read is empty AND a failure of the answer, not a quiet "no descendants". Synchronous: the exit path. */
function tableOf(ops: TreeOps): Table {
  try {
    return tableFrom(ops.snapshot());
  } catch (reason) {
    return unreadableTable(reason);
  }
}

/** {@link tableOf} for the awaited termination: the read does not hold the event loop. */
async function tableOfAsync(ops: TreeOps): Promise<Table> {
  try {
    return tableFrom(await ops.snapshotAsync());
  } catch (reason) {
    return unreadableTable(reason);
  }
}

/** A positive integer: `kill(-0)` would be the caller's own group and a fraction or a NaN is no group at all. */
const isProcessId = (pid: number): boolean => Number.isInteger(pid) && pid > 0;

/** ESRCH — nobody is left — is "gone"; every other refusal (EPERM, EINVAL) is its message. */
function refusal(reason: unknown): GroupSignal {
  const failed = reason instanceof Error ? reason.message : String(reason);

  return (reason as NodeJS.ErrnoException).code === 'ESRCH' ? 'gone' : { failed };
}

/** One signal to one target (negative: a group), as a value. */
function signalTarget(target: number, signal: NodeJS.Signals | 0, send: Send): GroupSignal {
  try {
    send(target, signal);

    return 'sent';
  } catch (reason) {
    return refusal(reason);
  }
}

/**
 * The group of `pid` gets `signal` (`0` only asks whether any member is left); ESRCH is "gone" and every other refusal is a sentence, never a throw.
 *
 * <p>`-pid` is the group the child leads, never `pid` alone and never `0`, which is the CALLER's own group: a pid that is not a
 * positive integer is refused here, before it can aim a signal at the extension host.</p>
 */
export function signalGroup(pid: number, signal: NodeJS.Signals | 0, send: Send = process.kill): GroupSignal {
  return isProcessId(pid) ? signalTarget(-pid, signal, send) : { failed: 'no process id to signal' };
}

/**
 * What a termination reaches: the group the child leads, the descendants that are not in it, and the descendants that are.
 *
 * <p>The members of the group are signalled by the group signal and need no signal of their own — but their identities (pid and start tick) are KEPT, because a
 * member can call `setsid` after the table was read and leave the group, and if its parent then exits it is in no group of ours and on no parent chain: only the
 * identity still says that it runs, and the forced end signals it by pid.</p>
 */
export interface Reach {
  readonly pgid: number;
  readonly outside: readonly ProcEntry[];
  readonly grouped: readonly ProcEntry[];
}

/** The tree of `pid` as it is NOW — taken before any signal, because a parent that dies hands its children to `init`. */
export function reachOf(pid: number, processes: ReadonlyMap<number, ProcEntry>): Reach {
  const descendants = descendantsOf(pid, processes);

  return { pgid: pid, outside: descendants.filter((one) => one.pgid !== pid), grouped: descendants.filter((one) => one.pgid === pid) };
}

/**
 * The failures (as sentences) of one signal to the group and to every member outside it.
 *
 * <p>A member outside the group is signalled by its PID, and a pid is only a name: it may have ended since the table was read and been given to a
 * stranger. So the process is read again immediately before EVERY such signal — the first SIGTERM and the forced SIGKILL alike — and signalled only
 * when it is still running with the start tick that was seen; otherwise it is left alone, which is the right answer for a process that is gone or is
 * another one. What is left is the instant between that read and the signal, which Node cannot close without `pidfd_open`.</p>
 */
export function signalReach(reach: Reach, signal: NodeJS.Signals, ops: TreeOps): readonly string[] {
  const outcomes = [signalGroup(reach.pgid, signal, ops.send), ...reach.outside.map((one) => signalMember(one, signal, ops))];

  return outcomes.flatMap((one) => (typeof one === 'object' ? [one.failed] : []));
}

/** One member outside the group: signalled only if it is still the process that was seen. */
function signalMember(seen: ProcEntry, signal: NodeJS.Signals, ops: TreeOps): GroupSignal {
  let now: ProcEntry | undefined;
  try {
    now = ops.entry(seen.pid);
  } catch (reason) {
    return { failed: `process ${seen.pid} could not be checked before the signal, so it was not signalled: ${messageOf(reason)}` };
  }

  return sameProcess(seen, now) ? signalTarget(seen.pid, signal, ops.send) : 'gone';
}

/** The entry is still the process that was seen, and it runs: a pid that came back with another start tick is a stranger. */
const sameProcess = (seen: ProcEntry, now: ProcEntry | undefined): boolean => running(now) && now?.start === seen.start;

/**
 * Whether anything of the tree still RUNS, by the cheap look: the group is probed with signal 0, and each member that left it is read by its own pid.
 *
 * <p>A group that holds only zombies still answers the probe, so a "yes" here can be wrong; {@link runsAfterAll} is the one full look that corrects it.
 * A member whose entry cannot be read is taken as still running — the answer then says so, which is the safe way to be wrong.</p>
 */
function stillRunning(reach: Reach, ops: TreeOps): boolean {
  return signalGroup(reach.pgid, 0, ops.send) !== 'gone' || reach.outside.some((one) => memberRuns(one, ops)) || reach.grouped.some((one) => memberRuns(one, ops));
}

function memberRuns(seen: ProcEntry, ops: TreeOps): boolean {
  try {
    return sameProcess(seen, ops.entry(seen.pid));
  } catch {
    return true;
  }
}

/**
 * The one look at the WHOLE table, taken when a wait has run out: does anything of the tree still run, zombies not counted?
 *
 * <p>The probe cannot tell a zombie from a member, and a zombie whose parent never waits for it (a host without a reaping init) would otherwise be reported
 * as a tree that survived SIGKILL. Taken once per wait and only at its end, so it costs one read of the table per termination at most twice, not one per poll.
 * A table that could not be read says nothing is gone.</p>
 */
function runsAfterAll(reach: Reach, table: Table): boolean {
  return !table.known || membersOfGroup(reach.pgid, table.processes).some(running) || [...reach.outside, ...reach.grouped].some((one) => sameProcess(one, table.processes.get(one.pid)));
}

/** How a wait ended: the tree went, or it did not and THIS is the table that was read to find out (the forced end reuses it — no second read of `/proc` back to back). */
type Waited = { readonly gone: true } | { readonly gone: false; readonly table: Table };

/** Polls until nothing of the tree runs, up to `ms` (looking at 20, 40, 80, 160, 200, 200 … ms). */
async function waitGone(reach: Reach, ops: TreeOps, ms: number): Promise<Waited> {
  const until = ops.now() + ms;
  for (let delay = POLL_MIN_MS; stillRunning(reach, ops); delay = Math.min(delay * 2, POLL_MAX_MS)) {
    const left = until - ops.now();
    if (left <= 0) {
      return afterLastLook(reach, await tableOfAsync(ops));
    }
    await ops.pause(Math.min(delay, left));
  }

  return { gone: true };
}

const afterLastLook = (reach: Reach, table: Table): Waited => (runsAfterAll(reach, table) ? { gone: false, table } : { gone: true });

/** The members to force: those seen before (each checked again when it is signalled), and anything that joined the chain since — read from the table the wait ended with. */
function forcible(pid: number, before: Reach, table: Table): Table & { readonly reach: Reach } {
  const seen = (one: ProcEntry): boolean => before.outside.some((known) => known.pid === one.pid && known.start === one.start);
  const joined = reachOf(pid, table.processes).outside.filter((one) => !seen(one));
  // A member of the group that LEFT it since is signalled by pid now: it is still the process that was seen (the same start tick), and no longer in the group.
  const left = before.grouped.filter((one) => sameProcess(one, table.processes.get(one.pid)) && table.processes.get(one.pid)?.pgid !== pid);

  return { ...table, reach: { pgid: pid, outside: [...before.outside, ...joined, ...left], grouped: before.grouped } };
}

/** The termination as a value: clean only when no signal was refused and the tree is gone. */
const outcomeOf = (failures: readonly string[]): Termination => (failures.length === 0 ? CLEAN : { clean: false, failed: failures.join('; ') });

/**
 * Ends the tree of `pid`: SIGTERM, wait up to the grace, SIGKILL, wait for it to be gone — then answers. Never rejects.
 *
 * <p>`leaderOnly` is the fallback when a signal was refused: the child alone is still ended (`child.kill()`), and the answer is
 * still `clean: false`.</p>
 */
export async function terminateTree(pid: number, leaderOnly: () => void, ops: TreeOps = REAL_OPS): Promise<Termination> {
  const table = await tableOfAsync(ops);
  const reach = reachOf(pid, table.processes);
  const refused = signalReach(reach, 'SIGTERM', ops);
  const failures = [...table.unreadable, ...refused, ...(refused.length > 0 ? fallback(leaderOnly) : [])];
  const grace = await waitGone(reach, ops, KILL_GRACE_MS);
  if (!grace.gone) {
    const forced = forcible(pid, reach, grace.table);
    failures.push(...forced.unreadable, ...signalReach(forced.reach, 'SIGKILL', ops));
    // The members found only by the forced look are waited for too: the confirmation is about every process that was signalled, not the ones seen first.
    failures.push(...await unconfirmed(forced.reach, ops));
  }

  return outcomeOf(failures);
}

/** The single-process fallback after a refused signal, as a value: a callback that throws is a failure of the answer, and the termination goes on to the escalation. */
function fallback(leaderOnly: () => void): readonly string[] {
  try {
    leaderOnly();

    return [];
  } catch (reason) {
    return [`the fallback that ends the child alone failed: ${messageOf(reason)}`];
  }
}

/** After SIGKILL: no sentence when the tree is gone within the wait, one that says something still runs when it is not. */
async function unconfirmed(reach: Reach, ops: TreeOps): Promise<readonly string[]> {
  return (await waitGone(reach, ops, CONFIRM_MS)).gone ? [] : [`part of the tree of ${reach.pgid} was still running ${CONFIRM_MS} ms after SIGKILL`];
}

/**
 * SIGKILL to the trees of every pid in `pids` NOW, with nothing awaited: the end of a host that is going away. The table is read ONCE for all of them.
 * A leader may already be gone and its group still hold members, so no leader signal is aimed at it alone. Returns the refusals, and says so when the table
 * could not be read (the groups are signalled anyway).
 */
export function killTreesNow(pids: readonly number[], ops: TreeOps = REAL_OPS): readonly string[] {
  if (pids.length === 0) {
    return [];
  }
  const table = tableOf(ops);

  return [...table.unreadable, ...pids.flatMap((pid) => signalReach(reachOf(pid, table.processes), 'SIGKILL', ops))];
}

/** SIGKILL to the tree of one `pid` NOW — {@link killTreesNow} for a single tree. */
export const killTreeNow = (pid: number, ops: TreeOps = REAL_OPS): readonly string[] => killTreesNow([pid], ops);

/**
 * SIGKILL to a process that was VERIFIED to be ours, and to its tree — for an orphan the previous host left (`chatOrphans.ts`).
 *
 * <p>The tree is read BEFORE the process is signalled, which is what keeps its children reachable. The process itself is signalled
 * first and its refusal THROWS, as `process.kill` does: `ESRCH` there means "gone" to the caller and `EPERM` means "not ours to touch".
 * A group is aimed at only if this pid leads one — a pid that does not lead a group has no group `-pid` at all, because a group id is
 * its leader's pid and the kernel keeps it while the group lives.</p>
 *
 * <p><b>The identity is checked again, here, right before the leader is signalled.</b> `startTick` is the kernel's start tick that the caller verified; the
 * entry is read once more after the table (the longest step) and immediately before the signal, and a pid that now has another start tick — it was
 * reused in between — is NOT signalled, nor is its group, nor any descendant (they were read as the stranger's, or as the old process's, and are not ours to
 * end any more). That is the refusal a caller sees as `ESRCH`: the process it verified is gone. An entry that cannot be read is a refusal in words, and
 * nothing is signalled either.</p>
 *
 * <p>The answer is the refusals of the group and of the descendants (and the table that could not be read): **a caller that ignores it has
 * reported a tree as ended that it may not have ended** — the orphan sweep keeps such a row.</p>
 */
export function endVerifiedTree(pid: number, startTick: number, ops: TreeOps = REAL_OPS): readonly string[] {
  if (!isProcessId(pid)) {
    return [`${String(pid)} is not a process id, so nothing was signalled`];
  }

  return endVerified(pid, startTick, ops);
}

/** The end of a pid that is a process id: the last look at the leader, then the group and the descendants captured before. */
function endVerified(pid: number, startTick: number, ops: TreeOps): readonly string[] {
  const table = tableOf(ops);
  const reach = reachOf(pid, table.processes);
  const verified = stillVerified(pid, startTick, ops);
  if (typeof verified === 'object') {
    return [verified.refusal];
  }
  if (verified === 'running') {
    ops.send(pid, 'SIGKILL');
  }

  return [...table.unreadable, ...signalReach(reach, 'SIGKILL', ops)];
}

/**
 * The last look before the leader is signalled: `'running'` when it is still the process that was verified, `'gone'` when it has exited since (its group and the
 * descendants that were captured are still ended: the leader's exit does not end them), a `{ refusal }` in words when its entry cannot be read (nothing is signalled).
 * A pid that now has ANOTHER start tick was reused: it throws what `process.kill` throws for a process that is not there (`ESRCH`), and nothing is signalled.
 */
function stillVerified(pid: number, startTick: number, ops: TreeOps): 'running' | 'gone' | { readonly refusal: string } {
  let now: ProcEntry | undefined;
  try {
    now = ops.entry(pid);
  } catch (reason) {
    return { refusal: `process ${pid} could not be checked before the signal, so it was not signalled: ${messageOf(reason)}` };
  }
  if (now === undefined) {
    return 'gone';
  }
  if (now.start !== startTick) {
    throw Object.assign(new Error(`kill ESRCH: process ${pid} is no longer the one that was verified`), { code: 'ESRCH' });
  }

  return 'running';
}
