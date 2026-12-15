import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { snapBackAfter, typedControlOf, TypedWrites, type TypedPage } from '../typedWrite';

/** What a refused write of typed words does (`research/PLAN_typing_keeps_the_text.md`, point 5): which writes are typed, and whose refusal is whose. */

const page = (): TypedPage & { readonly seen: string[] } => {
  const seen: string[] = [];

  return { seen, refused: (control) => { seen.push(`refused ${control}`); }, stored: (control) => { seen.push(`stored ${control}`); } };
};

test('a text, a number and a password are typed controls; a dropdown and a tick are not', () => {
  assert.equal(typedControlOf({ key: 'systemPrompt', value: 'text', vendor: 'codex' }), 'systemPrompt|codex|||');
  assert.equal(typedControlOf({ key: 'timeout', value: 30 }), 'timeout||||');
  assert.equal(typedControlOf({ key: 'effort', value: 'high', control: 'select' }), undefined);
  assert.equal(typedControlOf({ key: 'enabled', value: true }), undefined);
});

test('two consultants of one caller are two controls', () => {
  const first = typedControlOf({ key: 'model', value: 'a', caller: 'cons', position: 0 });
  const second = typedControlOf({ key: 'model', value: 'a', caller: 'cons', position: 1 });

  assert.notEqual(first, second);
});

test('a refusal inside a typed write is that page\'s, and holds; outside one, or from another page, it is not', async () => {
  const writes = new TypedWrites<ReturnType<typeof page>>();
  const mine = page();
  const other = page();

  assert.equal(writes.refuse(mine), false, 'a refusal with no typed write in flight was taken for typed words');
  await writes.run({ key: 'systemPrompt', value: 'x', vendor: 'codex' }, mine, () => {
    assert.equal(writes.refuse(other), false, 'a refusal of another page\'s write was taken for this one\'s');
    assert.equal(writes.refuse(mine), true);

    return Promise.resolve();
  });
  assert.deepEqual(mine.seen, ['refused systemPrompt|codex|||'], 'a refused write released the hold it had just made');
  assert.equal(writes.refuse(mine), false, 'the record outlived its write');
});

test('a dropdown is no typed write: nothing is held, and its refusal snaps back', async () => {
  const writes = new TypedWrites<ReturnType<typeof page>>();
  const mine = page();

  await writes.run({ key: 'effort', value: 'turbo', control: 'select' }, mine, () => {
    assert.equal(writes.refuse(mine), false);

    return Promise.resolve();
  });
  assert.deepEqual(mine.seen, []);
});

test('the snap-back of a refused write: a dropdown forces the page and repaints, typed words do neither', async () => {
  type Forced = ReturnType<typeof page> & { forced: number; forceRepaint(): void };
  const writes = new TypedWrites<Forced>();
  const mine: Forced = { ...page(), forced: 0, forceRepaint() { mine.forced += 1; } };
  let renders = 0;
  const snap = (): Promise<void> => snapBackAfter(writes, mine, () => { renders += 1; return Promise.resolve(); });

  await writes.run({ key: 'effort', value: 'turbo', control: 'select' }, mine, snap);
  assert.deepEqual([mine.forced, renders], [1, 1], 'a refused dropdown did not snap back');

  await writes.run({ key: 'systemPrompt', value: 'way too long', vendor: 'codex' }, mine, snap);
  assert.deepEqual([mine.forced, renders], [1, 1], 'typed words were forced out of the page');
});

test('an earlier refusal stops holding only AFTER the value is really stored', async () => {
  const writes = new TypedWrites<ReturnType<typeof page>>();
  const mine = page();

  await writes.run({ key: 'systemPrompt', value: 'ok', vendor: 'codex' }, mine, () => {
    mine.seen.push('storing');

    return Promise.resolve();
  });

  assert.deepEqual(mine.seen, ['storing', 'stored systemPrompt|codex|||'], 'the hold was released before the write');
});

test('the hold is kept when the write throws', async () => {
  const writes = new TypedWrites<ReturnType<typeof page>>();
  const mine = page();

  await assert.rejects(writes.run({ key: 'systemPrompt', value: 'x', vendor: 'codex' }, mine, () => Promise.reject(new Error('read-only'))), /read-only/u);

  assert.deepEqual(mine.seen, [], 'a write that failed released the hold over the words');
  assert.equal(writes.refuse(mine), false, 'the record outlived its write');
});
