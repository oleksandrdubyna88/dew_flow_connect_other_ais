import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { RETRY_AFTER_MS, mayAsk } from '../claudeCli';

// ---------------------------------------------------------------------------------------------
// When a probe may be started again (round 2, gemini Architecture)

test('a probe that FAILED can be tried again, once the backoff has passed', () => {
  const now = Date.parse('2026-09-16T10:00:00.000Z');

  // The defect: the trigger recorded which executable it had asked for and never cleared it, so a
  // probe that timed out, was abandoned, or met a spent allowance locked the panel into the
  // unasked state for the rest of the session — a person had to repoint the CLI and back to retry.
  assert.equal(mayAsk('claude', 'claude', now, now), false, 'it failed a moment ago');
  assert.equal(mayAsk('claude', 'claude', now, 0), false, 'nothing failed, so nothing is retried');
  assert.equal(mayAsk('claude', 'claude', now, now - RETRY_AFTER_MS), true,
    'the backoff passed and it may be asked again');
});
