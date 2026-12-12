import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { lostAlso, memoryFrom, rememberedAfter, rememberedFrom, restoreAlso } from '../consultantAlsoMemory';
import { consultantListFrom } from '../consultantList';

/**
 * D14 of todo/PLAN_cons_asks_several_consultants.md: an older extension saves a pick by writing `{ vendor }` over the caller's whole
 * entry, so the `also` is gone with nothing saying so. The extension remembers the last `also` it wrote for each caller; when it reads
 * a caller whose `also` is gone and whose FIRST consultant is the same, it says so and offers the models back. It restores nothing
 * on its own.
 */

const WITH_ALSO = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }, { vendor: 'deep-high', model: 'm' }] } };

test('what is remembered is read from the store defensively: anything that is not the shape is nothing', () => {
  assert.deepEqual(memoryFrom(undefined), {});
  assert.deepEqual(memoryFrom('x'), {});
  assert.deepEqual(memoryFrom({ claude: { first: 'a', also: 'no' }, codex: { first: '', also: [{ vendor: 'b' }] }, martian: { first: 'a', also: [{ vendor: 'b' }] } }), {});
  assert.deepEqual(memoryFrom({ claude: { first: 'a', also: [{ vendor: 'b' }, 3, { vendor: '' }] } }), { claude: { first: 'a', also: [{ vendor: 'b' }] } });
});

test('a written map with an also is remembered for that caller alone, and an also taken away by a press is forgotten', () => {
  const after = rememberedAfter({ codex: { first: 'x', also: [{ vendor: 'y' }] } }, 'claude', WITH_ALSO.claude);

  assert.deepEqual(after, { codex: { first: 'x', also: [{ vendor: 'y' }] }, claude: { first: 'codex-2', also: WITH_ALSO.claude.also } });
  assert.deepEqual(rememberedAfter(after, 'claude', { vendor: 'codex-2' }), { codex: { first: 'x', also: [{ vendor: 'y' }] } },
    'a removal made here is a decision: it is never offered back');
});

test('reading the store remembers an also nobody here wrote, and never forgets one that is gone', () => {
  const memory = { claude: { first: 'codex-2', also: [{ vendor: 'agy-2' }] } };

  assert.equal(rememberedFrom(memory, { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } }), memory, 'unchanged: the same object, so nothing is written');
  assert.deepEqual(rememberedFrom({}, { codex: { vendor: 'x', also: [{ vendor: 'y' }] } }), { codex: { first: 'x', also: [{ vendor: 'y' }] } });
  assert.equal(rememberedFrom(memory, { claude: { vendor: 'codex-2' } }), memory,
    'the also gone from the store is the case the guard exists for — reading must not forget it');
});

const stored = (map: Record<string, unknown>, caller: string) => consultantListFrom(caller, map[caller]).choices;

test('an also that is gone while the first consultant is the same is lost; every other state is not', () => {
  const memory = memoryFrom({ claude: { first: 'codex-2', also: WITH_ALSO.claude.also } });

  assert.deepEqual(lostAlso(memory, 'claude', stored({ claude: { vendor: 'codex-2' } }, 'claude')), ['agy-2', 'deep-high']);
  assert.equal(lostAlso(memory, 'claude', stored(WITH_ALSO, 'claude')), undefined, 'the also is there: nothing is lost');
  assert.equal(lostAlso(memory, 'claude', stored({ claude: { vendor: 'other' } }, 'claude')), undefined, 'the first changed: the person picked something else, which is not an older window\'s doing');
  assert.equal(lostAlso(memory, 'claude', stored({ claude: { vendor: 'CODEX-2' } }, 'claude')) !== undefined, true, 'the first is compared without case');
  assert.equal(lostAlso({}, 'claude', stored({ claude: { vendor: 'codex-2' } }, 'claude')), undefined, 'nothing remembered, nothing lost');
  assert.equal(lostAlso(memory, 'codex', stored({}, 'codex')), undefined, 'another caller is not touched');
});

test('putting them back writes the first as it is now with the remembered also after it — and only when pressed', () => {
  const memory = memoryFrom({ claude: { first: 'codex-2', also: WITH_ALSO.claude.also } });
  const current = { claude: { vendor: 'codex-2', model: 'kept' }, codex: { vendor: 'x', also: [{ vendor: 'y' }] } };
  const result = restoreAlso(current, 'claude', memory);

  assert.equal(result.refusal, '');
  assert.deepEqual(result.writes, [{ key: 'consultants', value: { ...current, claude: { vendor: 'codex-2', model: 'kept', also: WITH_ALSO.claude.also } } }]);
});

test('putting them back is refused with a reason when there is nothing to put back, the caller has since changed, or the caller is not one', () => {
  const memory = memoryFrom({ claude: { first: 'codex-2', also: [{ vendor: 'agy-2' }] } });

  assert.match(restoreAlso({ claude: { vendor: 'codex-2' } }, 'codex', memory).refusal, /nothing|no models to put back/i);
  assert.match(restoreAlso({ claude: { vendor: 'other' } }, 'claude', memory).refusal, /has been changed since/);
  assert.match(restoreAlso({ claude: { vendor: 'codex-2', also: [{ vendor: 'z' }] } }, 'claude', memory).refusal, /has been changed since/);
  assert.match(restoreAlso({}, '__proto__', memory).refusal, /no models to put back/);
});

test('what is put back is cut to what the server would ask: a name once', () => {
  const memory = memoryFrom({ claude: { first: 'a', also: [{ vendor: 'A' }, { vendor: 'b' }] } });
  const written = restoreAlso({ claude: { vendor: 'a' } }, 'claude', memory).writes[0]!.value as { claude: { also: { vendor: string }[] } };

  assert.deepEqual(written.claude.also, [{ vendor: 'b' }], 'A is the first again, without case, and is asked once');
});
