import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import childProcess from 'node:child_process';
import { test } from 'node:test';
import { launch } from '../processLauncher';

/**
 * Two rules of the launcher's kill (security verify of epoch 4 E2, story s2):
 * E2S-8, a tree kill by pid is not sent to a child that has already exited (Windows reuses pids), and the group kill of \`killGroup\` is OFF by default, so the
 * callers that never asked for it (the ssh and WSL readers, the version probe) are started and ended as before.
 */

test('E2S-8: on Windows, kill() of a child that has already exited does not start taskkill', async (t) => {
  const handle = launch(process.execPath, ['-e', 'process.exit(0)'], { killTree: true });
  await new Promise<void>((resolve) => { handle.onExit(() => { resolve(); }); });
  const started: string[] = [];
  t.mock.method(childProcess, 'spawn', (target: string) => { started.push(target); return { on() { return this; }, unref() { return this; } }; });
  const platform = Object.getOwnPropertyDescriptor(process, 'platform');
  Object.defineProperty(process, 'platform', { value: 'win32' });
  t.after(() => { if (platform !== undefined) { Object.defineProperty(process, 'platform', platform); } });

  handle.kill();

  assert.deepEqual(started, [], 'taskkill was started for a pid that no longer belongs to the child');
});

test('E2S-8: on Windows, kill() of a child that is still running does start taskkill for its tree', async (t) => {
  const handle = launch(process.execPath, ['-e', 'setInterval(() => {}, 1000)'], { killTree: true });
  t.after(() => { handle.kill(); });
  const started: string[] = [];
  t.mock.method(childProcess, 'spawn', (target: string) => { started.push(target); return { on() { return this; }, unref() { return this; } }; });
  const platform = Object.getOwnPropertyDescriptor(process, 'platform');
  Object.defineProperty(process, 'platform', { value: 'win32' });
  t.after(() => { if (platform !== undefined) { Object.defineProperty(process, 'platform', platform); } });

  handle.kill();

  assert.equal(started.length, 1);
  assert.match(started[0] ?? '', /taskkill\.exe$/u);
});
