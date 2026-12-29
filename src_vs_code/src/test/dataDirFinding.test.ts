import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { resolve } from 'node:path';
import { test } from 'node:test';

import { dataDirFinding } from '../dataDir';

/**
 * A NAMED data directory that does not exist is always red (research/PLAN_paths_per_side.md E5.7; decided with the operator,
 * D3): the finding beside `whereData`, pure over the chosen storage and what the disk said about its ROOT.
 */

const ROOT = resolve('/srv/coai');

test('a named root that is not there is a MISSING finding about the data directory, in the error tone', () => {
  const finding = dataDirFinding({ root: ROOT, source: 'this side' }, 'absent', 'windows');

  assert.deepEqual(finding, {
    key: 'coai.dataDirectory', place: 'setup/mcp', value: ROOT, family: 'windows', state: 'missing', owner: '',
  }, 'a named Z:\\coai that does not exist yields no finding today — only the quiet "is not there yet" note');
});
