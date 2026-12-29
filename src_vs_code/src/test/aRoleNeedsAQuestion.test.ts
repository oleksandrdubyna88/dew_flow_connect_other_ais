import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { RESULT_STAGE, isActive, type RoleRow } from '../roles';
import { rowsAfter, type RowsOutcome } from '../rolesEdit';

/**
 * Issue #338: a role could be switched on, counted, and never asked. Every new role was created with a
 * prompt that had no text and switched on when its stage had room; the server then skipped it every
 * round, in one line naming a generated id and a file path. A role is now never switched on without a
 * question to ask, and one that cannot be asked says so — by the name the person gave it.
 */

const mine: RoleRow = {
  id: 'Role2',
  name: 'Моя роль',
  stage: RESULT_STAGE,
  active: false,
  prompts: [{ id: 'role2-general', label: 'General' }, { id: 'role2-edges', label: 'Edges' }],
};

function rowsOf(outcome: RowsOutcome): readonly RoleRow[] {
  assert.strictEqual(outcome.kind, 'rows', `expected rows, got ${JSON.stringify(outcome)}`);

  return (outcome as { rows: readonly RoleRow[] }).rows;
}

function whyOf(outcome: RowsOutcome): string {
  assert.strictEqual(outcome.kind, 'refused', `expected a refusal, got ${JSON.stringify(outcome)}`);

  return (outcome as { why: string }).why;
}

// ---------- the rules ----------

test('a new role is created switched off, even with room in its stage: it has nothing to ask yet', () => {
  const after = rowsOf(rowsAfter([], { kind: 'add' }));

  assert.strictEqual(isActive(after[after.length - 1]!), false);
});

test('switching on a role whose question has no text is refused, naming the role', () => {
  const why = whyOf(rowsAfter([mine], { kind: 'edit', id: 'Role2', field: 'active', value: true }, new Set(), {}));

  assert.ok(why.includes('Моя роль'), why);
});

// ---------- the page: Reviews › Roles & prompts on the Settings page (the Review roles tab went in E5.1 step 4) ----------
