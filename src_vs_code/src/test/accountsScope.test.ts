import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdir, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import test from 'node:test';
import { SavedScope } from '../accountsScope';
import { AccountsDriver } from '../remoteAccountsDriver';
import type { DriverWorld } from '../remoteAccountsDriver';
import { accountsHosts } from '../remoteAccountsRound';
import { agyBlocksInMemory } from '../remoteAccountsAgyBlocks';
import type { Merge } from '../remoteHosts';
import { HOSTS_SAID } from '../remoteHostsSaid';
import { permissionAsker } from '../remotePermission';
import type { Allowed, Permission } from '../remotePermission';
import { hostNames } from '../sshConfigMatch';
import type { LiveTerminal } from '../terminalSource';
import { ownedTemp } from './ownedTemp';
import { claudeFound } from './roundFakes';

/** Issue #1245: the accounts page reads the hosts of the open SAVED sessions, only after a question that named them, and only while that permission stands. */

const T1 = '2026-12-01T10:00:00.000Z';
const T2 = '2026-12-02T10:00:00.000Z';
const tab = (name: string, exited = false): LiveTerminal => ({ key: { name }, name, exited });

interface World {
  readonly scope: SavedScope;
  permission: Permission;
  names: string[];
  tabs: LiveTerminal[];
  raised: number;
  consents: number;
}

function world(init: Partial<Pick<World, 'permission' | 'names' | 'tabs'>> = {}, windows = true): World {
  let row: unknown;
  const commit = <C, R>(_key: string, change: C, merge: Merge<C, R>): Promise<R> => {
    const { next, result } = merge(row, change);
    row = next === undefined ? row : next.value;

    return Promise.resolve(result);
  };
  const mine: World = {
    permission: init.permission ?? { given: T1 }, names: init.names ?? ['ai1'], tabs: init.tabs ?? [tab('Creds SSH: work / ai1 [orc]')], raised: 0, consents: 0,
    scope: new SavedScope({
      terminals: () => mine.tabs, names: () => Promise.resolve(new Set(mine.names)), permission: () => Promise.resolve(mine.permission), stored: () => row, commit, windows: () => windows,
    }),
  };
  mine.scope.onConsent(() => { mine.consents += 1; });

  return mine;
}

const answer = (mine: World, said: boolean, meanwhile: () => void = () => undefined) => (): Promise<boolean> => {
  mine.raised += 1;
  meanwhile();

  return Promise.resolve(said);
};

const hostsNow = async (mine: World): Promise<readonly string[]> => {
  await mine.scope.look();

  return accountsHosts(mine.scope.live());
};

test('a saved session is a host only by the exact name of an ssh Host, and WSL only in a Windows window', async () => {
  const cases: readonly (readonly [string, boolean, readonly string[]])[] = [
    ['Creds SSH: ai1 [orc]', true, ['ai1']],
    ['Creds SSH: my / folder / ai1 [orc]', true, ['ai1']],
    ['Creds SSH: work / AI1 [orc]', true, []],
    ['Creds SSH: work / other [orc]', true, []],
    ['Creds SSH: wsl [orc]', true, []],
    ['Creds SSH: WSL [orc]', true, []],
    ['coai local: WSL: Ubuntu [coai]', true, ['wsl']],
    ['coai local: WSL: Ubuntu [coai]', false, []],
    ['coai local: This machine (pc) [coai]', true, []],
    ['bash', true, []],
  ];
  for (const [name, windows, hosts] of cases) {
    const mine = world({ tabs: [tab(name)], names: ['ai1', 'WSL', 'wsl'] }, windows);
    await mine.scope.allowed({ kind: 'kept', grant: { utc: T1 } } as Allowed);
    assert.deepEqual(await hostsNow(mine), hosts, `${name} on ${windows ? 'Windows' : 'Linux'}`);
  }
});

test('a permission given before counts no saved session until its own question is allowed, and a new permission starts from nothing', async () => {
  const mine = world({ tabs: [tab('Creds: old / s'), tab('Creds SSH: work / ai1 [orc]'), tab('Creds SSH: gone [x]', true)], names: ['ai1', 'gone'] });
  assert.deepEqual(await hostsNow(mine), ['old']);
  assert.equal(mine.scope.waits(), true);

  await mine.scope.askFirst(answer(mine, true));
  assert.deepEqual([await hostsNow(mine), mine.scope.waits(), mine.raised, mine.consents], [['ai1', 'old'], false, 1, 1]);

  mine.permission = 'none';
  assert.deepEqual([await hostsNow(mine), mine.scope.waits()], [['old'], false]);
  mine.permission = { given: T2 };
  assert.deepEqual([await hostsNow(mine), mine.scope.waits()], [['old'], true]);
});

test('Not now reads nothing and the icon does not ask again; an explicit ask can still give the consent', async () => {
  const mine = world({ names: [] });
  await mine.scope.askFirst(answer(mine, true));
  assert.equal(mine.raised, 0, 'nothing waits, so nothing is asked and the one question is not used up');

  mine.names = ['ai1'];
  await mine.scope.askFirst(answer(mine, false));
  await mine.scope.askFirst(answer(mine, true));
  assert.deepEqual([await hostsNow(mine), mine.raised, mine.consents, mine.scope.waits()], [[], 1, 0, true]);

  await mine.scope.ask(answer(mine, true));
  assert.deepEqual([await hostsNow(mine), mine.raised, mine.consents], [['ai1'], 2, 1]);
  await mine.scope.lookAtPermission();
  assert.deepEqual(accountsHosts(mine.scope.live()), ['ai1'], 'a page drawn again keeps the ssh names');
});

test('an Allow that comes after the permission was withdrawn and given anew consents to nothing', async () => {
  const mine = world();
  await mine.scope.askFirst(answer(mine, true, () => { mine.permission = { given: T2 }; }));

  assert.deepEqual([await hostsNow(mine), mine.scope.waits(), mine.consents], [[], true, 0]);

  const other = world();
  await other.scope.allowed({ kind: 'given', grant: { utc: T2 }, floor: 0, restarted: false } as Allowed);
  await other.scope.askFirst(answer(other, true, () => { other.permission = { given: T2 }; }));
  assert.deepEqual([await hostsNow(other), other.consents], [['ai1'], 0], 'the newer permission had its own consent: the late answer starts nothing');
});

test('two presses of the icon at one time raise one question', async () => {
  const mine = world();
  await Promise.all([mine.scope.askFirst(answer(mine, false)), mine.scope.askFirst(answer(mine, false))]);

  assert.equal(mine.raised, 1);
});

test('of two looks that overlap the one that ends first is taken over, and an older one never replaces a newer one', async () => {
  const ends: ((permission: Permission) => void)[] = [];
  const scope = new SavedScope({
    terminals: () => [tab('Creds SSH: ai1 [orc]')], names: () => Promise.resolve(new Set(['ai1'])), permission: () => new Promise((resolve) => { ends.push(resolve); }),
    stored: () => ({ given: [T1] }), commit: () => { throw new Error('a look writes nothing'); }, windows: () => true,
  });
  const first = scope.look();
  const second = scope.look();
  ends[0]?.({ given: T1 });
  assert.deepEqual([await first, accountsHosts(scope.live())], [{ given: T1 }, ['ai1']]);
  ends[1]?.({ given: T2 });
  assert.deepEqual([await second, accountsHosts(scope.live())], [{ given: T2 }, []]);

  const older = scope.look();
  const newer = scope.look();
  ends[3]?.('none');
  await newer;
  ends[2]?.({ given: T1 });
  assert.deepEqual([await older, accountsHosts(scope.live())], ['none', []]);
});

test('the first permission names the saved sessions in its question, and its Allow counts them with no second question; Not now counts nothing', async () => {
  const mine = world({ permission: 'none' });
  const shown: string[] = [];
  let says = false;
  const asker = permissionAsker({
    raise: () => { shown.push(HOSTS_SAID.permissionDetail('Windows')); return Promise.resolve(says); },
    permission: () => Promise.resolve(mine.permission),
    allow: () => {
      mine.permission = { given: T1 };

      return Promise.resolve({ kind: 'given', grant: { utc: T1 }, floor: 0, restarted: false } as Allowed).then(mine.scope.allowed);
    },
    askedBefore: () => false, noteAsked: () => Promise.resolve(), notKept: () => '',
  });
  assert.equal(await asker.askFirst(), 'not-now');
  assert.deepEqual(await hostsNow(mine), []);

  says = true;
  assert.equal(await asker.ask(), 'given');
  await mine.scope.askFirst(answer(mine, true));
  assert.deepEqual([await hostsNow(mine), mine.raised], [['ai1'], 0]);
  assert.match(shown[1] ?? '', /“Creds SSH: …” tab.*“coai local: WSL: …” tab/u);
});

test('a consent given while a round runs reads the saved host in the round right after it, and no more once its name is gone from the ssh configuration', async () => {
  const mine = world({ tabs: [tab('Creds: old / s'), tab('Creds SSH: work / ai1 [orc]')] });
  const calls: string[] = [];
  let begun: () => void = () => undefined;
  const old = new Promise<void>((resolve) => { begun = resolve; });
  const door = {
    stopRound: () => Promise.resolve({ kind: 'written', row: undefined, evicted: [] }), startRound: () => Promise.resolve({ kind: 'written', row: undefined, evicted: [] }),
    roundStop: () => Promise.resolve('running'), commitKey: <C, R>(_key: string, change: C, merge: Merge<C, R>): Promise<R> => Promise.resolve(merge(undefined, change).result),
  };
  let letGo: () => void = () => undefined;
  const held = new Promise<void>((resolve) => { letGo = resolve; });
  const driver = new AccountsDriver({
    agy: agyBlocksInMemory(), test: false, live: mine.scope.live, permitted: async () => typeof (await mine.scope.look()) === 'object',
    may: () => Promise.resolve('yes'), standings: () => Promise.resolve([]),
    call: async (host) => {
      calls.push(host);
      begun();
      await held;

      return { kind: 'answered', code: 0, stdout: host };
    },
    parse: (run) => claudeFound(`${run.stdout}@example.test`),
    now: () => 1_000_000, setTimer: () => ({}), clearTimer: () => undefined, landed: () => undefined,
    log: () => undefined, wsl: () => undefined, readState: () => undefined, canBeShown: () => undefined, door,
  } as DriverWorld);
  mine.scope.onConsent(() => { driver.widened(); });

  const first = driver.runNow('refresh');
  await old;
  await mine.scope.askFirst(answer(mine, true));
  assert.deepEqual([driver.isRunning(), calls.includes('ai1')], [true, false]);

  letGo();
  await first;
  for (let turn = 0; turn < 500 && (driver.isRunning() || !calls.includes('ai1')); turn += 1) { await new Promise((resolve) => { setImmediate(resolve); }); }
  assert.deepEqual([driver.isRunning(), calls.includes('ai1')], [false, true]);

  mine.names = [];
  const before = calls.filter((host) => host === 'ai1').length;
  await driver.runNow('refresh');
  assert.equal(calls.filter((host) => host === 'ai1').length, before);
  driver.dispose();
});

test('the names are the literal Host names: several on a line and those of an included file, no pattern, no line that takes a name out, more than a match asks about, none without a file', async () => {
  const home = ownedTemp('coai-ssh-names-');
  assert.deepEqual([...await hostNames(home)], []);

  await mkdir(join(home, '.ssh'));
  await writeFile(join(home, '.ssh', 'config'), 'Host ai1 ai2\n  User x\nHost web*\nHost lab !lab2\nInclude more\n');
  await writeFile(join(home, '.ssh', 'more'), 'Host "deep"\n');
  assert.deepEqual([...await hostNames(home)].sort(), ['ai1', 'ai2', 'deep']);

  await writeFile(join(home, '.ssh', 'config'), Array.from({ length: 300 }, (_, at) => `Host h${at}\n`).join(''));
  assert.equal((await hostNames(home)).size, 300);
});
