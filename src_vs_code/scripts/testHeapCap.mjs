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

/**
 * NODE_OPTIONS as node itself splits it (`ParseNodeOptionsEnvVar`): a SPACE outside double quotes ends a token; a double quote opens or closes a quoted stretch and is
 * dropped from the token; inside quotes a backslash makes the next character literal. Each token comes with its place in the original text, so what is not ours is left
 * byte for byte. An unterminated quote or a trailing backslash is an error in node; here the token just ends with the text.
 */
function tokens(text) {
  const found = [];
  let inString = false;
  let current = '';
  let start = -1;
  for (let i = 0; i < text.length; i += 1) {
    let c = text[i];
    if (c === ' ' && !inString) {
      if (start >= 0) found.push({ start, end: i, text: current });
      start = -1;
      current = '';
      continue;
    }
    if (start < 0) start = i;
    if (c === '\\' && inString && i + 1 < text.length) {
      i += 1;
      c = text[i];
    } else if (c === '"') {
      inString = !inString;
      continue;
    }
    current += c;
  }
  if (start >= 0) found.push({ start, end: text.length, text: current });
  return found;
}

/**
 * `--max-old-space-size=N`, either spelling V8 accepts for it (hyphens or underscores). Node refuses a SEPARATE value for it ("illegal value for flag"), so
 * `--max-old-space-size 700` is not a cap and is left alone. A token only counts when it is the whole token: a quoted value that merely contains the text is a value.
 */
const CAP_TOKEN = /^--max[-_]old[-_]space[-_]size=(\d+)$/;

/** The tokens of `nodeOptions` that are the cap flag, with their value. */
const capTokens = (nodeOptions) => tokens(String(nodeOptions ?? '')).flatMap((one) => {
  const match = CAP_TOKEN.exec(one.text);
  return match === null ? [] : [{ ...one, mb: Number(match[1]) }];
});

/** The smallest cap a NODE_OPTIONS string names, in MB, or `undefined` when it names none. `=0` is V8's default (no limit): it is not a cap. */
export function capOf(nodeOptions) {
  const found = capTokens(nodeOptions).map((one) => one.mb).filter((mb) => mb > 0);
  return found.length === 0 ? undefined : Math.min(...found);
}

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

/**
 * A NEW environment for a test process: `base` with the heap cap in NODE_OPTIONS. `base` is not changed.
 *
 * <p>`capMb` is the explicit cap (the guarded runaway fixture's test passes a small one); without it the cap is {@link heapCapMb} of `totalMb` and `concurrency`.
 * A cap the environment already names stays when it is the smaller: the cap only ever LOWERS a limit someone set (a `=0`, V8's default, is no limit and is replaced).
 * Every earlier cap flag is taken out — with the spaces after it, or before it when it ends the text — and the flag is written once, at the end, with the smaller value,
 * so that nothing depends on which of two flags V8 reads last. Every other byte of NODE_OPTIONS, a quoted path's double spaces included, is kept.</p>
 */
export function testEnv(base, { capMb, totalMb, concurrency } = {}) {
  const wanted = capMb ?? heapCapMb({ totalMb, concurrency });
  if (!Number.isInteger(wanted) || wanted < 1) {
    throw new TypeError(`the heap cap must be a whole number of MB of at least 1, not ${wanted}`);
  }
  const text = String(base.NODE_OPTIONS ?? '');
  const existing = capOf(text);
  const effective = existing === undefined ? wanted : Math.min(existing, wanted);
  let others = text;
  for (const one of capTokens(text).reverse()) {
    let from = one.start;
    let to = one.end;
    while (others[to] === ' ') to += 1;
    if (to === others.length) while (from > 0 && others[from - 1] === ' ') from -= 1;
    others = others.slice(0, from) + others.slice(to);
  }
  const flag = `--max-old-space-size=${effective}`;
  return { ...base, NODE_OPTIONS: others === '' || others.endsWith(' ') ? `${others}${flag}` : `${others} ${flag}` };
}
