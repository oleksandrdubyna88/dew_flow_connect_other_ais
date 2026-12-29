import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { ChatStoreFile, QUARANTINE_DIR, SaveOutcome } from '../chatStoreFile';
import { quarantinedAt } from '../chatStoreSweep';
import {
  CONVERSATION_VERSION,
  ConversationMeta,
  ConversationRecord,
  besideMeta,
  recordName,
  sourceOfSession,
} from '../chatStore';
import { ChatMessage } from '../chatPage';
import { ownedTemp } from './ownedTemp';

/**
 * The conversation store's file half, against a REAL temporary directory — never a mocked disk.
 *
 * <p>`chatStore.ts` decides what a record MEANS and is tested without a disk. This is the other half:
 * that the two files land in the order one commit needs, that a metadata file torn away from its
 * record is regenerated rather than believed — under the conversation's lock, against the disk as it
 * is then — that a second window holding a stale revision is refused instead of overwriting the first,
 * that a delete cannot race a save, that a read says WHICH of three reasons there is no record, and
 * that a store which cannot be READ is told apart from one that is simply empty — at every boundary.
 * None of that can be asserted against a fake filesystem, because the things it guards against — a
 * rename's order, a partial write, an `O_EXCL` race, a directory that is really a file — are the
 * filesystem's own behaviour. (The plan's test rule: "against a REAL temporary directory.")</p>
 *
 * <p>Every fixture goes through the store's own writer and reader, never a hand-typed JSON cast: a
 * record is {@link ChatStoreFile.save}d and {@link ChatStoreFile.read} back, so the real validator in
 * `chatStore.ts` runs on the way in and the way out. The exceptions are where a test SIMULATES a
 * crash or a rival — a hand-written stale metadata file, a metadata deleted from under a record, a
 * lock held by another window — which is exactly the disk state those leave and cannot be produced
 * through the happy path.</p>
 */

const AT = Date.UTC(2026, 8, 12, 12, 0, 0);

function home(): string {
  return ownedTemp('coai-chat-store');
}

const said = (role: 'you' | 'model', text: string): ChatMessage => ({ role, text });

function record(over: Partial<ConversationRecord> = {}): ConversationRecord {
  return {
    version: CONVERSATION_VERSION,
    rev: 1,
    id: 'a1',
    title: 'main',
    passage: 'the passage',
    modelId: 'gpt-5.4',
    messages: [said('you', 'why'), said('model', 'because')],
    fromSession: true,
    carryFrom: 0,
    source: sourceOfSession('9f1c-uuid'),
    workspace: 'D:\\rsd\\coai',
    createdAt: AT - 1_000,
    updatedAt: AT,
    ...over,
  };
}

/** The rev an `ok` or `partial` outcome committed, or `-1` — so a test reads it in one line. */
const revOf = (outcome: SaveOutcome): number => (outcome.kind === 'ok' || outcome.kind === 'partial' ? outcome.rev : -1);

/** The record a read came back with — and a named failure, not a cast, when it came back with anything else. */
async function readRecord(store: ChatStoreFile, id: string, now?: number): Promise<ConversationRecord> {
  const out = await store.read(id, now);
  if (out.kind !== 'record') {
    assert.fail(`expected a record at ${id}, the read said ${out.kind}`);
  }

  return out.record;
}

/** The rows a listing came back with — and a named failure when the store said it could not look. */
async function rows(store: ChatStoreFile): Promise<readonly ConversationMeta[]> {
  const out = await store.listMeta();
  if (out.kind !== 'listed') {
    assert.fail(`expected a listing, the store said ${out.kind}: ${out.reason}`);
  }

  return out.metas;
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

/** Every name in the directory that is a lock — a mutation must never leave one, whatever it came to. */
const locksIn = (dir: string): readonly string[] => readdirSync(dir).filter((name) => name.endsWith('.lock'));

// ---------------------------------------------------------------------------------------------
// The round trip, and the atomic write it rests on.
// ---------------------------------------------------------------------------------------------

test('a record saved comes back through read exactly as it went in, at its new rev', async () => {
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    const mine = record();

    const saved = await store.save(mine, 0);
    assert.equal(saved.kind, 'ok', 'a first save was not accepted');
    assert.equal(revOf(saved), 1, 'a first write, at baseline 0, must land at rev 1');

    assert.deepEqual(await readRecord(store, mine.id), { ...mine, rev: 1 }, 'the conversation did not round-trip');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a second writer holding a stale rev is REFUSED, and the first writer\u2019s transcript survives whole', async () => {
  // Two windows both reopened one conversation. The window that read rev 1 and did not notice the
  // other's rev-2 write must not silently replace it. It is refused, told the disk rev, and re-mints
  // elsewhere (story A3) — nothing is lost on either side.
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);

    const born = await store.save(record({ messages: [said('you', 'shared start')] }), 0);
    assert.equal(born.kind, 'ok'); // rev 1 — both windows have now read this

    const advanced = await store.save(record({ messages: [said('you', 'window A turn')] }), 1);
    assert.equal(advanced.kind, 'ok', 'the first window could not take its turn');

    const stale = await store.save(record({ messages: [said('you', 'window B turn')] }), 1);
    assert.equal(stale.kind, 'refused', 'a writer whose baseline is behind the disk was allowed to overwrite');
    assert.equal(stale.kind === 'refused' ? stale.diskRev : -1, 2, 'the refusal did not report the current disk rev');

    const survived = await readRecord(store, 'a1');
    assert.deepEqual(survived.messages, [said('you', 'window A turn')], 'a refused writer clobbered the transcript anyway');
    assert.equal(survived.rev, 2, 'the refused write advanced the rev it was not allowed to touch');
    assert.deepEqual(locksIn(dir), [], 'a refused save left a lock behind');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('forget takes the row away at once and SETS THE TRANSCRIPT ASIDE, so one keystroke cannot destroy it', async () => {
  // The operator's rule was archive, not destroy — and no confirmation dialog in the way of an
  // ordinary action. Those two are only compatible if the press is recoverable: the trash and its
  // keybinding are one keystroke in a list somebody is filtering, and what an unlink would take is
  // the only copy of their words. So the metadata goes (the row disappears, nothing lists it again)
  // and the transcript is RENAMED into the quarantine, where the sweep's own dated rule retires it at
  // the same ninety days as everything else.
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    await store.save(record(), 0);
    assert.equal(readdirSync(dir).length, 2, 'the setup did not write the pair');

    assert.deepEqual(await store.forget('a1', AT), { kind: 'ok' }, 'a completed forget did not report itself completed');

    assert.deepEqual(readdirSync(dir), [QUARANTINE_DIR], 'a forgotten conversation left a file — or its lock — in the store');
    assert.deepEqual(await store.read('a1'), { kind: 'absent' }, 'a forgotten conversation is still readable');
    assert.deepEqual([...(await rows(store))], [], 'a forgotten conversation still shows a row');
    // The words are still there, byte for byte, under a dated name the sweep can age.
    const set = readdirSync(join(dir, QUARANTINE_DIR));
    assert.equal(set.length, 1, `the transcript was not set aside: ${set.join(',')}`);
    // Named for the conversation, and DATED LAST so the sweep's own rule can age it — with a nonce
    // between the two, so that two archives can never agree on a name and the rename replace one.
    assert.match(set[0] ?? '', new RegExp(`^a1-forgotten-[0-9a-f]{8}-${AT}\\.json$`, 'u'), `the set-aside name is not the shape the sweep retires: ${set[0]}`);
    assert.notEqual(quarantinedAt(set[0] ?? ''), undefined, 'the sweep cannot read an instant off the name, so the archive is never retired');
    assert.equal(quarantinedAt(set[0] ?? ''), AT, 'the instant the sweep would age it by is not when it was forgotten');
    const kept = JSON.parse(readFileSync(join(dir, QUARANTINE_DIR, set[0]!), 'utf8')) as ConversationRecord;
    assert.equal(kept.passage, record().passage, 'the set-aside transcript is not the conversation that was forgotten');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

// ---------------------------------------------------------------------------------------------
// What the code rounds of story A2 found. Each of these is a test before it was a fix.
// ---------------------------------------------------------------------------------------------

test('two writers with ONE baseline racing for one id: exactly one lands, whole, and the other is refused', async () => {
  // codex, Blocking, round one: "read the rev, then rename" is not a compare-and-swap. Two windows that
  // both read 5 both see 5, both choose 6, both rename, and the second silently replaces the first.
  // The fix is an exclusive create of the conversation (`chatStoreLock.ts`); this is the race, run
  // for real. The loser either finds the lock held or, having waited it out, finds rev 1 on disk.
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    const mine = record({ messages: [said('you', 'window A')] });
    const theirs = record({ messages: [said('you', 'window B')] });

    const [a, b] = await Promise.all([store.save(mine, 0), store.save(theirs, 0)]);

    const kinds = [a.kind, b.kind].sort();
    assert.deepEqual(kinds, ['ok', 'refused'], `both racers were granted the same transition: ${kinds.join(', ')}`);
    const landed = await readRecord(store, 'a1');
    const winner = a.kind === 'ok' ? mine : theirs;
    assert.deepEqual(landed.messages, winner.messages, 'the transcript on disk is not the one whose save was reported ok');
    assert.equal(landed.rev, 1);
    assert.deepEqual(locksIn(dir), [], 'the race left a lock behind');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a file this build cannot read at an id is INCOMPATIBLE — refused untouched, never treated as absent', async () => {
  // All three vendors: the first draft read an unparseable record as rev 0 and let a save proceed
  // over it. That lets an older build replace a newer build's conversation after a downgrade, and a
  // conversation minted under a fresh id — saved with baseline 0 — meets whatever is at that id. So
  // it writes NOTHING; the file is quarantined until `forget` or the sweep clears it.
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    const torn = '{"version":1,"rev":';
    writeFileSync(join(dir, recordName('a1')), torn, 'utf8');

    const { value: outcome } = await capturing(() => store.save(record(), 0));

    assert.equal(outcome.kind, 'incompatible', 'a torn record was written over as if absent');
    assert.equal(readFileSync(join(dir, recordName('a1')), 'utf8'), torn, 'the quarantined file was changed');
    assert.equal(existsSync(join(dir, besideMeta('a1'))), false, 'metadata was written for a record that was refused');
    assert.deepEqual(locksIn(dir), [], 'an incompatible save left a lock behind');

    // A record of a version this build does not know is the same answer — the downgrade case.
    const newer = JSON.stringify({ ...record(), version: CONVERSATION_VERSION + 1 });
    writeFileSync(join(dir, recordName('a1')), newer, 'utf8');
    const { value: downgrade } = await capturing(() => store.save(record(), 0));
    assert.equal(downgrade.kind, 'incompatible', 'an older build replaced a newer build\u2019s conversation');
    assert.equal(readFileSync(join(dir, recordName('a1')), 'utf8'), newer);

    // And `forget` is the built-in way out.
    assert.deepEqual(await store.forget('a1'), { kind: 'ok' });
    assert.equal((await store.save(record(), 0)).kind, 'ok', 'the id could not be reused after the quarantined file was cleared');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});
