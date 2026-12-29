import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { RUNTIMES } from '../models';
import { vendorsFrom } from '../vendors';

/**
 * A runtime this build knows must survive being read back from settings.
 *
 * <p><b>What went wrong.</b> `Runtime` gained `'local'` and the `RUNTIMES` array that
 * `vendorsFrom` validates against did not. An unknown runtime is deliberately rewritten to
 * `codex` — it is the one that takes a base URL, so it is the safest guess — which meant every
 * saved local reviewer came back as a CODEX reviewer. The row kept its name, so the panel showed
 * `local` while listing GPT-5.6 and offering codex's run and install buttons, and a round would
 * have been sent through the Codex CLI: the exact thing the local runtime exists to avoid, and the
 * thing measured as costing 21k tokens of someone else's system prompt before any review.</p>
 *
 * <p>The comment above that line already warned about this in so many words — "every runtime this
 * build KNOWS must be listed in RUNTIMES" — which is the argument against fixing it with a longer
 * comment. `Runtime` is now DERIVED from `RUNTIMES`, so the two cannot disagree; these tests cover
 * what the type cannot: that a saved vendor survives the round trip.</p>
 */

/**
 * The one runtime that deliberately does not survive, named here so the exception is a decision
 * rather than a gap: Google retired Code Assist for individual accounts, so a saved `gemini`
 * reviewer with no base URL is MIGRATED to `antigravity` — `migrateRetired`, which has its own
 * tests. Every other runtime must come back as itself.
 */
const MIGRATED = 'gemini';

test('every runtime this build knows survives being read back', () => {
  for (const runtime of RUNTIMES.filter((r) => r !== MIGRATED)) {
    const [vendor] = vendorsFrom([{ id: 'r', runtime, model: 'm', enabled: true }]);

    assert.equal(
      vendor.runtime,
      runtime,
      `a saved ${runtime} reviewer came back as ${vendor.runtime} — it would run the wrong vendor`,
    );
  }
});
