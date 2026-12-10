import { readFileSync } from 'node:fs';
import { setTimeout as wait } from 'node:timers/promises';
import { KILL_GRACE_MS, ProcessHandle } from '../processLauncher';

/** The pieces the real-process tests of the launcher's tree kill share: what the KERNEL still has, never what the launcher says. */

export const SKIP = process.platform === 'win32' ? 'win32 ends a tree with `taskkill /t /f`; the process-group kill is the POSIX path' : false;

/** How long a descendant may take to be gone once the kill has been asked for — SIGTERM, then the forced end after the grace. */
export const GONE_WITHIN_MS = KILL_GRACE_MS + 4_000;

/** Whether the process still runs. A zombie does not: it has finished and only awaits its parent's `wait`. */
export function alive(pid: number): boolean {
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

/** Ends whatever is left of a test's tree, quietly: the grandchild by number, and the whole group of the leader it was started under. */
export function reap(...pids: readonly number[]): void {
  for (const pid of pids) {
    for (const target of [pid, -pid]) {
      try {
        process.kill(target, 'SIGKILL');
      } catch {
        // Already gone is the outcome the test wanted.
      }
    }
  }
}
