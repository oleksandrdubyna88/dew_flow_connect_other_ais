/**
 * A `node --test` reporter that says, in one line naming the file, why a test FILE died of its limits — and that the death is a failure, never a retry.
 *
 * <p>A test process that hits its heap cap is aborted by V8 (SIGABRT, exit code 134 on Linux): node reports it as "test failed" with a wall of native stack
 * and nothing that names the cause. The runners (`run-tests.mjs`, `run-contract.mjs`, `scripts/run-lib-tests.mjs`) start this reporter beside `spec`, on stderr,
 * through `nodeTestArgs`; it reads the same events and adds ONE line per file at the moment it fails, and the same lines again at the end of the run, where a long
 * log's reader looks. It only reports: the exit status stays node's (a failed file is 1), and nothing here starts anything, so nothing is retried.</p>
 *
 * <p>The cap named in the line is the one in the NODE_OPTIONS this process was started with — the one every test process of the run inherited.</p>
 */
import { basename, resolve } from 'node:path';
import { capOf } from './testHeapCap.mjs';

/** What V8 writes to stderr as it gives up (both spellings it has had). */
const HEAP_DEATH = /JavaScript heap out of memory|Reached heap limit/;

/** The signal and the exit code ANY abort ends a process with, on Linux and macOS: V8's heap exhaustion among them, which only the text above tells from the rest. */
const ABORT_SIGNAL = 'SIGABRT';
const ABORT_EXIT_CODE = 134;

/** `null`, or the line for a test FILE that failed as a whole process (`seenHeapText`: its stderr had V8's words). */
export function lineFor(data, { seenHeapText = false, cap } = {}) {
  const file = data.file === undefined ? undefined : basename(data.file);
  const error = data.details?.error;
  // A file's own failure is named by its path as node was given it (relative or absolute) — a test inside the file has a name of its own.
  const named = data.file !== undefined && (data.name === file || resolve(data.name) === resolve(data.file));
  if (file === undefined || !named || error === undefined || error === null) return null;
  if (error.failureType === 'testTimeoutFailure') {
    return `${file}: stopped by the runner's timeout — a test that does not end fails`;
  }
  const processLevel = 'exitCode' in error || 'signal' in error;
  if (!processLevel) return null;
  // The heap-cap line is for V8's own words and nothing else: SIGABRT and exit 134 are what ANY abort looks like (an assertion in a native addon, `process.abort()`).
  if (seenHeapText) {
    const where = cap === undefined ? 'its heap cap' : `the ${cap} MB heap cap`;
    return `${file}: stopped at ${where} — a test that grows without bound fails`;
  }
  if (error.signal === ABORT_SIGNAL) return `${file}: aborted (${ABORT_SIGNAL}) without a heap-limit message`;
  if (error.exitCode === ABORT_EXIT_CODE) return `${file}: aborted (exit code ${ABORT_EXIT_CODE}) without a heap-limit message`;
  if (error.signal === 'SIGKILL') {
    return `${file}: killed (SIGKILL) beyond the heap cap — memory the cap does not bound, or a limit outside the runner; a test that outgrows its machine fails`;
  }
  return null;
}

/** The reporter over `source` (node's event stream), with the environment it was started in. */
export async function* report(source, env = process.env) {
  const cap = capOf(env.NODE_OPTIONS);
  const heapText = new Set();
  const lines = [];
  for await (const event of source) {
    if (event.type === 'test:stderr' && HEAP_DEATH.test(String(event.data.message))) {
      heapText.add(event.data.file);
    } else if (event.type === 'test:fail') {
      const line = lineFor(event.data, { seenHeapText: heapText.has(event.data.file), cap });
      if (line !== null) {
        lines.push(line);
        yield `${line}\n`;
      }
    }
  }
  if (lines.length > 0) {
    yield `\n${lines.length} test file(s) stopped by a limit:\n${lines.map((line) => `  ${line}`).join('\n')}\n`;
  }
}

export default async function* heapCapReporter(source) {
  yield* report(source, process.env);
}
