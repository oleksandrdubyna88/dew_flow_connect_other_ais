import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import childProcess from 'node:child_process';
import { test } from 'node:test';
import { launch, signalGroup } from '../processLauncher';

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

test('E2S-14: a process group id of 1 or less is never signalled (-1 would reach every process of the user)', (t) => {
  const sent: unknown[][] = [];
  t.mock.method(process, 'kill', (...args: unknown[]) => { sent.push(args); return true; });

  const answers = [1, 0, -1, -5, Number.NaN].map((pid) => signalGroup(pid, 'SIGTERM'));

  assert.deepEqual(sent, [], 'a signal was sent');
  assert.ok(answers.every((one) => one !== ''), 'each refusal says so');
});

test('E2S-14: the late SIGKILL is sent only to a group that still has a member', { skip: process.platform === 'win32' }, async (t) => {
  const handle = launch(process.execPath, ['-e', 'setInterval(() => {}, 1000)'], { killTree: true, killGroup: true, killGraceMs: 150 });
  const real = process.kill.bind(process);
  const sent: unknown[][] = [];
  t.mock.method(process, 'kill', (pid: number, signal?: string | number) => { sent.push([pid, signal]); return real(pid, signal as NodeJS.Signals); });
  await new Promise<void>((resolve) => { handle.onExit(() => { resolve(); }); handle.kill(); });

  await new Promise((resolve) => setTimeout(resolve, 400));

  assert.deepEqual(sent.filter((one) => one[1] === 'SIGKILL'), [], 'SIGKILL went to a group that had no member left (the id may belong to another process by now)');
  assert.ok(sent.some((one) => one[1] === 'SIGTERM'), 'the SIGTERM went to the group');
});
