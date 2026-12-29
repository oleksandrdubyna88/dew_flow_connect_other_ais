import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { ChatStoreFile, RetireOutcome } from '../chatStoreFile';
import {
  CONVERSATION_VERSION,
  ConversationRecord,
  KEEP_FOR_MS,
  besideMeta,
  recordName,
  sourceOfSession,
} from '../chatStore';
import { ChatMessage } from '../chatPage';
import { ownedTemp } from './ownedTemp';

/**
 * The ONE way the sweep deletes a conversation: `retireIfExpired`, against a real directory.
 *
 * <p>The rule all three vendors insisted on in B1's gate round. The sweep's listing says a record is
 * expired; that is a fact about a moment that has passed, and deleting on it is a check-then-act — a
 * save can land in between and would be destroyed. So the store takes the conversation's lock, reads
 * the record again, and deletes only if it is still at the revision the listing showed and still past
 * the window. Every other answer is `kept`, named, and deletes nothing.</p>
 */

const AT = Date.UTC(2026, 8, 13, 12, 0, 0);
const LONG_AGO = AT - KEEP_FOR_MS - 60_000;

function home(): string {
  return ownedTemp('coai-chat-retire');
}

const said = (role: 'you' | 'model', text: string): ChatMessage => ({ role, text });

/** A conversation last written well past the window, unless the test says otherwise. */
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
    createdAt: LONG_AGO - 1_000,
    updatedAt: LONG_AGO,
    ...over,
  };
}

const why = (out: RetireOutcome): string => (out.kind === 'kept' ? out.why : out.kind);

const locksIn = (dir: string): readonly string[] => readdirSync(dir).filter((name) => name.endsWith('.lock'));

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

test('a save that landed between the listing and the delete is NOT destroyed — the record changed under the lock and is kept', async () => {
  // THE check-then-act. The sweep listed rev 1 as expired; a person spoke in that conversation before
  // the sweep reached it; the delete must see rev 2 and stop.
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    await store.save(record(), 0);
    assert.equal((await store.save(record({ updatedAt: AT - 1_000 }), 1)).kind, 'ok', 'the turn that landed was not saved');
    // And its index entry is torn away, as a crash between the two renames would leave it. The retire
    // does NOT put it back — it writes nothing on a `kept` path; the sweep's read does, under its own
    // lock (`chatStoreKeeper.test.ts`).
    rmSync(join(dir, besideMeta('a1')));

    const out = await store.retireIfExpired('a1', 1, AT);

    assert.equal(why(out), 'changed', `a conversation written since the listing was ${out.kind}`);
    assert.equal(existsSync(join(dir, recordName('a1'))), true, 'the turn that landed was deleted');
    assert.equal(existsSync(join(dir, besideMeta('a1'))), false, 'the retire wrote an index entry as a side effect of keeping the record');
    assert.deepEqual(locksIn(dir), []);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a record this build cannot read is kept, untouched — age never deletes what cannot be read', async () => {
  // A newer build's record after a downgrade looks exactly like this. Deleting it by its neighbour's
  // timestamp would destroy a conversation the next upgrade could read.
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    await store.save(record(), 0);
    writeFileSync(join(dir, recordName('a1')), '{"version": 99, "rev": 1, "id": "a1"}', 'utf8');

    const { value: out } = await capturing(() => store.retireIfExpired('a1', 1, AT));

    assert.equal(why(out), 'incompatible', `an unreadable record was ${out.kind}`);
    assert.equal(readFileSync(join(dir, recordName('a1')), 'utf8'), '{"version": 99, "rev": 1, "id": "a1"}', 'the unreadable record was changed or removed');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});
