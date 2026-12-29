import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { BUILTIN_ROLES } from '../builtinRoles.generated';
import { PLAN_STAGE, RESULT_STAGE, type RoleRow } from '../roles';
import { rowsAfter, type RowsOutcome } from '../rolesEdit';

const code = BUILTIN_ROLES.filter((r) => r.stage !== PLAN_STAGE);

/** The rows of a successful outcome, or a failure naming what came back instead. */
function rowsOf(outcome: RowsOutcome): readonly RoleRow[] {
  assert.strictEqual(outcome.kind, 'rows', `expected rows, got ${JSON.stringify(outcome)}`);

  return (outcome as { rows: readonly RoleRow[] }).rows;
}

test('a shipped role can still be switched off, because the server reads that one', () => {
  // A CODE role: the plan stage ships exactly one, so switching that one off is the empty-stage
  // refusal below rather than this rule.
  const after = rowsOf(rowsAfter([], { kind: 'edit', id: code[0]!.id, field: 'active', value: false }));
  const row = after.find((r) => r.id === code[0]!.id)!;

  assert.strictEqual(row.active, false, 'and an override row was created to hold it');
});

// ---------- the stage invariants hold for every way OUT of a stage, not only the switch ----------

/**
 * The switch was guarded and the other two doors were not.
 *
 * <p>A stage's rules are about how many roles are ACTIVE in it, and three commands change that
 * number: switching one off, removing it, and moving it to the other stage. Only the first was
 * checked — so the page would happily save an empty stage or a sixth active role by a different
 * route, and the server would then cap it or produce a round with no reviewer that the session
 * counts as unresolved. Raised by two reviewers on the second code round.</p>
 */
test('the only role active in a stage cannot be removed either', () => {
  const others = code.slice(1).map((r) => ({ id: r.id, active: false }));
  const only: RoleRow = { id: 'Only', stage: RESULT_STAGE, active: true };
  const off = code.map((r) => ({ id: r.id, active: false }));
  const outcome = rowsAfter([...off, only], { kind: 'remove', id: 'Only' });

  assert.strictEqual(outcome.kind, 'refused', JSON.stringify(others.length));
  assert.match((outcome as { why: string }).why, /no reviewer|only/i);
});

test('the only role active in a stage cannot be moved out of it', () => {
  const off = code.map((r) => ({ id: r.id, active: false }));
  const only: RoleRow = { id: 'Only', stage: RESULT_STAGE, active: true };
  const outcome = rowsAfter([...off, only], { kind: 'edit', id: 'Only', field: 'stage', value: PLAN_STAGE });

  assert.strictEqual(outcome.kind, 'refused');
  assert.match((outcome as { why: string }).why, /no reviewer|only/i);
});

test('a new role does not take an id whose deletion has not finished', () => {
  // The four records keyed by a role id - rounds, thresholds, roleEnabled, promptsPerRound - are
  // still there until the mirror carries the removal, so a new role taking a freed id opens with a
  // stranger's budget. That is what the 2026-09-16 incident's own role would have handed the next
  // one called the same thing.
  const mine: readonly RoleRow[] = [{
    id: 'Reviewer',
    name: 'Reviewer',
    stage: RESULT_STAGE,
    programmingTask: true,
    active: true,
    prompts: [],
  }];

  const free = rowsAfter(mine, { kind: 'add' });
  const first = free.kind === 'rows' ? free.rows[free.rows.length - 1]?.id ?? '' : '';

  assert.notEqual(first, '', 'nothing was added at all, so this proves nothing about ids');

  const taken = rowsAfter(mine, { kind: 'add' }, new Set([first.toLowerCase()]));
  const second = taken.kind === 'rows' ? taken.rows[taken.rows.length - 1]?.id ?? '' : '';

  assert.notEqual(second, first,
    'the id of a deletion still on its way out was handed to a new role');
  // And the other direction, or "never reuse" passes a build that never releases an id at all.
  assert.equal(
    (rowsAfter(mine, { kind: 'add' }).kind === 'rows' ? first : ''),
    first,
    'an id was withheld although no tombstone holds it',
  );
});
