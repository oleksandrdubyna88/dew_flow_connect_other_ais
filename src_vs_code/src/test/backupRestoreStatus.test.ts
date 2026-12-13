import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { RESTORE_STALE_MS, endedMark, isTerminal, parseRestoreStatus, restoreEndText, restoreProgressText, yetToTell } from '../backupRestoreStatus';

/** The durable status of a detached restore, read exactly (E4.S3 of `research/PLAN_data_folder_backup.md`): the server writes it, this reads it. */

const NOW = Date.parse('2026-12-13T12:00:00Z');
const RUN = { runId: 'r1', id: '2026-12-01T10-01-00Z', target: '/home/me/restored', startedUtc: '2026-12-13T11:59:00Z', filesPlaced: 3 };
const file = (more: Record<string, unknown>): string => JSON.stringify({ ...RUN, updatedUtc: '2026-12-13T11:59:58Z', ...more });

test('no file is none; a file that is no status, or has a state word that is none of the legal ones, is unreadable and lists them', () => {
  assert.deepEqual(parseRestoreStatus(undefined, NOW), { kind: 'none' });
  for (const content of ['', 'not json', '[]', '{}', file({ state: 'paused' }), file({ state: 3 })]) {
    const status = parseRestoreStatus(content, NOW);

    assert.equal(status.kind, 'unreadable', content);
    assert.match(status.kind === 'unreadable' ? status.why : '', /running, done, failed/u);
  }
});

test('a running file that said something a moment ago is running; one that has been silent for a minute is a restore that was killed', () => {
  const alive = parseRestoreStatus(file({ state: 'running' }), NOW);
  const killed = parseRestoreStatus(file({ state: 'running', updatedUtc: new Date(NOW - RESTORE_STALE_MS - 1).toISOString() }), NOW);
  const edge = parseRestoreStatus(file({ state: 'running', updatedUtc: new Date(NOW - RESTORE_STALE_MS).toISOString() }), NOW);
  const noTime = parseRestoreStatus(file({ state: 'running', updatedUtc: 'yesterday' }), NOW);

  assert.equal(alive.kind, 'running');
  assert.equal(killed.kind, 'interrupted');
  assert.equal(edge.kind, 'running', 'a minute exactly is not yet silence');
  assert.equal(noTime.kind, 'interrupted', 'a heartbeat nobody can read is no heartbeat');
  assert.equal(isTerminal(alive), false);
  assert.equal(isTerminal(killed), true);
});

test('done and failed carry what the server said; an end with no counts has them unknown, never 0', () => {
  const done = parseRestoreStatus(file({ state: 'done', endedUtc: '2026-12-13T11:59:59Z', sentence: '', files: 9, bytes: 4096 }), NOW);
  const bare = parseRestoreStatus(file({ state: 'done', endedUtc: 'x', files: -1, bytes: 'many' }), NOW);
  const failed = parseRestoreStatus(file({ state: 'failed', reason: 'verify-failed', sentence: 'A file failed its hash.', endedUtc: 'x' }), NOW);

  assert.deepEqual(done.kind === 'done' ? [done.files, done.bytes, done.target] : [], [9, 4096, '/home/me/restored']);
  assert.deepEqual(bare.kind === 'done' ? [bare.files, bare.bytes] : [], [undefined, undefined]);
  assert.deepEqual(failed.kind === 'failed' ? [failed.reason, failed.sentence] : [], ['verify-failed', 'A file failed its hash.']);
});

test('progress, the words of an end, and the mark of what was told', () => {
  const running = parseRestoreStatus(file({ state: 'running' }), NOW);
  const done = parseRestoreStatus(file({ state: 'done', endedUtc: 'x', files: 2, bytes: 10 }), NOW);
  const failed = parseRestoreStatus(file({ state: 'failed', reason: 'stalled', sentence: '', endedUtc: 'x' }), NOW);
  const interrupted = parseRestoreStatus(file({ state: 'running', updatedUtc: '2026-01-01T00:00:00Z' }), NOW);
  const counts = (files: number | undefined, bytes: number | undefined): string => `${files ?? '—'} files, ${bytes ?? '—'} bytes.`;

  assert.equal(restoreProgressText(running), '3 files placed into /home/me/restored…');
  assert.equal(restoreProgressText(parseRestoreStatus(file({ state: 'running', filesPlaced: undefined }), NOW)), 'Restoring into /home/me/restored…');
  assert.equal(restoreProgressText(done), '');
  assert.match(restoreEndText(done, counts)?.detail ?? '', /^2 files, 10 bytes\. Nothing was written to your live data folder/u);
  assert.match(restoreEndText(failed, counts)?.detail ?? '', /stalled .*target folder is as it was/u);
  assert.match(restoreEndText(interrupted, counts)?.title ?? '', /was interrupted/u);
  assert.equal(restoreEndText(running, counts), undefined);
  assert.equal(restoreEndText({ kind: 'none' }, counts), undefined);
  assert.equal(endedMark(done), 'r1:done');
  assert.equal(endedMark(running), '');
});

test('an end is told once: a reload that finds the same end already told says nothing, a new end or the first one is told, and a restore still running is not an end', () => {
  const done = parseRestoreStatus(file({ state: 'done', endedUtc: 'x', files: 2, bytes: 10 }), NOW);
  const other = parseRestoreStatus(file({ runId: 'r2', state: 'done', endedUtc: 'x' }), NOW);

  assert.equal(yetToTell(done, undefined), true, 'the window was closed when it ended: the result is read back and told');
  assert.equal(yetToTell(done, 'r1:done'), false);
  assert.equal(yetToTell(other, 'r1:done'), true);
  assert.equal(yetToTell(parseRestoreStatus(file({ state: 'running' }), NOW), undefined), false);
  assert.equal(yetToTell({ kind: 'none' }, undefined), false);
  assert.equal(yetToTell({ kind: 'unreadable', why: 'x' }, undefined), false);
});
