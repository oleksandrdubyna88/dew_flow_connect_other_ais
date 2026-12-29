import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  PLAN_STAGE,
  RESULT_STAGE,
  promptIdFor,
  promptIdsInUse,
  rolesFrom,
} from '../roles';

test('an array of rows survives a round trip through JSON unchanged', () => {
  // The setting IS the wire format. Anything this drops on the way back is a field the server
  // reads and the panel would silently stop sending.
  const rows = [
    { id: 'Requirements', name: 'Requirements we wrote', stage: RESULT_STAGE, programmingTask: true, active: true,
      prompts: [{ id: 'requirements-general', label: 'General', purpose: 'Whether it is met.' }] },
    { id: 'Brief', name: 'The brief', stage: PLAN_STAGE },
  ];

  assert.deepStrictEqual(rolesFrom(JSON.parse(JSON.stringify(rows))), rows);
});

test('a prompt id already taken is stepped past, not handed out twice', () => {
  // The collision path, exercised deliberately: the first version of this file asserted only that a
  // FRESH id came back unused, which is true whatever the uniqueness code does — breaking the check
  // left every assertion green. Two labels that slug the same is the ordinary way a person hits it.
  const taken = new Set(promptIdsInUse([]));
  const first = promptIdFor('Requirements', 'General', taken);
  taken.add(first);
  const second = promptIdFor('Requirements', 'General', taken);

  assert.notStrictEqual(second, first);
  assert.ok(!taken.has(second));
  assert.match(second, /^[a-z0-9][a-z0-9-]*$/);
});

// ---------- the setting IS the wire format, so nothing may be dropped on the way back ----------

test('a field this build does not know survives the round trip', () => {
  // The panel rewrites the whole array on every edit. A field the SERVER gains before the extension
  // does would be silently deleted by the first keystroke on the roles page — which is exactly how
  // `remoteVendor` was lost by three releases of this extension, one 400 at a time.
  const kept = rolesFrom([{ id: 'Requirements', name: 'Mine', kind: 'document' }])[0]!;

  assert.strictEqual((kept as unknown as Record<string, unknown>)['kind'], 'document');
  assert.strictEqual(kept.name, 'Mine', 'and the fields it does know are still read');
});
