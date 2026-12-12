import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { chooseConsultant, promoteConsultant, removeConsultant } from '../consultantEdit';
import { DEFAULT_VENDORS, type Vendor } from '../vendors';

/**
 * E2.S3.T1 of todo/PLAN_cons_asks_several_consultants.md (D14): what the presses of the Cons tab write — choose, add, remove and
 * promote one of a caller's consultants — as pure functions of the stored map, and each refusal. A refused press writes nothing.
 */

const row = (id: string, uses: Vendor['uses'] = ['consultant']): Vendor => ({ ...DEFAULT_VENDORS[0]!, id, runtime: 'codex', plan: false, code: false, uses });
const ROWS: readonly Vendor[] = [...DEFAULT_VENDORS, row('codex-2'), row('agy-2'), row('deep-high'), row('fable'), row('chat-fast', ['chat'])];

/** The one `consultants` value a press writes. */
function valueOf(result: { writes: readonly { key: string; value: unknown }[]; refusal: string }): unknown {
  assert.equal(result.refusal, '', 'the press was refused');
  assert.equal(result.writes.length, 1);
  assert.equal(result.writes[0]!.key, 'consultants');

  return result.writes[0]!.value;
}

test('adding a second consultant to a caller on its shipped pair keeps the pair as the first and puts the new one in also', () => {
  // The shipped pair is ABSENCE. Adding to it has to write the pair as an entry, or the caller would stop asking it.
  assert.deepEqual(valueOf(chooseConsultant({}, 'claude', 1, 'agy-2', ROWS)), { claude: { vendor: 'codex', also: [{ vendor: 'agy-2' }] } });
});

test('adding to a caller that has one consultant makes also, and a third extends it', () => {
  const one = valueOf(chooseConsultant({ claude: { vendor: 'codex-2' } }, 'claude', 1, 'agy-2', ROWS));
  const two = valueOf(chooseConsultant(one as Record<string, unknown>, 'claude', 2, 'deep-high', ROWS));

  assert.deepEqual(one, { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } });
  assert.deepEqual(two, { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }, { vendor: 'deep-high' }] } });
});

test('adding leaves every other caller\'s entry exactly as it was written', () => {
  const stored = { codex: { vendor: 'claude', model: 'opus', also: [{ vendor: 'x' }] }, claude: { vendor: 'codex-2' } };
  const after = valueOf(chooseConsultant(stored, 'claude', 1, 'agy-2', ROWS)) as Record<string, unknown>;

  assert.deepEqual(after['codex'], stored.codex);
});

test('choosing at the first place replaces the first and keeps the others in also', () => {
  const stored = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } };

  assert.deepEqual(valueOf(chooseConsultant(stored, 'claude', 0, 'deep-high', ROWS)), { claude: { vendor: 'deep-high', also: [{ vendor: 'agy-2' }] } },
    'an older write replaced the whole entry and dropped also; this one changes the place it was asked about');
});

test('choosing at a further place replaces that entry alone, and a hand-written neighbour survives', () => {
  const stored = { claude: { vendor: 'codex-2', also: [{ vendor: 'mine', runtime: 'codex', model: 'm', baseUrl: 'https://x/v1' }, { vendor: 'agy-2' }] } };
  const after = valueOf(chooseConsultant(stored, 'claude', 2, 'deep-high', ROWS)) as { claude: { also: unknown[] } };

  assert.deepEqual(after.claude.also, [{ vendor: 'mine', runtime: 'codex', model: 'm', baseUrl: 'https://x/v1' }, { vendor: 'deep-high' }]);
});

test('choosing "the shipped pair" at the first place, with nothing else, is no key at all — today\'s shape', () => {
  assert.deepEqual(valueOf(chooseConsultant({ claude: { vendor: 'deep-high' }, codex: { vendor: 'x' } }, 'claude', 0, '', ROWS)), { codex: { vendor: 'x' } });
});

test('choosing "the shipped pair" at the first place keeps the others', () => {
  assert.deepEqual(valueOf(chooseConsultant({ claude: { vendor: 'deep-high', also: [{ vendor: 'agy-2' }] } }, 'claude', 0, '', ROWS)),
    { claude: { vendor: 'codex', also: [{ vendor: 'agy-2' }] } });
});

test('the prompt "Add another model…" chosen again asks for nothing, and emptying a further place by choosing nothing is refused', () => {
  const stored = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } };

  assert.deepEqual(chooseConsultant(stored, 'claude', 2, '', ROWS), { writes: [], refusal: '' });
  assert.match(chooseConsultant(stored, 'claude', 1, '', ROWS).refusal, /Use Remove/);
});

test('a row already one of the caller\'s consultants is refused — at any place, without case', () => {
  const stored = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } };

  for (const [position, rowId] of [[2, 'codex-2'], [2, 'AGY-2'], [0, 'agy-2'], [1, 'codex-2']] as const) {
    const result = chooseConsultant(stored, 'claude', position, rowId, ROWS);

    assert.match(result.refusal, /is already one of Claude Code's consultants/, `${rowId} at ${position}`);
    assert.deepEqual(result.writes, []);
  }
});

test('"the shipped pair" is refused at the first place when a further consultant already is that pair', () => {
  const stored = { claude: { vendor: 'deep-high', also: [{ vendor: 'codex' }] } };

  assert.match(chooseConsultant(stored, 'claude', 0, '', ROWS).refusal, /already one of/);
});

test('a fourth consultant is refused, naming the maximum', () => {
  const stored = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }, { vendor: 'deep-high' }] } };
  const result = chooseConsultant(stored, 'claude', 3, 'fable', ROWS);

  assert.match(result.refusal, /at most 3 models at once/);
  assert.deepEqual(result.writes, []);
});

test('a place the page could not have drawn is refused: past the next free one, negative, not a whole number', () => {
  for (const position of [2, -1, 1.5, Number.NaN, 9]) {
    assert.notEqual(chooseConsultant({ claude: { vendor: 'codex-2' } }, 'claude', position, 'agy-2', ROWS).refusal, '', `place ${position}`);
  }
});

test('a row that is not ticked Cons, or not there, is refused as a pick has always been', () => {
  assert.match(chooseConsultant({}, 'claude', 1, 'chat-fast', ROWS).refusal, /not ticked for the cons/);
  assert.match(chooseConsultant({}, 'claude', 1, 'no-such-row', ROWS).refusal, /not ticked for the cons/);
});

test('a caller this build does not list is refused before anything is indexed', () => {
  for (const caller of ['__proto__', 'constructor', 'martian']) {
    assert.match(chooseConsultant({}, caller, 1, 'agy-2', ROWS).refusal, /There is no caller called/);
    assert.match(removeConsultant({}, caller, 1).refusal, /There is no caller called/);
    assert.match(promoteConsultant({}, caller, 1).refusal, /There is no caller called/);
  }
});

test('removing the only further consultant returns the stored value to today\'s shape', () => {
  assert.deepEqual(valueOf(removeConsultant({ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } }, 'claude', 1)), { claude: { vendor: 'codex-2' } },
    'a leftover `also: []` would be a different file from the one of today');
});

test('removing a further consultant keeps the one beside it, in order', () => {
  const stored = { claude: { vendor: 'a', also: [{ vendor: 'b' }, { vendor: 'c', model: 'm' }] } };

  assert.deepEqual(valueOf(removeConsultant(stored, 'claude', 1)), { claude: { vendor: 'a', also: [{ vendor: 'c', model: 'm' }] } });
  assert.deepEqual(valueOf(removeConsultant(stored, 'claude', 2)), { claude: { vendor: 'a', also: [{ vendor: 'b' }] } });
});

test('removing the first makes the next one the first, and the rest stay in also', () => {
  const stored = { claude: { vendor: 'a', model: 'x', also: [{ vendor: 'b' }, { vendor: 'c' }] } };

  assert.deepEqual(valueOf(removeConsultant(stored, 'claude', 0)), { claude: { vendor: 'b', also: [{ vendor: 'c' }] } });
});

test('removing the first of two leaves the other as the whole entry', () => {
  assert.deepEqual(valueOf(removeConsultant({ claude: { vendor: 'a', also: [{ vendor: 'b', model: 'm' }] } }, 'claude', 0)), { claude: { vendor: 'b', model: 'm' } });
});

test('what is left being the shipped pair alone is no key at all', () => {
  assert.deepEqual(valueOf(removeConsultant({ claude: { vendor: 'codex-2', also: [{ vendor: 'codex' }] } }, 'claude', 0)), {},
    'the caller is back on its pair, which is stored as nothing');
});

test('a caller\'s only consultant cannot be removed, and a place with nobody in it is refused', () => {
  assert.match(removeConsultant({ claude: { vendor: 'codex-2' } }, 'claude', 0).refusal, /asks one model.*pick another, or the shipped pair/);
  assert.match(removeConsultant({}, 'claude', 0).refusal, /asks one model/);
  assert.match(removeConsultant({ claude: { vendor: 'a', also: [{ vendor: 'b' }] } }, 'claude', 2).refusal, /has no consultant in place 3/);
  assert.match(removeConsultant({ claude: { vendor: 'a', also: [{ vendor: 'b' }] } }, 'claude', -1).refusal, /There is no place/);
});

test('promoting a further consultant makes it the first, and the old first takes its place', () => {
  const stored = { claude: { vendor: 'a', also: [{ vendor: 'b' }, { vendor: 'c' }] } };

  assert.deepEqual(valueOf(promoteConsultant(stored, 'claude', 2)), { claude: { vendor: 'c', also: [{ vendor: 'a' }, { vendor: 'b' }] } });
  assert.deepEqual(valueOf(promoteConsultant(stored, 'claude', 1)), { claude: { vendor: 'b', also: [{ vendor: 'a' }, { vendor: 'c' }] } });
});

test('promoting the first, or a place with nobody in it, is refused', () => {
  const stored = { claude: { vendor: 'a', also: [{ vendor: 'b' }] } };

  assert.match(promoteConsultant(stored, 'claude', 0).refusal, /already the one Claude Code asks first/);
  assert.match(promoteConsultant(stored, 'claude', 2).refusal, /has no consultant in place 3/);
  assert.match(promoteConsultant({}, 'claude', 1).refusal, /has no consultant in place 2/);
});
