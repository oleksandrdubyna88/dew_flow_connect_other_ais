import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { forgetFindingsBoard, publishFindings } from '../findingsBoard';
import { appendLine } from '../jsonlLedger';
import { familyOf } from '../pathFamily';
import { type PathFinding } from '../pathFindings';
import { ownedTemp } from './ownedTemp';

/**
 * The notifications ledgers against a real directory.
 *
 * <p>`notifications.ts` decides what a record MEANS and is tested without a disk. Neither that
 * suite nor any page test calls the functions that touch the filesystem, so a regression in the
 * path, in the backwards read or in the shared appender could pass everything else while the page
 * stayed empty — which is the gap `chatDoorsFile.test.ts` was written for on the ledger next
 * door.</p>
 */

function home(): string {
  return ownedTemp('coai-notes');
}

// ---------- the storage-write policy (research/PLAN_paths_per_side.md E5.0) ----------

/** The finding the host publishes when this window's NAMED data root is not there. */
function missingRoot(root: string): PathFinding {
  return { key: 'coai.dataDirectory', place: 'setup/mcp', value: root, family: familyOf(process.platform), state: 'missing', owner: '' };
}

test('every ledger appended under the missing named root is refused and counted, and the root stays absent', async () => {
  const dir = home();
  const gone = join(dir, 'gone');
  forgetFindingsBoard();
  publishFindings([missingRoot(gone)]);
  try {
    let told: unknown;
    await appendLine(join(gone, 'chat-usage.jsonl'), 'line\n', 'a chat turn', { onFailure: (reason) => { told = reason; } });

    assert.equal(existsSync(gone), false, 'the chat ledger created the missing root');
    assert.match(String(told), /was not found on this machine/u);
  } finally {
    forgetFindingsBoard();
    rmSync(dir, { recursive: true, force: true });
  }
});
