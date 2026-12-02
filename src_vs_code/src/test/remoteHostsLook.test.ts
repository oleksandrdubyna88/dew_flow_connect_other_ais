import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { besideName } from '../atomicFile';
import { lockName } from '../chatStoreLock';
import { statSync } from 'node:fs';
import { join } from 'node:path';
import { LOOK_AFTER_MS, LOOK_AGAIN_MS, lookSoon, startAfterFolder, touchesRefusals } from '../remoteHostsLook';
import { hostsFolderMade } from '../remoteRefusalsDisk';
import { ownedTemp } from './ownedTemp';

type Timer = { ms: number; run: () => void; cleared: boolean; fired: boolean };

/** The helper over a fake timer: a timer is a record the test fires by hand. */
function rig(): { readonly looks: { count: number }; readonly timers: Timer[]; readonly nudge: () => void; readonly cancel: () => void; readonly dispose: () => void; readonly fire: (n: number) => void } {
  const looks = { count: 0 };
  const timers: Timer[] = [];
  const one = lookSoon({
    look: () => { looks.count += 1; },
    setTimer: (ms, run) => { const timer = { ms, run, cleared: false, fired: false }; timers.push(timer); return timer; },
    clearTimer: (handle) => { (handle as Timer).cleared = true; },
  });
  const fire = (n: number): void => { const timer = timers[n] as Timer; timer.fired = true; timer.run(); };

  return { looks, timers, nudge: one.nudge, cancel: one.cancel, dispose: one.dispose, fire };
}

/** The timers that are armed: not cleared and not fired. */
const live = (r: ReturnType<typeof rig>): Timer[] => r.timers.filter((timer) => !timer.cleared && !timer.fired);

test('F1-L1: one burst of nudges is one timer of 1 000 ms; the look runs once when it fires, ONE more look is armed 5 000 ms after it, and after that nothing', () => {
  const r = rig();
  r.nudge();
  for (let n = 0; n < 10; n += 1) {
    r.nudge();
  }

  assert.equal(LOOK_AFTER_MS, 1000);
  assert.equal(LOOK_AGAIN_MS, 5000);
  assert.equal(r.timers.length, 1, 'more nudges armed more timers');
  assert.equal(r.timers[0]?.ms, 1000);
  assert.equal(r.looks.count, 0, 'the look ran before the timer fired');
  r.fire(0);
  assert.equal(r.looks.count, 1, 'the look did not run once when the timer fired');
  assert.deepEqual(live(r).map((timer) => timer.ms), [5000], 'the second look is not armed 5 s after the first');
  r.fire(1);
  assert.equal(r.looks.count, 2, 'the second look did not run');
  assert.deepEqual(live(r), [], 'the second look started a third: a chain is a timer that never ends');
  assert.equal(r.timers.length, 2);
});

test('F1-L2: a nudge after the burst arms a new burst: the look at 1 s and the one more at 6 s again', () => {
  const r = rig();
  r.nudge();
  r.fire(0);
  r.fire(1);
  r.nudge();

  assert.equal(r.timers.length, 3, 'a nudge after the burst armed no timer');
  assert.equal(r.timers[2]?.ms, 1000);
  r.fire(2);
  r.fire(3);
  assert.equal(r.looks.count, 4);
  assert.deepEqual(live(r), []);
});

test('F1-L2b: a nudge while the second look waits clears it and starts the normal look, which has its own second look; the cleared one never runs', () => {
  const r = rig();
  r.nudge();
  r.fire(0);
  assert.deepEqual(live(r).map((timer) => timer.ms), [5000]);

  r.nudge();
  assert.equal(r.timers[1]?.cleared, true, 'the old second look was not cleared');
  assert.deepEqual(live(r).map((timer) => timer.ms), [1000], 'the nudge did not start the normal look');
  r.nudge();
  assert.equal(r.timers.length, 3, 'a nudge while the normal look waits armed another timer');
  r.fire(2);
  assert.deepEqual(live(r).map((timer) => timer.ms), [5000]);
  r.fire(3);
  assert.equal(r.looks.count, 3);
  assert.deepEqual(live(r), []);
});

test('F1-L3: after dispose() the timer is cleared, a later nudge runs no look, and a look in flight arms no second one', () => {
  const r = rig();
  r.nudge();
  r.dispose();

  assert.deepEqual(live(r), [], 'the timer was not cleared');
  r.nudge();
  assert.equal(r.timers.length, 1, 'a nudge after dispose armed a timer');
  assert.equal(r.looks.count, 0);

  const second = rig();
  second.nudge();
  second.fire(0);
  second.dispose();
  assert.deepEqual(live(second), [], 'the second look was not cleared by dispose');

  const quiet = rig();
  quiet.dispose();
  quiet.nudge();
  assert.equal(quiet.timers.length, 0, 'a window disposed before any nudge armed a timer');
});

test('F1-L4: cancel() clears what waits, and a later nudge starts a burst again (the watch of a scenario is turned off and on)', () => {
  const r = rig();
  r.nudge();
  r.cancel();
  assert.deepEqual(live(r), []);
  r.nudge();
  assert.deepEqual(live(r).map((timer) => timer.ms), [1000], 'a nudge after cancel armed nothing');
});

test('F1-L5: only the refusals file, a marker and a withdrawal file are news; the lock and the beside-files of an atomic write are not', () => {
  const names = { file: 'refused.json', markerPrefix: 'unsure-', withdrawnPrefix: 'withdrawn-' };
  for (const news of ['refused.json', 'unsure-4242-1-9f3a6c1b.json', 'withdrawn-17.json']) {
    assert.equal(touchesRefusals(news, names), true, `${news} is a change another window must be told of`);
  }
  // The names that the product itself makes, read back from the functions that make them, not typed.
  const beside = besideName('/x/refused.json').split('/').pop() as string;
  const lock = lockName('refused');
  for (const quiet of [lock, beside, besideName('/x/withdrawn-3.json').split('/').pop() as string, 'unsure-1.tmp', 'withdrawn-3.json.tmp', 'refused.json.bak', 'other.json', 'refused.jsonx', '']) {
    assert.equal(touchesRefusals(quiet, names), false, `${quiet} woke every window`);
  }
  assert.ok(lock.length > 0 && beside.startsWith('refused.json.'), 'the names of the lock and the beside-file were not made, so "not news" proves nothing');
});

test('F1-L6: the watch starts only after the folder is made, and also when it cannot be made, and that is said', async () => {
  const order: string[] = [];
  let release: (made: boolean) => void = () => undefined;
  const pending = startAfterFolder(() => new Promise<boolean>((resolve) => { release = resolve; order.push('making'); }), () => { order.push('start'); }, () => { order.push('said'); });
  await Promise.resolve();
  assert.deepEqual(order, ['making'], 'the watch started before the folder was made');
  release(true);
  await pending;
  assert.deepEqual(order, ['making', 'start'], 'a folder that was made was reported, or the watch did not start');
  const reasons: unknown[] = [];
  const failure = new Error('read-only disk');
  const refused: string[] = [];
  await startAfterFolder(() => Promise.reject(failure), () => { refused.push('start'); }, (reason) => { reasons.push(reason); });
  assert.deepEqual(refused, ['start'], 'a folder that cannot be made stopped the watch');
  assert.equal(reasons.length, 1, 'what the maker threw was not said');
  assert.equal(reasons[0], failure, 'what was said is not what the maker threw');
  await startAfterFolder(() => Promise.resolve(false), () => { refused.push('start'); }, (reason) => { reasons.push(reason); });
  assert.deepEqual([refused.length, reasons.length], [2, 1], 'a folder the maker declined (a named root that is gone) is not an error to say here, and must not stop the watch');
});

test('F1-L7: the maker of the disk module makes the hosts folder and the storage folder above it, when neither is there (3.6)', async () => {
  const root = ownedTemp('hosts-look');
  const folder = join(root, 'globalStorage', 'terminal-hosts');
  assert.throws(() => statSync(join(root, 'globalStorage')), 'the storage folder was there before the maker');
  assert.equal(await hostsFolderMade(folder), true);
  assert.ok(statSync(folder).isDirectory(), 'the hosts folder was not made');
  assert.equal(await hostsFolderMade(folder), true, 'a second call over a folder that is there');
});
