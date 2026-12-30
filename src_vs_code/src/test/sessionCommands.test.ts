import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { type CredsArgs } from '../credsMcpClient';
import type { CredsOutcome } from '../credsMcpWire';
import { START_FOLDER_SENTENCE } from '../credsSessionContract';
import type { SessionTarget } from '../sessionCommands';
import { attachSession, createSession, NO_ID_SENTENCE, OPENED_SENTENCE, reconnectAttach, resumeSession, REUSED_SENTENCE, type CredsPort } from '../sessionCommands';

/**
 * The three commands of the saved sessions (epoch 4 E2, story s3, task t1): a request built from three checked fields only, attach through the tool of the spike,
 * resume with the id of the Claude session or the fallback with none. Ports are stubs; one test sends the request through a real client to the fake creds MCP.
 */

const UUID = '123e4567-e89b-12d3-a456-426614174000';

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
  assert.deepEqual(await attachSession(create.port, { hostEntryId: 'h-1', session: 'work' }, 'create-or-attach'), { sentence: OPENED_SENTENCE, changed: false, opened: true, terminal: 'h-1 [work]', windowPid: 4242 });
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

const SAVED_CLAUDE = { kind: 'claude', folder: '/srv/my app' } as const;
const TARGET = { hostEntryId: 'h-1', session: 'work', saved: SAVED_CLAUDE } as const;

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

// ── Create and remove with the record in coai's own storage (owner decision 2026-12-12, option b) ────────────────────────────────────────────────────────────────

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
