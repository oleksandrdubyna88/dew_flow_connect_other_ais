import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { join } from 'node:path';
import { test } from 'node:test';

/**
 * Every generated file in this package still is what its generator produces.
 *
 * <p>The catalog's own agreement test compares the GENERATED FILE with the SEED, which catches a
 * file left behind by a seed edit. It cannot catch the other direction: change the generator's
 * mapping and the committed file still matches the seed, every test stays green, and the next person
 * to run the script silently changes the panel's catalog. Same for the help page, one level worse —
 * <code>helpPrompts.test.ts</code> compares each ENTRY against the <code>.md</code> file it came
 * from, so a changed grouping, order or label leaves it green while the page changes.</p>
 *
 * <p>So each generator gained a <code>--check</code> mode: it renders exactly what it would write
 * and compares, writing nothing. Raised by codex and gemini on story C1's plan round, three times
 * between them.</p>
 */

const SCRIPTS = [
  'generate-builtin-roles.mjs',
  'generate-help-prompts.mjs',
  // Added 2026-09-21. This one guards a SECURITY measure rather than a catalog: the module it
  // generates is what the redactor reads, and a stale copy is a word the extension no longer
  // treats as a secret while the server still does.
  'generate-credential-words.mjs',
  // Added 2026-10-01, the "question consultant" plan S1: the capability table the settings tab blocks an
  // incompatible model + prompt pair with (A3). A stale copy is a pair the panel lets a person save
  // and the server refuses — or admits — with nothing on either side saying so.
  'generate-runtime-capabilities.mjs',
  // Added 2026-10-02, the "question consultant" plan S4: the three shipped base prompts the Question consultant
  // tab shows and restores. A stale copy is a Restore default that puts back words the server no longer ships.
  'generate-question-prompts.mjs',
  // Added 2026-10-04, the "one model catalog" plan E1.2: which runtime serves the consultant and the chat, and the
  // efforts each accepts. A stale copy is a picker offering what the CLI or coai-mcp then refuses.
  'generate-feature-availability.mjs',
  // The stops and the ways of the map of the gates, from shared/gate-map.json (issue #1274).
  'generate-gate-map.mjs',
] as const;

// out/test at run time, so two levels reach the package root.
const scriptsDir = join(__dirname, '..', '..', 'scripts');

for (const script of SCRIPTS) {
  test(`${script} still produces the file that is committed`, () => {
    const run = spawnSync(process.execPath, [join(scriptsDir, script), '--check'], {
      encoding: 'utf8',
    });

    assert.strictEqual(
      run.status,
      0,
      `${script} --check failed:\n${run.stdout}${run.stderr}`,
    );
  });
}
