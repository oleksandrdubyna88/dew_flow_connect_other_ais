import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { agyBlocksInMemory } from '../remoteAccountsAgyBlocks';
import { AccountsDriver } from '../remoteAccountsDriver';
import type { DriverWorld } from '../remoteAccountsDriver';
import { STATE_KEY } from '../remoteAccountsRound';
import { runAccountsCommand, type RunSeams } from '../remoteAccountsRun';
import type { AccountsRead } from '../remoteAccountsReply';
import type { HostStanding } from '../remoteHosts';
import type { DoorAnswer } from '../remotePermission';
import type { LiveTerminal } from '../terminalSource';
import { claudeFound, terminal } from './roundFakes';

/**
 * E2.S4's tests of the round under the permission (E2S4-T1 … T8): the window's driver, with a fake clock, fake timers, a fake door and a
 * fake store. The driver has NO seam that asks a person: the world is a proxy that throws on any member the driver is not given (T5).
 */

interface Rig {
  readonly world: DriverWorld;
  readonly driver: AccountsDriver;
  readonly calls: string[];
  readonly mays: string[];
  readonly timers: { ms: number; run: () => void; cleared: boolean }[];
  readonly landed: (string | undefined)[];
  readonly notices: number[];
  readonly control: {
    permitted: boolean; stopped: boolean; terminals: LiveTerminal[]; standings: HostStanding[]; row: unknown; now: number; hold: (() => Promise<void>) | undefined;
    refused: Set<string>; failing: boolean;
  };
}

const U0 = '2026-11-26T10:00:00.000Z';
const standing = (host: string, answer: 'yes' | 'no', how: 'person' | 'auto' = 'person'): HostStanding => ({ host, answer, how, askedUtc: U0 });

function rig(init: { hosts?: readonly string[]; permitted?: boolean; test?: boolean } = {}): Rig {
  const calls: string[] = [];
  const mays: string[] = [];
  const timers: { ms: number; run: () => void; cleared: boolean }[] = [];
  const landed: (string | undefined)[] = [];
  const notices: number[] = [];
  const control: Rig['control'] = {
    permitted: init.permitted ?? false, stopped: false, terminals: (init.hosts ?? []).map((host) => terminal(host)), standings: [], row: undefined, now: 1_000_000,
    hold: undefined, refused: new Set(), failing: false,
  };
  const given: DriverWorld = {
    agy: agyBlocksInMemory(),
    test: init.test ?? false,
    live: () => control.terminals,
    permitted: () => Promise.resolve(control.permitted),
    may: (host): Promise<DoorAnswer> => {
      mays.push(host);

      return Promise.resolve(control.refused.has(host) ? 'no' : !control.permitted ? 'no-permission' : control.stopped ? 'stopped' : 'yes');
    },
    standings: () => Promise.resolve(control.standings),
    call: async (host) => {
      calls.push(host);
      await control.hold?.();

      return { kind: 'answered', code: 0, stdout: JSON.stringify({ host }) };
    },
    parse: (run): AccountsRead => claudeFound(`${(JSON.parse(run.stdout) as { host: string }).host}@example.test`),
    now: () => control.now,
    setTimer: (ms, run) => { const one = { ms, run, cleared: false }; timers.push(one); return one; },
    clearTimer: (handle) => { (handle as { cleared: boolean }).cleared = true; },
    landed: (host) => { landed.push(host); },
    log: () => undefined,
    wsl: () => undefined,
    readState: () => control.row,
    door: {
      stopRound: () => Promise.resolve({ kind: 'written', row: undefined, evicted: [] }),
      startRound: () => Promise.resolve({ kind: 'written', row: undefined, evicted: [] }),
      roundStop: () => Promise.resolve(control.stopped ? 'stopped' : 'running'),
      commitKey: <C, R>(key: string, change: C, merge: (stored: unknown, change: C) => { next: { value: unknown } | undefined; result: R }): Promise<R> => {
        assert.equal(key, STATE_KEY);
        const { next, result } = merge(control.row, change);
        if (next !== undefined) {
          control.row = next.value;
        }

        return Promise.resolve(result);
      },
    },
    canBeShown: () => { notices.push(1); },
  };
  // T5: the driver is handed no question. Any member it reaches for that is not in the world throws.
  const world = new Proxy(given, { get: (target, name) => { if (name in target) { return Reflect.get(target, name) as unknown; } throw new Error(`the driver reached for ${String(name)}`); } });
  const driver = new AccountsDriver(world);

  return { world, driver, calls, mays, timers, landed, notices, control };
}

const live = (r: Rig): { ms: number; run: () => void }[] => r.timers.filter((one) => !one.cleared);

test('E2S4-T1: no permission, no call, no door question and no timer — by 100 ticks and by every press; the acceptance of entry 2.3', async () => {
  const hosts = ['a', 'b', 'c', 'wsl', ...Array.from({ length: 16 }, (_x, n) => `h${n}`)];
  const r = rig({ hosts, permitted: false });
  r.control.standings = [standing('a', 'yes'), standing('b', 'yes', 'auto'), standing('c', 'no')];
  r.control.refused.add('c');

  await r.driver.changed();
  await r.driver.rearm();
  for (let n = 0; n < 100; n += 1) {
    await r.driver.runNow('timer');
  }
  await r.driver.refresh();
  await r.driver.openStarts();
  await r.driver.start();
  await r.driver.runNow('refresh');
  await r.driver.runNow('open');

  assert.deepEqual(r.calls, [], 'a host was called with no permission');
  assert.deepEqual(r.mays, [], 'the door was asked with no permission');
  assert.deepEqual(live(r), [], 'a timer was armed with no permission');
  assert.equal(await r.driver.armedNow(), false);
});

test('Refresh now in the first minute after a read reads nothing and says so; after it, it reads', async () => {
  const r = rig({ hosts: ['a'], permitted: true });
  const said: string[] = [];
  const press = (): Promise<void> => runAccountsCommand({ kind: 'refresh' }, { refresh: () => r.driver.refresh(), tooSoon: () => said.push('too soon') } as unknown as RunSeams);
  await r.driver.changed();

  await press();
  await until(() => r.landed.length > 0 && r.calls.length === 1);
  await until(() => live(r).length > 0);
  assert.deepEqual(said, [], 'the first press reads');
  await press();
  assert.deepEqual([r.calls.length, said], [1, ['too soon']]);
  r.control.now += 61_000;
  await press();
  await until(() => r.calls.length === 2);
  assert.equal(said.length, 1);
});

test('E2S4-T3: a withdrawal during a round abandons it, publishes nothing, empties the memory and clears the timer; the next tick calls nothing', async () => {
  const r = rig({ hosts: ['a', 'b'], permitted: true });
  await r.driver.changed();
  let release: () => void = () => undefined;
  r.control.hold = () => new Promise<void>((resolve) => { release = resolve; });
  const running = r.driver.runNow('refresh');
  await until(() => r.calls.length === 1);
  const landedBefore = r.landed.length;

  r.control.permitted = false;
  await r.driver.changed();
  assert.equal(r.driver.memory().size, 0, 'the memory was not emptied at once');
  r.control.hold = undefined;
  release();
  const result = await running;

  assert.equal(result?.abandoned, true, 'the round that was running was not abandoned');
  assert.equal(r.calls.length, 1, 'the round went on to the next host after the withdrawal');
  assert.equal(r.driver.memory().size, 0, 'a result of the abandoned round was published');
  assert.deepEqual(r.landed.slice(landedBefore).filter((one) => one !== undefined), [], 'the abandoned round posted a block');
  assert.deepEqual(live(r), [], 'the timer was not cleared');
  r.calls.length = 0;
  await r.driver.runNow('timer');
  assert.deepEqual(r.calls, [], 'a tick after the withdrawal called a host');
});

async function until(done: () => boolean): Promise<void> {
  for (let n = 0; n < 200 && !done(); n += 1) {
    await new Promise<void>((resolve) => { setImmediate(resolve); });
  }
  assert.ok(done(), 'the awaited state never came');
}
