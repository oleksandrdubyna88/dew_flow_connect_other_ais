import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import { BUILTIN_ROLES } from '../builtinRoles.generated';

/**
 * The panel's catalog against the seed both halves read.
 *
 * <p>This is one half of what replaced a test that parsed C# SOURCE with a regular expression to
 * check that two lists of twenty-five prompts still matched. That test broke on a reformat and was
 * blind to any field it had not been taught. Now each half asserts its own LOADER against
 * `shared/builtin-roles.json`: `BuiltinRoleCatalogTests.cs` for the server's embedded copy, this
 * for the panel's generated one. A seed edit that either side misses goes red on that side, for the
 * reason it actually happened.</p>
 *
 * <p>It is therefore also the test that fails when somebody edits the seed and forgets to run
 * <code>node src_vs_code/scripts/generate-builtin-roles.mjs</code>.</p>
 */

interface SeedPrompt {
  readonly id: string;
  readonly label: string;
  readonly purpose: string;
}

interface SeedRole {
  readonly id: string;
  readonly name: string;
  readonly stage: string;
  readonly programmingTask: boolean;
  readonly prompts: readonly SeedPrompt[];
}

// out/test at run time, so three levels reach the repository root — the same walk
// `teamServers.test.ts` makes for its own shared fixture.
const SEED: readonly SeedRole[] = JSON.parse(
  readFileSync(join(__dirname, '..', '..', '..', 'shared', 'builtin-roles.json'), 'utf8'),
).roles;

test('the generated catalog is the seed, field for field', () => {
  assert.deepStrictEqual(
    BUILTIN_ROLES.map((r) => ({
      id: r.id,
      name: r.name,
      stage: r.stage,
      programmingTask: r.programmingTask,
      prompts: r.prompts.map((p) => ({ id: p.id, label: p.label, purpose: p.purpose })),
    })),
    SEED.map((r) => ({
      id: r.id,
      name: r.name,
      stage: r.stage,
      programmingTask: r.programmingTask,
      prompts: r.prompts.map((p) => ({ id: p.id, label: p.label, purpose: p.purpose })),
    })),
    'run `node src_vs_code/scripts/generate-builtin-roles.mjs` — the generated file is behind the seed',
  );
});
