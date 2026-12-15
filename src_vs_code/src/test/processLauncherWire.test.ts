import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test, type TestContext } from 'node:test';
import { launch, type ProcessHandle } from '../processLauncher';

/**
 * The two options that the creds MCP client asks of the launcher (review WIRE-5 and WIRE-7), against REAL children: `onStdinError` (a write that fails after
 * `write()` has returned) and `maxLineChars` (the launcher's own line buffer is bounded). Both are additive: a caller that sets neither is the launcher as it was.
 *
 * <p>Every test has a real-time ceiling, so a hang is a failed test; nothing waits for it.</p>
 */

const NODE = process.execPath;
const CEILING = { timeout: 60_000 };

/** A child that closes its end of stdin (the descriptor itself: `process.stdin.destroy()` leaves it open), says so, and stays. */
const CLOSES_STDIN = 'require("fs").closeSync(0); process.stdout.write("closed\\n"); setInterval(() => undefined, 1000)';

/** The child is ended by its tree when the test is over, whatever the test did. */
function ending(t: TestContext, child: ProcessHandle): void {
  t.after(async () => { await child.terminate(); });
}

/** Resolves with the first line that satisfies `wanted`. */
function lineOf(child: ProcessHandle, wanted: (line: string) => boolean): Promise<string> {
  return new Promise((resolve) => {
    child.onLine((line) => { if (wanted(line)) { resolve(line); } });
  });
}

function closes(child: ProcessHandle): Promise<number> {
  return new Promise((resolve) => { child.onExit(resolve); });
}

test('WIRE-5: a write that fails AFTER write() returned (the child closed its stdin) is told to onStdinError, with a reason', CEILING, async (t) => {
  const reasons: string[] = [];
  let told: () => void = () => undefined;
  const failed = new Promise<void>((resolve) => { told = resolve; });
  const child = launch(NODE, ['-e', CLOSES_STDIN], {
    onStdinError: (reason) => { reasons.push(reason); told(); },
  });
  ending(t, child);
  await lineOf(child, (line) => line === 'closed');

  child.writeLine('one more line');
  await failed;

  assert.equal(reasons.length >= 1, true);
  assert.match(reasons[0] ?? '', /\S/u, 'the reason is words, not an empty string');
});

test('WIRE-5: without the option the same failure changes nothing for the caller: no throw, and the child is still ours to end', CEILING, async (t) => {
  const child = launch(NODE, ['-e', CLOSES_STDIN]);
  ending(t, child);
  await lineOf(child, (line) => line === 'closed');

  assert.doesNotThrow(() => { child.writeLine('one more line'); });
  const gone = closes(child);
  assert.deepEqual(await child.terminate(), { clean: true });
  await gone;
});

const SCRIPT = 'process.stdout.write("ok\\n" + "x".repeat(150)); setTimeout(() => process.stdout.write("tail\\nnext\\n"), 50);';

test('WIRE-7: with maxLineChars a line over the limit is dropped with its tail, and what comes after it is not framed: the lines before it stay', CEILING, async () => {
  const child = launch(NODE, ['-e', SCRIPT], { maxLineChars: 100 });
  const lines: string[] = [];
  child.onLine((line) => lines.push(line));

  await closes(child);

  assert.deepEqual(lines, ['ok'], 'the line of 150 characters, its end ("tail") and the line after it were not delivered');
});

test('WIRE-7: the same child with no maxLineChars delivers all of it: the option, and only the option, is what dropped the lines (the positive control)', CEILING, async () => {
  const child = launch(NODE, ['-e', SCRIPT]);
  const lines: string[] = [];
  child.onLine((line) => lines.push(line));

  await closes(child);

  assert.deepEqual(lines, ['ok', `${'x'.repeat(150)}tail`, 'next']);
});

test('WIRE-7: a line of exactly maxLineChars is a line; one character more is not; a last line with no newline is held to the same limit', CEILING, async () => {
  const run = async (script: string): Promise<string[]> => {
    const child = launch(NODE, ['-e', script], { maxLineChars: 100 });
    const lines: string[] = [];
    child.onLine((line) => lines.push(line));
    await closes(child);

    return lines;
  };

  assert.deepEqual(await run('process.stdout.write("y".repeat(100) + "\\n")'), ['y'.repeat(100)]);
  assert.deepEqual(await run('process.stdout.write("y".repeat(101) + "\\n")'), []);
  assert.deepEqual(await run('process.stdout.write("y".repeat(100))'), ['y'.repeat(100)], 'the unterminated last line at the limit is still delivered on close');
  assert.deepEqual(await run('process.stdout.write("y".repeat(101))'), []);
});
