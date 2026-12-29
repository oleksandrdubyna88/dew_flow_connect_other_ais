import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { join, resolve } from 'node:path';
import { readFileSync } from 'node:fs';
import { coaiDataDir, whereData } from '../dataDir';

/** The configured root as the server also resolves it — absolute, and native to this platform. */
const ROOT = resolve('/srv/coai');

/**
 * The extension resolves the data directory exactly as `coai-mcp` does.
 *
 * <p>This is the seam `dataDir.ts` has always warned about in its own docstring: the EXTENSION
 * writes the Team-server token into this directory and the MCP shim READS it, so a divergence here
 * is a silent "not signed in" — the token is written somewhere nobody looks.</p>
 *
 * <p>Issue #115 added a way to partition a chosen directory per side, so Windows and WSL can be
 * pointed at one NAS without writing the same SQLite file. That rule is `PanelSettings` in C#, and
 * these are the cases where this half must agree with it.</p>
 *
 * <p>The side is a NAME rather than something derived, and that is what makes agreement possible at
 * all: deriving it would mean computing one string twice — `os.hostname()` here,
 * `Environment.MachineName` there — and those differ in case and in whether they carry a domain.</p>
 */

function withEnv(vars: Record<string, string | undefined>, run: () => void): void {
  const saved: Record<string, string | undefined> = {};
  for (const [name, value] of Object.entries(vars)) {
    saved[name] = process.env[name];
    if (value === undefined) {
      delete process.env[name];
    } else {
      process.env[name] = value;
    }
  }
  try {
    run();
  } finally {
    for (const [name, value] of Object.entries(saved)) {
      if (value === undefined) {
        delete process.env[name];
      } else {
        process.env[name] = value;
      }
    }
  }
}

test('a side that was asked for and cannot be used is REFUSED, never the shared root', () => {
  // The finding seven reviewers raised on the server's half. Falling back to the root is the
  // feature inverted: `wsl/node1` is a plausible thing to type, and treating it as "no side" puts
  // this installation and every other one on the root's single database.
  for (const side of ['../shared', '..', '.', 'a/b', 'a\\b', 'wsl/node1', 'a:b', 'a b']) {
    withEnv({ COAI_DATA_DIR: '/srv/coai', COAI_DATA_SIDE: side }, () => {
      assert.throws(() => coaiDataDir(), /COAI_DATA_SIDE/u,
        `a side called '${side}' must be refused rather than silently ignored`);
    });
  }
});

// ---------- the shared vectors, which are the only thing that can catch a drift ----------

/**
 * The vectors both halves assert, read from the file that sits outside both of them.
 *
 * <p>Each side's own unit tests are self-consistent and therefore blind to a divergence — the
 * failure is only visible from outside, as a token written where the shim does not look or a panel
 * giving migration advice the server's startup log contradicts. Raised by codex and gemini
 * independently on the plan round of this half.</p>
 */
interface Vector {
  readonly why: string;
  readonly dataDir: string;
  readonly dataSide: string;
  readonly dir: string;
  readonly settingsPath: string;
  readonly logsPath: string;
  readonly serverNoticesPath: string;
  readonly refused: boolean;
  readonly rootHasDatabase: boolean;
  readonly dirExists: boolean;
  readonly notes: readonly string[];
}

const VECTORS: readonly Vector[] = JSON.parse(
  readFileSync(resolve(__dirname, '../../..', 'shared/data-side-vectors.json'), 'utf8'),
).vectors;
/**
 * `<root>` and `<default>` stand for paths the two languages spell for themselves.
 *
 * <p>Built with `join`, never by concatenating the vector text: on Windows ROOT is
 * `C:\srv\coai` and appending `/windows` produced a mixed-separator string that the
 * production resolver — and `Path.Combine` on the C# side — never writes. The first version
 * did exactly that and would have failed on the platform this feature is FOR. (codex, code
 * round; the `replaceAll` it also flagged was a no-op.)</p>
 */
function expected(vector: Vector): string {
  return vector.dir === '<default>'
    ? coaiDataDirWithNothingSet()
    : join(ROOT, ...vector.dir.replace('<root>', '').split('/').filter((part) => part.length > 0));
}

function coaiDataDirWithNothingSet(): string {
  let answer = '';
  withEnv({ COAI_DATA_DIR: undefined, COAI_DATA_SIDE: undefined }, () => {
    answer = coaiDataDir();
  });

  return answer;
}

test('every shared vector resolves to the directory the server resolves', () => {
  for (const vector of VECTORS) {
    withEnv(
      {
        COAI_DATA_DIR: vector.dataDir === '' ? undefined : ROOT,
        COAI_DATA_SIDE: vector.dataSide === '' ? undefined : vector.dataSide,
      },
      () => {
        const where = whereData(() => true);
        if (vector.refused) {
          assert.notEqual(where.refusal, '', vector.why);
          assert.equal(where.directory, '', `${vector.why}: a refused side has no directory to offer`);
          return;
        }
        assert.equal(where.refusal, '', vector.why);
        assert.equal(where.directory, expected(vector), vector.why);
      },
    );
  }
});
