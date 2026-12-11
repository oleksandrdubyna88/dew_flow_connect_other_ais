import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { consultantChoicesIn, consultantListFrom, MAX_CONSULTANTS, rawEntriesOf } from '../consultantList';

/**
 * E2.S1.T1 of todo/PLAN_cons_asks_several_consultants.md: the list reader. One entry of `coai.consultants` is the first
 * consultant of a caller, exactly as before, and its optional `also` holds the further ones (D1). What the server reads
 * is D2: three at most, a name twice is asked once, an `also` of an `also` is ignored, and an `also` that is not a list
 * of objects is a setting the server cannot read at all.
 */

const ref = (vendor: string): { vendor: string } => ({ vendor });
const names = (raw: unknown): readonly string[] => consultantListFrom('claude', raw).choices.map((one) => one.vendor);

test('the maximum is three — the first and two further ones', () => {
  assert.equal(MAX_CONSULTANTS, 3);
});

test('an old single-object entry is one consultant, read as it always was, with nothing to complain of', () => {
  const list = consultantListFrom('claude', { vendor: ' codex-2 ', model: 'x', runtime: 'Codex' });

  assert.deepEqual(list.choices, [{ vendor: 'codex-2', runtime: 'codex', model: 'x', baseUrl: '', executablePath: '' }]);
  assert.deepEqual(list.complaints, []);
  assert.equal(list.unreadable, false);
});

test('an entry with also is the first consultant and then the others, in the order written', () => {
  const list = consultantListFrom('claude', { vendor: 'codex-2', also: [ref('antigravity-2'), { vendor: 'deep-high', model: 'm' }] });

  assert.deepEqual(list.choices.map((one) => one.vendor), ['codex-2', 'antigravity-2', 'deep-high']);
  assert.equal(list.choices[2]!.model, 'm', 'a further entry is read with every field the first has');
  assert.deepEqual(list.complaints, []);
});

test('a name listed twice, without case, is asked once and said once', () => {
  const list = consultantListFrom('claude', { vendor: 'codex-2', also: [ref('CODEX-2'), ref('agy'), ref('Agy')] });

  assert.deepEqual(list.choices.map((one) => one.vendor), ['codex-2', 'agy']);
  assert.equal(list.complaints.length, 2);
  assert.match(list.complaints[0]!, /'CODEX-2'.*more than once.*asked once/);
  assert.equal(list.unreadable, false, 'a duplicate is not a parse fault');
});

test('a fourth consultant is not asked, and the sentence counts what was left out', () => {
  const list = consultantListFrom('claude', { vendor: 'a', also: [ref('b'), ref('c'), ref('d'), ref('e')] });

  assert.deepEqual(list.choices.map((one) => one.vendor), ['a', 'b', 'c']);
  assert.deepEqual(list.complaints, ["claude lists more than 3 consultants — only the first 3 are asked, 2 left out"]);
});

test('an also inside an also entry is ignored, with a sentence', () => {
  const list = consultantListFrom('claude', { vendor: 'a', also: [{ vendor: 'b', also: [ref('c')] }] });

  assert.deepEqual(list.choices.map((one) => one.vendor), ['a', 'b']);
  assert.deepEqual(list.complaints, ["the also entry 'b' of claude has an also of its own — it is ignored"]);
});

test('an also entry with no vendor is set aside, with a sentence', () => {
  const list = consultantListFrom('claude', { vendor: 'a', also: [{ model: 'm' }, { vendor: '  ' }, ref('b')] });

  assert.deepEqual(list.choices.map((one) => one.vendor), ['a', 'b']);
  assert.equal(list.complaints.length, 2);
  assert.match(list.complaints[0]!, /an also entry of claude has no vendor — it is set aside/);
  assert.equal(list.unreadable, false);
});

test('junk in also — a number, null, a string, a nested list — is skipped, and the server cannot read the setting', () => {
  for (const junk of [7, null, 'codex', [ref('x')]]) {
    const list = consultantListFrom('claude', { vendor: 'a', also: [junk, ref('b')] });

    assert.deepEqual(list.choices.map((one) => one.vendor), ['a', 'b'], `${JSON.stringify(junk)} should be skipped and the rest kept`);
    assert.equal(list.unreadable, true, `${JSON.stringify(junk)}: the server refuses every cons on an also entry that is not an object`);
    assert.match(list.complaints[0]!, /is not an object.*coai-mcp refuses every cons until it is fixed/);
  }
});

test('an also that is not a list leaves the first consultant alone and says the server cannot read it', () => {
  for (const bad of ['agy', { vendor: 'agy' }, 3, true]) {
    const list = consultantListFrom('claude', { vendor: 'a', also: bad });

    assert.deepEqual(list.choices.map((one) => one.vendor), ['a'], `also: ${JSON.stringify(bad)}`);
    assert.equal(list.unreadable, true);
    assert.match(list.complaints[0]!, /also of claude is not a list.*coai-mcp refuses every cons until it is fixed/);
  }
});

test('an absent or null also is nothing at all, and an empty one too', () => {
  for (const entry of [{ vendor: 'a' }, { vendor: 'a', also: null }, { vendor: 'a', also: [] }]) {
    const list = consultantListFrom('claude', entry);

    assert.deepEqual(list.choices.map((one) => one.vendor), ['a']);
    assert.deepEqual(list.complaints, []);
    assert.equal(list.unreadable, false);
  }
});

test('also without a first consultant is ignored, and the caller falls back to its shipped pair', () => {
  const list = consultantListFrom('claude', { also: [ref('b')] });

  assert.deepEqual(list.choices, [], 'no first consultant: the caller reads as the shipped pair, and the also entries are not asked');
  assert.deepEqual(list.complaints, ['claude has also but no first consultant — the also entries are ignored']);
});

test('what is not an object at all reads as no entry, as it did before', () => {
  for (const raw of [undefined, null, 5, 'codex', [ref('a')]]) {
    assert.deepEqual(consultantListFrom('claude', raw).choices, [], JSON.stringify(raw));
    assert.deepEqual(consultantListFrom('claude', raw).complaints, []);
  }
});

test('the read never throws on a hostile entry', () => {
  const hostile = { vendor: 'a', also: [{ vendor: { toString: 1 } }, { vendor: ['x'] }, { vendor: 'ok', also: 'z' }] };

  assert.deepEqual(names(hostile), ['a', 'ok']);
});

test('every consultant in a stored entry, flat — the first and the also entries, for the sites that look for a reference', () => {
  const raw = { vendor: 'a', also: [ref('b'), 5, { vendor: 'c', also: [ref('deep')] }] };

  assert.deepEqual(consultantChoicesIn(raw).map((one) => one.vendor), ['a', 'b', 'c'], 'junk skipped, a nested also not followed');
  assert.deepEqual(consultantChoicesIn(undefined), []);
});

test('the raw entries are the first entry without its also, then the also objects — what a write rebuilds from', () => {
  const raw = { vendor: 'a', model: 'm', also: [ref('b'), 5, ref('c')] };

  assert.deepEqual(rawEntriesOf(raw), [{ vendor: 'a', model: 'm' }, ref('b'), ref('c')]);
  assert.deepEqual(rawEntriesOf(undefined), []);
  assert.deepEqual(rawEntriesOf({ vendor: 'a' }), [{ vendor: 'a' }]);
});
