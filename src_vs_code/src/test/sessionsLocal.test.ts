import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { chmodSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import type { CredsArgs } from '../credsMcpClient';
import { endSession } from '../sessionEnd';
import { attachSession, resumeSession, RESUME_LOCAL_SENTENCE } from '../sessionCommands';
import { localIdOf } from '../sessionLocalId';
import { recordsIn, SavedRecords } from '../sessionRecords';
import { keepLocalUser, LocalPort, realLocalExec, runningSessions, startScript, type LocalHere, type LocalLaunch, type LocalRun } from '../sessionsLocal';
import { buildRecordsTree } from '../sessionsTree';
import { viewItems } from '../sessionsView';

/**
 * The local road of the saved sessions (issue #1167): the exact words a terminal is started with on each road, the refusals before anything starts, the start script as a real `/bin/sh` runs it,
 * and the list and the end against a real tmux on a PRIVATE socket (never the default server). Critical only: the argv is the shell boundary, and End is what Remove trusts before it drops a record.
 */

const UUID = '123e4567-e89b-12d3-a456-426614174000';
const MACHINE = '0123abcd';
const HOST = 'deadbeef';
const WINDOWS: LocalHere = { machine: MACHINE, host: HOST, hostLabel: 'pc', window: { kind: 'windows', system32: 'C:\\Windows\\System32' }, home: 'C:\\Users\\me' };
const WSL: LocalHere = { machine: MACHINE, host: HOST, hostLabel: 'pc', window: { kind: 'wsl', distro: 'Ubuntu' }, home: '/home/me', user: 'me' };
const UBUNTU = localIdOf({ kind: 'wsl', machine: MACHINE, distro: 'Ubuntu' });
const NAMED = { program: 'claude', resume: UUID, name: 'work' };
const SCRIPT = `s=\${SHELL:-sh}; case $s in *csh) s=sh;; esac; $s -l -c 'exec claude --resume ${UUID} --name work'; c=$?; case $c in 0|127) exit $c;; esac; echo; echo coai: Claude Code ended with an error. No new conversation was started. To look for the earlier one run claude --resume and press Ctrl+A.; exec $s -l`;

/** A port whose terminals are recorded (and `open` names the titles that are already open). */
function portOn(here: LocalHere, openTitles: readonly string[] = []): { readonly port: LocalPort; readonly opened: LocalLaunch[] } {
  const opened: LocalLaunch[] = [];
  const port = new LocalPort({ here, terminals: { show: (name) => openTitles.includes(name), open: (launch) => { opened.push(launch); } }, exec: () => Promise.reject(new Error('no run expected')) });

  return { port, opened };
}

const open = (port: LocalPort, args: CredsArgs) => port.call('creds_open_terminal', args).result;

test('Windows window: a WSL session starts wsl.exe of System32 with the distro, home, --exec tmux and the start script, word for word (#1167)', async () => {
  const { port, opened } = portOn(WINDOWS);
  const outcome = await open(port, { entry: UBUNTU, session: 'work', sessionMode: 'create-or-attach', start: NAMED });
  assert.equal(outcome.kind, 'ok');
  assert.deepEqual(opened, [{
    name: 'coai local: WSL: Ubuntu [work]',
    shellPath: 'C:\\Windows\\System32\\wsl.exe',
    shellArgs: ['-d', 'Ubuntu', '--cd', '~', '--exec', 'tmux', 'new-session', '-A', '-s', 'work', '--', '/bin/sh', '-c', SCRIPT],
  }]);
  await open(port, { entry: UBUNTU, session: 'work', sessionMode: 'attach-only' });
  assert.deepEqual(opened[1].shellArgs, ['-d', 'Ubuntu', '--cd', '~', '--exec', 'tmux', 'attach-session', '-t', '=work'], 'a reconnect only attaches: it never makes a session');
});

test('WSL window of that distro: the same tmux words run directly, in home, without TMUX; an open title is only shown (#1167)', async () => {
  const { port, opened } = portOn(WSL);
  await open(port, { entry: UBUNTU, session: 'work', sessionMode: 'create-or-attach' });
  assert.deepEqual(opened, [{ name: 'coai local: WSL: Ubuntu [work]', shellPath: 'tmux', shellArgs: ['new-session', '-A', '-s', 'work'], cwd: '/home/me', env: { TMUX: null } }]);
  const shown = portOn(WSL, ['coai local: WSL: Ubuntu [work]']);
  const again = await open(shown.port, { entry: UBUNTU, session: 'work', sessionMode: 'create-or-attach', start: NAMED });
  assert.equal(shown.opened.length, 0);
  assert.equal(again.kind === 'ok' && (again.body as { readonly reused: boolean }).reused, true);
});

test('the commands of the creds road read the local answers: resume opens with the kept id and says so (#1167)', async () => {
  const { port, opened } = portOn(WSL);
  const result = await resumeSession(port, { target: { hostEntryId: UBUNTU, session: 'work', recordId: UUID, recordKept: true, named: true }, readId: () => Promise.resolve(undefined) });
  assert.equal(result.sentence, RESUME_LOCAL_SENTENCE(UUID));
  assert.equal(result.opened, true);
  assert.deepEqual(opened[0].shellArgs, ['new-session', '-A', '-s', 'work', '--', '/bin/sh', '-c', SCRIPT]);
});

test('nothing starts for a creds id, another PC, another distro, a bad name or a start that is not ours (#1167)', async () => {
  const bad: readonly CredsArgs[] = [
    { entry: 'h-1', session: 'work', sessionMode: 'create-or-attach' },
    { entry: localIdOf({ kind: 'wsl', machine: 'ffffffff', distro: 'Ubuntu' }), session: 'work', sessionMode: 'create-or-attach' },
    { entry: localIdOf({ kind: 'wsl', machine: MACHINE, distro: 'Debian' }), session: 'work', sessionMode: 'create-or-attach' },
    { entry: UBUNTU, session: '-x', sessionMode: 'create-or-attach' },
    { entry: UBUNTU, session: 'a;b', sessionMode: 'create-or-attach' },
    { entry: UBUNTU, session: 'work', sessionMode: 'create-or-attach', start: { program: 'bash' } },
    { entry: UBUNTU, session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', resume: "x' ; rm -rf ~ '" } },
    { entry: UBUNTU, session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', name: "a'b" } },
    { entry: UBUNTU, session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', folder: "/tmp/'x" } },
    { entry: UBUNTU, session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', extra: 'x' } },
    { entry: UBUNTU, session: 'work', sessionMode: 'create-or-attach', start: { program: 'claude', sessionId: UUID, resumeIfSaved: true } },
    { entry: UBUNTU, session: 'work', sessionMode: 'attach-only', start: { program: 'claude' } },
  ];
  const { port, opened } = portOn(WSL);
  for (const args of bad) {
    assert.equal((await open(port, args)).kind, 'refused', JSON.stringify(args));
  }
  assert.equal(opened.length, 0);
  const attached = await attachSession(port, { hostEntryId: 'h-1', session: 'work' }, 'create-or-attach');
  assert.equal(attached.opened, undefined);
});

test('the start script really runs: a conversation that is not found is said, leaves a login shell and never starts a new one; a made id starts one with the first prompt (#1167, #1233)', () => {
  const dir = mkdtempSync(join(tmpdir(), 'coai-local-start-'));
  try {
    const log = join(dir, 'claude.log');
    const fake = join(dir, 'bin');
    spawnSync('mkdir', [fake]);
    writeFileSync(join(fake, 'claude'), `#!/bin/sh\nprintf '%s\\n' "$*" >> '${log}'\nexit \${FAKE_EXIT:-0}\n`);
    chmodSync(join(fake, 'claude'), 0o755);
    // The profile of the login shell puts `claude` on PATH, as the native install does.
    writeFileSync(join(dir, '.profile'), `PATH='${fake}':$PATH\n`);
    const run = (start: Parameters<typeof startScript>[0], exit: number) => spawnSync('/bin/sh', ['-c', startScript(start)], { env: { HOME: dir, SHELL: '/bin/sh', PATH: '/usr/bin:/bin', FAKE_EXIT: String(exit) }, input: 'echo the shell is open\n', encoding: 'utf8', timeout: 20_000 });

    const lost = run({ resume: UUID, name: 'work' }, 1);
    assert.match(lost.stdout, /No new conversation was started[^]*the shell is open/u);
    const found = run({ resume: UUID, name: 'work' }, 0);
    assert.deepEqual([found.status, found.stdout], [0, ''], 'the end of a found conversation ends the session, as before');
    assert.equal(run({ resume: UUID, name: 'work' }, 127).status, 127, 'no claude at all keeps the code that the message of a closed terminal explains');
    run({ sessionId: UUID, name: 'work' }, 0);
    assert.deepEqual(readFileSync(log, 'utf8').trim().split('\n'), [...Array<string>(3).fill(`--resume ${UUID} --name work`), `--session-id ${UUID} --name work Hello`]);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

const hasTmux = spawnSync('tmux', ['-V']).status === 0;

test('a real tmux on a private socket: list finds the session, End ends it, a second End says it is not there (#1167)', { skip: hasTmux ? false : 'tmux is not installed' }, async () => {
  // A tmux inside the owner's tmux must never be reached: TMUX is dropped, and every call names the private socket.
  delete process.env['TMUX'];
  const dir = mkdtempSync(join(tmpdir(), 'coai-local-tmux-'));
  const socket = join(dir, 'sock');
  const own = { kind: 'this' as const, machine: MACHINE, host: HOST };
  const here: LocalHere = { machine: MACHINE, host: HOST, hostLabel: 'pc', window: { kind: 'unix' }, home: dir };
  const id = localIdOf(own);
  const port = new LocalPort({ here, terminals: { show: () => false, open: () => undefined }, exec: realLocalExec, socket });
  try {
    assert.deepEqual(await runningSessions(id, here, realLocalExec, socket), { kind: 'names', names: [] }, 'no server yet is an empty list, not a failure');
    assert.equal(spawnSync('tmux', ['-S', socket, 'new-session', '-d', '-s', 'work', 'sleep 600']).status, 0);
    assert.deepEqual(await runningSessions(id, here, realLocalExec, socket), { kind: 'names', names: ['work'] });
    assert.equal((await endSession(port, { hostEntryId: id, session: 'work' })).outcome, 'ended');
    // The last session ended, so its server exits; while it exits a client is told "server exited unexpectedly", which is no proof of anything. Wait until it is gone.
    for (let tries = 0; tries < 30 && !/no server running/u.test(spawnSync('tmux', ['-S', socket, 'ls'], { encoding: 'utf8' }).stderr); tries += 1) {
      await new Promise((resolve) => { setTimeout(resolve, 100); });
    }
    assert.equal((await endSession(port, { hostEntryId: id, session: 'work' })).outcome, 'not_there');
  } finally {
    spawnSync('tmux', ['-S', socket, 'kill-server']);
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a list never follows an inherited TMUX to another server: it asks the server the terminal attaches to (#1167, code gate)', { skip: hasTmux ? false : 'tmux is not installed' }, async () => {
  // Both servers are private: TMUX_TMPDIR moves the "default" server into a temp folder, so the owner's server is never asked, and TMUX names a second private one.
  const dir = mkdtempSync(join(tmpdir(), 'coai-local-env-'));
  const other = join(dir, 'other');
  const saved = { TMUX: process.env['TMUX'], TMUX_TMPDIR: process.env['TMUX_TMPDIR'] };
  const here: LocalHere = { machine: MACHINE, host: HOST, hostLabel: 'pc', window: { kind: 'unix' }, home: dir };
  try {
    process.env['TMUX_TMPDIR'] = dir;
    delete process.env['TMUX'];
    assert.equal(spawnSync('tmux', ['-S', other, 'new-session', '-d', '-s', 'work', 'sleep 600']).status, 0);
    process.env['TMUX'] = `${other},1,0`;
    assert.deepEqual(await runningSessions(localIdOf({ kind: 'this', machine: MACHINE, host: HOST }), here, realLocalExec), { kind: 'names', names: [] }, 'the session of the server that TMUX names is not listed');
  } finally {
    delete process.env['TMUX'];
    spawnSync('tmux', ['-S', other, 'kill-server']);
    Object.assign(process.env, Object.fromEntries(Object.entries(saved).filter(([, value]) => value !== undefined)));
    if (saved.TMUX_TMPDIR === undefined) {
      delete process.env['TMUX_TMPDIR'];
    }
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a record of a local target is kept; a malformed local id is not a record (#1167)', () => {
  const kept = recordsIn([
    { hostEntryId: UBUNTU, sessionName: 'work', hostName: 'WSL: Ubuntu' },
    { hostEntryId: 'wsl:0123abcd:Ub untu', sessionName: 'work', hostName: 'x' },
    { hostEntryId: 'this:', sessionName: 'work', hostName: 'x' },
    { hostEntryId: 'wsl:XYZ:Ubuntu', sessionName: 'work', hostName: 'x' },
  ]);
  assert.deepEqual(kept.map((one) => one.hostEntryId), [UBUNTU]);
});

test('a record without a user gets the OS user of its distro at Resume and stands under it; a name that cannot be read changes nothing, and a stopped distro is not started for it (#1211)', async () => {
  let stored: unknown = [{ hostEntryId: UBUNTU, sessionName: 'work', hostName: 'WSL: Ubuntu', future: 7 }];
  const records = new SavedRecords({ get: <T>() => stored as T, update: (_key, next) => { stored = next; return Promise.resolve(); } });
  const userRow = (): string => {
    const tree = buildRecordsTree(records.list(), []);
    const row = tree === undefined ? undefined : viewItems([], { kind: 'ready', tree, foldersNote: '' })[1].children[0];

    return `${row?.label}|${row?.description}`;
  };
  const ran = (stdout: string, code = 0): LocalRun => ({ code, stdout, stderr: '' });
  /** Resume from a Windows window whose `wsl.exe` answers `id` and the list of the running distros; the words of every run. */
  const resume = async (id: LocalRun, reused = false, running = ran('')): Promise<readonly string[]> => {
    const runs: string[] = [];
    const { port, opened } = portOn(WINDOWS, reused ? ['coai local: WSL: Ubuntu [work]'] : []);
    const result = await resumeSession(port, { target: { hostEntryId: UBUNTU, session: 'work', recordId: UUID, recordKept: true, named: true }, readId: () => Promise.resolve(undefined) });
    assert.equal(result.opened, true);
    assert.equal(opened.length, reused ? 0 : 1);
    await keepLocalUser({ hostEntryId: UBUNTU, name: 'work' }, result, { here: WINDOWS, records, exec: (file, args) => { runs.push([file, ...args].join(' ')); return Promise.resolve(args.includes('--running') ? running : id); } });

    return runs;
  };
  const READ = 'C:\\Windows\\System32\\wsl.exe -d Ubuntu --cd ~ --exec id -un';
  const RUNNING = 'C:\\Windows\\System32\\wsl.exe --list --running --quiet';

  await resume({ code: -1, stdout: '', stderr: '', ended: 'timeout' });
  assert.equal(userRow(), 'user not known|coai has not read the user yet');

  assert.deepEqual(await resume(ran('alice\n')), [READ]);
  assert.deepEqual(stored, [{ hostEntryId: UBUNTU, sessionName: 'work', hostName: 'WSL: Ubuntu', future: 7, user: 'alice' }]);
  assert.equal(userRow(), 'alice|');

  for (const bad of [ran(''), ran('\n'), ran('bob\neve\n'), ran('bob\n', 1)]) {
    await resume(bad);
    assert.equal(userRow(), 'alice|', JSON.stringify(bad));
  }

  // The tab is still there, and the distro may have been stopped since: `id` runs only when WSL lists it as running.
  for (const stopped of [ran('Debian\r\n'), ran('Ubuntu\r\n', 1)]) {
    assert.deepEqual(await resume(ran('bob\n'), true, stopped), [RUNNING]);
  }
  assert.equal(userRow(), 'alice|');
  assert.deepEqual(await resume(ran('bob\n'), true, ran('Debian\r\nUbuntu\r\n')), [RUNNING, READ]);
  assert.equal(userRow(), 'bob|', 'the default user of the distro changed: the label follows');
});
