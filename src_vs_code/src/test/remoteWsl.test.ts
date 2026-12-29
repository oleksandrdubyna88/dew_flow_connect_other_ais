import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { Platform } from '../hostSide';
import type { DoorAnswer } from '../remotePermission';
import { placeKey } from '../remotePlaces';
import { WslSeams, runWslAccounts, runWslList, runWslUsers, wslPortOf, wslUsersArgv } from '../remoteWsl';
import { PlaceRun, WslFacts, WslHooks, Visit, wslRound } from '../remoteWslRound';
import { Captured, CaptureOptions } from '../versionProbe';

/** UTF-16LE bytes, decoded as the launcher decodes them (UTF-8). */
const u16 = (text: string): string => Buffer.from(text, 'utf16le').toString('utf8');
const usersReply = (...users: readonly string[]): string => `COAI-USERS 1\n${users.map((one) => `COAI-USER ${one}`).join('\n')}${users.length === 0 ? '' : '\n'}COAI-USERS-END\n`;
const accountsReply = 'COAI-ACCOUNTS 1\nCOAI-JQ ok\nCOAI-ACCOUNTS-END\n';

interface Spawn {
  readonly target: string;
  readonly args: readonly string[];
  readonly shell: boolean;
  readonly capMs: number;
  readonly env: unknown;
  readonly input: string;
  readonly options: CaptureOptions | undefined;
}

interface World {
  readonly seams: WslSeams;
  /** Each door question (`door:<answer>`) and each spawn (`spawn:<words>`), in order. */
  readonly record: string[];
  readonly spawns: Spawn[];
  readonly logs: string[];
  /** The door's answer for question number `n` (from 0), given the record so far. */
  door: (n: number, record: readonly string[]) => DoorAnswer;
  /** The answer of a call by its words and its stdin. */
  answer: (spawn: Spawn) => Captured | Promise<Captured>;
  /** Called when a spawn starts, before it answers. */
  onSpawn: (spawn: Spawn) => void;
  exists: boolean;
  platform: Platform;
}

const wordsOf = (args: readonly string[]): string => args.join(' ');
const isList = (args: readonly string[]): boolean => args[0] === '--list';
const isRunningList = (args: readonly string[]): boolean => args[0] === '--list' && args.includes('--running');

/** A world whose lists name `names` (running: `running`), whose users call names `users` for each distro, and whose accounts calls answer a frame. */
function world(names: readonly string[], running: readonly string[], users: Readonly<Record<string, readonly string[]>> = {}): World {
  let questions = 0;
  const w: World = {
    record: [],
    spawns: [],
    logs: [],
    exists: true,
    platform: 'win32',
    door: () => 'yes',
    onSpawn: () => undefined,
    answer: (spawn) => {
      if (isRunningList(spawn.args)) {
        return { code: 0, output: u16(`${running.join('\r\n')}${running.length === 0 ? '' : '\r\n'}`), stderrTail: '' };
      }
      if (isList(spawn.args)) {
        return { code: 0, output: u16(`${names.join('\r\n')}${names.length === 0 ? '' : '\r\n'}`), stderrTail: '' };
      }
      if (spawn.args.includes('-s') && spawn.args[spawn.args.indexOf('-u') + 1] === 'root' && !spawn.args.includes('--')) {
        return { code: 0, output: usersReply(...(users[spawn.args[1] as string] ?? ['root 0'])), stderrTail: '' };
      }

      return { code: 0, output: accountsReply, stderrTail: '' };
    },
    seams: undefined as unknown as WslSeams,
  };
  const seams: WslSeams = {
    capture: (target, args, shell, capMs, _stop, env, input = '', options) => {
      const spawn: Spawn = { target, args: [...args], shell, capMs, env, input, options };
      w.record.push(`spawn:${wordsOf(args)}`);
      w.spawns.push(spawn);
      w.onSpawn(spawn);

      return Promise.resolve(w.answer(spawn));
    },
    exists: () => Promise.resolve(w.exists),
    log: (line) => { w.logs.push(line); },
    get platform() { return w.platform; },
    env: { SystemRoot: 'C:\\Windows' },
    door: () => {
      const answer = w.door(questions, w.record);
      questions += 1;
      w.record.push(`door:${answer}`);

      return Promise.resolve(answer);
    },
  };

  return Object.assign(w, { seams });
}

const hooks = (over: Partial<WslHooks> = {}): WslHooks => ({ stillOn: () => Promise.resolve(true), facts: () => undefined, ...over });

/** One walk whose visit makes each place's first call and records what came of it. */
async function walk(w: World, over: Partial<WslHooks> = {}): Promise<{ readonly seen: string[]; readonly facts: WslFacts; readonly places: string[]; readonly runs: PlaceRun[] }> {
  const seen: string[] = [];
  const places: string[] = [];
  const runs: PlaceRun[] = [];
  const visit: Visit<number> = async (state, place, call) => {
    places.push(placeKey(place));
    const run = await call('no-claude-usage', undefined);
    runs.push(run);
    seen.push(`${placeKey(place)}:${run.kind}`);

    return { state: state + 1 };
  };
  const result = await wslRound(wslPortOf(w.seams), hooks(over), 0, visit);

  return { seen, facts: result.facts, places, runs };
}

test('E3S1-T1: the spawn is called with that path, that cwd, no shell and no search of the PATH; a file that is not there is S2 and no call, and no door question', async () => {
  const w = world(['Ubuntu'], ['Ubuntu']);
  const run = await runWslList(false, w.seams);
  assert.equal(run.kind, 'answered');
  assert.equal(w.spawns[0]?.target, 'C:\\Windows\\System32\\wsl.exe');
  assert.equal(w.spawns[0]?.shell, false);
  assert.equal(w.spawns[0]?.options?.cwd, 'C:\\Windows\\System32');
  assert.equal(w.spawns[0]?.options?.killTree, true);
  const missing = world(['Ubuntu'], ['Ubuntu']);
  missing.exists = false;
  const refused = await runWslList(false, missing.seams);
  assert.deepEqual(refused, { kind: 'refused', refusal: 'wsl.exe was not found at “C:\\Windows\\System32\\wsl.exe”, so WSL on this PC cannot be read.', end: 'missing' });
  assert.deepEqual(missing.record, [], 'no spawn and no door question');
});

// ───────────────── T4: a name that fails its class never reaches an argv ─────────────────

const FIXED = 'The WSL read was asked in a form its distro, user or operands do not allow.';
const BAD_NAMES = ['-x', '--exec', ' ', 'a b', 'a'.repeat(100), 'é', 'Ubüntu', '', 'a\nb', 'a;b', '$(id)', 'x\u0000'];

test('E3S1-T4: a distro or a user that fails its class gives the fixed refusal, which holds no part of the name; no spawn and no door question', async () => {
  const w = world([], []);
  for (const bad of BAD_NAMES) {
    assert.throws(() => wslUsersArgv(bad), (error: Error) => error.message === FIXED, `distro ${JSON.stringify(bad)}`);
    const users = await runWslUsers(bad, w.seams);
    assert.equal(users.kind, 'refused');
    assert.equal(users.kind === 'refused' && users.end, 'argv');
    assert.equal(users.kind === 'refused' && users.refusal === FIXED, true);
    const asDistro = await runWslAccounts({ kind: 'wsl', distro: bad, user: 'alice', uid: 1000 }, 'no-claude-usage', undefined, w.seams);
    assert.equal(asDistro.kind, 'refused');
    const asUser = await runWslAccounts({ kind: 'wsl', distro: 'Ubuntu', user: bad, uid: 1000 }, 'no-claude-usage', undefined, w.seams);
    assert.equal(asUser.kind, 'refused');
    assert.equal(asUser.kind === 'refused' && asUser.refusal === FIXED, true);
    assert.equal(asDistro.kind === 'refused' && asDistro.refusal === FIXED, true);
  }
  assert.deepEqual(w.record, [], 'not a spawn and not a door question');
});

// ───────────────── T17: the door ─────────────────

test('E3S1-T17: for each answer but yes — ZERO spawns, the list calls among them', async () => {
  for (const answer of ['no', 'no-permission', 'waiting', 'damaged', 'stopped'] as const) {
    const w = world(['Ubuntu'], ['Ubuntu']);
    w.door = () => answer;
    const got = await wslRound(wslPortOf(w.seams), hooks(), 0, (state) => Promise.resolve({ state }));
    assert.equal(w.spawns.length, 0, answer);
    assert.deepEqual(got.end, { door: answer });
  }
});

test('E3S1-T17: a "no" saved while a call runs — its result is the caller\'s to drop and NO further spawn is made', async () => {
  const w = world(['Ubuntu'], ['Ubuntu'], { Ubuntu: ['root 0', 'alice 1000'] });
  let saved = false;
  w.onSpawn = (spawn) => { saved = saved || spawn.args.includes('--'); };
  w.door = () => (saved ? 'no' : 'yes');
  const got = await walk(w);
  assert.equal(w.spawns.filter((one) => one.args.includes('--')).length, 1, `the call that was running finished: ${w.record.join(' | ')}`);
  assert.equal(w.spawns.at(-1)?.args.includes('--'), true, 'and nothing was spawned after it');
  assert.deepEqual(got.runs.map((one) => (one.kind === 'refused' ? `refused:${one.end}` : one.kind)), ['answered', 'refused:door'], 'the next place was refused by the door, with no spawn');
});
