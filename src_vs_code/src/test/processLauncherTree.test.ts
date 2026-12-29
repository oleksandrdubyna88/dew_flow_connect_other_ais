import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { capture } from '../versionProbe';
import { GONE_WITHIN_MS, SKIP, goneWithin, reap } from './treeHelpers';
import { ownedTemp } from './ownedTemp';

test('a read given up on after its child has already exited still ends the descendant that holds its pipe', { skip: SKIP }, async () => {
  // The child is the `sh`; it writes the descendant's pid and EXITS at once, leaving `sleep` with the stdout pipe — so `close` never
  // comes, the cap or the cancel is what ends the read, and the leader the kill is aimed at is already gone.
  const folder = ownedTemp('coai-tree-kill');
  const pidFile = join(folder, 'grandchild.pid');
  let grandchild = 0;
  try {
    const written = (): boolean => existsSync(pidFile);
    const read = await capture(
      'sh',
      ['-c', 'sleep 300 & echo $! > "$1.tmp"; mv "$1.tmp" "$1"; exit 0', 'sh', pidFile],
      false, 60_000, written);
    grandchild = Number(readFileSync(pidFile, 'utf8'));

    assert.deepEqual([read.code, read.ended], [-1, 'stopped'], 'the read was meant to be cancelled, with the shell already gone');
    assert.ok(await goneWithin(grandchild, GONE_WITHIN_MS),
      `the descendant ${grandchild} outlived a cancelled read whose child had already exited`);
  } finally {
    reap(grandchild);
  }
});
