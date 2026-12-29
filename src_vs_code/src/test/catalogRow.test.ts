import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { reviewsAnything } from '../catalogRules';
import { DEFAULT_VENDORS, vendorsFrom } from '../vendors';

/**
 * A reviewer row grows into a catalog row (the "one model catalog" plan D1, E1.1): a name, the non-review
 * features it may serve, a system prompt, its own time limit and a chat starting prompt — each only
 * when said, so every row written before the catalog stays byte-identical.
 */

const CODEX = { id: 'codex', runtime: 'codex', model: 'gpt-x' };

test('a row keeps every catalog field it said', () => {
  const [row] = vendorsFrom([{
    ...CODEX,
    name: '  Codex for consults ',
    uses: ['consultant', 'chat'],
    systemPrompt: 'Answer tersely.',
    timeoutMinutes: 30,
    chatStartingPrompt: 'Review this:',
  }]);

  assert.equal(row?.name, 'Codex for consults');
  assert.deepEqual(row?.uses, ['consultant', 'chat']);
  assert.equal(row?.systemPrompt, 'Answer tersely.');
  assert.equal(row?.timeoutMinutes, 30);
  assert.equal(row?.chatStartingPrompt, 'Review this:');
});

test('a row that reviews nothing is told apart from one that reviews a stage', () => {
  const row = DEFAULT_VENDORS[0]!;

  assert.equal(reviewsAnything(row), true);
  assert.equal(reviewsAnything({ ...row, plan: false, code: false, document: false }), false);
  assert.equal(reviewsAnything({ ...row, plan: false, code: false }), false, 'absent document follows the plan tick');
  assert.equal(reviewsAnything({ ...row, plan: false, code: false, document: true }), true);
  assert.equal(reviewsAnything({ ...row, runtime: 'codex', plan: false, code: false, document: false, feature: true }), true);
});
