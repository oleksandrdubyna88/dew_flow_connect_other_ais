import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { RESTORE_FOLLOW_MS, RESTORE_UNREADABLE_LIMIT, followRestore } from '../backupRestoreFollow';
import type { RestoreStatus } from '../backupRestoreStatus';

/** Following a detached restore through its durable file: every read is a status, the loop ends on an end, an interruption, or a file that cannot be read — and never runs for ever. */

const RUN = { runId: 'r1', id: 'p', target: '/t', startedUtc: 's', filesPlaced: 1 };
const running = (at: number): string => JSON.stringify({ state: 'running', ...RUN, updatedUtc: new Date(at).toISOString() });
const done = JSON.stringify({ state: 'done', ...RUN, updatedUtc: 'u', endedUtc: 'e', files: 2, bytes: 3, sentence: '' });

interface Bed {
  readonly seen: RestoreStatus[];
  readonly sleeps: number[];
  readonly ports: Parameters<typeof followRestore>[0];
}

function bed(reads: ReadonlyArray<string | undefined | Error>, stopAfter = Number.POSITIVE_INFINITY): Bed {
  const seen: RestoreStatus[] = [];
  const sleeps: number[] = [];
  let index = 0;
  const clock = Date.parse('2026-12-13T12:00:00Z');

  return {
    seen, sleeps,
    ports: {
      read: () => {
        const next = reads[Math.min(index, reads.length - 1)];
        index += 1;

        return next instanceof Error ? Promise.reject(next) : Promise.resolve(next);
      },
      now: () => clock,
      sleep: (ms) => { sleeps.push(ms); return Promise.resolve(); },
      seen: (status) => { seen.push(status); },
      stopped: () => index >= stopAfter,
    },
  };
}

test('it reads every 2 s while the restore lives and returns the end it finds, telling every status it read', async () => {
  const at = Date.parse('2026-12-13T12:00:00Z');
  const b = bed([running(at), running(at), done]);

  const ended = await followRestore(b.ports);

  assert.equal(ended.kind, 'done');
  assert.deepEqual(b.seen.map((one) => one.kind), ['running', 'running', 'done']);
  assert.deepEqual(b.sleeps, [RESTORE_FOLLOW_MS, RESTORE_FOLLOW_MS], 'no sleep after the end');
});

test('a restore found interrupted ends the follow at once: nothing will change', async () => {
  const b = bed([running(Date.parse('2026-12-13T11:00:00Z'))]);

  assert.equal((await followRestore(b.ports)).kind, 'interrupted');
  assert.deepEqual(b.sleeps, []);
});

test('a file that cannot be read is tried again, bounded: a read that throws, no file, and a file that is no status count the same', async () => {
  for (const bad of [new Error('EACCES'), undefined, 'garbage'] as const) {
    const b = bed([bad]);

    const ended = await followRestore(b.ports);

    assert.equal(ended.kind, 'unreadable', String(bad));
    assert.match(ended.kind === 'unreadable' ? ended.why : '', new RegExp(`${RESTORE_UNREADABLE_LIMIT} times in a row`, 'u'));
    assert.equal(b.seen.length, RESTORE_UNREADABLE_LIMIT);
  }
});

test('one good read between bad ones resets the count; a window that is closing stops the follow', async () => {
  const at = Date.parse('2026-12-13T12:00:00Z');
  const flaky = bed([...Array.from({ length: RESTORE_UNREADABLE_LIMIT - 1 }, () => undefined), running(at), ...Array.from({ length: RESTORE_UNREADABLE_LIMIT - 1 }, () => undefined), done]);

  assert.equal((await followRestore(flaky.ports)).kind, 'done', 'the limit is of reads in a row');

  const closing = bed([running(at)], 3);
  const last = await followRestore(closing.ports);

  assert.equal(closing.seen.length, 3);
  assert.equal(last.kind, 'running', 'it stops where it was; the restore itself goes on without this window');
});
