import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { test, type TestContext } from 'node:test';

import type { ForeignReads } from '../foreignLedgers';
import { roundsLoader } from '../roundCountsRead';
import { ANSWER_JSON, MERGED_JSON } from './roundCountsFixtures';

type Spawned = { code: number; output: string };

// ---------------------------------------------------------------------------------------------------------------------
// E6.S2 — the other stores' ledger tails, read beside this side's (the loader).
// ---------------------------------------------------------------------------------------------------------------------

const NOW = Date.parse('2026-10-10T12:00:00Z');

/**
 * The part of the owned wrap (`scripts/owned.mjs`) this file uses. NOTE: the cast below remains on purpose — the wrap is an ES module with no declaration
 * file, read through `require` in a CommonJS-compiled test, so this interface names the one shape the file relies on instead of an `any`.
 */
interface OwnedWrap {
  ownedDir: (scope: TestContext, what: string) => string;
}

/** An owned folder of the wrap (E5: `ownedDir`, claimed first and removed with the test), never a raw temp folder. */
// eslint-disable-next-line @typescript-eslint/no-require-imports -- the wrap is an ES module; a static import cannot be compiled to CommonJS here
const { owned } = require('../../scripts/owned.mjs') as { owned: OwnedWrap };

function dirWithLedger(t: TestContext, lines: readonly object[] | undefined): string {
  const dir = owned.ownedDir(t, 'store');
  if (lines !== undefined) {
    fs.writeFileSync(path.join(dir, 'usage.jsonl'), lines.map((one) => `${JSON.stringify(one)}\n`).join(''));
  }

  return dir;
}

function launch(over: Record<string, unknown> = {}): object {
  return { utc: new Date(NOW - 3_600_000).toISOString(), provider: 'codex', model: 'gpt-6-luna', tokensIn: 1000, tokensOut: 10, costUsd: 1, outcome: 'ok', attempt: 'first', cli: 'codex', ...over };
}

/** The merged fixture with the WSL store's `paths[]` replaced by the given snapshot paths, as the mode would echo them. */
function mergedNaming(...paths: string[]): string {
  const answer = JSON.parse(MERGED_JSON) as { stores: { paths: string[] }[] };
  answer.stores[1]!.paths = paths;

  return JSON.stringify(answer);
}

const snapshotIn = (directory: string): string => path.join(directory, 'round-counts-snapshot.json');

/** A spawn that answers the merged mode with the given exit and the plain mode with the plain fixture. */
function answering(merged: Spawned): (args: readonly string[]) => Promise<Spawned> {
  return async (args) => (args[0] === '--round-counts-merged' ? merged : { code: 0, output: ANSWER_JSON });
}

test('AForeignTailThatNeverAnswers_DoesNotHoldThisSidesCounts — did not answer in time, and a second refresh starts no second read', async (t) => {
  const mine = dirWithLedger(t, [launch({ tokensIn: 1 })]);
  const dead = dirWithLedger(t, undefined);
  let reads = 0;
  const foreign: ForeignReads = { deadlineMs: 30, read: () => { reads += 1; return new Promise(() => undefined); } };
  const load = roundsLoader(() => 'coai-mcp', path.join(mine, 'usage.jsonl'), answering({ code: 0, output: mergedNaming(snapshotIn(dead)) }), [], [dead], foreign);

  const first = await load(NOW);
  const second = await load(NOW + 1_000);

  assert.equal(first.read.state, 'counted', 'this side\'s counts waited on the dead tail');
  assert.deepEqual(first.ledger.map((one) => one.tokensIn), [1]);
  assert.equal(first.ledgerFailure, '');
  assert.match(first.otherLedgers?.[0]?.failure ?? '', /did not answer in time/u);
  assert.match(second.otherLedgers?.[0]?.failure ?? '', /did not answer in time/u);
  assert.equal(reads, 1, 'a refresh while a read was pending started another one');
});
