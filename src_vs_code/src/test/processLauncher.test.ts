import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { tempRoot } from './tempRoot';
import { ProcessHandle, launch, workingDirectory } from '../processLauncher';

/**
 * The launcher, against REAL children.
 *
 * <p>A fake would pass every one of these and prove nothing: what is being asserted is how node's
 * own streams behave — a line arriving in two chunks, a `close` that carries the last unterminated
 * line, a spawn that fails asynchronously with `ENOENT`. Those are the behaviours the old inline
 * spawn was written against, and a stub would encode today's belief about them rather than the
 * fact.</p>
 *
 * <p>Children are `process.execPath -e …`: node is certainly present, since it is running this.</p>
 */

const NODE = process.execPath;

/** Wait for a handle to end, however it ends. Rejects on a timeout so a hang names itself. */
function ended(child: ProcessHandle, whatFor: string, ms = 10_000): Promise<{ code?: number; error?: string }> {
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error(`${whatFor}: nothing arrived within ${ms} ms`)), ms);
    child.onExit((code) => {
      clearTimeout(timer);
      resolve({ code });
    });
    child.onError((error) => {
      clearTimeout(timer);
      resolve({ error });
    });
  });
}

test('a line split across two chunks arrives whole, and once', async () => {
  const child = launch(NODE, [
    '-e',
    'process.stdout.write("first half, "); setTimeout(() => process.stdout.write("second half\\n"), 60);',
  ]);
  const lines: string[] = [];
  child.onLine((line) => lines.push(line));

  await ended(child, 'the split-line child');

  assert.deepStrictEqual(lines, ['first half, second half']);
});

test('a multi-byte character split across two chunks survives', async () => {
  // The passages this launcher exists to carry are routinely Russian. Decoding each chunk on its own
  // turns a Cyrillic character straddling the boundary into two replacement characters, silently.
  // (gemini, the code round.)
  const child = launch(NODE, [
    '-e',
    'const b = Buffer.from("Проверяющие\\n", "utf8");'
      + ' process.stdout.write(b.subarray(0, 5)); setTimeout(() => process.stdout.write(b.subarray(5)), 80);',
  ]);
  const seen: string[] = [];
  child.onLine((line) => seen.push(line));

  await ended(child, 'the Cyrillic child');

  assert.deepStrictEqual(seen, ['Проверяющие']);
  assert.ok(!seen.join('').includes('\uFFFD'), 'the text came back with replacement characters in it');
});

test('a shell is never pointed at the opened workspace by omission', () => {
  const workspace = process.cwd();

  assert.strictEqual(workingDirectory(true, undefined), tempRoot(), 'a shell inherited the workspace');
  assert.notStrictEqual(workingDirectory(true, undefined), workspace);
  assert.strictEqual(workingDirectory(true, 'C:/chosen'), 'C:/chosen', 'an explicit choice was overridden');
  assert.strictEqual(workingDirectory(false, undefined), undefined, 'a non-shell child was moved for no reason');
});

/**
 * A child that writes a great deal, with nobody listening to its lines.
 *
 * <p>Reported 2026-09-09 as three separate complaints about the Review rounds page — no findings, no
 * accepted/rejected counts, and window buttons that would not switch. One cause: `coai-mcp --log`
 * answers 4.9 MB in 368 ms, and the launcher took **19.7 seconds** to fire `close` afterwards, past
 * the 8-second cap in `capture`, which then answered `(-1, '')` and threw the whole payload away.</p>
 *
 * <p>The cost was `replayingFan` holding an unread value by rebuilding its array: `held = [...held,
 * value]`, once per line. Measured on the shape alone — 130 000 emits cost **64.09 s** that way and
 * **0.01 s** with an append. Nobody subscribes to `onLine` on this path, so every line paid it.</p>
 *
 * <p>The assertion is wall-clock on purpose. There is no unit smaller than "it finished" that would
 * have caught this: every line was delivered, in order, with the right content — only late.</p>
 */
test('a child that writes many lines nobody reads still finishes promptly', async () => {
  const LINES = 40_000;
  const child = launch(NODE, [
    '-e',
    `for (let i = 0; i < ${LINES}; i++) console.log('line ' + i + ' of something a probe never reads');`,
  ]);

  // Deliberately NOT subscribing to onLine — that is the path `capture` takes, and the one that was
  // quadratic. stdout is read because a caller that wants the whole output does exactly this.
  let chars = 0;
  child.onStdout((chunk) => { chars += chunk.length; });

  const started = Date.now();
  const finished = await ended(child, 'a child writing many lines');
  const took = Date.now() - started;

  assert.equal(finished.code, 0, 'the child itself is fine; it is the launcher that was slow');
  assert.ok(chars > LINES * 10, `all of it arrived: ${chars} characters`);
  assert.ok(took < 4_000, `it took ${took} ms — the fan is rebuilding its buffer per line again`);
});

test('and keeps everything else it would have inherited', async () => {
  // The whole environment, not the two keys: a replaced environment is a child that cannot find its
  // own runtime, and the failure is a spawn error rather than a wrong answer.
  //
  // Set BEFORE the launch. A child's environment is taken when it is SPAWNED, not when it runs —
  // setting it after `launch` returned made this test fail for a reason that had nothing to do with
  // the seam it covers.
  process.env['COAI_LAUNCHER_PROBE'] = 'still here';
  const child = launch(NODE, [
    '-e',
    'process.stdout.write(JSON.stringify({ side: process.env.COAI_DATA_SIDE ?? "", inherited: process.env.COAI_LAUNCHER_PROBE ?? "" }))',
  ], { env: { COAI_DATA_SIDE: 'windows' } });
  let said = '';
  child.onStdout((chunk) => { said += chunk; });

  try {
    await ended(child, 'the child asked what it inherited');
  } finally {
    delete process.env['COAI_LAUNCHER_PROBE'];
  }

  assert.deepEqual(JSON.parse(said), { side: 'windows', inherited: 'still here' });
});
