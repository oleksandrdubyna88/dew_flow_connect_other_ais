import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import {
  CONFIRM_MS, KILL_GRACE_MS, type TreeOps, endVerifiedTree, killTreeNow, reachOf, signalReach, terminateTree,
} from '../processTermination';
import { type ProcEntry, type ProcSource, descendantsOf, parseStat, snapshot } from '../processTree';

/**
 * The decisions of a tree termination, against a FAKE world: a clock that only moves when somebody sleeps, a `/proc` that is a map and
 * a `kill` that records. What the kernel really does with the signals is `processLauncherAwaited.test.ts`'s job, on real processes.
 * Here each branch that no real process can be made to take on demand — a refused signal, a member that survives SIGKILL, the order
 * of the signals — is a plain value.
 */

const entry = (pid: number, ppid: number, pgid: number, state = 'S', start = pid * 10): ProcEntry => ({ pid, ppid, pgid, state, start });

const table = (...entries: ProcEntry[]): ReadonlyMap<number, ProcEntry> => new Map(entries.map((one) => [one.pid, one]));

interface World {
  readonly ops: TreeOps;
  readonly sent: Array<[number, NodeJS.Signals | 0]>;
  now(): number;
}

/**
 * A world where `reacts` decides, for each signal sent, which processes are gone afterwards (by pid), starting from `start`.
 * `refuse` makes a target throw that errno.
 */
function world(start: ProcEntry[], reacts: (signal: NodeJS.Signals | 0, target: number) => readonly number[], refuse: Record<number, string> = {}): World {
  let alive = [...start];
  let clock = 0;
  const sent: Array<[number, NodeJS.Signals | 0]> = [];

  return {
    sent,
    now: () => clock,
    ops: {
      send: (target, signal) => {
        sent.push([target, signal]);
        const errno = refuse[target];
        if (errno !== undefined) {
          throw Object.assign(new Error(`kill ${errno}`), { code: errno });
        }
        const gone = reacts(signal, target);
        alive = alive.filter((one) => !gone.includes(one.pid));

        return true;
      },
      snapshot: () => table(...alive),
      pause: (ms) => {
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
  assert.deepEqual(w.sent.map(([, signal]) => signal), ['SIGTERM'], 'a tree that obeyed was forced anyway');
  assert.equal(w.sent[0]?.[0], -100, 'the group, not the lone pid, was signalled');
});

test('a member that ignores SIGTERM gets SIGKILL only after the grace, and the answer comes when it is gone', async () => {
  const w = world([entry(100, 1, 100), entry(101, 100, 100)], (signal) => (signal === 'SIGKILL' ? [100, 101] : []));

  const end = await terminateTree(100, () => undefined, w.ops);

  assert.deepEqual(end, { clean: true });
  assert.deepEqual(w.sent.map(([, signal]) => signal), ['SIGTERM', 'SIGKILL']);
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
    (signal, target) => (signal === 'SIGTERM' && (target === -100 || target === 102) ? [100, 101, 102] : []),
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
  const real = w.ops.snapshot;
  const ops: TreeOps = {
    ...w.ops,
    snapshot: () => {
      const seen = real() ?? new Map();

      return reborn ? new Map([...seen, [102, entry(102, 1, 102, 'S', 999)]]) : seen;
    },
    pause: async (ms) => {
      reborn = true;
      await w.ops.pause(ms);
    },
  };

  await terminateTree(100, () => undefined, ops);

  assert.ok(!w.sent.some(([target, signal]) => target === 102 && signal === 'SIGKILL'), 'a stranger that reused the pid was killed');
});

test('a zombie is not a member that still runs', async () => {
  const w = world([entry(100, 1, 100, 'Z'), entry(101, 100, 100, 'Z')], () => []);

  assert.deepEqual(await terminateTree(100, () => undefined, w.ops), { clean: true }, 'finished processes awaiting a wait() held the termination');
  assert.equal(w.now(), 0, 'it waited for zombies');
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

  endVerifiedTree(100, w.ops);

  assert.deepEqual(w.sent, [[100, 'SIGKILL'], [-100, 'SIGKILL'], [102, 'SIGKILL']], 'the leader must be first: its ESRCH or EPERM is the caller\'s answer');
  const gone = world([], () => [], { [100]: 'ESRCH' });
  assert.throws(() => endVerifiedTree(100, gone.ops), { code: 'ESRCH' });
  assert.deepEqual(gone.sent, [[100, 'SIGKILL']], 'a process that is gone was followed by a group signal');
});

test('signalReach reports every refusal, and only refusals', () => {
  const w = world([], () => [], { [-100]: 'EPERM', [102]: 'ESRCH' });

  const failures = signalReach({ pgid: 100, outside: [entry(102, 100, 102)] }, 'SIGTERM', w.ops.send);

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
  assert.equal(snapshot({ names: () => { throw new Error('ENOENT'); }, stat: () => '' }).size, 0);
});

test('descendants are walked transitively, children before their children, and the root is not one of them', () => {
  const all = table(entry(1, 0, 1), entry(10, 1, 10), entry(11, 10, 10), entry(12, 11, 12), entry(20, 1, 20));

  assert.deepEqual(descendantsOf(10, all).map((one) => one.pid), [11, 12]);
  assert.deepEqual(descendantsOf(99, all), []);
});
