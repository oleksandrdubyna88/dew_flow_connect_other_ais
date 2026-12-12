import { readFileSync } from 'node:fs';
import { setTimeout as wait } from 'node:timers/promises';
import { KILL_GRACE_MS, ProcessHandle } from '../processLauncher';

/** The pieces the real-process tests of the launcher's tree kill share: what the KERNEL still has, never what the launcher says. */

export const SKIP = process.platform === 'win32' ? 'win32 ends a tree with `taskkill /t /f`; the process-group kill is the POSIX path' : false;

/** How long a descendant may take to be gone once the kill has been asked for — SIGTERM, then the forced end after the grace. */
export const GONE_WITHIN_MS = KILL_GRACE_MS + 4_000;

/** Whether the process still runs. A zombie does not: it has finished and only awaits its parent's `wait`. */
export function alive(pid: number): boolean {
  if (!isPid(pid)) {
    return false;
  }
  try {
    process.kill(pid, 0);
  } catch (reason) {
    return (reason as NodeJS.ErrnoException).code === 'EPERM';
  }
  try {
    // Linux names the state in field 3 of /proc/<pid>/stat, after the LAST ')' (the name may hold brackets). Elsewhere there is no file: alive.
    const stat = readFileSync(`/proc/${pid}/stat`, 'utf8');

    return !stat.slice(stat.lastIndexOf(')') + 2).startsWith('Z');
  } catch {
    return true;
  }
}

/** Polls until `pid` is gone, up to `ms`; answers whether it went. */
export async function goneWithin(pid: number, ms: number): Promise<boolean> {
  const until = Date.now() + ms;
  while (alive(pid)) {
    if (Date.now() > until) {
      return false;
    }
    await wait(25);
  }

  return true;
}

/** The first stdout line of the child, as a pid — or a rejection that names the wait, so a hang names itself. */
export function pidPrinted(child: ProcessHandle, whatFor: string, ms = 10_000): Promise<number> {
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error(`${whatFor}: no pid arrived within ${ms} ms; stderr: ${child.stderrTail()}`)), ms);
    child.onLine((line) => {
      clearTimeout(timer);
      resolve(Number(line));
    });
  });
}

/**
 * A pid a test may signal: a positive integer. `0` is a fixture that never published its pid (`let grandchild = 0` in a `try` whose wait timed out), and `kill(0)` /
 * `kill(-0)` is the CALLER'S OWN group — the test runner's, which does not isolate it.
 */
export const isPid = (pid: number): boolean => Number.isInteger(pid) && pid > 0;

/** The targets of a reap: each pid and its group, and nothing for a value that is no pid. */
export const reapTargets = (pids: readonly number[]): number[] => pids.filter(isPid).flatMap((pid) => [pid, -pid]);

/** {@link reap} with the signal sender injected, so that the targets it aims at are a test. */
export function reapWith(send: (target: number, signal: NodeJS.Signals) => unknown, ...pids: readonly number[]): void {
  for (const target of reapTargets(pids)) {
    try {
      send(target, 'SIGKILL');
    } catch {
      // Already gone is the outcome the test wanted.
    }
  }
}

/** Ends whatever is left of a test's tree, quietly: the grandchild by number, and the whole group of the leader it was started under. */
export function reap(...pids: readonly number[]): void {
  reapWith((target, signal) => process.kill(target, signal), ...pids);
}
