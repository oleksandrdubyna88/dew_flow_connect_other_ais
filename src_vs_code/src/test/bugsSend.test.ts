import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { mayStart } from '../bugsSend';
import { EMPTY_CORPUS, type BugCorpus } from '../roundsDb';

/**
 * What a send is allowed to be, before anything is spawned and after it comes back.
 *
 * <p>Every one of these is a plan-round finding. The three the reviewers converged on — no durable
 * in-flight state, no preflight before the credential moves, and an outcome matrix missing the exits
 * that are about THIS EXTENSION rather than about the pairs — are the first three groups below.</p>
 */

const corpus = (over: Partial<BugCorpus> = {}): BugCorpus => ({
  ...EMPTY_CORPUS,
  funnel: { ...EMPTY_CORPUS.funnel, collected: 4 },
  // What a send would OFFER, which is not what has been kept: after a successful send the kept
  // count is unchanged and this is zero, which is the whole of what seven findings were about.
  sendable: 4,
  read: true,
  ...over,
});

/** THE ONE THE PREFLIGHT EXISTS FOR: the address is judged before the credential moves. */
test('an address a key must not cross is refused before anything is spawned', () => {
  const refusal = mayStart({ server: 'http://collector.example', key: 'k', corpus: corpus() });

  assert.equal(refusal?.kind, 'unsafe-server');
  assert.match(refusal?.why ?? '', /clear text|will not be sent/u);
});
