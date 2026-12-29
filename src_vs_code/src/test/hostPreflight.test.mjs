import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as net from 'node:net';
import * as path from 'node:path';
import { test } from 'node:test';
import { DOWNLOAD_ATTEMPTS, connectsTo, displaySocket, parseArgs, preflight, runCommand } from '../../scripts/host-preflight.mjs';
import { main } from '../../scripts/run-host.mjs';
import { owned } from '../../scripts/owned.mjs';

/**
 * The real-editor job's setup check (`scripts/host-preflight.mjs`, issue #1180), through its seams: no editor is downloaded and no
 * process is spawned. What it pins: each broken setup is named in its own sentence, the download — and nothing else — is tried
 * {@link DOWNLOAD_ATTEMPTS} times, and the editor's path is handed on only when every check passed.
 */

const EXE = '/cache/vscode-linux-x64-1.99.0/code';

/** A world in which every check passes; `over` replaces any seam. Answers the seams and what they saw. */
function world(over = {}) {
  const seen = { downloads: 0, sleeps: [], runs: [], appended: [], removed: [], logs: [], errors: [] };
  const testElectron = {
    downloadAndUnzipVSCode: async () => { seen.downloads += 1; return EXE; },
    resolveCliArgsFromVSCodeExecutablePath: (exe, options) => {
      assert.deepEqual(options, { reuseMachineInstall: true }, 'the CLI must get no profile folders of test-electron\'s own');
      return [`${exe}-cli`];
    },
    ...over.testElectron,
  };
  const replies = {
    '--version': { code: 0, stdout: '1.99.0\nabc123\nx64\n', stderr: '' },
    '--install-extension': { code: 0, stdout: 'Extension installed.\n', stderr: '' },
    '--list-extensions': { code: 0, stdout: 'remsoftdev.connect-other-ais@2.7.0\n', stderr: '' },
    ...over.replies,
  };
  const seams = {
    argv: ['--vsix', '/tmp/x.vsix', '--export-env', '/gh/env'],
    importTestElectron: async () => testElectron,
    exists: () => true,
    socketAnswers: async () => undefined,
    nonEmpty: () => true,
    executable: () => {},
    run: async (file, args, { env }) => {
      seen.runs.push({ file, args, env });
      const verb = args.find((arg) => arg in replies);
      return replies[verb];
    },
    sleep: async (ms) => { seen.sleeps.push(ms); },
    makeTemp: () => '/tmp/coai-pf-1',
    removeTemp: (folder) => { seen.removed.push(folder); },
    appendEnv: (file, line) => { seen.appended.push([file, line]); },
    manifest: () => ({ publisher: 'remsoftdev', name: 'connect-other-ais', version: '2.7.0' }),
    env: { DISPLAY: ':99' },
    platform: 'linux',
    root: '/ext',
    log: (line) => { seen.logs.push(line); },
    error: (line) => { seen.errors.push(line); },
  };
  const rest = Object.fromEntries(Object.entries(over).filter(([key]) => key !== 'testElectron' && key !== 'replies'));

  return { seams: { ...seams, ...rest }, seen };
}

const said = (seen) => seen.errors.join('\n');

test('a sound setup passes, prints the editor\'s version and hands its path on', async () => {
  const { seams, seen } = world();
  assert.equal(await preflight(seams), 0);
  assert.deepEqual(seen.appended, [['/gh/env', `COAI_HOST_VSCODE=${EXE}\n`]]);
  assert.ok(seen.logs.some((line) => line.includes(`VS Code 1.99.0 (abc123) at ${EXE}`)));
  assert.ok(seen.logs.some((line) => line.includes('remsoftdev.connect-other-ais@2.7.0 installs')));
  assert.deepEqual(seen.removed, ['/tmp/coai-pf-1']);
  const install = seen.runs.find((one) => one.args.includes('--install-extension'));
  assert.deepEqual(install.args, ['--extensions-dir', '/tmp/coai-pf-1/e', '--user-data-dir', '/tmp/coai-pf-1/u', '--install-extension', '/tmp/x.vsix', '--force']);
});

test('arguments that are wrong answer 64 and name the argument', async () => {
  for (const [argv, words] of [[[], '--vsix PATH is required'], [['--vsix'], '--vsix needs a value'], [['--vsix', 'a', '--nope', 'b'], 'unknown argument --nope']]) {
    const { seams, seen } = world({ argv });
    assert.equal(await preflight(seams), 64);
    assert.match(said(seen), new RegExp(words.replaceAll('-', '\\-')));
  }
  assert.deepEqual(parseArgs(['--vsix', 'p', '--vscode-version', '1.90.0']), { vsix: 'p', exportEnv: undefined, vscodeVersion: '1.90.0' });
});

test('node dependencies that do not load are named', async () => {
  const { seams, seen } = world({ importTestElectron: async () => { throw new Error('Cannot find package'); } });
  assert.equal(await preflight(seams), 1);
  assert.match(said(seen), /node dependencies are not installed: @vscode\/test-electron cannot be loaded \(Cannot find package\)/);
});

test('missing compiled output and a missing package are named, and nothing is downloaded', async () => {
  const noBundle = world({ exists: (file) => file !== path.join('/ext', 'dist', 'extension.js') });
  assert.equal(await preflight(noBundle.seams), 1);
  assert.match(said(noBundle.seen), /the extension's compiled output is missing: .*dist.extension\.js/);
  const noPackage = world({ exists: (file) => file !== '/tmp/x.vsix' });
  assert.equal(await preflight(noPackage.seams), 1);
  assert.match(said(noPackage.seen), /the extension package is missing: \/tmp\/x\.vsix/);
  assert.equal(noBundle.seen.downloads + noPackage.seen.downloads, 0);
});

test('a display that is not up is named: no DISPLAY, or no X socket', async () => {
  const none = world({ env: {} });
  assert.equal(await preflight(none.seams), 1);
  assert.match(said(none.seen), /the virtual display is not up: DISPLAY is not set/);
  const noSocket = world({ env: { DISPLAY: ':99.0' }, exists: (file) => file !== '/tmp/.X11-unix/X99' });
  assert.equal(await preflight(noSocket.seams), 1);
  assert.match(said(noSocket.seen), /DISPLAY=:99\.0 has no X server socket \/tmp\/\.X11-unix\/X99/);
  assert.deepEqual(displaySocket('unix:1'), { socket: '/tmp/.X11-unix/X1' });
  assert.deepEqual(displaySocket('localhost:10.0'), { network: true });
  assert.deepEqual(displaySocket('nonsense'), { unsupported: true });
});

test('the download is tried again after a failure, with the waits, and the run goes on when it lands', async () => {
  let calls = 0;
  const { seams, seen } = world({ testElectron: { downloadAndUnzipVSCode: async () => { calls += 1; if (calls < 3) throw new Error(`ECONNRESET ${calls}`); return EXE; } } });
  assert.equal(await preflight({ ...seams, waits: [10_000, 30_000] }), 0);
  assert.equal(calls, 3);
  assert.deepEqual(seen.sleeps, [10_000, 30_000]);
  assert.ok(seen.logs.some((line) => line.includes('VS Code download attempt 1/3 failed: ECONNRESET 1; trying again in 10 s')));
});

test('a download that fails every attempt is named with its last reason, after exactly three tries', async () => {
  let calls = 0;
  const { seams, seen } = world({ testElectron: { downloadAndUnzipVSCode: async () => { calls += 1; throw new Error('Failed to download and unzip VS Code'); } } });
  assert.equal(await preflight(seams), 1);
  assert.equal(calls, DOWNLOAD_ATTEMPTS);
  assert.equal(seen.sleeps.length, DOWNLOAD_ATTEMPTS - 1);
  assert.match(said(seen), /VS Code download failed after 3 attempts: Failed to download and unzip VS Code/);
  assert.deepEqual(seen.appended, []);
});

test('a download that outlives its wall clock is final: not tried again', async () => {
  let calls = 0;
  const { seams, seen } = world({ testElectron: { downloadAndUnzipVSCode: () => { calls += 1; return new Promise(() => {}); } } });
  assert.equal(await preflight({ ...seams, wallMs: 5 }), 1);
  assert.equal(calls, 1);
  assert.match(said(seen), /VS Code download failed: attempt 1\/3 did not finish within/);
});

test('an editor that does not run is named and the download is not tried again', async () => {
  const { seams, seen } = world({ replies: { '--version': { code: 127, stdout: '', stderr: 'error while loading shared libraries: libnss3.so' } } });
  assert.equal(await preflight(seams), 1);
  assert.equal(seen.downloads, 1);
  assert.match(said(seen), /the downloaded VS Code is not valid: .* --version exited 127 and printed "error while loading shared libraries: libnss3\.so"/);
  const notExecutable = world({ executable: () => { throw new Error('EACCES'); } });
  assert.equal(await preflight(notExecutable.seams), 1);
  assert.match(said(notExecutable.seen), /the downloaded VS Code is not valid: .* is not an executable file \(EACCES\)/);
});

test('a package the editor refuses, or does not list, is named; the install folder is removed either way', async () => {
  const refused = world({ replies: { '--install-extension': { code: 1, stdout: '', stderr: 'Unable to install extension: requires VS Code ^1.200.0' } } });
  assert.equal(await preflight(refused.seams), 1);
  assert.match(said(refused.seen), /the extension did not install: the editor's --install-extension exited 1: Unable to install extension: requires VS Code \^1\.200\.0/);
  assert.deepEqual(refused.seen.removed, ['/tmp/coai-pf-1']);
  const unlisted = world({ replies: { '--list-extensions': { code: 0, stdout: 'remsoftdev.connect-other-ais@2.6.0\n', stderr: '' } } });
  assert.equal(await preflight(unlisted.seams), 1);
  assert.match(said(unlisted.seen), /remsoftdev\.connect-other-ais@2\.7\.0 is not listed by the editor \(listed: remsoftdev\.connect-other-ais@2\.6\.0\)/);
  assert.deepEqual(unlisted.seen.removed, ['/tmp/coai-pf-1']);
  assert.deepEqual([...refused.seen.appended, ...unlisted.seen.appended], []);
});

test('every editor command runs without the variables that make it plain Node, and Actions get an annotation', async () => {
  const { seams, seen } = world({ env: { DISPLAY: ':99', ELECTRON_RUN_AS_NODE: '1', VSCODE_PID: '7', VSCODE_IPC_HOOK_CLI: '/run/vscode.sock', KEEP: 'yes', GITHUB_ACTIONS: 'true' }, replies: { '--version': { code: 1, stdout: '', stderr: 'bad option' } } });
  assert.equal(await preflight(seams), 1);
  for (const one of seen.runs) {
    assert.equal(one.env.ELECTRON_RUN_AS_NODE, undefined);
    assert.equal(one.env.VSCODE_PID, undefined);
    assert.equal(one.env.VSCODE_IPC_HOOK_CLI, undefined);
    assert.equal(one.env.KEEP, 'yes');
  }
  assert.ok(seen.errors.some((line) => line.startsWith('::error title=real-editor setup::the downloaded VS Code is not valid')));
});

test('run-host: an editor named by COAI_HOST_VSCODE that is not there fails before any launch', async (t) => {
  const errors = [];
  let launches = 0;
  const code = await main({
    launch: async () => { launches += 1; },
    bundle: () => {},
    env: { COAI_HOST_VSCODE: '/gone/code' },
    root: owned.ownedDir(t, 'pfroot'),
    onExit: () => {},
    log: () => {},
    error: (line) => { errors.push(line); },
    exists: () => false,
  });
  assert.equal(code, 1);
  assert.equal(launches, 0);
  assert.match(errors.join('\n'), /COAI_HOST_VSCODE names \/gone\/code, which does not exist: in CI run the preflight step again; locally unset COAI_HOST_VSCODE/);
});

test('a listing that fails says why, and an export file that cannot be written is named', async () => {
  const listing = world({ replies: { '--list-extensions': { code: 1, stdout: '', stderr: 'EACCES: permission denied, open extensions.json' } } });
  assert.equal(await preflight(listing.seams), 1);
  assert.match(said(listing.seen), /the editor's --list-extensions exited 1: EACCES: permission denied, open extensions\.json/);
  const unwritable = world({ appendEnv: () => { throw new Error('ENOENT: no such file or directory'); } });
  assert.equal(await preflight(unwritable.seams), 1);
  assert.match(said(unwritable.seen), /the editor's path could not be handed on: \/gh\/env cannot be written \(ENOENT/);
  const empty = world({ argv: ['--vsix', 'p', '--export-env', ''] });
  assert.equal(await preflight(empty.seams), 64);
  assert.match(said(empty.seen), /--export-env needs a value/);
});

// A REAL process, because the bound is about processes: a grandchild that keeps the pipes open, and a command that never ends.
test('an editor command is answered when it exits even if a grandchild holds its output, and stopped at its deadline', { skip: process.platform === 'win32' }, async () => {
  const quick = await runCommand('/bin/sh', ['-c', 'echo done; (sleep 20) & exit 0'], { env: process.env, ms: 30_000, afterExitMs: 200 });
  assert.equal(quick.code, 0);
  assert.match(quick.stdout, /done/);
  const started = Date.now();
  const hung = await runCommand('/bin/sh', ['-c', 'sleep 20'], { env: process.env, ms: 200, killGraceMs: 100 });
  assert.equal(hung.code, -1);
  assert.match(hung.stderr, /stopped after 0 s without finishing/);
  assert.ok(Date.now() - started < 5_000, 'the deadline answered late');
  const missing = await runCommand('/nonexistent/code', ['--version'], { env: process.env });
  assert.equal(missing.code, -1);
  assert.match(missing.stderr, /it did not start: spawn \/nonexistent\/code ENOENT/);
});

test('a socket nobody answers on is a display that is not up, and a folder that cannot be made is named', async () => {
  const stale = world({ socketAnswers: async () => 'ECONNREFUSED' });
  assert.equal(await preflight(stale.seams), 1);
  assert.match(said(stale.seen), /the virtual display is not up: nothing answers on \/tmp\/\.X11-unix\/X99 \(ECONNREFUSED\); its X server has exited/);
  assert.equal(stale.seen.downloads, 0);
  const noFolder = world({ makeTemp: () => { throw new Error('ENOSPC: no space left on device'); } });
  assert.equal(await preflight(noFolder.seams), 1);
  assert.match(said(noFolder.seen), /the extension's install could not be checked: no temporary folder for it \(ENOSPC/);
});

test('the socket probe tells a live server from a file left behind', { skip: process.platform === 'win32' }, async (t) => {
  const folder = owned.ownedDir(t, 'sock');
  const live = path.join(folder, 'X1');
  const server = net.createServer((client) => { client.destroy(); });
  await new Promise((ready) => { server.listen(live, ready); });
  try {
    assert.equal(await connectsTo(live), undefined);
  } finally {
    await new Promise((closed) => { server.close(closed); });
  }
  const leftBehind = path.join(folder, 'X2');
  fs.writeFileSync(leftBehind, '');
  assert.match(await connectsTo(leftBehind), /^E[A-Z]+$/);
});

test('at its deadline the whole group is stopped, even a descendant that ignores SIGTERM, before the answer comes', { skip: process.platform === 'win32' }, async () => {
  const stubborn = await runCommand('/bin/sh', ['-c', 'trap "" TERM; sleep 20 & echo $!; wait'], { env: process.env, ms: 300, killGraceMs: 200 });
  assert.equal(stubborn.code, -1);
  const pid = Number(stubborn.stdout.trim());
  assert.ok(pid > 0, `no descendant pid in ${JSON.stringify(stubborn.stdout)}`);
  const alive = () => { try { process.kill(pid, 0); return true; } catch { return false; } };
  for (let waited = 0; alive() && waited < 3_000; waited += 50) {
    await new Promise((wake) => { setTimeout(wake, 50); });
  }
  assert.equal(alive(), false, `descendant ${pid} outlived the deadline`);
});
