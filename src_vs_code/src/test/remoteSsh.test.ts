import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { existsSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { Platform } from '../hostSide';
import { REMOTE_LIMITS, RemoteRun, RemoteSeams, runRemote, sshArgv, sshExecutable } from '../remoteSsh';
import { REMOTE_SCRIPT } from '../remoteScript';
import { Captured, CaptureOptions } from '../versionProbe';

/**
 * The ssh edge (E2.S2, C3), with a fake `capture` that records what it was asked and answers what the test says — and, for
 * the one test that needs it (S2-T21), the REAL `ssh -G` against a hostile configuration.
 *
 * <p>Every sentence about an ssh option in these tests says what is PASSED: the presence of an option on the command line is
 * S2-T2, its effect on the configuration ssh would use is S2-T21, and its refusal against a real server is not observed (M-O3).</p>
 */

const H = 'ai1-dev2';
const S = 'small-tasks';

interface CaptureCall {
  readonly target: string;
  readonly args: readonly string[];
  readonly shell: boolean;
  readonly capMs: number;
  readonly input: string;
  readonly options: CaptureOptions | undefined;
}

interface Fake {
  readonly seams: RemoteSeams;
  readonly calls: CaptureCall[];
  readonly logs: string[];
}

/** A `RemoteSeams` whose `capture` records its arguments and answers `answer`; `exists` answers `exists`; `log` collects lines. */
function fake(answer: Captured | (() => Promise<Captured>), over: { readonly exists?: boolean | (() => Promise<boolean>); readonly platform?: Platform; readonly env?: NodeJS.ProcessEnv } = {}): Fake {
  const calls: CaptureCall[] = [];
  const logs: string[] = [];
  const exists = over.exists ?? true;
  const seams: RemoteSeams = {
    capture: (target, args, shell, capMs, _stop, _env, input = '', options) => {
      calls.push({ target, args: [...args], shell, capMs, input, options });

      return typeof answer === 'function' ? answer() : Promise.resolve(answer);
    },
    exists: typeof exists === 'function' ? exists : () => Promise.resolve(exists),
    log: (line) => {
      logs.push(line);
    },
    platform: over.platform ?? 'linux',
    env: over.env ?? {},
  };

  return { seams, calls, logs };
}

const OK: Captured = { code: 0, output: 'x', stderrTail: '' };
const refusalOf = (run: RemoteRun): string => (run.kind === 'refused' ? run.refusal : `not refused: ${JSON.stringify(run)}`);

test('S2-T3: a bad host or operand throws before any spawn', async () => {
  for (const host of ['-oProxyCommand=x', 'h;id', 'h\n', 'h\0', 'a b', 'user@h', '']) {
    assert.throws(() => sshArgv(host, [S]), Error, `the host ${JSON.stringify(host)} was given to ssh`);
    const spy = fake(OK);
    assert.match(refusalOf(await runRemote(host, S, [S], REMOTE_SCRIPT, REMOTE_LIMITS, spy.seams)), /cannot be given to ssh safely/u);
    assert.equal(spy.calls.length, 0, `the host ${JSON.stringify(host)} reached a spawn`);
  }
  const operands: ReadonlyArray<readonly string[]> = [["a'b"], ['a b'], ['a\nb'], ['a\0b'], [S, 'id', 'x'], [S, 'titles', '..']];
  for (const bad of operands) {
    assert.throws(() => sshArgv(H, bad), Error, `the operands ${JSON.stringify(bad)} were given to ssh`);
    const spy = fake(OK);
    const run = await runRemote(H, S, bad, REMOTE_SCRIPT, REMOTE_LIMITS, spy.seams);
    assert.equal(refusalOf(run), 'This terminal’s name cannot be given to ssh safely, so nothing was read.');
    assert.equal(spy.calls.length, 0, `the fake capture WAS called for ${JSON.stringify(bad)}`);
  }
  const other = fake(OK);
  const mismatch = await runRemote(H, S, ['other-session'], REMOTE_SCRIPT, REMOTE_LIMITS, other.seams);
  assert.match(refusalOf(mismatch), /cannot be given to ssh safely/u, 'the operands name another session than the log label, and the call was not refused');
  assert.equal(other.calls.length, 0, 'the operands name another session than the log label, and capture was called');

  const good = fake(OK);
  assert.deepEqual(await runRemote(H, S, [S], REMOTE_SCRIPT, REMOTE_LIMITS, good.seams), { kind: 'answered', code: 0, stdout: 'x' });
  assert.equal(good.calls.length, 1, 'the companion: a good call DOES reach capture');
});

test('S2-T18: the ssh executable is one absolute path, and its folder is the child\'s', async () => {
  assert.deepEqual(sshExecutable('win32', { SystemRoot: 'D:\\W' }), { path: 'D:\\W\\System32\\OpenSSH\\ssh.exe', cwd: 'D:\\W\\System32\\OpenSSH' });
  assert.equal(sshExecutable('win32', { WINDIR: 'E:\\Win' }).path, 'E:\\Win\\System32\\OpenSSH\\ssh.exe');
  assert.deepEqual(sshExecutable('win32', {}), { path: 'C:\\Windows\\System32\\OpenSSH\\ssh.exe', cwd: 'C:\\Windows\\System32\\OpenSSH' });
  for (const platform of ['linux', 'darwin'] as const) {
    assert.deepEqual(sshExecutable(platform, {}), { path: '/usr/bin/ssh', cwd: '/usr/bin' }, `${platform}: the ssh is not the one absolute path`);
  }

  const spy = fake(OK, { platform: 'win32', env: { SystemRoot: 'D:\\W' } });
  await runRemote(H, S, [S], REMOTE_SCRIPT, REMOTE_LIMITS, spy.seams);
  assert.equal(spy.calls[0]?.target, 'D:\\W\\System32\\OpenSSH\\ssh.exe', 'ssh is not the absolute path (a bare ssh would be looked up in the working folder)');
  assert.equal(spy.calls[0]?.options?.cwd, 'D:\\W\\System32\\OpenSSH', 'the working folder of the ssh child is not the folder of the executable');

  const linux = fake(OK);
  await runRemote(H, S, [S], REMOTE_SCRIPT, REMOTE_LIMITS, linux.seams);
  assert.equal(linux.calls[0]?.target, '/usr/bin/ssh');
  assert.equal(linux.calls[0]?.options?.cwd, '/usr/bin', 'the working folder of the ssh child is not the folder of the executable');

  const missing = fake(OK, { exists: false, platform: 'win32', env: { SystemRoot: 'D:\\W' } });
  const refusal = refusalOf(await runRemote(H, S, [S], REMOTE_SCRIPT, REMOTE_LIMITS, missing.seams));
  assert.equal(refusal, 'ssh was not found at “D:\\W\\System32\\OpenSSH\\ssh.exe”, so the Claude session on “ai1-dev2” cannot be read. Install the Windows optional feature “OpenSSH Client”.');
  assert.equal(missing.calls.length, 0, 'ssh was started although it is not there');
  const missingLinux = fake(OK, { exists: false });
  assert.equal(refusalOf(await runRemote(H, S, [S], REMOTE_SCRIPT, REMOTE_LIMITS, missingLinux.seams)), 'ssh was not found at “/usr/bin/ssh”, so the Claude session on “ai1-dev2” cannot be read.');
});

test('S2-T19: one log line for a call that did not answer 0, and nothing of the conversation in it', async () => {
  const lines = async (answer: Captured, over: Parameters<typeof fake>[1] = {}): Promise<string[]> => {
    const spy = fake(answer, over);
    await runRemote(H, S, [S], REMOTE_SCRIPT, REMOTE_LIMITS, spy.seams);

    return spy.logs;
  };

  const denied = await lines({ code: 255, output: '', stderrTail: 'debug\nPermission denied (publickey).\n' });
  assert.equal(denied.length, 1);
  assert.equal(denied[0], 'ConnectOtherAIs: remote read host=ai1-dev2 session=small-tasks end=exit 255 stderr=debug | Permission denied (publickey).', 'the log line holds more or less than the host, the session, the end and the stderr tail (an operand or the stdout is in it)');

  const ends: ReadonlyArray<readonly [Captured, string, Parameters<typeof fake>[1]]> = [
    [{ code: -1, output: '', ended: 'timeout', stderrTail: '' }, 'end=timeout', {}],
    [{ code: -1, output: '', ended: 'capped', stderrTail: '' }, 'end=capped', {}],
    [{ code: -1, output: '', ended: 'not-started', stderrTail: 'spawn ssh ENOENT' }, 'end=not-started', {}],
    [OK, 'end=no-ssh', { exists: false }],
    [{ code: 3, output: 'x', stderrTail: '' }, 'end=exit 3', {}],
  ];
  for (const [answer, end, over] of ends) {
    const got = await lines(answer, over);
    assert.equal(got.length, 1, `${end}: not exactly one log line`);
    assert.ok(got[0]?.includes(end) && got[0].includes('host=ai1-dev2') && got[0].includes('session=small-tasks'), `${end}: ${got[0]}`);
  }
  assert.deepEqual(await lines(OK), [], 'a call that answered 0 wrote a log line');

  // Nothing of the conversation: not an operand, not stdout.
  const spy = fake({ code: 3, output: 'TRANSCRIPT-MARK', stderrTail: 'ssh said this' });
  await runRemote(H, S, [S, 'titles', '-home-git-secret'], REMOTE_SCRIPT, REMOTE_LIMITS, spy.seams);
  assert.equal(spy.logs.length, 1);
  assert.ok(!spy.logs[0]?.includes('-home-git-secret'), 'the folder name is in the log line');
  assert.ok(!spy.logs[0]?.includes('TRANSCRIPT-MARK'), 'the stdout is in the log line');

  // A bad operand: the fixed line, with no value in it.
  const bad = fake(OK);
  await runRemote(H, S, ["a'b-SECRET"], REMOTE_SCRIPT, REMOTE_LIMITS, bad.seams);
  assert.deepEqual(bad.logs, ['ConnectOtherAIs: remote read refused before ssh: a host, a session or an operand failed its rule']);
  assert.ok(!bad.logs.join('').includes('SECRET'));
});

/** The configuration of M-G1: every setting the options of this call must win over. */
const HOSTILE_CONFIG = `Host vmx
  RemoteCommand /bin/false
  RequestTTY force
  LocalForward 127.0.0.1:18080 127.0.0.1:80
  RemoteForward 127.0.0.1:18081 127.0.0.1:80
  DynamicForward 127.0.0.1:18082
  ForwardAgent yes
  ForwardX11 yes
  ControlMaster auto
  ControlPath /tmp/coai-test-%C
  ControlPersist 10m
  StrictHostKeyChecking accept-new
  BatchMode no
  LogLevel DEBUG
`;

test('S2-T21: the options win over a person\'s config (the REAL ssh -G)', (context) => {
  const ssh = sshExecutable().path;
  if (!existsSync(ssh)) {
    if (process.env['CI'] === 'true' && process.platform === 'linux') {
      assert.fail(`no ssh at ${ssh}: on the Linux runner of CI the ssh half of S2-T44 must run`);
    }
    context.skip(`no ssh at ${ssh}`);

    return;
  }
  const folder = process.env['COAI_TEST_RUN_FOLDER'];
  assert.ok(folder !== undefined && folder.length > 0, 'the run folder is not set');
  const config = join(folder, `ssh-config-${randomUUID()}`);
  writeFileSync(config, HOSTILE_CONFIG, { mode: 0o600 });
  try {
    const printed = (args: readonly string[]): string => {
      const run = spawnSync(ssh, ['-F', config, '-G', ...args], { encoding: 'utf8' });
      assert.equal(run.status, 0, `ssh -G failed: ${run.stderr}`);

      return run.stdout;
    };

    // The fixture IS hostile: without our options the person's settings are what ssh would use.
    const bare = printed(['vmx']);
    for (const line of ['localforward', 'remoteforward', 'dynamicforward', 'forwardagent yes', 'forwardx11 yes', 'batchmode no', 'remotecommand /bin/false', 'stricthostkeychecking accept-new']) {
      assert.ok(bare.includes(line), `the fixture is not hostile: ${line} is not in ssh -G of the bare configuration`);
    }

    const ours = printed(sshArgv('vmx', [S]));
    const has = (line: string): boolean => ours.split('\n').includes(line);
    const starts = (word: string): boolean => ours.split('\n').some((line) => line.startsWith(word));
    assert.ok(has('batchmode yes'), 'BatchMode=yes does not win over the configuration');
    assert.ok(has('clearallforwardings yes'));
    for (const word of ['localforward', 'remoteforward', 'dynamicforward']) {
      assert.ok(!starts(word), `a ${word} line is still there: ClearAllForwardings=yes did not win`);
    }
    assert.ok(has('forwardagent no') && has('forwardx11 no'));
    assert.ok(has('requesttty false') || has('requesttty no'));
    assert.ok(!starts('remotecommand'), 'the configuration\'s RemoteCommand is still there');
    assert.ok(has('loglevel ERROR') && has('connecttimeout 5'));
    assert.ok(has('stricthostkeychecking true'), `stricthostkeychecking accept-new would accept a host key — ours says: ${ours.split('\n').filter((line) => line.startsWith('stricthostkeychecking')).join()}`);
    // The `control…` lines are NOT asserted: connection sharing stays the person's own (residual 9 of the spec).
  } finally {
    rmSync(config, { force: true });
  }
});

// ───────────────── E1.S3: the runner of the accounts call (contract C3) ─────────────────
