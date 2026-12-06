import '../../../scripts/inRunFolder.cjs';
import { getHeapStatistics } from 'node:v8';
import { test } from 'node:test';

/**
 * THE GUARDED RUNAWAY — a test file that allocates without bound. It exists for `testMemoryCap.test.mjs`, which starts it through the real runner path under a SMALL
 * heap cap and proves the run ends as a failure of this file, quickly. Nothing else starts it:
 *
 * <ul>
 *   <li><b>It is outside what the runner discovers.</b> `discover()` reads `src/test` and `out/test` one level deep; this folder is one level further down, and no
 *       glob in the repository reaches into it.</li>
 *   <li><b>It refuses to start unless told to</b> (`COAI_HEAP_RUNAWAY_FIXTURE=1`, which only that test sets).</li>
 *   <li><b>It refuses when the cap is not small</b> — V8's own limit for this process is read back, not assumed, and a limit above 512 MB means the cap of the
 *       runner was not in force: allocating then is what this file's whole point is to prevent.</li>
 * </ul>
 */
const MOST_HEAP_MB_IT_WILL_GROW_IN = 512;

test('grows without bound under a small heap cap', () => {
  if (process.env.COAI_HEAP_RUNAWAY_FIXTURE !== '1') {
    throw new Error('heapRunaway refused to start: COAI_HEAP_RUNAWAY_FIXTURE=1 is not set, so nobody asked for a runaway');
  }
  const limitMb = Math.round(getHeapStatistics().heap_size_limit / (1024 * 1024));
  if (limitMb > MOST_HEAP_MB_IT_WILL_GROW_IN) {
    throw new Error(`heapRunaway refused to start: V8's heap limit here is ${limitMb} MB, above ${MOST_HEAP_MB_IT_WILL_GROW_IN} MB, so the runner's cap is not in force`);
  }
  const kept = [];
  for (;;) kept.push(new Array(10_000).fill(kept.length));
});
