import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { furtherByKey, furtherConsultants } from '../consultantFurther';
import { healthKey } from '../consultantHealthKey';

/**
 * The further consultants the health watcher, a Check press and the page decide against (E2.S4 of
 * todo/PLAN_cons_asks_several_consultants.md): the stored map, read through the list reader of E2.S1, as a flat list with each one's key.
 */

test('a caller on its shipped pair, or with one consultant, has no further consultant — the health of today is unchanged', () => {
  assert.deepEqual(furtherConsultants({}), []);
  assert.deepEqual(furtherConsultants({ claude: { vendor: 'codex-2' } }), []);
});

test('each also entry is listed with its caller, its place and the key the server files its health under', () => {
  const further = furtherConsultants({
    claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }, { vendor: 'deep-high' }] },
    gemini: { vendor: 'codex', also: [{ vendor: 'claude' }] },
  });

  assert.deepEqual(further.map((one) => [one.key, one.kind, one.name, one.position]), [
    ['also-claude-agy-2', 'claude', 'agy-2', 1],
    ['also-claude-deep-high', 'claude', 'deep-high', 2],
    ['also-gemini-claude', 'gemini', 'claude', 1],
  ]);
  // The one function that builds a key is the one the list used: a second spelling here is how the page and the move would disagree.
  assert.equal(further[0]!.key, healthKey('claude', 1, 'agy-2'));
});

test('what the reader sets aside is not listed — a name twice, a fourth, an also of an also, an entry with no vendor', () => {
  const further = furtherConsultants({
    claude: { vendor: 'codex-2', also: [{ vendor: 'AGY-2' }, { vendor: 'agy-2' }, { vendor: 'deep-high' }, { vendor: 'fourth' }, { vendor: '' }] },
  });

  assert.deepEqual(further.map((one) => one.name), ['AGY-2', 'deep-high'], 'a name asked once and three at most — what the server asks');
});

test('a key names its consultant, and only a configured one: a caller kind, a model check and a stranger are nobody', () => {
  const further = furtherConsultants({ claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } });

  assert.equal(furtherByKey(further, 'also-claude-agy-2')?.name, 'agy-2');
  for (const key of ['claude', 'model-agy-2', 'also-claude-nobody', 'also-codex-agy-2', '']) {
    assert.equal(furtherByKey(further, key), undefined, key);
  }
});
