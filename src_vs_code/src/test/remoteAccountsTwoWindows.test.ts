import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { agyBlocksInMemory } from '../remoteAccountsAgyBlocks';
import { AccountsDriver } from '../remoteAccountsDriver';
import { STATE_KEY, accountsHosts } from '../remoteAccountsRound';
import { TableModel, tableModel } from '../remoteAccountsTable';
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

/** The side as a person set it up before the test: the permission given by A. */
async function allowed(): Promise<{ r: Rig; a: Peer }> {
  const r = rig();
  const a = await r.join('A', []);
  await a.window.keeper.allow();
  await r.settle();

  return { r, a };
}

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
