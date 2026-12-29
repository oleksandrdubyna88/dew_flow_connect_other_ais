import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { parseBackupStatus } from '../backupStatus';

/** E4.S2.T2 (the read half): the server's JSON, read exactly, and anything else refused whole. */

const STATUS = JSON.stringify({
  schedule: 'daily', problem: null, folder: 'V:\\b', home: 'V:\\b\\coai-backups\\default', hasSeries: true, seriesId: 's1', due: true, dueReason: 'daily',
  lastSuccess: { id: 'p1', startedUtc: '2026-12-12T05:00:00Z', endedUtc: '2026-12-12T05:01:00Z', files: 9, bytes: 4096, copiedFiles: 2, copiedBytes: 100, databaseEncoding: 'gzip' },
  lastAttempt: { runId: 'r1', result: 'failed', reason: 'stalled', sentence: 'Stopped.', startedUtc: 'x', endedUtc: '2026-12-12T06:00:00Z', failuresInARow: 2 },
  run: 'interrupted', running: { runId: 'r1', phase: 'copying', files: 3, bytes: 10, startedUtc: 'x', beatUtc: 'y' },
});

test('a status answer is read field by field', () => {
  const answer = parseBackupStatus(0, STATUS);

  assert.equal(answer.kind, 'status');
  if (answer.kind === 'status') {
    assert.equal(answer.status.schedule, 'daily');
    assert.equal(answer.status.problem, '', 'a null problem is no problem');
    assert.equal(answer.status.hasSeries, true);
    assert.equal(answer.status.lastSuccess?.copiedBytes, 100);
    assert.equal(answer.status.lastAttempt?.reason, 'stalled');
    assert.equal(answer.status.run, 'interrupted');
    assert.equal(answer.status.running?.phase, 'copying');
  }
});
