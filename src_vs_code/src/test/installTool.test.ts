import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { runTool } from '../installTool';
import { SKIP } from './treeHelpers';

test('a tool that exits non-zero throws, naming the step, the exit code and what the tool said', { skip: SKIP }, async () => {
  await assert.rejects(runTool('sh', ['-c', 'echo "no space left" >&2; exit 3'], 'extracting the archive'), (reason: unknown) =>
    reason instanceof Error && /^extracting the archive failed: exit 3: no space left/u.test(reason.message));
});
