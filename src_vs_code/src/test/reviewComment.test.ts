import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';

import { decisionsFor, settled, unwritten } from '../reviewComment';
import { ReviewPair } from '../reviewPair';

/**
 * What the panel holds and writes for a person's words, and the one number the page shares with the
 * server (story 4.2 of `PLAN_a_comment_crosses_the_machine_boundary.md`).
 *
 * <p>These are the PURE halves; the page's behaviour — typing, pausing, leaving, a read-only box —
 * is proven by running the page in `bugzReviewPage.test.ts`.</p>
 */

const pair = (findingId: number, keep: number, comment: string): ReviewPair => ({
  findingId, symbolName: `method_${findingId}`, language: 'CSharp',
  skeletonBefore: 'method_1() { }', skeletonAfter: 'method_1() { lock { } }', keep,
  severity: 'Major', category: 'Reliability', title: 'a race', repoPath: 'D:/repo',
  headSha: 'aaaa111', fixSha: 'bbbb222', file: 'src/Totals.cs', line: 5, why: '', fix: '',
  comment, sentUtc: '', commentLost: '',
});

test('a decision press writes each pair\'s draft when there is one, and its stored words when not', () => {
  const pairs = [pair(1, -1, 'stored one'), pair(2, -1, 'stored two')];

  assert.deepEqual(decisionsFor([1, 2], 1, pairs, new Map([[2, 'typed two']])), [
    { findingId: 1, keep: 1, comment: 'stored one' },
    { findingId: 2, keep: 1, comment: 'typed two' },
  ], 'a keep press must never write an empty comment over a stored one');
});

test('closing the panel writes every draft the store does not have yet, in ONE write', () => {
  const pairs = [pair(1, 1, 'stored'), pair(2, 0, ''), pair(3, -1, 'same')];
  const drafts = new Map([[1, 'typed since'], [2, 'new words'], [3, 'same'], [99, 'about nobody']]);

  assert.deepEqual(unwritten(drafts, pairs), [
    { findingId: 1, keep: 1, comment: 'typed since' },
    { findingId: 2, keep: 0, comment: 'new words' },
  ], 'a draft equal to what is stored is already saved, and one for a pair nobody holds has no keep to carry');
});

test('a draft is let go only when exactly its words landed', () => {
  const drafts = new Map([[1, 'what was written'], [2, 'typed on since'], [3, 'not in this write']]);

  const left = settled(drafts, [
    { findingId: 1, keep: 1, comment: 'what was written' },
    { findingId: 2, keep: 1, comment: 'what was in the air' },
  ]);

  assert.deepEqual([...left], [[2, 'typed on since'], [3, 'not in this write']],
    'newer words typed during the write are still unsaved, and still the person\'s');
});
