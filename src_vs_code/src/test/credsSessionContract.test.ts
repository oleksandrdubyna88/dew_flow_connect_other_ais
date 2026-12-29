import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  CREDS_SESSION_SINCE, readOpenAnswer, sessionArgs, UPDATE_CREDS_SENTENCE,
  uniqueTitleMatch,
  type OpenAnswer, type SessionStart,
} from '../credsSessionContract';

const ASKED = { session: 'work', sessionMode: 'create-or-attach' } as const;

test('an answer of an OLD creds (no echo of the session) is the update state, never a success', () => {
  const old: readonly unknown[] = [{ opened: true }, { opened: true, session: null }, {}, { opened: true, terminal: 'vm-1 [work]' }];
  for (const body of old) {
    const answer: OpenAnswer = readOpenAnswer(body, ASKED);
    assert.equal(answer.kind, 'old-creds', JSON.stringify(body));
    assert.equal(answer.kind === 'old-creds' && answer.sentence, UPDATE_CREDS_SENTENCE);
  }
  assert.match(UPDATE_CREDS_SENTENCE, new RegExp(CREDS_SESSION_SINCE.extension.replaceAll('.', '\\.'), 'u'), 'the sentence names the version of the extension');
  assert.match(UPDATE_CREDS_SENTENCE, new RegExp(CREDS_SESSION_SINCE.mcp.replaceAll('.', '\\.'), 'u'), 'the sentence names the version of creds-mcp');
});

// ───────────────────────── the `start` request (creds plan section 16) ─────────────────────────

const ID = '123e4567-e89b-12d3-a456-426614174000';
const START: SessionStart = { program: 'claude', resume: ID, folder: '/home/dev/my project' };

test('start: the arguments carry the checked start as a structured object, the id in lower case, and nothing else', () => {
  assert.deepEqual(sessionArgs('e-1', 'work', 'create-or-attach', START), { kind: 'args', args: { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach', start: START } });
  assert.deepEqual(sessionArgs('e-1', 'work', 'create-or-attach', { program: 'claude' }), { kind: 'args', args: { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude' } } });
  assert.deepEqual(sessionArgs('e-1', 'work', 'create-or-attach', { program: 'claude', resume: ID.toUpperCase() }), { kind: 'args', args: { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', resume: ID } } }, 'upper case is changed to lower case');
  assert.deepEqual(sessionArgs('e-1', 'work', 'create-or-attach'), { kind: 'args', args: { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach' } }, 'no start is no field');
});

test('SESSIONS-4: a title names a host entry\'s session only when it resolves to one: the longest terminal text wins, the folder decides between host entries of one name, and a folder that is not known never decides', () => {
  const staging = { id: 'staging', terminal: 'prod [work]', folder: 'staging', hostEntryId: undefined };
  const live = { id: 'live', terminal: 'prod [work]', folder: 'live', hostEntryId: undefined };
  const none = { id: 'none', terminal: 'prod [work]', folder: '', hostEntryId: undefined };
  const unknown = { id: 'unknown', terminal: 'prod [work]', folder: undefined, hostEntryId: undefined };

  assert.equal(uniqueTitleMatch('Creds SSH: staging / prod [work]', [staging], [])?.id, 'staging', 'a single candidate is the match, as it always was');
  assert.equal(uniqueTitleMatch('Creds SSH: eu / prod [work]', [staging], [])?.id, 'staging', 'also when the listed folder differs: creds lists the folder that gave the switches, not always the one in the title');
  assert.equal(uniqueTitleMatch('Creds SSH: eu / prod [work]', [none], [])?.id, 'none', 'also when the folder is not viewable for the agent (listed as none)');
  assert.equal(uniqueTitleMatch('Creds SSH: staging / prod [work]', [staging, live], [])?.id, 'staging');
  assert.equal(uniqueTitleMatch('Creds SSH: staging / prod [work]', [staging, unknown], []), undefined, 'the folder of the other one is not known, so the title could be its own');
  assert.equal(uniqueTitleMatch('Creds SSH: prod [work]', [none, staging], [])?.id, 'none', 'a host entry in no folder is the one that a title with no folder names');
  assert.equal(uniqueTitleMatch('Creds SSH: prod [work]', [staging, live], []), undefined, 'no folder in the title: neither');
  assert.equal(uniqueTitleMatch('Creds SSH: staging / prod [work]', [unknown, live], []), undefined, 'one folder is not known and the other does not fit: nobody');
  assert.equal(uniqueTitleMatch('Creds SSH: staging / prod [work]', [staging, staging], []), undefined, 'two that claim the same title cannot be told apart');
  assert.equal(uniqueTitleMatch('Creds SSH: other [work]', [staging, live], []), undefined);
  assert.equal(uniqueTitleMatch('Creds SSH: a / b [work]', [{ id: 'short', terminal: 'b [work]', folder: undefined, hostEntryId: undefined }, { id: 'long', terminal: 'a / b [work]', folder: undefined, hostEntryId: undefined }], [])?.id, 'long', 'an entry named like the end of another\'s: the longest wins');
});
