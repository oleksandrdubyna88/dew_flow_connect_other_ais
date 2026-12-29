import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { existsSync, readFileSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { setTimeout as after } from 'node:timers/promises';
import { capture } from '../versionProbe';

/**
 * The launcher and `capture`, widened for the remote reader (E2.S2, X8) — against REAL children, as `captureStops.test.ts`
 * does, because what is asserted is that a process goes away and not that we called `kill`.
 *
 * <p>One new file on purpose: the existing tests of `capture`, `launch` and `roundsDbRead` stay byte for byte, which is
 * the proof that the widening changed nothing for the callers of today.</p>
 */

const NODE = process.execPath;

/** The run folder this test run owns (`inRunFolder.cjs` has checked it is set). */
function runFolder(): string {
  const folder = process.env['COAI_TEST_RUN_FOLDER'];
  assert.ok(folder !== undefined && folder.length > 0, 'the run folder is not set');

  return folder;
}

/** Whether a process with this pid is still there (signal 0 only asks). */
function alive(pid: number): boolean {
  try {
    process.kill(pid, 0);

    return true;
  } catch {
    return false;
  }
}

test('S2-T22: a child past the limit is gone', async () => {
  const pidFile = join(runFolder(), `pid-${randomUUID()}`);
  const writesItsPid = ['-e', 'require("node:fs").writeFileSync(process.argv[1], String(process.pid)); setInterval(() => {}, 1000);', pidFile];

  // 1 s rather than the spec's 150 ms: a slow worker could expire the cap before node had written the file.
  const answer = await capture(NODE, writesItsPid, false, 1_000, undefined, undefined, '', { killTree: true });

  assert.equal(answer.ended, 'timeout');
  let pid = 0;
  try {
    // The read is inside the try, and bounded: a file that is not there yet must not skip the cleanup below.
    const written = Date.now() + 5_000;
    while (!existsSync(pidFile) && Date.now() < written) {
      await after(50);
    }
    pid = Number(readFileSync(pidFile, 'utf8'));
    assert.ok(pid > 0, 'the child did not write its pid');
    const deadline = Date.now() + 5_000;
    while (alive(pid) && Date.now() < deadline) {
      await after(50);
    }
    assert.equal(alive(pid), false, 'a timed-out ssh was left running');
  } finally {
    // Whatever the verdict, no child of this test outlives it (a break-it that removes the kill must not hang the run).
    if (pid > 0 && alive(pid)) {
      process.kill(pid, 'SIGKILL');
    }
    rmSync(pidFile, { force: true });
  }
});
