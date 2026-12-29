import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  CONVERSATION_VERSION,
  ConversationRecord,
  ConversationSource,
  KEEP_FOR_MS,
  TERMINAL_NAME_MAX,
  besideMeta,
  expired,
  fromLegacy,
  idOfMeta,
  isPrefixOf,
  isRecordName,
  isSafeId,
  isStale,
  metaOf,
  recordFrom,
  recordName,
  metaFrom,
  readsSession,
  saidIn,
  sameSource,
  sourceOfFile,
  sourceOfSession,
  sourceOfTab,
  sourceOfTerminal,
} from '../chatStore';
import { ChatMessage } from '../chatPage';
import { SavedTab } from '../chatTabs';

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

// ---------------------------------------------------------------------------------------------
// The record, and what a reader may believe about one.
// ---------------------------------------------------------------------------------------------

test('a record round trips through its own writer and reader unchanged', () => {
  const mine = record();

  assert.deepEqual(recordFrom(JSON.parse(JSON.stringify(mine))), mine);
});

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

test('a record of a different version is discarded, never half-read', () => {
  assert.equal(recordFrom({ ...record(), version: CONVERSATION_VERSION + 1 }), undefined);
  assert.equal(recordFrom({ ...record(), version: 'one' }), undefined);
});

test('a damaged record is dropped rather than repaired', () => {
  // A transcript with a hole in it reads as a conversation the person recognises with pieces
  // missing, which is worse than one that is not there. Each of these is a record this build cannot
  // trust, and none of them is rendered.
  const bad: unknown[] = [
    { ...record(), id: '' },
    { ...record(), id: 42 },
    { ...record(), messages: 'a conversation' },
    { ...record(), messages: [{ role: 'nobody', text: 'x' }] },
    { ...record(), messages: [{ role: 'you' }] },
    { ...record(), rev: 0 },
    { ...record(), rev: -1 },
    { ...record(), rev: 1.5 },
    { ...record(), updatedAt: 'now' },
    { ...record(), carryFrom: -1 },
    { ...record(), carryFrom: 2.5 },
    { ...record(), source: { kind: 'claude' } },
    { ...record(), source: { kind: 'file', uri: '' } },
    { ...record(), source: { kind: 'elsewhere' } },
    null,
    'a record',
  ];

  for (const one of bad) {
    assert.equal(recordFrom(one), undefined, `a record this build cannot trust was read: ${JSON.stringify(one)}`);
  }
});

test('a message whose model or marks are PRESENT and malformed is a record this build cannot trust', () => {
  // CodeRabbit, PR #223. `isMessage` checked the role and the text and nothing else, while the page
  // dereferences `message.model.label.length` — so a stored `model: { id, label: null }`, which a hand
  // edit or a torn write can leave, passed the validator and threw at render time. Present is checked,
  // whole; absent stays legal, because a record from before either field existed has neither. Rejected
  // rather than repaired, like every other field here.
  const answer = (over: Record<string, unknown>): unknown =>
    ({ ...record(), messages: [said('you', 'why'), { role: 'model', text: 'because', ...over }] });
  const malformed: Record<string, unknown>[] = [
    { model: null },
    { model: 'gemini' },
    { model: { id: 'gemini' } },
    { model: { id: 'gemini', label: null } },
    { model: { id: 7, label: 'Gemini' } },
    { marks: null },
    { marks: { role: 'r' } },
    { marks: { role: 'r', task: 3 } },
  ];

  for (const bad of malformed) {
    assert.equal(recordFrom(answer(bad)), undefined, `a message the page cannot render was read: ${JSON.stringify(bad)}`);
  }
  const whole = answer({ model: { id: 'gemini', label: 'Gemini' }, marks: { role: 'r', task: 't' } });
  assert.deepEqual(recordFrom(JSON.parse(JSON.stringify(whole))), whole, 'a well-formed model and marks were refused');
  assert.notEqual(recordFrom(answer({})), undefined, 'a message with neither field — every record before they existed — was refused');
});

test('a torn file — the JSON of a write nobody finished — is nothing, not a throw', () => {
  assert.equal(recordFrom(undefined), undefined);
});

// ---------------------------------------------------------------------------------------------
// The metadata: what the picker reads, and what it must never have to open a transcript for.
// ---------------------------------------------------------------------------------------------

test('the metadata says what a row shows, so the picker never opens a transcript', () => {
  const meta = metaOf(record({ messages: [said('you', 'why'), said('model', 'because'), said('you', 'and')] }));

  assert.equal(meta.id, 'a1');
  assert.equal(meta.rev, 1);
  assert.equal(meta.title, 'main');
  assert.equal(meta.modelId, 'gpt-5.4');
  assert.equal(meta.turns, 3, 'the row would say the wrong number of turns');
  assert.equal(meta.lastLine, 'and', 'the row shows the last thing said');
  assert.deepEqual(meta.source, { kind: 'claude', sessionId: '9f1c-uuid' });
  assert.equal(meta.workspace, 'D:\\rsd\\coai');
  assert.equal(meta.updatedAt, AT);
});

test('a long last line is cut, because a picker row is one line and the transcript is not', () => {
  const meta = metaOf(record({ messages: [said('model', 'x'.repeat(400))] }));

  assert.ok(meta.lastLine.length <= 121, `a row was handed ${meta.lastLine.length} characters`);
  assert.ok(meta.lastLine.endsWith('…'), 'a cut line does not say it was cut');
});

test('a last line is ONE line — a transcript is not a row', () => {
  const meta = metaOf(record({ messages: [said('model', 'first\nsecond\nthird')] }));

  assert.equal(meta.lastLine, 'first second third');
});

test('a conversation nobody has spoken in yet has a row, and an empty last line', () => {
  const meta = metaOf(record({ messages: [] }));

  assert.equal(meta.turns, 0);
  assert.equal(meta.lastLine, '');
});

test('metadata round trips, and a damaged one is dropped like a record', () => {
  const meta = metaOf(record());

  assert.deepEqual(metaFrom(JSON.parse(JSON.stringify(meta))), meta);
  assert.equal(metaFrom({ ...meta, id: '' }), undefined);
  assert.equal(metaFrom({ ...meta, turns: -1 }), undefined);
  assert.equal(metaFrom(null), undefined);
});

// ---------------------------------------------------------------------------------------------
// `rev` — what makes two atomic writes one commit, and a lost update detectable.
// ---------------------------------------------------------------------------------------------

test('a metadata file older than its record is stale, and is regenerated rather than believed', () => {
  // The hole three vendors found independently: the record is renamed, the host dies, the metadata
  // still describes the previous turn. A picker row would show a last line that is no longer last.
  const mine = record({ rev: 4 });

  assert.equal(isStale({ ...metaOf(mine), rev: 3 }, mine), true);
  assert.equal(isStale(metaOf(mine), mine), false);
  assert.equal(
    isStale({ ...metaOf(mine), rev: 5 }, mine),
    true,
    'metadata from a LATER write than the record is just as untrustworthy — the pair is not one commit',
  );
});

test('a record and its metadata live under names derived from the id, and only from the id', () => {
  assert.equal(recordName('a1'), 'a1.json');
  assert.equal(besideMeta('a1'), 'a1.meta.json');
  assert.notEqual(recordName('a1'), besideMeta('a1'));
});

// ---------------------------------------------------------------------------------------------
// The source: what a conversation was opened FROM, and the one question the store is asked about it.
// ---------------------------------------------------------------------------------------------

test('two conversations match a tab only when their source is the same source', () => {
  assert.equal(sameSource(sourceOfSession('uuid-1'), sourceOfSession('uuid-1')), true);
  assert.equal(sameSource(sourceOfSession('uuid-1'), sourceOfSession('uuid-2')), false);
  assert.equal(sameSource(sourceOfFile('file:///a/README.md'), sourceOfFile('file:///a/README.md')), true);
  // The defect the URI exists to prevent: two READMEs in two folders are not one document.
  assert.equal(sameSource(sourceOfFile('file:///a/README.md'), sourceOfFile('file:///b/README.md')), false);
  assert.equal(sameSource(sourceOfSession('x'), sourceOfFile('x')), false);
});

test('a conversation that names no source matches NOTHING — not even another that names none', () => {
  // `none` is everything written before this plan, and everything opened from a tab whose identity
  // could not be resolved. Matching two of them to each other would hand a person somebody else's
  // conversation, which is the one failure this whole join exists to prevent.
  assert.equal(sameSource({ kind: 'none' }, { kind: 'none' }), false);
  assert.equal(sameSource({ kind: 'none' }, sourceOfSession('uuid-1')), false);
});

// ---------------------------------------------------------------------------------------------
// Retention.
// ---------------------------------------------------------------------------------------------

test('a conversation older than the window has expired; one inside it has not', () => {
  const meta = metaOf(record());

  assert.equal(expired(meta, AT), false);
  assert.equal(expired(meta, AT + KEEP_FOR_MS - 1), false);
  assert.equal(expired(meta, AT + KEEP_FOR_MS + 1), true);
});

test('the window is ninety days, and it is read from the constant rather than retyped', () => {
  assert.equal(KEEP_FOR_MS, 90 * 24 * 60 * 60 * 1000);
});

test('age is measured from the LAST update, so a conversation you came back to is not expired', () => {
  // A two-day-old conversation reopened today is a conversation in use. Measuring from `createdAt`
  // would delete exactly the ones this feature exists to bring back.
  const old = metaOf(record({ createdAt: AT - KEEP_FOR_MS * 2, updatedAt: AT }));

  assert.equal(expired(old, AT + 1_000), false);
});

// ---------------------------------------------------------------------------------------------
// The migration's mapping, which is a decision and therefore lives here.
// ---------------------------------------------------------------------------------------------

test('a memento record becomes a store record that claims no source and this workspace', () => {
  const tab: SavedTab = {
    id: 'legacy-1',
    savedAt: AT,
    title: 'main',
    passage: 'p',
    modelId: 'gemini-3',
    messages: [said('you', 'hi')],
    fromSession: true,
    carryFrom: 2,
  };

  const mine = fromLegacy(tab, 'D:\\rsd\\coai');

  assert.equal(mine.id, 'legacy-1', 'the id must survive: it is what the page hands the serializer back');
  assert.equal(mine.rev, 1);
  assert.equal(mine.version, CONVERSATION_VERSION);
  assert.deepEqual(mine.source, { kind: 'none' }, 'a migrated record invented a source it never had');
  assert.equal(mine.workspace, 'D:\\rsd\\coai');
  assert.equal(mine.updatedAt, AT, 'the record would age from the migration rather than from its own last use');
  assert.equal(mine.createdAt, AT);
  assert.deepEqual(mine.messages, tab.messages);
  assert.equal(mine.carryFrom, 2, 'the mark a person drew did not survive the move');
  assert.equal(mine.fromSession, true);
});

test('a migrated record is a record this build can read back', () => {
  const tab: SavedTab = { id: 'l2', savedAt: AT, title: 't', passage: '', modelId: 'm', messages: [] };

  assert.notEqual(recordFrom(JSON.parse(JSON.stringify(fromLegacy(tab, '')))), undefined);
});

// ---------------------------------------------------------------------------------------------
// What the code round of story A1 found. Each of these is a test before it was a fix.
// ---------------------------------------------------------------------------------------------

test('an id that is not a safe filename is not a record, however well-formed the rest is', () => {
  // codex and gemini, independently. An id becomes a PATH — `recordName(id)` is joined to the store's
  // directory — so a record on disk carrying an escaping id would have the store read and write
  // outside itself. `randomUUID()` is what mints one today, but what is READ comes from a file, and a
  // file is not a promise.
  const escapes = ['../outside', '..', '.', 'a/b', 'a:b', 'a b', 'a*b'];

  for (const id of escapes) {
    assert.equal(recordFrom({ ...record(), id }), undefined, `an id that escapes the store was accepted: ${id}`);
    assert.equal(metaFrom({ ...metaOf(record()), id }), undefined, `a metadata id that escapes was accepted: ${id}`);
  }
});

test('the names a record lives under refuse an unsafe id rather than building a path', () => {
  // Belt and braces, deliberately: the validator above is the boundary, and these two are the last
  // place before a path is handed to the filesystem. A measure applied at one of its sites is the
  // defect this family keeps writing.
  assert.throws(() => recordName('../outside'), /id/u);
  assert.throws(() => besideMeta('../outside'), /id/u);
  assert.equal(recordName('a1'), 'a1.json');
});

test('a uuid is a safe id, because a uuid is what mints one', () => {
  const uuid = '3d301f15-17c6-4788-bf94-ccd35367adc5';

  assert.equal(recordName(uuid), `${uuid}.json`);
  assert.notEqual(recordFrom({ ...record(), id: uuid }), undefined);
});

test('only this module own filenames are read as this module files', () => {
  assert.equal(isRecordName('a1.json'), true);
  assert.equal(isRecordName('a1.meta.json'), false, 'a metadata file would be read as a record');
  assert.equal(isRecordName('a1.json.4321.tmp'), false, 'an interrupted write would be read as a record');
  assert.equal(isRecordName('notes.txt'), false);

  assert.equal(idOfMeta('a1.meta.json'), 'a1');
  assert.equal(idOfMeta('a1.json'), '', 'a record was read as metadata');
});

test('metadata carries the version its record was written at, so a bump cannot leave a ghost row', () => {
  // codex: a future `CONVERSATION_VERSION` makes `recordFrom` reject an old record while `metaFrom`
  // goes on accepting its metadata — and the picker then offers a row whose transcript this build has
  // already discarded. The two evolve together or they do not evolve.
  const meta = metaOf(record());

  assert.equal(meta.version, CONVERSATION_VERSION);
  assert.equal(metaFrom({ ...meta, version: CONVERSATION_VERSION + 1 }), undefined);
  assert.equal(metaFrom({ ...meta, version: undefined }), undefined, 'a metadata file of no version was believed');
});

test('an identity that is empty is no identity, and the constructors say so', () => {
  // codex: `sourceOfSession` with an empty id produced a `claude` source carrying nothing, and two of
  // those compared EQUAL. A session that could not be resolved would then have joined every other
  // unresolved tab — the rule that nothing matches nothing, defeated by the value it excludes.
  assert.deepEqual(sourceOfSession(''), { kind: 'none' });
  assert.deepEqual(sourceOfFile(''), { kind: 'none' });
  assert.equal(sameSource(sourceOfSession(''), sourceOfSession('')), false);
  assert.equal(sameSource(sourceOfFile(''), sourceOfFile('')), false);
});

// ---------------------------------------------------------------------------------------------
// Round two of the same code round. The first of these is a defect the FIX of round one created.
// ---------------------------------------------------------------------------------------------

test('a record file and a metadata file can never be the same file', () => {
  // gemini, round two, on the id pattern round one introduced: it allowed dots, so an id ending in
  // `.meta` produced `x.meta.json` from recordName — which is byte-for-byte what besideMeta('x')
  // produces. Two conversations, one file: writing either clobbers the other, the record is
  // invisible to a listing that excludes `.meta.json`, and a directory read parses that transcript
  // as the metadata of a conversation it has nothing to do with.
  assert.equal(isSafeId('conv1.meta'), false, 'an id whose record file is another id’s metadata file');
  assert.throws(() => recordName('conv1.meta'), /id/u);

  // The general statement of it, over ids that ARE allowed: no record name is ever a metadata name.
  for (const id of ['a1', 'conv-2', 'a_b', '3d301f15-17c6-4788-bf94-ccd35367adc5']) {
    assert.equal(isRecordName(besideMeta(id)), false);
    assert.equal(idOfMeta(recordName(id)), '');
  }
});

test('a record cannot say it came from a session and from a file at the same time', () => {
  // codex, round two: origin is written down twice — `fromSession` and `source` — and nothing made
  // them agree. A record claiming a Claude source while saying it did not come from a session is
  // found by the source-matching path and treated as a file chat by everything else, so one
  // conversation is both found and refused depending on which half is asked.
  assert.equal(
    recordFrom({ ...record(), source: sourceOfSession('uuid-1'), fromSession: false }),
    undefined,
    'a record whose two halves disagree about where it came from was read',
  );
  assert.equal(
    recordFrom({ ...record(), source: sourceOfFile('file:///a/README.md'), fromSession: true }),
    undefined,
    'a file chat claiming to be a session was read',
  );

  // And the combination a migration legitimately produces stays readable: no source, either origin.
  assert.notEqual(recordFrom({ ...record(), source: { kind: 'none' }, fromSession: true }), undefined);
  assert.notEqual(recordFrom({ ...record(), source: { kind: 'none' }, fromSession: false }), undefined);
});

test('metadata from another schema version is stale, not merely of another revision', () => {
  // gemini, round two. A version bump that migrates a record in place leaves its metadata at the old
  // version with the same rev, and a staleness test that reads only the rev calls that pair fresh —
  // which is the very thing the version on the metadata was added to prevent.
  const mine = record({ rev: 4 });

  assert.equal(isStale({ ...metaOf(mine), version: CONVERSATION_VERSION + 1 }, mine), true);
});

// ---------------------------------------------------------------------------------------------
// The one comparison between two copies of a conversation, shared by the write decision and the
// migration. It was the write decision's private helper until A4's code round moved it here.
// ---------------------------------------------------------------------------------------------

test('two copies of a conversation are compared by their words, in order, and a longer copy is never the beginning of a shorter one', () => {
  const two = saidIn([said('you', 'why'), said('model', 'because')]);
  const four = [...two, 'and then', 'this'];

  assert.deepEqual(two, ['why', 'because'], 'the words are not what is compared');
  assert.equal(isPrefixOf(two, four), true);
  assert.equal(isPrefixOf(four, two), false, 'a copy AHEAD of the other was called its beginning — adopting it would replace turns');
  assert.equal(isPrefixOf(two, two), true, 'a copy is the beginning of itself');
  assert.equal(isPrefixOf([], two), true, 'nothing is the beginning of everything');
  assert.equal(isPrefixOf(['why', 'BECAUSE'], four), false, 'a different word in the same place matched');
  assert.equal(isPrefixOf(undefined, four), false, 'a copy nobody could read was called the beginning of something');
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

test('a terminal source is its FULL name, and an empty name is no source', () => {
  assert.deepEqual(sourceOfTerminal(N), { kind: 'terminal', name: N }, 'the prefix was cut from the identity');
  assert.deepEqual(sourceOfTerminal(''), { kind: 'none' }, 'a terminal conversation has no source to go back to');
});

test('a terminal name is at most 500 UTF-16 units, read from the one constant', () => {
  const two = '\u{10348}';
  assert.equal(two.length, 2, 'the fixture is not one character of two units');

  assert.deepEqual(sourceOfTerminal('x'.repeat(TERMINAL_NAME_MAX)), { kind: 'terminal', name: 'x'.repeat(TERMINAL_NAME_MAX) });
  assert.deepEqual(sourceOfTerminal('x'.repeat(TERMINAL_NAME_MAX + 1)), { kind: 'none' }, 'a name of 501 units became an identity');
  assert.equal(sourceOfTerminal(two.repeat(250)).kind, 'terminal', 'a name of exactly 500 units was refused');
  assert.equal(sourceOfTerminal(`${two.repeat(250)}x`).kind, 'none', 'the unit is not the UTF-16 unit');
  assert.equal(sourceOfTerminal(two.repeat(250) + 'x'.repeat(250)).kind, 'none', '500 characters of 750 units were accepted');
});

test('a terminal name is one line', () => {
  for (const name of ['a\nb', 'a\rb', 'a\tb', 'a\u0000b', 'a\u001bb', 'a\u007fb', 'a\u0085b', 'a\u{2028}b', 'a\u{2029}b']) {
    assert.deepEqual(sourceOfTerminal(name), { kind: 'none' }, `a name carrying ${JSON.stringify(name)} became a durable identity`);
  }
  for (const name of [N, ' ', 'имя / 名前 – “x”', 'a\u00a0b']) {
    assert.deepEqual(sourceOfTerminal(name), { kind: 'terminal', name }, `an honest name ${JSON.stringify(name)} was refused`);
  }
});

test('a terminal record and its index entry round trip, at the version every record has', () => {
  const mine = record({ source: sourceOfTerminal(N), fromSession: true });

  assert.deepEqual(recordFrom(JSON.parse(JSON.stringify(mine))), mine, 'a terminal conversation could not be read back');
  assert.deepEqual(metaFrom(JSON.parse(JSON.stringify(metaOf(mine)))), metaOf(mine));
  assert.equal(mine.version, 1);
  assert.equal(JSON.stringify(mine.source), '{"kind":"terminal","name":"Creds: ai1-dev2 / small-tasks"}');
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

test('a terminal record whose name the builder would refuse is dropped, not read as sourceless', () => {
  const mine = record({ source: sourceOfTerminal(N), fromSession: false });
  const refused: readonly unknown[] = [
    { kind: 'terminal' },
    { kind: 'terminal', name: '' },
    { kind: 'terminal', name: 5 },
    { kind: 'terminal', name: 'a\nb' },
    { kind: 'terminal', name: 'x'.repeat(501) },
  ];

  assert.ok(recordFrom(JSON.parse(JSON.stringify(mine))) !== undefined, 'the fixture itself is not a readable record');
  for (const source of refused) {
    const label = JSON.stringify(source).slice(0, 60);
    assert.equal(recordFrom({ ...mine, source }), undefined, `a damaged terminal record was read as a conversation from nowhere: ${label}`);
    assert.equal(metaFrom({ ...metaOf(mine), source }), undefined, `a damaged terminal index entry was read: ${label}`);
  }
});

test('an E1 Creds record gains Asked when it is read, whatever it said', () => {
  const named = 'Creds: ai1-dev2 / small-tasks';
  const mine = record({ source: sourceOfTerminal(named), fromSession: false });
  const without = { ...mine } as Record<string, unknown>;
  delete without.fromSession;

  for (const said of [{ ...mine, fromSession: false }, { ...mine, fromSession: true }, without]) {
    const read = recordFrom(said);

    assert.ok(read !== undefined, 'a Creds terminal record was dropped');
    assert.equal(read.fromSession, true, 'an E1 Creds conversation came back without Asked');
  }
  // Any other terminal name is read as not from a session, with either value, and is still read.
  const plain = record({ source: sourceOfTerminal('bash'), fromSession: false });
  assert.equal(recordFrom({ ...plain, fromSession: true })?.fromSession, false, 'a plain terminal conversation came back offering Asked');
  assert.equal(recordFrom({ ...plain, fromSession: false })?.fromSession, false);
  // A name that starts like a creds name and is not one reads no session either, and is still read.
  const bad = record({ source: sourceOfTerminal('Creds: before x'), fromSession: false });
  assert.equal(recordFrom({ ...bad, fromSession: true })?.fromSession, false, 'a malformed Creds name came back offering Asked');
  // Unchanged for the old kinds.
  assert.equal(recordFrom({ ...record(), fromSession: false }), undefined, 'a claude record that says it is not from a session was read');
  assert.equal(recordFrom({ ...record({ source: sourceOfFile('file:///a/b.md') }), fromSession: true }), undefined);
  assert.equal(recordFrom({ ...record({ source: { kind: 'none' } }), fromSession: true })?.fromSession, true);
});

test('a Creds terminal conversation reads its session, no other terminal does, every other kind says what it was told', () => {
  assert.equal(readsSession(sourceOfTerminal('Creds: h / s'), false), true, 'a Creds terminal conversation does not offer Asked');
  assert.equal(readsSession(sourceOfTerminal('Creds: h / s'), true), true);
  assert.equal(readsSession(sourceOfTerminal('bash'), true), false, 'a plain terminal conversation offers Asked');
  assert.equal(readsSession(sourceOfTerminal('Creds: before x'), true), false, 'a malformed Creds name offers Asked');
  assert.equal(readsSession(sourceOfTerminal('Creds SSH: vms / vm1 [work]'), true), false, 'a terminal that creds opened over its own ssh has no road to read its session: it offers Asked, the text that was copied');
  assert.equal(readsSession({ kind: 'none' }, true), true);
  assert.equal(readsSession({ kind: 'none' }, false), false);
  assert.equal(readsSession(sourceOfSession('9f1c-uuid'), true), true);
  assert.equal(readsSession(sourceOfFile('file:///a/b.md'), false), false);
});

test('two terminal sources are one source only when the names are the same string', () => {
  assert.equal(sameSource(sourceOfTerminal(N), sourceOfTerminal(N)), true);
  assert.equal(sameSource(sourceOfTerminal('Creds: A / s'), sourceOfTerminal('Creds: a / s')), false, 'a case-blind compare');
  assert.equal(sameSource(sourceOfTerminal(N), sourceOfTerminal(`${N} `)), false, 'a trimmed compare');
  assert.equal(sameSource(sourceOfTerminal('file:///a/README.md'), sourceOfFile('file:///a/README.md')), false);
  assert.equal(sameSource(sourceOfTerminal('9f1c-uuid'), sourceOfSession('9f1c-uuid')), false);
  assert.equal(sameSource(sourceOfTerminal(N), { kind: 'none' }), false);
});

test('a tab door\u2019s origin: a Claude tab names no source yet, a file tab names its document', () => {
  assert.deepEqual(sourceOfTab(true, 'file:///x'), { kind: 'none' });
  assert.deepEqual(sourceOfTab(false, 'file:///x'), sourceOfFile('file:///x'), 'a file tab\u2019s document was not its source');
  assert.deepEqual(sourceOfTab(false, ''), { kind: 'none' });
});
