import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { runTool, whyNot } from '../installTool';
import { ownedTemp } from './ownedTemp';
import { SKIP, alive, reap } from './treeHelpers';

/**
 * What the installer sees of one helper program (`tar`, `chmod`): a success is silence, anything else is a thrown `Error` that names the step and why, and a
 * tool that is still running at its ceiling has its whole tree ended before the answer. Real programs, like the launcher's own tests.
 */

test('a tool that succeeds is silence', { skip: SKIP }, async () => {
  await runTool('sh', ['-c', 'exit 0'], 'running the tool');
});

test('a tool that exits non-zero throws, naming the step, the exit code and what the tool said', { skip: SKIP }, async () => {
  await assert.rejects(runTool('sh', ['-c', 'echo "no space left" >&2; exit 3'], 'extracting the archive'), (reason: unknown) =>
    reason instanceof Error && /^extracting the archive failed: exit 3: no space left/u.test(reason.message));
});

test('a tool that cannot be started throws, saying it did not start', { skip: SKIP }, async () => {
  await assert.rejects(runTool('coai-no-such-tool-7e3a', [], 'chmod +x'), (reason: unknown) =>
    reason instanceof Error && /^chmod \+x failed: not-started/u.test(reason.message));
});

test('a tool still running at its ceiling throws timeout — and its descendant is gone by the time it does', { skip: SKIP }, async () => {
  const pidFile = join(ownedTemp('coai-install-tool'), 'descendant.pid');
  let descendant = 0;
  try {
    await assert.rejects(
      runTool('sh', ['-c', 'sleep 300 & echo $! > "$1.tmp"; mv "$1.tmp" "$1"; wait', 'sh', pidFile], 'extracting the archive', 1_500),
      (reason: unknown) => reason instanceof Error && /^extracting the archive failed: timeout/u.test(reason.message));
    assert.ok(existsSync(pidFile), 'the fixture is wrong: the shell never published the descendant\'s pid');
    descendant = Number(readFileSync(pidFile, 'utf8'));

    assert.equal(alive(descendant), false, `the tool's descendant ${descendant} outlived the ceiling: the answer came before the tree was gone`);
  } finally {
    reap(descendant);
  }
});

test('whyNot names the end or the exit code, then what the tool said', () => {
  assert.equal(whyNot({ code: -1, output: '', ended: 'timeout' }), 'timeout');
  assert.equal(whyNot({ code: 2, output: '', stderrTail: ' oops \n' }), 'exit 2: oops');
  assert.equal(whyNot({ code: 2, output: '' }), 'exit 2');
});
