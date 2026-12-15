import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFileSync, readdirSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { DATA_TO_LEAVE, DATA_TO_MOVE, HISTORY_THAT_CLASHES, MOVES_WITHOUT_CLASHING } from '../dataDir';

/**
 * What is written under the data directory, and whether anything has been forgotten.
 *
 * <p><b>Why this exists.</b> The list the panel moved by named four entries. The server and the
 * extension between them write more than twenty. A person following the instructions on screen
 * therefore lost their edited prompts, their whole spending history, the entire chat half of the
 * product and the newest rounds — the ones still in the write-ahead log — and was told it had
 * worked, because a copy that misses a file does not fail.</p>
 *
 * <p><b>Why a scan and not a longer list.</b> A second hand-written list drifts exactly the way the
 * first one did, and the drift is silent for as long as nobody moves a directory. So the drift is
 * the thing under test: every path either half composes under its data directory must be named in
 * `shared/data-inventory.json`. The day somebody adds a persistent directory, this is red — in the
 * commit that adds it, rather than in an audit a year later.</p>
 *
 * <p>The scan reads SOURCE, which is a shape of test this repository is otherwise moving away from,
 * and the reason it is right here is the reverse of the usual one: what is being asserted IS a fact
 * about the source — "every place that composes such a path" — and no amount of running the program
 * can enumerate the paths it did not take.</p>
 */

const REPO = resolve(__dirname, '..', '..', '..');

interface Entry {
  readonly path: string;
  readonly kind: 'file' | 'directory';
  readonly move: boolean;
  readonly mention: boolean;
  /** Whether its presence in a DESTINATION refuses the move. Absent on everything that never moves. */
  readonly clash?: boolean;
  /** What a backup of the data folder does with it (data folder backup plan, D7): copied, a snapshot (coai.db only) or never. */
  readonly backup?: boolean | string;
  readonly why: string;
}

const INVENTORY = (JSON.parse(
  readFileSync(join(REPO, 'shared', 'data-inventory.json'), 'utf8'),
) as { entries: Entry[] }).entries;

/** An entry as the scan sees it: the first path segment, with no trailing slash. */
function segment(path: string): string {
  return path.replace(/\/$/u, '');
}

const NAMED = new Set(INVENTORY.map((entry) => segment(entry.path)));

// ---------- the constants the product actually uses ----------

test('what the panel says to move is what the inventory says carries history', () => {
  assert.deepEqual(
    [...DATA_TO_MOVE].sort((a, b) => a.localeCompare(b)),
    INVENTORY.filter((entry) => entry.move).map((entry) => entry.path).sort((a, b) => a.localeCompare(b)),
  );
});

test('and what it says to leave is what the inventory says is a trap', () => {
  // Only the two that are SILENT when got wrong. The regenerated ones are left out of the sentence
  // on purpose — a panel that lists nine things nobody needs to think about is a panel nobody reads.
  assert.deepEqual(
    [...DATA_TO_LEAVE].sort((a, b) => a.localeCompare(b)),
    INVENTORY.filter((entry) => !entry.move && entry.mention).map((entry) => entry.path)
      .sort((a, b) => a.localeCompare(b)),
  );
});

test('what refuses a destination is what the inventory marks as clashing', () => {
  // Two questions about one entry, and they are the same for everything except logs/. The lists are
  // DERIVED from `move` and `clash` rather than one being a filter over the other with a name
  // written into it — a filter with a magic string cannot be changed independently of the list it
  // filters, which is what a reviewer said and what this pins. (codex and local, code round.)
  assert.deepEqual(
    [...HISTORY_THAT_CLASHES].sort((a, b) => a.localeCompare(b)),
    INVENTORY.filter((entry) => entry.clash === true).map((entry) => entry.path)
      .sort((a, b) => a.localeCompare(b)),
  );
});

test('and what moves without clashing is exactly the logs and the finished role jobs', () => {
  assert.deepEqual(
    [...MOVES_WITHOUT_CLASHING],
    INVENTORY.filter((entry) => entry.move && entry.clash !== true).map((entry) => entry.path),
  );
});

test('every entry says why, because the why is what a person decides on', () => {
  for (const entry of INVENTORY) {
    assert.ok(entry.why.length > 15, `${entry.path}: "${entry.why}" is not a reason`);
  }
});

test('the logs travel with the history they describe', () => {
  // Operator's decision, 2026-09-15. A log is the only place some things are written down — each
  // reviewer's command line, each failure with its reason — and somebody moving to a NAS so their
  // history survives reinstalling the machine wants that as much as the rounds. It was filed as
  // "written again by itself", which is true of the NEXT run and no use at all for the ones already
  // recorded.
  assert.ok(DATA_TO_MOVE.includes('logs/'));
});

test('a history from before the database is carried too', () => {
  // `rounds.md` is what the rounds log WAS until 2026-09-05. Nothing writes it any more, which is
  // precisely why it would have been left behind for ever on a machine about to be reformatted.
  assert.ok(DATA_TO_MOVE.includes('rounds.md'));
});

test('the live engine state and the dead log folder stay behind', () => {
  // Found by LOOKING at a real installation, not by scanning the source (2026-09-15, against
  // V:\connectOtherAis and the default directory of a machine in daily use). The scan reads paths
  // the code composes TODAY; these are composed elsewhere or were composed by a version nobody runs
  // any more, and a data directory that has been in use for months holds all three.
  const named = new Map(INVENTORY.map((entry) => [entry.path, entry]));

  for (const path of ['engines/', 'bin/', 'settings.json.bak']) {
    const entry = named.get(path);
    assert.ok(entry !== undefined, `${path} is in a real data directory and the inventory omits it`);
    assert.equal(entry!.move, false, `${path} carries no live history and must not be copied`);
  }
});

test('the database brings its write-ahead log with it', () => {
  // Named on its own because it is the one loss that is invisible from both ends: coai.db copies
  // cleanly, the rounds that were committed last are in the sidecar, and nothing reports anything.
  assert.ok(DATA_TO_MOVE.includes('coai.db-wal'), 'the newest rounds live here until a clean shutdown');
  assert.ok(DATA_TO_MOVE.includes('coai.db-shm'));
});

// ---------- and nothing either half writes is missing from it ----------

/** Every `.ts` and `.cs` file of both halves, with the generated and vendored trees skipped. */
function sourcesUnder(dir: string, extension: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const here = join(dir, entry.name);
    if (entry.isDirectory()) {
      return ['node_modules', 'out', 'bin', 'obj', 'test', 'tests', 'generated'].includes(entry.name)
        ? []
        : sourcesUnder(here, extension);
    }

    return entry.name.endsWith(extension) ? [here] : [];
  });
}

/**
 * Every literal first segment composed under a data directory, in either language.
 *
 * <p>The two spellings are the two languages' own: `Path.Combine(dataDir, "x")` in C# — with the
 * variable named `dataDir`, `_dataDir` or `settings.DataDir`, which is every spelling in the tree —
 * and `join(dataDir, 'x')` or `joinPath(dir, 'x')` in TypeScript. A composition that uses a CONSTANT
 * rather than a literal is caught by the constants' own test above; this is for the literals, which
 * is how every entry that went missing went missing.</p>
 */
function composedSegments(): Map<string, string> {
  const found = new Map<string, string>();
  const patterns: readonly RegExp[] = [
    /Path\.Combine\(\s*(?:settings\.)?_?[dD]ata[dD]ir\s*,\s*"([^"]+)"/gu,
    /(?:^|[^.\w])(?:join|joinPath)\(\s*(?:this\.)?(?:coaiDataDir\(\)|dataDir|_dataDir)\s*,\s*['"]([^'"]+)['"]/gu,
  ];

  const files = [
    ...sourcesUnder(join(REPO, 'src_mcp'), '.cs'),
    ...sourcesUnder(join(REPO, 'src_vs_code', 'src'), '.ts'),
  ];

  for (const file of files) {
    const text = readFileSync(file, 'utf8');
    for (const pattern of patterns) {
      for (const match of text.matchAll(pattern)) {
        found.set(match[1]!, file.slice(REPO.length + 1));
      }
    }
  }

  return found;
}

test('every path either half composes under the data directory is in the inventory', () => {
  const composed = composedSegments();

  // A scan that matched nothing would pass for ever, which is the failure mode of every structural
  // test. It found twenty-odd when it was written.
  assert.ok(composed.size >= 10, `the scan found only ${composed.size} paths — its patterns have rotted`);

  const missing = [...composed].filter(([path]) => !NAMED.has(path));

  assert.deepEqual(
    missing,
    [],
    'these are written under the data directory and the inventory has never heard of them. Add each '
    + 'one with its fate: does it carry history that a move must take, or is it written again by '
    + 'itself? Getting that wrong is silent in both directions.',
  );
});

// ---------- the v2 migration's archive is history; its markers are not ----------

test('the archived v1 stores travel with the data folder, and the marker, the journal and the claims stay behind', () => {
  // `migrations/v1-archive/` holds the ONLY copy of the qphase and cadence history the v2 migration
  // archived (E1.S4). A move that left it behind loses that history and reports success. The rest of
  // `migrations/` — the marker v2.done and the journal — is evidence about THIS folder; carried to
  // another, the marker would say a folder was migrated that was not.
  const named = new Map(INVENTORY.map((entry) => [entry.path, entry]));
  const archive = named.get('migrations/v1-archive/');
  assert.ok(archive !== undefined, 'the archive has its own inventory entry, because its fate differs from its parent folder');
  assert.equal(archive!.kind, 'directory');
  assert.equal(archive!.move, true, 'the only copy of the history');
  assert.equal(archive!.clash, true, 'a second installation\'s archive would land on top of this one');
  assert.ok(DATA_TO_MOVE.includes('migrations/v1-archive/'));
  assert.ok(HISTORY_THAT_CLASHES.includes('migrations/v1-archive/'));

  const folder = named.get('migrations/');
  assert.ok(folder !== undefined);
  assert.equal(folder!.move, false, 'the marker and the journal describe this folder only');
  assert.ok(!DATA_TO_MOVE.includes('migrations/'), 'moving the whole folder would carry v2.done to a folder that was never migrated');
  assert.ok(named.get('claims/')!.move === false, 'a lease and claims are handles, never content');
});

// ---------- what a backup of the data folder does with each entry (research/PLAN_data_folder_backup.md, D7) ----------

test('every entry says what a backup does with it: true, false, or "snapshot"', () => {
  // The server's half of this census is BackupSetTests.cs, which also holds BackupSet.cs level with this file. An entry
  // added without the field would be backed up by nobody's decision, so it is red here on the day it is added.
  for (const entry of INVENTORY) {
    assert.ok(
      entry.backup === true || entry.backup === false || entry.backup === 'snapshot',
      `${entry.path}: "backup" must be true, false or "snapshot"; it is ${JSON.stringify(entry.backup)}`,
    );
  }
});

test('what moves is backed up, except the database, which is a snapshot, and its two sidecars, which the snapshot holds', () => {
  const sidecars = ['coai.db-wal', 'coai.db-shm'];
  for (const entry of INVENTORY.filter((candidate) => candidate.move)) {
    const expected = entry.path === 'coai.db' ? 'snapshot' : sidecars.includes(entry.path) ? false : true;
    assert.equal(entry.backup, expected, entry.path);
  }
});

test('what cannot move is never backed up, the keys and the Team-server sign-ins first among them', () => {
  for (const entry of INVENTORY.filter((candidate) => !candidate.move)) {
    assert.equal(entry.backup, false, entry.path);
  }
  const named = new Map(INVENTORY.map((entry) => [entry.path, entry]));
  assert.equal(named.get('keys/')?.backup, false, 'a backup of keys/ is a copy of every key');
  assert.equal(named.get('servers/')?.backup, false, 'a backup of servers/ is a copy of every sign-in');
  assert.equal(named.get('backup/')?.backup, false, 'the backup\'s own local state is not backed up');
});
