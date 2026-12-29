import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { AGY_ARGS, agyAdapter } from '../agyAdapter';
import { codexAdapter } from '../codexAdapter';

test('agy: the four flags are all there, each one bought with a measured failure', () => {
  assert.deepStrictEqual([...agyAdapter.argv({ resume: '', model: '', access: 'text' })], [...AGY_ARGS]);
  for (const flag of ['--mode', 'plan', '--disable-slash-commands', '--input-format', '--output-format']) {
    assert.ok(AGY_ARGS.includes(flag), `${flag} is gone`);
  }
});

test('codex: a thread id that is not a thread id is refused, because argv can reach a shell', () => {
  // On Windows `codex` is `codex.cmd`, and node will not spawn a `.cmd` without a shell — so the
  // resume id travels through `cmd.exe`. It arrives from another process's stdout, which makes it
  // untrusted input in a command line: `&`, `|` and `"` are the whole attack. A UUID is what the
  // vendor sends; anything else is not resumed. (codex and gemini, the code round.)
  for (const hostile of [
    '01a0851c & calc.exe',
    'id" | whoami',
    'a`b',
    'a$(id)',
    'a;b',
    '../../etc/passwd',
    '',
  ]) {
    assert.strictEqual(
      codexAdapter.classify(JSON.stringify({ type: 'thread.started', thread_id: hostile })).kind,
      'nothing',
      `a thread id was accepted: ${hostile}`,
    );
  }
});
