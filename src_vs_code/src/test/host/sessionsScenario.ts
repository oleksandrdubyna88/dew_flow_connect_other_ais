import * as assert from 'node:assert/strict';
import { existsSync } from 'node:fs';
import * as path from 'node:path';
import * as vscode from 'vscode';

import { CredsMcpClient, type CredsArgs } from '../../credsMcpClient';
import type { Clock } from '../../credsMcpSession';
import { terminalMatches, UPDATE_CREDS_SENTENCE, UPDATE_CREDS_START_SENTENCE } from '../../credsSessionContract';
import { SPIKE_FACTS, type CredsSpikeFacts } from '../../credsSpikeFacts';
import { attachSession, createSession, NO_ID_SENTENCE, reconnectAttach, RESUME_SENTENCE, resumeSession, type CredsPort } from '../../sessionCommands';
import { BACKOFF_MS, endedMessage, giveUpMessage, MAX_TRIES } from '../../sessionReconnect';
import { SavedRecords, type RecordMemento } from '../../sessionRecords';
import { SessionsController } from '../../sessionsController';
import { SessionsReconnector } from '../../sessionsReconnector';
import { until } from './hostHelpers';

/**
 * The saved sessions in a REAL editor, against the FAKE creds MCP (epoch 4 E2, story s3, task t3).
 *
 * <p>What a value cannot answer: the terminal events of a real window and a view that is registered in a real extension host. The scenario runs the REAL
 * `SessionsController`, `SessionsReconnector` and the commands over a real `CredsMcpClient` whose road is the fake creds MCP child
 * (`src/test/fakeCredsMcp.mjs`: it holds no secret and reads no real data, and it speaks the CONTRACT of the creds repository's `creds_open_terminal` with `session` and `sessionMode`: the
 * answer `{opened, session, sessionMode, reused, terminal, window}`). The fake only ANSWERS; "creds opens the terminal" is played by this scenario: when the call succeeds it opens a real
 * editor terminal titled the way creds titles it (`Creds SSH: <folder> / ` and the `terminal` of the answer), whose pseudoterminal ends with the next code of a script (255 for a lost
 * ssh connection, 0 for a detach, 1 for tmux's "no such session"). The real creds MCP is never called, so no consent dialog can appear. The terminal of a real creds is transient and
 * runs ssh itself; a pseudoterminal that ends with a code is the closest a test can come without a host and a creds window, and that is what is NOT proven here (the real pass of story s4 t2 is).</p>
 *
 * <p>The delays run on a SCALED clock: every delay is asked of the clock at its real value (the scenario reads what was asked) and waited at one hundredth of it.
 * The 30 s of "it held" is switched off here (`aliveMs`), so a slow CI cannot reset the count by a terminal that lives a little longer than planned.</p>
 *
 * <p>Runs only in CI's job `extension · a real editor` (Linux only: the Windows run is the real pass of the owner, SPEC.md section K); a real VS Code does not start on a machine without `libnss3`. The owner's real pass is story s4 task t2,
 * and it waits for the creds release that holds the session road.</p>
 */

const FAKE = path.join(__dirname, '..', '..', '..', 'src', 'test', 'fakeCredsMcp.mjs');
const SCALE = 100;

/** An absolute path of `node`: the editor's own binary is Electron, which is not the fake child's program. `npm run test:host` passes the node that runs npm. */
function nodeBinary(): string {
  const named = process.env['npm_node_execpath'];
  if (named !== undefined && path.isAbsolute(named) && existsSync(named)) {
    return named;
  }
  const wanted = process.platform === 'win32' ? 'node.exe' : 'node';
  const found = (process.env['PATH'] ?? '').split(path.delimiter).map((folder) => path.join(folder, wanted)).find((file) => path.isAbsolute(file) && existsSync(file));
  assert.ok(found !== undefined, 'no absolute path of node was found: the fake creds MCP cannot start');

  return found;
}
/**
 * The `terminal` of the fake's answer for the host entry `h1` and the session `work`, and the title creds gives that terminal. creds titles a tab with the NAME of the entry (`vm1`), though the
 * call names the entry by its id (`h1`), and the fake answers the same: `<entry name> [<session>]`. It is also what the tree reads as the terminal of the row.
 */
const ANSWER = 'vm1 [work]';
const KEY = 'session:t1';
const titleOf = (terminal: string): string => `Creds SSH: ssh connections / ${terminal}`;
const NAME = titleOf(ANSWER);
const UUID = '123e4567-e89b-12d3-a456-426614174000';
const HOSTS = [{ id: 'h1', name: 'vm1', kind: 'ssh', folder: 'f0', user: 'dev' }];
const ENTRIES = [...HOSTS, { id: 't1', name: 'work', kind: 'terminal', folder: 'f1', command: 'tmux new-session -A -s work -c /srv/app -- claude', dependsOn: ['vm1'], user: 'dev' }];
const FOLDERS = [{ id: 'f1', name: 'coai sessions' }];
const b64 = (value: unknown): string => Buffer.from(JSON.stringify(value), 'utf8').toString('base64');

/** What one run of the fake needs: the extra arguments of the child. */
interface Rig {
  readonly calls: { readonly tool: string; readonly args: CredsArgs }[];
  readonly delays: number[];
  readonly messages: string[];
  readonly opened: vscode.Terminal[];
  readonly port: CredsPort;
  readonly reconnector: SessionsReconnector;
  readonly controller: SessionsController;
  /** The saved records of this run: an in-memory store with the shape of `globalState`. */
  readonly records: SavedRecords;
  readonly client: CredsMcpClient;
  /** The person's attach of the saved session: the call, the reconnect machine told of it, as the module does. */
  readonly attach: () => Promise<boolean>;
  readonly dispose: () => Promise<void>;
}

const scaled = (delays: number[]): Clock => ({
  setTimeout: (action, ms) => { delays.push(ms); return setTimeout(action, ms / SCALE); },
  clearTimeout: (handle) => { clearTimeout(handle as ReturnType<typeof setTimeout>); },
});

/** A pseudoterminal that is opened and, shortly after, ends with `code` (what the extension host reports as `exitStatus.code`); with no code it stays open until the scenario disposes it. */
function endingWith(code: number | undefined): vscode.Pseudoterminal {
  const write = new vscode.EventEmitter<string>();
  const close = new vscode.EventEmitter<number | void>();

  return {
    onDidWrite: write.event,
    onDidClose: close.event,
    open: () => { if (code !== undefined) { setTimeout(() => { close.fire(code); }, 150); } },
    close: () => undefined,
  };
}

/** The pieces of one run: a client on the fake child, the real controller and reconnector, and the player of "creds opens the terminal". */
function rig(extra: readonly string[], codes: readonly (number | undefined)[]): Rig {
  const facts: CredsSpikeFacts = { ...SPIKE_FACTS, road: { target: nodeBinary(), args: [FAKE, ...extra] } };
  const client = new CredsMcpClient({ facts });
  const calls: Rig['calls'][number][] = [];
  const opened: vscode.Terminal[] = [];
  let next = 0;
  const port: CredsPort = {
    call: (tool, args) => {
      calls.push({ tool, args });
      const call = client.call(tool, args);
      if (tool === 'creds_open_terminal') {
        void call.result.then((outcome) => {
          const terminal = outcome.kind === 'ok' ? (outcome.body as { readonly terminal?: unknown }).terminal : undefined;
          if (typeof terminal === 'string') {
            const code = codes[Math.min(next, codes.length - 1)];
            next += 1;
            opened.push(vscode.window.createTerminal({ name: titleOf(terminal), pty: endingWith(code) }));
          }
        });
      }

      return call;
    },
  };
  const values = new Map<string, unknown>();
  const memento: RecordMemento = { get: <T>(key: string) => values.get(key) as T | undefined, update: (key, value) => { values.set(key, value); return Promise.resolve(); } };
  const records = new SavedRecords(memento);
  const controller = new SessionsController(client, { terminalNames: () => vscode.window.terminals.map((one) => one.name) }, () => undefined, () => undefined, records);
  const delays: number[] = [];
  const messages: string[] = [];
  const reconnector = new SessionsReconnector({ hosts: () => controller.hostChoices(),
    window: vscode.window,
    clock: scaled(delays),
    aliveMs: 3_600_000,
    isSaved: (key, session, hostEntryId) => controller.shows(key, session, hostEntryId),
    hostOf: (key) => controller.hostOfRow(key),
    rowKeyOf: (hostEntryId, session) => controller.rowKeyOf(hostEntryId, session),
    attach: (key) => reconnectAttach(port, controller.targetOf(key)),
    say: (message) => { messages.push(message); },
  });

  return {
    calls, delays, messages, opened, port, reconnector, controller, records, client,
    attach: async () => {
      const target = controller.targetOf(KEY);
      const result = target === undefined ? undefined : await attachSession(port, target, 'create-or-attach');
      if (result?.opened === true && result.terminal !== undefined) {
        reconnector.attached(KEY, 'work', result.terminal, result.started === true);
      }

      return result?.opened === true;
    },
    dispose: async () => {
      reconnector.dispose();
      opened.forEach((one) => { one.dispose(); });
      await client.stop();
    },
  };
}

/**
 * A terminal of the saved session that the scenario ends BY HAND, with a code of its own choice. The editor starts a pseudoterminal's process a moment after the terminal is made, and an end that is fired
 * before that start is lost (no close event reaches the window): so `end` waits until the editor has called `open`, and only then fires the code.
 */
function handTerminal(run: Rig): { readonly end: (code: number) => Promise<void> } {
  const close = new vscode.EventEmitter<number | void>();
  let started = false;
  const terminal = vscode.window.createTerminal({ name: NAME, pty: { onDidWrite: new vscode.EventEmitter<string>().event, onDidClose: close.event, open: () => { started = true; }, close: () => undefined } });
  run.opened.push(terminal);

  return {
    end: async (code) => {
      await until(() => started, 'the editor did not start the terminal of the scenario', 5000);
      close.fire(code);
    },
  };
}

/** What a new session starts, as the saved command says it: the structured `start` of the call, and nothing else. */
const START = { program: 'claude', folder: '/srv/app' } as const;

const lists = [`--list=${b64(ENTRIES)}`, `--folders=${b64(FOLDERS)}`];
const attachCount = (run: Rig): number => run.calls.filter((one) => one.tool === 'creds_open_terminal').length;
const delaysOf = (run: Rig): number[] => run.delays.filter((ms) => ms !== 3_600_000);
const settle = (ms: number): Promise<void> => new Promise((wake) => { setTimeout(wake, ms); });

/** The view is registered in the real host; the tree has the VM, the user and the session of the fake; a session is created and attached with the arguments of the contract. */
export async function theSessionsTreeCreateAndAttachInARealEditor(): Promise<void> {
  await vscode.commands.executeCommand('coai.sessions.focus');
  const run = rig(lists, [undefined]);
  try {
    const rows = await run.controller.items();
    const flat = (items: readonly { readonly label: string; readonly contextValue: string; readonly children: readonly unknown[] }[]): { readonly label: string; readonly contextValue: string }[] =>
      items.flatMap((one) => [one, ...flat(one.children as typeof items)]);
    const all = flat(rows);
    assert.ok(all.some((one) => one.contextValue === 'coai.vm' && one.label === 'vm1'), 'the tree has the VM of the fake');
    assert.ok(all.some((one) => one.contextValue === 'coai.user' && one.label === 'dev'), 'the tree has the user of the fake');
    assert.ok(all.some((one) => one.contextValue === 'coai.session' && one.label === 'work'), 'the tree has the session of the fake');

    const made = await createSession(run.port, { hostEntryId: 'h1', hostName: 'vm1', user: 'dev', sessionName: 'work2' });
    assert.equal(made.opened, true, 'create: creds opened the terminal');
    assert.equal(made.changed, false, 'create: nothing is written by the open itself');
    assert.deepEqual(run.records.list(), [], 'create: the record is provisional until the terminal has proved itself');
    assert.ok(made.pending !== undefined, 'create: the record is handed back as pending');
    await run.records.add(made.pending.record);
    assert.equal(run.calls.some((one) => one.tool === 'creds_create'), false, 'no creds entry is made: the record is coai\'s own');
    assert.deepEqual(run.calls.filter((one) => one.tool === 'creds_open_terminal').map((one) => one.args), [{ entry: 'h1', session: 'work2', sessionMode: 'create-or-attach', start: { program: 'claude' } }], 'create opens the host entry with the session and a structured start');
    assert.deepEqual(run.records.list().map((one) => [one.hostEntryId, one.sessionName]), [['h1', 'work2']]);
    assert.ok(flat(await run.controller.items()).some((one) => one.label === 'work2' && one.contextValue === 'coai.session'), 'the new session is a row of the view');

    assert.equal(await run.attach(), true, 'attach: creds opened a terminal');
    assert.deepEqual(run.calls.filter((one) => one.tool === 'creds_open_terminal' && one.args.session === 'work').map((one) => one.args), [{ entry: 'h1', session: 'work', sessionMode: 'create-or-attach', start: START }], 'the host entry, the session, the mode and the start of a person\'s attach');
    await until(() => vscode.window.terminals.some((one) => terminalMatches(one.name, ANSWER)), 'the attached terminal did not open in the editor under the title of the contract', 5000);
    run.controller.terminalsChanged();
    const stateOfWork = async (): Promise<string | undefined> => (flat(await run.controller.items()).find((one) => one.contextValue === 'coai.session' && one.label === 'work') as { readonly description?: string } | undefined)?.description;
    // The editor lists a new terminal at once, but the row is read again after the view's own refresh: poll the row, bounded, and then assert what it says.
    const deadline = Date.now() + 5000;
    while (await stateOfWork() !== 'open in this window' && Date.now() < deadline) {
      await settle(100);
    }
    assert.equal(await stateOfWork(), 'open in this window', 'the tree knows the terminal by the title that creds gave it');
  } finally {
    await run.dispose();
  }
}

/** Drops (code 255) attach once after the first delay, attach only; a clean end (code 0) attaches nothing; ten drops end with the one message. */
export async function aDropAttachesAgainAndACleanEndDoesNotInARealEditor(): Promise<void> {
  // 255 then 0: one attach by the machine, after the first delay, and none after the clean end (the person detached).
  const one = rig(lists, [255, 0]);
  try {
    await one.controller.items();
    assert.equal(await one.attach(), true);
    await until(() => attachCount(one) === 2, 'the dropped terminal (code 255) was not attached again', 8000);
    assert.deepEqual(delaysOf(one).slice(0, 1), [BACKOFF_MS[0]], 'the first delay is 1 s');
    assert.deepEqual(one.calls.filter((call) => call.tool === 'creds_open_terminal').map((call) => call.args.sessionMode), ['create-or-attach', 'attach-only'], 'the reconnect never makes a session');
    assert.equal(one.calls.filter((call) => call.tool === 'creds_open_terminal').map((call) => call.args.start !== undefined).join(), 'true,false', 'the reconnect never starts anything');
    // The close is waited for, not guessed at: the editor makes the second terminal after creds' answer and ends it a moment after it starts, so the request alone proves nothing. Once that terminal has closed and
    // the machine of the session is gone, no timer of it can be left, and a try could not follow.
    await until(() => one.opened.length === 2, 'the second terminal (the attach of the machine) was not made by the editor', 8000);
    const second = one.opened[1];
    await until(() => !vscode.window.terminals.includes(second) && one.reconnector.tracked().length === 0, 'the second terminal (code 0) did not close, or its close did not make the machine forget the session', 8000);
    assert.equal(one.reconnector.stateOf(KEY), undefined, 'a clean end (code 0) ends the machine: it has no try to make');
    assert.equal(attachCount(one), 2, 'a clean end (code 0) starts no attach');
    assert.deepEqual(one.messages, []);
  } finally {
    await one.dispose();
  }

  // Every terminal drops: the first attach is the person's, then ten tries, then one message.
  const ten = rig(lists, [255]);
  try {
    await ten.controller.items();
    assert.equal(await ten.attach(), true);
    await until(() => ten.messages.length === 1, 'ten drops in a row did not end with the message', 20_000);
    await settle(1000);
    assert.deepEqual(ten.messages, [giveUpMessage('work')], 'one message');
    assert.equal(attachCount(ten), 1 + MAX_TRIES, 'the first attach and ten tries, no more');
    assert.deepEqual(delaysOf(ten).slice(0, MAX_TRIES), [1000, 2000, 4000, 8000, 16000, 30000, 60000, 60000, 60000, 60000], 'the backoff, as asked of the clock');
  } finally {
    await ten.dispose();
  }
}

/** A close with a code that is neither 0 nor 255 attaches nothing by itself and says why. */
export async function anotherNonZeroCodeAttachesNothingInARealEditor(): Promise<void> {
  const run = rig(lists, [1]);
  try {
    await run.controller.items();
    assert.equal(await run.attach(), true);
    await until(() => run.messages.length === 1, 'a close with code 1 did not say why', 8000);
    assert.deepEqual(run.messages, [endedMessage('work', 1)]);
    await settle(1500);
    assert.equal(attachCount(run), 1, 'no try follows a code that is not 255');
    assert.deepEqual(run.reconnector.tracked(), [], 'the machine of the session is gone');
  } finally {
    await run.dispose();
  }
}

/** Exit 127 of a terminal that was opened with a start means that claude was not found on the host: it is said, and nothing is attached again. */
export async function exit127AfterAStartSaysClaudeWasNotFoundInARealEditor(): Promise<void> {
  const run = rig(lists, [127]);
  try {
    await run.controller.items();
    assert.equal(await run.attach(), true);
    await until(() => run.messages.length === 1, 'a close with code 127 did not say why', 8000);
    assert.deepEqual(run.messages, [endedMessage('work', 127, true)]);
    assert.match(run.messages[0] ?? '', /claude/u);
    await settle(1500);
    assert.equal(attachCount(run), 1, 'a 127 is never retried');
  } finally {
    await run.dispose();
  }
}

/** A dropped terminal whose first two tries fail for a reason that a retry may mend (the creds child ends) and whose third creds answers ends attached, with the first two delays of the backoff between the tries. */
export async function anAttachRefusedTwiceEndsAttachedInARealEditor(): Promise<void> {
  const counter = path.join(process.env['COAI_DATA_DIR'] ?? '', `e2-die-count-${process.pid}`);
  assert.ok(process.env['COAI_DATA_DIR'] !== undefined && process.env['COAI_DATA_DIR'] !== '', 'the launcher named no data directory for this launch');
  const run = rig([...lists, '--die-on=creds_open_terminal', '--die-first=2', `--die-count=${counter}`], [undefined]);
  try {
    await run.controller.items();
    // The terminal of a saved session was attached by the person (the machine is told of it by hand), then it drops with code 255; the next two tries meet a creds child that ends (a failure a retry may mend).
    const held = handTerminal(run);
    run.reconnector.attached(KEY, 'work', ANSWER);
    await until(() => run.reconnector.tracked().includes(KEY), 'the attached session has no reconnect machine', 5000);
    await held.end(255);
    await until(() => attachCount(run) >= 3, 'two failed tries and a third were not made', 8000);
    assert.deepEqual(delaysOf(run).slice(0, 3), [1000, 2000, 4000], 'the first two delays of the backoff lie between the tries');
    await until(() => run.reconnector.stateOf(KEY)?.phase === 'alive', 'the machine did not end attached', 5000);
    assert.deepEqual(run.messages, []);
  } finally {
    await run.dispose();
  }
}

/** A dropped terminal whose attach creds REFUSES (the person declined, a switch is off) is not tried again: the machine is stopped at once and says why, once. */
export async function anAttachThatCredsRefusesStopsTheTriesInARealEditor(): Promise<void> {
  const run = rig([...lists, '--refuse=creds_open_terminal'], [0]);
  try {
    await run.controller.items();
    const held = handTerminal(run);
    run.reconnector.attached(KEY, 'work', ANSWER);
    await until(() => run.reconnector.tracked().includes(KEY), 'the attached session has no reconnect machine', 5000);
    await held.end(255);
    await until(() => run.messages.length === 1, 'a refused attach did not end the tries with one message', 8000);
    await settle(1500);
    assert.equal(attachCount(run), 1, 'a refusal is tried once and never again');
    assert.equal(run.reconnector.stateOf(KEY)?.phase, 'stopped');
    assert.equal(run.messages.length, 1, 'one message');
  } finally {
    await run.dispose();
  }
}

/** Resume with a known id starts Claude with that id in a new session (the id is a field of `start`, no command line); with no id it attaches, starts claude with no id and says so. */
export async function resumeInARealEditor(): Promise<void> {
  const run = rig(lists, [0]);
  try {
    await run.controller.items();
    const target = run.controller.targetOf(KEY);
    const withId = await resumeSession(run.port, { target, readId: () => Promise.resolve(UUID) });
    assert.equal(withId.opened, true);
    assert.equal(withId.sentence, RESUME_SENTENCE(UUID));
    assert.deepEqual(run.calls.filter((one) => one.tool === 'creds_open_terminal').map((one) => one.args), [{ entry: 'h1', session: 'work', sessionMode: 'create-or-attach', start: { ...START, resume: UUID } }], 'one attach, and the id is a field of the start, in no command');
    assert.equal(run.calls.some((one) => one.tool === 'creds_create'), false, 'no entry is made');

    const before = run.calls.length;
    const withoutId = await resumeSession(run.port, { target, readId: () => Promise.resolve(undefined) });
    assert.equal(withoutId.sentence, NO_ID_SENTENCE);
    assert.deepEqual(run.calls.slice(before).map((one) => [one.tool, one.args]), [['creds_open_terminal', { entry: 'h1', session: 'work', sessionMode: 'create-or-attach', start: START }]], 'with no id: one attach and no resume field');
  } finally {
    await run.dispose();
  }
}

/** An older creds (it ignores `session`) is the "update creds" state and opens no terminal; a creds that knows the session road does. */
export async function anOldCredsIsTheUpdateStateInARealEditor(): Promise<void> {
  const run = rig([...lists, '--old-creds'], [0]);
  try {
    await run.controller.items();
    const target = run.controller.targetOf(KEY);
    assert.notEqual(target, undefined);
    const result = await attachSession(run.port, target ?? { hostEntryId: 'none', session: 'none' }, 'create-or-attach');
    assert.deepEqual([result.update, result.opened, result.sentence], [true, undefined, UPDATE_CREDS_SENTENCE]);
    await settle(500);
    assert.equal(vscode.window.terminals.some((one) => terminalMatches(one.name, ANSWER)), false, 'no terminal was opened for a plain shell');
  } finally {
    await run.dispose();
  }

  // A creds that knows the session and not the start: it says so before anything is sent, and a window that opened the session without it is told apart.
  const noStart = rig([...lists, '--no-start'], [0]);
  try {
    await noStart.controller.items();
    const result = await attachSession(noStart.port, noStart.controller.targetOf(KEY) ?? { hostEntryId: 'none', session: 'none' }, 'create-or-attach');
    assert.deepEqual([result.update, result.opened, result.sentence], [true, undefined, UPDATE_CREDS_SENTENCE]);
    assert.equal(noStart.calls.length, 1, 'one call, ended by the client');
  } finally {
    await noStart.dispose();
  }
  const noEcho = rig([...lists, '--no-start-echo'], [0]);
  try {
    await noEcho.controller.items();
    const result = await attachSession(noEcho.port, noEcho.controller.targetOf(KEY) ?? { hostEntryId: 'none', session: 'none' }, 'create-or-attach');
    assert.deepEqual([result.update, result.opened, result.sentence], [true, undefined, UPDATE_CREDS_START_SENTENCE]);
  } finally {
    await noEcho.dispose();
  }
}
