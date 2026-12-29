import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import { endIfOursPosix } from '../chatOrphans';
import { launch } from '../processLauncher';
import { GONE_WITHIN_MS, goneWithin, pidPrinted, reap } from './treeHelpers';

// ---------- who may end every live child ----------

// ---------- the orphan sweep ----------

/** The sweep reads `/proc/<pid>/stat` for the orphan's identity, and the walk of descendants is Linux's: on macOS the same call answers `gone` for want of a `/proc`. */
const LINUX_ONLY = process.platform === 'linux' ? false : 'the orphan sweep and the walk of descendants read /proc, which only Linux has';

test('an orphan the previous host left is ended with its tree, a descendant that LEFT the group (setsid) included', { skip: LINUX_ONLY }, async () => {
  const child = launch('sh', ['-c', 'setsid sleep 300 & echo $!; wait']);
  let grandchild = 0;
  try {
    grandchild = await pidPrinted(child, 'the orphaned vendor');
    // `$!` is printed BEFORE the new process has called setsid(): wait until it has, or the fixture is a member that never left.
    assert.ok(await leftItsGroup(grandchild), 'the fixture is wrong: the descendant did not leave the group of its shell');

    const outcome = await endIfOursPosix({ pid: child.pid, image: 'sh', startedMs: Date.now() });

    assert.equal(outcome, 'killed');
    assert.ok(await goneWithin(grandchild, GONE_WITHIN_MS), `the orphan's descendant ${grandchild} was left running`);
  } finally {
    reap(grandchild, child.pid);
  }
});

/** The kernel's process group of a pid (field 5 of `/proc/<pid>/stat`), or 0. */
function groupOfPid(pid: number): number {
  try {
    const stat = readFileSync(`/proc/${pid}/stat`, 'utf8');

    return Number(stat.slice(stat.lastIndexOf(')') + 2).split(' ')[2]);
  } catch {
    return 0;
  }
}

/** Polls until the pid leads a group of its own, up to three seconds. */
async function leftItsGroup(pid: number): Promise<boolean> {
  for (let waited = 0; waited < 3_000; waited += 25) {
    if (groupOfPid(pid) === pid) {
      return true;
    }
    await new Promise((resolve) => setTimeout(resolve, 25));
  }

  return false;
}

// ---------- WSL interop ----------
