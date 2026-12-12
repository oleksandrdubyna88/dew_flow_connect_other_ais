import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test, { mock } from 'node:test';
import {
  CONFIRM_MS, KILL_GRACE_MS, REAL_OPS, type TreeOps, endVerifiedTree, killTreeNow, killTreesNow, reachOf, signalReach, terminateTree,
} from '../processTermination';
import { type AsyncProcSource, type ProcEntry, type ProcSource, ProcReadError, SNAPSHOT_CONCURRENCY, descendantsOf, entryOfPid, parseStat, snapshot, snapshotAsync } from '../processTree';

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

test('a tree that obeys SIGTERM is ended without a SIGKILL, and the answer is clean', async () => {
  const w = world([entry(100, 1, 100), entry(101, 100, 100)], (signal) => (signal === 'SIGTERM' ? [100, 101] : []));

  const end = await terminateTree(100, () => assert.fail('the fallback ran for a signal nobody refused'), w.ops);

  assert.deepEqual(end, { clean: true });
  assert.deepEqual(w.sent.map(([, signal]) => signal).filter((signal) => signal !== 0), ['SIGTERM'], 'a tree that obeyed was forced anyway');
  assert.equal(w.sent[0]?.[0], -100, 'the group, not the lone pid, was signalled');
});

test('a member that ignores SIGTERM gets SIGKILL only after the grace, and the answer comes when it is gone', async () => {
  const w = world([entry(100, 1, 100), entry(101, 100, 100)], (signal) => (signal === 'SIGKILL' ? [100, 101] : []));

  const end = await terminateTree(100, () => undefined, w.ops);

  assert.deepEqual(end, { clean: true });
  assert.deepEqual(w.sent.map(([, signal]) => signal).filter((signal) => signal !== 0), ['SIGTERM', 'SIGKILL']);
  assert.ok(w.now() >= KILL_GRACE_MS, `SIGKILL came after ${w.now()} ms, inside the ${KILL_GRACE_MS} ms grace`);
});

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

test('ESRCH from the group is "nobody left", not a failure', async () => {
  const w = world([], () => [], { [-100]: 'ESRCH' });

  assert.deepEqual(await terminateTree(100, () => assert.fail('no fallback for a group that is gone'), w.ops), { clean: true });
});

test('a member that LEFT the group is found by the parent chain BEFORE the signal, and signalled itself', async () => {
  // 100 leads the group; 101 is its child in the group; 102 is 101's child that called setsid: group 102.
  const w = world(
    [entry(100, 1, 100), entry(101, 100, 100), entry(102, 101, 102)],
    (signal, target) => (signal !== 'SIGTERM' ? [] : target === -100 ? [100, 101] : target === 102 ? [102] : []),
  );

  const end = await terminateTree(100, () => undefined, w.ops);

  assert.deepEqual(end, { clean: true });
  assert.ok(w.sent.some(([target]) => target === 102), 'the member that left the group was never signalled');
  assert.deepEqual(reachOf(100, table(entry(100, 1, 100), entry(101, 100, 100), entry(102, 101, 102))).outside.map((one) => one.pid), [102]);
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

test('a pid that came back as ANOTHER process is not signalled at the forced end', async () => {
  // 102 was seen with start 1020; by the time of SIGKILL a stranger holds pid 102 (start 999): it must be left alone.
  let reborn = false;
  const w = world([entry(100, 1, 100), entry(102, 100, 102)], (signal, target) => (target === -100 && signal === 'SIGKILL' ? [100] : []));
  const real = w.ops.snapshotAsync;
  const realEntry = w.ops.entry;
  const ops: TreeOps = {
    ...w.ops,
    snapshotAsync: async () => {
      const seen = await real() ?? new Map();

      return reborn ? new Map([...seen, [102, entry(102, 1, 102, 'S', 999)]]) : seen;
    },
    entry: (pid) => (reborn && pid === 102 ? entry(102, 1, 102, 'S', 999) : realEntry(pid)),
    pause: async (ms) => {
      reborn = true;
      await w.ops.pause(ms);
    },
  };

  await terminateTree(100, () => undefined, ops);

  assert.ok(!w.sent.some(([target, signal]) => target === 102 && signal === 'SIGKILL'), 'a stranger that reused the pid was killed');
});

test('a group of ZOMBIES is not a tree that still runs: the one full look at the end of the wait says so — no SIGKILL, and clean', async () => {
  const w = world([entry(100, 1, 100, 'Z'), entry(101, 100, 100, 'Z')], () => []);

  assert.deepEqual(await terminateTree(100, () => undefined, w.ops), { clean: true }, 'finished processes awaiting a wait() held the termination');
  assert.deepEqual(w.sent.filter(([, signal]) => signal === 'SIGKILL'), [], 'zombies were forced');
  assert.ok(w.tableReads() <= 3, `the table was read ${w.tableReads()} times for one wait`);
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

test('killTreeNow is SIGKILL to the group and to the members outside it, in one synchronous pass', () => {
  const w = world([entry(100, 1, 100), entry(102, 100, 102)], () => []);

  const refused = killTreeNow(100, w.ops);

  assert.deepEqual(refused, []);
  assert.deepEqual(w.sent, [[-100, 'SIGKILL'], [102, 'SIGKILL']]);
});

test('endVerifiedTree signals the process FIRST and lets its refusal throw, then its group and descendants', () => {
  const w = world([entry(100, 1, 100), entry(102, 100, 102)], () => []);

  endVerifiedTree(100, LEADER_START, w.ops);

  assert.deepEqual(w.sent, [[100, 'SIGKILL'], [-100, 'SIGKILL'], [102, 'SIGKILL']], 'the leader must be first: its ESRCH or EPERM is the caller\'s answer');
  const refused = world([entry(100, 1, 100)], () => [], { [100]: 'ESRCH' });
  assert.throws(() => endVerifiedTree(100, LEADER_START, refused.ops), { code: 'ESRCH' }, 'the refusal of the leader is still thrown as process.kill throws it');
});

test('signalReach reports every refusal, and only refusals', () => {
  const w = world([entry(102, 100, 102)], () => [], { [-100]: 'EPERM', [102]: 'ESRCH' });

  const failures = signalReach({ pgid: 100, outside: [entry(102, 100, 102)], grouped: [] }, 'SIGTERM', w.ops);

  assert.deepEqual(failures, ['kill EPERM']);
});

// ---------- the /proc reader ----------

test('a stat line is parsed from the LAST ")": a name with spaces and brackets does not shift the fields', () => {
  const line = '4242 (we (are) here) S 4000 4242 4242 0 -1 4194304 100 0 0 0 1 2 0 0 20 0 1 0 123456 1000 10 18446744073709551615';

  assert.deepEqual(parseStat(4242, line), { pid: 4242, ppid: 4000, pgid: 4242, state: 'S', start: 123456 });
  assert.equal(parseStat(1, 'not a stat line'), undefined, 'text that is no stat line became an entry');
});

test('the snapshot skips a process that exited while the listing was read, and a non-numeric name, and answers empty without a /proc', () => {
  const lines: Record<string, string> = {
    1: '1 (init) S 0 1 1 0 -1 0 0 0 0 0 0 0 0 0 20 0 1 0 5 0 0 0',
    2: '2 (x) S 1 2 2 0 -1 0 0 0 0 0 0 0 0 0 20 0 1 0 6 0 0 0',
  };
  const source: ProcSource = {
    names: () => ['1', 'self', '2', '3'],
    stat: (name) => {
      const text = lines[name];
      if (text === undefined) {
        throw Object.assign(new Error('ENOENT'), { code: 'ENOENT' });
      }

      return text;
    },
  };

  assert.deepEqual([...snapshot(source).keys()], [1, 2]);
  assert.equal(snapshot({ names: () => { throw Object.assign(new Error('ENOENT'), { code: 'ENOENT' }); }, stat: () => '' }).size, 0);
});

test('descendants are walked transitively, children before their children, and the root is not one of them', () => {
  const all = table(entry(1, 0, 1), entry(10, 1, 10), entry(11, 10, 10), entry(12, 11, 12), entry(20, 1, 20));

  assert.deepEqual(descendantsOf(10, all).map((one) => one.pid), [11, 12]);
  assert.deepEqual(descendantsOf(99, all), []);
});

// ---------- the walk cannot loop (4) ----------

test('a parent cycle in a table that was not read atomically cannot make the walk loop', () => {
  // A pid reused between two reads: 10 names 11 as its parent while 11 names 10 — a snapshot is not atomic. The walk visits each pid once.
  const cyclic = table(entry(10, 11, 10), entry(11, 10, 10), entry(12, 11, 12));

  assert.deepEqual(descendantsOf(10, cyclic).map((one) => one.pid), [11, 12]);
  assert.deepEqual(descendantsOf(12, cyclic).map((one) => one.pid), [], 'a leaf of a cyclic table has no descendants');
  assert.deepEqual(descendantsOf(11, table(entry(11, 11, 11), entry(13, 11, 11))).map((one) => one.pid), [13], 'a process that names ITSELF as its parent is not its own child');
});

// ---------- the wait does not read the whole table every poll (6, 17) ----------

test('waiting for a tree that will not go backs the poll off from 20 to 200 ms and reads the table a handful of times, not once per poll', async () => {
  const w = world([entry(100, 1, 100), entry(101, 100, 100), entry(102, 101, 102)], () => []);

  const end = await terminateTree(100, () => undefined, w.ops);

  assert.equal(end.clean, false);
  assert.deepEqual(w.pauses.slice(0, 6), [20, 40, 80, 160, 200, 200], 'the poll did not double from 20 ms up to 200 ms');
  assert.ok(Math.max(...w.pauses) <= 200, 'the poll slowed past 200 ms');
  assert.ok(w.pauses.length < 40, `${w.pauses.length} polls for ${KILL_GRACE_MS + CONFIRM_MS} ms: a flat 20 ms poll would be 175`);
  assert.ok(w.tableReads() <= 4, `the whole table was read ${w.tableReads()} times: once before the signals, once to find joiners at SIGKILL, and one full look at the end of each wait`);
  assert.ok(w.entryPids.every((pid) => pid === 102), `entries were read for pids that were not known members outside the group: ${[...new Set(w.entryPids)].join(', ')}`);
  assert.ok(w.entryPids.length >= 2, 'the known member was never read before a signal: the fixture is wrong');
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

test('only a process that is GONE (ENOENT, ESRCH) is skipped: any other failed read is thrown, naming the process', () => {
  assert.deepEqual([...snapshot(procWith({ 3: 'ENOENT' })).keys()], [1, 2], 'ENOENT is a process that exited');
  assert.deepEqual([...snapshot(procWith({ 3: 'ESRCH' })).keys()], [1, 2], 'ESRCH is a process that exited');
  for (const code of ['EACCES', 'EIO', 'EMFILE']) {
    assert.throws(() => snapshot(procWith({ 2: code })), (reason: unknown) => reason instanceof ProcReadError && reason.message.includes('/proc/2/stat') && reason.message.includes(code), code);
  }
  assert.throws(() => snapshot({ names: () => { throw Object.assign(new Error('EACCES: listing'), { code: 'EACCES' }); }, stat: () => '' }), ProcReadError, 'a directory that cannot be listed is not an empty one');
  assert.throws(() => snapshot({ names: () => ['4'], stat: () => 'garbled text without a close bracket' }), /could not be parsed/u, 'a line that is no stat line is not a vanished process');
  assert.throws(() => entryOfPid(2, procWith({ 2: 'EACCES' })), ProcReadError);
  assert.equal(entryOfPid(3, procWith({ 3: 'ENOENT' })), undefined);
});

test('an unreadable process table is an answer that is NOT clean, with the reason — and the group is still signalled', async () => {
  const w = world([entry(100, 1, 100)], (signal) => (signal === 'SIGTERM' ? [100] : []));
  const ops: TreeOps = { ...w.ops, snapshotAsync: () => Promise.reject(new ProcReadError('/proc/7/stat could not be read', new Error('EACCES: permission denied'))) };

  const end = await terminateTree(100, () => undefined, ops);

  assert.equal(end.clean, false, 'a tree whose descendants could not be looked for was reported as cleanly ended');
  assert.match(end.clean ? '' : end.failed, /process table could not be read.*EACCES/u);
  assert.ok(w.sent.some(([target, signal]) => target === -100 && signal === 'SIGTERM'), 'the group was not signalled because the table could not be read');
});

test('killTreesNow and endVerifiedTree say so when the table could not be read, and still signal the group', () => {
  const w = world([entry(100, 1, 100)], () => []);
  const ops: TreeOps = { ...w.ops, snapshot: () => { throw new ProcReadError('/proc/7/stat could not be read', new Error('EACCES')); } };

  const now = killTreesNow([100], ops);
  const verified = endVerifiedTree(100, LEADER_START, ops);

  assert.equal(now.length, 1);
  assert.match(now[0] ?? '', /process table could not be read/u);
  assert.match(verified[0] ?? '', /process table could not be read/u);
  assert.deepEqual(w.sent.filter(([, signal]) => signal === 'SIGKILL').map(([target]) => target), [-100, 100, -100]);
});

// ---------- the start tick is checked before EVERY pid signal (13) ----------

test('a member is read again before the FIRST SIGTERM: a stranger that holds its pid by then is not signalled', async () => {
  // 102 was a setsid member when the table was read; by the SIGTERM a stranger (another start tick) has its pid.
  const w = world([entry(100, 1, 100), entry(102, 100, 102)], (_signal, target) => (target === -100 ? [100] : []));
  const ops: TreeOps = { ...w.ops, entry: (pid) => (pid === 102 ? entry(102, 1, 102, 'S', 999) : w.ops.entry(pid)) };

  await terminateTree(100, () => undefined, ops);

  assert.ok(!w.sent.some(([target]) => target === 102), 'a stranger that took the pid was sent a signal');
  assert.ok(w.sent.some(([target]) => target === -100), 'the group, which is the leader\'s own, was not signalled');
});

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

test('a member that is a ZOMBIE by the time it would be signalled is left alone: there is nothing to end', () => {
  const w = world([entry(100, 1, 100), entry(102, 100, 102, 'Z')], () => []);

  assert.deepEqual(killTreesNow([100], { ...w.ops, snapshot: () => table(entry(100, 1, 100), entry(102, 100, 102)) }), []);
  assert.deepEqual(w.sent, [[-100, 'SIGKILL']]);
});

// ---------- the refusals of an orphan's tree reach the sweep (9, 15) ----------

test('endVerifiedTree RETURNS the refusals of the group and of every descendant, so a caller cannot report a refused tree as ended', () => {
  const w = world([entry(100, 1, 100), entry(102, 100, 102)], () => [], { [-100]: 'EPERM', [102]: 'EPERM' });

  const refused = endVerifiedTree(100, LEADER_START, w.ops);

  assert.deepEqual(refused, ['kill EPERM', 'kill EPERM']);
  assert.deepEqual(w.sent.map(([target]) => target), [100, -100, 102], 'the leader first, then the group, then the member that left it');
});

// ---------- the second review round of #1105 (2026-12-11) ----------

test('the awaited termination reads the table with the ASYNC snapshot, never the synchronous one (3, 11)', async () => {
  const w = world([entry(100, 1, 100), entry(101, 100, 100), entry(102, 101, 102)], () => []);
  const ops: TreeOps = { ...w.ops, snapshot: () => { throw new Error('the synchronous snapshot held the event loop in an awaited termination'); } };

  const end = await terminateTree(100, () => undefined, ops);

  assert.equal(end.clean, false, 'the fixture is a tree that survives, so the answer says so — and it was reached without the sync snapshot');
  assert.ok(w.tableReads() >= 3, `the async table was read ${w.tableReads()} times`);
  assert.equal(w.syncReads(), 0);
});

test('the exit path keeps the synchronous snapshot: killTreesNow and endVerifiedTree never await one (3, 11)', () => {
  const w = world([entry(100, 1, 100), entry(102, 100, 102)], () => []);
  const ops: TreeOps = { ...w.ops, snapshotAsync: () => Promise.reject(new Error('an exit path cannot await')) };

  assert.deepEqual(killTreesNow([100], ops), []);
  assert.deepEqual(endVerifiedTree(100, LEADER_START, ops), []);
  assert.equal(w.syncReads(), 2);
});

test('the forced end reuses the table the grace wait ended with: three reads of the process table for a tree that survives, not four (4)', async () => {
  const w = world([entry(100, 1, 100), entry(101, 100, 100), entry(102, 101, 102)], () => []);

  await terminateTree(100, () => undefined, w.ops);

  assert.equal(w.tableReads(), 3, 'one read before the signals, one at the end of each wait — the joiners are found in the grace wait\'s own');
});

test('a member that joined the chain AFTER the first look and is found only by the forced snapshot is waited for after SIGKILL (2, 10)', async () => {
  // 105 hangs off 101 and left the group; it appears in the table only from its second read on, and it survives SIGKILL.
  const late = entry(105, 101, 105);
  const w = world([entry(100, 1, 100), entry(101, 100, 100)], (signal, target) => (signal === 'SIGKILL' && target === -100 ? [100, 101] : []));
  let reads = 0;
  const ops: TreeOps = {
    ...w.ops,
    snapshotAsync: async () => {
      reads += 1;
      const seen = await w.ops.snapshotAsync() ?? new Map();

      return reads >= 2 ? new Map([...seen, [105, late]]) : seen;
    },
    entry: (pid) => (pid === 105 && reads >= 2 ? late : w.ops.entry(pid)),
  };

  const end = await terminateTree(100, () => undefined, ops);

  assert.ok(w.sent.some(([target, signal]) => target === 105 && signal === 'SIGKILL'), 'the late member was not forced: the fixture is wrong');
  assert.equal(end.clean, false, 'a member that survived SIGKILL was reported as gone because the wait looked only at the first reach');
  assert.match(end.clean ? '' : end.failed, /still running .* after SIGKILL/u);
  assert.ok(w.pauses.reduce((sum, ms) => sum + ms, 0) >= KILL_GRACE_MS + CONFIRM_MS, 'the confirmation did not wait out its time for the late member');
});

test('a pid REUSED between the verified read and the signal is not signalled, and neither are its group or its descendants (8)', () => {
  // The caller verified start 1000; the stranger that holds pid 100 now started at 999.
  const w = world([entry(100, 1, 100), entry(102, 100, 102)], () => []);
  const ops: TreeOps = { ...w.ops, entry: (pid) => (pid === 100 ? entry(100, 1, 100, 'S', 999) : w.ops.entry(pid)) };

  assert.throws(() => endVerifiedTree(100, LEADER_START, ops), { code: 'ESRCH' });
  assert.deepEqual(w.sent, [], 'a signal reached a process that was not the one verified, or its group, or a descendant');
});

test('an entry that cannot be read right before the signal is a refusal in words, and nothing is signalled (8)', () => {
  const w = world([entry(100, 1, 100), entry(102, 100, 102)], () => []);
  const ops: TreeOps = { ...w.ops, entry: () => { throw new ProcReadError('/proc/100/stat could not be read', new Error('EACCES')); } };

  const refused = endVerifiedTree(100, LEADER_START, ops);

  assert.equal(refused.length, 1);
  assert.match(refused[0] ?? '', /process 100 could not be checked.*not signalled/u);
  assert.deepEqual(w.sent, []);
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

test('the async snapshot reads at most SNAPSHOT_CONCURRENCY files at once, however long the listing is (3, 11)', async () => {
  const many = Array.from({ length: SNAPSHOT_CONCURRENCY * 3 + 5 }, (_unused, index) => String(index + 1));
  const fake = asyncProcWith({}, many);

  const processes = await snapshotAsync(fake.source);

  // Every listed pid but 3, whose fixture answers an empty text (a process that exited): the LATER batches are in the table, not only the first.
  assert.deepEqual([...processes.keys()].sort((one, other) => one - other), many.map(Number).filter((pid) => pid !== 3));
  assert.ok(fake.inFlight() <= SNAPSHOT_CONCURRENCY, `${fake.inFlight()} reads were open at once`);
  assert.ok(fake.inFlight() > 1, 'the reads were not concurrent at all: the fixture is wrong');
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

test('a leader that exited after the table was read does not stop the cleanup: its group and the captured descendants are still ended (4)', () => {
  // The sweep verified 100; by the signal it has exited. Its group still holds 101, and 102 left the group by setsid.
  const w = world([entry(101, 100, 100), entry(102, 101, 102)], () => []);

  const refused = endVerifiedTree(100, LEADER_START, w.ops);

  assert.deepEqual(refused, []);
  assert.deepEqual(w.sent, [[-100, 'SIGKILL'], [102, 'SIGKILL']], 'the leader is gone so it is not signalled, but its group and its setsid descendant are');
});

test('a leader that exited and a descendant that REFUSES the signal is an answer with the refusal, so the row is kept (4, 5)', () => {
  const w = world([entry(101, 100, 100), entry(102, 101, 102)], () => [], { [102]: 'EPERM' });

  const refused = endVerifiedTree(100, LEADER_START, w.ops);

  assert.deepEqual(refused, ['kill EPERM']);
});

test('a member of the group that calls setsid AFTER the table was read, whose parent then exits, is still waited for and forced (12)', async () => {
  // 101 is in the group of 100 when the table is read. At SIGTERM the leader and the middle member (102) end, and 101 has by then left the group (its own
  // group, its parent gone): no group probe and no parent chain names it any more — only its identity does. It ignores SIGTERM.
  let left = false;
  let alive101 = true;
  const sent: Array<[number, NodeJS.Signals | 0]> = [];
  let clock = 0;
  const e101 = (): ProcEntry => entry(101, left ? 1 : 100, left ? 101 : 100);
  const ops: TreeOps = {
    send: (target, signal) => {
      sent.push([target, signal]);
      if (target === -100 && signal === 0) {
        if (left) {
          throw Object.assign(new Error('kill ESRCH'), { code: 'ESRCH' });
        }

        return true;
      }
      if (target === -100 && signal === 'SIGTERM') {
        left = true;
      }
      if (target === 101 && signal === 'SIGKILL') {
        alive101 = false;
      }

      return true;
    },
    snapshot: () => undefined,
    snapshotAsync: () => Promise.resolve(table(...(left ? [] : [entry(100, 1, 100)]), ...(alive101 ? [e101()] : []))),
    entry: (pid) => (pid === 101 && alive101 ? e101() : undefined),
    pause: (ms) => {
      clock += ms;

      return Promise.resolve();
    },
    now: () => clock,
  };

  const end = await terminateTree(100, () => undefined, ops);

  assert.ok(sent.some(([target, signal]) => target === 101 && signal === 'SIGKILL'), 'the member that left the group was never forced');
  assert.deepEqual(end, { clean: true }, 'the member that left the group was forced, so the answer is clean');
  assert.ok(clock >= KILL_GRACE_MS, 'the wait ended while the member that left the group still ran');
});

test('the single-process fallback that THROWS is a failure of the answer, and the escalation still runs (22)', async () => {
  const w = world([entry(100, 1, 100)], (signal, target) => (signal === 'SIGKILL' && target === -100 ? [100] : []), { [-100]: 'EPERM' });
  const end = await terminateTree(100, () => { throw new Error('the fallback broke'); }, w.ops);

  assert.equal(end.clean, false);
  assert.match(end.clean ? '' : end.failed, /fallback that ends the child alone failed: the fallback broke/u);
  assert.ok(w.sent.some(([, signal]) => signal === 'SIGKILL'), 'the SIGKILL escalation never ran after the fallback threw');
});

test('the real clock is monotonic: a wall clock set back does not stretch a grace or a confirmation (21)', () => {
  const dates = [1_800_000_000_000, 1_800_000_000_000 - 60_000];
  const spy = mock.method(Date, 'now', () => dates.shift() ?? 0);
  try {
    const first = REAL_OPS.now();
    const second = REAL_OPS.now();

    assert.ok(second >= first, `the clock went back by ${first - second} ms`);
  } finally {
    spy.mock.restore();
  }
});

test('the snapshot has no batch size to get wrong: the batch size is a constant, not a parameter that can be 0 (23)', async () => {
  assert.ok(Number.isInteger(SNAPSHOT_CONCURRENCY) && SNAPSHOT_CONCURRENCY >= 1);
  assert.doesNotMatch(snapshotAsync.toString(), /\bconcurrency\b/u, 'snapshotAsync takes a batch size again: a 0 never advances');
  const one = asyncProcWith({}, ['1']);

  assert.deepEqual([...await snapshotAsync(one.source)].map(([pid]) => pid), [1]);
});
