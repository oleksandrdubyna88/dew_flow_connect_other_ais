import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import {
  CONFIRM_MS, KILL_GRACE_MS, type TreeOps, endVerifiedTree, killTreesNow, signalReach, terminateTree,
} from '../processTermination';
import { type AsyncProcSource, type ProcEntry, type ProcSource, ProcReadError, parseStat, snapshotAsync } from '../processTree';

/**
 * The decisions of a tree termination, against a FAKE world: a clock that only moves when somebody sleeps, a `/proc` that is a map and
 * a `kill` that records. What the kernel really does with the signals is `processLauncherAwaited.test.ts`'s job, on real processes.
 * Here each branch that no real process can be made to take on demand — a refused signal, a member that survives SIGKILL, the order
 * of the signals — is a plain value.
 */

const entry = (pid: number, ppid: number, pgid: number, state = 'S', start = pid * 10): ProcEntry => ({ pid, ppid, pgid, state, start });

/** The start tick `entry(100, …)` gets by default: the one a caller verified. */
const LEADER_START = 1000;

const table = (...entries: ProcEntry[]): ReadonlyMap<number, ProcEntry> => new Map(entries.map((one) => [one.pid, one]));

interface World {
  readonly ops: TreeOps;
  readonly sent: Array<[number, NodeJS.Signals | 0]>;
  /** How many times the WHOLE table was read, and how long each pause asked for. */
  readonly tableReads: () => number;
  /** How many of those reads were the synchronous `snapshot` (the exit path's) and how many the awaited one. */
  readonly syncReads: () => number;
  readonly pauses: number[];
  /** Every pid whose own entry was read. */
  readonly entryPids: number[];
  now(): number;
}

/**
 * A world where `reacts` decides, for each signal sent, which processes are gone afterwards (by pid), starting from `start`.
 * `refuse` makes a target throw that errno.
 */
function world(start: ProcEntry[], reacts: (signal: NodeJS.Signals | 0, target: number) => readonly number[], refuse: Record<number, string> = {}): World {
  let alive = [...start];
  let clock = 0;
  let reads = 0;
  let sync = 0;
  const sent: Array<[number, NodeJS.Signals | 0]> = [];
  const pauses: number[] = [];
  const entryPids: number[] = [];

  return {
    sent,
    pauses,
    entryPids,
    tableReads: () => reads,
    syncReads: () => sync,
    now: () => clock,
    ops: {
      send: (target, signal) => {
        sent.push([target, signal]);
        const errno = refuse[target];
        if (errno !== undefined) {
          throw Object.assign(new Error(`kill ${errno}`), { code: errno });
        }
        if (signal === 0) {
          // A probe, as the kernel answers it: a group with a member (a zombie is one) is there; an empty group is ESRCH.
          if (target < 0 && !alive.some((one) => one.pgid === -target)) {
            throw Object.assign(new Error('kill ESRCH'), { code: 'ESRCH' });
          }

          return true;
        }
        const gone = reacts(signal, target);
        alive = alive.filter((one) => !gone.includes(one.pid));

        return true;
      },
      snapshot: () => {
        reads += 1;
        sync += 1;

        return table(...alive);
      },
      snapshotAsync: () => {
        reads += 1;

        return Promise.resolve(table(...alive));
      },
      entry: (pid) => {
        entryPids.push(pid);

        return alive.find((one) => one.pid === pid);
      },
      pause: (ms) => {
        pauses.push(ms);
        clock += ms;

        return Promise.resolve();
      },
      now: () => clock,
    },
  };
}

test('a tree that SURVIVES SIGKILL is answered as not clean, naming what still runs — never as ended', async () => {
  const w = world([entry(100, 1, 100), entry(101, 100, 100)], () => []);

  const end = await terminateTree(100, () => undefined, w.ops);

  assert.equal(end.clean, false);
  assert.match(end.clean ? '' : end.failed, /still running .* after SIGKILL/u);
  assert.ok(w.now() >= KILL_GRACE_MS + CONFIRM_MS, 'the answer did not wait for the confirmation it describes');
});

test('a refused group signal is a typed failure, with the child ended alone as the fallback — and that is NOT a clean tree kill', async () => {
  // The group refuses (EPERM); the tree is gone afterwards all the same, because the fallback ended the child and nothing else ran.
  const refused = world([entry(100, 1, 100)], (signal, target) => (target === 100 && signal === 'SIGKILL' ? [100] : []), { [-100]: 'EPERM' });
  let fellBack = 0;

  const end = await terminateTree(100, () => {
    fellBack += 1;
    refused.ops.send(100, 'SIGKILL'); // what child.kill() does to the lone child, in this world
  }, refused.ops);

  assert.equal(fellBack, 1, 'the fallback must run once for a refused group signal');
  assert.equal(end.clean, false, 'a child ended by the fallback was reported as a clean tree kill');
  assert.match(end.clean ? '' : end.failed, /EPERM/u, 'the refusal lost its detail');
});

test('a member that left the group and survives is why the answer waits: the group alone being empty is not "gone"', async () => {
  const w = world(
    [entry(100, 1, 100), entry(102, 100, 102)],
    (signal, target) => (target === -100 ? [100] : target === 102 && signal === 'SIGKILL' ? [102] : []),
  );

  const end = await terminateTree(100, () => undefined, w.ops);

  assert.deepEqual(end, { clean: true });
  assert.ok(w.sent.some(([target, signal]) => target === 102 && signal === 'SIGKILL'), 'the setsid member was never forced');
  assert.ok(w.now() >= KILL_GRACE_MS, 'the answer came while the setsid member still ran');
});

test('without a /proc the group probe is all there is: the termination waits on `kill(-pgid, 0)` instead', async () => {
  let probes = 0;
  const ops: TreeOps = {
    send: (target, signal) => {
      if (signal === 0 && target < 0 && (probes += 1) > 2) {
        throw Object.assign(new Error('kill ESRCH'), { code: 'ESRCH' });
      }

      return true;
    },
    snapshot: () => undefined,
    snapshotAsync: () => Promise.resolve(undefined),
    entry: () => undefined,
    pause: () => Promise.resolve(),
    now: () => 0,
  };

  assert.deepEqual(await terminateTree(100, () => undefined, ops), { clean: true });
  assert.ok(probes > 2, 'the group was never probed');
});

// ---------- the /proc reader ----------

test('a stat line is parsed from the LAST ")": a name with spaces and brackets does not shift the fields', () => {
  const line = '4242 (we (are) here) S 4000 4242 4242 0 -1 4194304 100 0 0 0 1 2 0 0 20 0 1 0 123456 1000 10 18446744073709551615';

  assert.deepEqual(parseStat(4242, line), { pid: 4242, ppid: 4000, pgid: 4242, state: 'S', start: 123456 });
  assert.equal(parseStat(1, 'not a stat line'), undefined, 'text that is no stat line became an entry');
});

// ---------- one snapshot for every live child (7) ----------

test('killTreesNow reads the process table ONCE for all the trees, and not at all when there are none', () => {
  const w = world([entry(100, 1, 100), entry(102, 100, 102), entry(200, 1, 200), entry(202, 200, 202), entry(300, 1, 300)], () => []);

  const refused = killTreesNow([100, 200, 300], w.ops);

  assert.deepEqual(refused, []);
  assert.equal(w.tableReads(), 1, 'a table read per live child: the shutdown path scaled with the number of children');
  assert.deepEqual(w.sent, [[-100, 'SIGKILL'], [102, 'SIGKILL'], [-200, 'SIGKILL'], [202, 'SIGKILL'], [-300, 'SIGKILL']]);
  assert.deepEqual(killTreesNow([], w.ops), []);
  assert.equal(w.tableReads(), 1, 'the table was read for no child at all');
});

// ---------- a read that failed is reported (10) ----------

/** A `/proc` whose reads fail with `code`, for `failing` names; the others answer. */
function procWith(failing: Record<string, string>): ProcSource {
  const lines: Record<string, string> = {
    1: '1 (init) S 0 1 1 0 -1 0 0 0 0 0 0 0 0 0 20 0 1 0 5 0 0 0',
    2: '2 (x) S 1 2 2 0 -1 0 0 0 0 0 0 0 0 0 20 0 1 0 6 0 0 0',
  };

  return {
    names: () => ['1', '2', '3'],
    stat: (name) => {
      const code = failing[name];
      if (code !== undefined) {
        throw Object.assign(new Error(`${code}: stat`), { code });
      }

      return lines[name] ?? '';
    },
  };
}

test('the same read stands before SIGKILL in killTreesNow, and a member that cannot be checked is reported and left alone', () => {
  const w = world([entry(100, 1, 100), entry(102, 100, 102), entry(103, 100, 103)], () => []);
  const ops: TreeOps = {
    ...w.ops,
    entry: (pid) => {
      if (pid === 102) {
        return entry(102, 1, 102, 'S', 999);
      }
      throw new ProcReadError(`/proc/${pid}/stat could not be read`, new Error('EACCES'));
    },
  };

  const refused = killTreesNow([100], ops);

  assert.deepEqual(w.sent, [[-100, 'SIGKILL']], 'a pid was signalled that could not be shown to be the process that was seen');
  assert.equal(refused.length, 1);
  assert.match(refused[0] ?? '', /process 103 could not be checked.*not signalled/u);
});

test('a pid REUSED between the verified read and the signal is not signalled, and neither are its group or its descendants (8)', () => {
  // The caller verified start 1000; the stranger that holds pid 100 now started at 999.
  const w = world([entry(100, 1, 100), entry(102, 100, 102)], () => []);
  const ops: TreeOps = { ...w.ops, entry: (pid) => (pid === 100 ? entry(100, 1, 100, 'S', 999) : w.ops.entry(pid)) };

  assert.throws(() => endVerifiedTree(100, LEADER_START, ops), { code: 'ESRCH' });
  assert.deepEqual(w.sent, [], 'a signal reached a process that was not the one verified, or its group, or a descendant');
});

/** The same `/proc` as {@link procWith}, read asynchronously; `inFlight` is the most stats that were being read at once. */
function asyncProcWith(failing: Record<string, string>, names: readonly string[] = ['1', '2', '3']): { readonly source: AsyncProcSource; readonly inFlight: () => number } {
  const sync = procWith(failing);
  let now = 0;
  let most = 0;

  return {
    inFlight: () => most,
    source: {
      names: () => Promise.resolve(names),
      stat: async (name) => {
        now += 1;
        most = Math.max(most, now);
        await Promise.resolve();
        now -= 1;

        return sync.stat(names.includes(name) && Number(name) > 3 ? '1' : name);
      },
    },
  };
}

test('the async snapshot reads the same table as the sync one: a vanished process is skipped, any other failed read is thrown (3, 11)', async () => {
  assert.deepEqual([...await snapshotAsync(asyncProcWith({ 3: 'ENOENT' }).source)].map(([pid]) => pid), [1, 2]);
  assert.deepEqual([...await snapshotAsync(asyncProcWith({ 3: 'ESRCH' }).source)].map(([pid]) => pid), [1, 2]);
  for (const code of ['EACCES', 'EIO', 'EMFILE']) {
    await assert.rejects(snapshotAsync(asyncProcWith({ 2: code }).source), (reason: unknown) => reason instanceof ProcReadError && reason.message.includes('/proc/2/stat') && reason.message.includes(code), code);
  }
  await assert.rejects(snapshotAsync({ names: () => Promise.reject(Object.assign(new Error('EACCES: listing'), { code: 'EACCES' })), stat: () => Promise.resolve('') }), ProcReadError);
  assert.equal((await snapshotAsync({ names: () => Promise.reject(Object.assign(new Error('ENOENT'), { code: 'ENOENT' })), stat: () => Promise.resolve('') })).size, 0, 'no /proc is an empty table');
  await assert.rejects(snapshotAsync({ names: () => Promise.resolve(['4']), stat: () => Promise.resolve('garbled text without a close bracket') }), /could not be parsed/u);
});

// ---------- the third review round of #1105 (2026-12-12) ----------

test('a pid that is no pid is never aimed at: 0 and -0 are the caller\'s own group (1)', () => {
  const w = world([entry(100, 1, 100)], () => []);

  for (const bad of [0, -0, -5, 1.5, Number.NaN]) {
    const refused = endVerifiedTree(bad, LEADER_START, w.ops);

    assert.equal(refused.length, 1, `${bad} was accepted`);
    assert.match(refused[0] ?? '', /is not a process id/u);
  }
  assert.deepEqual(w.sent, [], 'a signal was sent for a pid that is no pid');
  assert.deepEqual(signalReach({ pgid: 0, outside: [], grouped: [] }, 'SIGKILL', w.ops), ['no process id to signal']);
  assert.deepEqual(w.sent, []);
});
