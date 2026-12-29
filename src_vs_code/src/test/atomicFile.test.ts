import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { writeFileAtomically } from '../atomicFile';
import { ownedTemp } from './ownedTemp';

/**
 * The write that a crash cannot leave half of.
 *
 * <p>Extracted from `chatOrphans.ts`, where it was private, because the conversation store needs the
 * same bargain and copying it would be the second implementation the reuse rule forbids. It is
 * tested here rather than there because here is where it now lives.</p>
 *
 * <p><b>Two forms, and that is not an accident.</b> The orphan ledger writes SYNCHRONOUSLY on
 * purpose — a child must be written down before it can be orphaned, and a queued write is exactly
 * what a force-kill does not wait for (`chatOrphans.ts:42-47`). The store has no such constraint and
 * must not block the extension host on a disk. One rule, two shapes, which is why the name is shared
 * and the body is not.</p>
 */

function tempDir(): string {
  return ownedTemp('coai-atomic');
}

// ---------------------------------------------------------------------------------------------
// What the code round of story A1 found. Each of these is a test before it was a fix.
// ---------------------------------------------------------------------------------------------

test('two writes to one destination from ONE process do not share a temporary', async () => {
  // codex and gemini, independently: the beside-name carried the pid and nothing else, so two
  // overlapping saves of the same conversation in one window wrote and renamed the same temporary.
  // One call can truncate what the other is still writing, and the loser reports success over
  // content it did not write.
  const dir = tempDir();
  const file = path.join(dir, 'record.json');

  const first = writeFileAtomically(file, 'a'.repeat(120_000));
  const second = writeFileAtomically(file, 'b'.repeat(120_000));
  await Promise.all([first, second]);

  const landed = fs.readFileSync(file, 'utf8');
  assert.ok(
    landed === 'a'.repeat(120_000) || landed === 'b'.repeat(120_000),
    'the file is a mixture of two writes, which is the tear this module exists to prevent',
  );
  assert.deepEqual(fs.readdirSync(dir), ['record.json'], 'a temporary survived a concurrent write');
});

test('a write that fails leaves no temporary behind, and still says it failed', async () => {
  // Otherwise every failed save leaves a `.tmp` for the sweep to find, and a directory accumulates
  // one per disk error. The throw is what the store turns into a refusal, so it must survive.
  const dir = tempDir();
  const file = path.join(dir, 'sub', 'record.json');
  fs.mkdirSync(path.join(dir, 'sub'));
  fs.mkdirSync(file); // the destination is a directory: the rename cannot happen

  await assert.rejects(() => writeFileAtomically(file, 'x'));

  const left = fs.readdirSync(path.join(dir, 'sub')).filter((name) => name.endsWith('.tmp'));
  assert.deepEqual(left, [], `a failed write left ${left.join(', ')} behind`);
});
