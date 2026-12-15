import { readFileSync } from 'node:fs';

/**
 * The cleanup of a test that started the fake creds MCP (security verify E2S-15): end what the test left running, and ONLY what is still ours.
 *
 * <p>A pid that was recorded a while ago may belong to another process by now. On Linux a recorded pid is signalled only while `/proc/<pid>/stat` says that it is
 * still a child of this process, or still a member of the process group of the recorded leader (a grandchild whose parent died is adopted by init, so its
 * parent is not ours, its group is). Elsewhere nothing is signalled after the fact: the tests that end the tree by themselves are the proof, and a leftover
 * cannot be told from a stranger without `/proc`.</p>
 */

interface Kin {
  readonly ppid: number;
  readonly pgrp: number;
}

/** The parent and the group of a process, from `/proc`; `undefined` when it is gone. */
function kinOf(pid: number): Kin | undefined {
  try {
    const text = readFileSync(`/proc/${pid}/stat`, 'utf8');
    const rest = text.slice(text.lastIndexOf(')') + 2).split(' ');

    return { ppid: Number(rest[1]), pgrp: Number(rest[2]) };
  } catch {
    return undefined;
  }
}

/** Ends by SIGKILL each recorded pid that is alive and still ours (see above). */
export function reapOurs(recorded: readonly Record<string, unknown>[]): void {
  if (process.platform !== 'linux') {
    return;
  }
  const leader = Number(recorded.find((one) => one.method === 'start')?.pid);
  for (const pid of recorded.flatMap((one) => (typeof one.pid === 'number' ? [one.pid] : []))) {
    const kin = kinOf(pid);
    if (kin !== undefined && (kin.ppid === process.pid || kin.pgrp === leader)) {
      try { process.kill(pid, 'SIGKILL'); } catch { /* gone between the check and the signal */ }
    }
  }
}
