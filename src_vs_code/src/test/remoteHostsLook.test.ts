import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { LOOK_AFTER_MS, lookSoon } from '../remoteHostsLook';

/** The helper over a fake timer: a timer is a record the test fires by hand. */
function rig(): { readonly looks: { count: number }; readonly timers: { ms: number; run: () => void; cleared: boolean }[]; readonly nudge: () => void; readonly dispose: () => void } {
  const looks = { count: 0 };
  const timers: { ms: number; run: () => void; cleared: boolean }[] = [];
  const one = lookSoon({
    look: () => { looks.count += 1; },
    setTimer: (ms, run) => { const timer = { ms, run, cleared: false }; timers.push(timer); return timer; },
    clearTimer: (handle) => { (handle as { cleared: boolean }).cleared = true; },
  });

  return { looks, timers, nudge: one.nudge, dispose: one.dispose };
}

/** The timers that were not cleared. */
const live = (r: ReturnType<typeof rig>): { ms: number; run: () => void; cleared: boolean }[] => r.timers.filter((timer) => !timer.cleared);

test('F1-L1: one nudge arms one timer of 1 000 ms, ten more arm no second one, and the look runs exactly once when it fires', () => {
  const r = rig();
  r.nudge();
  for (let n = 0; n < 10; n += 1) {
    r.nudge();
  }

  assert.equal(LOOK_AFTER_MS, 1000);
  assert.equal(r.timers.length, 1, 'more nudges armed more timers');
  assert.equal(r.timers[0]?.ms, 1000);
  assert.equal(r.looks.count, 0, 'the look ran before the timer fired');
  r.timers[0]?.run();
  assert.equal(r.looks.count, 1, 'the look did not run once when the timer fired');
});

test('F1-L2: a nudge after the look arms a new timer, and the look runs a second time', () => {
  const r = rig();
  r.nudge();
  r.timers[0]?.run();
  r.nudge();

  assert.equal(r.timers.length, 2, 'a nudge after the look armed no timer');
  r.timers[1]?.run();
  assert.equal(r.looks.count, 2);
});

test('F1-L3: after dispose() the timer is cleared, and a later nudge runs no look', () => {
  const r = rig();
  r.nudge();
  r.dispose();

  assert.deepEqual(live(r), [], 'the timer was not cleared');
  r.nudge();
  assert.equal(r.timers.length, 1, 'a nudge after dispose armed a timer');
  assert.equal(r.looks.count, 0);

  const quiet = rig();
  quiet.dispose();
  quiet.nudge();
  assert.equal(quiet.timers.length, 0, 'a window disposed before any nudge armed a timer');
});
