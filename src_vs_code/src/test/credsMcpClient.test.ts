import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, realpathSync, statSync, writeFileSync } from 'node:fs';
import { basename, join } from 'node:path';
import { test, type TestContext } from 'node:test';
import { CredsMcpClient, isAbsoluteTarget, type CredsCall, type CredsClientOptions } from '../credsMcpClient';
import { CredsSession, linesAfter, SPOKEN_VERSIONS, type Clock } from '../credsMcpSession';
import { CONSENT_DEADLINE_MS, failureSentence, outcomeOfToolResult, PLAIN_DEADLINE_MS, readLine, REFUSAL_TEXT_MAX, UNREADABLE_REFUSAL, WAITING_SHOWN_AFTER_MS, type CredsOutcome } from '../credsMcpWire';
import { CREDS_TOOLS, SPIKE_FACTS, type CredsSpikeFacts } from '../credsSpikeFacts';
import { UPDATE_CREDS_SENTENCE } from '../credsSessionContract';
import { REAL_OPS, type TreeOps } from '../processLauncher';
import { ownedTemp } from './ownedTemp';
import { reapOurs } from './reapOurs';

/**
 * The client of the creds MCP, against a REAL child: `fakeCredsMcp.mjs`, a node script that speaks the lines of the creds MCP (epoch 4 E2, s2, t2).
 *
 * <p>The deadlines run on a FAKE clock (a test never waits 30 seconds or 5 minutes), and everything else is real: the child is started as an
 * executable with an argument list, its answers arrive over real pipes, and a call that waits for the person waits on a file that the test
 * creates (the person's answer). Nothing here touches the real creds MCP, a real home or a real data folder.</p>
 */

const FAKE = join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs');

/**
 * The real-time CEILING of a test that starts a child. The deadlines of the client run on a fake clock, so a test whose fix is broken waits on a promise that no
 * clock will ever settle, and `t.after` (which ends the child) runs only when the test has ended. With a ceiling a hang is a FAILED test (node:test cancels it
 * and runs its `t.after`, so the child is ended by pid) and not a job that a CI limit kills. It is a ceiling for a failure, never evidence for a pass: nothing waits for it.
 */
const CEILING_MS = 60_000;

type TestBody = (t: TestContext) => void | Promise<void>;

function childTest(name: string, body: TestBody): void;
function childTest(name: string, options: { readonly skip: boolean | string }, body: TestBody): void;
function childTest(name: string, second: TestBody | { readonly skip: boolean | string }, third?: TestBody): void {
  const options = typeof second === 'function' ? {} : second;
  const body = typeof second === 'function' ? second : third;
  if (body === undefined) {
    throw new Error('childTest needs a body');
  }
  void test(name, { ...options, timeout: CEILING_MS }, body);
}

/** A clock that moves only when the test says so; a timer fires in the order of its time. */
class FakeClock implements Clock {
  private now = 0;
  private nextHandle = 1;
  private readonly timers = new Map<number, { at: number; action: () => void }>();

  public setTimeout = (action: () => void, ms: number): unknown => {
    const handle = this.nextHandle;
    this.nextHandle += 1;
    this.timers.set(handle, { at: this.now + ms, action });

    return handle;
  };

  public clearTimeout = (handle: unknown): void => { this.timers.delete(handle as number); };

  public get pending(): number {
    return this.timers.size;
  }

  public advance(ms: number): void {
    const target = this.now + ms;
    for (;;) {
      const due = [...this.timers.entries()].filter(([, timer]) => timer.at <= target).sort((a, b) => a[1].at - b[1].at)[0];
      if (due === undefined) {
        break;
      }
      this.timers.delete(due[0]);
      this.now = due[1].at;
      due[1].action();
    }
    this.now = target;
  }
}

const b64 = (value: unknown): string => Buffer.from(JSON.stringify(value), 'utf8').toString('base64');

interface Rig {
  readonly client: CredsMcpClient;
  readonly clock: FakeClock;
  readonly record: string;
  readonly release: string;
  /** What the child received, one message per element. */
  readonly received: () => readonly Record<string, unknown>[];
  readonly tools: () => readonly string[];
}

/** A client wired to the fake child with `extra` arguments; it is disposed when the test ends. */
function rig(t: TestContext, extra: readonly string[] = [], facts: Partial<CredsSpikeFacts> = {}, options: Partial<CredsClientOptions> = {}): Rig {
  const dir = ownedTemp('coai-creds-client');
  const record = join(dir, 'record.jsonl');
  const release = join(dir, 'person-answered');
  const road = { target: process.execPath, args: [FAKE, `--record=${record}`, `--hold=${release}`, ...extra] };
  const clock = new FakeClock();
  const client = new CredsMcpClient({ clock, facts: { ...SPIKE_FACTS, road, ...facts }, ...options });
  const received = (): readonly Record<string, unknown>[] => (existsSync(record)
    ? readFileSync(record, 'utf8').split('\n').filter((line) => line !== '').map((line) => JSON.parse(line) as Record<string, unknown>)
    : []);
  // A test whose fix is broken must FAIL, not hang: `childTest` gives it a real-time ceiling, and whatever it started is ended by pid when it is over, so the runner can exit.
  t.after(() => { client.dispose(); reapOurs(received()); });

  return { client, clock, record, release, received, tools: () => received().filter((one) => one.method === 'tools/call').map((one) => String(one.tool)) };
}


/** Waits (real time, short) until `condition` holds; a hang names itself. */
async function until(what: string, condition: () => boolean, ms = 8_000): Promise<void> {
  const end = Date.now() + ms;
  while (!condition()) {
    if (Date.now() > end) {
      throw new Error(`${what}: did not happen within ${ms} ms`);
    }
    await new Promise((resolve) => setTimeout(resolve, 10));
  }
}

const settled = (call: CredsCall): Promise<'pending' | CredsOutcome> => Promise.race([call.result, new Promise<'pending'>((resolve) => setTimeout(() => { resolve('pending'); }, 150))]);

const ENTRIES = [{ id: 'e-1', name: 'prod', kind: 'ssh', folder: 'vms', host: 'prod.example', user: 'deploy', port: 22, dependsOn: [], can: { use: true } }];

childTest('creds_list is answered by the fake child, with the body as creds wrote it and no arguments but the ones given', async (t) => {
  const { client, received } = rig(t, [`--list=${b64(ENTRIES)}`]);

  const outcome = await client.call('creds_list').result;

  assert.deepEqual(outcome, { kind: 'ok', body: ENTRIES });
  assert.deepEqual(received().filter((one) => one.method === 'tools/call'), [{ method: 'tools/call', tool: 'creds_list', argumentNames: [] }]);
  assert.deepEqual(received().map((one) => one.method).filter((method) => method !== 'start'), ['initialize', 'notifications/initialized', 'tools/list', 'tools/call'], 'the handshake of the protocol, then the call');
});

childTest('a body {error, hint} is a refusal: the person sees both texts as creds wrote them, never an empty list or a success', async (t) => {
  const { client } = rig(t, ['--refuse=creds_folders']);

  const outcome = await client.call('creds_folders').result;

  assert.deepEqual(outcome, {
    kind: 'refused',
    error: 'No CredsForDevs window answered.',
    hint: 'Open the folder in VS Code with the CredsForDevs extension installed and unlock the vault.',
  });
});

childTest('a plain call has a deadline of 30 seconds: it ends that call with a sentence, and the client answers the next call', async (t) => {
  const { client, clock, received } = rig(t, ['--hang=creds_list']);

  const call = client.call('creds_list');
  await until('the list call reached the child', () => received().some((one) => one.tool === 'creds_list'));
  clock.advance(PLAIN_DEADLINE_MS - 1);
  assert.equal(await settled(call), 'pending', 'one millisecond before the deadline the call still waits');
  clock.advance(1);
  const outcome = await call.result;

  assert.equal(outcome.kind, 'failed');
  assert.equal(outcome.kind === 'failed' && outcome.why, 'deadline');
  assert.equal(outcome.kind === 'failed' && outcome.sentence, failureSentence('deadline', '30 seconds'));
  const next = await client.call('creds_folders').result;
  assert.deepEqual(next, { kind: 'ok', body: [] }, 'the client is usable after a deadline, and the wedged child was started again');
  assert.equal(received().filter((one) => one.method === 'start').length, 2, 'a child that answered no plain call is started again');
});

childTest('a consent call has 5 minutes, and a list call made while it waits PAST 30 seconds is answered (the calls hold no one another)', async (t) => {
  const { client, clock, release, received } = rig(t, [`--list=${b64(ENTRIES)}`]);

  const create = client.call('creds_create', { folder: 'f-1' });
  assert.equal(create.consent, true);
  await until('the create call reached the child', () => received().some((one) => one.tool === 'creds_create'));
  clock.advance(WAITING_SHOWN_AFTER_MS);
  assert.deepEqual(client.waiting().map((one) => ({ tool: one.tool, phase: one.phase })), [{ tool: 'creds_create', phase: 'consent' }], 'the view can say that creds waits for the person');
  clock.advance(PLAIN_DEADLINE_MS + 1_000);
  assert.equal(await settled(create), 'pending', 'past 30 seconds the consent call still waits');

  const list = await client.call('creds_list').result;
  assert.deepEqual(list, { kind: 'ok', body: ENTRIES }, 'a list call made in that time is answered');
  assert.equal(client.waiting().length, 1, 'the consent call still waits, and the list call is not shown as waiting');
  writeFileSync(release, 'yes');
  const created = await create.result;

  assert.deepEqual(created, { kind: 'ok', body: { ok: true, tool: 'creds_create' } });
  assert.deepEqual(client.waiting(), [], 'the answered call leaves the list of waiting calls');
  assert.equal(received().filter((one) => one.method === 'start').length, 1, 'both calls went through one child');
});

childTest('a consent call that nobody answers ends at 5 minutes, and not before; the child is NOT started again', async (t) => {
  const { client, clock, received } = rig(t);

  const create = client.call('creds_run', { entry: 'e-1' });
  await until('the run call reached the child', () => received().some((one) => one.tool === 'creds_run'));
  clock.advance(CONSENT_DEADLINE_MS - 1);
  assert.equal(await settled(create), 'pending');
  clock.advance(1);
  const outcome = await create.result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'deadline');
  assert.equal(outcome.kind === 'failed' && outcome.sentence, failureSentence('deadline', '5 minutes'));
  assert.deepEqual(client.waiting(), []);
  assert.equal((await client.call('creds_folders').result).kind, 'ok');
  assert.equal(received().filter((one) => one.method === 'start').length, 1, 'a person who did not answer is not a child that is wedged');
});

childTest('a cancel ends that one call with a sentence, tells creds, and the client stays usable', async (t) => {
  const { client, clock, received } = rig(t);

  const create = client.call('creds_exec', { entry: 'e-1' });
  await until('the exec call reached the child', () => received().some((one) => one.tool === 'creds_exec'));
  clock.advance(WAITING_SHOWN_AFTER_MS);
  assert.equal(client.waiting().length, 1);
  client.cancelWaiting();
  const outcome = await create.result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'cancelled');
  assert.deepEqual(client.waiting(), []);
  await until('creds was told of the cancel', () => received().some((one) => one.method === 'notifications/cancelled'));
  assert.equal((await client.call('creds_folders').result).kind, 'ok');
});

childTest('no creds MCP: an unknown road and a road that is not a program both give the sentence that names the cure, not a hang', async (t) => {
  const noRoad = new CredsMcpClient({ clock: new FakeClock(), facts: { ...SPIKE_FACTS, road: undefined } });
  t.after(() => { noRoad.dispose(); });
  const missing = new CredsMcpClient({ clock: new FakeClock(), facts: { ...SPIKE_FACTS, road: { target: join(ownedTemp('coai-creds-client'), 'no-such-program'), args: [] } } });
  t.after(() => { missing.dispose(); });

  for (const outcome of [await noRoad.call('creds_list').result, await missing.call('creds_list').result]) {
    assert.equal(outcome.kind, 'failed');
    assert.equal(outcome.kind === 'failed' && outcome.why, 'absent');
    assert.match(outcome.kind === 'failed' ? outcome.sentence : '', /Install the CredsForDevs extension in VS Code/u);
  }
});

childTest('a cancel of ONE waiting call (the button of its row) ends that call only: the other consent call keeps waiting and is answered later', async (t) => {
  const { client, clock, release, received } = rig(t);
  const first = client.call('creds_exec', { entry: 'e-1' });
  const second = client.call('creds_run', { entry: 'e-1' });
  await until('both calls reached the child', () => received().filter((one) => one.method === 'tools/call').length === 2);
  clock.advance(WAITING_SHOWN_AFTER_MS);
  assert.deepEqual(client.waiting().map((one) => one.id).sort(), [first.id, second.id].sort());

  client.cancelWaiting(first.id);

  const outcome = await first.result;
  assert.equal(outcome.kind === 'failed' && outcome.why, 'cancelled');
  assert.equal(await settled(second), 'pending', 'the call of the other row still waits for the person');
  assert.deepEqual(client.waiting().map((one) => one.id), [second.id], 'its row is still there, with its button');
  writeFileSync(release, 'yes');
  assert.equal((await second.result).kind, 'ok', 'and it is answered when the person answers');
  client.cancelWaiting(999);
  assert.equal((await client.call('creds_folders').result).kind, 'ok', 'a call id that is not waiting is no error');
});

childTest('a creds MCP that exists but may not be run is not said to be missing: the sentence names the failure and no cure of installing', { skip: process.platform === 'win32' }, async (t) => {
  const program = join(ownedTemp('coai-creds-noexec'), 'creds-mcp');
  writeFileSync(program, '#!/bin/sh\n', { mode: 0o644 });
  const client = new CredsMcpClient({ clock: new FakeClock(), facts: { ...SPIKE_FACTS, road: { target: program, args: [] } } });
  t.after(() => { client.dispose(); });

  const outcome = await client.call('creds_list').result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'not-started');
  assert.match(outcome.kind === 'failed' ? outcome.sentence : '', /could not be started.*EACCES/u);
  assert.doesNotMatch(outcome.kind === 'failed' ? outcome.sentence : '', /was not found/u);
});

childTest('a creds MCP that is too old for a tool gives one sentence that names the tool and the update', async (t) => {
  const { client, received } = rig(t, ['--tools=creds_list,creds_folders']);

  const outcome = await client.call('creds_exec', { entry: 'e-1' }).result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'too-old');
  assert.match(outcome.kind === 'failed' ? outcome.sentence : '', /no tool “creds_exec”.*Update the CredsForDevs extension/u);
  assert.equal(received().some((one) => one.tool === 'creds_exec'), false, 'the old creds MCP was not asked for a tool it does not have');
  assert.equal((await client.call('creds_list').result).kind, 'ok', 'its other tools still work');
});

childTest('a creds MCP that answers nothing to initialize gives the silent sentence at 30 seconds, not a spinner', async (t) => {
  const { client, clock, received } = rig(t, ['--silent']);

  const call = client.call('creds_list');
  await until('the child started', () => received().some((one) => one.method === 'initialize'));
  clock.advance(PLAIN_DEADLINE_MS);
  const outcome = await call.result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'silent');
  assert.match(outcome.kind === 'failed' ? outcome.sentence : '', /does not answer/u);
});

childTest('a child that dies in a call ends that call as closed, and the next call starts a new child', async (t) => {
  const { client, received } = rig(t, ['--die-on=creds_exec']);

  const outcome = await client.call('creds_exec', { entry: 'e-1' }).result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'closed');
  assert.equal((await client.call('creds_folders').result).kind, 'ok');
  assert.equal(received().filter((one) => one.method === 'start').length, 2);
});

childTest('a tool that coai does not call is refused with the list of the legal names, and no child is started for it', async (t) => {
  const { client, received } = rig(t);

  const outcome = await client.call('rm -rf /').result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'unknown-tool');
  for (const name of CREDS_TOOLS) {
    assert.match(outcome.kind === 'failed' ? outcome.sentence : '', new RegExp(name, 'u'));
  }
  assert.deepEqual(received(), []);
});

childTest('dispose ends the child process and every call in flight; a later call ends as closed', async (t) => {
  const { client, received } = rig(t);
  const create = client.call('creds_create', { folder: 'f-1' });
  await until('the create call reached the child', () => received().some((one) => one.tool === 'creds_create'));
  const pid = Number(received().find((one) => one.method === 'start')?.pid);

  client.dispose();

  const ended = await create.result;
  assert.equal(ended.kind === 'failed' && ended.why, 'closed');
  await until('the child process ended', () => { try { process.kill(pid, 0); return false; } catch { return true; } });
  assert.equal((await client.call('creds_list').result).kind, 'failed');
  assert.equal(received().filter((one) => one.method === 'start').length, 1, 'a disposed client starts nothing');
});

childTest('when the spike says creds answers no second call while a dialog is open, the client queues: the second call is not sent, and the view can say what it waits for', async (t) => {
  const { client, clock, release, received, tools } = rig(t, ['--serialize'], { serializesCalls: true });

  const create = client.call('creds_create', { folder: 'f-1' });
  await until('the create call reached the child', () => tools().includes('creds_create'));
  const list = client.call('creds_list');
  assert.deepEqual(client.waiting().filter((one) => one.id === list.id).map((one) => one.phase), ['queued']);
  clock.advance(PLAIN_DEADLINE_MS + 1_000);
  assert.equal(await settled(list), 'pending', 'the queued call is not ended by the plain deadline: it has not been sent');
  assert.deepEqual(tools(), ['creds_create'], 'creds is not asked a second call while a dialog is open');
  writeFileSync(release, 'yes');

  assert.equal((await create.result).kind, 'ok');
  assert.equal((await list.result).kind, 'ok');
  assert.deepEqual(tools(), ['creds_create', 'creds_list']);
  assert.equal(received().filter((one) => one.method === 'start').length, 1);
});

childTest('no answer body reaches a log: a marker in the body is not in anything the client writes to the console', async (t) => {
  const marker = 'BODY-MARKER-4F2A';
  const { client } = rig(t, [`--list=${b64([{ id: 'e-1', name: marker }])}`, '--refuse=creds_folders']);
  const written: string[] = [];
  const names = ['log', 'info', 'warn', 'error', 'debug'] as const;
  const saved = names.map((name) => console[name]);
  names.forEach((name) => { console[name] = (...parts: unknown[]) => { written.push(parts.map(String).join(' ')); }; });
  t.after(() => { names.forEach((name, at) => { console[name] = saved[at] as never; }); });

  const list = await client.call('creds_list').result;
  await client.call('creds_folders').result;

  assert.equal(JSON.stringify(list).includes(marker), true, 'the marker is in the answer the caller gets');
  assert.deepEqual(written.filter((line) => line.includes(marker)), []);
});

childTest('the client and its session start a program with an argument list and never a shell: a scan of both files finds no shell, no exec and no child_process', () => {
  const FORBIDDEN = /shell\s*:\s*true|\bexec(?:Sync|File)?\s*\(|child_process/u;
  const sources = ['credsMcpClient.ts', 'credsMcpSession.ts', 'credsMcpWire.ts'].map((name) => [name, readFileSync(join(process.cwd(), 'src', name), 'utf8')] as const);

  assert.deepEqual(sources.filter(([, text]) => FORBIDDEN.test(text)).map(([name]) => name), []);
  assert.equal(FORBIDDEN.test("spawn('x', [], { shell: true })"), true, 'the scan finds a known case');
  assert.equal(FORBIDDEN.test("import { exec } from 'node:child_process'"), true, 'the scan finds a known case');
  assert.match(readFileSync(join(process.cwd(), 'src', 'credsMcpSession.ts'), 'utf8'), /killTree:\s*true/u, 'the child tree is ended with the child');
});

// ---- the security verify of story s2 (E2S-1 to E2S-9) ----

const alive = (pid: number): boolean => { try { process.kill(pid, 0); return true; } catch { return false; } };
const gone = (what: string, pid: number): Promise<void> => until(`${what} (pid ${pid}) ended`, () => !alive(pid));

/**
 * Windows keeps no group that outlives its leader: once the child has exited, `taskkill /t` has no root to walk from and the launcher answers clean (`settleAfterClose` of processClosed.ts; the known limit is in
 * research/module_extension.md). The tests of a descendant that outlives its leader are therefore skipped there, by name and with this reason, not weakened. While the leader lives, the whole tree is ended on Windows too.
 */
const NO_TREE_AFTER_THE_LEADER = process.platform === 'win32' ? 'Windows cannot find the descendants of a process that has exited (research/module_extension.md)' : false;

/** The pids that the fake child recorded: itself and, with `--grandchild`, its own child. */
function tree(received: () => readonly Record<string, unknown>[]): { readonly child: number; readonly grandchild: number } {
  return { child: Number(received().find((one) => one.method === 'start')?.pid), grandchild: Number(received().find((one) => one.method === 'grandchild')?.pid) };
}

childTest('E2S-1: dispose ends the WHOLE tree: the child and the child that it started', async (t) => {
  const { client, received } = rig(t, ['--grandchild']);
  await client.call('creds_list').result;
  const { child, grandchild } = tree(received);
  assert.ok(Number.isInteger(grandchild) && alive(grandchild), 'the grandchild is running before the dispose');

  client.dispose();

  await gone('the child', child);
  await gone('the grandchild', grandchild);
});

childTest('E2S-1: the wedge kill after the plain deadline ends the whole tree, and the next call starts a new child', async (t) => {
  const { client, clock, received } = rig(t, ['--grandchild', '--hang=creds_list']);
  const call = client.call('creds_list');
  await until('the list call reached the child', () => received().some((one) => one.tool === 'creds_list'));
  const { child, grandchild } = tree(received);

  clock.advance(PLAIN_DEADLINE_MS);
  await call.result;

  await gone('the child', child);
  await gone('the grandchild', grandchild);
  assert.equal((await client.call('creds_folders').result).kind, 'ok');
  assert.equal(received().filter((one) => one.method === 'start').length, 2);
});

childTest('E2S-1: a child that ignores SIGTERM is ended by SIGKILL after the grace, with its child', async (t) => {
  const { client, received } = rig(t, ['--grandchild', '--ignore-term']);
  await client.call('creds_list').result;
  await until('the grandchild is ready', () => received().some((one) => one.method === 'grandchild-ready'));
  const { child, grandchild } = tree(received);

  client.dispose();

  if (process.platform !== 'win32') {
    await new Promise((resolve) => setTimeout(resolve, 100));
    assert.equal(alive(child) && alive(grandchild), true, 'SIGTERM alone does not end them: they ignore it');
  }
  await gone('the child', child);
  await gone('the grandchild', grandchild);
});

childTest('E2S-1: a killed session is not ended until its child has really exited, and it takes no request meanwhile', async (t) => {
  const dir = ownedTemp('coai-creds-session');
  const record = join(dir, 'record.jsonl');
  const session = new CredsSession({ target: process.execPath, args: [FAKE, '--ignore-term', `--record=${record}`] }, new FakeClock(), { envNames: SPIKE_FACTS.envNames });
  const recorded = (): readonly Record<string, unknown>[] => (existsSync(record) ? readFileSync(record, 'utf8').split('\n').filter((line) => line !== '').map((line) => JSON.parse(line) as Record<string, unknown>) : []);
  t.after(() => { session.kill(); reapOurs(recorded()); });
  await until('the child started', () => existsSync(record));

  session.kill();

  assert.equal(session.isEnded, false, 'the child is still running: it ignores SIGTERM');
  assert.equal(session.isUnusable, true);
  assert.equal((await session.request('tools/list', {}, 1_000).reply).kind, 'closed', 'a killed session takes no request');
  await until('the child exited', () => session.isEnded);
});

childTest('E2S-2: a plain call that is not answered while a consent call waits does NOT kill the child; the consent call keeps its 5 minutes', async (t) => {
  const { client, clock, release, received, tools } = rig(t, ['--serialize']);
  const create = client.call('creds_create', { folder: 'f-1' });
  await until('the create call reached the child', () => tools().includes('creds_create'));
  const list = client.call('creds_list');
  await until('the list call reached the child', () => tools().includes('creds_list'));

  clock.advance(PLAIN_DEADLINE_MS + 1_000);
  const listOutcome = await list.result;

  assert.equal(listOutcome.kind === 'failed' && listOutcome.why, 'deadline', 'the plain call ends at its own deadline');
  assert.equal(await settled(create), 'pending', 'the consent call is still waiting for the person: the child was not killed under it');
  writeFileSync(release, 'yes');
  assert.equal((await create.result).kind, 'ok');
  assert.equal(received().filter((one) => one.method === 'start').length, 1);
});

childTest('E2S-3: the child gets only the allow-listed names of the environment: a planted name is not there, and a name of the list is', async (t) => {
  process.env['COAI_PLANTED_SECRET_NAME_9Z'] = 'not-a-real-secret';
  t.after(() => { delete process.env['COAI_PLANTED_SECRET_NAME_9Z']; });
  const { client, received } = rig(t);

  await client.call('creds_list').result;

  const names = ((received().find((one) => one.method === 'start')?.env ?? []) as string[]).map((name) => name.toLowerCase());
  assert.equal(names.includes('coai_planted_secret_name_9z'), false);
  assert.equal(names.includes('path'), true, 'the names of the list are passed');
  if (process.platform !== 'win32') {
    // Windows adds names of its own to a child's environment (HOMEDRIVE, SYSTEMDRIVE and the like); elsewhere the list is the whole of it.
    // Node itself puts NODE_V8_COVERAGE into the environment of every child when the run is under a coverage tool (the CI scan runs these tests through c8): the name is the harness's, not the client's.
    const allowed = [...SPIKE_FACTS.envNames.map((name) => name.toLowerCase()), 'node_v8_coverage'];
    assert.deepEqual(names.filter((name) => !allowed.includes(name)), [], 'nothing outside the list');
  }
});

childTest('E2S-4: a road whose target is not an absolute path starts nothing and says the creds MCP was not found; the child runs in the temp folder', async (t) => {
  const bare = rig(t, [], { road: { target: 'node', args: [FAKE] } });
  const outcome = await bare.client.call('creds_list').result;
  assert.equal(outcome.kind === 'failed' && outcome.why, 'absent');
  assert.deepEqual(bare.received(), []);
  assert.deepEqual([['/usr/bin/x', 'linux', true], ['x', 'linux', false], ['./x', 'linux', false], ['C:\\x\\y.exe', 'win32', true], ['C:/x/y.exe', 'win32', true], ['\\\\host\\share\\y.exe', 'win32', true], ['\\x.exe', 'win32', false], ['x.exe', 'win32', false]]
    .filter(([target, platform, expected]) => isAbsoluteTarget(target as string, platform as NodeJS.Platform) !== expected), []);

  const { client, received } = rig(t);
  await client.call('creds_list').result;
  const cwd = realpathSync(String(received().find((one) => one.method === 'start')?.cwd));
  assert.notEqual(cwd, realpathSync(process.cwd()), 'the working directory is not the one of the editor host (the opened workspace)');
  assert.match(basename(cwd), /^coai-creds-/u, 'a folder of its own, not the shared temp folder itself');
  if (process.platform !== 'win32') {
    assert.equal(statSync(cwd).mode & 0o777, 0o700, 'private to this user');
  }
  client.dispose();
  await until('the folder is removed when the child has exited', () => !existsSync(cwd));
});

childTest('E2S-7: an argument full of shell characters reaches the child as ONE element, byte for byte, and nothing is executed', async (t) => {
  const pwn = join(ownedTemp('coai-creds-argv'), 'pwned');
  const hostile = `--note=$(touch ${pwn}); echo a | b & "q" 'r' \`x\` > ${pwn}`;
  const { client, received } = rig(t, [hostile]);

  await client.call('creds_list').result;

  const argv = (received().find((one) => one.method === 'start')?.argv ?? []) as string[];
  assert.equal(argv.filter((one) => one === hostile).length, 1);
  assert.equal(existsSync(pwn), false, 'no shell ran the text');
});

childTest('E2S-9: an answer line that never ends ends the child, and the call as an answer that cannot be read', async (t) => {
  const { client, received } = rig(t, ['--overflow=creds_list']);

  const outcome = await Promise.race([client.call('creds_list').result, new Promise<'no answer'>((resolve) => setTimeout(() => { resolve('no answer'); }, 5_000))]);

  assert.notEqual(outcome, 'no answer', 'the call was never ended: the endless line was kept for ever');
  assert.equal(outcome !== 'no answer' && outcome.kind === 'failed' && outcome.why, 'protocol');
  await gone('the child', tree(received).child);
});

childTest('E2S-9b: a line that is finished by a chunk of spaces is measured as a whole: 1,048,580 characters end the child, as one that never ends does', async (t) => {
  const { client, received } = rig(t, ['--padded=creds_list']);

  const outcome = await Promise.race([client.call('creds_list').result, new Promise<'no answer'>((resolve) => setTimeout(() => { resolve('no answer'); }, 5_000))]);

  assert.notEqual(outcome, 'no answer');
  assert.equal(outcome !== 'no answer' && outcome.kind, 'failed', 'a line over the limit is not an answer, even when the JSON in it is valid');
  assert.equal(outcome !== 'no answer' && outcome.kind === 'failed' && outcome.why, 'protocol');
  await gone('the child', tree(received).child);
});

childTest('E2S-13b: stop() answers only when the tree is gone, also when the child itself has exited and left a descendant that runs', { skip: NO_TREE_AFTER_THE_LEADER }, async (t) => {
  const { client, received } = rig(t, ['--grandchild', '--die-on=creds_list', `--folders=${b64([])}`]);
  await client.call('creds_folders').result;
  await until('the grandchild is ready', () => received().some((one) => one.method === 'grandchild-ready'));
  const { child, grandchild } = tree(received);

  const outcome = await client.call('creds_list').result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'closed', 'the child exited in the call');
  await gone('the child', child);
  assert.ok(alive(grandchild), 'the descendant outlives the child that started it: this is the case of the test');
  await client.stop();
  assert.equal(alive(grandchild), false, 'the descendant ended before stop() answered');
});

childTest('E2S-13d: a child that died in a call and left a descendant is not forgotten when the next call starts a new child: stop() answers only when that old tree is gone too', { skip: NO_TREE_AFTER_THE_LEADER }, async (t) => {
  const { client, received } = rig(t, ['--grandchild', '--die-on=creds_list', `--folders=${b64([])}`]);
  await client.call('creds_folders').result;
  await until('the grandchild is ready', () => received().some((one) => one.method === 'grandchild-ready'));
  const { child, grandchild } = tree(received);
  assert.equal((await client.call('creds_list').result).kind, 'failed', 'the first child exited in the call');
  await gone('the first child', child);

  assert.equal((await client.call('creds_folders').result).kind, 'ok', 'the next call started a new child');
  await client.stop();

  assert.equal(alive(grandchild), false, 'the descendant of the child that was replaced ended too');
  await new Promise((resolve) => { setImmediate(resolve); });
  assert.equal(client.stopping, 0, 'a session whose stop has finished is not kept: the list stays bounded');
});

childTest('E2S-13c: stop() also waits for a child that was let go of earlier (an initialize that timed out): its tree is gone when stop() answers', async (t) => {
  const { client, clock, received } = rig(t, ['--silent', '--grandchild', '--ignore-term']);
  const call = client.call('creds_list');
  await until('the child is started', () => received().some((one) => one.method === 'grandchild-ready'));
  const { child, grandchild } = tree(received);

  clock.advance(30_000);
  const outcome = await call.result;
  assert.equal(outcome.kind === 'failed' && outcome.why, 'silent', 'the handshake timed out and the child was let go of');
  await client.stop();

  assert.equal(alive(child), false, 'the child that was let go of ended before stop() answered');
  assert.equal(alive(grandchild), false, 'its descendant ended before stop() answered');
});

childTest('E2S-13: stop() answers only when the tree is gone: a child that ignores SIGTERM has had SIGKILL by then, with no timer left to do it', async (t) => {
  const { client, received } = rig(t, ['--grandchild', '--ignore-term']);
  await client.call('creds_list').result;
  await until('the grandchild is ready', () => received().some((one) => one.method === 'grandchild-ready'));
  const { child, grandchild } = tree(received);
  const started = performance.now();

  await client.stop();

  if (process.platform !== 'win32') {
    assert.ok(performance.now() - started >= 1_000, 'stop() waited out the grace of the launcher: both ignore SIGTERM');
  }
  assert.equal(alive(child), false, 'the child ended before stop() answered');
  assert.equal(alive(grandchild), false, 'the grandchild ended before stop() answered');
  assert.equal((await client.call('creds_list').result).kind, 'failed', 'a stopped client starts nothing');
});

childTest('E2S-25: an object is sent only as the "fields" of creds_create; under any other key or tool the call ends as protocol and nothing is sent', async (t) => {
  const { client, tools, release } = rig(t, []);
  writeFileSync(release, 'x'); // the person has answered every dialog already: the one valid creds_create below must not wait for a click
  const nested = { command: 'x' };
  const wrong = [
    client.call('creds_exec', { entry: 'h1', command: 'echo', fields: nested }),
    client.call('creds_exec', { entry: nested as never, command: 'echo' }),
    client.call('creds_create', { name: nested as never, kind: 'terminal', fields: nested }),
    client.call('creds_create', { name: 'n', kind: 'terminal', folder: nested as never }),
    client.call('creds_create', { name: 'n', kind: 'terminal', fields: null as never }),
    client.call('creds_create', { name: 'n', kind: 'terminal', fields: ['x'] as never }),
  ];
  for (const call of wrong) {
    const outcome = await call.result;
    assert.equal(outcome.kind === 'failed' && outcome.why, 'protocol');
  }
  assert.deepEqual(tools(), [], 'nothing reached the child');
  const right = await client.call('creds_create', { name: 'n', kind: 'terminal', host: 'h1', fields: nested }).result;
  assert.equal(right.kind, 'ok');
  assert.deepEqual(tools(), ['creds_create']);
});

childTest('E2S-17: a refusal whose error is not text, or a JSON body marked as an error, never becomes the text of the whole answer; a long text is cut', () => {
  const result = (body: unknown, isError = false): unknown => ({ isError, content: [{ type: 'text', text: JSON.stringify(body) }] });
  const secret = 'PRIVATE-ANSWER-WORDS';
  for (const outcome of [outcomeOfToolResult(result({ error: { secret }, hint: 1 })), outcomeOfToolResult(result({ items: [secret] }, true)), outcomeOfToolResult(result({ error: null, secret }))]) {
    assert.deepEqual(outcome, { kind: 'refused', error: UNREADABLE_REFUSAL, hint: '' });
  }
  const long = outcomeOfToolResult({ isError: true, content: [{ type: 'text', text: 'w'.repeat(5_000) }] });
  assert.equal(long.kind === 'refused' && long.error.length, REFUSAL_TEXT_MAX + 1);
  const plain = outcomeOfToolResult(result({ error: 'No window.', hint: 'Open one.' }));
  assert.deepEqual(plain, { kind: 'refused', error: 'No window.', hint: 'Open one.' });
});

childTest('E2 s2 t2: a creds whose creds_open_terminal does not list `session` ends a session call BEFORE it is sent, with the "update creds" sentence; a call without a session still goes', async (t) => {
  const { client, received, release } = rig(t, ['--old-creds']);
  writeFileSync(release, '');

  const refused = await client.call('creds_open_terminal', { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach' }).result;

  assert.equal(refused.kind === 'failed' && refused.why, 'too-old-argument');
  assert.equal(refused.kind === 'failed' && refused.sentence, UPDATE_CREDS_SENTENCE);
  assert.equal(received().some((one) => one.tool === 'creds_open_terminal'), false, 'nothing was sent, so no consent dialog was raised for a call that cannot work');

  const plain = await client.call('creds_open_terminal', { entry: 'e-1' }).result;
  assert.deepEqual(plain, { kind: 'ok', body: { opened: true } }, 'the old creds still opens its plain terminal for a call with no session');
});

childTest('E2 s2 t2: a creds that lists `session` receives the three arguments and answers the shape of the contract; the list of the tool is read from tools/list', async (t) => {
  const { client, received, release } = rig(t);
  writeFileSync(release, '');

  const outcome = await client.call('creds_open_terminal', { entry: 'e-1', session: 'work', sessionMode: 'attach-only' }).result;

  assert.deepEqual(outcome, { kind: 'ok', body: { opened: true, session: 'work', sessionMode: 'attach-only', reused: false, terminal: 'e-1 [work]', window: { pid: 4242, remote: 'wsl' } } });
  const call = received().find((one) => one.tool === 'creds_open_terminal');
  assert.deepEqual(call?.argumentNames, ['entry', 'session', 'sessionMode']);
});

const START_ARG = { program: 'claude', resume: '123e4567-e89b-12d3-a456-426614174000', folder: '/home/dev/work' } as const;

childTest('E2 s2 t2 start: an object is an argument of creds_open_terminal under `start` only; under any other key or tool it is not sent', async (t) => {
  const { client, tools, release } = rig(t);
  writeFileSync(release, '');
  const wrong = [
    client.call('creds_open_terminal', { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach', other: START_ARG }),
    client.call('creds_open_terminal', { entry: 'e-1', session: 'work', start: null as never }),
    client.call('creds_open_terminal', { entry: 'e-1', session: 'work', start: ['claude'] as never }),
    client.call('creds_exec', { entry: 'h1', command: 'echo', start: START_ARG }),
  ];
  for (const call of wrong) {
    const outcome = await call.result;
    assert.equal(outcome.kind === 'failed' && outcome.why, 'protocol');
  }
  assert.deepEqual(tools(), [], 'nothing reached the child');

  const right = await client.call('creds_open_terminal', { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach', start: START_ARG }).result;
  assert.equal(right.kind, 'ok');
  assert.deepEqual(tools(), ['creds_open_terminal']);
});

childTest('E2 s2 t2 start: the start reaches the child as one object, and a creds that knows it echoes it', async (t) => {
  const { client, received, release } = rig(t);
  writeFileSync(release, '');

  const outcome = await client.call('creds_open_terminal', { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach', start: START_ARG }).result;

  assert.equal(outcome.kind === 'ok' && JSON.stringify((outcome.body as { start?: unknown }).start), JSON.stringify(START_ARG));
  assert.deepEqual(received().find((one) => one.tool === 'creds_open_terminal')?.argumentNames, ['entry', 'session', 'sessionMode', 'start']);
});

childTest('E2 s2 t2 start: a creds that lists `session` and not `start` ends a call with a start BEFORE it is sent; a session call with no start still goes', async (t) => {
  const { client, received, release } = rig(t, ['--no-start']);
  writeFileSync(release, '');

  const refused = await client.call('creds_open_terminal', { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach', start: START_ARG }).result;

  assert.equal(refused.kind === 'failed' && refused.why, 'too-old-argument');
  assert.equal(refused.kind === 'failed' && refused.sentence, UPDATE_CREDS_SENTENCE);
  assert.equal(received().some((one) => one.tool === 'creds_open_terminal'), false, 'nothing was sent');
  const plain = await client.call('creds_open_terminal', { entry: 'e-1', session: 'work', sessionMode: 'attach-only' }).result;
  assert.equal(plain.kind, 'ok');
});

// ── Code gate finding 7 (2026-12-12): a session open is sent only when tools/list declares every argument it carries ──────────────────────────────────────────

const SESSION_CALL = { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach', start: START_ARG } as const;

for (const [name, flag] of [['a tool with no inputSchema', '--no-schema'], ['an inputSchema with no properties', '--no-properties'], ['a tools/list that fails', '--list-fails']] as const) {
  childTest(`code gate 7: with ${name} a session open is ended as "update creds" BEFORE it is sent (fail closed), and a plain open still goes`, async (t) => {
    const { client, received, release } = rig(t, [flag]);
    writeFileSync(release, '');

    const refused = await client.call('creds_open_terminal', SESSION_CALL).result;

    assert.equal(refused.kind === 'failed' && refused.why, 'too-old-argument');
    assert.equal(refused.kind === 'failed' && refused.sentence, UPDATE_CREDS_SENTENCE);
    assert.equal(received().some((one) => one.tool === 'creds_open_terminal'), false, 'nothing was sent, so no consent dialog was raised');
    const plain = await client.call('creds_open_terminal', { entry: 'e-1' }).result;
    assert.equal(plain.kind, 'ok', 'a call that carries no session argument is not judged by the list');
  });
}

// ── Re-review finding 3 (2026-12-12): a child that exits with calls in flight ─────────────────────────────────────────────────────────────────────────────────

childTest('re-review 3: when the child exits, EVERY call in flight ends as closed at once (a consent call that waits for the person too), the handle is cleared, and the next call starts a new child that is initialized again', async (t) => {
  const { client, received } = rig(t, ['--die-on=creds_exec']);

  const waiting = client.call('creds_run', { entry: 'e-1' });
  await until('the run call reached the child', () => received().some((one) => one.tool === 'creds_run'));
  const dying = client.call('creds_exec', { entry: 'e-1' });
  const outcomes = await Promise.all([waiting.result, dying.result]);

  assert.deepEqual(outcomes.map((one) => one.kind === 'failed' && one.why), ['closed', 'closed'], 'both calls ended, none hangs for its five minutes');
  assert.deepEqual(client.waiting(), [], 'nothing is left waiting');
  assert.equal((await client.call('creds_folders').result).kind, 'ok', 'the next call is answered by a new child');
  assert.equal(received().filter((one) => one.method === 'start').length, 2, 'a new child was started');
  assert.equal(received().filter((one) => one.method === 'initialize').length, 2, 'and initialized again, not used as it was');
});

childTest('E2 s3 t3: --die-first ends the child on the first two calls of a tool only (counted over every child), so a retry after two failures meets a child that answers', async (t) => {
  const counter = join(ownedTemp('coai-creds-client'), 'die-count');
  const { client, release } = rig(t, ['--die-on=creds_open_terminal', '--die-first=2', `--die-count=${counter}`]);
  writeFileSync(release, '');

  const kinds: string[] = [];
  for (let at = 0; at < 3; at += 1) {
    const outcome = await client.call('creds_open_terminal', { entry: 'e-1', session: 'work', sessionMode: 'attach-only' }).result;
    kinds.push(outcome.kind === 'failed' ? outcome.why : outcome.kind);
  }

  assert.deepEqual(kinds, ['closed', 'closed', 'ok'], 'two failures a retry may mend, then an answer');
});

// ── Re-review finding 5 (2026-12-12): a cancel or a deadline in coai does not cancel the dialog in creds ─────────────────────────────────────────────────────────

const OPEN = { entry: 'e-1', session: 'work', sessionMode: 'create-or-attach' } as const;

interface Late { readonly tool: string; readonly args: Record<string, unknown>; readonly outcome: CredsOutcome }

function lateOf(client: CredsMcpClient): Late[] {
  const late: Late[] = [];
  client.onLate((one) => { late.push(one); });

  return late;
}

childTest('re-review 5: after a LOCAL cancel the call is still possible: lingering() says so for that host entry and session only, and an answer that comes later is announced with its outcome', async (t) => {
  const { client, clock, release, received } = rig(t);
  const late = lateOf(client);

  const call = client.call('creds_open_terminal', OPEN);
  await until('the open call reached the child', () => received().some((one) => one.tool === 'creds_open_terminal'));
  clock.advance(WAITING_SHOWN_AFTER_MS);
  call.cancel();
  const outcome = await call.result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'cancelled');
  assert.equal(client.lingering('creds_open_terminal', OPEN), true, 'a late "opened" is still possible');
  assert.equal(client.lingering('creds_open_terminal', { ...OPEN, session: 'other' }), false, 'another session of the host is free');
  assert.equal(client.lingering('creds_open_terminal', { ...OPEN, entry: 'e-2' }), false, 'another host entry is free');
  assert.equal(client.lingering('creds_list', {}), false);
  writeFileSync(release, 'yes');
  await until('the late answer was announced', () => late.length === 1);

  assert.equal(late[0].tool, 'creds_open_terminal');
  assert.deepEqual(late[0].args, OPEN);
  assert.equal(late[0].outcome.kind, 'ok');
  assert.equal(client.lingering('creds_open_terminal', OPEN), false, 'answered: no longer possible');
});

childTest('re-review round 2, finding 6: the deadline of coai leaves the call possible, and the guard of the same session has NO time cut-off: it holds a day later, until creds answers (the late answer is announced, the guard ends) or the child ends', async (t) => {
  const { client, clock, release, received } = rig(t);
  const late = lateOf(client);

  const call = client.call('creds_open_terminal', OPEN);
  await until('the open call reached the child', () => received().some((one) => one.tool === 'creds_open_terminal'));
  clock.advance(CONSENT_DEADLINE_MS);
  const outcome = await call.result;

  assert.equal(outcome.kind === 'failed' && outcome.why, 'deadline');
  assert.equal(client.lingering('creds_open_terminal', OPEN), true);
  clock.advance(24 * 60 * 60_000);
  assert.equal(client.lingering('creds_open_terminal', OPEN), true, 'a time cut-off ended the guard while the dialog may still be open');
  assert.equal(late.length, 0, 'nothing came yet');
  writeFileSync(release, 'yes');
  await until('the late answer was announced', () => late.length === 1);

  assert.equal(late[0].outcome.kind, 'ok');
  assert.equal(client.lingering('creds_open_terminal', OPEN), false, 'answered: no longer possible');
});

childTest('re-review round 2, finding 6: when the child ends, the guard of a call that was given up ends with it and nothing is announced as opened', async (t) => {
  const { client, clock, received } = rig(t);
  const late = lateOf(client);
  const call = client.call('creds_open_terminal', OPEN);
  await until('the open call reached the child', () => received().some((one) => one.tool === 'creds_open_terminal'));
  clock.advance(CONSENT_DEADLINE_MS);
  await call.result;
  assert.equal(client.lingering('creds_open_terminal', OPEN), true);

  await client.stop();

  assert.equal(client.lingering('creds_open_terminal', OPEN), false);
  assert.ok(late.every((one) => one.outcome.kind !== 'ok'));
});

childTest('re-review 5: a call that was answered in time is never lingering; dispose ends every lingering call with nothing announced as opened', async (t) => {
  const answered = rig(t);
  writeFileSync(answered.release, 'yes');

  await answered.client.call('creds_open_terminal', OPEN).result;
  assert.equal(answered.client.lingering('creds_open_terminal', OPEN), false);

  const held = rig(t);
  const heldLate = lateOf(held.client);
  const call = held.client.call('creds_open_terminal', OPEN);
  await until('reached', () => held.received().some((one) => one.tool === 'creds_open_terminal'));
  call.cancel();
  await call.result;
  assert.equal(held.client.lingering('creds_open_terminal', OPEN), true);
  held.client.dispose();

  assert.equal(held.client.lingering('creds_open_terminal', OPEN), false);
  assert.ok(heldLate.every((one) => one.outcome.kind !== 'ok'));
});

childTest('E2S-9c: the line measure takes a chunk of any number of lines (no argument spread, no split): the longest line and the open tail are right', () => {
  const many = '\n'.repeat(400_000);

  assert.deepEqual(linesAfter(5, many), { longest: 5, tail: 0 }, 'four hundred thousand empty lines');
  assert.deepEqual(linesAfter(0, 'ab\ncdef\ng'), { longest: 4, tail: 1 });
  assert.deepEqual(linesAfter(3, 'xy'), { longest: 5, tail: 5 }, 'no newline: the open line grows');
  assert.deepEqual(linesAfter(3, 'xy\n'), { longest: 5, tail: 0 }, 'a newline closes it and it still counts with what came before');
  assert.deepEqual(linesAfter(0, ''), { longest: 0, tail: 0 });
});

// ── Review WIRE (2026-12-15): findings of the third round on the wire of the creds client ────────────────────────────────────────────────────────────────────────

childTest('WIRE-8: a line that is not a JSON-RPC 2.0 message (no `jsonrpc`, or another version) answers nothing: the call is settled by the 2.0 answer for the same id that follows it', async (t) => {
  const { client } = rig(t, [`--list=${b64(ENTRIES)}`, '--unversioned=creds_list']);

  const outcome = await client.call('creds_list').result;

  assert.deepEqual(outcome, { kind: 'ok', body: ENTRIES }, 'the answer of the call is the 2.0 one, not the object that carried no version');
});

test('WIRE-8: a request of the server needs the version too; the same lines with `jsonrpc: "2.0"` are read (the positive control)', () => {
  const lines = [{ id: 1, method: 'roots/list' }, { jsonrpc: '1.0', id: 1, method: 'roots/list' }, { id: 1, result: {} }, { jsonrpc: '2', id: 1, error: { code: -1, message: 'x' } }];
  assert.deepEqual(lines.map((line) => readLine(JSON.stringify(line)).kind), ['ignored', 'ignored', 'ignored', 'ignored']);
  assert.deepEqual([{ jsonrpc: '2.0', id: 1, method: 'roots/list' }, { jsonrpc: '2.0', id: 1, result: {} }, { jsonrpc: '2.0', id: 1, error: { code: -1, message: 'x' } }].map((line) => readLine(JSON.stringify(line)).kind), ['request', 'result', 'error']);
});

/** Runs `action` with the temp folder of this process pointed at `folder` (the three names that the temp-folder lookup of node reads), and puts them back. */
async function withTempFolderAt<T>(folder: string, action: () => Promise<T>): Promise<T> {
  const names = ['TMPDIR', 'TEMP', 'TMP'] as const;
  const saved = names.map((name) => process.env[name]);
  names.forEach((name) => { process.env[name] = folder; });
  try {
    return await action();
  } finally {
    names.forEach((name, at) => {
      const value = saved[at];
      if (value === undefined) { delete process.env[name]; } else { process.env[name] = value; }
    });
  }
}

childTest('WIRE-3: a start that fails before any child exists (the private folder cannot be made) is not remembered: the next call starts again and is answered', async (t) => {
  const { client, received } = rig(t);
  const missing = join(ownedTemp('coai-creds-client'), 'no-such-folder');
  assert.equal(existsSync(missing), false, 'the folder that the temp name points at does not exist');

  const failed = await withTempFolderAt(missing, () => client.call('creds_list').result);

  assert.equal(failed.kind === 'failed' && failed.why, 'protocol', 'the call that met the failure ends with a sentence');
  assert.deepEqual(received(), [], 'no child was started');
  const retry = await client.call('creds_list').result;
  assert.deepEqual(retry, { kind: 'ok', body: [] }, 'the folder is back: the failure of the first start was not kept');
  assert.equal(received().filter((one) => one.method === 'start').length, 1);
});

childTest('WIRE-1: a second stop() while the first is still ending the tree answers only when that tree is gone too (one shared shutdown, not one per caller)', async (t) => {
  const { client, received } = rig(t, ['--grandchild', '--ignore-term']);
  await client.call('creds_list').result;
  await until('the grandchild is ready', () => received().some((one) => one.method === 'grandchild-ready'));
  const { child, grandchild } = tree(received);

  const first = client.stop();
  const second = client.stop();
  await second;

  assert.equal(alive(child), false, 'the child ended before the SECOND stop() answered: they ignore SIGTERM, so SIGKILL had to come first');
  assert.equal(alive(grandchild), false, 'the grandchild ended before the second stop() answered');
  await first;
});

childTest('WIRE-1: stop() after dispose() answers only when the tree dispose() started to end is gone', async (t) => {
  const { client, received } = rig(t, ['--grandchild', '--ignore-term']);
  await client.call('creds_list').result;
  await until('the grandchild is ready', () => received().some((one) => one.method === 'grandchild-ready'));
  const { child, grandchild } = tree(received);

  client.dispose();
  await client.stop();

  assert.equal(alive(child) || alive(grandchild), false, 'dispose() is the same shutdown: the stop() that follows it waits for it');
});

childTest('WIRE-1: dispose() also ends a descendant of a child whose leader has already exited (the leader that is gone is not the end of its tree)', { skip: NO_TREE_AFTER_THE_LEADER }, async (t) => {
  const { client, received } = rig(t, ['--grandchild', '--die-on=creds_list', `--folders=${b64([])}`]);
  await client.call('creds_folders').result;
  await until('the grandchild is ready', () => received().some((one) => one.method === 'grandchild-ready'));
  const { child, grandchild } = tree(received);
  assert.equal((await client.call('creds_list').result).kind, 'failed', 'the child exited in the call');
  await gone('the child', child);
  assert.ok(alive(grandchild), 'the descendant outlives the child that started it: this is the case of the test');

  client.dispose();
  await client.stop();

  assert.equal(alive(grandchild), false, 'dispose() started the end of the tree although the leader was gone, and stop() waited for it');
});

childTest('WIRE-2: the guard of the same session is already there when the waiting list tells that the cancelled call has left it', async (t) => {
  const { client, clock, received } = rig(t);
  const call = client.call('creds_open_terminal', OPEN);
  await until('the open call reached the child', () => received().some((one) => one.tool === 'creds_open_terminal'));
  clock.advance(WAITING_SHOWN_AFTER_MS);
  assert.equal(client.waiting().length, 1, 'the row is shown');
  const seen: boolean[] = [];
  client.onWaiting(() => { if (client.waiting().length === 0) { seen.push(client.lingering('creds_open_terminal', OPEN)); } });

  call.cancel();
  await call.result;

  assert.deepEqual(seen, [true], 'a listener that is told the row is gone and then opens the same session again must be refused');
});

childTest('WIRE-2: a listener that stops the client while it is told of the cancel leaves no guard behind: the stop drains it, and nothing puts it back', async (t) => {
  const { client, clock, received } = rig(t);
  const call = client.call('creds_open_terminal', OPEN);
  await until('the open call reached the child', () => received().some((one) => one.tool === 'creds_open_terminal'));
  clock.advance(WAITING_SHOWN_AFTER_MS);
  client.onWaiting(() => { if (client.waiting().length === 0) { client.dispose(); } });

  call.cancel();
  await call.result;
  await new Promise((resolve) => { setImmediate(resolve); });

  assert.equal(client.lingering('creds_open_terminal', OPEN), false, 'after the stop no late answer is possible, so no guard');
});

childTest('WIRE-2: a call that is cancelled before it was sent, and a call that was answered, leave no guard', async (t) => {
  const { client, release } = rig(t);
  writeFileSync(release, 'yes');

  const early = client.call('creds_open_terminal', OPEN);
  early.cancel();
  const ended = await early.result;
  assert.equal(ended.kind === 'failed' && ended.why, 'cancelled');
  assert.equal(client.lingering('creds_open_terminal', OPEN), false, 'nothing was sent, so nothing can be answered late');
  const answered = await client.call('creds_open_terminal', OPEN).result;
  assert.equal(answered.kind, 'ok');
  assert.equal(client.lingering('creds_open_terminal', OPEN), false, 'an answer in time is no late answer');
});

const listsOf = (received: () => readonly Record<string, unknown>[]): number => received().filter((one) => one.method === 'tools/list').length;

childTest('WIRE-4: a tools/list that TIMED OUT is not the final word on a child that answers: the next session open asks for the list again, and goes when it is read', async (t) => {
  const { client, clock, release, received, tools } = rig(t, ['--list-silent-first=1']);
  writeFileSync(release, '');
  const plain = client.call('creds_folders');
  await until('the first tools/list reached the child', () => listsOf(received) === 1);
  clock.advance(PLAIN_DEADLINE_MS);
  assert.equal((await plain.result).kind, 'ok', 'a plain call needs no list: it is answered although the list timed out');

  const open = await client.call('creds_open_terminal', SESSION_CALL).result;

  assert.equal(open.kind, 'ok', 'the list was read at the second try, and it declares the arguments');
  assert.equal(listsOf(received), 2, 'the list was asked for again by the call that needs it');
  assert.deepEqual(tools(), ['creds_folders', 'creds_open_terminal']);
  assert.equal(received().filter((one) => one.method === 'start').length, 1, 'the same child: it answers, it is not started again');
});

childTest('WIRE-4: while the list cannot be read a session open is still refused BEFORE it is sent (fail closed), and every later open tries the list once more', async (t) => {
  const { client, clock, release, received, tools } = rig(t, ['--list-silent-first=2']);
  writeFileSync(release, '');
  const plain = client.call('creds_folders');
  await until('the first tools/list reached the child', () => listsOf(received) === 1);
  clock.advance(PLAIN_DEADLINE_MS);
  await plain.result;

  const second = client.call('creds_open_terminal', SESSION_CALL);
  await until('the second tools/list reached the child', () => listsOf(received) === 2);
  clock.advance(PLAIN_DEADLINE_MS);
  const refused = await second.result;

  assert.equal(refused.kind === 'failed' && refused.why, 'too-old-argument', 'two lists that nobody answered: nothing declares the arguments');
  assert.deepEqual(tools(), ['creds_folders'], 'nothing was sent, so no consent dialog was raised');
  const third = await client.call('creds_open_terminal', SESSION_CALL).result;
  assert.equal(third.kind, 'ok', 'the third list was answered: the open goes');
  assert.equal(listsOf(received), 3);
});

childTest('WIRE-4: a tools/list that was ANSWERED with an error is a final answer: it is not asked again, and the session open stays refused', async (t) => {
  const { client, release, received } = rig(t, ['--list-fails']);
  writeFileSync(release, '');

  for (let at = 0; at < 2; at += 1) {
    const refused = await client.call('creds_open_terminal', SESSION_CALL).result;
    assert.equal(refused.kind === 'failed' && refused.why, 'too-old-argument');
  }

  assert.equal(listsOf(received), 1, 'an answer is not a timeout: one list for the child');
});

childTest('WIRE-4: two session opens that meet a list that timed out share ONE new list request', async (t) => {
  const { client, clock, release, received } = rig(t, ['--list-silent-first=1']);
  writeFileSync(release, '');
  const plain = client.call('creds_folders');
  await until('the first tools/list reached the child', () => listsOf(received) === 1);
  clock.advance(PLAIN_DEADLINE_MS);
  await plain.result;

  const both = await Promise.all([client.call('creds_open_terminal', SESSION_CALL).result, client.call('creds_open_terminal', SESSION_CALL).result]);

  assert.deepEqual(both.map((one) => one.kind), ['ok', 'ok']);
  assert.equal(listsOf(received), 2, 'one retry for both calls');
});

/** The answer of `promise`, or a failure that says what did not come within `ms`: a ceiling for a FAILING run (a client that does not see a broken pipe waits for a fake clock for ever); a passing run never waits for it. */
async function answered<T>(what: string, promise: Promise<T>, ms = 5_000): Promise<T> {
  let timer: NodeJS.Timeout | undefined;
  const ceiling = new Promise<never>((_resolve, reject) => { timer = setTimeout(() => { reject(new Error(`${what}: no answer within ${ms} ms`)); }, ms); });
  try {
    return await Promise.race([promise, ceiling]);
  } finally {
    clearTimeout(timer);
  }
}

childTest('WIRE-5: a child that closes its stdin after initialize is a session that can take nothing: its calls end as closed, and the NEXT call starts a new child instead of reusing the dead pipe', async (t) => {
  const { client, received } = rig(t, ['--close-stdin-after-init']);

  const first = await answered('the call on a child whose pipe is gone', client.call('creds_list').result);
  const second = await answered('the next call', client.call('creds_list').result);

  assert.deepEqual([first, second].map((one) => one.kind === 'failed' && one.why), ['closed', 'closed']);
  assert.equal(received().filter((one) => one.method === 'start').length, 2, 'the second call did not reuse the session whose pipe is gone');
});

test('WIRE-7: the session asks the launcher to bound its framing to the limit that it measures (the effect is proven in processLauncherWire.test.ts; this is the wiring)', () => {
  assert.equal(/maxLineChars:\s*MAX_LINE_CHARS/u.test(readFileSync(join(process.cwd(), 'src', 'credsMcpSession.ts'), 'utf8')), true, 'the launch call of the session sets maxLineChars to the limit it measures');
});

/** On Windows the tree is ended by `taskkill`, not by the signals of `TreeOps`, so a refused signal is no failure there: the two tests below are about the POSIX road (the `taskkill` road is `processLauncherAwaited.test.ts`). */
const NO_SIGNALS = process.platform === 'win32' ? 'Windows ends the tree with taskkill, not with the signals that these tests refuse' : false;

/** A process table whose signals that end a process are refused (EPERM), as for a member that another user owns: a termination that cannot be clean. The probes (signal 0) are real. */
const REFUSING: TreeOps = {
  ...REAL_OPS,
  send: (target, signal) => {
    if (signal === 'SIGTERM' || signal === 'SIGKILL') {
      throw Object.assign(new Error('operation not permitted'), { code: 'EPERM' });
    }

    return REAL_OPS.send(target, signal);
  },
};

childTest('WIRE-6: a stop whose tree could not be confirmed gone is SAID, once, by stop() and by dispose(); a clean stop says nothing', { skip: NO_SIGNALS }, async (t) => {
  const said: string[] = [];
  const clean = rig(t, [], {}, { report: (line) => { said.push(line); } });
  await clean.client.call('creds_list').result;
  await clean.client.stop();
  assert.equal(said.length, 0, 'a tree that ended cleanly is not reported');

  const refused = rig(t, [], {}, { treeOps: REFUSING, report: (line) => { said.push(line); } });
  await refused.client.call('creds_list').result;
  refused.client.dispose();
  await refused.client.stop();

  assert.equal(said.length, 1, 'one sentence for one session, though dispose() and stop() both ended it');
  assert.match(said[0] ?? '', /not confirmed.*operation not permitted/u, 'the sentence says that the end was not confirmed, and why');
});

childTest('WIRE-6: the failure of a session that was let go of EARLIER is not lost when it is replaced: it was said when its stop finished, and stop() still waits for it', { skip: NO_SIGNALS }, async (t) => {
  const said: string[] = [];
  const { client, clock, received } = rig(t, ['--hang=creds_list'], {}, { treeOps: REFUSING, report: (line) => { said.push(line); } });
  const wedged = client.call('creds_list');
  await until('the list call reached the child', () => received().some((one) => one.tool === 'creds_list'));
  clock.advance(PLAIN_DEADLINE_MS);
  await wedged.result;

  assert.equal((await client.call('creds_folders').result).kind, 'ok', 'the next call started a new child; the wedged one was let go of');
  await client.stop();

  assert.equal(said.length, 2, 'the wedged child that was replaced, and the live one: both were said');
});

childTest('a session open that waits for a second tools/list is shown as waiting for creds to start, can be cancelled there, and is not shown as waiting for the person', async (t) => {
  const { client, clock, release, received, tools } = rig(t, ['--list-silent-first=2']);
  writeFileSync(release, '');
  const plain = client.call('creds_folders');
  await until('the first tools/list reached the child', () => listsOf(received) === 1);
  clock.advance(PLAIN_DEADLINE_MS);
  await plain.result;

  const open = client.call('creds_open_terminal', SESSION_CALL);
  await until('the second tools/list reached the child', () => listsOf(received) === 2);
  assert.deepEqual(client.waiting(), [], 'not at once');
  clock.advance(WAITING_SHOWN_AFTER_MS);
  assert.deepEqual(client.waiting(), [{ id: open.id, tool: 'creds_open_terminal', phase: 'starting' }]);
  client.cancelWaiting(open.id);
  const ended = await open.result;

  assert.equal(ended.kind === 'failed' && ended.why, 'cancelled');
  assert.deepEqual(client.waiting(), []);
  assert.deepEqual(tools(), ['creds_folders'], 'nothing was sent to creds');
});

// ── Review round 4 (2026-12-15), the creds client ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────

childTest('CLIENT-1: a listener that cancels the call when its "starting" row goes away ends it BEFORE it is sent: no dialog is raised in creds', async (t) => {
  const { client, clock, release, received, tools } = rig(t, ['--list-silent-first=1']);
  writeFileSync(release, 'yes');
  const open = client.call('creds_open_terminal', OPEN);
  await until('the first tools/list reached the child', () => listsOf(received) === 1);
  clock.advance(WAITING_SHOWN_AFTER_MS);
  assert.deepEqual(client.waiting(), [{ id: open.id, tool: 'creds_open_terminal', phase: 'starting' }], 'the row is shown while creds lists its tools');
  client.onWaiting(() => { if (client.waiting().length === 0) { open.cancel(); } });

  clock.advance(PLAIN_DEADLINE_MS - WAITING_SHOWN_AFTER_MS);
  const ended = await open.result;
  const next = await client.call('creds_folders').result;

  assert.equal(ended.kind === 'failed' && ended.why, 'cancelled');
  assert.equal(next.kind, 'ok', 'the child answered the call that was sent after the cancelled one');
  assert.deepEqual(tools(), ['creds_folders'], 'the cancelled open was not sent');
  assert.equal(client.lingering('creds_open_terminal', OPEN), false);
});

childTest('CLIENT-2: an error of JSON-RPC that creds answers to a call that coai gave up is announced as a failed late answer, so the create it answers is over; the end of the child is announced as closed, once', async (t) => {
  const { client, release, received } = rig(t, ['--rpc-error=creds_open_terminal']);
  const late = lateOf(client);
  const call = client.call('creds_open_terminal', OPEN);
  await until('the open call reached the child', () => received().some((one) => one.tool === 'creds_open_terminal'));
  call.cancel();
  await call.result;
  assert.equal(client.lingering('creds_open_terminal', OPEN), true);

  writeFileSync(release, 'yes');
  await until('the late answer was announced', () => late.length === 1);

  assert.equal(late[0].tool, 'creds_open_terminal');
  assert.deepEqual(late[0].args, OPEN);
  assert.equal(late[0].outcome.kind === 'failed' && late[0].outcome.why, 'protocol', 'an error that is no "no such tool" is an answer that cannot be read');
  assert.equal(client.lingering('creds_open_terminal', OPEN), false);

  const held = rig(t);
  const heldLate = lateOf(held.client);
  const given = held.client.call('creds_open_terminal', OPEN);
  await until('the open call reached the second child', () => held.received().some((one) => one.tool === 'creds_open_terminal'));
  given.cancel();
  await given.result;
  await held.client.stop();
  assert.deepEqual(heldLate.map((one) => one.outcome.kind === 'failed' && one.outcome.why), ['closed'], 'no answer can come any more: the create that waited for it is over');
});

childTest('CLIENT-4: an initialize answer with no protocolVersion, or one that this client does not speak, is a protocol failure: the child is ended and nothing more is sent to it', async (t) => {
  for (const version of ['none', '2099-01-01']) {
    const { client, received } = rig(t, [`--protocol-version=${version}`]);

    const outcome = await client.call('creds_list').result;

    assert.equal(outcome.kind === 'failed' && outcome.why, 'protocol', version);
    assert.deepEqual(received().map((one) => one.method).filter((method) => method !== 'start'), ['initialize'], `${version}: no notifications/initialized and no tools/list`);
  }
});

childTest('CLIENT-4: the version that the released server answers (the one asked for, 2025-06-18) and the other dated versions of the same wire are accepted', async (t) => {
  assert.ok(SPOKEN_VERSIONS.includes('2025-06-18'), 'the version that the released server answers');
  for (const version of SPOKEN_VERSIONS) {
    const { client, received } = rig(t, [`--protocol-version=${version}`]);

    assert.equal((await client.call('creds_list').result).kind, 'ok', version);
    assert.equal(received().some((one) => one.method === 'notifications/initialized'), true, version);
  }
});
