import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { CredsMcpClient, type CredsArgs } from '../credsMcpClient';
import type { CredsOutcome } from '../credsMcpWire';
import { START_FOLDER_SENTENCE, UPDATE_CREDS_SENTENCE, UPDATE_CREDS_START_SENTENCE } from '../credsSessionContract';
import { SPIKE_FACTS } from '../credsSpikeFacts';
import { SavedRecords, type RecordMemento, type SavedRecord } from '../sessionRecords';
import type { SessionLeaf } from '../sessionsTree';
import type { SessionTarget } from '../sessionCommands';
import { attachSession, createSession, HOST_MISSING_SENTENCE, noTargetSentence, removeSession, NO_HOST_SENTENCE, NO_ID_SENTENCE, OPENED_OTHER_SENTENCE, OPENED_SENTENCE, OPENED_STARTS_SENTENCE, reconnectAttach, RESUME_SENTENCE, resumeSession, REUSED_SENTENCE, rowIdOf, type CredsPort } from '../sessionCommands';
import { ownedTemp } from './ownedTemp';
import { reapOurs } from './reapOurs';

/**
 * The three commands of the saved sessions (epoch 4 E2, story s3, task t1): a request built from three checked fields only, attach through the tool of the spike,
 * resume with the id of the Claude session or the fallback with none. Ports are stubs; one test sends the request through a real client to the fake creds MCP.
 */

const UUID = '123e4567-e89b-12d3-a456-426614174000';
const FAKE = join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs');

interface Sent { readonly tool: string; readonly args: CredsArgs }

/** The answer of a creds that knows the session road (the shape of the creds repository's plan section 6.3), made from the arguments it was sent. */
function opened(args: CredsArgs, reused = false): Record<string, unknown> {
  return { opened: true, session: args.session, sessionMode: args.sessionMode, reused, terminal: `${String(args.entry)} [${String(args.session)}]`, window: { pid: 4242, remote: 'wsl' }, ...(args.start === undefined ? {} : { start: args.start }) };
}

/** A port that answers from a script and records what it was sent. */
function port(answers: Readonly<Record<string, CredsOutcome>>): { readonly port: CredsPort; readonly sent: Sent[] } {
  const sent: Sent[] = [];

  return {
    sent,
    port: { call: (tool, args) => { sent.push({ tool, args }); return { result: Promise.resolve(answers[tool] ?? { kind: 'ok', body: tool === 'creds_open_terminal' ? opened(args) : { ok: true } }) }; } },
  };
}

test('attach: the host entry is opened with the session and its mode, and the answer names the terminal (E2 s3 t1 d2)', async () => {
  const create = port({});
  assert.deepEqual(await attachSession(create.port, { hostEntryId: 'h-1', session: 'work' }, 'create-or-attach'), { sentence: OPENED_SENTENCE, changed: false, opened: true, terminal: 'h-1 [work]' });
  assert.deepEqual(create.sent, [{ tool: 'creds_open_terminal', args: { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach' } }]);
  const only = port({});
  await attachSession(only.port, { hostEntryId: 'h-1', session: 'work' }, 'attach-only');
  assert.deepEqual(only.sent[0].args, { entry: 'h-1', session: 'work', sessionMode: 'attach-only' }, 'the reconnect asks for attach-only: it never makes a session');
  const shown = port({ creds_open_terminal: { kind: 'ok', body: opened({ entry: 'h-1', session: 'work', sessionMode: 'create-or-attach' }, true) } });
  assert.equal((await attachSession(shown.port, { hostEntryId: 'h-1', session: 'work' }, 'create-or-attach')).sentence, REUSED_SENTENCE);
});

test('attach: a host entry or a session name that fails its class is refused before any call', async () => {
  const stub = port({});
  for (const target of [{ hostEntryId: 'e 1; x', session: 'work' }, { hostEntryId: '', session: 'work' }, { hostEntryId: 'h-1', session: '-oProxyCommand=x' }, { hostEntryId: 'h-1', session: 'a.b' }, { hostEntryId: 'h-1', session: '' }, { hostEntryId: 'h-1', session: 'a'.repeat(65) }]) {
    const result = await attachSession(stub.port, target, 'attach-only');
    assert.equal(result.opened, undefined, JSON.stringify(target));
    assert.equal(result.changed, false);
  }
  assert.deepEqual(stub.sent, []);
});

test('attach: a refusal of creds is shown in its own words; an old creds is the update state and never an opened terminal', async () => {
  const target = { hostEntryId: 'h-1', session: 'work' };
  const refused = port({ creds_open_terminal: { kind: 'refused', error: 'You said no.', hint: 'Try again.' } });
  assert.deepEqual(await attachSession(refused.port, target, 'attach-only'), { sentence: 'You said no. Try again.', changed: false });
  // An old creds-mcp ignores `session` and answers {opened: true}: a plain shell was opened, no tmux session.
  const oldMcp = port({ creds_open_terminal: { kind: 'ok', body: { opened: true } } });
  assert.deepEqual(await attachSession(oldMcp.port, target, 'attach-only'), { sentence: UPDATE_CREDS_SENTENCE, changed: false, update: true });
  // A new creds-mcp that reached an older window says so itself.
  const oldWindow = port({ creds_open_terminal: { kind: 'refused', error: "A terminal opened, but it is a plain shell and not the tmux session: that window's CredsForDevs is older than the session argument.", hint: 'Ask the person to update the CredsForDevs extension and to close that terminal, then call again.' } });
  const window = await attachSession(oldWindow.port, target, 'attach-only');
  assert.equal(window.update, true);
  assert.match(window.sentence, /older than the session argument\. Ask the person to update the CredsForDevs extension/u, 'creds\' words are kept');
  // The client's own end for a creds that does not list the argument.
  const tooOld = port({ creds_open_terminal: { kind: 'failed', why: 'too-old-argument', sentence: UPDATE_CREDS_SENTENCE } });
  assert.deepEqual(await attachSession(tooOld.port, target, 'attach-only'), { sentence: UPDATE_CREDS_SENTENCE, changed: false, update: true });
  // An answer with the echo that is wrong in a field is not "opened".
  const wrong = port({ creds_open_terminal: { kind: 'ok', body: { opened: true, session: 'work', sessionMode: 'attach-only', reused: false, window: { pid: 1, remote: '' } } } });
  const unreadable = await attachSession(wrong.port, target, 'attach-only');
  assert.equal(unreadable.opened, undefined);
  assert.equal(unreadable.update, undefined);
  assert.match(unreadable.sentence, /cannot read/u);
});

test('the reconnect asks attach-only and nothing else: it never makes a session; no target, a refusal or an old creds is a stopped try', async () => {
  const stub = port({});
  assert.deepEqual(await reconnectAttach(stub.port, { hostEntryId: 'h-1', session: 'work' }), { kind: 'opened', terminal: 'h-1 [work]' });
  assert.deepEqual(stub.sent, [{ tool: 'creds_open_terminal', args: { entry: 'h-1', session: 'work', sessionMode: 'attach-only' } }]);
  const none = port({});
  assert.equal((await reconnectAttach(none.port, undefined)).kind, 'stopped');
  assert.deepEqual(none.sent, [], 'no call without a target');
  const refused = port({ creds_open_terminal: { kind: 'refused', error: 'No.', hint: '' } });
  assert.deepEqual(await reconnectAttach(refused.port, { hostEntryId: 'h-1', session: 'work' }), { kind: 'stopped', sentence: 'No.' });
  const old = port({ creds_open_terminal: { kind: 'ok', body: { opened: true } } });
  assert.equal((await reconnectAttach(old.port, { hostEntryId: 'h-1', session: 'work' })).kind, 'stopped', 'an old creds opened a plain shell: not an attach, and no retry mends it');
});

const SAVED_CLAUDE = { kind: 'claude', folder: '/srv/my app' } as const;
const TARGET = { hostEntryId: 'h-1', session: 'work', saved: SAVED_CLAUDE } as const;

test('attach by a person: a new session starts what the saved command says, as the structured start; the folder and the saved id are fields, never a command', async () => {
  const stub = port({});
  const result = await attachSession(stub.port, { ...TARGET, saved: { kind: 'claude', folder: '/srv/my app', resume: UUID } }, 'create-or-attach');
  assert.deepEqual(stub.sent, [{ tool: 'creds_open_terminal', args: { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', resume: UUID, folder: '/srv/my app' } } }]);
  assert.deepEqual(result, { sentence: OPENED_STARTS_SENTENCE, changed: false, opened: true, terminal: 'h-1 [work]', started: true });
  const bare = port({});
  await attachSession(bare.port, { hostEntryId: 'h-1', session: 'work', saved: { kind: 'claude' } }, 'create-or-attach');
  assert.deepEqual(bare.sent[0].args, { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude' } });
  for (const saved of [{ kind: 'none' }, undefined] as const) {
    const plain = port({});
    assert.equal((await attachSession(plain.port, { hostEntryId: 'h-1', session: 'work', ...(saved === undefined ? {} : { saved }) }, 'create-or-attach')).sentence, OPENED_SENTENCE);
    assert.deepEqual(plain.sent[0].args, { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach' }, 'a saved command that starts nothing sends no start');
  }
  const other = port({});
  const said = await attachSession(other.port, { hostEntryId: 'h-1', session: 'work', saved: { kind: 'other' } }, 'create-or-attach');
  assert.deepEqual(other.sent[0].args, { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach' }, 'a saved command that is not claude is not sent in any form');
  assert.equal(said.sentence, OPENED_OTHER_SENTENCE);
  assert.equal(said.started, undefined, 'no start was sent, so none is said to have been');
});

test('attach-only never carries a start, whatever the saved command says', async () => {
  const stub = port({});
  await attachSession(stub.port, TARGET, 'attach-only');
  assert.deepEqual(stub.sent[0].args, { entry: 'h-1', session: 'work', sessionMode: 'attach-only' });
  const again = port({});
  await reconnectAttach(again.port, TARGET);
  assert.deepEqual(again.sent[0].args, { entry: 'h-1', session: 'work', sessionMode: 'attach-only' });
});

test('attach: a saved folder outside the alphabet is refused before any call, with the sentence that names the characters, and the folder is never put into it', async () => {
  for (const folder of ["/srv/a'b", '/srv/$(id)', '/srv/a#b', 'relative', '/srv/a;b', '/srv/a\nb']) {
    const stub = port({});
    const result = await attachSession(stub.port, { hostEntryId: 'h-1', session: 'work', saved: { kind: 'claude', folder } }, 'create-or-attach');
    assert.deepEqual(result, { sentence: START_FOLDER_SENTENCE, changed: false }, JSON.stringify(folder));
    assert.deepEqual(stub.sent, [], 'no call');
  }
});

test('attach with a start: an older creds that did not start Claude is the update state with its own sentence, and a refusal of an older window is the update state too', async () => {
  const noEcho = port({ creds_open_terminal: { kind: 'ok', body: { ...opened({ entry: 'h-1', session: 'work', sessionMode: 'create-or-attach' }) } } });
  assert.deepEqual(await attachSession(noEcho.port, TARGET, 'create-or-attach'), { sentence: UPDATE_CREDS_START_SENTENCE, changed: false, update: true });
  const window = port({ creds_open_terminal: { kind: 'refused', error: "A terminal opened and attached the tmux session, but that window's CredsForDevs is older than the start argument, so Claude Code was not started.", hint: 'Ask the person to update the CredsForDevs extension and to close that terminal, then call again.' } });
  const refused = await attachSession(window.port, TARGET, 'create-or-attach');
  assert.equal(refused.update, true);
  assert.match(refused.sentence, /older than the start argument/u, 'creds words are kept');
  const different = port({ creds_open_terminal: { kind: 'ok', body: { ...opened({ entry: 'h-1', session: 'work', sessionMode: 'create-or-attach' }), start: { program: 'claude' } } } });
  const wrong = await attachSession(different.port, TARGET, 'create-or-attach');
  assert.equal(wrong.opened, undefined, 'an echo that is not what was sent is never "opened"');
  assert.equal(wrong.update, undefined);
});

test('resume with no id read: the session is attached with a start with no id, nothing is created, and the message says that no id was found', async () => {
  const { port: stub, sent } = port({});
  const result = await resumeSession(stub, { target: TARGET, readId: () => Promise.resolve(undefined) });
  assert.deepEqual(result, { sentence: NO_ID_SENTENCE, changed: false, opened: true, terminal: 'h-1 [work]', started: true });
  assert.deepEqual(sent, [{ tool: 'creds_open_terminal', args: { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', folder: '/srv/my app' } } }], 'one attach, no creds_create, no resume field');
  const broken = port({});
  const second = await resumeSession(broken.port, { target: TARGET, readId: () => Promise.reject(new Error('ssh failed')) });
  assert.equal(second.sentence, NO_ID_SENTENCE, 'a reader that throws is "no id"');
});

test('resume with a known id: the id is the resume field of the start, in lower case, with the saved folder; no creds_create and no command string', async () => {
  const { port: stub, sent } = port({});
  const result = await resumeSession(stub, { target: TARGET, readId: () => Promise.resolve(UUID.toUpperCase()) });
  assert.deepEqual(result, { sentence: RESUME_SENTENCE(UUID), changed: false, opened: true, terminal: 'h-1 [work]', started: true, learnedId: UUID });
  assert.deepEqual(sent, [{ tool: 'creds_open_terminal', args: { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', resume: UUID, folder: '/srv/my app' } } }]);
  assert.ok(!JSON.stringify(sent).includes('--resume'), 'no command line is sent');
  const none = port({});
  await resumeSession(none.port, { target: { hostEntryId: 'h-1', session: 'work', saved: { kind: 'none' } }, readId: () => Promise.resolve(UUID) });
  assert.deepEqual(none.sent[0].args.start, { program: 'claude', resume: UUID }, 'a saved command with no program has no folder to give');
});

test('resume with no id read but an id in the saved command: the saved id is the resume field, and it is said to be an id found', async () => {
  const stub = port({});
  const result = await resumeSession(stub.port, { target: { hostEntryId: 'h-1', session: 'work', saved: { kind: 'claude', resume: UUID } }, readId: () => Promise.resolve(undefined) });
  assert.deepEqual(stub.sent[0].args.start, { program: 'claude', resume: UUID });
  assert.equal(result.sentence, RESUME_SENTENCE(UUID));
  const read = port({});
  const OTHER = '00000000-0000-4000-8000-000000000000';
  await resumeSession(read.port, { target: { hostEntryId: 'h-1', session: 'work', saved: { kind: 'claude', resume: UUID } }, readId: () => Promise.resolve(OTHER) });
  assert.deepEqual(read.sent[0].args.start, { program: 'claude', resume: OTHER }, 'an id that was read wins over the saved one');
});

test('resume: a "session id" that is not a UUID is no id (the reader reads text from a VM), and a creds refusal or a missing host entry changes nothing', async () => {
  for (const hostile of ['$(id)', `${UUID}; id`, 'x', `${UUID}\n--dangerous`]) {
    const stub = port({});
    const result = await resumeSession(stub.port, { target: TARGET, readId: () => Promise.resolve(hostile) });
    assert.equal(result.sentence, NO_ID_SENTENCE, JSON.stringify(hostile));
    assert.deepEqual(stub.sent[0].args.start, { program: 'claude', folder: '/srv/my app' }, 'the text never became a field');
  }
  const refused = port({ creds_open_terminal: { kind: 'refused', error: 'No.', hint: 'Open a folder.' } });
  assert.deepEqual(await resumeSession(refused.port, { target: TARGET, readId: () => Promise.resolve(UUID) }), { sentence: 'No. Open a folder.', changed: false });
  const none = port({});
  assert.deepEqual(await resumeSession(none.port, { target: undefined, readId: () => Promise.resolve(UUID) }), { sentence: NO_HOST_SENTENCE, changed: false });
  assert.deepEqual(none.sent, []);
  const folder = port({});
  assert.deepEqual(await resumeSession(folder.port, { target: { ...TARGET, saved: { kind: 'claude', folder: "/x'y" } }, readId: () => Promise.resolve(UUID) }), { sentence: START_FOLDER_SENTENCE, changed: false });
  assert.deepEqual(folder.sent, []);
});

test('E2S-24 e: the row gate: only an object with a text id is a row; anything a forged command argument can be is not', () => {
  assert.equal(rowIdOf({ id: 'session:e-1' }), 'session:e-1');
  for (const forged of [undefined, null, 'session:e-1', 7, ['session:e-1'], {}, { id: 7 }, { id: undefined }, { id: null }, () => 'x']) {
    assert.equal(rowIdOf(forged), undefined, `a forged argument: ${typeof forged}`);
  }
});

test('E2S-17: the module shows creds\' words with the notice field "shown" and keeps a fixed title: the title of every sessions notice that carries them is a literal', () => {
  const source = readFileSync(join(process.cwd(), 'shell', 'modules', 'sessions', 'index.ts'), 'utf8');
  assert.ok(!/title:\s*(result\.sentence|message|result\b)/u.test(source), 'no title is built from creds\' text or a sentence of a command');
  for (const code of ['sessions-command-done', 'sessions-command-refused', 'sessions-creds-update', 'sessions-reconnect-gave-up', 'sessions-reconnect-ended', 'sessions-no-host-entry']) {
    const at = source.indexOf(`code: '${code}'`);
    assert.ok(at > 0, code);
    const call = source.slice(at, source.indexOf('})', at));
    assert.match(call, /title: '[^'$]+'/u, `${code}: a fixed title`);
    assert.match(call, /shown: /u, `${code}: the words go in \`shown\``);
  }
});

// ── Create and remove with the record in coai's own storage (owner decision 2026-12-12, option b) ────────────────────────────────────────────────────────────────

class Held implements RecordMemento {
  public readonly values = new Map<string, unknown>();
  public writes = 0;

  public get<T>(key: string, fallback?: T): T | undefined {
    return (this.values.has(key) ? this.values.get(key) : fallback) as T | undefined;
  }

  public update(key: string, value: unknown): Thenable<void> {
    this.writes += 1;
    this.values.set(key, value);

    return Promise.resolve();
  }
}

const NEW = { hostEntryId: 'h-1', sessionName: 'work_1', hostName: 'prod', user: 'deploy' } as const;

test('create: the session is opened through creds_open_terminal of the host entry, with a start for Claude Code, and NO creds_create is ever sent; the record is PROVISIONAL: it is handed back, and nothing is written yet', async () => {
  const { port: stub, sent } = port({});

  const result = await createSession(stub, { ...NEW, resumeId: UUID.toUpperCase() });

  assert.deepEqual(sent, [{ tool: 'creds_open_terminal', args: { entry: 'h-1', session: 'work_1', sessionMode: 'create-or-attach', start: { program: 'claude', resume: UUID } } }]);
  assert.equal(result.opened, true);
  assert.equal(result.changed, false, 'nothing is saved by the open itself: "opened" says the editor made a terminal, not that ssh connected or Claude started');
  assert.equal(result.terminal, 'h-1 [work_1]');
  assert.deepEqual(result.pending, { record: { hostEntryId: 'h-1', sessionName: 'work_1', hostName: 'prod', user: 'deploy', claudeSessionId: UUID }, reused: false, started: true });
  assert.match(result.sentence, /saved in coai \(not in creds\) once/u);
});

test('create: the typed Claude session id goes into the pending record, in lower case; a create with no id has none', async () => {
  const typed = await createSession(port({}).port, { ...NEW, resumeId: UUID.toUpperCase() });
  const plain = await createSession(port({}).port, NEW);

  assert.equal(typed.pending?.record.claudeSessionId, UUID);
  assert.equal(plain.pending?.record.claudeSessionId, undefined);
  assert.equal('claudeSessionId' in (plain.pending?.record ?? {}), false);
});

test('resume: an id that the reader read is handed back as learned (lower case) so that the record keeps it; with no read, or a read that is not a UUID, nothing is learned, even when the saved command has an id', async () => {
  const read = await resumeSession(port({}).port, { target: TARGET, readId: () => Promise.resolve(UUID.toUpperCase()) });
  const none = await resumeSession(port({}).port, { target: { ...TARGET, saved: { kind: 'claude', resume: UUID } }, readId: () => Promise.resolve(undefined) });
  const junk = await resumeSession(port({}).port, { target: TARGET, readId: () => Promise.resolve('x; id') });

  assert.equal(read.learnedId, UUID);
  assert.equal(none.learnedId, undefined);
  assert.equal(junk.learnedId, undefined);
});

test('resume: ONE order of the id: the id that the reader read, then the id of the record, then the id of the saved command of the creds entry, else attach only with the message that none was found', async () => {
  const target: SessionTarget = { hostEntryId: 'h-1', session: 'work', recordId: '123e4567-e89b-12d3-a456-426614174001', saved: { kind: 'claude', resume: '123e4567-e89b-12d3-a456-426614174002' } };
  const startOf = async (over: Partial<SessionTarget>, read: string | undefined): Promise<{ start: unknown; sentence: string }> => {
    const stub = port({});
    const result = await resumeSession(stub.port, { target: { ...target, ...over }, readId: () => Promise.resolve(read) });

    return { start: stub.sent[0].args.start, sentence: result.sentence };
  };

  assert.deepEqual((await startOf({}, '123e4567-e89b-12d3-a456-426614174000')).start, { program: 'claude', resume: '123e4567-e89b-12d3-a456-426614174000' }, 'the read id comes first');
  assert.deepEqual((await startOf({}, undefined)).start, { program: 'claude', resume: '123e4567-e89b-12d3-a456-426614174001' }, 'the record\'s id comes second');
  assert.deepEqual((await startOf({ recordId: undefined }, undefined)).start, { program: 'claude', resume: '123e4567-e89b-12d3-a456-426614174002' }, 'the saved command\'s id comes third');
  const none = await startOf({ recordId: undefined, saved: { kind: 'claude' } }, undefined);
  assert.deepEqual(none.start, { program: 'claude' });
  assert.equal(none.sentence, NO_ID_SENTENCE);
  assert.deepEqual((await startOf({ recordId: 'not a uuid' }, undefined)).start, { program: 'claude', resume: '123e4567-e89b-12d3-a456-426614174002' }, 'a record id that is not a UUID is no id');
});

test('attach by a person: a record\'s Claude session id is the resume field of a new session\'s start, before the id of the saved command', async () => {
  const stub = port({});

  await attachSession(stub.port, { hostEntryId: 'h-1', session: 'work', recordId: '123e4567-e89b-12d3-a456-426614174001', saved: { kind: 'claude', resume: '123e4567-e89b-12d3-a456-426614174002' } }, 'create-or-attach');

  assert.deepEqual(stub.sent[0].args.start, { program: 'claude', resume: '123e4567-e89b-12d3-a456-426614174001' });
});

test('create: a dialog the person declined, a refusal, a deadline, a cancelled wait, an old creds or a failed start hand back NO record (no phantom), and say why in creds\' own words', async () => {
  const cases: readonly CredsOutcome[] = [
    { kind: 'refused', error: 'You said no.', hint: 'Ask again when you mean it.' },
    { kind: 'failed', why: 'deadline', sentence: 'No answer came from creds in 5 minutes.' },
    { kind: 'failed', why: 'cancelled', sentence: 'You cancelled the wait.' },
    { kind: 'ok', body: { opened: true } },
  ];
  for (const outcome of cases) {
    const { port: stub } = port({ creds_open_terminal: outcome });

    const result = await createSession(stub, NEW);

    assert.equal(result.changed, false, JSON.stringify(outcome));
    assert.equal(result.pending, undefined, `a record was handed back after ${JSON.stringify(outcome)}`);
    assert.notEqual(result.opened, true);
  }
});

test('create: free text never reaches a call; a field that fails its class is refused before any call and no record is handed back', async () => {
  const { port: stub, sent } = port({});

  for (const bad of [{ ...NEW, sessionName: 'a;b' }, { ...NEW, sessionName: '$(id)' }, { ...NEW, sessionName: 'a.b' }, { ...NEW, sessionName: '' }, { ...NEW, sessionName: 'a'.repeat(65) }, { ...NEW, hostEntryId: 'h 1' }, { ...NEW, hostEntryId: '' }, { ...NEW, hostName: '' }, { ...NEW, resumeId: `${UUID}; id` }, { ...NEW, resumeId: 'x' }]) {
    const result = await createSession(stub, bad);
    assert.equal(result.changed, false, JSON.stringify(bad));
    assert.equal(result.pending, undefined);
  }
  assert.deepEqual(sent, []);
});

test('create: a terminal that creds only showed (it was already open) is handed back as reused: the session is real, so it is confirmed at once', async () => {
  const shown = port({ creds_open_terminal: { kind: 'ok', body: opened({ entry: 'h-1', session: 'work_1', sessionMode: 'create-or-attach', start: { program: 'claude' } }, true) } });

  const result = await createSession(shown.port, NEW);

  assert.equal(result.opened, true);
  assert.equal(result.pending?.reused, true);
});

test('create: the request reaches the creds MCP as one creds_open_terminal call with the names of the checked fields only', async (t) => {
  const dir = ownedTemp('session-commands');
  const record = join(dir, 'record.jsonl');
  const client = new CredsMcpClient({ facts: { ...SPIKE_FACTS, road: { target: process.execPath, args: [FAKE, `--record=${record}`] } } });
  t.after(async () => {
    await client.stop();
    reapOurs(existsSync(record) ? readFileSync(record, 'utf8').split('\n').filter((line) => line !== '').map((line) => JSON.parse(line) as Record<string, unknown>) : []);
  });

  const result = await createSession(client, { ...NEW, resumeId: UUID });

  assert.equal(result.opened, true, result.sentence);
  const calls = readFileSync(record, 'utf8').split('\n').filter((line) => line !== '').map((line) => JSON.parse(line) as { method: string; tool?: string; argumentNames?: string[] }).filter((one) => one.method === 'tools/call');
  assert.deepEqual(calls.map((one) => [one.tool, [...(one.argumentNames ?? [])].sort()]), [['creds_open_terminal', ['entry', 'session', 'sessionMode', 'start']]]);
});

// ── Re-review finding 2 (2026-12-12): what a retry cannot mend is "stopped" ───────────────────────────────────────────────────────────────────────────────────────

test('the reconnect: a refusal, a decline, a cancel, no creds MCP, an old creds and a missing session are STOPPED (no retry mends them); a deadline and a dropped child are a failed try', async () => {
  const stopped: readonly CredsOutcome[] = [
    { kind: 'refused', error: 'The person said no.', hint: 'Ask again.' },
    { kind: 'failed', why: 'cancelled', sentence: 'You cancelled the wait.' },
    { kind: 'failed', why: 'absent', sentence: 'The creds MCP was not found.' },
    { kind: 'failed', why: 'too-old', sentence: 'Update creds.' },
    { kind: 'failed', why: 'too-old-argument', sentence: 'Update creds.' },
    { kind: 'failed', why: 'protocol', sentence: 'creds answered something that is not understood.' },
    { kind: 'ok', body: { opened: true } },
  ];
  for (const outcome of stopped) {
    const answer = await reconnectAttach(port({ creds_open_terminal: outcome }).port, TARGET);
    assert.equal(answer.kind, 'stopped', JSON.stringify(outcome));
    assert.ok(answer.kind === 'stopped' && answer.sentence !== '');
  }
  for (const outcome of [{ kind: 'failed', why: 'deadline', sentence: 'No answer.' }, { kind: 'failed', why: 'closed', sentence: 'The creds MCP ended.' }, { kind: 'failed', why: 'silent', sentence: 'No answer to initialize.' }] as const) {
    assert.deepEqual(await reconnectAttach(port({ creds_open_terminal: outcome }).port, TARGET), { kind: 'failed' }, JSON.stringify(outcome));
  }
  assert.equal((await reconnectAttach(port({}).port, undefined)).kind, 'stopped', 'a session that is gone is not tried again');
  assert.deepEqual((await reconnectAttach(port({}).port, TARGET)).kind, 'opened');
});

// ── Re-review finding 5 (2026-12-12): a late answer is possible: no second terminal meanwhile ────────────────────────────────────────────────────────────────────

test('a session call while an earlier open for the SAME host entry and session may still be answered late is not sent: the person is told, and the reconnect counts a failed try (not stopped)', async () => {
  const stub = port({});
  const lingering: CredsPort = { call: stub.port.call, lingering: (tool, args) => tool === 'creds_open_terminal' && args.entry === 'h-1' && args.session === 'work' };

  const attach = await attachSession(lingering, TARGET, 'attach-only');
  const create = await createSession(lingering, { ...NEW, sessionName: 'work', hostEntryId: 'h-1' });
  const reconnect = await reconnectAttach(lingering, TARGET);
  const other = await attachSession(lingering, { hostEntryId: 'h-1', session: 'other' }, 'attach-only');

  assert.equal(attach.opened, undefined);
  assert.match(attach.sentence, /may still be answered/u);
  assert.equal(create.pending, undefined);
  assert.deepEqual(reconnect, { kind: 'failed' }, 'a wait is a failed try, never a stop');
  assert.equal(other.opened, true, 'another session of the same host is not held');
  assert.equal(stub.sent.length, 1, 'only the other session was sent');
});

const leaf = (over: Partial<SessionLeaf>): SessionLeaf => ({ kind: 'session', id: 'record:h-1/mine', name: 'mine', entryName: '', entryId: '', hostEntryId: 'h-1', hostMissing: false, source: 'coai', vm: 'prod', terminal: 'prod [mine]', saved: { kind: 'claude' }, state: 'not-known', ...over });

const NO_PENDING = { cancel: (): void => undefined };

async function stored(): Promise<{ readonly held: Held; readonly store: SavedRecords; readonly seed: SavedRecord }> {
  const held = new Held();
  const store = new SavedRecords(held);
  const seed: SavedRecord = { hostEntryId: 'h-1', sessionName: 'mine', hostName: 'prod' };
  await store.add(seed);
  held.writes = 0;

  return { held, store, seed };
}

test('remove, a coai record: the record goes and nothing else does: no call to creds, and the sentence says that the tmux session on the host stays', async () => {
  const { held, store } = await stored();

  const result = await removeSession(store, leaf({}), NO_PENDING);

  assert.equal(result.changed, true);
  assert.deepEqual(store.list(), []);
  assert.equal(held.writes, 1);
  assert.match(result.sentence, /tmux session on the host is not touched/u);
});

test('remove, an entry of creds: coai never deletes the entry; nothing changes and the sentence names the entry and says to remove it in creds', async () => {
  const { held, store } = await stored();

  const result = await removeSession(store, leaf({ id: 'session:t-1', source: 'creds', entryName: 'claude one', entryId: 't-1' }), NO_PENDING);

  assert.equal(result.changed, false);
  assert.equal(held.writes, 0);
  assert.equal(store.list().length, 1);
  assert.match(result.sentence, /“claude one”/u);
  assert.match(result.sentence, /in creds/u);
});

test('remove, a session in both: the coai record goes, the entry of creds stays, and the sentence says that the row stays because creds still has the entry', async () => {
  const { store } = await stored();

  const result = await removeSession(store, leaf({ id: 'session:t-1', source: 'both', entryName: 'claude one', entryId: 't-1' }), NO_PENDING);

  assert.equal(result.changed, true);
  assert.deepEqual(store.list(), []);
  assert.match(result.sentence, /creds still has the entry “claude one”/u);
});

test('re-review 8: a session that has no target says why: a host entry that this machine lacks has its own sentence (Remove, or open the host in creds), any other has the one of the tree', () => {
  assert.equal(noTargetSentence(leaf({ hostMissing: true })), HOST_MISSING_SENTENCE);
  assert.equal(noTargetSentence(leaf({ hostMissing: false })), NO_HOST_SENTENCE);
  assert.match(HOST_MISSING_SENTENCE, /not found on this machine/u);
  assert.match(HOST_MISSING_SENTENCE, /Remove/u);
});
