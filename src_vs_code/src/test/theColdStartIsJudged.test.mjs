import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { summarize } from '../../scripts/coldstart-lib.mjs';

/**
 * The start limit of the sidebar (2 s on Linux) is judged from records, and since issue #1221 the extension is active before the clock. A measurement that forgot what the start of the
 * extension took, or took a warm window for a cold one, would pass while the person waits longer than the limit.
 */

const T0 = 10_000;

/** A record of one launch: the extension's own start took 80 ms before the clock; `menu` is when the menu was ready after it. */
const record = (menu, extra = []) => ({
  schema: 1, sample: 1, t0: T0, startedActive: true, host: { platform: 'linux', remoteName: null },
  marks: [{ name: 'eval', at: 8_000 }, { name: 'activateStart', at: 8_075 }, { name: 'activateReturn', at: 8_080 }, { name: 'startStep', at: 9_080 }, ...extra, { name: 'menuReady', at: T0 + menu }],
});

const judge = (raw) => summarize([raw], { expected: 1 });

test('the menu\'s time includes the extension\'s own start before the clock, and a window that had a module loaded before the clock is no cold start', () => {
  assert.deepEqual([judge(record(1_900)).m2.max, judge(record(1_900)).pass], [1_980, true]);
  assert.deepEqual([judge(record(1_950)).m2.max, judge(record(1_950)).pass], [2_030, false]);
  assert.equal(judge(record(500, [{ name: 'moduleRequire:sessions', at: 9_085 }])).pass, false);
});
