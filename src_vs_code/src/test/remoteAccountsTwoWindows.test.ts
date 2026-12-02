import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { agyBlocksInMemory } from '../remoteAccountsAgyBlocks';
import { AccountsDriver } from '../remoteAccountsDriver';
import { FIRST_DELAY_MS, ROUND_GAP_MS, STATE_KEY, accountsHosts } from '../remoteAccountsRound';
import { TableModel, blockOf, tableModel } from '../remoteAccountsTable';
import { readableOf } from '../remoteHosts';
import { LOOK_AFTER_MS, LOOK_AGAIN_MS, lookSoon, touchesRefusals } from '../remoteHostsLook';
import type { LookSoon } from '../remoteHostsLook';
import type { LiveTerminal } from '../terminalSource';
import { Backing, FakeDisk, Window, instant, windowOver } from './hostsFakes';
import { claudeFound, terminal } from './roundFakes';

/**
 * F1: the tab of another window follows (todo/PLAN_accounts_tab_follow_ups_after_r12.md, section 5, layer 2). Two windows over ONE `Backing` and
 * ONE `FakeDisk`; each has an `AccountsDriver` over its own keeper, bound as `remoteAccountsHost.ts` binds it, and the real `lookSoon`, which the disk's
 * `onChange` nudges as the watch of the folder does. The fake clock is shared. A window's view of `globalState` is stale until the test calls its
 * `sync()`: that is the row's copy arriving.
 *
 * <p>Each test asserts the OLD page first (the R12 symptom: the press is done, the other window has not looked), then moves the clock by the look's
 * wait and asserts the new one. Without the look the second assertion is red. What these tests do NOT prove: that the editor reports a file change
 * (F1-H1 and F1-H2 do, in a real editor), and what the wiring in `remoteSessionHost.ts` does (F1-S1, a scan).</p>
 */

interface Task {
  readonly at: number;
  readonly ms: number;
  readonly run: () => void;
  readonly owner: string;
  readonly kind: 'look' | 'round';
  cleared: boolean;
  fired: boolean;
}

/** One side of the rig: a window, its driver, its look and the page it draws. */
interface Peer {
  readonly name: string;
  readonly window: Window;
  readonly driver: AccountsDriver;
  readonly look: LookSoon;
  readonly terminals: LiveTerminal[];
  /** The hosts this window called, and the door's questions, in order, as `may h` and `call h`. */
  readonly events: string[];
  readonly looks: { count: number };
  /** The page this window draws now: the last model that `redraw` made. */
  page: TableModel | undefined;
  /** The held call of a host: set by a test to hold the call open. */
  hold: ((host: string) => Promise<void>) | undefined;
}

interface Rig {
  readonly backing: Backing;
  readonly disk: FakeDisk;
  /** A window that joins now, as `bindTerminalAccounts` binds it: the driver reads once. */
  readonly join: (name: string, hosts: readonly string[]) => Promise<Peer>;
  /** Lets what is queued finish; the fakes do no I/O, so a few macrotasks are enough. */
  readonly settle: () => Promise<void>;
  /** Moves the fake clock, firing every timer that falls due, each followed by a settle. */
  readonly advance: (ms: number) => Promise<void>;
  /** The round timers of a window that are armed now. */
  readonly rounds: (peer: Peer) => Task[];
  /** The look timers armed now, of every window. */
  readonly pendingLooks: () => Task[];
  readonly now: () => number;
}

/** The names the host half gives the files of the folder: what `touchesRefusals` is asked with, as the host asks it. */
const NAMES = { file: 'refused.json', markerPrefix: 'unsure-', withdrawnPrefix: 'withdrawn-' };

async function settle(): Promise<void> {
  for (let n = 0; n < 40; n += 1) {
    await instant();
  }
}

/** The fake clock, shared by every window, and the timers on it. */
interface Clock {
  readonly tasks: Task[];
  readonly timerOf: (owner: string, kind: Task['kind']) => (ms: number, run: () => void) => Task;
  readonly clear: (handle: unknown) => void;
  readonly advance: (ms: number) => Promise<void>;
  readonly now: () => number;
}

function clockOver(): Clock {
  const tasks: Task[] = [];
  const clock = { now: 1_000_000 };
  const timerOf: Clock['timerOf'] = (owner, kind) => (ms, run) => {
    const task: Task = { at: clock.now + ms, ms, run, owner, kind, cleared: false, fired: false };
    tasks.push(task);

    return task;
  };
  const advance = async (ms: number): Promise<void> => {
    const target = clock.now + ms;
    for (;;) {
      const due = tasks.filter((one) => !one.cleared && !one.fired && one.at <= target).sort((a, b) => a.at - b.at)[0];
      if (due === undefined) {
        break;
      }
      clock.now = Math.max(clock.now, due.at);
      due.fired = true;
      due.run();
      await settle();
    }
    clock.now = target;
    await settle();
  };

  return { tasks, timerOf, clear: (handle) => { (handle as Task).cleared = true; }, advance, now: () => clock.now };
}

/** The driver of a window, bound as `remoteAccountsHost.ts` binds it: over the window's own keeper, the fake clock and a call that only records. */
function driverOf(window: Window, clock: Clock, name: string, peer: () => Peer): AccountsDriver {
  const keeper = window.keeper;

  return new AccountsDriver({
    test: false,
    live: () => peer().terminals,
    permitted: async () => typeof (await keeper.permission()) === 'object',
    may: (host) => { peer().events.push(`may ${host}`); return keeper.may('round', host); },
    standings: () => keeper.standings(),
    call: async (host) => {
      peer().events.push(`call ${host}`);
      await peer().hold?.(host);

      return { kind: 'answered', code: 0, stdout: JSON.stringify({ host }) };
    },
    parse: (run) => claudeFound(`${(JSON.parse(run.stdout) as { host: string }).host}@example.test`),
    now: clock.now,
    setTimer: clock.timerOf(name, 'round'),
    clearTimer: clock.clear,
    landed: () => { void redraw(peer()); },
    log: () => undefined,
    agy: agyBlocksInMemory(),
    readState: () => window.view.get(STATE_KEY),
    door: keeper,
    canBeShown: () => undefined,
  });
}

/** The look of a window, as the host binds it: the change signal calls the driver and draws the page again (`bindTerminalAccounts`). */
function lookOf(clock: Clock, name: string, driver: AccountsDriver, peer: () => Peer): LookSoon {
  return lookSoon({
    look: () => { peer().looks.count += 1; void driver.changed(); void redraw(peer()); },
    setTimer: clock.timerOf(name, 'look'),
    clearTimer: clock.clear,
  });
}

/** A window joins, as `bindTerminalAccounts` binds it: its driver reads once, and the page is drawn. */
async function joinOver(shared: { readonly backing: Backing; readonly disk: FakeDisk; readonly clock: Clock; readonly peers: Peer[] }, name: string, hosts: readonly string[]): Promise<Peer> {
  const window = windowOver(shared.backing, shared.disk);
  const self: { current?: Peer } = {};
  const peer = (): Peer => self.current as Peer;
  const terminals = hosts.map((host) => terminal(host));
  const events: string[] = [];
  const looks = { count: 0 };
  const driver = driverOf(window, shared.clock, name, peer);
  const look = lookOf(shared.clock, name, driver, peer);
  const made: Peer = { name, window, driver, look, terminals, events, looks, page: undefined, hold: undefined };
  self.current = made;
  shared.peers.push(made);
  await driver.changed();
  await redraw(made);
  await settle();

  return made;
}

function rig(): Rig {
  const shared = { backing: new Backing(), disk: new FakeDisk(), clock: clockOver(), peers: [] as Peer[] };
  // What a watch of the folder does: a change of a file that carries a decision nudges every window; the lock and the beside-files do not.
  shared.disk.onChange = (name) => { if (touchesRefusals(name, NAMES)) { for (const one of shared.peers) { one.look.nudge(); } } };
  const { tasks } = shared.clock;

  return {
    backing: shared.backing,
    disk: shared.disk,
    join: (name, hosts) => joinOver(shared, name, hosts),
    settle,
    advance: shared.clock.advance,
    rounds: (peer) => tasks.filter((one) => one.owner === peer.name && one.kind === 'round' && !one.cleared && !one.fired),
    pendingLooks: () => tasks.filter((one) => one.kind === 'look' && !one.cleared && !one.fired),
    now: shared.clock.now,
  };
}

/** The model as `AccountsWindow.model()` builds it, over this window's own keeper and driver. */
async function modelOf(peer: Peer): Promise<TableModel> {
  const keeper = peer.window.keeper;
  const file = (await keeper.roundStop()) === 'damaged';
  const list = readableOf(keeper.stored()).damaged;

  return tableModel({
    hosts: accountsHosts(peer.terminals),
    memory: peer.driver.memory(),
    standings: await keeper.standings(),
    stopped: await peer.driver.stoppedNow(),
    permission: await keeper.permission(),
    damaged: file ? 'file' : list ? 'list' : undefined,
    round: { kind: 'idle' },
    windows: false,
  });
}

/** `AccountsWindow.redraw`: the whole model again. */
async function redraw(peer: Peer): Promise<void> {
  peer.page = await modelOf(peer);
}

const stopped = (peer: Peer): boolean | undefined => peer.page?.toolbar.stopped;
const permissionOf = (peer: Peer): string | undefined => peer.page?.permission.kind;
const callsOf = (peer: Peer): readonly string[] => peer.events.filter((one) => one.startsWith('call '));

/** Every `may` is followed by its `call`, and no call has no `may` before it: the door is asked before EVERY call. */
function assertAskedBeforeEach(peer: Peer, hosts: readonly string[]): void {
  for (const host of hosts) {
    const at = peer.events.indexOf(`call ${host}`);
    assert.ok(at > 0, `${peer.name} did not call ${host}`);
    assert.ok(peer.events.slice(0, at).includes(`may ${host}`), `${peer.name} called ${host} with no question to the door first`);
  }
}

/** The side as a person set it up before the test: the permission given by A. */
async function allowed(): Promise<{ r: Rig; a: Peer }> {
  const r = rig();
  const a = await r.join('A', []);
  await a.window.keeper.allow();
  await r.settle();

  return { r, a };
}

test('F1-W1: a Stop in A shows in B after the look: B draws "stopped", has no live timer and made no call', async () => {
  const { r, a } = await allowed();
  const b = await r.join('B', ['h1']);
  assert.equal(stopped(b), false, 'setup: B shows the round running');
  assert.equal(r.rounds(b).length, 1, 'setup: B has its first timer');

  await a.driver.stop();
  await r.settle();

  assert.equal(stopped(b), false, 'the R12 symptom is not shown: B drew the Stop before its look');
  assert.equal(r.rounds(b).length, 1, 'B lost its timer before its look');
  await r.advance(LOOK_AFTER_MS);
  assert.equal(stopped(b), true, 'B still shows the round running after the Stop in A');
  assert.deepEqual(r.rounds(b), [], 'B kept its timer after the Stop in A');
  assert.deepEqual(callsOf(b), [], 'B made a call');
});

test('F1-W2: a Start in A shows in B after the look; B, which had no timer, arms its first round and reads only its own hosts, asking the door before each', async () => {
  const { r, a } = await allowed();
  await a.driver.stop();
  const b = await r.join('B', ['h1', 'h2']);
  assert.equal(stopped(b), true, 'setup: B joined after the Stop and shows "stopped"');
  assert.deepEqual(r.rounds(b), [], 'setup: B has no timer, so nothing in B can run (the state of R12)');

  await a.driver.start();
  b.window.view.sync();
  await r.settle();

  assert.equal(stopped(b), true, 'the R12 symptom is not shown: B drew the Start before its look');
  assert.deepEqual(r.rounds(b), []);
  await r.advance(LOOK_AFTER_MS);
  assert.equal(stopped(b), false, 'B still shows "stopped" after the Start in A');
  assert.deepEqual(r.rounds(b).map((one) => one.ms), [FIRST_DELAY_MS], 'B did not arm its first round, 30 s away, after the Start in A');
  assert.deepEqual(callsOf(b), []);

  await r.advance(FIRST_DELAY_MS);
  assert.deepEqual(callsOf(b), ['call h1', 'call h2'], 'B did not call exactly its own hosts');
  assertAskedBeforeEach(b, ['h1', 'h2']);
  assert.deepEqual(callsOf(a), [], 'A has no terminal and called a host');
});

test('F1-W2 (residual of 3.3 and the second look): a Start in A when the copy in the row has not reached B by the first look is not shown then; the door stays closed; when the copy arrives before the second look, B shows it and arms its round', async () => {
  const { r, a } = await allowed();
  await a.driver.stop();
  const b = await r.join('B', ['h1']);
  await a.driver.start();
  await r.settle();

  await r.advance(LOOK_AFTER_MS);

  assert.ok(b.looks.count >= 1, 'the look did not run, so the test saw nothing');
  assert.equal(stopped(b), true, 'B showed "running" from a row it had not received: the residual is not what 3.3 says');
  assert.deepEqual(r.rounds(b), []);
  assert.deepEqual(callsOf(b), [], 'B called a host while its copy of the row said "stopped"');

  b.window.view.sync();
  await r.advance(LOOK_AGAIN_MS);

  assert.equal(stopped(b), false, 'the second look did not show the Start once the copy had arrived');
  assert.deepEqual(r.rounds(b).map((one) => one.ms), [FIRST_DELAY_MS], 'B did not arm its round after the second look');
});

test('F1-W3: a withdrawal in A shows in B after the look; B has no readings, no timer and made no call after the first, and its door already says no-permission', async () => {
  const { r, a } = await allowed();
  const b = await r.join('B', ['h1']);
  await b.driver.runNow('refresh');
  await r.settle();
  assert.deepEqual(callsOf(b), ['call h1'], 'setup: B read its host');
  assert.equal([...b.driver.memory().keys()].length, 1, 'setup: B holds a reading');
  assert.equal(r.rounds(b).length, 1, 'setup: B has its next round armed');

  await a.window.keeper.withdraw();
  await r.settle();

  assert.equal(await b.window.keeper.may('round', 'h1'), 'no-permission', 'the gate of B did not see the withdrawal at once');
  assert.equal(permissionOf(b), 'given', 'the R12 symptom is not shown: B drew the withdrawal before its look');
  await r.advance(LOOK_AFTER_MS);
  assert.equal(permissionOf(b), 'none', 'B still shows the permission after the withdrawal in A');
  assert.equal(b.driver.memory().size, 0, 'B kept its readings under "no permission"');
  assert.deepEqual(r.rounds(b), [], 'B kept a timer after the withdrawal in A');
  assert.deepEqual(callsOf(b), ['call h1'], 'B called a host after the withdrawal');
});

test('F1-W4: a withdrawal in A shows in B after the look, when B is stopped and has no timer (R12 step d): only the look can tell it', async () => {
  const { r, a } = await allowed();
  await a.driver.stop();
  const b = await r.join('B', ['h1']);
  assert.equal(stopped(b), true, 'setup: B is stopped');
  assert.deepEqual(r.rounds(b), [], 'setup: B has no timer, so only the look can tell it');

  await a.window.keeper.withdraw();
  await r.settle();

  assert.equal(permissionOf(b), 'given', 'the R12 symptom is not shown: B drew the withdrawal before its look');
  await r.advance(LOOK_AFTER_MS);
  assert.equal(permissionOf(b), 'none', 'B still shows "Reading is allowed" after the withdrawal in A');
  assert.deepEqual(callsOf(b), []);
});

test('F1-W5: an Allow in A shows in B after the look; B runs one round and asks the door before each call. When B is stopped it runs no round and arms no timer', async () => {
  const first = rig();
  const a = await first.join('A', []);
  const b = await first.join('B', ['h1', 'h2']);
  assert.equal(permissionOf(b), 'none', 'setup: B has no permission');

  await a.window.keeper.allow();
  await first.settle();

  assert.equal(permissionOf(b), 'none', 'the R12 symptom is not shown: B drew the Allow before its look');
  assert.deepEqual(callsOf(b), []);
  await first.advance(LOOK_AFTER_MS);
  assert.equal(permissionOf(b), 'given', 'B still shows "no permission" after the Allow in A');
  assert.deepEqual(callsOf(b), ['call h1', 'call h2'], 'B did not run one round after the Allow in A');
  assertAskedBeforeEach(b, ['h1', 'h2']);
  assert.deepEqual(first.rounds(b).map((one) => one.ms), [ROUND_GAP_MS], 'B did not arm the round after the one it ran');

  const second = rig();
  const c = await second.join('A', []);
  await c.driver.stop();
  const d = await second.join('B', ['h1']);
  await c.window.keeper.allow();
  await second.settle();

  await second.advance(LOOK_AFTER_MS);
  assert.equal(permissionOf(d), 'given', 'a stopped B did not show the Allow');
  assert.equal(stopped(d), true);
  assert.deepEqual(callsOf(d), [], 'a stopped B ran a round after the Allow');
  assert.deepEqual(second.rounds(d), [], 'a stopped B armed a timer after the Allow');
});

test('F1-W6: "Not this host" in A for a host that B is calling now: the block of B says so before the round ends, and the held result is not in B\'s memory', async () => {
  const { r, a } = await allowed();
  const b = await r.join('B', ['h1', 'h2']);
  let release: () => void = () => undefined;
  const gate = new Promise<void>((resolve) => { release = resolve; });
  b.hold = (host) => (host === 'h1' ? gate : Promise.resolve());
  const running = b.driver.runNow('refresh');
  for (let n = 0; n < 40 && !b.events.includes('call h1'); n += 1) {
    await instant();
  }
  assert.ok(b.events.includes('call h1'), 'setup: the call to h1 is not held open');

  await a.window.keeper.commit({ kind: 'person', host: 'h1', answer: 'no' });
  await r.settle();

  assert.equal(blockOf(b.page as TableModel, 'h1')?.canReadAgain, false, 'the R12 symptom is not shown: B drew the refusal before its look');
  await r.advance(LOOK_AFTER_MS);
  const block = blockOf(b.page as TableModel, 'h1');
  assert.equal(block?.canReadAgain, true, 'the block of h1 does not say it is refused while its call is open');
  assert.equal(block?.head.kind, 'not-allowed');
  assert.equal(b.driver.isRunning(), true, 'setup: the round of B ended before the look');

  release();
  await running;
  await r.settle();
  assert.equal(b.driver.memory().get('h1')?.reading, undefined, 'the result that was held open when h1 was refused reached B\'s memory');
});

/** The writes of a look that found something to save: any of these over a quiet folder would be a window waking the others. */
const writesOf = (disk: FakeDisk): readonly string[] =>
  disk.calls.filter((one) => one === 'replace' || one.startsWith('withdrawn:') || one.startsWith('unwithdraw:') || one.startsWith('unmark:') || one.startsWith('claim'));

test('F1-W7: a look over a quiet folder writes nothing: no replace, no withdrawal file, no marker, no claim; its burst is the look and ONE more, and then nothing is pending', async () => {
  const { r } = await allowed();
  const b = await r.join('B', ['h1']);
  await r.advance(LOOK_AFTER_MS + LOOK_AGAIN_MS);
  r.disk.calls.length = 0;
  const looks = b.looks.count;
  const listings = r.disk.listings;

  b.look.nudge();
  await r.advance(LOOK_AFTER_MS);
  assert.equal(b.looks.count, looks + 1, 'the companion: the look did not run, so "nothing was written" proves nothing');
  assert.ok(r.disk.listings > listings, 'the companion: the look read no folder');
  await r.advance(LOOK_AGAIN_MS);
  await r.advance(20_000);

  assert.equal(b.looks.count, looks + 2, 'the burst was not the first look and ONE more');
  assert.deepEqual(writesOf(r.disk), [], 'a look over a quiet folder wrote to it, so two windows could wake each other for ever');
  assert.deepEqual(r.pendingLooks(), [], 'the look armed another look');
});

test('F1-W7b: a change that cannot land (the disk refuses the replace) does not wake the windows for ever: the lock and the beside-files of every read are no news, and a withdrawal file still is', async () => {
  const { r, a } = await allowed();
  const b = await r.join('B', ['h1']);
  await r.advance(LOOK_AFTER_MS + LOOK_AGAIN_MS);
  r.disk.failReplace = true;
  await a.window.keeper.commit({ kind: 'person', host: 'h1', answer: 'no' });
  await r.settle();
  assert.equal(r.disk.markers().length, 1, 'setup: the refusal is a marker that waits, and the file did not take it');

  // The marker is real news: one burst in each window. What every read of a waiting change then does — claim, replace, release — is not.
  await r.advance(LOOK_AFTER_MS + LOOK_AGAIN_MS);
  const looks = [a.looks.count, b.looks.count];
  const claims = r.disk.called('claim').length;
  await r.advance(60_000);

  assert.ok(r.disk.called('claim').length > 0 && claims > 0, 'the companion: no read tried to land the waiting change, so the lock was never touched');
  assert.deepEqual([a.looks.count, b.looks.count], looks, 'the lock of every read woke the windows again: they look for ever');
  assert.deepEqual(r.pendingLooks(), []);

  r.disk.failReplace = false;
  await a.window.keeper.withdraw();
  assert.ok(r.pendingLooks().length > 0, 'a withdrawal file did not nudge the windows');
});

test('F1-W8: "Read this host again" in A, with B\'s copy current: B\'s page shows it and the look does not carry the refusal back into the file', async () => {
  const { r, a } = await allowed();
  await a.window.keeper.commit({ kind: 'person', host: 'h1', answer: 'no' });
  const b = await r.join('B', ['h1']);
  assert.equal(blockOf(b.page as TableModel, 'h1')?.canReadAgain, true, 'setup: B shows h1 refused');

  await a.window.keeper.commit({ kind: 'forget', host: 'h1' });
  b.window.view.sync();
  await r.settle();

  assert.equal(blockOf(b.page as TableModel, 'h1')?.canReadAgain, true, 'the R12 symptom is not shown: B drew the lift before its look');
  await r.advance(LOOK_AFTER_MS);
  assert.ok(b.looks.count >= 1, 'the look did not run');
  assert.equal(blockOf(b.page as TableModel, 'h1')?.canReadAgain, false, 'B still shows h1 as refused after "Read this host again" in A');
  assert.deepEqual(r.disk.refusedHosts(), [], 'the look carried the refusal back into the file');
});

test('F1-W9: "Read this host again" in A while B\'s copy of the list is old (residual 2 of 3.3): whatever the look of B does, no host the file refuses becomes allowed, and every door answers as the file says', async () => {
  const { r, a } = await allowed();
  await a.window.keeper.commit({ kind: 'person', host: 'h1', answer: 'no' });
  await a.window.keeper.commit({ kind: 'person', host: 'h2', answer: 'no' });
  const b = await r.join('B', ['h1', 'h2', 'h3']);

  await a.window.keeper.commit({ kind: 'forget', host: 'h1' });
  await r.settle();
  const before = r.disk.refusedHosts();
  assert.deepEqual(before, ['h2'], 'setup: the file refuses h2 only');

  await r.advance(LOOK_AFTER_MS);

  // This pins the SAFE side only. Whether the look of the old copy brings the lifted refusal of h1 back is the residual that the plan names; it is not asserted either way.
  assert.ok(b.looks.count >= 1, 'the look did not run, so the safe side was not exercised');
  const after = r.disk.refusedHosts();
  for (const host of before) {
    assert.ok(after.includes(host), `the look of B made ${host} allowed: the file refused it and no longer does`);
  }
  for (const peer of [a, b]) {
    for (const host of ['h1', 'h2', 'h3']) {
      const answer = await peer.window.keeper.may('round', host);
      assert.equal(answer === 'no', after.includes(host), `${peer.name}: the door answered ${answer} for ${host}, and the file refuses [${after.join(', ')}]`);
    }
  }
});
