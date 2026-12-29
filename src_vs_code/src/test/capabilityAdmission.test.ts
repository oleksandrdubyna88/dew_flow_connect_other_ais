import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import { admit } from '../capabilityAdmission';

/**
 * The TS half of `shared/capability-matrix-vectors.json` — the extension's admission over the same
 * table the server embeds (PLAN_question_consultant.md, D3; S1 acceptance 1).
 *
 * <p>A3 says an incompatible model + prompt pair is blocked in the UI AND refused by the server. That is
 * one rule only while both halves answer one set of vectors: two self-consistent loaders cannot notice
 * that they disagree, and the pair the panel lets a person save is then the pair the server never
 * launches, with nothing on either side saying so. `CapabilityMatrixTests.cs` is the other half.</p>
 *
 * <p>The JSON is VALIDATED into shape rather than cast: `JSON.parse(...) as Vector[]` is an `as` standing
 * in for a real type, and a fixture that lost its `admitted` field would read as `undefined` and quietly
 * compare unequal to `false`.</p>
 */

interface Vector {
  readonly runtime: string;
  readonly capability: string;
  readonly admitted: boolean;
  readonly standing: string;
  readonly flag: string;
  readonly why: string;
}

// out/test at run time, so three levels reach the repository root.
const shared = (file: string): unknown =>
  JSON.parse(readFileSync(join(__dirname, '..', '..', '..', 'shared', file), 'utf8'));

function field(row: Record<string, unknown>, name: string, where: string): string {
  const value = row[name];

  assert.equal(typeof value, 'string', `${where} has no string ${name}`);

  return value as string;
}

function vectors(): readonly Vector[] {
  const rows: unknown = (shared('capability-matrix-vectors.json') as Record<string, unknown>)['vectors'];

  assert.ok(Array.isArray(rows), 'shared/capability-matrix-vectors.json carries no `vectors` array');

  return rows.map((row: unknown, at: number) => {
    const one = row as Record<string, unknown>;
    const where = `vector ${at}`;

    assert.equal(typeof one['admitted'], 'boolean', `${where} has no admitted verdict`);

    return {
      runtime: field(one, 'runtime', where),
      capability: field(one, 'capability', where),
      admitted: one['admitted'] as boolean,
      standing: field(one, 'standing', where),
      flag: field(one, 'flag', where),
      why: field(one, 'why', where),
    };
  });
}

const VECTORS = vectors();

for (const vector of VECTORS) {
  test(`${vector.runtime} × ${vector.capability}: ${vector.admitted ? 'admitted' : 'refused'} — ${vector.why}`, () => {
    const admission = admit(vector.runtime, vector.capability);

    assert.equal(admission.admitted, vector.admitted, admission.reason);
    assert.equal(admission.standing, vector.standing, 'the row the decision was made from');
    assert.equal(admission.flag, vector.flag, 'D13: unconfined and default-deny are flagged, nothing else is');
    if (!vector.admitted) {
      assert.ok(admission.reason.includes(vector.runtime) && admission.reason.includes(vector.capability),
        `a refusal names the pair it refused: ${admission.reason}`);
    }
  });
}
