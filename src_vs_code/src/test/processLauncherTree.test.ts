import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { setTimeout as wait } from 'node:timers/promises';
import { capture } from '../versionProbe';
import { KILL_GRACE_MS, ProcessHandle, launch, signalGroup } from '../processLauncher';
import { ownedTemp } from './ownedTemp';

/**
 * A timed-out or cancelled child takes its WHOLE tree with it, off Windows too.
 *
 * <p>`common/security.md` (External processes): on timeout or cancellation the launcher kills the whole process tree before it
 * returns. On win32 that was `taskkill /t /f`; everywhere else it was `child.kill()` — the child only — so a `sh`, an `ssh` or a
 * CLI that forks left its descendants running after every timeout. Found while proving a descendant dies for PR #1102.</p>
 *
 * <p>REAL processes, as `processLauncher.test.ts` has them, because the thing asserted is what the KERNEL still has: a fake would
 * prove that `kill` was called. The grandchild's pid is read back from what it printed or wrote, and "gone" means `kill(pid, 0)`
 * says `ESRCH` — or the process is a zombie, which has run its last instruction and is only waiting for a parent to read its status.</p>
 *
 * <p>Every test reaps its own leftovers in a `finally`, so a failing assertion leaves no `sleep 300` behind.</p>
 */

const SKIP = process.platform === 'win32' ? 'win32 ends a tree with `taskkill /t /f`; the process-group kill is the POSIX path' : false;

/** How long a descendant may take to be gone once the kill has been asked for — SIGTERM, then the forced end after the grace. */
const GONE_WITHIN_MS = KILL_GRACE_MS + 4_000;

/** Whether the process still runs. A zombie does not: it has finished and only awaits its parent's `wait`. */
function alive(pid: number): boolean {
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
async function goneWithin(pid: number, ms: number): Promise<boolean> {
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
function pidPrinted(child: ProcessHandle, whatFor: string, ms = 10_000): Promise<number> {
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error(`${whatFor}: no pid arrived within ${ms} ms; stderr: ${child.stderrTail()}`)), ms);
    child.onLine((line) => {
      clearTimeout(timer);
      resolve(Number(line));
    });
  });
}

/** Ends whatever is left of a test's tree, quietly: the grandchild by number, and the whole group of the leader it was started under. */
function reap(...pids: readonly number[]): void {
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

test('a grandchild of a killed child is gone too — the tree, not the child alone', { skip: SKIP }, async () => {
  // `sh` starts `sleep` in the background and reports its pid: the shape of an ssh with a ProxyCommand, of a shell, of a forking CLI.
  const child = launch('sh', ['-c', 'sleep 300 & echo $!; wait']);
  let grandchild = 0;
  try {
    grandchild = await pidPrinted(child, 'the shell that started a sleep');
    assert.ok(alive(grandchild), 'the fixture is wrong: the grandchild was not running before the kill');

    child.kill();

    assert.ok(await goneWithin(grandchild, GONE_WITHIN_MS),
      `the grandchild ${grandchild} was still running ${GONE_WITHIN_MS} ms after the kill — the launcher killed the child and left its tree`);
  } finally {
    reap(grandchild, child.pid);
  }
});

test('a grandchild that ignores SIGTERM is forced to end after the grace', { skip: SKIP }, async () => {
  // An ignored signal is inherited through `exec`, so both the shell and its `sleep` shrug SIGTERM off: only the forced end can reach them.
  const child = launch('sh', ['-c', "trap '' TERM; sleep 300 & echo $!; wait"]);
  let grandchild = 0;
  try {
    grandchild = await pidPrinted(child, 'the shell that ignores SIGTERM');

    child.kill();

    // The fixture proves itself: still there well inside the grace means SIGTERM did not take it, so what ends it later is the escalation.
    await wait(Math.floor(KILL_GRACE_MS / 4));
    assert.ok(alive(grandchild), 'the fixture is wrong: a child that ignores SIGTERM ended on SIGTERM');

    assert.ok(await goneWithin(grandchild, GONE_WITHIN_MS),
      `the grandchild ${grandchild} ignored SIGTERM and was never forced to end`);
  } finally {
    reap(grandchild, child.pid);
  }
});

test('a read given up on after its child has already exited still ends the descendant that holds its pipe', { skip: SKIP }, async () => {
  // The child is the `sh`; it writes the descendant's pid and EXITS at once, leaving `sleep` with the stdout pipe — so `close` never
  // comes, the cap or the cancel is what ends the read, and the leader the kill is aimed at is already gone.
  const folder = ownedTemp('coai-tree-kill');
  const pidFile = join(folder, 'grandchild.pid');
  let grandchild = 0;
  try {
    const written = (): boolean => existsSync(pidFile);
    const read = await capture(
      'sh',
      ['-c', 'sleep 300 & echo $! > "$1.tmp"; mv "$1.tmp" "$1"; exit 0', 'sh', pidFile],
      false, 60_000, written);
    grandchild = Number(readFileSync(pidFile, 'utf8'));

    assert.deepEqual([read.code, read.ended], [-1, 'stopped'], 'the read was meant to be cancelled, with the shell already gone');
    assert.ok(await goneWithin(grandchild, GONE_WITHIN_MS),
      `the descendant ${grandchild} outlived a cancelled read whose child had already exited`);
  } finally {
    reap(grandchild);
  }
});

test('a capture that times out takes the tree of its child with it', { skip: SKIP }, async () => {
  const folder = ownedTemp('coai-tree-timeout');
  const pidFile = join(folder, 'grandchild.pid');
  let grandchild = 0;
  try {
    // The shell publishes the pid, then waits for its sleep: the cap, not the child, ends this read.
    const read = await capture(
      'sh',
      ['-c', 'sleep 300 & echo $! > "$1.tmp"; mv "$1.tmp" "$1"; wait', 'sh', pidFile],
      false, 1_500);
    assert.ok(existsSync(pidFile), 'the fixture is wrong: the shell never published the descendant\'s pid within the cap');
    grandchild = Number(readFileSync(pidFile, 'utf8'));

    assert.deepEqual([read.code, read.ended], [-1, 'timeout']);
    assert.ok(await goneWithin(grandchild, GONE_WITHIN_MS), `the descendant ${grandchild} outlived the read's timeout`);
  } finally {
    reap(grandchild);
  }
});

test('the child leads a group of its own, so the extension host is never in the line of its kill', { skip: SKIP }, async () => {
  // `kill(-pid)` is only the child's tree if the child is the leader of a group nobody else is in. The group id is read from the kernel
  // (field 5 of /proc/<pid>/stat) when there is one; elsewhere the kill tests above are the witness.
  if (!existsSync('/proc/self/stat')) {
    return;
  }
  const child = launch('sh', ['-c', 'echo $$; wait']);
  try {
    const pid = await pidPrinted(child, 'the shell that names itself');
    const stat = readFileSync(`/proc/${pid}/stat`, 'utf8');
    const [, groupId] = stat.slice(stat.lastIndexOf(')') + 2).split(' ').slice(1, 3);

    assert.equal(Number(groupId), pid, 'the child is in somebody else\'s group: a group kill would reach more than its tree');
    assert.notEqual(Number(groupId), process.pid);
  } finally {
    reap(child.pid);
  }
});

test('killing a child whose tree is already gone is a value, never a throw, and says nothing', { skip: SKIP }, async () => {
  const child = launch(process.execPath, ['-e', 'process.exit(0)']);
  await new Promise<void>((resolve) => child.onExit(() => resolve()));

  child.kill();
  child.kill();

  assert.equal(child.stderrTail(), '', 'an already-gone tree was reported as a failed kill');
});

test('a group signal answers ESRCH as "gone" and EPERM or any other refusal as a sentence — never a throw', () => {
  const refusing = (code: string) => (): never => {
    throw Object.assign(new Error(`kill ${code}`), { code });
  };

  assert.equal(signalGroup(4242, 'SIGTERM', () => true), 'sent');
  assert.equal(signalGroup(4242, 'SIGTERM', refusing('ESRCH')), 'gone');
  assert.deepEqual(signalGroup(4242, 'SIGTERM', refusing('EPERM')), { failed: 'kill EPERM' });
  assert.deepEqual(signalGroup(4242, 'SIGKILL', refusing('EINVAL')), { failed: 'kill EINVAL' });
});

test('a group signal is aimed at the NEGATIVE pid, the group, and never at pid 0 or a lone process', () => {
  const aimed: number[] = [];

  signalGroup(4242, 'SIGTERM', (target) => {
    aimed.push(target);

    return true;
  });
  const refused = signalGroup(0, 'SIGTERM', () => true);

  assert.deepEqual(aimed, [-4242]);
  assert.deepEqual(refused, { failed: 'no process id to signal' }, 'pid 0 would be the caller\'s own group');
});
