import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import {
  Run, WithKeysFile,
  writeDecide, writeDecisions,
} from '../roundsDbRead';
import { TOO_OLD_FOR_COMMENTS } from '../commentContract';

/**
 * Reading the rounds database — and the four version pairings of doing so.
 *
 * <p>The extension and `coai-mcp` update separately, so all four happen in the field. The hinge is
 * one flag: a new extension asks with `--paged`, a server too old for it exits 64, and the extension
 * asks again without it. A new server given no `--paged` answers exactly what it answered
 * yesterday.</p>
 */

/** Records every call, and answers whatever the test lined up for it. */
function calls(...answers: readonly { code: number; output: string }[]): { run: Run; seen: string[][] } {
  const seen: string[][] = [];
  let at = 0;

  return {
    seen,
    run: async (args) => {
      seen.push([...args]);
      const answer = answers[Math.min(at, answers.length - 1)];
      at += 1;

      return answer ?? { code: 1, output: '' };
    },
  };
}

// ---------- one round's findings, and the three things "none" can mean ----------

// --------------------------------------------------------------------------------------------
// The pairs — and the two shapes a server of either age answers with (story 2.1).
// --------------------------------------------------------------------------------------------

// --------------------------------------------------------------------------------------------
// The real method (story 2.3) — one pair, both commits, and the one exit code that means "update".
// --------------------------------------------------------------------------------------------

// ---------- the file at its revision (story 3.1), and the same three things "no" can mean ----------

// --------------------------------------------------------------------------------------------
// Writing decisions — `--pairs-keep`, and `--pairs-decide` with a person's words (story 4.2).
// `writeKeep` had no test before this story touched it; these are its first.
// --------------------------------------------------------------------------------------------

/** A decisions file that is only ever a string: what was asked for, and where it went. */
function fileless(): { withFile: WithKeysFile; asked: string[] } {
  const asked: string[] = [];

  return {
    asked,
    withFile: async (json, use) => {
      asked.push(json);

      return use('decisions.json');
    },
  };
}

test('decisions with words go to --pairs-decide, the words beside each keep', async () => {
  const { run, seen } = calls({ code: 0, output: '{"decided":1}' });
  const { withFile, asked } = fileless();

  const written = await writeDecide('coai-mcp.exe', [{ findingId: 7, keep: 1, comment: 'it races' }], withFile, run);

  assert.deepEqual(written, { ok: true, decided: 1 });
  assert.deepEqual(seen, [['--pairs-decide', '--in', 'decisions.json']]);
  assert.deepEqual(JSON.parse(asked[0]!), { items: [{ findingId: 7, keep: 1, comment: 'it races' }] });
});

test('an old binary is NOT handed a batch that carries words: it would keep the keep and lose them', async () => {
  const { run, seen } = calls({ code: 64, output: '' }, { code: 0, output: '{"decided":1}' });

  const written = await writeDecisions(
    'coai-mcp.exe', [{ findingId: 7, keep: 1, comment: 'the words' }], fileless().withFile, run);

  assert.deepEqual(written, { ok: false, tooOld: true, why: TOO_OLD_FOR_COMMENTS });
  assert.deepEqual(seen.map((args) => args[0]), ['--pairs-decide'], '--pairs-keep was never asked');
});
