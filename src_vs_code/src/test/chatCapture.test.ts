import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  ran,
} from '../selectionCapture';

/** A process handle that does nothing until a test makes it do something. */
function fakeChild(): {
  handle: Parameters<typeof ran>[0];
  exit(code: number): void;
  fail(reason: string): void;
  killed(): boolean;
} {
  let onExit: (code: number) => void = () => undefined;
  let onError: (reason: string) => void = () => undefined;
  let wasKilled = false;

  return {
    handle: {
      pid: 1,
      writeLine: () => true,
      writeAndEnd: () => true,
      onStdout: () => () => undefined,
      onLine: () => () => undefined,
      onExit: (listener) => {
        onExit = listener;
      },
      onError: (listener) => {
        onError = listener;
      },
      stderrTail: () => 'the helper said this',
      kill: () => {
        wasKilled = true;
      },
      terminate: () => {
        wasKilled = true;

        return Promise.resolve({ clean: true });
      },
    },
    exit: (code) => onExit(code),
    fail: (reason) => onError(reason),
    killed: () => wasKilled,
  };
}

test('ran kills a helper that outlives the cap, and calls it a timeout rather than a failure', async () => {
  const hung = fakeChild();
  let fire: () => void = () => undefined;

  const outcome = ran(hung.handle, (_ms, run) => {
    fire = run;

    return () => undefined;
  }, 6000);
  fire();
  const said = await outcome;

  assert.strictEqual(said.phase, 'timedOut');
  assert.match(said.refusal, /6000 ms/);
  assert.match(said.refusal, /the helper said this/, 'what the helper printed before it hung was dropped');
  assert.ok(hung.killed(), 'a helper past its cap was left running');
  // The exit that follows the kill must not overwrite the answer already given.
  hung.exit(0);
  assert.strictEqual((await outcome).phase, 'timedOut');
});
