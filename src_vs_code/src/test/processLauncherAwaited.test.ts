import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { type SpawnOptions, type spawn, spawnSync } from 'node:child_process';
import { EventEmitter } from 'node:events';
import { existsSync, readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import test, { mock } from 'node:test';
import { setTimeout as wait } from 'node:timers/promises';
import { GROUP_WATCH_MS, ROOT_GONE_WAIT_MS } from '../processClosed';
import { CLEAN, KILL_GRACE_MS, type LaunchOptions, REAL_OPS, SHUTDOWN_BUDGET_MS, type ShutdownOps, type Termination, type TreeOps, launch, killLiveGroups, liveGroups, spawnTaskkill, taskkillSyncAnswer } from '../processLauncher';
import { capture } from '../versionProbe';
import { ownedTemp } from './ownedTemp';
import { GONE_WITHIN_MS, SKIP, alive, goneWithin, pidPrinted, reap, reapWith } from './treeHelpers';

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

test('a capture that is CANCELLED is answered only when the tree is gone', { skip: SKIP }, async () => {
  const pidFile = join(ownedTemp('coai-await-stop'), 'grandchild.pid');
  let grandchild = 0;
  try {
    const read = await capture('sh', ['-c', `${STUBBORN}wait`, 'sh', pidFile], false, 60_000, () => existsSync(pidFile));
    grandchild = published(pidFile);

    assert.equal(read.ended, 'stopped');
    assert.equal(alive(grandchild), false, `the cancelled read was answered while its descendant ${grandchild} still ran`);
  } finally {
    reap(grandchild);
  }
});

test('a capture that passes its OUTPUT CAP is answered only when the tree is gone', { skip: SKIP }, async () => {
  const pidFile = join(ownedTemp('coai-await-cap'), 'grandchild.pid');
  let grandchild = 0;
  try {
    const read = await capture(
      'sh', ['-c', `${STUBBORN}while :; do echo xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx; sleep 0.05; done`, 'sh', pidFile],
      false, 30_000, undefined, undefined, '', { maxStdoutBytes: 200 });
    grandchild = published(pidFile);

    assert.equal(read.ended, 'capped');
    assert.equal(alive(grandchild), false, `the capped read was answered while its descendant ${grandchild} still ran`);
  } finally {
    reap(grandchild);
  }
});

test('terminate() answers clean only when the tree is gone, after the grace a SIGTERM-ignoring member needed — and is one promise', { skip: SKIP }, async () => {
  const child = launch('sh', ['-c', "trap '' TERM; sleep 300 & echo $!; wait"]);
  let grandchild = 0;
  try {
    grandchild = await pidPrinted(child, 'the shell that ignores SIGTERM');
    const began = Date.now();

    const first = child.terminate();
    const second = child.terminate();
    const end = await first;
    const took = Date.now() - began;

    assert.strictEqual(first, second, 'a second terminate() started a second ending');
    assert.deepEqual(end, { clean: true });
    assert.equal(alive(grandchild), false, 'terminate() answered while the descendant still ran');
    assert.ok(took >= KILL_GRACE_MS - 100, `terminate() answered after ${took} ms, inside the grace`);
  } finally {
    reap(grandchild, child.pid);
  }
});

test('a tree that obeys SIGTERM is answered in a moment, not after the grace', { skip: SKIP }, async () => {
  // The shell REAPS its sleep before it exits (the trap kills it and waits for it): a descendant left a zombie, on a host with no reaping init, keeps
  // the group probe answering "a member is there" and would make this a test of the host's init, not of the launcher.
  const child = launch('sh', ['-c', "trap 'kill $p; wait $p; exit 0' TERM; sleep 300 & p=$!; echo $p; wait"]);
  let grandchild = 0;
  try {
    grandchild = await pidPrinted(child, 'the obedient shell');
    const began = Date.now();

    const end = await child.terminate();

    assert.deepEqual(end, { clean: true });
    assert.ok(Date.now() - began < KILL_GRACE_MS, 'a tree that obeyed was waited on for the whole grace');
    assert.equal(alive(grandchild), false);
  } finally {
    reap(grandchild, child.pid);
  }
});

// ---------- a refusal is a value ----------

test('a REFUSED group signal reaches the caller as killFailure, with the detail kept in the tail — and the tree is still ended', { skip: SKIP }, async () => {
  // The kernel will not hand a test a group it may not signal, so the refusal is made: the SIGTERM to the group throws EPERM, as it does for
  // a group with a member of another user. Every other signal is the real one, so the forced end still reaches what the fallback left.
  const pidFile = join(ownedTemp('coai-await-eperm'), 'grandchild.pid');
  const real = process.kill.bind(process);
  const refusing = mock.method(process, 'kill', (target: number, signal?: string | number) => {
    if (target < 0 && signal === 'SIGTERM') {
      throw Object.assign(new Error('kill EPERM'), { code: 'EPERM' });
    }

    return real(target, signal);
  });
  let grandchild = 0;
  try {
    const read = await capture('sh', ['-c', 'sleep 300 & echo $! > "$1.tmp"; mv "$1.tmp" "$1"; wait', 'sh', pidFile], false, 800, undefined, undefined, '', {});
    grandchild = published(pidFile);

    assert.equal(read.ended, 'timeout');
    assert.match(read.killFailure ?? '', /EPERM/u, 'the refusal never reached the caller as a value');
    assert.match(read.stderrTail ?? '', /tree kill failed: .*EPERM/u, 'the diagnostic detail was dropped from the tail');
    assert.equal(alive(grandchild), false, 'a refused SIGTERM left the tree running: the forced end never reached it');
  } finally {
    refusing.mock.restore();
    reap(grandchild);
  }
});

test('a clean kill carries no killFailure, and a read that ended on its own never has one', { skip: SKIP }, async () => {
  const done = await capture(process.execPath, ['-e', 'process.stdout.write("ok")'], false, 10_000, undefined, undefined, '', {});

  assert.equal(done.killFailure, undefined);
  assert.equal(done.ended, undefined);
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

test('a setsid member two levels down is found, and a capture that times out takes it too', { skip: SETSID }, async () => {
  const pidFile = join(ownedTemp('coai-await-setsid'), 'member.pid');
  let member = 0;
  try {
    const script = 'sh -c \'setsid sleep 300 & echo $! > "$0.tmp"; mv "$0.tmp" "$0"; wait\' "$1"; true';
    const read = await capture('sh', ['-c', script, 'sh', pidFile], false, 1_500);
    member = published(pidFile);

    assert.equal(read.ended, 'timeout');
    assert.equal(alive(member), false, `the member ${member}, a grandchild's child that left the group, survived the timeout`);
  } finally {
    reap(member);
  }
});

// ---------- the host goes away ----------

test('a launched child is registered while it runs and struck out when it closes', { skip: SKIP }, async () => {
  const child = launch('sh', ['-c', 'echo $$; wait']);
  try {
    const pid = await pidPrinted(child, 'the registered shell');
    assert.ok(liveGroups().includes(pid), 'a running child was not in the registry');
    assert.equal(pid, child.pid);

    child.kill();
    await new Promise<void>((resolve) => child.onExit(() => resolve()));

    assert.ok(!liveGroups().includes(pid), 'a closed child stayed in the registry');
  } finally {
    reap(child.pid);
  }
});

test('killLiveGroups ends every live child and its descendants, at once and without waiting', { skip: SKIP }, async () => {
  const child = launch('sh', ['-c', 'sleep 300 & echo $!; wait']);
  let grandchild = 0;
  try {
    grandchild = await pidPrinted(child, 'the shell the host is about to lose');

    const refused = killLiveGroups();

    assert.deepEqual(refused, []);
    assert.ok(await goneWithin(grandchild, GONE_WITHIN_MS), `the descendant ${grandchild} survived killLiveGroups`);
    await new Promise<void>((resolve) => child.onExit(() => resolve()));
    assert.ok(!liveGroups().includes(child.pid), 'the killed child stayed in the registry');
  } finally {
    reap(grandchild, child.pid);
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

test('and the same handle, still running, IS signalled — so the silence above is the closed flag and not a seam that sends nothing', { skip: SKIP }, async () => {
  const seen = recording();
  const child = launch('sleep', ['300'], { treeOps: seen.ops });
  try {
    const end = await child.terminate();

    assert.deepEqual(end, { clean: true });
    assert.ok(seen.sent.some(([target, signal]) => target === -child.pid && signal === 'SIGTERM'), 'a running child was never sent SIGTERM through the seam');
  } finally {
    reap(child.pid);
    await closedAll([child]);
  }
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

test('on win32 the synchronous taskkills share ONE budget: a closing host is never held longer, and a tree left out is reported', { skip: SKIP }, async () => {
  await registryDrained();
  const children = [launch('sleep', ['300']), launch('sleep', ['300']), launch('sleep', ['300'])];
  try {
    const world = shutdown([], SHUTDOWN_BUDGET_MS / 2 + 1);

    const refused = killLiveGroups(world.ops);

    assert.equal(world.calls.length, 2, 'a third taskkill was started after the budget was spent');
    assert.equal(refused.filter((one) => one.includes('skipped')).length, 1, 'the tree that was left out was not reported');
    assert.ok(world.calls.every(([, ms]) => ms <= SHUTDOWN_BUDGET_MS / 2 + 1), 'a taskkill was allowed more than what was left');
  } finally {
    reap(...children.map((child) => child.pid));
    await closedAll(children);
  }
});

test('killLiveGroups off win32 reads the process table once for every live child', { skip: SKIP }, async () => {
  await registryDrained();
  const children = [launch('sleep', ['300']), launch('sleep', ['300']), launch('sleep', ['300'])];
  let reads = 0;
  try {
    const refused = killLiveGroups({ platform: () => 'linux', tree: { ...REAL_OPS, snapshot: () => { reads += 1; return REAL_OPS.snapshot(); } }, taskkill: () => 'must not run', now: () => 0 });

    assert.deepEqual(refused, []);
    assert.equal(reads, 1, 'the table was read once per live child');
    for (const child of children) {
      assert.ok(await goneWithin(child.pid, GONE_WITHIN_MS), `child ${child.pid} survived killLiveGroups`);
    }
  } finally {
    reap(...children.map((child) => child.pid));
    await closedAll(children);
  }
});

// ---------- the awaited taskkill clears its timer (5) ----------

test('spawnTaskkill clears its five-second timer when it settles, whichever way it settles', { skip: process.platform === 'win32' ? 'on Windows this would run the real taskkill' : false }, async () => {
  const cleared: unknown[] = [];
  const real = globalThis.clearTimeout;
  const spy = mock.method(globalThis, 'clearTimeout', (handle?: Parameters<typeof clearTimeout>[0]) => {
    cleared.push(handle);
    real(handle);
  });
  try {
    // Off Windows there is no taskkill.exe: the spawn answers 'error', which is one of the ways out.
    const end = await spawnTaskkill(2_147_483_000);

    assert.ok(typeof end === 'object' && !end.clean);
    assert.match(end.clean ? '' : end.failed, /^taskkill: /u);
    assert.ok(cleared.some((handle) => typeof handle === 'object' && handle !== null), 'the timeout was left pending after the taskkill answered');
  } finally {
    spy.mock.restore();
  }
});

// ---------- the second review round of #1105 (2026-12-11) ----------

test('spawnTaskkill starts taskkill with stdio ignored: nobody drains a pipe, and an undrained one can hold taskkill on a big tree (1)', async () => {
  const seen: SpawnOptions[] = [];
  const fake = ((_file: string, _args: readonly string[], options: SpawnOptions) => {
    seen.push(options);
    const child = Object.assign(new EventEmitter(), { unref: () => child });
    queueMicrotask(() => child.emit('close', 0));

    return child;
  }) as unknown as typeof spawn;

  const end = await spawnTaskkill(1234, fake);

  assert.deepEqual(end, { clean: true });
  assert.equal(seen.length, 1);
  assert.equal(seen[0]?.stdio, 'ignore', 'taskkill was left with pipes nobody reads');
});

/** The registry key the launcher keeps its live children under, so a test can read what two copies of the module share. */
const LIVE_SLOT = Symbol.for('coai.liveChildren');

test('two copies of the launcher module (two bundles) share ONE registry and ONE exit hook: either copy ends every live tree (0)', { skip: SKIP }, async () => {
  delete (globalThis as { [LIVE_SLOT]?: unknown })[LIVE_SLOT];
  const load = createRequire(__filename);
  const path = load.resolve('../processLauncher');
  const first = load(path) as typeof import('../processLauncher');
  delete load.cache[path];
  const second = load(path) as typeof import('../processLauncher');
  assert.notEqual(first.launch, second.launch, 'the fixture is wrong: both names are the same module instance');
  const hooks = process.listenerCount('exit');
  const one = first.launch('sleep', ['300']);
  const other = second.launch('sleep', ['300']);
  try {
    assert.equal(process.listenerCount('exit'), hooks + 1, 'each copy hooked the process exit for itself');
    assert.deepEqual([...first.liveGroups()].sort(), [one.pid, other.pid].sort(), 'the first copy does not see the second copy\'s child');
    assert.deepEqual([...second.liveGroups()].sort(), [one.pid, other.pid].sort(), 'the second copy does not see the first copy\'s child');

    assert.deepEqual(first.killLiveGroups(), []);

    assert.ok(await goneWithin(one.pid, GONE_WITHIN_MS), 'the copy that ended them did not end its own child');
    assert.ok(await goneWithin(other.pid, GONE_WITHIN_MS), 'a child of the OTHER copy outlived the shutdown of this one');
  } finally {
    reap(one.pid, other.pid);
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

test('on win32 child.kill() is ONLY the fallback after a taskkill that failed — and the answer is never clean (6, 9)', { skip: SKIP }, async () => {
  const failed = onWindows({ clean: false, failed: 'taskkill: exit code 5' });
  const child = launch('sleep', ['300'], failed.options);
  try {
    const ended = new Promise<void>((resolve) => child.onExit(() => resolve()));

    const end = await child.terminate();
    await ended;

    assert.deepEqual(end, { clean: false, failed: 'taskkill: exit code 5' }, 'a tree kill that failed was reported clean because the child alone was ended');
    assert.equal(alive(child.pid), false, 'the fallback never ended the child');
    assert.match(child.stderrTail(), /tree kill failed: taskkill: exit code 5/u);
  } finally {
    reap(child.pid);
  }
});

test('on win32 a taskkill that succeeded is not followed by child.kill(): the tree is the taskkill\'s, and the pid may already be another process\'s (6, 9)', { skip: SKIP }, async () => {
  const win = onWindows(CLEAN);
  const child = launch('sleep', ['300'], win.options);
  try {
    await child.terminate();

    assert.ok(alive(child.pid), 'child.kill() ran after a successful taskkill (this fake taskkill ended nothing, so the child must still run)');
  } finally {
    reap(child.pid);
  }
});

// ---------- the third review round of #1105 (2026-12-12) ----------

test('the cleanup of a test aims at positive pids only: a fixture that never published its pid (0) is not the runner\'s own group (1)', () => {
  const targets: number[] = [];

  reapWith((target) => { targets.push(target); }, 0, -0, -7, Number.NaN, 2.5, 4242);

  assert.deepEqual(targets, [4242, -4242], 'a target that is 0, -0 or no pid was built — kill(0) is the group of the test runner itself');
  assert.equal(alive(0), false);
});

/** Polls until `ok` holds, up to `ms`. */
async function untilTrue(ok: () => boolean, ms: number): Promise<boolean> {
  for (let waited = 0; waited < ms; waited += 25) {
    if (ok()) {
      return true;
    }
    await wait(25);
  }

  return ok();
}

/** A shell that prints the pid of a descendant with REDIRECTED stdio and exits at once: its `close` fires while the descendant still sleeps in its group. */
const LEAVES_A_DESCENDANT = 'sleep 300 </dev/null >/dev/null 2>&1 & echo $!; exit 0';

test('a leader that closed while a descendant with redirected stdio still runs is NOT written off: terminate() ends the descendant (3)', { skip: SKIP }, async () => {
  const child = launch('sh', ['-c', LEAVES_A_DESCENDANT]);
  let descendant = 0;
  try {
    descendant = await pidPrinted(child, 'the shell that leaves a descendant');
    await new Promise<void>((resolve) => child.onExit(() => resolve()));
    assert.ok(alive(descendant), 'the fixture is wrong: the descendant did not outlive its shell');
    assert.ok(liveGroups().includes(child.pid), 'the group of a closed leader that still has a member was struck out of the registry');

    const end = await child.terminate();

    assert.deepEqual(end, { clean: true });
    assert.equal(alive(descendant), false, 'terminate() answered clean after the leader had closed, and the descendant still ran');
    assert.ok(await untilTrue(() => !liveGroups().includes(child.pid), GROUP_WATCH_MS * 3), 'the emptied group stayed in the registry');
  } finally {
    reap(descendant, child.pid);
  }
});

test('and the end of the host ends that descendant too: killLiveGroups reaches a group whose leader has closed (3)', { skip: SKIP }, async () => {
  const child = launch('sh', ['-c', LEAVES_A_DESCENDANT]);
  let descendant = 0;
  try {
    descendant = await pidPrinted(child, 'the shell that leaves a descendant');
    await new Promise<void>((resolve) => child.onExit(() => resolve()));

    assert.deepEqual(killLiveGroups(), []);

    assert.ok(await goneWithin(descendant, GONE_WITHIN_MS), 'the shutdown left a descendant of a closed leader running');
  } finally {
    reap(descendant, child.pid);
  }
});

test('a leader that closed with its group EMPTY is written off at once: registry struck, nothing signalled (3)', { skip: SKIP }, async () => {
  const seen = recording();
  const child = launch(process.execPath, ['-e', ''], { treeOps: seen.ops });
  await new Promise<void>((resolve) => child.onExit(() => resolve()));

  assert.equal(liveGroups().includes(child.pid), false);
  assert.deepEqual(await child.terminate(), { clean: true });
  assert.deepEqual(seen.sent.filter(([, signal]) => signal !== 0), []);
});

// ---------- taskkill: exit 128 is the ROOT being gone, not the tree (2, 6) ----------

/**
 * Holds the event loop open while `work` is pending. The code under test unrefs its wait timers on purpose (a timer must not keep the extension host alive), so a
 * test that awaits nothing but such a timer — a fake helper that never answers — lets the loop empty and fails with "Promise resolution is still pending but the
 * event loop has already resolved" whenever no other file's handle happens to keep it alive (it passed in the whole suite and failed in CI's order).
 */
async function whileHeld<T>(work: Promise<T>): Promise<T> {
  const hold = setInterval(() => undefined, 1_000);
  try {
    return await work;
  } finally {
    clearInterval(hold);
  }
}

/** A fake `spawn` for `spawnTaskkill`: a helper that closes with `code` (or never closes, when `code` is undefined) and records what was asked of it. */
function fakeTaskkill(code: number | undefined): { readonly start: typeof spawn; readonly killed: () => number } {
  let killed = 0;
  const start = (() => {
    const helper = Object.assign(new EventEmitter(), { unref: () => helper, kill: () => { killed += 1; return true; } });
    if (code !== undefined) {
      queueMicrotask(() => helper.emit('close', code));
    }

    return helper;
  }) as unknown as typeof spawn;

  return { start, killed: () => killed };
}

test('taskkill exit 0 ended the tree; exit 128 is "not found" — the root had gone — and any other code is a failure (2, 6)', async () => {
  assert.deepEqual(await spawnTaskkill(1, fakeTaskkill(0).start), { clean: true });
  assert.equal(await spawnTaskkill(1, fakeTaskkill(128).start), 'not-found');
  assert.deepEqual(await spawnTaskkill(1, fakeTaskkill(5).start), { clean: false, failed: 'taskkill: exit code 5' });
});

test('a taskkill that has not answered is ASKED TO STOP when its wait runs out, and the answer says it failed (20)', async () => {
  const fake = fakeTaskkill(undefined);

  const end = await whileHeld(spawnTaskkill(1, fake.start, 30));

  assert.equal(fake.killed(), 1, 'the helper was left running behind an answer that said it failed');
  assert.ok(typeof end === 'object' && !end.clean);
  assert.match(end.clean ? '' : end.failed, /no answer within 30 ms, so the helper was stopped/u);
});

test('on win32 a taskkill that found no root is clean only when the output pipes close; with a descendant holding them it is NOT clean (2, 6)', { skip: SKIP }, async () => {
  // The root exits at once; its descendant keeps the pipes open, so `close` has not fired when terminate() is called.
  const holding = launch('sh', ['-c', 'sleep 300 & echo $!; exit 0'], { endOps: { platform: () => 'win32', taskkill: () => Promise.resolve('not-found') } });
  let descendant = 0;
  try {
    descendant = await pidPrinted(holding, 'the root that leaves a pipe holder');
    const began = Date.now();

    const end = await whileHeld(holding.terminate());

    assert.equal(end.clean, false, 'a taskkill that found no root was believed to have ended a tree whose descendant holds the pipes');
    assert.match(end.clean ? '' : end.failed, /exit code 128.*output pipes are still open/u);
    assert.ok(Date.now() - began >= ROOT_GONE_WAIT_MS - 100, 'the answer did not wait for the pipes');
  } finally {
    reap(descendant, holding.pid);
  }
  // And the same root with nothing holding the pipes: its close comes, and the answer is clean.
  const alone = launch('sh', ['-c', 'sleep 0.4'], { endOps: { platform: () => 'win32', taskkill: () => Promise.resolve('not-found') } });
  try {
    assert.deepEqual(await whileHeld(alone.terminate()), { clean: true }, 'a root whose pipes closed within the wait was not clean');
  } finally {
    reap(alone.pid);
  }
});

test('the end of a host on win32 reports a taskkill that found no root: the tree of an unclosed child cannot be said to be gone (2)', () => {
  assert.match(taskkillSyncAnswer({ status: 128 }) ?? '', /exit code 128.*descendant of it could not be looked for/u);
  assert.equal(taskkillSyncAnswer({ status: 0 }), undefined);
  assert.equal(taskkillSyncAnswer({ status: 5 }), 'exit code 5');
  assert.equal(taskkillSyncAnswer({ status: null, error: new Error('spawn taskkill ENOENT') }), 'spawn taskkill ENOENT');
});
