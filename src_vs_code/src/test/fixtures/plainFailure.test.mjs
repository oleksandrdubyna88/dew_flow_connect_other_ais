import '../../../scripts/inRunFolder.cjs';
import { test } from 'node:test';

/**
 * A file that FAILS by throwing, nothing more — the committed counterpart of `heapRunaway.test.mjs` for `testMemoryCap.test.mjs` C2, which runs it through the real runner
 * path and proves a plain failure is not reported as a heap-cap hit. It is a file in the repository rather than code the test writes and runs. Like the runaway it sits one
 * level below `src/test`, outside what `discover()` reads, so no run picks it up by itself.
 */
test('fails', () => {
  throw new Error('a plain failure, not a cap hit');
});
