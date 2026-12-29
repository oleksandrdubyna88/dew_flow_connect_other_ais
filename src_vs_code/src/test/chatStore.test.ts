import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  CONVERSATION_VERSION,
  ConversationRecord,
  ConversationSource,
  KEEP_FOR_MS,
  besideMeta,
  expired,
  metaOf,
  recordFrom,
  recordName,
  sourceOfSession,
} from '../chatStore';
import { ChatMessage } from '../chatPage';

/**
 * What a stored conversation IS, and every rule over one that needs no disk.
 *
 * <p>Pure, for the reason `chatTabs.ts` was pure before it: what is written, what a damaged record
 * does, what is pruned and when are DECISIONS, and a decision inside the host is a decision no test
 * can reach. The half that needs a directory is `chatStoreFile.ts`.</p>
 */

const AT = Date.UTC(2026, 8, 12, 12, 0, 0);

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

test('a record written before this plan reads as belonging to no tab, never to the wrong one', () => {
  // The legacy shape: everything `SavedTab` had, and none of the four fields this plan adds. It must
  // still READ — a person's transcripts are not thrown away by an upgrade — and it must never be
  // matched to a tab, because nothing in it says which tab it came from. Absent is not "this one".
  const legacy = {
    version: CONVERSATION_VERSION,
    rev: 1,
    id: 'old',
    title: 'README.md',
    passage: '',
    modelId: 'gemini-3',
    messages: [said('you', 'hello')],
    createdAt: AT,
    updatedAt: AT,
  };

  const read = recordFrom(legacy);

  assert.ok(read !== undefined, 'an older record was thrown away rather than read');
  assert.deepEqual(read!.source, { kind: 'none' }, 'a record with no source claimed one');
  assert.equal(read!.workspace, '', 'a record with no workspace claimed this one');
  assert.equal(read!.fromSession, false);
  assert.equal(read!.carryFrom, 0);
});

test('age is measured from the LAST update, so a conversation you came back to is not expired', () => {
  // A two-day-old conversation reopened today is a conversation in use. Measuring from `createdAt`
  // would delete exactly the ones this feature exists to bring back.
  const old = metaOf(record({ createdAt: AT - KEEP_FOR_MS * 2, updatedAt: AT }));

  assert.equal(expired(old, AT + 1_000), false);
});

test('the names a record lives under refuse an unsafe id rather than building a path', () => {
  // Belt and braces, deliberately: the validator above is the boundary, and these two are the last
  // place before a path is handed to the filesystem. A measure applied at one of its sites is the
  // defect this family keeps writing.
  assert.throws(() => recordName('../outside'), /id/u);
  assert.throws(() => besideMeta('../outside'), /id/u);
  assert.equal(recordName('a1'), 'a1.json');
});

// ---------------------------------------------------------------------------------------------
// The terminal source (E1.S2): a terminal is a conversation source, by its FULL name.
// ---------------------------------------------------------------------------------------------

const N = 'Creds: ai1-dev2 / small-tasks';

test('the store\u2019s version did not move', () => {
  assert.equal(
    CONVERSATION_VERSION,
    1,
    'moving the version hides EVERY conversation from 0.85.0 after a downgrade, not only the ones from a terminal',
  );
});

test('every kind of source the type names is read back', () => {
  // Typed by the kind: a fifth kind does not compile here until it has a sample.
  const SAMPLE: { readonly [K in ConversationSource['kind']]: Extract<ConversationSource, { kind: K }> } = {
    claude: { kind: 'claude', sessionId: '9f1c-uuid' },
    file: { kind: 'file', uri: 'file:///a/README.md' },
    terminal: { kind: 'terminal', name: N },
    none: { kind: 'none' },
  };

  for (const source of Object.values<ConversationSource>(SAMPLE)) {
    const read = recordFrom(JSON.parse(JSON.stringify(record({ source, fromSession: source.kind === 'claude' }))));

    assert.deepEqual(read?.source, source, `a source of kind ${source.kind} was not read back`);
  }
});
