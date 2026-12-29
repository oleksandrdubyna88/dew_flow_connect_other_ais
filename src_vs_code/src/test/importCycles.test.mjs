import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { join } from 'node:path';
import { test } from 'node:test';
import { cyclesIn, graphOf } from '../../scripts/import-graph.mjs';

/**
 * No module of the chat command may sit in an import cycle, and the rest may only improve.
 *
 * <p><b>Why this test exists, precisely.</b> A cycle between two ES modules bundles without
 * complaint — esbuild resolves the symbols and the build is green — and fails at RUNTIME with
 * <code>Cannot access 'X' before initialization</code>, or a call on <code>undefined</code>, when
 * the module still initialising reaches for a binding the other has not reached yet. Nothing in this
 * repository starts an extension host, so no other check here can see it.</p>
 *
 * <p>Splitting one 4 183-line file into fifteen is exactly the change that invents cycles, and three
 * reviewers said so at the plan round: the bundle succeeding is not evidence that the graph is
 * acyclic. It is measured now instead.</p>
 *
 * <p>A RATCHET rather than a ban. Nine cycles predate this check; banning cycles outright would mean
 * arguing with the author of each before anything could land, and a rule nobody can satisfy is a
 * rule that gets deleted. The nine are frozen by name so a TENTH is named the day it appears, and
 * the count may only fall.</p>
 */

const SOURCE = join(import.meta.dirname, '..', '..', 'src');

/**
 * The cycles this repository had when the check was written, 2026-09-17.
 *
 * <p>Every one is a pair of modules that reference each other's types or constants. None involves
 * the chat command or anything split out of it, which is the claim the test below makes separately
 * and the reason this list is frozen rather than fixed: untangling nine unrelated pairs is not part
 * of a refactor that promises no behaviour change.</p>
 *
 * <p><b>NINE → EIGHT on 2026-09-17, and this is the ratchet moving in the direction it was built
 * for.</b> `chatModels ↔ chatPage` is gone: `chatModels.ts:1` took `ChatModelChoice` from the page
 * and the page takes `ChatProvider` back, so that ONE import of a four-field interface was the
 * entire return edge. The interface moved to `chatContracts.ts` and nothing else in `chatModels`
 * reaches the page at all. The gate over the split had accepted it as "couples config to the page
 * — true and pre-existing" and filed it as tidiness; it was a ratchet entry.</p>
 *
 * <p>Deleting this line is only legal in the commit that makes it untrue, which is what the test
 * below enforces from both sides: it fails while the cycle survives, and it fails if the entry is
 * removed while the cycle survives.</p>
 */
const KNOWN = [
  'builtinRoles.generated ↔ prompts',
  'claudeModels ↔ models',
  'helpContent ↔ helpDe',
  'helpContent ↔ helpEs',
  'helpContent ↔ helpRu',
  'helpContent ↔ helpUk',
  'models ↔ vendors',
  'roundsCsv ↔ roundsDbRead ↔ roundsExport',
];

test('the cycles this repository already had are frozen, and the count may only fall', () => {
  const rings = cyclesIn(graphOf(SOURCE)).map((ring) => ring.join(' ↔ '));
  const added = rings.filter((one) => !KNOWN.includes(one));

  assert.deepEqual(added, [], 'a NEW import cycle appeared; it will bundle and fail at runtime');
  assert.ok(rings.length <= KNOWN.length,
    `the cycle count rose from ${KNOWN.length} to ${rings.length}`);
  // Gone is good, and the list is meant to shrink — but it must shrink in the file too, or the next
  // person reads a frozen list that is partly fiction.
  const fixed = KNOWN.filter((one) => !rings.includes(one));
  assert.deepEqual(fixed, [],
    'a cycle in the frozen list is gone, which is good — take it out of KNOWN so the list stays true');
});
