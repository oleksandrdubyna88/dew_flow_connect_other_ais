import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { WriteCount, quietTogether, readStillFresh } from '../writeCount';
import { WriteQueue } from '../writeQueue';
import { settledWrites } from '../settledWrites';

/**
 * The count of writes over ALL the queues, and what a paint does with it (`research/PLAN_typing_keeps_the_text.md`, point 4): a render waits
 * until every queue is quiet together, notes the count, reads the settings, and does not paint from them when a write was queued since.
 */

test('a write queued after the count was noted makes what was read stale', () => {
  const count = new WriteCount();
  const noted = count.count;

  count.note();

  assert.equal(count.since(noted), true);
  assert.equal(count.since(count.count), false);
});

test('every kind of queue counts the write when it is queued, not when it lands', async () => {
  const count = new WriteCount();
  const panel = new WriteQueue(count);
  const typed = settledWrites<string>({ apply: () => Promise.resolve(false), render: () => undefined, report: () => undefined, fieldOf: () => 'box', count });

  panel.enqueue(() => Promise.resolve());
  void panel.run(() => Promise.resolve());
  const keystroke = typed.queue('a');

  assert.equal(count.count, 3, 'a write was not counted until it had landed');
  await typed.flush();
  await keystroke;
});

test('quietTogether returns once nothing was queued during a full pass of the waits, and gives that count', async () => {
  const count = new WriteCount();
  let passes = 0;
  const wait = async (): Promise<void> => { passes += 1; await Promise.resolve(); };

  const noted = await quietTogether(count, [wait, wait]);

  assert.equal(noted, count.count);
  assert.equal(passes, 2, 'a quiet start cost more than one pass over the queues');
});

test('a write queued while the second queue was being waited for is waited for too', async () => {
  const count = new WriteCount();
  const log: string[] = [];
  let first = 0;
  const panel = async (): Promise<void> => { first += 1; log.push(`panel ${first}`); };
  const roles = async (): Promise<void> => { if (first === 1) { count.note(); log.push('write queued'); } await Promise.resolve(); };

  const noted = await quietTogether(count, [panel, roles]);

  assert.deepStrictEqual(log, ['panel 1', 'write queued', 'panel 2'], log.join(' | '));
  assert.equal(noted, count.count, 'the count noted is not the count the queues were quiet at');
});

test('steady writes cannot hold the wait for ever: it is bounded', async () => {
  const count = new WriteCount();
  let passes = 0;
  const busy = async (): Promise<void> => { passes += 1; count.note(); await Promise.resolve(); };

  await quietTogether(count, [busy], 4);

  assert.equal(passes, 4);
});

test('a read is fresh while no write was queued since, and always once the retries are spent', () => {
  const count = new WriteCount();
  const noted = count.count;
  assert.equal(readStillFresh(count, noted, 3), true);

  count.note();

  assert.equal(readStillFresh(count, noted, 3), false, 'a paint went ahead with settings older than a queued write');
  assert.equal(readStillFresh(count, noted, 0), true, 'steady writes starved the paint for ever');
});
