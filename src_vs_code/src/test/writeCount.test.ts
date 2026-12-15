import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CountForwarder, WriteCount, paintDecision, quietTogether } from '../writeCount';
import { DeferredRender, renderFresh } from '../freshRender';
import { PageClock } from './panelPageHarness';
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

test('the bounded wait answers the count its LAST pass started at, so a write queued during that pass makes the read stale', async () => {
  const count = new WriteCount();
  const busy = async (): Promise<void> => { count.note(); await Promise.resolve(); };

  const noted = await quietTogether(count, [busy], 3);

  assert.equal(noted, 2, 'the count after the last pass included a write the read never saw');
  assert.equal(paintDecision(count, noted, 0, true), 'later');
});

test('steady writes cannot hold the wait for ever: it is bounded', async () => {
  const count = new WriteCount();
  let passes = 0;
  const busy = async (): Promise<void> => { passes += 1; count.note(); await Promise.resolve(); };

  await quietTogether(count, [busy], 4);

  assert.equal(passes, 4);
});

test('the decision: paint while nothing was queued since, or when nobody can have typed; else again, and later once the retries are spent', () => {
  const count = new WriteCount();
  const noted = count.count;
  assert.equal(paintDecision(count, noted, 3, true), 'paint');

  count.note();

  assert.equal(paintDecision(count, noted, 3, true), 'again', 'a paint went ahead with settings older than a queued write');
  assert.equal(paintDecision(count, noted, 1, true), 'again');
  assert.equal(paintDecision(count, noted, 0, true), 'later', 'the retries were spent and the old text was painted over a page somebody may have typed in');
  assert.equal(paintDecision(count, noted, 3, false), 'paint', 'a document never painted waited for a write');
  assert.equal(paintDecision(count, noted, 0, false), 'paint', 'a document never painted was left blank');
});

/** A timer of the test: a clock the test moves, and what was armed and cleared. */
function timerRig() {
  const clock = new PageClock();
  const armed: number[] = [];
  const cleared: number[] = [];
  const timers = {
    set: (run: () => void, ms: number): unknown => { armed.push(ms); return clock.setTimeout(run, ms); },
    clear: (timer: unknown): void => { cleared.push(1); clock.clearTimeout(timer as number); },
  };

  return { clock, armed, cleared, timers };
}

test('the deferred render: one timer however often it is asked, which fires once and can be asked again', () => {
  const { clock, armed, timers } = timerRig();
  let rendered = 0;
  const later = new DeferredRender(() => { rendered += 1; }, 1000, timers);

  later.ask();
  later.ask();
  later.ask();
  assert.deepEqual(armed, [1000], 'steady writes armed a timer each');
  clock.advance(999);
  assert.equal(rendered, 0);
  clock.advance(1);
  assert.equal(rendered, 1);

  later.ask();
  clock.advance(1000);
  assert.deepEqual([armed.length, rendered], [2, 2], 'a spent timer was never armed again');
});

test('the deferred render is dropped with the panel', () => {
  const { clock, timers } = timerRig();
  let rendered = 0;
  const later = new DeferredRender(() => { rendered += 1; }, 1000, timers);
  later.ask();

  later.dispose();
  clock.advance(5000);

  assert.equal(rendered, 0, 'a render ran after the panel was gone');
});

/** The render, with writes arriving during EVERY read: what is painted, and when. */
function steadyWrites(options: { readonly writesDuringReads: () => boolean; readonly painted: boolean }) {
  const count = new WriteCount();
  const { clock, timers } = timerRig();
  const stored = { text: 'typed 0' };
  const painted: string[] = [];
  let shown = options.painted;
  let reads = 0;
  const flow = {
    waits: [() => Promise.resolve()],
    attempt: async (noted: number, left: number): Promise<'paint' | 'again' | 'later'> => {
      const read = stored.text;
      reads += 1;
      await Promise.resolve();
      if (options.writesDuringReads()) {
        count.note();
        stored.text = `typed ${reads}`;
      }
      const decision = paintDecision(count, noted, left, shown);
      if (decision === 'paint') {
        painted.push(read);
        shown = true;
      }

      return decision;
    },
  };
  let renders = 0;
  const later: DeferredRender = new DeferredRender(() => { renders += 1; void renderFresh(count, flow, later); }, 1000, timers);

  return { count, flow, later, clock, painted, stored, reads: () => reads, renders: () => renders };
}

test('writes during every read: nothing stale is painted, one render waits, and the last text is painted once the writes stop', async () => {
  let writing = true;
  const rig = steadyWrites({ writesDuringReads: () => writing, painted: true });

  const outcome = await renderFresh(rig.count, rig.flow, rig.later);

  assert.equal(outcome, 'later');
  assert.deepEqual(rig.painted, [], 'settings older than a queued write were painted over a page somebody typed in');
  assert.equal(rig.reads(), 4, 'one attempt and its three retries');

  rig.clock.advance(1000);
  for (let turn = 0; turn < 40; turn += 1) { await Promise.resolve(); }
  assert.deepEqual(rig.painted, [], 'the render that follows read while writes still arrived');
  writing = false;
  rig.clock.advance(1000);
  for (let turn = 0; turn < 40; turn += 1) { await Promise.resolve(); }

  assert.deepEqual(rig.painted, [rig.stored.text], 'the last text was not painted after the writes stopped');
  assert.equal(rig.renders(), 2);
});

test('writes during every read, a document never painted: it is painted at once, not left blank', async () => {
  const rig = steadyWrites({ writesDuringReads: () => true, painted: false });

  const outcome = await renderFresh(rig.count, rig.flow, rig.later);

  assert.equal(outcome, 'paint');
  assert.equal(rig.painted.length, 1);
  assert.equal(rig.reads(), 1, 'the cold start paid for retries');
});

test('a queue made at import time tells every provider that bound it, and a provider that unbound hears nothing more', () => {
  const forwarder = new CountForwarder();
  const first = new WriteCount();
  const second = new WriteCount();
  forwarder.bind(first);
  const unbindSecond = forwarder.bind(second);

  forwarder.note();
  assert.deepEqual([first.count, second.count], [1, 1], 'a second provider disconnected the first');

  unbindSecond();
  forwarder.note();
  assert.deepEqual([first.count, second.count], [2, 1], 'a provider that was disposed went on hearing writes');
});
