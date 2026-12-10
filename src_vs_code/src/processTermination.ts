import { setTimeout as sleep } from 'node:timers/promises';
import { type ProcEntry, canWalkTree, descendantsOf, membersOfGroup, running, snapshot } from './processTree';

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

/** How often the tree is looked at while it is waited for. */
const POLL_MS = 20;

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
  /** Every process now; `undefined` when there is no `/proc` to read (macOS, a container without one) and only the group probe is left. */
  readonly snapshot: () => ReadonlyMap<number, ProcEntry> | undefined;
  readonly pause: (ms: number) => Promise<void>;
  readonly now: () => number;
}

/** The real thing. `send` looks `process.kill` up at each call, so a test that replaces it is seen. */
export const REAL_OPS: TreeOps = {
  send: (target, signal) => process.kill(target, signal),
  snapshot: () => (canWalkTree() ? nonEmpty(snapshot()) : undefined),
  pause: (ms) => sleep(ms),
  now: () => Date.now(),
};

/** A snapshot that has processes in it: a `/proc` that answered nothing at all is no `/proc`, because there is always an `init`. */
const nonEmpty = (processes: ReadonlyMap<number, ProcEntry>): ReadonlyMap<number, ProcEntry> | undefined => (processes.size === 0 ? undefined : processes);

/** The processes as far as they can be read: none when there is no `/proc`. */
const seen = (ops: TreeOps): ReadonlyMap<number, ProcEntry> => ops.snapshot() ?? new Map();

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

/** What a termination reaches: the group the child leads, and the descendants that are not in it. */
export interface Reach {
  readonly pgid: number;
  readonly outside: readonly ProcEntry[];
}

/** The tree of `pid` as it is NOW — taken before any signal, because a parent that dies hands its children to `init`. */
export function reachOf(pid: number, processes: ReadonlyMap<number, ProcEntry>): Reach {
  return { pgid: pid, outside: descendantsOf(pid, processes).filter((one) => one.pgid !== pid) };
}

/** The failures (as sentences) of one signal to the group and to every member outside it. */
export function signalReach(reach: Reach, signal: NodeJS.Signals, send: Send): readonly string[] {
  const outcomes = [signalGroup(reach.pgid, signal, send), ...reach.outside.map((one) => signalTarget(one.pid, signal, send))];

  return outcomes.flatMap((one) => (typeof one === 'object' ? [one.failed] : []));
}

/** Whether anything of the tree still RUNS. Without a `/proc` the group probe is all there is. */
function stillRunning(reach: Reach, ops: TreeOps): boolean {
  const processes = ops.snapshot();
  if (processes === undefined) {
    return signalGroup(reach.pgid, 0, ops.send) !== 'gone';
  }

  return membersOfGroup(reach.pgid, processes).some(running)
    || reach.outside.some((one) => sameProcess(one, processes.get(one.pid)));
}

/** The entry is still the process that was seen, and it runs: a pid that came back with another start tick is a stranger. */
const sameProcess = (seen: ProcEntry, now: ProcEntry | undefined): boolean => running(now) && now?.start === seen.start;

/** Polls until nothing of the tree runs, up to `ms`; answers whether it went. */
async function waitGone(reach: Reach, ops: TreeOps, ms: number): Promise<boolean> {
  const until = ops.now() + ms;
  while (stillRunning(reach, ops)) {
    if (ops.now() >= until) {
      return false;
    }
    await ops.pause(POLL_MS);
  }

  return true;
}

/** The members to force: those seen before, still the same process, and anything that joined the chain since. */
function forcible(pid: number, before: Reach, ops: TreeOps): Reach {
  const processes = seen(ops);
  const known = before.outside.filter((one) => sameProcess(one, processes.get(one.pid)));
  const joined = reachOf(pid, processes).outside.filter((one) => !known.some((seen) => seen.pid === one.pid));

  return { pgid: pid, outside: [...known, ...joined] };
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
  const reach = reachOf(pid, seen(ops));
  const failures = [...signalReach(reach, 'SIGTERM', ops.send)];
  if (failures.length > 0) {
    leaderOnly();
  }
  if (!await waitGone(reach, ops, KILL_GRACE_MS)) {
    failures.push(...signalReach(forcible(pid, reach, ops), 'SIGKILL', ops.send));
    failures.push(...await unconfirmed(reach, ops));
  }

  return outcomeOf(failures);
}

/** After SIGKILL: no sentence when the tree is gone within the wait, one that says something still runs when it is not. */
async function unconfirmed(reach: Reach, ops: TreeOps): Promise<readonly string[]> {
  return await waitGone(reach, ops, CONFIRM_MS) ? [] : [`part of the tree of ${reach.pgid} was still running ${CONFIRM_MS} ms after SIGKILL`];
}

/**
 * SIGKILL to the tree of `pid` NOW, with nothing awaited: the end of a host that is going away. The leader may already be gone and
 * its group still hold members, so no leader signal is aimed at it alone. Returns the refusals.
 */
export function killTreeNow(pid: number, ops: TreeOps = REAL_OPS): readonly string[] {
  return signalReach(reachOf(pid, seen(ops)), 'SIGKILL', ops.send);
}

/**
 * SIGKILL to a process that was VERIFIED to be ours, and to its tree — for an orphan the previous host left (`chatOrphans.ts`).
 *
 * <p>The tree is read BEFORE the process is signalled, which is what keeps its children reachable. The process itself is signalled
 * first and its refusal THROWS, as `process.kill` does: `ESRCH` there means "gone" to the caller and `EPERM` means "not ours to touch".
 * A group is aimed at only if this pid leads one — a pid that does not lead a group has no group `-pid` at all, because a group id is
 * its leader's pid and the kernel keeps it while the group lives.</p>
 */
export function endVerifiedTree(pid: number, ops: TreeOps = REAL_OPS): readonly string[] {
  const reach = reachOf(pid, seen(ops));
  ops.send(pid, 'SIGKILL');

  return signalReach(reach, 'SIGKILL', ops.send);
}
