import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  deadModelRow,
} from '../chatPresets';

/* ------------------------------------------------------------------------------------------------
 * `reaskFrom` — the RULE behind entry 24, and the part of it worth being exact about. SonarCloud
 * caught that it had none of its own: the tests covered the button that offers a re-ask and not the
 * function that decides what one consists of, which is the half a person's conversation depends on.
 * ---------------------------------------------------------------------------------------------- */

test('the cleanup knows the litter it wrote, not merely what this reader refuses', () => {
  // The code round (codex, Major): using the current reader's ACCEPTANCE rule as migration authority
  // means an older build opening a newer file deletes rows it simply does not understand yet. The
  // signature of the defect is its own rule — a provider written as an empty string — and a row that
  // is strange for any other reason is left alone.
  assert.strictEqual(deadModelRow({ id: 'x', name: 'New model', provider: '', model: '' }), true);
  assert.strictEqual(deadModelRow({ id: 'x', name: 'Mine', provider: 'agy', model: '' }), false);
  assert.strictEqual(deadModelRow({ id: 'x', name: 'Mine', provider: 'agy', someFutureField: 7 }), false,
    'a row from a newer build was treated as litter');
  assert.strictEqual(deadModelRow({ id: 'x', name: 'Mine' }), false, 'a row with no provider FIELD is not the litter');
});
