import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { serverRunAt } from '../roundsDbRead';

test('the directory it is given is handed to the child as the root, with no side', () => {
  // The unambiguity the doc claims: a path that already carries its side resolves to itself when no
  // side is named, so a side cannot be applied twice. Asserted by running a child that prints what
  // it was given.
  const run = serverRunAt(process.execPath, '/mnt/nas/coai/windows');

  return run(
    ['-e', 'process.stdout.write(`${process.env.COAI_DATA_DIR}|${process.env.COAI_DATA_SIDE ?? ""}`)'],
    10_000,
  ).then(({ code, output }) => {
    assert.equal(code, 0);
    assert.equal(output, '/mnt/nas/coai/windows|');
  });
});
