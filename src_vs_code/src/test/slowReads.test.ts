import assert from 'node:assert/strict';
import { test } from 'node:test';
import { type SlowRead, SlowReads } from '../slowReads';

/** The reads behind the pages (issue #1291), on a clock the test moves: what the provider's own tests cannot see from a page. */

interface Question {
  readonly key: string;
  answer(text: string): Promise<void>;
}

function rig(): { readonly reads: SlowReads; readonly asked: Question[]; readonly spec: (key: string, name?: string) => SlowRead<string>; readonly repaints: () => number; pass(ms: number): void } {
  let now = 0;
  let repaints = 0;
  let timers: { readonly at: number; readonly run: () => void }[] = [];
  const asked: Question[] = [];
  const reads = new SlowReads({
    repaint: () => { repaints += 1; }, now: () => now,
    later: (run, ms) => { const timer = { at: now + ms, run }; timers.push(timer); return timer; },
    stop: (timer) => { timers = timers.filter((one) => one !== timer); },
  });

  return {
    reads, asked, repaints: () => repaints,
    spec: (key, name = 'models') => ({
      name, key, limitMs: 10_000, ttlMs: 0,
      read: () => new Promise((resolve) => { asked.push({ key, answer: async (text) => { resolve(text); await new Promise((next) => { setImmediate(next); }); } }); }),
    }),
    pass: (ms) => {
      now += ms;
      const due = timers.filter((one) => one.at <= now);
      timers = timers.filter((one) => one.at > now);
      due.forEach((one) => { one.run(); });
    },
  };
}

test('CRITICAL: the answer about an address that was changed meanwhile is never shown for the new one', async () => {
  const { reads, asked, spec } = rig();
  reads.look(spec('address A'));
  reads.look(spec('address B'));
  assert.deepEqual(asked.map((one) => one.key), ['address A', 'address B']);

  await asked[0]!.answer('a model of A');
  assert.deepEqual(reads.look(spec('address B')), { value: undefined, reading: true });
  await asked[1]!.answer('a model of B');
  assert.deepEqual(reads.look(spec('address B')), { value: 'a model of B', reading: false });
});

test('CRITICAL: answers that land together are one repaint, and the same answer again is none', async () => {
  const { reads, asked, spec, repaints, pass } = rig();
  reads.look(spec('k', 'one'));
  reads.look(spec('k', 'two'));
  await asked[0]!.answer('1');
  pass(100);
  await asked[1]!.answer('2');
  pass(1_000);
  assert.equal(repaints(), 1);

  reads.look(spec('k', 'one'), true);
  await asked[2]!.answer('1');
  pass(1_000);
  assert.equal(repaints(), 1, 'an answer that changes nothing would repaint, be looked at, and read again for ever');
});

test('CRITICAL: only a page looked at again, or a press, reads again; the press ends with the new answer', async () => {
  const { reads, asked, spec } = rig();
  reads.look(spec('k'));
  await asked[0]!.answer('old');
  reads.look(spec('k'));
  assert.equal(asked.length, 1, 'an ordinary render read it again');

  reads.look(spec('k'), true);
  assert.equal(asked.length, 2, 'a page that was opened again did not ask');
  await asked[1]!.answer('newer');

  let ended = false;
  const press = reads.refresh('models').then(() => { ended = true; });
  await new Promise((next) => { setImmediate(next); });
  assert.equal(ended, false, 'the button let go before the answer');
  await asked[2]!.answer('newest');
  await press;
  assert.equal(reads.look(spec('k')).value, 'newest');
});

test('CRITICAL: a read that takes too long is no longer said to be running, and its late answer is shown all the same', async () => {
  const { reads, asked, spec, repaints, pass } = rig();
  reads.look(spec('k'));
  pass(10_000);
  assert.deepEqual(reads.look(spec('k'), true), { value: undefined, reading: false });
  pass(1_000);
  await asked[0]!.answer('late');
  pass(1_000);
  assert.deepEqual([reads.look(spec('k')), repaints()], [{ value: 'late', reading: false }, 2]);
  assert.equal(asked.length, 1, 'a second question to a disk that is gone holds one thread more');
});
