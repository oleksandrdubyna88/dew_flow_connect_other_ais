import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { nextAfterSave } from '../chatStoreWrite';

// ---------------------------------------------------------------------------------------------
// What A3's plan round found. Adoption cannot be decided by a number alone.
// ---------------------------------------------------------------------------------------------

test('a window adopts only a record its own transcript CONTAINS — never one that has moved on', () => {
  // gemini and local, independently, and it is the hole that would have defeated the whole swap.
  // TWO windows can both be at baseline 0 for one conversation: both restored it, neither has
  // written. A saves and the disk goes to revision 1; B, still at 0, is refused — and adoption by
  // number alone would have B take revision 1 and write over A's turns, which is exactly what the
  // revision exists to prevent.
  //
  // What tells the innocent case from that one is not the number, it is the WORDS: our own previous
  // session is a prefix of what we hold, because we restored it and added to it. A disk that has
  // turns we have never seen is somebody else, whatever its revision says.
  const ours = ['why', 'because', 'and'];

  assert.deepEqual(
    nextAfterSave({ kind: 'refused', diskRev: 5, said: ['why', 'because'] }, 0, () => ours),
    { kind: 'adopt', rev: 5 },
    'a window would not reclaim the record it restored from, and forks on every reopen',
  );
  assert.equal(
    nextAfterSave({ kind: 'refused', diskRev: 5, said: ['why', 'a different answer'] }, 0, () => ours).kind,
    'fork',
    'a window overwrote turns it had never seen, which is the lost update the swap exists to stop',
  );
  assert.equal(
    nextAfterSave({ kind: 'refused', diskRev: 5, said: ['why', 'because', 'and', 'more'] }, 0, () => ours).kind,
    'fork',
    'a disk AHEAD of this window was adopted, so the turns it holds beyond ours would be replaced',
  );
});

test('a conflict the store COULD not read is a fork, not a wait — the wedge that shortcut caused', () => {
  // The case that separates the two names. A record deleted under this window, met at a baseline
  // above 0, is a real conflict reported without a transcript; treating absence of words as "the
  // store is busy" left it waiting for ever, never advancing and never forking, with every later
  // write of that conversation queued behind it.
  assert.equal(nextAfterSave({ kind: 'refused', diskRev: 0 }, 3, () => ['why']).kind, 'fork');
});

test('a refusal that reports NOTHING about the disk is never adopted, even at baseline 0', () => {
  // The discriminating case, and the one the tests above never reached: every fork they assert is
  // forced by a baseline above 0, so nothing here would have gone red had adoption crept back in for
  // a refusal with no transcript. This window has never saved, was refused, and was handed no words —
  // the record under the claim could not be read, so nothing is known about whose it is. The header
  // says such a refusal is never adopted; adopting it would take another window's revision on faith
  // and overwrite that window's turns on the next save. (CodeRabbit, PR #223, on the gap.)
  assert.equal(nextAfterSave({ kind: 'refused', diskRev: 5 }, 0, () => ['why']).kind, 'fork',
    'a record nobody could read was adopted at baseline 0 — its revision taken on faith');
});
