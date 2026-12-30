import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { LocalUsers, LOOKS } from '../localUsers';
import { localIdOf } from '../sessionLocalId';
import { SavedRecords } from '../sessionRecords';
import type { LocalHere, LocalRun } from '../sessionsLocal';

/**
 * The OS user of the local sessions, read with no attach (issue #1211). What it pins: the name reaches every record that has none, and a distro that WSL does not list as running is never started for it:
 * `wsl.exe -d <distro>` starts one, and the person would find a distro running that they stopped.
 */

const WINDOWS: LocalHere = { machine: '0123abcd', host: 'deadbeef', hostLabel: 'pc', window: { kind: 'windows', system32: 'C:\\Windows\\System32' }, home: 'C:\\Users\\me' };
const distro = (name: string, machine = '0123abcd'): string => localIdOf({ kind: 'wsl', machine, distro: name });
const saved = (hostEntryId: string, sessionName: string, user?: string) => ({ hostEntryId, sessionName, hostName: 'x', ...(user === undefined ? {} : { user }) });
const ran = (stdout: string, code = 0): LocalRun => ({ code, stdout, stderr: '' });
const settled = (): Promise<void> => new Promise((resolve) => { setImmediate(resolve); });

/** A Windows window with these records; `listed` are the running distros, `ids` what `id -un` prints in each. */
function windowWith(records: readonly object[], ids: Readonly<Record<string, LocalRun>>) {
  const world = { stored: records as unknown, listed: '', live: true, drawn: 0, runs: [] as string[], timers: [] as (() => void)[], hold: Promise.resolve() };
  const users = new LocalUsers({
    here: WINDOWS,
    records: new SavedRecords({ get: <T>() => world.stored as T, update: (_key, next) => { world.stored = next; return Promise.resolve(); } }),
    exec: async (_file, args) => {
      const of = args[args.indexOf('-d') + 1] ?? '';
      world.runs.push(args.includes('--running') ? 'list' : `${of}: ${args.slice(-2).join(' ')}`);
      if (args.includes('--running')) return ran(world.listed);
      await world.hold;

      return ids[of] ?? ran('', 1);
    },
    clock: { setTimeout: (action) => world.timers.push(action), clearTimeout: () => undefined },
    live: () => world.live,
    changed: () => { world.drawn += 1; },
  });

  return {
    world,
    /** The rows are drawn. */
    draw: async () => { users.learnMissing(); await settled(); },
    /** Every waiting timer fires. */
    later: async () => { world.timers.splice(0).forEach((one) => { one(); }); await settled(); },
  };
}

test('drawn rows get the user of a running distro with no attach, asked once and kept in all its records without one; a distro that is not running is looked for a few times and never started', async () => {
  const others = [saved(distro('Ubuntu'), 'named', 'bob'), saved(distro('Ubuntu', 'ffffffff'), 'other-pc'), saved('host-1', 'ssh'), saved(distro('Broken'), 'odd')];
  const { world, draw, later } = windowWith([saved(distro('Ubuntu'), 'one'), saved(distro('Ubuntu'), 'two'), ...others], { Ubuntu: ran('alice\n'), Broken: ran('no\nname\n') });

  // The editor is still reviving its terminals: neither distro runs yet, and the rows are drawn twice.
  await draw();
  await draw();
  assert.deepEqual([world.runs, world.drawn], [['list', 'list'], 0], 'one look for each target of this PC');

  world.listed = 'Ubuntu\r\nBroken\r\n';
  await later();
  await draw();
  await later();
  assert.deepEqual(world.runs.filter((run) => run !== 'list').sort(), ['Broken: id -un', 'Ubuntu: id -un'], 'each target is asked once, also after a failure');
  assert.deepEqual(world.stored, [saved(distro('Ubuntu'), 'one', 'alice'), saved(distro('Ubuntu'), 'two', 'alice'), ...others]);
  assert.equal(world.drawn, 1);

  // A distro that stays stopped: the looks end, and it was never started.
  const stopped = windowWith([saved(distro('Ubuntu'), 'one')], { Ubuntu: ran('alice\n') });
  await stopped.draw();
  for (let more = 0; more < LOOKS + 1; more += 1) {
    await stopped.later();
    await stopped.draw();
  }
  assert.deepEqual(stopped.world.runs, Array<string>(LOOKS).fill('list'));
});

test('a window that ended while coai waited or read: nothing more is started, written or drawn', async () => {
  const waiting = windowWith([saved(distro('Ubuntu'), 'one')], { Ubuntu: ran('alice\n') });
  await waiting.draw();
  Object.assign(waiting.world, { live: false, listed: 'Ubuntu\r\n' });
  await waiting.later();
  assert.deepEqual(waiting.world.runs, ['list']);

  let answer = (): void => undefined;
  const reading = windowWith([saved(distro('Ubuntu'), 'one')], { Ubuntu: ran('alice\n') });
  Object.assign(reading.world, { listed: 'Ubuntu\r\n', hold: new Promise<void>((resolve) => { answer = resolve; }) });
  await reading.draw();
  assert.deepEqual(reading.world.runs, ['list', 'Ubuntu: id -un']);
  reading.world.live = false;
  answer();
  await settled();
  assert.deepEqual([reading.world.stored, reading.world.drawn], [[saved(distro('Ubuntu'), 'one')], 0]);
});
