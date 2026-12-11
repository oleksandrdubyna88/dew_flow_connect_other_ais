import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { chmodSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, sep } from 'node:path';
import { test } from 'node:test';

import { ownedTemp } from './ownedTemp';
import { fakeEditor, fakePanel, loadPagesModule, pagesContext, type FakeEditor, type FakePanel } from './pagesHarness';
import { createRuntime } from '../runtimeState';
import { runPlanTree, type Capture } from '../plansServerRun';
import { MAX_DEPTH, MAX_PLANS, PlansHost, POLL_MS, QUIET_MS, READ_TIMEOUT_MS, type Disposable, type Entry, type PlansPorts, type RunResult, type Tracked } from '../plansPageHost';

/**
 * The host of the Plans page (v2 epoch 4 E5 s2 t1), RUN against a fake editor: a folder tree that is a plain object, a clock that only moves when a test moves it, a server that answers
 * what the test says, a panel that is shown and hidden by the test. Nothing here reads the host's source. Every behaviour has its check run on the host with the behaviour taken out (the
 * last test): a test that stays green then is not a test of it.
 */

type Tree = { [name: string]: Tree | 'file' };

const FEATURE = 'feature.yaml';
const SERVER = '/srv/coai-mcp';

interface Clock {
  readonly intervals: { ms: number; fire: () => void; live: boolean }[];
  readonly timeouts: { ms: number; fire: () => void; live: boolean }[];
}

interface Sent { type: string; [key: string]: unknown }

interface World {
  readonly host: PlansHost;
  readonly sent: Sent[];
  readonly runs: { executable: string; args: readonly string[]; ms: number }[];
  readonly clock: Clock;
  readonly watchers: { folder: string; fire: () => void; live: boolean }[];
  readonly panel: { visible: boolean; show: () => void; hide: () => void; close: () => void };
  readonly kept: { value: string[] };
  readonly answers: { next: () => RunResult | Promise<RunResult> };
  readonly dialog: { chosen: string | undefined };
  readonly ignored: { names: Set<string> };
  readonly gitRuns: { count: number };
  /** A listing the test holds: when `pause` answers a promise for a folder, the listing of that folder waits for it. */
  readonly listing: { pause: ((dir: string) => Promise<void> | undefined) | undefined };
  say: (message: Record<string, unknown>) => Promise<void>;
}

/** A path of the fake disk, written with `/` here and spelled as this machine joins it: the host joins folders with node:path, which uses `\\` on Windows. */
const at = (posix: string): string => posix.split('/').join(sep);

/** The entries of a folder of a fake disk (either separator). */
function walk(tree: Tree, path: string): Tree | undefined {
  let at: Tree | undefined = tree;
  for (const part of path.split(/[\\/]/u).filter((one) => one.length > 0)) {
    const next: Tree | 'file' | undefined = at?.[part];
    at = next === undefined || next === 'file' ? undefined : next;
  }

  return at;
}

const listOf = (tree: Tree, path: string): Entry[] => Object.entries(walk(tree, path) ?? {}).map(([name, value]) => ({ name, directory: value !== 'file' }));

const planAnswer = (status: string): string => JSON.stringify({ mode: 'plan-tree', featureDir: 'v2', valid: true, counts: { epochs: 1, epics: 0, stories: 0, tasks: 1 }, truncated: false, items: [{ path: 'v2', level: 'feature', status }], errors: [], notes: [] });
const ok = (output: string): RunResult => ({ code: 0, output });

function world(tree: Tree, options: { roots?: string[]; kept?: string[]; executable?: string } = {}): World {
  const sent: Sent[] = [];
  const runs: World['runs'] = [];
  const clock: Clock = { intervals: [], timeouts: [] };
  const watchers: World['watchers'] = [];
  const kept = { value: [...(options.kept ?? [])] };
  const answers: World['answers'] = { next: () => ok(planAnswer('open')) };
  const dialog: { chosen: string | undefined } = { chosen: undefined };
  const ignored = { names: new Set<string>() };
  const gitRuns = { count: 0 };
  const listing: World["listing"] = { pause: undefined };
  const closers: (() => void)[] = [];
  const viewListeners: (() => void)[] = [];
  const panel = {
    visible: true,
    show() { panel.visible = true; for (const listener of viewListeners) { listener(); } },
    hide() { panel.visible = false; for (const listener of viewListeners) { listener(); } },
    close() { for (const listener of closers) { listener(); } },
  };
  const tracked: Tracked = {
    get visible() { return panel.visible; },
    onDidChangeViewState: (listener) => { viewListeners.push(listener); return { dispose: () => undefined }; },
    onDidDispose: (listener) => { closers.push(listener); return { dispose: () => undefined }; },
  };
  const timer = (list: Clock['intervals'], ms: number, fire: () => void): Disposable => {
    const entry = { ms, fire, live: true };
    list.push(entry);

    return { dispose: () => { entry.live = false; } };
  };
  const ports: PlansPorts = {
    roots: () => options.roots ?? [at('/work')],
    list: async (dir) => { await listing.pause?.(dir); return listOf(tree, dir); },
    ignored: async (_root, candidates) => { gitRuns.count += 1; return new Set(candidates.filter((one) => ignored.names.has(one))); },
    executable: () => options.executable ?? SERVER,
    run: async (executable, args, ms) => { runs.push({ executable, args, ms }); return answers.next(); },
    kept: () => kept.value,
    keep: async (folders) => { kept.value = [...folders]; },
    chooseFolder: async () => dialog.chosen,
    watch: (folder, onChange) => {
      const entry = { folder, fire: onChange, live: true };
      watchers.push(entry);

      return { dispose: () => { entry.live = false; } };
    },
    every: (ms, fire) => timer(clock.intervals, ms, fire),
    after: (ms, fire) => timer(clock.timeouts, ms, fire),
    log: () => undefined,
  };
  const host = new PlansHost(ports);
  host.track(tracked);
  const say = (message: Record<string, unknown>): Promise<void> => host.handle(message, (answer) => { sent.push(answer as Sent); });

  return { host, sent, runs, clock, watchers, panel, kept, answers, dialog, ignored, gitRuns, listing, say };
}

const plansOf = (w: World): { path: string; label: string; kept: boolean }[] => (w.sent.filter((one) => one.type === 'plans').at(-1)?.['plans'] ?? []) as { path: string; label: string; kept: boolean }[];
const cutsOf = (w: World): { kind: string; limit: number }[] => (w.sent.filter((one) => one.type === 'plans').at(-1)?.['cuts'] ?? []) as { kind: string; limit: number }[];
const treesOf = (w: World): Sent[] => w.sent.filter((one) => one.type === 'tree');
const problemsOf = (w: World): string[] => w.sent.filter((one) => one.type === 'problem').map((one) => String(one['text']));
const liveTimers = (w: World): number => [...w.clock.intervals, ...w.clock.timeouts].filter((one) => one.live).length + w.watchers.filter((one) => one.live).length;
const settle = (): Promise<void> => new Promise((resolve) => { setImmediate(resolve); });

/** A plan folder: a `feature.yaml` and an epoch folder, as a real plan has. */
const plan = (): Tree => ({ [FEATURE]: 'file', 'epoch-1': { 'epoch.yaml': 'file' } });

test('the host finds the feature.yaml files of the open folders: at most 3 levels deep, never inside node_modules or an ignored folder; the plan folder is listed by path', async () => {
  const w = world({ work: { v2: plan(), docs: { guide: { a: { [FEATURE]: 'file', 'epoch.yaml': 'file' } } }, node_modules: { dep: plan() }, build: plan(), '.git': { x: plan() } } });
  w.ignored.names.add(at('/work/build'));
  await w.say({ type: 'ready' });

  assert.deepEqual(plansOf(w).map((one) => one.path), [at('/work/v2'), at('/work/docs/guide/a')], 'the plans of the folders, and none from node_modules, .git or an ignored folder');
  assert.deepEqual(cutsOf(w), [], 'a search that met no limit said it did');
  assert.equal(MAX_DEPTH, 3);
});

test('a plan 4 levels down is not listed and the cut is said with its limit; a plan at the 3rd level with no folder below it says nothing, and one with folders below it says the cut, since a plan may hold a plan', async () => {
  const deep = world({ work: { l1: { l2: { l3: { l4: plan() } } } } });
  await deep.say({ type: 'ready' });
  assert.deepEqual(plansOf(deep), []);
  assert.deepEqual(cutsOf(deep), [{ kind: 'depth', limit: 3 }], 'the cut by depth is not said with its limit');

  const edge = world({ work: { l1: { l2: { l3: { [FEATURE]: 'file', 'epoch.yaml': 'file' } } } } });
  await edge.say({ type: 'ready' });
  assert.deepEqual(plansOf(edge).map((one) => one.path), [at('/work/l1/l2/l3')], 'a plan at the 3rd level is inside the limit');
  assert.deepEqual(cutsOf(edge), []);

  const holds = world({ work: { l1: { l2: { l3: plan() } } } });
  await holds.say({ type: 'ready' });
  assert.deepEqual(plansOf(holds).map((one) => one.path), [at('/work/l1/l2/l3')]);
  assert.deepEqual(cutsOf(holds), [{ kind: 'depth', limit: 3 }], 'the folders of a plan at the last level were left unsearched and the cut was not said');
});

test('with 25 plans the first 20 are listed and the cut by count is said with its limit', async () => {
  const tree: Tree = {};
  for (let at = 0; at < 25; at += 1) {
    tree[`plan-${String(at).padStart(2, '0')}`] = plan();
  }
  const w = world({ work: tree });
  await w.say({ type: 'ready' });

  assert.equal(plansOf(w).length, MAX_PLANS);
  assert.equal(MAX_PLANS, 20);
  assert.deepEqual(plansOf(w).map((one) => one.path), Object.keys(tree).slice(0, 20).map((one) => at(`/work/${one}`)));
  assert.deepEqual(cutsOf(w), [{ kind: 'count', limit: 20 }]);

  const exact = world({ work: Object.fromEntries(Object.entries(tree).slice(0, 20)) });
  await exact.say({ type: 'ready' });
  assert.equal(plansOf(exact).length, 20);
  assert.deepEqual(cutsOf(exact), [], 'exactly 20 plans is not a cut');
});

test('the git question is asked once for each level of a folder, not once for each folder', async () => {
  const tree: Tree = {};
  for (let at = 0; at < 12; at += 1) {
    tree[`dir-${at}`] = { inner: { deeper: {} } };
  }
  const w = world({ work: tree });
  await w.say({ type: 'ready' });

  assert.ok(w.gitRuns.count <= MAX_DEPTH + 1, `${w.gitRuns.count} git questions for one folder`);
});

test('the person opens a plan by its path: the folder is kept in the workspace list, listed, selected and read with its path as ONE argument; a folder with no feature.yaml is refused and kept nowhere', async () => {
  const w = world({ work: {}, elsewhere: { 'my plan; touch pwned': plan(), empty: { x: 'file' } } });
  await w.say({ type: 'ready' });
  assert.deepEqual(plansOf(w), []);
  assert.equal(w.runs.length, 0, 'the server was started with no plan to read');

  w.dialog.chosen = '/elsewhere/empty';
  await w.say({ type: 'openByPath' });
  assert.match(problemsOf(w).at(-1) ?? '', /feature\.yaml/);
  assert.deepEqual(w.kept.value, []);
  assert.equal(w.runs.length, 0);

  w.dialog.chosen = '/elsewhere/my plan; touch pwned';
  await w.say({ type: 'openByPath' });
  assert.deepEqual(w.kept.value, ['/elsewhere/my plan; touch pwned']);
  assert.deepEqual(plansOf(w).map((one) => [one.path, one.kept]), [['/elsewhere/my plan; touch pwned', true]]);
  assert.deepEqual(w.runs.map((one) => one.args), [['--plan-tree', '/elsewhere/my plan; touch pwned', '--json']]);
  assert.equal(treesOf(w).length, 1);

  w.dialog.chosen = undefined;
  await w.say({ type: 'openByPath' });
  assert.equal(w.runs.length, 1, 'a dialog that was closed started the server');
});

test('a kept path is listed again by the next window that has this workspace, and a kept path whose plan is gone is not listed', async () => {
  const w = world({ work: {}, here: plan() }, { kept: ['/here', '/gone'] });
  await w.say({ type: 'ready' });

  assert.deepEqual(plansOf(w).map((one) => one.path), ['/here']);
  assert.deepEqual(w.kept.value, ['/here', '/gone'], 'the list the workspace keeps was changed by a read');

});

test('the server is started with --plan-tree, the folder as ONE argument of an argument list and a timeout of 20 seconds; the page gets the answer as an object', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });

  assert.deepEqual(w.runs, [{ executable: SERVER, args: ['--plan-tree', at('/work/v2'), '--json'], ms: READ_TIMEOUT_MS }]);
  assert.equal(READ_TIMEOUT_MS, 20_000);
  const tree = treesOf(w)[0];
  assert.equal(tree?.['folder'], at('/work/v2'));
  assert.equal((tree?.['tree'] as { mode: string }).mode, 'plan-tree');
});

test('a folder the page names that the host did not list is not read', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });
  const before = w.runs.length;

  for (const folder of ['/etc', '/work/v2/..', '--help', '', '/work/v2/epoch-1', 'v2']) {
    await w.say({ type: 'select', folder });
  }
  assert.equal(w.runs.length, before, 'the server was started for a folder that no list holds');
});

test('a message the host does not know is refused with the messages it takes, and opens no folder dialog', async () => {
  const w = world({ work: { v2: plan() } });
  w.dialog.chosen = at('/work/v2');
  await w.say({ type: 'ready' });
  const kept = [...w.kept.value];

  await assert.rejects(() => w.say({ type: 'openByPat' }), /the Plans host has no message "openByPat"; it takes ready, select, rescan, openByPath/);
  assert.deepEqual(w.kept.value, kept, 'an unknown message opened the folder dialog and kept what it chose');
});

test('exit 64 says to update the server; every other failure shows its own sentence, and the page keeps its last good answer', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });
  const sentences: string[] = [];
  const cases: RunResult[] = [
    { code: 64, output: '' },
    { code: 65, output: '' },
    { code: 74, output: '' },
    { code: 3, output: '' },
    { code: -1, output: '', ended: 'timeout' },
    { code: -1, output: '', ended: 'not-started' },
    ok('this is not json'),
  ];
  for (const one of cases) {
    w.answers.next = () => one;
    await w.say({ type: 'select', folder: at('/work/v2') });
    sentences.push(problemsOf(w).at(-1) ?? '');
  }

  w.answers.next = () => ok(JSON.stringify({ mode: 'something-else', items: [] }));
  await w.say({ type: 'select', folder: at('/work/v2') });
  assert.equal(problemsOf(w).at(-1), sentences.at(-1), 'an answer of another mode and text that is no JSON are the same failure');

  assert.match(sentences[0] ?? '', /update the server/i);
  assert.equal(new Set(sentences).size, sentences.length, 'two different failures show the same sentence');
  assert.match(sentences[4] ?? '', /20 seconds/);
  assert.match(sentences[5] ?? '', /install/i);
  assert.equal(treesOf(w).length, 1, 'a failure was sent as a tree');
  for (const sentence of sentences) {
    assert.ok(sentence.length > 20 && !/undefined|\[object/.test(sentence), `a sentence that is not one: ${sentence}`);
  }
});

test('with no server binary at all the page is told to install it, and nothing is started', async () => {
  const w = world({ work: { v2: plan() } }, { executable: '' });
  await w.say({ type: 'ready' });

  assert.equal(w.runs.length, 0);
  assert.match(problemsOf(w).at(-1) ?? '', /install/i);
});

test('while the page is visible a change of a plan file reads the tree again after 2 seconds of quiet, and many changes make ONE read', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });
  assert.equal(w.runs.length, 1);
  const watcher = w.watchers.find((one) => one.live);
  assert.equal(watcher?.folder, at('/work/v2'), 'the host watches the folder of the plan it shows');

  w.answers.next = () => ok(planAnswer('in-progress'));
  for (let at = 0; at < 200; at += 1) {
    watcher?.fire();
  }
  const waiting = w.clock.timeouts.filter((one) => one.live);
  assert.equal(waiting.length, 1, 'two hundred changes left more than one quiet timer');
  assert.equal(waiting[0]?.ms, QUIET_MS);
  assert.equal(QUIET_MS, 2000);
  assert.equal(w.runs.length, 1, 'the tree was read before the quiet time ended');

  waiting[0]?.fire();
  await settle();
  assert.equal(w.runs.length, 2);
  assert.equal(treesOf(w).length, 2);
});

test('a poll every 30 seconds sees a change that is only in the database: two answers that differ in one status and no file event between them give the page the second tree', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });
  const poll = w.clock.intervals.find((one) => one.live);
  assert.equal(poll?.ms, POLL_MS);
  assert.equal(POLL_MS, 30_000);

  w.answers.next = () => ok(planAnswer('in-progress'));
  poll?.fire();
  await settle();

  assert.deepEqual(treesOf(w).map((one) => ((one['tree'] as { items: { status: string }[] }).items[0] as { status: string }).status), ['open', 'in-progress']);
});

test('a poll that finds the same answer sends nothing, and a poll does not start while a read runs', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });
  const poll = w.clock.intervals.find((one) => one.live);

  poll?.fire();
  await settle();
  assert.equal(w.runs.length, 2, 'the poll did not read');
  assert.equal(treesOf(w).length, 1, 'the same answer was sent again and the page would draw it again');

  let release: (value: RunResult) => void = () => undefined;
  w.answers.next = () => new Promise<RunResult>((resolve) => { release = resolve; });
  poll?.fire();
  poll?.fire();
  poll?.fire();
  assert.equal(w.runs.length, 3, 'a poll started while a read was running');
  release(ok(planAnswer('open')));
  await settle();
});

/** Whether a process with this pid is still there (signal 0 only asks). */
function alive(pid: number): boolean {
  try {
    process.kill(pid, 0);

    return true;
  } catch {
    return false;
  }
}

async function until(done: () => boolean, ms: number): Promise<void> {
  const deadline = Date.now() + ms;
  while (!done() && Date.now() < deadline) {
    await new Promise((resolve) => { setTimeout(resolve, 20); });
  }
}

test('the reader runs through the shared launcher with the tree kill, as an argument list and with no shell', async () => {
  const calls: unknown[][] = [];
  const spy = (async (...args: unknown[]) => { calls.push(args); return { code: 0, output: '' }; }) as unknown as Capture;

  await runPlanTree('/srv/coai-mcp', ['--plan-tree', '/work/my plan', '--json'], READ_TIMEOUT_MS, { COAI_DATA_DIR: '/d' }, spy);

  const [executable, args, shell, ms, , env, , options] = calls[0] ?? [];
  assert.equal(executable, '/srv/coai-mcp');
  assert.deepEqual(args, ['--plan-tree', '/work/my plan', '--json'], 'the folder is one argument');
  assert.equal(shell, false, 'a shell line');
  assert.equal(ms, READ_TIMEOUT_MS);
  assert.deepEqual(env, { COAI_DATA_DIR: '/d' });
  assert.equal((options as { killTree?: boolean } | undefined)?.killTree, true, 'a reader that hangs would be killed without its tree');
});

test('a reader that hangs is killed at its limit by the real launcher, and it is gone before the next poll starts another', async () => {
  const folder = ownedTemp('plans-hung-reader');
  const reader = join(folder, 'hung-reader.js');
  // It writes its pid and then waits for ever: a coai-mcp stuck on a locked database looks like this from outside.
  writeFileSync(reader, 'require("node:fs").writeFileSync(process.env.PID_FILE, String(process.pid)); setInterval(() => {}, 1000);\n');
  const pids: number[] = [];
  const aliveAtStart: number[] = [];
  const LIMIT_MS = 400;
  const w = world({ work: { v2: plan() } });
  w.answers.next = async () => {
    aliveAtStart.push(...pids.filter(alive));
    const pidFile = join(folder, `pid-${pids.length}`);
    const answer = runPlanTree(process.execPath, [reader, '--plan-tree', '/work/v2', '--json'], LIMIT_MS, { PID_FILE: pidFile });
    await until(() => existsSync(pidFile) && readFileSync(pidFile, 'utf8').length > 0, 5_000);
    pids.push(Number(readFileSync(pidFile, 'utf8')));

    return answer;
  };
  try {
    await w.say({ type: 'ready' });
    assert.equal(pids.length, 1, 'the reader did not start');
    assert.match(problemsOf(w).at(-1) ?? '', /did not answer within/, 'a reader past its limit is not said to have timed out');
    const killedAt = Date.now();
    await until(() => !alive(pids[0] ?? 0), 5_000);
    assert.equal(alive(pids[0] ?? 0), false, 'the hung reader outlived its limit');
    assert.ok(Date.now() - killedAt < POLL_MS, 'the hung reader was gone only after the time of a poll');

    w.clock.intervals.find((one) => one.live)?.fire();
    await until(() => pids.length === 2 && w.runs.length === 2, 5_000);
    await until(() => !alive(pids[1] ?? 0), 5_000);
    assert.equal(pids.length, 2, 'the poll did not read again');
    assert.deepEqual(aliveAtStart, [], 'a poll started a reader while the one before was still running');
  } finally {
    for (const pid of pids.filter(alive)) {
      process.kill(pid, 'SIGKILL');
    }
  }
});

test('a hidden page watches nothing, polls nothing and starts no process; shown again it reads once and watches again', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });
  assert.ok(liveTimers(w) >= 2);

  w.panel.hide();
  assert.equal(liveTimers(w), 0, 'a hidden page left a watcher, a poll or a quiet timer');
  const runs = w.runs.length;
  const gits = w.gitRuns.count;
  for (const entry of [...w.clock.intervals, ...w.clock.timeouts, ...w.watchers]) {
    if ('fire' in entry) { entry.fire(); }
  }
  await settle();
  assert.equal(w.runs.length, runs, 'a hidden page started the server');
  assert.equal(w.gitRuns.count, gits, 'a hidden page started git');

  w.panel.show();
  await settle();
  assert.ok(liveTimers(w) >= 2, 'a page shown again did not watch again');
  assert.equal(w.runs.length, runs + 1, 'a page shown again did not read once');

  w.panel.close();
  assert.equal(liveTimers(w), 0, 'a closed page left a watcher or a poll');
});

test('a change during a read is not lost: one more read follows it', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });
  let release: (value: RunResult) => void = () => undefined;
  w.answers.next = () => new Promise<RunResult>((resolve) => { release = resolve; });

  const poll = w.clock.intervals.find((one) => one.live);
  poll?.fire();
  w.watchers.find((one) => one.live)?.fire();
  w.clock.timeouts.filter((one) => one.live).at(-1)?.fire();
  assert.equal(w.runs.length, 2, 'the change started a second read while one was running');
  w.answers.next = () => ok(planAnswer('done'));
  release(ok(planAnswer('open')));
  await settle();
  await settle();
  assert.equal(w.runs.length, 3, 'the change that came during the read was lost');
  assert.equal(((treesOf(w).at(-1)?.['tree'] as { items: { status: string }[] }).items[0] as { status: string }).status, 'done');
});

test('selecting another plan reads it, watches it and drops the answer of the one before; a page that loads again is sent everything again', async () => {
  const w = world({ work: { a: plan(), b: plan() } });
  await w.say({ type: 'ready' });
  assert.deepEqual(w.runs.map((one) => one.args[1]), [at('/work/a')]);

  await w.say({ type: 'select', folder: at('/work/b') });
  assert.deepEqual(w.runs.map((one) => one.args[1]), [at('/work/a'), at('/work/b')]);
  assert.deepEqual(w.watchers.filter((one) => one.live).map((one) => one.folder), [at('/work/b')]);

  const before = w.sent.length;
  await w.say({ type: 'ready' });
  assert.ok(w.sent.slice(before).some((one) => one.type === 'tree' && one['folder'] === at('/work/b')), 'a page that loaded again was not sent the tree it had');
});


test('a new selection is told to the page BEFORE the tree of the plan it names, so the page takes that tree', async () => {
  const w = world({ work: { a: plan(), b: plan() } });
  await w.say({ type: 'ready' });
  const from = w.sent.length;

  await w.say({ type: 'select', folder: at('/work/b') });

  const after = w.sent.slice(from);
  const told = after.findIndex((one) => one.type === 'plans' && one['selected'] === at('/work/b'));
  const tree = after.findIndex((one) => one.type === 'tree' && one['folder'] === at('/work/b'));
  assert.ok(told >= 0, 'the page was never told that b is selected, so it keeps a and drops the tree of b');
  assert.ok(tree > told, 'the tree of b came before the page knew b was selected');
});

test('a plan chosen again is sent its tree again, even when a newer read that is not forced brings the same answer', async () => {
  const w = world({ work: { a: plan(), b: plan() } });
  await w.say({ type: 'ready' });
  await w.say({ type: 'select', folder: at('/work/b') });
  await w.say({ type: 'select', folder: at('/work/a') });
  const waiting: ((result: RunResult) => void)[] = [];
  w.answers.next = () => new Promise<RunResult>((resolve) => { waiting.push(resolve); });
  const from = w.sent.length;

  // b again: the page clears its tree of b, and the forced read of b runs; a change of the view starts a newer read that is not forced.
  const again = w.say({ type: 'select', folder: at('/work/b') });
  for (let n = 0; n < 50 && waiting.length < 1; n += 1) {
    await settle();
  }
  w.panel.show();
  for (let n = 0; n < 50 && waiting.length < 2; n += 1) {
    await settle();
  }
  assert.equal(waiting.length, 2, 'the forced read and the newer read run at once');
  waiting[0]?.(ok(planAnswer('open')));
  waiting[1]?.(ok(planAnswer('open')));
  await again;
  await settle();
  await settle();

  assert.ok(w.sent.slice(from).some((one) => one.type === 'tree' && one['folder'] === at('/work/b')), 'the page cleared b and was never sent its tree again: the answer was taken as already delivered');
});

test('the plans are listed shallow ones first across the open folders: a plan at the top of the second folder is not cut for the deep plans of the first', async () => {
  const deep: Tree = {};
  for (let n = 1; n <= MAX_PLANS; n += 1) {
    deep[`p${n}`] = { x: plan() };
  }
  const w = world({ a: deep, b: plan() }, { roots: [at('/a'), at('/b')] });

  await w.say({ type: 'ready' });

  const listed = plansOf(w).map((one) => one.path);
  assert.equal(listed[0], at('/b'), 'the plan at the top of the second folder is the shallowest');
  assert.equal(listed.length, MAX_PLANS);
  assert.deepEqual(cutsOf(w), [{ kind: 'count', limit: MAX_PLANS }]);
});

test('a read that ends after a newer read of the same plan never replaces the newer answer', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });
  const waiting: ((result: RunResult) => void)[] = [];
  w.answers.next = () => new Promise<RunResult>((resolve) => { waiting.push(resolve); });

  const poll = w.clock.intervals.find((one) => one.live);
  poll?.fire();
  const rescan = w.say({ type: 'rescan' });
  // The rescan lists the folders again before it reads; a bounded wait for its read to start.
  for (let n = 0; n < 50 && waiting.length < 2; n += 1) {
    await settle();
  }
  assert.equal(waiting.length, 2, 'two reads run at once: the poll and the rescan');
  const before = treesOf(w).length;
  waiting[1]?.(ok(planAnswer('done')));
  await rescan;
  waiting[0]?.(ok(planAnswer('in-progress')));
  await settle();
  await settle();

  const trees = treesOf(w).slice(before).map((one) => ((one['tree'] as { items: { status: string }[] }).items[0] as { status: string }).status);
  assert.deepEqual(trees, ['done'], 'the older read, which ended last, replaced the newer tree');
});

/** Settles until `done`, at most 50 turns. */
async function settled(done: () => boolean): Promise<void> {
  for (let n = 0; n < 50 && !done(); n += 1) {
    await settle();
  }
}

/** A gate of the fake disk: the first listing of `folder` waits until `open()`. */
function holdFirst(w: World, folder: string): { open: () => void; held: () => boolean } {
  let open: () => void = () => undefined;
  let held = false;
  w.listing.pause = (dir) => {
    if (held || dir !== folder) {
      return undefined;
    }
    held = true;

    return new Promise<void>((resolve) => { open = resolve; });
  };

  return { open: () => { open(); }, held: () => held };
}

test('a plan inside a plan is listed too: a feature.yaml at the top of an open folder does not hide the plans below it', async () => {
  const w = world({ work: { [FEATURE]: 'file', team: plan(), docs: { guide: plan() } } });
  await w.say({ type: 'ready' });

  assert.deepEqual(plansOf(w).map((one) => one.path), [at('/work'), at('/work/team'), at('/work/docs/guide')], 'the search stopped at the plan at the top of the folder');
});

test('a page hidden while the search lists the folders asks git nothing and reads nothing; shown again, it searches and reads once', async () => {
  const w = world({ work: { v2: plan(), docs: { a: plan() } } });
  const gate = holdFirst(w, at('/work'));
  const ready = w.say({ type: 'ready' });
  await settled(gate.held);
  w.panel.hide();
  gate.open();
  await ready;
  await settle();
  assert.equal(w.gitRuns.count, 0, 'a hidden page started git for a search');
  assert.equal(w.runs.length, 0, 'a hidden page started the server');

  w.panel.show();
  await settled(() => w.runs.length > 0);
  await settle();
  assert.deepEqual(plansOf(w).map((one) => one.path), [at('/work/v2'), at('/work/docs/a')], 'a page shown again did not search again');
  assert.equal(w.runs.length, 1, 'a page shown again did not read once');
});

test('a selection that comes while the page is hidden starts no read; shown again, the page reads the plan it selected', async () => {
  const w = world({ work: { a: plan(), b: plan() } });
  await w.say({ type: 'ready' });
  w.panel.hide();
  const runs = w.runs.length;

  await w.say({ type: 'select', folder: at('/work/b') });
  assert.equal(w.runs.length, runs, 'a hidden page started the server for a selection');

  w.panel.show();
  await settle();
  assert.deepEqual(w.runs.slice(runs).map((one) => one.args[1]), [at('/work/b')]);
});

test('a slow search that started before a plan was opened by path does not take that plan away', async () => {
  const w = world({ work: { a: plan() }, elsewhere: { x: plan(), b: plan() } }, { kept: ['/elsewhere/x'] });
  await w.say({ type: 'ready' });
  const gate = holdFirst(w, '/elsewhere/x');
  const older = w.say({ type: 'rescan' });
  await settled(gate.held);

  w.dialog.chosen = '/elsewhere/b';
  await w.say({ type: 'openByPath' });
  gate.open();
  await older;
  await settle();

  const told = w.sent.filter((one) => one.type === 'plans').at(-1);
  assert.equal(told?.['selected'], '/elsewhere/b', 'the older search, which ended last, chose another plan');
  assert.ok(plansOf(w).some((one) => one.path === '/elsewhere/b'), 'the older search, which ended last, listed the plans without the one opened');
});

test('a plan opened by path is read only after the page was told it is selected, also when a poll comes during the search', async () => {
  const w = world({ work: { a: plan() }, elsewhere: { b: plan() } });
  await w.say({ type: 'ready' });
  const gate = holdFirst(w, at('/work'));
  w.dialog.chosen = '/elsewhere/b';
  const from = w.sent.length;
  const runs = w.runs.length;
  const opened = w.say({ type: 'openByPath' });
  await settled(gate.held);

  w.clock.intervals.find((one) => one.live)?.fire();
  await settle();
  gate.open();
  await opened;
  await settle();

  const after = w.sent.slice(from);
  const told = after.findIndex((one) => one.type === 'plans' && one['selected'] === '/elsewhere/b');
  const first = after.findIndex((one) => one.type === 'tree' && one['folder'] === '/elsewhere/b');
  assert.ok(told >= 0 && first > told, 'the tree of b reached the page before the page knew b was selected, so the page dropped it and the host took it as delivered');
  assert.ok(w.runs.slice(runs).some((one) => one.args[1] === '/elsewhere/b'), 'b was never read');
});

test('a read that threw does not stop the same tree from clearing the error: the next good answer is sent', async () => {
  const w = world({ work: { v2: plan() } });
  await w.say({ type: 'ready' });
  const poll = w.clock.intervals.find((one) => one.live);

  w.answers.next = () => Promise.reject(new Error('the port broke'));
  poll?.fire();
  await settle();
  assert.match(problemsOf(w).at(-1) ?? '', /could not be read: the port broke/);
  const trees = treesOf(w).length;

  w.answers.next = () => ok(planAnswer('open'));
  poll?.fire();
  await settle();
  assert.equal(treesOf(w).length, trees + 1, 'the good answer after a thrown error was taken as already sent, so the error stays on the page');
});

// ---- the page in its module: the real list of pages, the real ports, a fake editor and a stub server ------------------------------------------------------------------------------

const manifest = JSON.parse(readFileSync(join(process.cwd(), 'package.json'), 'utf8')) as { contributes: { commands: { command: string }[]; menus: Record<string, { command: string; when: string }[]> } };

/** A panel of the fake editor that also says whether it is shown and tells when that changes, as a real panel does. */
function shownPanel(editor: FakeEditor): { shown: () => FakePanel | undefined; show: (on: boolean) => void } {
  const listeners: (() => unknown)[] = [];
  let visible = true;
  (editor.vscode['window'] as Record<string, unknown>)['createWebviewPanel'] = (type: string, title: string, _column: unknown, options: Record<string, unknown>) => {
    const panel = Object.assign(fakePanel(type, title, options), { onDidChangeViewState: (listener: () => unknown) => { listeners.push(listener); return { dispose: () => undefined }; } });
    Object.defineProperty(panel, 'visible', { get: () => visible });
    editor.panels.push(panel);

    return panel;
  };

  return { shown: () => editor.panels[0], show: (on) => { visible = on; for (const listener of listeners) { listener(); } } };
}

test('the page id plans is in the list of the pages module, and the menu command and coai.openPage both open it as one panel, shown again by the second call', async () => {
  const editor = fakeEditor();
  shownPanel(editor);
  const pages = await loadPagesModule(editor, false);
  const context = pagesContext();

  await pages.command(context, 'coai.openPage', ['plans']);
  await pages.command(context, 'coai.showPlans', []);
  await pages.command(context, 'coai.openPage', ['plans']);

  assert.equal(editor.panels.length, 1);
  assert.equal(editor.panels[0]?.title, 'Plans');
  assert.equal(editor.panels[0]?.reveals, 2);
  assert.match(editor.panels[0]?.webview.html ?? '', /dist\/pages\/plans\.js/);
  await assert.rejects(async () => pages.command(context, 'coai.openPage', ['nope']), /plans/, 'the refusal does not name the page that is there');
});

test('a menu entry of the sidebar and one command open the page: package.json declares both, and the sidebar view menu has the entry', () => {
  assert.ok(manifest.contributes.commands.some((one) => one.command === 'coai.showPlans'), 'package.json declares no coai.showPlans');
  const entry = manifest.contributes.menus['view/title']?.find((one) => one.command === 'coai.showPlans');
  assert.equal(entry?.when, 'view == coai.panel', 'the sidebar view has no menu entry for the Plans page');
});

test('through the real ports: the page says ready, the host lists the plan under the open folder, runs the stub server with the folder as one argument and the page gets the tree; hidden, its poll is cancelled', { skip: process.platform === 'win32' }, async () => {
  const dir = ownedTemp('plans-module');
  const work = join(dir, 'work');
  mkdirSync(join(work, 'my plan', 'epoch-1'), { recursive: true });
  writeFileSync(join(work, 'my plan', 'feature.yaml'), 'id: x\n');
  const storage = join(dir, 'global');
  mkdirSync(storage, { recursive: true });
  const server = join(storage, 'coai-mcp');
  writeFileSync(server, '#!/bin/sh\nprintf \'%s\\n\' "$@" > "$0.args"\ncat "$0.answer"\n');
  chmodSync(server, 0o755);
  writeFileSync(server + '.answer', planAnswer('in-progress'));
  const runtime = createRuntime();
  const holder = globalThis as unknown as Record<symbol, unknown>;
  holder[Symbol.for('coai.shell')] = { runtime: () => runtime, module: () => Promise.reject(new Error('no module here')) };
  // The real ports poll with the global interval: every interval of the poll's length is recorded, and whether it was cleared, so hiding the page is SEEN to cancel the poll.
  const polls: { id: unknown; cleared: boolean }[] = [];
  const timers = globalThis as unknown as { setInterval: (...args: unknown[]) => unknown; clearInterval: (id: unknown) => void };
  const realInterval = timers.setInterval;
  const realClear = timers.clearInterval;
  timers.setInterval = (...args: unknown[]) => { const id = realInterval(...args); if (args[1] === POLL_MS) { polls.push({ id, cleared: false }); } return id; };
  timers.clearInterval = (id: unknown) => { for (const one of polls) { if (one.id === id) { one.cleared = true; } } realClear(id); };
  try {
    const editor = fakeEditor();
    const view = shownPanel(editor);
    const watched: string[] = [];
    editor.vscode['workspace'] = {
      workspaceFolders: [{ uri: { fsPath: work } }],
      createFileSystemWatcher: (pattern: { base: { fsPath: string } }) => { watched.push(pattern.base.fsPath); return { onDidChange: () => ({ dispose: () => undefined }), onDidCreate: () => ({ dispose: () => undefined }), onDidDelete: () => ({ dispose: () => undefined }), dispose: () => undefined }; },
    };
    editor.vscode['RelativePattern'] = class { constructor(readonly base: { fsPath: string }, readonly pattern: string) {} };
    const kept: Record<string, unknown> = {};
    const context = { ...pagesContext(), globalStorageUri: (editor.vscode['Uri'] as { file: (p: string) => unknown }).file(storage), workspaceState: { get: (key: string, fallback: unknown) => kept[key] ?? fallback, update: async (key: string, value: unknown) => { kept[key] = value; } } };
    const pages = await loadPagesModule(editor, false);

    await pages.command(context, 'coai.openPage', ['plans']);
    const panel = view.shown();
    assert.ok(panel !== undefined);
    await panel.say({ type: 'ready' });

    const plans = panel.posted.find((one) => (one as { type: string }).type === 'plans') as { plans: { path: string; label: string }[]; cuts: unknown[] };
    assert.deepEqual(plans.plans.map((one) => [one.path, one.label]), [[join(work, 'my plan'), 'my plan']]);
    assert.deepEqual(plans.cuts, []);
    assert.deepEqual(readFileSync(server + '.args', 'utf8').split('\n').filter((one) => one.length > 0), ['--plan-tree', join(work, 'my plan'), '--json']);
    assert.equal((panel.posted.find((one) => (one as { type: string }).type === 'tree') as { folder: string }).folder, join(work, 'my plan'));
    assert.deepEqual(watched, [join(work, 'my plan')]);

    assert.equal(polls.length, 1, 'a visible page did not start its poll through the real ports');
    assert.equal(polls[0]?.cleared, false);
    view.show(false);
    assert.ok(polls.every((one) => one.cleared), 'a hidden page left its poll running');
    const before = panel.posted.length;
    await new Promise((resolve) => { setTimeout(resolve, 50); });
    assert.equal(panel.posted.length, before, 'a hidden page was sent something');
  } finally {
    timers.setInterval = realInterval;
    timers.clearInterval = realClear;
    for (const one of polls) {
      realClear(one.id);
    }
    holder[Symbol.for('coai.shell')] = undefined;
  }
});
