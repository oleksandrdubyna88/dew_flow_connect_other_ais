import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  destinationPlaceRefusal,
  destinationRefusal,
  mayDeleteTheOldCopy,
  sourceChangedSince,
  verificationFailure,
} from '../dataMove';

// ---------- the destination ----------

test('a destination holding a database is refused, and the sentence says why', () => {
  const refusal = destinationRefusal(['coai.db']);

  assert.match(refusal, /coai\.db/u);
  assert.match(refusal, /histor/u, 'the reason is a history, not a file');
});

// ---------- and WHERE it is, which is the one that would have eaten the copy ----------

/** The real containment rule, as `dataCommands.ts` supplies it: canonicalised, separator-aware. */
const within = (outer: string, inner: string): boolean =>
  inner === outer || inner.startsWith(outer.endsWith('\\') ? outer : `${outer}\\`);

test('a destination inside the source is refused before anything is copied', () => {
  // codex, Blocking. C:\coai -> C:\coai\new passes every other check: empty, quiet, copies, verifies
  // — and then deleting the source takes the copy inside it, leaving the configuration pointing at a
  // directory that no longer exists.
  const refusal = destinationPlaceRefusal('C:\\coai', 'C:\\coai\\new', within);

  assert.match(refusal, /inside/u);
  assert.match(refusal, /delet/iu, 'and says what would have happened');
});

const BEFORE = { rounds: 1284, sessions: 96, usageLines: 5120, read: true };

// ---------- what a partitioned move leaves behind, said out loud ----------

test('a destination that reads back fewer sessions fails even though the database matched', () => {
  // The database is one file and the sessions are ninety-six, so a partial copy is far likelier to
  // lose the second. A verification that only counted rounds would call that move a success.
  assert.notEqual(verificationFailure(BEFORE, { ...BEFORE, sessions: 90 }), '');
});

// ---------- and only then the delete ----------

test('nothing may be deleted before a move has been verified', () => {
  assert.equal(mayDeleteTheOldCopy(undefined), false, 'no move has happened in this installation');
  assert.equal(
    mayDeleteTheOldCopy({ from: 'C:\\old', to: 'Z:\\coai', verified: false }),
    false,
    'a copy that did not verify is a copy that may have lost something');
});

// ---------- and the source must not have moved on since ----------

test('a source that has been written to since the move is not deleted', () => {
  // codex and gemini, independently: the extension cannot stop the MCP client's server, so a
  // quiescent-looking directory can still have one attached — the server opens the database per
  // write and closes it, so the absence of a sidecar proves nothing. What IS available is to read
  // the source again immediately before deleting it, and refuse when it has grown since the copy.
  const changed = sourceChangedSince(
    { from: 'C:\\old', to: 'Z:\\coai', verified: true, held: BEFORE },
    { ...BEFORE, rounds: BEFORE.rounds + 1 });

  assert.match(changed, /1284/u);
  assert.match(changed, /1285/u);
  assert.match(changed, /not been deleted|nothing has been deleted/iu);
});

test('a prompt added since the copy is seen, because every moved directory is counted', () => {
  // codex, code round: three counts covered the database, the sessions and the ledger, and the
  // inventory moves sixteen things — an edited prompt, a new picture or an audit record passed
  // straight through a verification that called the move safe.
  const held = { ...BEFORE, entries: { 'prompts/': 3, 'chat-conversations/': 12 } };
  const now = { ...BEFORE, entries: { 'prompts/': 4, 'chat-conversations/': 12 } };

  assert.match(
    sourceChangedSince({ from: 'C:\\old', to: 'Z:\\coai', verified: true, held }, now),
    /prompts\/: 3 before, 4 after/u);
});

test('a record from a build that kept no fingerprint refuses rather than guessing', () => {
  // An older record has no `held`. Treating "I cannot compare" as "nothing changed" is the one
  // reading that deletes a directory nobody checked.
  assert.notEqual(
    sourceChangedSince({ from: 'C:\\old', to: 'Z:\\coai', verified: true }, { ...BEFORE }),
    '');
});

// ---------- and a count nobody could read is not a count ----------

test('two unreadable directories do not verify each other', () => {
  // CodeRabbit, Major, and it is the one way this could call a move verified with nothing verified:
  // `readLog` turns an unreadable database into an empty log and the filesystem helpers turn every
  // error into a zero, so a source and a destination that both failed produce identical all-zero
  // fingerprints — no difference, move verified, delete offered.
  const nothing = { rounds: 0, sessions: 0, usageLines: 0, read: false };

  assert.notEqual(verificationFailure(nothing, { ...nothing }), '');
});
