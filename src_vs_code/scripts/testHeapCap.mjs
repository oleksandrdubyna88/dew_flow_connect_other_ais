/**
 * The heap cap of every test process: the one place that says how large it is, how it is put into a child's environment, and how it is read back.
 *
 * <p>Why it exists (2026-12-05): one node test grew to 13.5 GB, the kernel's OOM killer ran, and WSL went down twice. Nothing bounded a test file, so the
 * machine was the bound. The owner's rule: "such code simply counts as a failure". A cap on V8's old space turns a runaway into a process that dies with
 * "JavaScript heap out of memory" (SIGABRT) while it is still small, and `heapCapReporter.mjs` names that death as the failure of its file.</p>
 *
 * <p>Pure over its arguments (the environment is passed in, never read from `process.env` and never changed), so the runners and the tests of this file all use the
 * one copy. `run-tests.mjs` binds the worker count and exports the bound `testEnv`.</p>
 *
 * <p>What it does NOT bound: memory V8's heap does not own (Buffers and ArrayBuffers, native addons, WebAssembly). A runaway of that kind still meets the outer limit
 * of the machine; this cap is for the commonest runaway, an object graph that grows.</p>
 */
import { totalmem } from 'node:os';

const MIB = 1024 * 1024;

/**
 * The smallest and the largest cap a run computes. The floor is low on purpose: a floor ABOVE a worker's share would lift its cap over what the machine can give it
 * (8 workers at 1024 MB on a 2 GB host), which is the failure this cap exists to prevent. The highest peak measured across the extension's 624 test files is 158 MB, so
 * 256 MB leaves every file room; the ceiling is 4 GB.
 */
export const MIN_HEAP_MB = 256;
export const MAX_HEAP_MB = 4096;

/** `--max-old-space-size=N` in either spelling V8 accepts for it (hyphens or underscores, `=` or a space). Global: every occurrence counts. */
const FLAG = /--max[-_]old[-_]space[-_]size(?:=|[ \t]+)(\d+)/g;

/**
 * What one test process may hold, in MB: half the machine's memory shared among the files that run at once, clamped to [256, 4096] (the cap is never above the share unless the share is below 256) —
 * `floor(totalMb / (2 * concurrency))`. Half, because the other half is the editor, the other sessions and the page cache.
 */
export function heapCapMb({ totalMb = totalmem() / MIB, concurrency }) {
  if (!Number.isInteger(concurrency) || concurrency < 1) {
    throw new TypeError(`heapCapMb needs the worker count (a whole number of at least 1), not ${concurrency}`);
  }
  return Math.min(MAX_HEAP_MB, Math.max(MIN_HEAP_MB, Math.floor(totalMb / (2 * concurrency))));
}

/** The smallest `--max-old-space-size` a NODE_OPTIONS string names, in MB, or `undefined` when it names none. */
export function capOf(nodeOptions) {
  const found = [...String(nodeOptions ?? '').matchAll(FLAG)].map((one) => Number(one[1]));
  return found.length === 0 ? undefined : Math.min(...found);
}

/**
 * A NEW environment for a test process: `base` with the heap cap in NODE_OPTIONS. `base` is not changed.
 *
 * <p>`capMb` is the explicit cap (the guarded runaway fixture's test passes a small one); without it the cap is {@link heapCapMb} of `totalMb` and `concurrency`.
 * A cap the environment already names stays when it is the smaller: the cap only ever LOWERS a limit someone set. The flag is written once, at the end, with the
 * smaller value, and any earlier spelling of it is taken out so that nothing depends on which of two flags V8 reads last.</p>
 */
export function testEnv(base, { capMb, totalMb, concurrency } = {}) {
  const wanted = capMb ?? heapCapMb({ totalMb, concurrency });
  if (!Number.isInteger(wanted) || wanted < 1) {
    throw new TypeError(`the heap cap must be a whole number of MB of at least 1, not ${wanted}`);
  }
  const existing = capOf(base.NODE_OPTIONS);
  const effective = existing === undefined ? wanted : Math.min(existing, wanted);
  const others = String(base.NODE_OPTIONS ?? '').replace(FLAG, ' ').trim().replace(/\s+/g, ' ');
  return { ...base, NODE_OPTIONS: `${others} --max-old-space-size=${effective}`.trim() };
}
