import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { spawnSync } from 'node:child_process';

import { readPairs } from '../roundsDbRead';
import { ownedTemp } from './ownedTemp';

/**
 * The REAL binary's answer, parsed by the REAL reader.
 *
 * <p><b>Why hand-written JSON was not enough.</b> Every other test of this contract feeds `parseBugs`
 * a fixture somebody typed, so both sides can agree perfectly with each other and disagree with what
 * `coai-mcp` actually prints. A field renamed on the server — `unprocessed` to something else — would
 * leave `parseBugs` spreading its defaults and returning `read: true`, and the panel would show a
 * corpus of zero candidates with a Collect button that looks fine. This product has shipped its two
 * halves out of step before; a contract nothing exercises end to end is a contract nobody is holding.
 * (Code round, codex, twice.)</p>
 *
 * <p><b>It skips when the binary is not built</b> rather than failing. The extension suite must run in
 * a checkout where nobody has built the server — that is an ordinary state, not a defect — and a test
 * that goes red for it would be a test people learn to ignore. When the binary IS there, which is
 * every CI run and every local run after a build, it is exercised.</p>
 */

/** The debug build, beside this package. */
function server(): string {
  const exe = process.platform === 'win32' ? 'coai-mcp.exe' : 'coai-mcp';

  return path.join(process.cwd(), '..', 'src_mcp', 'src', 'bin', 'Debug', 'net10.0', exe);
}

const built = fs.existsSync(server());

/**
 * The mode that makes the database a seed fills: a WRITER. `--bugs-json` did it until E5.7, when every mode the
 * extension launches to READ stopped creating the database and its folder (research/PLAN_paths_per_side.md, risk item C;
 * `AReaderModeNeverMakesTheDataDirectoryTests.cs`). `--requeue-refused` opens for writing — creating and migrating — and
 * on an empty database changes nothing.
 */
const MAKES_THE_DATABASE = ['--requeue-refused'];

/**
 * The SIXTEEN field names, derived from both sides rather than agreed by hand.
 *
 * <p><b>The risk two providers named, and the reason the live check above cannot close it.</b>
 * `ReviewPair` is written twice — a C# positional record serialised camelCase, and a TypeScript
 * interface — so `fixSha` against `fix_sha` would leave every suite green while the page rendered
 * honest-looking absences, indistinguishable from an older server and therefore unnoticeable by
 * looking. The live check runs the real binary through the real reader, but against an EMPTY corpus:
 * nothing in this repository can seed a pair from outside the collector, and adding a CLI mode to
 * make a test possible would be changing the product to suit its tests.</p>
 *
 * <p>So the names are compared at their SOURCES: the record's properties, camelCased the way
 * `JsonSourceGenerationOptions(PropertyNamingPolicy = CamelCase)` will case them, against the
 * interface's own fields. It is a structural read across projects — the third in this suite, after
 * `SourceLanguage` and `Placeholders.cs` — and it fails loudly on a missing file rather than
 * quietly.</p>
 *
 * <p><b>What it does not prove:</b> that a populated row survives the round trip. Only a seeded
 * corpus could, and `research/module_tests.md` records that gap rather than implying it is closed.</p>
 */
test('both halves of the wire name the same sixteen fields', () => {
  const read = (from: string): string => {
    const at = path.join(process.cwd(), '..', from);
    assert.ok(fs.existsSync(at), `${from} has moved — this test is reading nothing`);

    return fs.readFileSync(at, 'utf8');
  };

  const record = /public sealed record ReviewPair\(([^;]*)\);/u.exec(read('src_mcp/src/Store/ReviewPair.cs'));
  assert.ok(record !== null, 'the ReviewPair record is no longer declared as one positional list');
  const served = [...(record[1] ?? '').matchAll(/\b(?:long|int|string)\s+([A-Z][A-Za-z]*)/gu)]
    .map((found) => `${(found[1] ?? '').charAt(0).toLowerCase()}${(found[1] ?? '').slice(1)}`);

  const shape = /export interface ReviewPair \{([\s\S]*?)\n\}/u.exec(read('src_vs_code/src/reviewPair.ts'));
  assert.ok(shape !== null, 'the ReviewPair interface is no longer declared where this looks');
  const wanted = [...(shape[1] ?? '').matchAll(/readonly ([a-zA-Z]+)\??:/gu)].map((found) => found[1]);

  assert.ok(served.length >= 16, `the record read as ${served.length} fields — the regex is wrong`);
  assert.deepEqual([...served].sort(), [...wanted].sort(),
    'the two halves of the --pairs-json contract no longer name the same fields');
});

/**
 * A POPULATED pair, written into the real database, printed by the real binary, parsed by the real
 * reader — every one of the sixteen fields checked by value.
 *
 * <p><b>This is the check the story shipped without, and said so rather than implying otherwise.</b>
 * Two reviewers asked for it; the answer at the time was that nothing here can seed a pair from
 * outside the collector, and adding a CLI mode to make a test possible would be changing the product
 * to suit its tests. Both halves of that were true and the conclusion was still wrong: Node 22.5
 * brought `node:sqlite` into the runtime, so a test can write the rows itself. The product is
 * untouched and the gap is closed.</p>
 *
 * <p><b>The server makes the schema; this only fills it.</b> A {@link MAKES_THE_DATABASE} call first, so every
 * table and every migration is the binary's own work — a test that wrote its own `CREATE TABLE`
 * would be asserting against a schema it invented, which is the failure this whole file exists to
 * avoid. Then four rows, through the three tables `Pairs()` actually joins: `repo_path` comes from
 * `sessions`, `head_sha` from `rounds`, and the rest from `findings` and `collect_pairs`.</p>
 *
 * <p>The two shas are DIFFERENT on purpose. `head_sha` is the commit the reviewers read and
 * `fix_sha` the commit the walk found the fix in, and the page labels each side of the complexity
 * with its own — so a projection that read one where the other belonged would render a row that is
 * confidently wrong about half of itself, and only distinct values can catch it.</p>
 */
test('a seeded pair survives the real binary and the real reader, field by field',
  { skip: built ? false : 'the server is not built' }, async () => {
    const data = ownedTemp('coai-seeded');
    try {
      await seedOnePair(data);

      const answer = await readPairs(server(), 5, realRunIn(data));

      assert.ok(answer.ok, `the reader refused the binary's output: ${answer.ok ? '' : answer.why}`);
      assert.equal(answer.pairs.length, 1, 'one pair was seeded, so one must come back');
      assert.deepEqual(answer.pairs[0], {
        findingId: 7,
        symbolName: 'method_1',
        language: 'CSharp',
        skeletonBefore: 'void method_1() { }',
        skeletonAfter: 'void method_1() { lock (var_1) { } }',
        keep: -1,
        severity: 'Major',
        category: 'Reliability',
        title: 'a race',
        repoPath: 'D:/repo',
        headSha: 'aaaa111aaaa',
        fixSha: 'bbbb222bbbb',
        file: 'src/Totals.cs',
        line: 42,
        why: 'two writers, one row',
        fix: 'take the lock',
        // Seeded with values rather than left at their defaults: an empty field that came back empty
        // proves nothing about its NAME, and a rename is exactly what this contract exists to catch.
        comment: 'it bit us twice',
        sentUtc: '2026-09-18T00:03:00Z',
        commentLost: 'the first one stays',
      }, 'a field was lost, defaulted or crossed with another on the way across the wire');
    } finally {
      fs.rmSync(data, { recursive: true, force: true });
    }
  });

/** A `Run` that spawns the real binary against one data directory — the way the panel's `serverRun` does. */
function realRunIn(data: string): (args: readonly string[]) => Promise<{ code: number; output: string }> {
  return async (args) => {
    const ran = spawnSync(server(), [...args], {
      encoding: 'utf8', env: { ...process.env, COAI_DATA_DIR: data }, timeout: 60_000,
    });

    return { code: ran.status ?? 1, output: `${ran.stdout ?? ''}${ran.stderr ?? ''}` };
  };
}

/**
 * One pair, seeded into a database whose schema the BINARY made — so what is filled is the real thing.
 *
 * <p>`sent` decides whether the pair has been acknowledged and carries a lost comment, which is what
 * the field-by-field test reads back; a decision test needs it unsent, because a sent pair's words
 * cannot change.</p>
 */
async function seedOnePair(data: string, { sent = true }: { readonly sent?: boolean } = {}): Promise<void> {
      const made = spawnSync(server(), MAKES_THE_DATABASE, {
        encoding: 'utf8', env: { ...process.env, COAI_DATA_DIR: data }, timeout: 60_000,
      });
      assert.equal(made.status, 0, `the server would not open its database: ${made.stderr}`);

      const { DatabaseSync } = await import('node:sqlite');
      const db = new DatabaseSync(path.join(data, 'coai.db'));
      try {
        db.exec(`
          INSERT INTO sessions (id, repo_path, branch, opened_utc)
            VALUES ('s1', 'D:/repo', 'main', '2026-09-18T00:00:00Z');
          INSERT INTO rounds (id, session_id, stage, number, status, verdict,
                              started_utc, completed_utc, head_sha)
            VALUES (1, 's1', 'CodeReview', 1, 'done', 'proceed',
                    '2026-09-18T00:00:00Z', '2026-09-18T00:01:00Z', 'aaaa111aaaa');
          INSERT INTO findings (id, round_id, ordinal, severity, category, file, line,
                                title, why, fix, fix_sha)
            VALUES (7, 1, 0, 'Major', 'Reliability', 'src/Totals.cs', 42,
                    'a race', 'two writers, one row', 'take the lock', 'bbbb222bbbb');
          INSERT INTO collect_pairs (finding_id, symbol_name, language,
                                     skeleton_before, skeleton_after, written_utc, keep,
                                     comment, sent_utc, comment_lost)
            VALUES (7, 'method_1', 'CSharp',
                    'void method_1() { }', 'void method_1() { lock (var_1) { } }',
                    '2026-09-18T00:02:00Z', -1,
                    ${sent ? "'it bit us twice', '2026-09-18T00:03:00Z', 'the first one stays'" : "'', '', ''"});
        `);
      } finally {
        db.close();
      }
}
