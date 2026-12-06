import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { CredsMcpClient, type CredsArgs } from '../credsMcpClient';
import type { CredsOutcome } from '../credsMcpWire';
import { START_FOLDER_SENTENCE, UPDATE_CREDS_SENTENCE, UPDATE_CREDS_START_SENTENCE } from '../credsSessionContract';
import { SPIKE_FACTS, type CredsSpikeFacts } from '../credsSpikeFacts';
import { attachSession, commandLine, createdId, createRequest, createSession, NO_HOST_SENTENCE, NO_ID_SENTENCE, OPENED_OTHER_SENTENCE, OPENED_SENTENCE, OPENED_STARTS_SENTENCE, reconnectAttach, RESUME_SENTENCE, resumeSession, REUSED_SENTENCE, rowIdOf, type CredsPort } from '../sessionCommands';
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

test('create: the request holds the three checked fields and fixed words, nothing else', () => {
  const request = createRequest({ hostEntryId: 'h-1', sessionName: 'work_1' }, SPIKE_FACTS);
  assert.equal(request.kind, 'request');
  if (request.kind !== 'request') { return; }
  assert.equal(request.command, 'tmux new-session -A -s work_1 claude');
  assert.deepEqual(request.args, { name: 'work_1', kind: 'terminal', folder: 'coai sessions', host: 'h-1', fields: { command: 'tmux new-session -A -s work_1 claude' } });
  const resumed = createRequest({ hostEntryId: 'h-1', sessionName: 'work_1', resumeId: UUID.toUpperCase() }, SPIKE_FACTS);
  assert.equal(resumed.kind === 'request' && resumed.command, `tmux new-session -A -s work_1 claude --resume ${UUID}`, 'the UUID is written in lower case');
  assert.equal(commandLine('a', undefined), 'tmux new-session -A -s a claude');
});

test('create: free text never reaches the command; each field that fails its class is refused before any call', async () => {
  const hostile = ['a b', 'a;rm -rf ~', '$(id)', '`id`', 'a\nb', '-oProxyCommand=x', 'a.b', '', '_x', 'a'.repeat(65), "a'b", 'a"b', 'a|b', 'a&b', 'a>b'];
  for (const name of hostile) {
    assert.equal(createRequest({ hostEntryId: 'h-1', sessionName: name }, SPIKE_FACTS).kind, 'refused', `session name ${JSON.stringify(name)}`);
  }
  for (const host of ['', 'h 1', 'h;1', '../x', "h'1", '-h', 'h'.repeat(65), 'h\n1']) {
    assert.equal(createRequest({ hostEntryId: host, sessionName: 'ok' }, SPIKE_FACTS).kind, 'refused', `host ${JSON.stringify(host)}`);
  }
  for (const id of ['x', `${UUID}; id`, `${UUID} --dangerous`, 'a'.repeat(36), UUID.slice(1), '$(id)']) {
    assert.equal(createRequest({ hostEntryId: 'h-1', sessionName: 'ok', resumeId: id }, SPIKE_FACTS).kind, 'refused', `resume id ${JSON.stringify(id)}`);
  }
  const { port: stub, sent } = port({});
  const result = await createSession(stub, { hostEntryId: 'h-1', sessionName: 'a;b' }, SPIKE_FACTS);
  assert.equal(result.changed, false);
  assert.deepEqual(sent, [], 'no call is made for a refused field');
});

test('create: a refusal of creds is shown with its error and hint and changes nothing; a failure shows the client sentence', async () => {
  const refusal = port({ creds_create: { kind: 'refused', error: 'No folder is open for agents.', hint: 'Turn on "Agents may create entries".' } });
  assert.deepEqual(await createSession(refusal.port, { hostEntryId: 'h-1', sessionName: 'a' }, SPIKE_FACTS), { sentence: 'No folder is open for agents. Turn on "Agents may create entries".', changed: false });
  const failure = port({ creds_create: { kind: 'failed', why: 'deadline', sentence: 'No answer came from creds in 5 minutes.' } });
  assert.deepEqual(await createSession(failure.port, { hostEntryId: 'h-1', sessionName: 'a' }, SPIKE_FACTS), { sentence: 'No answer came from creds in 5 minutes.', changed: false });
  const done = port({ creds_create: { kind: 'ok', body: { id: 'new-1' } } });
  assert.deepEqual(await createSession(done.port, { hostEntryId: 'h-1', sessionName: 'a' }, SPIKE_FACTS), { sentence: 'The session “a” is saved in creds.', changed: true, entryId: 'new-1' });
  assert.equal(createdId({ entry: { id: 'x-2' } }), 'x-2');
  assert.equal(createdId({ id: 'a b' }), undefined);
  assert.equal(createdId('text'), undefined);
});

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

test('the reconnect asks attach-only and nothing else: it never makes a session; no target or a refusal is a failed try', async () => {
  const stub = port({});
  assert.deepEqual(await reconnectAttach(stub.port, { hostEntryId: 'h-1', session: 'work' }), { kind: 'opened', terminal: 'h-1 [work]' });
  assert.deepEqual(stub.sent, [{ tool: 'creds_open_terminal', args: { entry: 'h-1', session: 'work', sessionMode: 'attach-only' } }]);
  const none = port({});
  assert.deepEqual(await reconnectAttach(none.port, undefined), { kind: 'failed' });
  assert.deepEqual(none.sent, [], 'no call without a target');
  const refused = port({ creds_open_terminal: { kind: 'refused', error: 'No.', hint: '' } });
  assert.deepEqual(await reconnectAttach(refused.port, { hostEntryId: 'h-1', session: 'work' }), { kind: 'failed' });
  const old = port({ creds_open_terminal: { kind: 'ok', body: { opened: true } } });
  assert.deepEqual(await reconnectAttach(old.port, { hostEntryId: 'h-1', session: 'work' }), { kind: 'failed' }, 'an old creds opened a plain shell: not an attach');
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
  assert.deepEqual(result, { sentence: RESUME_SENTENCE(UUID), changed: false, opened: true, terminal: 'h-1 [work]', started: true });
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

test('the request reaches the creds MCP as one call with the names of the checked fields only', async (t) => {
  const dir = ownedTemp('session-commands');
  const record = join(dir, 'record.jsonl');
  const client = new CredsMcpClient({ facts: { ...SPIKE_FACTS, road: { target: process.execPath, args: [FAKE, `--record=${record}`] } } });
  t.after(async () => {
    await client.stop();
    reapOurs(existsSync(record) ? readFileSync(record, 'utf8').split('\n').filter((line) => line !== '').map((line) => JSON.parse(line) as Record<string, unknown>) : []);
  });
  const result = await createSession(client, { hostEntryId: 'h-1', sessionName: 'work', resumeId: UUID }, SPIKE_FACTS);
  assert.equal(result.changed, true);
  const calls = readFileSync(record, 'utf8').split('\n').filter((line) => line !== '').map((line) => JSON.parse(line) as { method: string; tool?: string; argumentNames?: string[] }).filter((one) => one.method === 'tools/call');
  assert.deepEqual(calls.map((one) => [one.tool, [...(one.argumentNames ?? [])].sort()]), [['creds_create', ['fields', 'folder', 'host', 'kind', 'name']]]);
});

test('E2S-24 e: the row gate: only an object with a text id is a row; anything a forged command argument can be is not', () => {
  assert.equal(rowIdOf({ id: 'session:e-1' }), 'session:e-1');
  for (const forged of [undefined, null, 'session:e-1', 7, ['session:e-1'], {}, { id: 7 }, { id: undefined }, { id: null }, () => 'x']) {
    assert.equal(rowIdOf(forged), undefined, `a forged argument: ${typeof forged}`);
  }
});

test('E2S-25: the host argument is a union of literal names: "name", "kind", "folder" and "fields" cannot be it', () => {
  // @ts-expect-error a name of another argument of creds_create is not a legal hostArg; this line stops compiling without the union
  const clash: CredsSpikeFacts = { ...SPIKE_FACTS, createShape: { hostArg: 'name', folder: 'coai sessions' } };
  assert.equal(clash.createShape.hostArg, 'name');
  const request = createRequest({ hostEntryId: 'h-1', sessionName: 'work_1' }, { ...SPIKE_FACTS, createShape: { hostArg: 'host', folder: 'coai sessions' } });
  assert.equal(request.kind === 'request' && request.args.name, 'work_1');
});

test('E2S-17: the module shows creds\' words with the notice field "shown" and keeps a fixed title: the title of every sessions notice that carries them is a literal', () => {
  const source = readFileSync(join(process.cwd(), 'shell', 'modules', 'sessions', 'index.ts'), 'utf8');
  assert.ok(!/title:\s*(result\.sentence|message|result\b)/u.test(source), 'no title is built from creds\' text or a sentence of a command');
  for (const code of ['sessions-command-done', 'sessions-command-refused', 'sessions-creds-update', 'sessions-reconnect-gave-up', 'sessions-reconnect-ended']) {
    const at = source.indexOf(`code: '${code}'`);
    assert.ok(at > 0, code);
    const call = source.slice(at, source.indexOf('})', at));
    assert.match(call, /title: '[^'$]+'/u, `${code}: a fixed title`);
    assert.match(call, /shown: /u, `${code}: the words go in \`shown\``);
  }
});
