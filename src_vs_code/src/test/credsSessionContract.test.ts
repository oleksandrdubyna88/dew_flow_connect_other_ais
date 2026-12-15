import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  CREDS_SESSION_SINCE, isOldWindowRefusal, readOpenAnswer, sessionArgs, START_ATTACH_ONLY_SENTENCE, START_FOLDER_SENTENCE, START_RESUME_SENTENCE, terminalMatches, UPDATE_CREDS_SENTENCE,
  UPDATE_CREDS_START_SENTENCE, uniqueTitleMatch,
  type OpenAnswer, type SessionStart,
} from '../credsSessionContract';

/**
 * The contract of `creds_open_terminal` with a tmux session (creds repository, `todo/PLAN_open_terminal_attaches_a_session.md` sections 5, 6 and 15; epoch 4 E2, s2 t2).
 * Every value here is read from that document: the arguments, the answer `{opened, session, sessionMode, reused, terminal, window:{pid, remote}}`, the sentence of a
 * window that is older than the argument. Nothing here starts a process.
 */

const GOOD = { opened: true, session: 'work', sessionMode: 'create-or-attach', reused: false, terminal: 'vm-1 [work]', window: { pid: 12345, remote: 'wsl' } };
const ASKED = { session: 'work', sessionMode: 'create-or-attach' } as const;

test('the arguments: entry, session and sessionMode, and only those, with the name rule of creds', () => {
  assert.deepEqual(sessionArgs('e-1', 'work', 'create-or-attach'), { kind: 'args', args: { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach' } });
  assert.deepEqual(sessionArgs('e-1', 'work', 'attach-only'), { kind: 'args', args: { entry: 'e-1', session: 'work', sessionMode: 'attach-only' } });
  for (const name of ['a'.repeat(64), '_x', 'a-b_c', '9']) {
    assert.equal(sessionArgs('e-1', name, 'attach-only').kind, 'args', `legal: ${name}`);
  }
  // Illegal: empty, 65 characters, a leading '-', a dot, a colon, a space, a quote, a newline (an end anchor of a pattern passes one), a shell character.
  for (const name of ['', 'a'.repeat(65), '-x', 'a.b', 'a:b', 'a b', "a'b", 'work\n', '$(id)', 'a;b', 'é']) {
    assert.equal(sessionArgs('e-1', name, 'attach-only').kind, 'refused', `illegal: ${JSON.stringify(name)}`);
  }
});

test('a good answer is read field by field', () => {
  assert.deepEqual(readOpenAnswer(GOOD, ASKED), { kind: 'opened', terminal: 'vm-1 [work]', reused: false, window: { pid: 12345, remote: 'wsl' } });
  assert.deepEqual(readOpenAnswer({ ...GOOD, reused: true, window: { pid: 7, remote: '' } }, ASKED), { kind: 'opened', terminal: 'vm-1 [work]', reused: true, window: { pid: 7, remote: '' } });
  assert.equal(readOpenAnswer({ ...GOOD, extra: 'a field of a later creds' }, ASKED).kind, 'opened', 'a field that coai does not know does not break the read');
});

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

test('an answer that has the echo and is wrong in any field is unreadable, and never opened', () => {
  const bad: readonly [string, unknown][] = [
    ['not an object', 'text'], ['null', null], ['an array', [GOOD]],
    ['opened is not true', { ...GOOD, opened: false }], ['opened is a text', { ...GOOD, opened: 'true' }],
    ['another session', { ...GOOD, session: 'other' }], ['another mode', { ...GOOD, sessionMode: 'attach-only' }], ['no mode', { ...GOOD, sessionMode: undefined }],
    ['reused is a text', { ...GOOD, reused: 'no' }], ['no reused', { ...GOOD, reused: undefined }],
    ['no terminal', { ...GOOD, terminal: undefined }], ['an empty terminal', { ...GOOD, terminal: '' }], ['a terminal that is a number', { ...GOOD, terminal: 4 }],
    ['a terminal with a control character', { ...GOOD, terminal: 'a\nb' }], ['a terminal that is too long', { ...GOOD, terminal: 'x'.repeat(301) }],
    ['no window', { ...GOOD, window: undefined }], ['a window that is a text', { ...GOOD, window: 'wsl' }],
    ['a pid that is a text', { ...GOOD, window: { pid: '1', remote: '' } }], ['a pid that is negative', { ...GOOD, window: { pid: -1, remote: '' } }], ['a pid that is not whole', { ...GOOD, window: { pid: 1.5, remote: '' } }],
    ['a remote that is a number', { ...GOOD, window: { pid: 1, remote: 3 } }], ['no remote', { ...GOOD, window: { pid: 1 } }],
  ];
  for (const [what, body] of bad) {
    const answer = readOpenAnswer(body, ASKED);
    assert.equal(answer.kind, 'unreadable', what);
  }
});

test('the sentence of a window older than the argument is known by its first words, and no other refusal is taken for it', () => {
  assert.equal(isOldWindowRefusal("A terminal opened, but it is a plain shell and not the tmux session: that window's CredsForDevs is older than the session argument."), true);
  assert.equal(isOldWindowRefusal('No CredsForDevs window answered.'), false);
  assert.equal(isOldWindowRefusal('session must be 1 to 64 characters: letters, digits, "_" and "-", and it must not start with "-".'), false);
});

test('a terminal of the editor is matched with the `terminal` of the answer by the title creds builds: Creds SSH: [folder / ]entry [session]', () => {
  assert.equal(terminalMatches('Creds SSH: vms / vm-1 [work]', 'vm-1 [work]'), true, 'with a folder');
  assert.equal(terminalMatches('Creds SSH: vm-1 [work]', 'vm-1 [work]'), true, 'with no folder');
  assert.equal(terminalMatches('Creds SSH: a / b / vm-1 [work]', 'vm-1 [work]'), true, 'a folder that has a separator in its name');
  assert.equal(terminalMatches('Creds SSH: vms / vm-1 [other]', 'vm-1 [work]'), false, 'another session');
  assert.equal(terminalMatches('Creds SSH: vms / xvm-1 [work]', 'vm-1 [work]'), false, 'an entry whose name only ENDS like the answer');
  assert.equal(terminalMatches('bash', 'vm-1 [work]'), false, 'not a creds terminal');
  assert.equal(terminalMatches('Creds: vm-1 / work', 'vm-1 [work]'), false, 'the old name shape is not this one');
  assert.equal(terminalMatches('Creds SSH: vms / vm-1 [work]', ''), false, 'an empty answer name matches nothing');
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

test('start: a reconnect never starts anything — attach-only with a start is refused before any call', () => {
  assert.deepEqual(sessionArgs('e-1', 'work', 'attach-only', START), { kind: 'refused', sentence: START_ATTACH_ONLY_SENTENCE });
});

test('start: a folder outside the alphabet is refused with a sentence that names the characters, and is never quoted around', () => {
  const legal = ['/', '/home/dev', '/home/dev/my project/x-1_2.3+4@5', `/${'a'.repeat(1023)}`];
  for (const folder of legal) {
    assert.equal(sessionArgs('e-1', 'work', 'create-or-attach', { program: 'claude', folder }).kind, 'args', `legal: ${folder.slice(0, 40)}`);
  }
  const illegal = ['', 'relative/x', '-x', '/tmp/a#b', "/tmp/a'b", '/tmp/a"b', '/tmp/$(id)', '/tmp/a`b', '/tmp/a\\b', '/tmp/a;b', '/tmp/a\nb', '/tmp/a\0b', '/tmp/é', `/${'a'.repeat(1024)}`];
  for (const folder of illegal) {
    assert.deepEqual(sessionArgs('e-1', 'work', 'create-or-attach', { program: 'claude', folder }), { kind: 'refused', sentence: START_FOLDER_SENTENCE }, `illegal: ${JSON.stringify(folder).slice(0, 40)}`);
  }
  assert.match(START_FOLDER_SENTENCE, /letters, digits, spaces/u);
  assert.match(START_FOLDER_SENTENCE, /\/ \. _ - \+ @/u, 'the sentence lists the characters');
  assert.equal(START_FOLDER_SENTENCE.includes('“/”'), false, 'no folder text is put into the sentence');
});

test('start: an id that is not 8-4-4-4-12 hexadecimal digits, and a program that is not claude, are refused', () => {
  for (const resume of ['', 'x', ID.slice(1), `${ID} `, `${ID}\n`, ID.replace('e', 'g'), '../../etc']) {
    assert.deepEqual(sessionArgs('e-1', 'work', 'create-or-attach', { program: 'claude', resume }), { kind: 'refused', sentence: START_RESUME_SENTENCE }, JSON.stringify(resume));
  }
  const other = { program: 'bash' } as unknown as SessionStart;
  assert.equal(sessionArgs('e-1', 'work', 'create-or-attach', other).kind, 'refused');
});

test('start: an answer echoes the start exactly as it was sent; no echo is an older creds that did not start Claude; another echo is unreadable', () => {
  const asked = { ...ASKED, start: START };
  assert.equal(readOpenAnswer({ ...GOOD, start: START }, asked).kind, 'opened');
  assert.equal(readOpenAnswer({ ...GOOD, start: { program: 'claude', folder: '/home/dev/my project', resume: ID } }, asked).kind, 'opened', 'the order of the fields is no matter');
  assert.equal(readOpenAnswer({ ...GOOD, start: START }, { ...asked, start: { ...START, resume: ID.toUpperCase() } }).kind, 'opened', 'creds lower-cases the id on both sides, and so is it read');
  assert.equal(readOpenAnswer({ ...GOOD, start: { ...START, resume: ID.toUpperCase() } }, asked).kind, 'unreadable', 'an echo with an upper-case id is not what creds says');
  for (const body of [GOOD, { ...GOOD, start: null }, { ...GOOD, start: 'claude' }, { ...GOOD, start: [START] }]) {
    const answer = readOpenAnswer(body, asked);
    assert.equal(answer.kind, 'old-creds', JSON.stringify(body));
    assert.equal(answer.kind === 'old-creds' && answer.sentence, UPDATE_CREDS_START_SENTENCE);
  }
  const wrong: readonly unknown[] = [
    { program: 'claude' }, { ...START, folder: '/other' }, { ...START, resume: undefined }, { ...START, extra: 'x' }, { program: 'bash', resume: ID, folder: '/home/dev/my project' }, { ...START, resume: 3 },
  ];
  for (const echoed of wrong) {
    assert.equal(readOpenAnswer({ ...GOOD, start: echoed }, asked).kind, 'unreadable', JSON.stringify(echoed));
  }
});

test('start: a call that sent no start does not judge an echo of one, and a start with no session echo is the plain old creds', () => {
  assert.equal(readOpenAnswer({ ...GOOD, start: START }, ASKED).kind, 'opened', 'an echo that nobody asked for is a field coai does not know');
  assert.equal(readOpenAnswer({ opened: true, start: START }, { ...ASKED, start: START }).kind, 'old-creds');
  assert.equal(readOpenAnswer({ opened: true }, { ...ASKED, start: START }).kind === 'old-creds' && (readOpenAnswer({ opened: true }, { ...ASKED, start: START }) as { sentence: string }).sentence, UPDATE_CREDS_SENTENCE);
});

test('start: the window that knows session and not start is told by its own refusal, and it is the update state', () => {
  assert.equal(isOldWindowRefusal("A terminal opened and attached the tmux session, but that window's CredsForDevs is older than the start argument, so Claude Code was not started."), true);
});

test('the versions that know the session road are the first RELEASES that hold it (creds tags extension-v1.28.0 and mcp-v0.13.0, 2026-12-12), not the ones that were expected: 1.26.0 and 1.27.0 do not have it', () => {
  assert.deepEqual(CREDS_SESSION_SINCE, { extension: '1.28.0', mcp: '0.13.0' });
  assert.match(UPDATE_CREDS_SENTENCE, /1\.28\.0/u);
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

test('the only known session of a name does not own the terminal of ANOTHER host entry of that name: the host entries that creds lists are asked too', () => {
  const eu = { id: 'eu', terminal: 'prod [work]', folder: 'eu', hostEntryId: 'h-eu' };
  const hosts = [{ id: 'h-eu', name: 'prod', folder: 'eu' }, { id: 'h-us', name: 'prod', folder: 'us' }, { id: 'h-x', name: 'other', folder: 'us' }];

  assert.equal(uniqueTitleMatch('Creds SSH: us / prod [work]', [eu], hosts), undefined, 'the terminal of us');
  assert.equal(uniqueTitleMatch('Creds SSH: eu / prod [work]', [eu], hosts)?.id, 'eu');
  assert.equal(uniqueTitleMatch('Creds SSH: us / prod [work]', [eu], [hosts[0], hosts[2]])?.id, 'eu', 'no other host entry of the name: the title is its own, whatever the folder says');
});

test('the terminal of a listed host entry with a LONGER name is not taken by the known session of an entry that is named like its end', () => {
  const short = { id: 'b', terminal: 'b [work]', folder: '', hostEntryId: 'h-b' };
  const hosts = [{ id: 'h-b', name: 'b', folder: '' }, { id: 'h-ab', name: 'a / b', folder: '' }];

  assert.equal(uniqueTitleMatch('Creds SSH: a / b [work]', [short], hosts), undefined);
  assert.equal(uniqueTitleMatch('Creds SSH: b [work]', [short], hosts)?.id, 'b');
});

test('a host entry is a rival also when a session of another name on it is known; a title that no candidate fits is nobody\'s, whatever the host entries are called', () => {
  const us = { id: 'us', terminal: 'prod [work]', folder: 'us', hostEntryId: 'h-us' };
  const euOther = { id: 'eu-other', terminal: 'prod [other]', folder: 'eu', hostEntryId: 'h-eu' };
  const hosts = [{ id: 'h-us', name: 'prod', folder: 'us' }, { id: 'h-eu', name: 'prod', folder: 'eu' }];

  assert.equal(uniqueTitleMatch('Creds SSH: eu / prod [work]', [us, euOther], hosts), undefined, 'work on eu is not known, and it is not work on us');
  assert.equal(uniqueTitleMatch('zsh', [us], [{ id: 'x', name: '', folder: '' }, { id: 'y', name: '', folder: '' }]), undefined);
});

test('FLOW-4: a root entry named "ops / prod" and the entry "prod" in the folder "ops" have the same title, so the title is nobody\'s; alone, or against a rival whose folder does not fit, the longest still wins', () => {
  const root = { id: 'root', terminal: 'ops / prod [work]', folder: '', hostEntryId: 'h-root' };
  const inFolder = { id: 'in-folder', terminal: 'prod [work]', folder: 'ops', hostEntryId: 'h-ops' };
  const title = 'Creds SSH: ops / prod [work]';
  const hosts = [{ id: 'h-root', name: 'ops / prod', folder: '' }, { id: 'h-ops', name: 'prod', folder: 'ops' }];

  assert.equal(uniqueTitleMatch(title, [root, inFolder], hosts), undefined, 'both fit the title by their folders: the title cannot decide');
  assert.equal(uniqueTitleMatch(title, [root], hosts), undefined, 'the entry in the folder is listed, though not tracked: it can own the title too');
  assert.equal(uniqueTitleMatch(title, [root], [hosts[0]])?.id, 'root', 'the only entry that can own the title owns it');
  assert.equal(uniqueTitleMatch(title, [root], [hosts[0], { id: 'h-x', name: 'prod', folder: 'other' }])?.id, 'root', 'an entry "prod" whose folder does not fit is no rival');
  for (const folder of [undefined, 'elsewhere']) {
    assert.equal(uniqueTitleMatch(title, [{ ...root, folder }], hosts), undefined, `the longest has the folder ${String(folder)}, which proves nothing: the entry in the folder can own the title`);
  }
});
