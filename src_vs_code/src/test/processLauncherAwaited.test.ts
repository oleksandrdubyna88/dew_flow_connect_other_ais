import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { setTimeout as wait } from 'node:timers/promises';
import { CLEAN, KILL_GRACE_MS, type LaunchOptions, REAL_OPS, SHUTDOWN_BUDGET_MS, type ShutdownOps, type Termination, type TreeOps, launch, killLiveGroups, liveGroups } from '../processLauncher';
import { capture } from '../versionProbe';
import { ownedTemp } from './ownedTemp';
import { GONE_WITHIN_MS, SKIP, alive, goneWithin, pidPrinted, reap } from './treeHelpers';

/**
 * A termination is AWAITABLE, a refusal is a VALUE, a member that left the group is reached, and a host that goes away takes its children.
 *
 * <p>Real processes, like `processLauncherTree.test.ts`, and the same standard: what is asserted is what the kernel still has the moment the
 * launcher's answer arrives — `alive(pid)` is read ONCE, right after the `await`, never polled. A launcher that answered when the kill was
 * only asked for passes every polled test and fails these.</p>
 */

/** A shell whose `sleep` and itself both ignore SIGTERM (an ignored signal survives `exec`): only SIGKILL ends them. Publishes the sleep's pid. */
const STUBBORN = "trap '' TERM; sleep 300 & echo $! > \"$1.tmp\"; mv \"$1.tmp\" \"$1\"; ";

/** The pid the fixture published, read back — and a failure that names the missing file when it never did. */
function published(file: string): number {
  assert.ok(existsSync(file), 'the fixture is wrong: the shell never published the descendant\'s pid');

  return Number(readFileSync(file, 'utf8'));
}

test('a capture that TIMES OUT is answered only when the tree is gone: a SIGTERM-ignoring grandchild is dead the moment the answer arrives', { skip: SKIP }, async () => {
  const pidFile = join(ownedTemp('coai-await-timeout'), 'grandchild.pid');
  let grandchild = 0;
  try {
    const began = Date.now();
    const read = await capture('sh', ['-c', `${STUBBORN}wait`, 'sh', pidFile], false, 1_500);
    const took = Date.now() - began;
    grandchild = published(pidFile);

    assert.equal(read.ended, 'timeout');
    assert.equal(alive(grandchild), false, `the read was answered while its descendant ${grandchild} still ran — the kill was asked for, not done`);
    assert.ok(took >= 1_500 + KILL_GRACE_MS - 200, `the answer came after ${took} ms: it did not wait out the grace the descendant needed`);
    assert.equal(read.killFailure, undefined, 'a clean tree kill carried a failure');
  } finally {
    reap(grandchild);
  }
});

// ---------- a member that left the group ----------

/** The kernel's process group of a pid, from field 5 of its stat; `0` where there is none. */
function groupOf(pid: number): number {
  try {
    const stat = readFileSync(`/proc/${pid}/stat`, 'utf8');

    return Number(stat.slice(stat.lastIndexOf(')') + 2).split(' ')[2]);
  } catch {
    return 0;
  }
}

/** Polls until the pid leads a group of its own, up to three seconds. */
async function leftTheGroup(pid: number): Promise<boolean> {
  for (let waited = 0; waited < 3_000; waited += 25) {
    if (groupOf(pid) === pid) {
      return true;
    }
    await wait(25);
  }

  return false;
}

const SETSID = process.platform === 'linux' ? false : 'only Linux has a /proc to walk the parent chain through; elsewhere the group alone is signalled (module_extension.md, the stated limit)';

test('a grandchild that called setsid, and so LEFT the group, is killed too', { skip: SETSID }, async () => {
  const child = launch('sh', ['-c', 'setsid sleep 300 & echo $!; wait']);
  let member = 0;
  try {
    member = await pidPrinted(child, 'the shell that started a setsid sleep');
    // `$!` is printed BEFORE the new process has called setsid(): wait until it has, or the fixture is a member that never left.
    assert.ok(await leftTheGroup(member), 'the fixture is wrong: the member did not leave the group');
    assert.notEqual(groupOf(member), child.pid, 'the fixture is wrong: the member is still in the group');

    const end = await child.terminate();

    assert.deepEqual(end, { clean: true });
    assert.equal(alive(member), false, `the member ${member} that left the group by setsid survived the tree kill`);
  } finally {
    reap(member, child.pid);
  }
});

test('a process that exits with children still running takes them with it (the process\'s own exit)', { skip: SKIP }, async () => {
  // The extension host's own end has no deactivate to run. The launcher's `exit` hook is what is left, and it can only be seen from outside:
  // a node process launches a shell with a `sleep`, prints the sleep's pid and exits at once.
  const script = `const { launch } = require(${JSON.stringify(require.resolve('../processLauncher'))});`
    + "const child = launch('sh', ['-c', 'sleep 300 & echo $!; wait']);"
    + 'child.onLine((line) => { console.log(line); process.exit(0); });';
  const ran = spawnSync(process.execPath, ['-e', script], { encoding: 'utf8', timeout: 30_000 });
  const grandchild = Number(ran.stdout.trim());
  try {
    assert.ok(grandchild > 0, `the fixture is wrong: the host printed no pid (status ${String(ran.status)}, stderr ${ran.stderr})`);
    assert.ok(await goneWithin(grandchild, GONE_WITHIN_MS), `the descendant ${grandchild} outlived the process that launched it`);
  } finally {
    reap(grandchild);
  }
});

// ---------- a child that has closed is never signalled again (3, 12) ----------

/** Real signals, recorded: what the tree termination sends, as the launcher's own seam sees it. */
function recording(): { readonly ops: TreeOps; readonly sent: Array<[number, NodeJS.Signals | 0]> } {
  const sent: Array<[number, NodeJS.Signals | 0]> = [];

  return { sent, ops: { ...REAL_OPS, send: (target, signal) => { sent.push([target, signal]); return process.kill(target, signal); } } };
}

test('terminate() and kill() AFTER the child has closed send nothing: its pid may already be somebody else\'s', { skip: SKIP }, async () => {
  const seen = recording();
  const child = launch(process.execPath, ['-e', ''], { treeOps: seen.ops });
  await new Promise<void>((resolve) => child.onExit(() => resolve()));

  const end = await child.terminate();
  child.kill();

  assert.deepEqual(end, { clean: true });
  assert.deepEqual(seen.sent.filter(([, signal]) => signal !== 0), [], 'a signal was aimed at the pid or the group of a child that had already closed');
});

// ---------- the end of a host on Windows (16): written, unit-tested through the seam, not run on Windows ----------

/** Waits until every handle has closed, so that the next test finds no stale entry in the live registry. */
async function closedAll(children: readonly { onExit(listener: (code: number) => void): void }[]): Promise<void> {
  await Promise.all(children.map((child) => new Promise<void>((resolve) => child.onExit(() => resolve()))));
}

/**
 * Waits until the live registry is empty. `terminate()` answers when the KERNEL has no member of the tree left, which can be before the child's `close` event strikes it
 * out of the registry — so a test that ended its child by `terminate()` and did not wait for `close` leaves a stale (dead) entry for the next test. The tests that
 * count or sort what `killLiveGroups` was given read the whole registry, so they start from an empty one; an entry that never goes is a leak, and is named.
 */
async function registryDrained(): Promise<void> {
  const until = Date.now() + 10_000;
  while (liveGroups().length > 0 && Date.now() < until) {
    await wait(10);
  }
  assert.deepEqual(liveGroups(), [], 'a child of an earlier test never closed: the registry these tests read is not empty');
}

/** The shutdown world: a clock the fake taskkill advances, and the calls it received. */
function shutdown(answers: readonly (string | undefined)[], tookMs: number): { readonly ops: ShutdownOps; readonly calls: Array<[number, number]> } {
  const calls: Array<[number, number]> = [];
  let clock = 0;

  return {
    calls,
    ops: {
      platform: () => 'win32',
      tree: REAL_OPS,
      taskkill: (pid, ms) => {
        calls.push([pid, ms]);
        clock += tookMs;

        return answers[calls.length - 1];
      },
      now: () => clock,
    },
  };
}

test('on win32 killLiveGroups ends each registered tree with a bounded synchronous taskkill /t /f — child.kill() is only the fallback for a failure', { skip: SKIP }, async () => {
  await registryDrained();
  const children = [launch('sleep', ['300']), launch('sleep', ['300'])];
  try {
    const world = shutdown([undefined, 'exit code 1'], 10);

    const refused = killLiveGroups(world.ops);

    assert.deepEqual(world.calls.map(([pid]) => pid).sort(), [...liveGroups()].sort(), 'a registered tree was not given a taskkill');
    assert.ok(world.calls.every(([, ms]) => ms > 0 && ms <= SHUTDOWN_BUDGET_MS), 'a taskkill was not bounded');
    assert.deepEqual(refused, [`taskkill /pid ${world.calls[1]?.[0]} /t /f: exit code 1`], 'a failed taskkill was not reported');
    assert.ok(await goneWithin(world.calls[1]?.[0] ?? 0, 5_000), 'the child whose taskkill failed was not ended alone as the fallback');
    assert.ok(alive(world.calls[0]?.[0] ?? 0), 'a tree whose taskkill SUCCEEDED was also ended by child.kill(): the shell would be killed and the tree left');
  } finally {
    reap(...children.map((child) => child.pid));
    await closedAll(children);
  }
});

// ---------- win32: every ending is the tree's (6, 9) — written, unit-tested through the seam, not run on Windows ----------

/** A launch that believes it is on Windows: the real child is a POSIX `sleep`, the `taskkill` is a recording fake. */
function onWindows(answer: Termination): { readonly options: LaunchOptions; readonly taskkilled: number[]; readonly signals: Array<[number, NodeJS.Signals | 0]> } {
  const taskkilled: number[] = [];
  const seen = recording();

  return {
    taskkilled,
    signals: seen.sent,
    options: { treeOps: seen.ops, endOps: { platform: () => 'win32', taskkill: (pid) => { taskkilled.push(pid); return Promise.resolve(answer); } } },
  };
}

test('on win32 a direct executable with no shell and no killTree is ended with the awaited taskkill /t /f too, and no POSIX signal is sent (6, 9)', { skip: SKIP }, async () => {
  const win = onWindows(CLEAN);
  const child = launch('sleep', ['300'], win.options);
  try {
    const end = await child.terminate();

    assert.deepEqual(end, { clean: true });
    assert.deepEqual(win.taskkilled, [child.pid], 'a timeout or cancel of a direct executable was `child.kill()` only: its children would outlive it');
    assert.deepEqual(win.signals, [], 'the POSIX road was taken on a platform that is win32');
  } finally {
    reap(child.pid);
  }
});

// ---------- taskkill: exit 128 is the ROOT being gone, not the tree (2, 6) ----------
