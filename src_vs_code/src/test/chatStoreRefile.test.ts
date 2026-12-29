import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readdirSync, rmSync } from 'node:fs';
import { test } from 'node:test';
import { ChatStoreFile } from '../chatStoreFile';
import {
  CONVERSATION_VERSION,
  ConversationRecord,
  sourceOfFile,
  sourceOfSession,
} from '../chatStore';
import { ownedTemp } from './ownedTemp';

/**
 * Following a moved file, against a REAL temporary directory.
 *
 * <p>The operation exists because three reviewers refused the first design, which read the record and
 * then saved it and treated a refusal as "somebody else did it". That is the check-then-act this
 * store has been corrected for twice, and a refusal is not evidence that anybody wrote YOUR change:
 * the other window may have been writing a turn and may never learn about the rename at all. So the
 * read and the write happen inside one claim and there is no retry to get wrong.</p>
 */

const AT = Date.UTC(2026, 8, 13, 12, 0, 0);
const WAS = 'file:///D:/rsd/one/main.ts';

function home(): string {
  return ownedTemp('coai-chat-refile');
}

function record(over: Partial<ConversationRecord> = {}): ConversationRecord {
  return {
    version: CONVERSATION_VERSION,
    rev: 1,
    id: 'a1',
    title: 'Why the lock is fenced',
    passage: 'the passage',
    modelId: 'gpt-5.4',
    messages: [{ role: 'you', text: 'why' }, { role: 'model', text: 'because' }],
    fromSession: false,
    carryFrom: 0,
    source: sourceOfFile(WAS),
    workspace: 'D:\\rsd\\one',
    createdAt: AT - 10_000,
    updatedAt: AT - 1_000,
    ...over,
  };
}

test('the store refuses to WRITE a record it could not read back', () => {
  // The sharpest defect this story could have shipped. A record states its origin twice —
  // `fromSession` and `source` — and `agreeOnOrigin` rejects a pair that disagrees ON READ. So a
  // record saved with a contradictory pair saves happily and is then unopenable for ever: `read`
  // answers `incompatible`, the picker refuses it, and the sweep will not even age it, because what
  // cannot be read cannot be dated. A test fixture of mine produced exactly that pair by accident,
  // which is how it was found. The guard is on the WRITE now, so no path can leave one on disk.
  // (Three vendors, the code round; it was also my own open question.)
  return (async () => {
    const dir = home();
    try {
      const store = new ChatStoreFile(dir);
      const quiet = console.error;
      console.error = () => undefined;
      let out;
      try {
        out = await store.save(record({ source: sourceOfSession('9f1c'), fromSession: false }), 0);
      } finally {
        console.error = quiet;
      }

      assert.equal(out.kind, 'failed', 'a conversation that cannot be read back was written to disk');
      assert.match(out.kind === 'failed' ? out.reason : '', /read back/u, 'the refusal does not say why');
      assert.deepEqual(readdirSync(dir), [], 'a refused write left a file behind');

      // And the honest pair goes in without complaint, so the guard is not simply refusing everything.
      assert.equal((await store.save(record({ source: sourceOfSession('9f1c'), fromSession: true }), 0)).kind, 'ok');
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
  })();
});

// ---------------------------------------------------------------------------------------------
// A terminal conversation on the real store (E1.S2).
// ---------------------------------------------------------------------------------------------
