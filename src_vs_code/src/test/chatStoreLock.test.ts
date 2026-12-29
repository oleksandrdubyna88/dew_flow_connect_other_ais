import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { Claim, LOCK_STALE_MS, claimConversation, lockName } from '../chatStoreLock';
import { ownedTemp } from './ownedTemp';

/**
 * The claim that makes the store's compare-and-swap an actual swap, against a real directory.
 *
 * <p>The blocking finding of story A2's first code round: "read the rev, then rename" is not a
 * compare-and-swap, because a rename does not condition itself on what was read. What does is an
 * exclusive create, and that is the one operation this module rests on — so what is tested here is the
 * behaviour of a REAL `O_EXCL` create on this machine, never a fake of it. Eight racers, one lock; a
 * fresh lock refused; a stale one broken; a release that will not delete anything it cannot positively
 * read as its own; and the brief wait that keeps a millisecond-long reconciliation from being mistaken
 * for a rival window.</p>
 */

const NOW = Date.UTC(2026, 8, 12, 12, 0, 0);

function home(): string {
  return ownedTemp('coai-chat-lock');
}

/** Run something with `console.error` captured, and hand back both what it returned and what it said. */
async function capturing<T>(run: () => Promise<T>): Promise<{ readonly value: T; readonly lines: readonly string[] }> {
  const lines: string[] = [];
  const before = console.error;
  console.error = (...parts: unknown[]) => { lines.push(parts.map(String).join(' ')); };
  try {
    return { value: await run(), lines };
  } finally {
    console.error = before;
  }
}

/** Let a claim go when it was granted; a test that holds one must not leak it into the next. */
async function letGo(claim: Claim): Promise<void> {
  if (claim.kind === 'claimed') {
    await claim.release();
  }
}

const note = (path: string): { pid: number; at: string; token: string; doing: string } =>
  JSON.parse(readFileSync(path, 'utf8')) as { pid: number; at: string; token: string; doing: string };

test('a lock older than the window is broken and the claim granted — a killed writer cannot wedge a conversation', async () => {
  const dir = home();
  try {
    const path = join(dir, lockName('a1'));
    const abandoned = { pid: 1, at: new Date(NOW - LOCK_STALE_MS - 1_000).toISOString(), token: 'dead:1', doing: 'save 9' };
    writeFileSync(path, JSON.stringify(abandoned), 'utf8');

    const { value: claim, lines } = await capturing(() => claimConversation(dir, 'a1', 'save 9', NOW));

    assert.equal(claim.kind, 'claimed', 'a lock left by a dead writer held the conversation for ever');
    assert.ok(lines.some((line) => line.includes('broken') && line.includes(path)), 'breaking a lock was not said, with its path');
    assert.notEqual(note(path).token, 'dead:1', 'the stale lock was not replaced by the new claim');
    await letGo(claim);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a release does NOT remove a lock somebody else has since taken — the token fence', async () => {
  // The residual the header names: a writer that stalled past the window had its lock broken and
  // re-taken. Its `finally` must not then delete the NEW holder's lock, or a third writer walks in.
  const dir = home();
  try {
    const stalled = await claimConversation(dir, 'a1', 'save 6', NOW);
    assert.equal(stalled.kind, 'claimed');
    const path = join(dir, lockName('a1'));
    writeFileSync(path, JSON.stringify({ pid: 2, at: new Date(NOW).toISOString(), token: 'breaker:1', doing: 'save 6' }), 'utf8');

    const { lines } = await capturing(() => letGo(stalled));

    assert.equal(existsSync(path), true, 'a stalled writer deleted the lock of the writer that replaced it');
    assert.equal(note(path).token, 'breaker:1');
    assert.ok(lines.some((line) => line.includes('taken over') && line.includes(path)), 'a save that outlived its lock was not said, with the path');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});
