import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { promises as fsp } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { healthPaths, readSide } from '../consultantHealthRead';
import { applyHealthPlan, healthKey, isEmpty, planHealthMoves } from '../consultantHealthMove';
import { ownedTemp } from './ownedTemp';

/**
 * D14 of todo/PLAN_cons_asks_several_consultants.md: the server files a caller's first consultant's health under `<kind>` and each
 * further one's under `also-<kind>-<name>` (D13). The write that changes the FIRST consultant moves the files with it, so the page
 * never shows one consultant's check under another's name. The plan and the move are held DORMANT-SAFE: on a server older than
 * E1.S5 there are no `also-*` files, a missing file is passed over, and the plan then only deletes or renames nothing.
 */

test('the key of the first consultant is the caller kind, of a further one also-<kind>-<name>, with the name made safe for a file', () => {
  assert.equal(healthKey('claude', 0, 'codex-2'), 'claude');
  assert.equal(healthKey('claude', 1, 'agy-2'), 'also-claude-agy-2');
  assert.equal(healthKey('claude', 2, 'a/b:c'), 'also-claude-a_b_c');
  // The server's vectors (ConsultHealthKeysTests.AFurtherKeysNameIsSpelledWithTheWindowsSetOnEveryOs): the same spelling on both halves.
  assert.equal(healthKey('claude', 1, 'row:1|x'), 'also-claude-row_1_x');
  assert.equal(healthKey('claude', 1, 'q?*<>"\\'), 'also-claude-q______');
  assert.equal(healthKey('claude', 1, 'tab\there'), 'also-claude-tab_here');
  assert.equal(healthKey('claude', 1, 'plain-5.6'), 'also-claude-plain-5.6');
});

test('nothing moves when the list does not change, or a further consultant is added or removed beside the first', () => {
  assert.equal(isEmpty(planHealthMoves('claude', ['a', 'b'], ['a', 'b'])), true);
  assert.equal(isEmpty(planHealthMoves('claude', ['a'], ['a', 'b'])), true, 'an added consultant has no files yet');
  assert.deepEqual(planHealthMoves('claude', ['a', 'b', 'c'], ['a', 'c']), { deletes: ['also-claude-b'], moves: [] },
    'a removed further consultant loses its files; the one after it keeps its own key, which is its name');
});

test('removing the first deletes its files and moves the next one into the caller\'s own key', () => {
  assert.deepEqual(planHealthMoves('claude', ['a', 'b', 'c'], ['b', 'c']), { deletes: ['claude'], moves: [{ from: 'also-claude-b', to: 'claude' }] });
});

test('promoting a further consultant swaps the two keys, the demoted first moving out before the promoted one moves in', () => {
  const plan = planHealthMoves('claude', ['a', 'b', 'c'], ['c', 'a', 'b']);

  assert.deepEqual(plan.deletes, []);
  assert.deepEqual(plan.moves, [{ from: 'claude', to: 'also-claude-a' }, { from: 'also-claude-c', to: 'claude' }]);
});

test('names are compared without case, as the server compares them', () => {
  assert.equal(isEmpty(planHealthMoves('claude', ['A', 'b'], ['a', 'B'])), true);
});

const FILES = ['answer', 'failure', 'check'] as const;

/** A data folder with one consultant's three health files written under a key, each saying whose they are. */
async function written(dir: string, key: string, owner: string): Promise<void> {
  const health = join(dir, 'consultations', 'health');
  await fsp.mkdir(health, { recursive: true });
  for (const kind of FILES) {
    await fsp.writeFile(join(health, `${key}.${kind}.json`), JSON.stringify({ owner }), 'utf8');
  }
}

async function ownerIn(dir: string, key: string, kind: (typeof FILES)[number]): Promise<string | undefined> {
  try {
    return (JSON.parse(await fsp.readFile(join(dir, 'consultations', 'health', `${key}.${kind}.json`), 'utf8')) as { owner: string }).owner;
  } catch {
    return undefined;
  }
}

test('removing the first on disk: the second consultant\'s files are now the caller\'s, the removed one\'s are gone, and no file is left under the old key', async () => {
  const dir = ownedTemp('coai-health-move');
  await written(dir, 'claude', 'first');
  await written(dir, 'also-claude-second', 'second');

  const problems = await applyHealthPlan(dir, planHealthMoves('claude', ['first', 'second'], ['second']));

  assert.deepEqual(problems, []);
  for (const kind of FILES) {
    // Would see 'first' if the move did nothing (the old first's answer still under the caller), undefined if the files were deleted instead.
    assert.equal(await ownerIn(dir, 'claude', kind), 'second', `${kind}: the caller's own file is the second consultant's`);
    assert.equal(await ownerIn(dir, 'also-claude-second', kind), undefined, `${kind}: the file is moved, not copied`);
  }
});

test('the extension\'s own reader finds the second consultant\'s check where it reads the caller\'s, after the move', async () => {
  const dir = ownedTemp('coai-health-move-read');
  const health = join(dir, 'consultations', 'health');
  await fsp.mkdir(health, { recursive: true });
  const check = (state: string): string => JSON.stringify({ callerKind: 'claude', state, startedUtc: '2026-10-03T10:00:00Z', heartbeatUtc: '2026-10-03T10:00:30Z', finishedUtc: '2026-10-03T10:01:00Z', heartbeatStaleAfterSeconds: 60 });
  await fsp.writeFile(healthPaths(dir).check('claude'), check('failed'), 'utf8');
  await fsp.writeFile(healthPaths(dir).check('also-claude-second'), check('answered'), 'utf8');
  const ports = { read: async (path: string) => {
    try {
      return { kind: 'bytes' as const, bytes: new Uint8Array(await fsp.readFile(path)) };
    } catch {
      return { kind: 'absent' as const };
    }
  } };

  const before = await readSide(dir, ['claude'], ports);
  await applyHealthPlan(dir, planHealthMoves('claude', ['first', 'second'], ['second']));
  const after = await readSide(dir, ['claude'], ports);

  const stateOf = (side: typeof before): string | undefined => {
    const one = side?.checks['claude'];

    return one?.kind === 'found' ? one.value.state : undefined;
  };
  assert.equal(stateOf(before), 'failed', 'before: the caller\'s check is the first consultant\'s');
  // Would still read 'failed' if the files did not move: the page would show the removed first's failure under the second's name.
  assert.equal(stateOf(after), 'answered', 'after: it is the second consultant\'s');
});

test('on a server with no further consultant files the plan changes nothing and reports nothing — a missing file is not an error', async () => {
  const dir = ownedTemp('coai-health-move-none');
  await written(dir, 'claude', 'first');

  const problems = await applyHealthPlan(dir, planHealthMoves('claude', ['first', 'second'], ['second']));

  assert.deepEqual(problems, []);
  assert.equal(await ownerIn(dir, 'claude', 'answer'), undefined, 'the removed first\'s files are deleted even when nobody replaces them');
});

test('a file that cannot be moved is said, and the rest of the plan still runs', async () => {
  const dir = ownedTemp('coai-health-move-stuck');
  await written(dir, 'also-claude-b', 'b');
  await written(dir, 'also-claude-c', 'c');
  const health = join(dir, 'consultations', 'health');
  // A directory where the target FILE belongs makes the rename of that one file fail, and nothing else.
  await fsp.rm(join(health, 'claude.answer.json'), { force: true });
  await fsp.mkdir(join(health, 'claude.answer.json', 'in'), { recursive: true });

  const problems = await applyHealthPlan(dir, planHealthMoves('claude', ['a', 'b', 'c'], ['b', 'c']));

  assert.ok(problems.length > 0, 'the stuck file is said');
  assert.equal(await ownerIn(dir, 'claude', 'check'), 'b', 'the other files of the move still went');
});
