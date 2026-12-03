import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { CredsMcpClient, type CredsArgs } from '../credsMcpClient';
import type { CredsOutcome } from '../credsMcpWire';
import { SPIKE_FACTS, type CredsSpikeFacts } from '../credsSpikeFacts';
import { attachSession, commandLine, createdId, createRequest, createSession, NO_ID_SENTENCE, OPENED_SENTENCE, resumeSession, rowIdOf, type CredsPort } from '../sessionCommands';
import { ownedTemp } from './ownedTemp';
import { reapOurs } from './reapOurs';

/**
 * The three commands of the saved sessions (epoch 4 E2, story s3, task t1): a request built from three checked fields only, attach through the tool of the spike,
 * resume with the id of the Claude session or the fallback with none. Ports are stubs; one test sends the request through a real client to the fake creds MCP.
 */

const UUID = '123e4567-e89b-12d3-a456-426614174000';
const FAKE = join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs');

interface Sent { readonly tool: string; readonly args: CredsArgs }

/** A port that answers from a script and records what it was sent. */
function port(answers: Readonly<Record<string, CredsOutcome>>): { readonly port: CredsPort; readonly sent: Sent[] } {
  const sent: Sent[] = [];

  return {
    sent,
    port: { call: (tool, args) => { sent.push({ tool, args }); return { result: Promise.resolve(answers[tool] ?? { kind: 'ok', body: { ok: true } }) }; } },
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

test('attach: opens the entry through the tool of the spike, and only that tool', async () => {
  const viaOpen = port({});
  assert.deepEqual(await attachSession(viaOpen.port, 'e-1', SPIKE_FACTS), { sentence: OPENED_SENTENCE, changed: false, opened: true });
  assert.deepEqual(viaOpen.sent, [{ tool: 'creds_open_terminal', args: { entry: 'e-1' } }]);
  const facts: CredsSpikeFacts = { ...SPIKE_FACTS, attachTool: 'creds_run' };
  const viaRun = port({});
  await attachSession(viaRun.port, 'e-1', facts);
  assert.deepEqual(viaRun.sent.map((one) => one.tool), ['creds_run']);
  const bad = port({});
  assert.equal((await attachSession(bad.port, 'e 1; x', SPIKE_FACTS)).opened, undefined);
  assert.deepEqual(bad.sent, []);
  const refused = port({ creds_open_terminal: { kind: 'refused', error: 'You said no.', hint: 'Try again.' } });
  assert.deepEqual(await attachSession(refused.port, 'e-1', SPIKE_FACTS), { sentence: 'You said no. Try again.', changed: false });
});

test('resume with no id read: the saved entry is attached, nothing is created, and the message says that no id was found', async () => {
  const { port: stub, sent } = port({});
  const result = await resumeSession(stub, { hostEntryId: 'h-1', sessionName: 'work', entryId: 'e-1', readId: () => Promise.resolve(undefined) }, SPIKE_FACTS);
  assert.deepEqual(result, { sentence: NO_ID_SENTENCE, changed: false, opened: true });
  assert.deepEqual(sent, [{ tool: 'creds_open_terminal', args: { entry: 'e-1' } }], 'one attach, no creds_create, no resume part anywhere');
  assert.ok(!JSON.stringify(sent).includes('--resume'));
  const broken = port({});
  const second = await resumeSession(broken.port, { hostEntryId: 'h-1', sessionName: 'work', entryId: 'e-1', readId: () => Promise.reject(new Error('ssh failed')) }, SPIKE_FACTS);
  assert.equal(second.sentence, NO_ID_SENTENCE, 'a reader that throws is "no id"');
});

test('resume with a known id: a new entry whose command has --resume <id> is made and opened', async () => {
  const { port: stub, sent } = port({ creds_create: { kind: 'ok', body: { id: 'new-9' } } });
  const result = await resumeSession(stub, { hostEntryId: 'h-1', sessionName: 'work', entryId: 'e-1', readId: () => Promise.resolve(UUID) }, SPIKE_FACTS);
  assert.equal(result.changed, true);
  assert.equal(result.opened, true);
  assert.deepEqual(sent.map((one) => one.tool), ['creds_create', 'creds_open_terminal']);
  assert.deepEqual(sent[1].args, { entry: 'new-9' });
  assert.equal((sent[0].args.fields as { command: string }).command, `tmux new-session -A -s work-resume claude --resume ${UUID}`);
  const unread = port({ creds_create: { kind: 'ok', body: { ok: true } } });
  const second = await resumeSession(unread.port, { hostEntryId: 'h-1', sessionName: 'work', entryId: 'e-1', readId: () => Promise.resolve(UUID) }, SPIKE_FACTS);
  assert.match(second.sentence, /Attach it from the tree after a refresh/u);
  assert.deepEqual(unread.sent.map((one) => one.tool), ['creds_create']);
  const refused = port({ creds_create: { kind: 'refused', error: 'No.', hint: 'Open a folder.' } });
  assert.deepEqual(await resumeSession(refused.port, { hostEntryId: 'h-1', sessionName: 'work', entryId: 'e-1', readId: () => Promise.resolve(UUID) }, SPIKE_FACTS), { sentence: 'No. Open a folder.', changed: false });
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
  for (const code of ['sessions-command-done', 'sessions-command-refused', 'sessions-reconnect-gave-up']) {
    const at = source.indexOf(`code: '${code}'`);
    assert.ok(at > 0, code);
    const call = source.slice(at, source.indexOf('})', at));
    assert.match(call, /title: '[^'$]+'/u, `${code}: a fixed title`);
    assert.match(call, /shown: /u, `${code}: the words go in \`shown\``);
  }
});
