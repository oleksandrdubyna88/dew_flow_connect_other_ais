import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { parseBackupStatus, parseModeAnswer, restorePointsOf } from '../backupStatus';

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

test('exit 64 is an older binary; any other exit, or a non-status object, is unanswered and says why', () => {
  assert.deepEqual(parseBackupStatus(64, ''), { kind: 'old' });
  assert.match(JSON.stringify(parseBackupStatus(70, '{}')), /exited 70/u);
  assert.match(JSON.stringify(parseBackupStatus(0, 'not json')), /not a status/u);
  assert.match(JSON.stringify(parseBackupStatus(0, '[]')), /not a status/u);
  assert.match(JSON.stringify(parseBackupStatus(0, '{"schedule":"daily"}')), /not a status/u);
});

test('a run word that is neither live nor interrupted is no run, never a live one', () => {
  const answer = parseBackupStatus(0, JSON.stringify({ schedule: 'off', folder: '', run: 'stuck' }));

  assert.equal(answer.kind === 'status' ? answer.status.run : 'x', 'none');
});

test('a mode answer carries its result, reason, sentence and counts; 64 is an older binary; a body with no result is unanswered', () => {
  const answered = parseModeAnswer(0, '{"result":"started","runId":"r9","home":"/h","files":3,"bytes":9}');

  assert.deepEqual(answered.kind === 'answered' ? [answered.answer.result, answered.answer.runId, answered.answer.home, answered.answer.files, answered.answer.bytes] : [], ['started', 'r9', '/h', 3, 9]);
  assert.deepEqual(parseModeAnswer(64, 'unknown argument'), { kind: 'old' });
  assert.equal(parseModeAnswer(78, '').kind, 'unanswered');
  assert.equal(parseModeAnswer(78, '{"reason":"x"}').kind, 'unanswered');
});

test('restore points are listed as given, and a point with no id is left out', () => {
  const read = parseModeAnswer(0, '{"result":"list","points":[{"id":"b","startedUtc":"2026-12-12T05:00:00Z","files":2,"bytes":5},{"startedUtc":"x"},"junk"],"skipped":[]}');
  const points = read.kind === 'answered' ? restorePointsOf(read.answer) : [];

  assert.deepEqual(points.map((one) => [one.id, one.files, one.bytes]), [['b', 2, 5]]);
  assert.deepEqual(restorePointsOf({ code: 0, result: 'list', reason: '', sentence: '', runId: '', home: '', files: 0, bytes: 0, fields: {} }), []);
});
