import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import type { Plugin } from 'esbuild';
import type { Clock } from '../credsMcpSession';
import { GRACE_MS, OpenTabs, type OpenTab } from '../openTabs';
import { RestoreTabs } from '../restoreTabs';
import type { CommandResult } from '../sessionCommands';
import type { RecordMemento } from '../sessionRecords';
import { SessionsReconnector, type TerminalLike } from '../sessionsReconnector';
import { hostsForNew } from '../sessionAsk';
import { ownedTemp } from './ownedTemp';
import { reapOurs } from './reapOurs';
import { bundleText, extensionContext, installEditor, LOADED, recordingEditor, writeProbe, writeShell } from './shellHarness';

/**
 * The SSH sessions that were open in a window come back after a reload (issue #1221). creds opens them as transient terminals, which the editor never revives, so coai remembers their names per window and attaches them
 * again. Two windows share one store here, as they do in the editor: the first one's tabs open and close by the REAL reconnector, the second one runs the REAL pass; creds is a fake that keeps the order of its calls.
 */

/** The key as `shell/ids.ts` has it; the wiring test below fails when the two differ. */
const OPEN_TABS_KEY = 'coai.sessions.openTabs';

/** A clock whose waits pass at once, in order, when the test lets them. */
class FastClock implements Clock {
  private readonly timers = new Map<number, { readonly at: number; readonly action: () => void }>();
  private now = 0;
  private next = 1;

  public setTimeout = (action: () => void, ms: number): unknown => { this.timers.set(this.next, { at: this.now + ms, action }); this.next += 1; return this.next - 1; };

  public clearTimeout = (handle: unknown): void => { this.timers.delete(handle as number); };

  public async advance(ms: number): Promise<void> {
    const end = this.now + ms;
    for (;;) {
      await new Promise((resolve) => { setImmediate(resolve); });
      const due = [...this.timers].filter(([, timer]) => timer.at <= end).sort((a, b) => a[1].at - b[1].at)[0];
      if (due === undefined) { break; }
      this.timers.delete(due[0]);
      this.now = due[1].at;
      due[1].action();
    }
    this.now = end;
  }
}

const SHUTDOWN = 1;
const PROCESS = 2;
const PERSON = 3;

const tab = (host: string, name: string): OpenTab => ({ hostEntryId: host, sessionName: name });
const keyOf = (one: OpenTab): string => `record:${one.hostEntryId}/${one.sessionName}`;
const titleOf = (one: OpenTab): string => `Creds SSH: ${one.hostEntryId} [${one.sessionName}]`;

/** The per-window state of the editor: what is in it when the window is gone is what the next start reads. */
function windowState(): RecordMemento {
  const held = new Map<string, unknown>();

  return { get: <T>(key: string) => held.get(key) as T, update: (key, value) => { held.set(key, value); return Promise.resolve(); } };
}

type Answer = (one: OpenTab) => CommandResult;

const OPENED: Answer = (one) => ({ sentence: '', changed: false, opened: true, terminal: `${one.hostEntryId} [${one.sessionName}]` });

/** One start of a window over `state`: its terminals, the real reconnector and the real pass over them, and a creds that answers by `answer`. */
function startWindow(state: RecordMemento, answer: Answer = OPENED) {
  const clock = new FastClock();
  const tabs = new OpenTabs(state, OPEN_TABS_KEY, clock);
  const terminals = new Set<string>();
  const asked: string[] = [];
  const said: string[] = [];
  const flight = { now: 0, most: 0 };
  let listener: (terminal: TerminalLike) => void = () => undefined;
  const hostOf = (key: string) => ({ hostEntryId: key.slice('record:'.length).split('/')[0], folder: '' });
  const reconnector = new SessionsReconnector({
    window: { onDidCloseTerminal: (heard) => { listener = heard; return { dispose: () => { listener = () => undefined; } }; } },
    clock, isSaved: () => true, attach: () => Promise.resolve({ kind: 'failed' }), say: () => undefined, hostOf, rowKeyOf: () => undefined, hosts: () => [], tabs,
  });
  const open = (one: OpenTab): void => {
    terminals.add(titleOf(one));
    reconnector.attached(keyOf(one), one.sessionName, `${one.hostEntryId} [${one.sessionName}]`);
  };
  let tail: Promise<unknown> = Promise.resolve();
  const restore = new RestoreTabs({
    tabs, clock, live: () => true, notReady: () => Promise.resolve(undefined),
    look: (one) => (terminals.has(titleOf(one)) ? 'open' : 'attach'),
    // Like the real lane: the next call begins as soon as the one before has answered.
    attach: (one, turn, answered) => {
      const call = tail.then(async () => {
        if (!turn()) { return undefined; }
        asked.push(one.sessionName);
        flight.now += 1;
        flight.most = Math.max(flight.most, flight.now);
        await new Promise((resolve) => { setImmediate(resolve); });
        flight.now -= 1;

        const result = answer(one);
        answered(result);

        return result;
      });
      tail = call;

      return call;
    },
    track: (one) => { open(one); return 'here'; },
    label: (one) => one.sessionName,
    phase: (one) => reconnector.stateOf(keyOf(one))?.phase,
    say: (message) => { said.push(message); },
  });

  return {
    clock, tabs, asked, said, flight, open, tracked: () => [...reconnector.tracked()].sort(),
    close: (one: OpenTab, reason: number, code?: number): void => { terminals.delete(titleOf(one)); listener({ name: titleOf(one), exitStatus: { code, reason } }); },
    start: async (): Promise<void> => {
      let done = false;
      const run = restore.run().finally(() => { done = true; });
      for (let second = 0; !done && second < 300; second += 1) { await clock.advance(1_000); }
      assert.ok(done, 'the pass ends');
      await run;
    },
  };
}

test('after a reload the SSH sessions that were open are attached again, one call at a time, and tracked; one that the person closed or detached from is not, and the window closing them is not the person', async () => {
  const state = windowState();
  const before = startWindow(state);
  const [a, b, c, closed, detached] = [tab('h1', 'a'), tab('h1', 'b'), tab('h2', 'c'), tab('h1', 'closed'), tab('h2', 'detached')];
  [a, b, c, closed, detached].forEach(before.open);
  before.open(tab('wsl:Ubuntu', 'local'));
  before.close(closed, PERSON);
  before.close(detached, PROCESS, 0);
  [a, b, c].forEach((one) => { before.close(one, SHUTDOWN); });
  // A slow quit: the window lives on for a while after the editor closed its terminals.
  await before.clock.advance(GRACE_MS);

  const after = startWindow(state);
  await after.start();

  assert.deepEqual([...after.asked].sort(), ['a', 'b', 'c'], 'the three that the window closed, once each; never the local one, which the editor revives');
  assert.ok(after.asked.indexOf('a') < after.asked.indexOf('b'), 'the sessions of one host follow one another');
  assert.equal(after.flight.most, 1, 'never two calls, so never two dialogs');
  assert.deepEqual(after.tracked(), ['record:h1/a', 'record:h1/b', 'record:h2/c'], 'the reconnect follows them as after a click');
  assert.deepEqual(after.said, [], 'a success says nothing');
});

test('a process that dies as the PC restarts (an odd code just before the window is gone) keeps its session; the same end in a window that lives on forgets it', async () => {
  const state = windowState();
  const window = startWindow(state);
  window.open(tab('h1', 'a'));
  window.close(tab('h1', 'a'), PROCESS, 1_073_807_364);
  assert.deepEqual(window.tabs.list(), [tab('h1', 'a')], 'the next start still knows it when the window ends here');

  await window.clock.advance(GRACE_MS);
  assert.deepEqual(window.tabs.list(), []);
});

test('a decline ends its host for good: no other session of it is asked for, now or at the next start, and another host still is; an unanswered dialog ends the whole pass and keeps the hosts that were not asked', async () => {
  const state = windowState();
  const before = startWindow(state);
  [tab('h1', 'a'), tab('h1', 'b'), tab('h2', 'c')].forEach(before.open);

  const declined = startWindow(state, (one) => (one.hostEntryId === 'h1' ? { sentence: 'The human did not allow this grant.', changed: false, refused: 'refused' } : OPENED(one)));
  await declined.start();
  assert.deepEqual(declined.asked, ['a', 'c']);
  assert.deepEqual(declined.tabs.list(), [tab('h2', 'c')]);
  assert.equal(declined.said.length, 1, 'one notice for both sessions of the host');

  declined.open(tab('h3', 'd'));
  const ignored = startWindow(state, () => ({ sentence: 'Nobody answered.', changed: false, refused: 'unanswered' }));
  await ignored.start();
  // The start of the window, the sidebar and the sessions view each ask for the one pass.
  await ignored.start();
  assert.deepEqual([ignored.asked, ignored.said.length], [['c'], 1], 'the call of the other host waited in the lane and is not sent; the next one who asks starts no second pass and repeats no notice');
  assert.deepEqual(ignored.tabs.list(), [tab('h3', 'd')]);
});

test('a session that is open already (the person was faster, or only the extension host restarted) is not opened a second time', async () => {
  const state = windowState();
  startWindow(state).open(tab('h1', 'a'));
  const after = startWindow(state);
  after.open(tab('h1', 'a'));

  await after.start();

  assert.deepEqual([after.asked, after.tabs.list()], [[], [tab('h1', 'a')]], 'and the next start still knows it');
});

test('SSH tabs that lose their connections together ask creds one after another: beside each other creds refuses all but one as busy, and a refused reconnect is not tried again', async () => {
  const dir = ownedTemp('ssh-tabs-lane');
  await writeProbe(dir, 'lane', "export { reconnectInLane } from './modules/sessions/restore'; export { SessionsLane } from '../src/sessionsLane';");
  const restoreEditor = installEditor(recordingEditor());
  try {
    const { reconnectInLane, SessionsLane } = createRequire(__filename)(join(dir, 'modules', 'lane.js')) as { readonly reconnectInLane: (...args: unknown[]) => Promise<{ readonly kind: string }>; readonly SessionsLane: new (clock: Clock) => unknown };
    let standing = 0;
    // A creds with one place for a dialog: a second call while one stands is refused.
    const answer = async (args: Record<string, unknown>): Promise<unknown> => {
      standing += 1;
      const busy = standing > 1;
      await new Promise((resolve) => { setImmediate(resolve); });
      standing -= 1;

      return busy ? { kind: 'refused', error: 'Another request holds this window\'s dialog place.', hint: '' }
        : { kind: 'ok', body: { opened: true, reused: false, session: args.session, sessionMode: args.sessionMode, terminal: `vm [${String(args.session)}]`, window: { pid: 1, remote: '' } } };
    };
    const open = {
      client: { call: (_tool: string, args: Record<string, unknown>) => ({ result: answer(args) }) }, lane: new SessionsLane(new FastClock()),
      controller: { targetOf: (key: string) => ({ hostEntryId: 'h1', session: key }) }, reconnector: { stateOf: () => ({ phase: 'attaching' }) },
    };

    const kinds = await Promise.all(['a', 'b', 'c'].map(async (key) => (await reconnectInLane(open, {}, key)).kind));

    assert.deepEqual(kinds, ['opened', 'opened', 'opened']);
  } finally {
    restoreEditor();
  }
});

// ── The wiring: the real entry and the real sessions module, a fake creds MCP child ─────────────────────────────────────────────────────────────────────────

const FAKE = join(process.cwd(), 'src', 'test', 'fakeCredsMcp.mjs');
const base64 = (value: unknown): string => Buffer.from(JSON.stringify(value)).toString('base64');
const LIST = [{ id: 'h1', name: 'vm1', kind: 'ssh', folder: '' }, { id: 't1', name: 'work', kind: 'terminal', folder: '', command: 'tmux new -A -s work', dependsOn: ['vm1'] }];

/** The sessions bundle with a road to the fake child (the same replacement as in `theSessionsModuleEndsItsChildAtDeactivate.test.ts`). */
const roadTo = (record: string): Plugin => ({
  name: 'resolver-with-a-road',
  setup(build) {
    build.onLoad({ filter: /credsRoad\.ts$/ }, (args) => {
      const head = 'export function findCredsRoad(ports: RoadPorts): RoadAnswer {';
      const text = readFileSync(args.path, 'utf8');
      assert.ok(text.includes(head), 'the road resolver still has the signature that this test replaces');
      const road = JSON.stringify({ target: process.execPath, args: [FAKE, `--record=${record}`, `--list=${base64(LIST)}`, `--window-pid=${process.pid}`, '--tools=creds_list,creds_folders,creds_open_terminal,creds_end_session'] });

      return { contents: text.replace(head, `${head}\n  if (ports.platform !== '') { return { found: true, road: ${road}, envNames: [] }; }`), loader: 'ts' };
    });
  },
});

const linesOf = (file: string): readonly Record<string, unknown>[] => (existsSync(file) ? readFileSync(file, 'utf8').split('\n').filter((line) => line !== '').map((line) => JSON.parse(line) as Record<string, unknown>) : []);
const opensOf = (file: string): readonly Record<string, unknown>[] => linesOf(file).filter((line) => line.tool === 'creds_open_terminal');

/** What `activate` and its step set on a timer, run by the test: the delays tell them apart. */
interface Timer { readonly run: () => void; readonly ms: number }

const LONG = 1_000;

/** One start of a window with the real entry and the real sessions module. The entry's own timers (a second or more) are kept for the test; every shorter one, and the sessions module's, is real. */
async function startShell(name: string, ...remembered: OpenTab[]) {
  const dir = ownedTemp(name);
  const record = join(dir, 'record.jsonl');
  await writeShell(dir);
  mkdirSync(join(dir, 'modules'), { recursive: true });
  writeFileSync(join(dir, 'modules', 'sessions.js'), `globalThis[Symbol.for('coai.test.loaded')].push('sessions');\n${await bundleText('sessions', [roadTo(record)])}`);
  // The sidebar of this test only keeps the function; that the real one calls it after `menuReady` is in `theSidebarDrawsItsRealMenu.test.ts`.
  writeFileSync(join(dir, 'modules', 'sidebar.js'), 'exports.resolveSidebar = (...args) => { globalThis[Symbol.for("coai.test.startSessions")] = args[7]; };');
  const context = extensionContext(dir, 3);
  await (context.workspaceState as RecordMemento).update(OPEN_TABS_KEY, remembered);
  const note = join(dirname(join(dir, 'global-storage')), 'remsoftdev.creds-for-devs', 'endpoints', `window-${process.pid}.json`);
  mkdirSync(dirname(note), { recursive: true });
  writeFileSync(note, '{}');
  process.env['COAI_DATA_DIR'] = join(dir, 'data');
  mkdirSync(join(dir, 'data'));
  const holder = globalThis as unknown as Record<symbol, unknown>;
  holder[LOADED] = [];
  holder[Symbol.for('coai.shell')] = undefined;
  const editor = recordingEditor();
  let asked = false;
  let active = false;
  let starting = Promise.resolve();
  (editor.vscode.extensions as Record<string, unknown>).getExtension = () => ({ get isActive() { return active; }, activate: async () => { asked = true; await starting; active = true; } });
  const restoreEditor = installEditor(editor);
  const realSetTimeout = globalThis.setTimeout;
  const timers: Timer[] = [];
  /** Runs `work` with the entry's long timers kept in `timers`. */
  const keepingTimers = (work: () => void): void => {
    globalThis.setTimeout = ((run: () => void, ms: number) => (ms >= LONG ? timers.push({ run, ms }) : realSetTimeout(run, ms))) as unknown as typeof setTimeout;
    try { work(); } finally { globalThis.setTimeout = realSetTimeout; }
  };
  const entry = createRequire(__filename)(join(dir, 'extension.js')) as { readonly activate: (context: unknown) => unknown; readonly deactivate: () => Thenable<void> | undefined };
  keepingTimers(() => { entry.activate(context); });

  return {
    record, timers, loaded: () => holder[LOADED], credsRuns: () => asked,
    /** The one timer that waits fires. */
    fire: () => { const due = timers.splice(0); assert.equal(due.length, 1); keepingTimers(() => { due[0]?.run(); }); },
    /** The editor asks for the sidebar; the answer is what the sidebar starts after its menu. */
    showSidebar: async (): Promise<() => Promise<void>> => {
      await (editor.viewProviders.get('coai.panel') as { readonly resolveWebviewView: (...args: unknown[]) => Promise<void> }).resolveWebviewView({}, {}, {});

      return holder[Symbol.for('coai.test.startSessions')] as () => Promise<void>;
    },
    /** Creds takes its time to start, until the answer is called. */
    slowCreds: (): (() => void) => {
      let ready: () => void = () => undefined;
      starting = new Promise((resolve) => { ready = resolve; });

      return ready;
    },
    /** Waits until the start of creds is asked for; it may still be starting (`slowCreds`). */
    credsStarted: async (): Promise<void> => {
      for (let look = 0; look < 5_000 && !asked; look += 1) { await new Promise((resolve) => { realSetTimeout(resolve, 1); }); }
      assert.ok(asked, 'the start of creds is asked for');
    },
    /** Presses a command on the row of the session `work`, and the button of its question if it has one; the view is drawn first. */
    press: async (command: string): Promise<void> => {
      type Row = { readonly label: string; readonly children: readonly Row[] };
      const under = (rows: readonly Row[]): readonly Row[] => rows.flatMap((row) => [row, ...under(row.children)]);
      const view = editor.treeProviders.get('coai.sessions') as { readonly getChildren: () => Promise<readonly Row[]> };
      const row = under(await view.getChildren()).find((one) => one.label === 'work');
      assert.ok(row);
      assert.equal(asked, false, 'to draw the view does not start creds');
      (editor.vscode.window as Record<string, unknown>).showWarningMessage = (_title: string, _options: unknown, button?: string) => Promise.resolve(button);
      await editor.commands.get(command)?.(row);
    },
    remembered: () => (context.workspaceState as RecordMemento).get<readonly unknown[]>(OPEN_TABS_KEY),
    /** Waits for the first open call to creds. */
    opened: async (): Promise<void> => {
      for (let look = 0; look < 500 && opensOf(record).length === 0; look += 1) { await new Promise((resolve) => { realSetTimeout(resolve, 10); }); }
    },
    end: async (): Promise<void> => {
      try {
        await entry.deactivate();
      } finally {
        reapOurs(linesOf(record));
        restoreEditor();
        delete process.env['COAI_DATA_DIR'];
      }
    },
  };
}

test('the window starts and nobody opens anything of coai: the remembered session is attached by one attach-only call to creds for this window, and the sidebar that asks later makes no second one; with nothing remembered no module is loaded', async () => {
  const empty = await startShell('ssh-tabs-start-empty');
  try {
    empty.fire();
    assert.deepEqual([empty.credsRuns(), empty.loaded(), empty.timers], [false, [], []], 'nothing is remembered: creds is not started, no module is loaded, no more timer is set');
  } finally {
    await empty.end();
  }

  const shell = await startShell('ssh-tabs-start', tab('h1', 'work'));
  try {
    shell.fire();
    await shell.credsStarted();
    assert.equal(shell.credsRuns(), true, 'the start of the window alone starts creds, which does not start by itself in a window that does not show it');
    // The sidebar asks while the first pass is under way and the tab is still remembered: it makes no second open, and what it started has ended when its answer comes.
    const fromSidebar = (await shell.showSidebar())();
    assert.equal(shell.remembered()?.length, 1);
    await shell.opened();
    await fromSidebar;

    assert.deepEqual(opensOf(shell.record).map((line) => [line.entry, line.sessionMode]), [['h1', 'attach-only']], 'one open, and it can never make a session');
    assert.ok((linesOf(shell.record).find((line) => line.method === 'start')?.env as readonly string[]).includes('CREDS_WINDOW'), 'creds-mcp is told which window asks');
  } finally {
    await shell.end();
  }
});

test('a sidebar that is on screen at the start goes first: the step loads nothing before its menu, and attaches the sessions later only because the sidebar did not', async () => {
  const shell = await startShell('ssh-tabs-sidebar-first', tab('h1', 'work'));
  try {
    await shell.showSidebar();
    shell.fire();
    assert.deepEqual([shell.credsRuns(), shell.loaded()], [false, []], 'the menu is not ready yet, and the start of creds would hold it up');

    shell.fire();
    await shell.opened();
    assert.equal(opensOf(shell.record).length, 1);
  } finally {
    await shell.end();
  }
});

test('Attach and End pressed in a window where creds sleeps start creds first, and then ask it once', async () => {
  for (const [command, tool] of [['coai.attachSession', 'creds_open_terminal'], ['coai.endSession', 'creds_end_session']]) {
    const shell = await startShell('ssh-command-starts-creds');
    const calls = (): readonly unknown[] => linesOf(shell.record).filter((line) => line.tool === tool).map((line) => line.entry);
    const ready = shell.slowCreds();
    try {
      const pressed = shell.press(command);
      await shell.credsStarted();
      await new Promise((resolve) => { setTimeout(resolve, 100); });
      assert.deepEqual([shell.credsRuns(), calls()], [true, []], `${command}: creds is not asked before it has started`);
      ready();
      await pressed;

      assert.deepEqual(calls(), ['h1'], command);
    } finally {
      ready();
      await shell.end();
    }
  }
});

test('New starts creds first and does not answer with the read that failed while creds slept', async () => {
  const creds = { runs: false, read: undefined as boolean | undefined };
  const source = {
    items: () => { creds.read ??= creds.runs; return Promise.resolve(); },
    readFailure: () => (creds.read === false ? 'No CredsForDevs window answered.' : undefined),
    hostChoices: () => (creds.read === true ? [{ id: 'h1', name: 'one', folder: '' }] : []),
    refresh: () => { creds.read = undefined; },
  };
  await source.items();

  const answer = await hostsForNew(source, (work) => { assert.equal(creds.runs, false, 'the start of creds is shown as loading too'); return work; }, async () => { await Promise.resolve(); creds.runs = true; });

  assert.deepEqual(answer, { kind: 'hosts', hosts: [{ id: 'h1', name: 'one', folder: '' }] });
});

test('the window is closed while Attach waits for the start of creds: nothing is asked and no creds MCP is started afterwards', async () => {
  const shell = await startShell('ssh-attach-window-closed');
  const starts = (): number => linesOf(shell.record).filter((line) => line.method === 'start').length;
  const ready = shell.slowCreds();
  let pressed: Promise<void>;
  let before: number;
  try {
    pressed = shell.press('coai.attachSession');
    await shell.credsStarted();
    before = starts();
  } finally {
    await shell.end();
    ready();
  }
  await pressed;

  assert.deepEqual([starts(), opensOf(shell.record).length], [before, 0]);
});
