import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  CREDS_SESSION_SINCE, isOldWindowRefusal, readOpenAnswer, sessionArgs, terminalMatches, UPDATE_CREDS_SENTENCE,
  type OpenAnswer,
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
