import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { LOCK_STALE_AFTER_MS, lockIsStale } from '../settingsLock';

test('a lock older than any write could take belonged to a window that died', () => {
  assert.equal(lockIsStale(1_000, 1_000 + LOCK_STALE_AFTER_MS + 1), true);
});
