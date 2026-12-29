import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { STATE_KEY } from '../remoteAccountsRound';
import type { DoorAnswer } from '../remotePermission';
import { withdrawalName } from '../remotePermission';
import { Backing, FakeDisk, KEY, Window, row, windowOver } from './hostsFakes';

/**
 * The one door and the permission (E2.S1): the stamp rule through the door, the stale lock holder, the stale window, a withdrawal the disk did not take,
 * the copy, the door's table in its order, the upgrade, the sides, a withdrawal that wins over generated histories, the copy that is not a stamp and
 * *Save now*. Pure: a fake `globalState` that several windows share, and a fake folder for each side.
 */

const U0 = '2026-11-20T09:00:00.000Z';
const H = 'h';
const wname = (stamp: number): string => withdrawalName('withdrawn-', stamp);
const doors = async (w: Window, host = H): Promise<readonly [DoorAnswer, DoorAnswer]> => [await w.keeper.may('round', host), await w.keeper.may('session', host)];

test('E2S1-T7: a withdrawal the disk did not take — the copy is written first, the door says waiting, Save now lands it; an Allow the file did not take changes nothing', async () => {
  const backing = new Backing();
  const disk = new FakeDisk();
  const a = windowOver(backing, disk);
  const b = windowOver(backing, disk);
  await a.keeper.allow();
  await a.keeper.commit({ kind: 'person', host: 'r', answer: 'no' });
  disk.failWithdrawn = true;
  const calls = disk.calls.length;
  const result = await a.keeper.withdraw();
  assert.deepEqual(result, { kind: 'unwritten', why: 'disk' });
  const rowAt = disk.calls.indexOf('row', calls);
  const fileAt = disk.calls.findIndex((one, n) => n >= calls && one.startsWith('withdrawn:'));
  assert.ok(rowAt >= 0 && fileAt >= 0 && rowAt < fileAt, 'the copy was written after the file was asked');
  assert.deepEqual(a.unkeptWithdrawal, ['disk'], 'the person was not told');
  assert.deepEqual([await a.keeper.may('session', H), await a.keeper.may('round', H)], ['waiting', 'waiting']);
  assert.deepEqual([await a.keeper.may('session', 'r'), await a.keeper.may('round', 'r')], ['no', 'no'], 'a refused host answers no before it answers waiting (X10)');
  assert.equal(await a.keeper.held(), 1, 'a withdrawal that waits is not held');
  // a second window of the side, after it has seen the copy: waiting on both doors
  b.view.sync();
  assert.deepEqual(await doors(b), ['waiting', 'waiting']);
  // a second window that has not seen the copy reads on (residual 15)
  const c = windowOver(new Backing(), disk);
  assert.deepEqual(await doors(c), ['yes', 'yes']);
  // Save now with the disk healed lands it: the file is there, both windows say no-permission
  disk.failWithdrawn = false;
  await a.keeper.saveWaiting();
  assert.equal(disk.withdrawnNames().length >= 1, true, 'Save now did not land the withdrawal');
  assert.deepEqual(await doors(a), ['no-permission', 'no-permission']);
  assert.deepEqual(await doors(b), ['no-permission', 'no-permission']);
  assert.equal(await a.keeper.held(), 0);

  // an Allow the file did not take: the bytes are the same, nothing is held, held() is unchanged
  for (const [why, set] of [['busy', (d: FakeDisk) => { d.lock = { token: 'hung' }; }], ['disk', (d: FakeDisk) => { d.failReplace = true; }]] as const) {
    const bare = new FakeDisk();
    const w = windowOver(new Backing(), bare);
    set(bare);
    const before = bare.files.get('refused.json');
    const held = await w.keeper.held();
    const answer = await w.keeper.allow();
    assert.deepEqual(answer, { kind: 'unwritten', why }, `the Allow was ${JSON.stringify(answer)}`);
    assert.equal(bare.files.get('refused.json'), before, 'an Allow the file did not take changed the file');
    assert.equal(await w.keeper.held(), held, 'an Allow the file did not take is held');
    assert.deepEqual(await doors(w), ['no-permission', 'no-permission']);
  }
  // an Allow over a held withdrawal (F4): the copy erased by a stale write, the store says kept, the held withdrawal is dropped and the door says yes
  const back = new Backing();
  const disk2 = new FakeDisk();
  const d = windowOver(back, disk2);
  await d.keeper.allow();
  disk2.failWithdrawn = true;
  await d.keeper.withdraw();
  back.values.delete(STATE_KEY);
  d.view.sync();
  assert.equal((await d.keeper.allow()).kind, 'kept');
  assert.deepEqual(await doors(d), ['yes', 'yes'], 'a held withdrawal stood after an Allow that was kept');
  assert.deepEqual(await doors(d), ['yes', 'yes'], 'the held withdrawal came back at the next read');
  // a withdrawal that is busy: the pressing window says waiting, a second window of the side says no-permission
  const back3 = new Backing();
  const disk3 = new FakeDisk();
  const e = windowOver(back3, disk3);
  const f = windowOver(back3, disk3);
  await e.keeper.allow();
  disk3.lockSays = 'held';
  assert.deepEqual(await e.keeper.withdraw(), { kind: 'unwritten', why: 'busy' });
  assert.equal(await e.keeper.may('session', H), 'waiting');
  f.view.sync();
  disk3.lockSays = undefined;
  assert.equal(await f.keeper.may('session', H), 'no-permission');
});

test('E2S1-T9: the one door — every row of the table for both callers, each built so ONLY that row holds, then the order', async () => {
  const allowed = async (setup: (w: Window, disk: FakeDisk, backing: Backing) => Promise<void> | void): Promise<readonly [DoorAnswer, DoorAnswer]> => {
    const backing = new Backing();
    const disk = new FakeDisk();
    const w = windowOver(backing, disk);
    await w.keeper.allow();
    await setup(w, disk, backing);

    return doors(w);
  };
  assert.deepEqual(await allowed(() => undefined), ['yes', 'yes']);
  assert.deepEqual(await allowed(async (w) => { await w.keeper.commit({ kind: 'person', host: H, answer: 'no' }); }), ['no', 'no']);
  assert.deepEqual(await allowed((w, _d, backing) => { backing.values.set(KEY, 'junk'); w.view.sync(); }), ['damaged', 'damaged']);
  assert.deepEqual(await allowed(async (w, disk) => { disk.lock = { token: 'hung' }; await w.keeper.commit({ kind: 'person', host: 'g', answer: 'no' }); }), ['waiting', 'waiting']);
  assert.deepEqual(await allowed(async (w) => { await w.keeper.withdraw(); }), ['no-permission', 'no-permission']);
  assert.deepEqual(await allowed(async (w) => { await w.keeper.stopRound(); }), ['stopped', 'yes'], 'the Stop stops the round and not the session read');
  assert.deepEqual(await doors(windowOver(new Backing(), new FakeDisk())), ['no-permission', 'no-permission']);
  // the order: two rows hold, the earlier one is the answer
  assert.deepEqual(await allowed((w, _d, backing) => { backing.values.set(KEY, [row(H, 'no'), 'junk']); w.view.sync(); }), ['no', 'no'], 'no over damaged');
  assert.deepEqual(await allowed(async (w, disk) => { disk.files.set('refused.json', 'junk'); disk.failWithdrawn = true; await w.keeper.withdraw(); }), ['damaged', 'damaged'], 'damaged over waiting');
  const waitingOver = windowOver(new Backing(), new FakeDisk());
  waitingOver.keeper.forgetHeld();
  const failing = new FakeDisk();
  failing.failWithdrawn = true;
  const unsaved = windowOver(new Backing(), failing);
  await unsaved.keeper.withdraw();
  assert.deepEqual(await doors(unsaved), ['waiting', 'waiting'], 'waiting over no-permission');
  const stoppedNoPermission = windowOver(new Backing(), new FakeDisk());
  await stoppedNoPermission.keeper.stopRound();
  assert.deepEqual(await doors(stoppedNoPermission), ['no-permission', 'no-permission'], 'no-permission over stopped');
  // a "yes" row or an automatic row is never an answer
  const back = new Backing();
  back.values.set(KEY, [row(H, 'yes'), row('g', 'yes', U0, 'auto')]);
  const rows = windowOver(back, new FakeDisk());
  assert.deepEqual(await doors(rows), ['no-permission', 'no-permission']);
});

test('E2S1-T16: the sides — a grant is of one side and is never copied; a withdrawal reaches every side that sees its copy', async () => {
  const shared = new Backing();
  const sideA = new FakeDisk();
  const sideB = new FakeDisk();
  const a = windowOver(shared, sideA);
  const b = windowOver(shared, sideB);
  await a.keeper.allow();
  b.view.sync();
  assert.equal(await b.keeper.may('session', H), 'no-permission', 'an Allow on side A allowed side B');
  assert.equal(stampsOnDisk(sideB), undefined, 'a grant was copied into side B\'s folder');
  await b.keeper.allow();
  const replacesOnB = sideB.called('replace').length;
  await a.keeper.withdraw();
  b.view.sync();
  assert.equal(await b.keeper.may('session', H), 'no-permission', 'a withdrawal on A did not stop B at its next read');
  assert.ok(sideB.withdrawnNames().length >= 1, 'the withdrawal was not written into side B\'s own folder');
  await a.keeper.allow();
  b.view.sync();
  assert.equal(await a.keeper.may('session', H), 'yes');
  assert.equal(await b.keeper.may('session', H), 'no-permission', 'an Allow on A gave side B back');
  assert.equal(sideB.called('replace').length, replacesOnB, 'a grant was written into B\'s file by something that is not B\'s Allow');
  await b.keeper.allow();
  assert.equal(await b.keeper.may('session', H), 'yes');
});

const stampsOnDisk = (disk: FakeDisk): number | undefined => (JSON.parse(disk.files.get('refused.json') ?? '{}') as { grant?: { stamp?: number } }).grant?.stamp;

test('E2S1-T20: a withdrawal wins — generated histories: after a last Withdraw no door says yes, and whenever one says yes an Allow came after the last Withdraw', async () => {
  let seed = 20260126;
  const pick = (n: number): number => { seed = (seed * 1103515245 + 12345) % 2147483648; return seed % n; };
  type Op = 'allow' | 'withdraw' | 'stale-rename' | 'stale-write' | 'reload' | 'withdraw-while-unreadable' | 'allow-b' | 'withdraw-b' | 'interleave' | 'mend';
  const ops: readonly Op[] = ['allow', 'withdraw', 'stale-rename', 'stale-write', 'reload', 'withdraw-while-unreadable', 'allow-b', 'withdraw-b', 'interleave', 'mend'];
  /** I1: after every Allow that was given, the folder holds a readable withdrawal one below the grant, or the grant is 1. */
  let givens = 0;
  const holdsI1 = (disk: FakeDisk, answer: Awaited<ReturnType<Window['keeper']['allow']>>, where: string): void => {
    if (answer.kind === 'given') {
      givens += 1;
      assert.ok(answer.grant.stamp === 1 || disk.files.has(wname(answer.grant.stamp - 1)), `I1: no floor file below grant ${answer.grant.stamp} (${where})`);
    }
  };
  for (let history = 0; history < 120; history += 1) {
    const backing = new Backing();
    const disk = new FakeDisk();
    let a = windowOver(backing, disk, { mode: 'whole-state' });
    let b = windowOver(backing, disk, { mode: 'whole-state' });
    const snapshots: string[] = [];
    let lastAllow = -1;
    let lastWithdraw = -1;
    const log: Op[] = [];
    for (let step = 0; step < 4 + pick(5); step += 1) {
      const op = ops[pick(ops.length)] as Op;
      log.push(op);
      if (op === 'allow' || op === 'allow-b') {
        const mine = op === 'allow' ? a : b;
        mine.view.sync();
        const answer = await mine.keeper.allow();
        holdsI1(disk, answer, log.join(' '));
        if (answer.kind === 'given') {
          lastAllow = step;
        }
      } else if (op === 'withdraw' || op === 'withdraw-b') {
        const mine = op === 'withdraw' ? a : b;
        mine.view.sync();
        if ((await mine.keeper.withdraw()) === 'withdrawn') {
          lastWithdraw = step;
        }
      } else if (op === 'interleave') {
        // an Allow in window A and a Withdraw in window B at once: the Withdraw is the last word, whichever lands first
        a.view.sync();
        b.view.sync();
        const [answer] = await Promise.all([a.keeper.allow(), b.keeper.withdraw()]);
        holdsI1(disk, answer, log.join(' '));
        lastWithdraw = step;
      } else if (op === 'mend') {
        // the file is damaged and a person's answer writes it again: no grant, the round stopped
        disk.files.set('refused.json', 'junk');
        a.view.sync();
        await a.keeper.commit({ kind: 'mend', host: 'q', answer: 'no' });
        lastWithdraw = step;
      } else if (op === 'stale-rename') {
        const old = snapshots[pick(Math.max(1, snapshots.length))];
        if (old !== undefined) {
          disk.files.set('refused.json', old);
        }
      } else if (op === 'stale-write') {
        await b.keeper.commitKey(KEY, {}, () => ({ next: { value: [] }, result: 1 }));
      } else if (op === 'reload') {
        a = windowOver(backing, disk, { mode: 'whole-state' });
        b = windowOver(backing, disk, { mode: 'whole-state' });
      } else {
        disk.files.set(wname(900 + step), '{');
        lastWithdraw = step;
      }
      const text = disk.files.get('refused.json');
      if (text !== undefined) {
        snapshots.push(text);
      }
    }
    const fresh = windowOver(backing, disk, { mode: 'whole-state' });
    for (const answer of await doors(fresh)) {
      if (answer === 'yes') {
        assert.ok(lastAllow > lastWithdraw, `a door said yes with no Allow after the last Withdraw: ${log.join(' ')} (history ${history})`);
      }
    }
  }
  assert.ok(givens > 50, `companion: the histories gave the permission only ${givens} times, so I1 was held over almost nothing`);
  // I1 after every given: the folder holds withdrawn-<g-1>, or g is 1
  const disk = new FakeDisk();
  const w = windowOver(new Backing(), disk);
  for (let n = 0; n < 6; n += 1) {
    await w.keeper.allow();
    const stamp = stampsOnDisk(disk) as number;
    assert.ok(stamp === 1 || disk.files.has(wname(stamp - 1)), `no floor file below grant ${stamp}`);
    await w.keeper.withdraw();
  }
});
