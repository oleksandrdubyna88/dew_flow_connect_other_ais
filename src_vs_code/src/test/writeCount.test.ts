import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { WriteCount, paintDecision } from '../writeCount';
import { DeferredRender, renderFresh } from '../freshRender';
import { PageClock } from './panelPageHarness';
import { WriteQueue } from '../writeQueue';
import { settledWrites } from '../settledWrites';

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
