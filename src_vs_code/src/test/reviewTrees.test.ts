import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import {
  ListedTree, RemovalAnswer, RemovalRead, TreesRead,
} from '../reviewTree';
import { removeTree } from '../reviewTreeRead';
import { Choice, manageReviewTrees, TreesDeps } from '../reviewTreesCommand';

/**
 * Story 3.2b's decisions, as values: what the readers believe, what a person is told, and what the
 * picker does with each answer.
 *
 * <p>The flow takes its world as a parameter, so every path through it — including the two that must
 * never remove anything — runs here without an editor, a server or a repository.</p>
 */

const TREE: ListedTree = {
  name: 'coai-review-0badc0de-aaaa111bbbb2',
  repository: 'D:/repo/.git',
  repoPath: 'D:/repo',
  sha: 'aaaa111bbbb2222cccc3333dddd4444eeee5555f',
  path: 'C:/trees/coai-review-0badc0de-aaaa111bbbb2',
  created: '2026-09-21T10:00:00Z',
  state: 'ready',
};

const printing = (out: unknown, code = 0) => async (args: readonly string[]) => {
  asked.push([...args]);

  return { code, output: typeof out === 'string' ? out : JSON.stringify(out) };
};

let asked: string[][] = [];

test('--with-ignored is sent only when it is asked for', async () => {
  asked = [];
  await removeTree('coai-mcp', TREE.name, false, printing({ name: TREE.name, reason: 'removed' }));
  assert.deepEqual(asked[0], ['--tree-remove', '--tree', TREE.name]);

  asked = [];
  await removeTree('coai-mcp', TREE.name, true, printing({ name: TREE.name, reason: 'removed' }));
  assert.deepEqual(asked[0], ['--tree-remove', '--tree', TREE.name, '--with-ignored']);
});

// --------------------------------------------------------------------------------------------
// What a person is told.
// --------------------------------------------------------------------------------------------

const answer = (over: Partial<RemovalAnswer> = {}): RemovalAnswer =>
  ({ name: TREE.name, reason: 'removed', inTheWay: [], ignored: 0, ignoredSample: [], ...over });

// --------------------------------------------------------------------------------------------
// The flow — including the two paths that must never remove anything.
// --------------------------------------------------------------------------------------------

interface Watched {
  readonly deps: TreesDeps;
  readonly removed: { name: string; withIgnored: boolean }[];
  readonly opened: string[];
  readonly said: string[];
  readonly titles: string[];
}

const watching = (
  list: TreesRead,
  answers: readonly RemovalRead[],
  picks: readonly (string | undefined)[],
): Watched => {
  const removed: { name: string; withIgnored: boolean }[] = [];
  const opened: string[] = [];
  const said: string[] = [];
  const titles: string[] = [];
  let pick = 0;
  let removal = 0;

  return {
    removed, opened, said, titles,
    deps: {
      list: async () => list,
      remove: async (name, withIgnored) => {
        removed.push({ name, withIgnored });

        return answers[removal++] ?? { ok: false, tooOld: false, why: 'no answer was prepared' };
      },
      open: async (path) => { opened.push(path); },
      pick: async (choices: readonly Choice[], title: string) => {
        titles.push(title);
        const wanted = picks[pick++];

        return wanted === undefined ? undefined : choices.find((one) => one.id === wanted);
      },
      say: (one) => said.push(one),
    },
  };
};

const listed = (trees: readonly ListedTree[], reason = ''): TreesRead =>
  ({ ok: true, answer: { root: 'C:/trees', trees, reason } });

test('ignored files are asked about once, and KEEPING them removes nothing', async () => {
  const w = watching(
    listed([TREE]),
    [{ ok: true, answer: answer({ reason: 'has_ignored', ignored: 2, ignoredSample: ['.env'] }) }],
    [TREE.name, 'remove', 'no']);

  await manageReviewTrees(w.deps);

  assert.deepEqual(w.removed, [{ name: TREE.name, withIgnored: false }],
    'saying no must not send the removal anyway');
  assert.match(w.titles.join(' '), /2 ignored files/u, 'the question says how many, not merely "are you sure"');
});
