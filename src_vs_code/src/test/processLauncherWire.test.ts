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

test('WIRE-5: without the option the same failure changes nothing for the caller: no throw, and the child is still ours to end', CEILING, async (t) => {
  const child = launch(NODE, ['-e', CLOSES_STDIN]);
  ending(t, child);
  await lineOf(child, (line) => line === 'closed');

  assert.doesNotThrow(() => { child.writeLine('one more line'); });
  const gone = closes(child);
  assert.deepEqual(await child.terminate(), { clean: true });
  await gone;
});
