import { spawn } from 'node:child_process';
import { createConnection } from 'node:net';
import { accessSync, appendFileSync, constants, existsSync, mkdtempSync, readFileSync, rmSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { isMain } from './run-tests.mjs';

/**
 * The SETUP of the real-editor job, checked before any scenario runs (issue #1180; owner 2026-12-29: "add a check that everything
 * downloaded, installed and so on").
 *
 * <p><b>Why a separate step.</b> The job "extension · a real editor" became required before a store release. When it was red, a broken
 * setup — the editor's download, the extension's install, the virtual display, the node dependencies — and a broken scenario looked
 * the same: one red step and a long log. This answers the setup questions one by one, stops at the first that fails, and says which
 * in one plain sentence (and, on GitHub Actions, as an `::error` annotation titled "real-editor setup"). A red scenario step after a
 * green preflight is then a red scenario.</p>
 *
 * <p><b>The checks, in order:</b> the node dependencies load; the compiled output and the `.vsix` exist; the virtual display is up
 * (Linux); VS Code downloads (test-electron checks the archive's sha256 itself) — tried up to {@link DOWNLOAD_ATTEMPTS} times, the
 * ONLY retried thing here, and never a scenario; the downloaded editor runs `--version`; the `.vsix` installs into that editor and the
 * editor lists `publisher.name@version`. On success `COAI_HOST_VSCODE=<executable>` is appended to the `--export-env` file, and
 * `run-host.mjs` launches that editor instead of downloading a second time.</p>
 *
 * <p>Usage: `node scripts/host-preflight.mjs --vsix PATH [--export-env FILE] [--vscode-version stable|x.y.z]`. Exit 0: the setup is
 * sound; 1: it is not (the sentence says what); 64: bad arguments, or Windows — this serves the Linux real-editor job (macOS works too)
 * and does not spawn Windows' `code.cmd` through a shell.</p>
 */

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..');

/** How many times the editor's download is tried before the preflight says it failed. */
export const DOWNLOAD_ATTEMPTS = 3;

/** The waits between download attempts: before the second, before the third. */
export const DOWNLOAD_WAITS_MS = [10_000, 30_000];

/**
 * How long ONE download attempt may take, end to end. test-electron's own timeout is an IDLE timeout: a trickling answer or a hung
 * unzip would otherwise hold the step until the job's limit. An attempt that runs out of this is FINAL, not retried: the late attempt
 * may still be writing into the cache folder, and a second one would write into the same folder.
 */
export const DOWNLOAD_WALL_MS = 10 * 60 * 1000;

/** How long one editor command (`--version`, `--install-extension`, `--list-extensions`) may take. */
const CHILD_MS = 2 * 60 * 1000;

/** The prefix of every line this prints, so a reader of a long log can find them. */
const PREFIX = 'real-editor preflight';

/** The arguments, or `{ error }` naming the one that is wrong. */
export function parseArgs(argv) {
  const out = { vsix: undefined, exportEnv: undefined, vscodeVersion: 'stable' };
  const names = { '--vsix': 'vsix', '--export-env': 'exportEnv', '--vscode-version': 'vscodeVersion' };
  for (let i = 0; i < argv.length; i += 1) {
    const key = names[argv[i]];
    if (key === undefined) {
      return { error: `unknown argument ${argv[i]}` };
    }
    const value = argv[i + 1];
    if (value === undefined || value.trim() === '' || value.startsWith('--')) {
      return { error: `${argv[i]} needs a value` };
    }
    out[key] = value;
    i += 1;
  }
  if (out.vsix === undefined) {
    return { error: '--vsix PATH is required: the package whose install is checked' };
  }

  return out;
}

/**
 * Where the X server of `display` listens, for a LOCAL display (`:99`, `:0.0`, `unix:1`); `{ network: true }` for a display on
 * another host (`localhost:10.0`, an SSH-forwarded one), whose socket is not a file; `{ unsupported: true }` for anything else.
 */
export function displaySocket(display) {
  const local = /^(?:unix)?:(\d+)(?:\.\d+)?$/.exec(display);
  if (local !== null) {
    return { socket: `/tmp/.X11-unix/X${local[1]}` };
  }

  return /^[^:]+:\d+(?:\.\d+)?$/.test(display) ? { network: true } : { unsupported: true };
}

/** The last `count` non-empty lines of a command's output, for a sentence that has to say why. */
const tail = (text, count = 5) => text.split(/\r?\n/).map((line) => line.trim()).filter((line) => line !== '').slice(-count).join(' | ');

const reasonOf = (reason) => (reason instanceof Error ? reason.message : String(reason));

/** The most output kept per stream: the END of it, which is where a failure says why. */
const KEEP_BYTES = 1024 * 1024;

/** How long a command's output may stay open after the command itself exited (a grandchild holding the pipes) before it is answered anyway. */
const AFTER_EXIT_MS = 5_000;

/**
 * The editor's command, run once and bounded; answers `{ code, stdout, stderr }` (code -1 when it never ran or was stopped) and
 * never throws. Linux's `bin/code` is a shell script that starts Electron as its child, so the command gets a process GROUP of its
 * own and the deadline stops the whole group (SIGTERM, a grace, then SIGKILL, before the answer); the answer comes then even if a grandchild still
 * holds the pipes open.
 */
export const runCommand = (file, args, { env, ms = CHILD_MS, afterExitMs = AFTER_EXIT_MS, killGraceMs = 2_000 }) => new Promise((resolve) => {
  const out = { stdout: '', stderr: '' };
  let answered = false;
  let stopping = false;
  const answer = (code, why = '') => {
    if (answered) return;
    answered = true;
    clearTimeout(deadline);
    resolve({ code, stdout: out.stdout, stderr: why === '' ? out.stderr : `${out.stderr}\n${why}` });
  };
  const child = spawn(file, args, { env, detached: true, stdio: ['ignore', 'pipe', 'pipe'] });
  const stopGroup = (signal) => {
    try {
      process.kill(-child.pid, signal);
    } catch {
      // the group is already gone
    }
  };
  // SIGTERM, a short grace, then SIGKILL — and only THEN the answer, so a preflight that exits right after it leaves nothing of the group behind.
  const deadline = setTimeout(() => {
    stopping = true;
    stopGroup('SIGTERM');
    setTimeout(() => {
      stopGroup('SIGKILL');
      answer(-1, `stopped after ${Math.round(ms / 1000)} s without finishing`);
    }, killGraceMs);
  }, ms);
  for (const name of ['stdout', 'stderr']) {
    child[name].setEncoding('utf8');
    child[name].on('data', (chunk) => { out[name] = `${out[name]}${chunk}`.slice(-KEEP_BYTES); });
  }
  child.on('error', (reason) => { answer(-1, `it did not start: ${reasonOf(reason)}`); });
  child.on('exit', (code, signal) => {
    const result = code ?? -1;
    const why = code === null ? `ended by ${signal}` : '';
    // Once the deadline has begun stopping the group, only its last step answers: an exit caused by SIGTERM is not the end of the group.
    child.on('close', () => { if (!stopping) answer(result, why); });
    // Whatever of its group still runs once it exited and its grace is over is debris: stopped, so nothing outlives the preflight.
    setTimeout(() => { if (!stopping) { stopGroup('SIGKILL'); answer(result, why); } }, afterExitMs).unref();
  });
});

/** `undefined` when something accepts a connection on the Unix socket `path` within two seconds; otherwise why not. */
export const connectsTo = (path, ms = 2_000) => new Promise((resolve) => {
  const socket = createConnection({ path });
  const done = (why) => {
    clearTimeout(timer);
    socket.destroy();
    resolve(why);
  };
  const timer = setTimeout(() => { done(`no answer within ${Math.round(ms / 1000)} s`); }, ms);
  socket.once('connect', () => { done(undefined); });
  socket.once('error', (reason) => { done(reason.code ?? reasonOf(reason)); });
});

/** One download attempt, bounded by {@link DOWNLOAD_WALL_MS}: `{ path }`, `{ failed }` or `{ timedOut: true }`. */
async function oneDownload(download, options, wallMs) {
  let timer;
  const late = new Promise((resolve) => {
    timer = setTimeout(() => { resolve({ timedOut: true }); }, wallMs);
  });
  try {
    return await Promise.race([download(options).then((path) => ({ path }), (reason) => ({ failed: reasonOf(reason) })), late]);
  } finally {
    clearTimeout(timer);
  }
}

/**
 * The checks, in order; answers the exit code. Every argument after `argv` is a seam of its test: `importTestElectron`, `exists`,
 * `socketAnswers` (the X socket answers), `executable`, `run` (an editor command), `sleep`, `makeTemp`/`removeTemp` (the install's own folder), `appendEnv`, `manifest`,
 * `env`, `platform`, `log`, `error`.
 */
export async function preflight({
  argv = [],
  importTestElectron = () => import('@vscode/test-electron'),
  exists = existsSync,
  socketAnswers = connectsTo,
  nonEmpty = (path) => statSync(path).size > 0,
  executable = (path) => { accessSync(path, constants.X_OK); },
  run = runCommand,
  sleep = (ms) => new Promise((wake) => { setTimeout(wake, ms); }),
  makeTemp = () => mkdtempSync(join(tmpdir(), 'coai-pf-')),
  removeTemp = (folder) => { rmSync(folder, { recursive: true, force: true }); },
  appendEnv = (file, line) => { appendFileSync(file, line); },
  root = ROOT,
  manifest = () => JSON.parse(readFileSync(join(root, 'package.json'), 'utf8')),
  env = process.env,
  platform = process.platform,
  waits = DOWNLOAD_WAITS_MS,
  wallMs = DOWNLOAD_WALL_MS,
  log = console.log,
  error = console.error,
} = {}) {
  const say = (line) => { log(`${PREFIX}: ${line}`); };
  const broken = (sentence) => {
    error(`${PREFIX}: ${sentence}`);
    if (env.GITHUB_ACTIONS === 'true') {
      error(`::error title=real-editor setup::${sentence.replaceAll('\n', ' ')}`);
    }

    return 1;
  };

  const args = parseArgs(argv);
  if (args.error !== undefined) {
    error(`${PREFIX}: ${args.error}`);
    return 64;
  }
  if (platform === 'win32') {
    error(`${PREFIX}: this checks the Linux real-editor job (macOS works too); on Windows run scripts/run-host.mjs directly`);
    return 64;
  }

  // 1. The node dependencies.
  let testElectron;
  try {
    testElectron = await importTestElectron();
  } catch (reason) {
    return broken(`node dependencies are not installed: @vscode/test-electron cannot be loaded (${reasonOf(reason)}); run npm ci in src_vs_code`);
  }
  say('node dependencies: @vscode/test-electron loads');

  // 2. What the build step made.
  for (const built of [join(root, 'dist', 'extension.js'), join(root, 'out', 'test', 'host', 'scenarios.js')]) {
    if (!exists(built)) {
      return broken(`the extension's compiled output is missing: ${built} does not exist (run npm run compile && npm run bundle)`);
    }
  }
  if (!exists(args.vsix) || !nonEmpty(args.vsix)) {
    return broken(`the extension package is missing: ${args.vsix} does not exist or is empty (vsce package did not make it)`);
  }
  say(`compiled output and package: present (${args.vsix})`);

  // 3. The virtual display. VS Code is a desktop application: without a display it never starts, and says nothing useful about why.
  if (platform === 'linux') {
    const display = env.DISPLAY ?? '';
    if (display === '') {
      return broken('the virtual display is not up: DISPLAY is not set (run this, and the scenarios, under xvfb-run)');
    }
    const where = displaySocket(display);
    if (where.unsupported) {
      return broken(`the virtual display is not up: DISPLAY=${display} is not a display name this check understands`);
    }
    if (where.socket !== undefined && !exists(where.socket)) {
      return broken(`the virtual display is not up: DISPLAY=${display} has no X server socket ${where.socket}`);
    }
    // A socket file outlives a server that exited: something must answer on it.
    if (where.socket !== undefined) {
      const refused = await socketAnswers(where.socket);
      if (refused !== undefined) {
        return broken(`the virtual display is not up: nothing answers on ${where.socket} (${refused}); its X server has exited`);
      }
    }
    say(where.network ? `display: DISPLAY=${display} is a network display; its socket is not checked` : `display: DISPLAY=${display} is up (${where.socket})`);
  } else {
    say(`display: not needed on ${platform}`);
  }

  // 4. The download: the only retried thing here.
  const options = { version: args.vscodeVersion, cachePath: join(root, '.vscode-test'), extensionDevelopmentPath: root, timeout: 60_000 };
  let executablePath;
  let last = '';
  for (let attempt = 1; attempt <= DOWNLOAD_ATTEMPTS && executablePath === undefined; attempt += 1) {
    say(`downloading VS Code ${args.vscodeVersion} (attempt ${attempt}/${DOWNLOAD_ATTEMPTS}, at most ${Math.round(wallMs / 60_000)} min) …`);
    const outcome = await oneDownload(testElectron.downloadAndUnzipVSCode, options, wallMs);
    if (outcome.timedOut) {
      return broken(`VS Code download failed: attempt ${attempt}/${DOWNLOAD_ATTEMPTS} did not finish within ${Math.round(wallMs / 60_000)} min, and is not tried again (it may still be writing the cache folder)`);
    }
    if (outcome.path !== undefined) {
      executablePath = outcome.path;
    } else {
      last = outcome.failed;
      if (attempt < DOWNLOAD_ATTEMPTS) {
        const wait = waits[attempt - 1] ?? waits.at(-1) ?? 0;
        say(`VS Code download attempt ${attempt}/${DOWNLOAD_ATTEMPTS} failed: ${last}; trying again in ${Math.round(wait / 1000)} s`);
        await sleep(wait);
      }
    }
  }
  if (executablePath === undefined) {
    return broken(`VS Code download failed after ${DOWNLOAD_ATTEMPTS} attempts: ${last}`);
  }

  // 5. The editor that came down runs. Every editor command gets an environment without the variables that make it plain Node.
  // Every VSCODE_* name too, not only run-host's list: VSCODE_IPC_HOOK_CLI from an editor's own terminal would send `--install-extension` to THAT editor.
  const childEnv = Object.fromEntries(Object.entries(env).filter(([key]) => key !== 'ELECTRON_RUN_AS_NODE' && !key.startsWith('VSCODE_')));
  try {
    executable(executablePath);
  } catch (reason) {
    return broken(`the downloaded VS Code is not valid: ${executablePath} is not an executable file (${reasonOf(reason)})`);
  }
  // `reuseMachineInstall` so the CLI gets no profile folders of test-electron's own: the install below names its own.
  const [cli] = testElectron.resolveCliArgsFromVSCodeExecutablePath(executablePath, { reuseMachineInstall: true });
  const probe = await run(cli, ['--version'], { env: childEnv });
  const [version = '', commit = ''] = probe.stdout.split(/\r?\n/).map((line) => line.trim());
  if (probe.code !== 0 || !/^\d+\.\d+\.\d+/.test(version)) {
    return broken(`the downloaded VS Code is not valid: ${cli} --version exited ${probe.code} and printed "${tail(`${probe.stdout}\n${probe.stderr}`)}"`);
  }
  say(`VS Code ${version} (${commit || 'no commit printed'}) at ${executablePath}`);

  // 6. The package installs into THAT editor, in a folder of this run's own, and the editor lists it.
  const { publisher, name, version: packageVersion } = manifest();
  const expected = `${publisher}.${name}@${packageVersion}`;
  let folder;
  try {
    folder = makeTemp();
  } catch (reason) {
    return broken(`the extension's install could not be checked: no temporary folder for it (${reasonOf(reason)})`);
  }
  try {
    const profile = ['--extensions-dir', join(folder, 'e'), '--user-data-dir', join(folder, 'u')];
    say(`installing ${args.vsix} into VS Code ${version} …`);
    const install = await run(cli, [...profile, '--install-extension', args.vsix, '--force'], { env: childEnv });
    if (install.code !== 0) {
      return broken(`the extension did not install: the editor's --install-extension exited ${install.code}: ${tail(`${install.stdout}\n${install.stderr}`)}`);
    }
    const listed = await run(cli, [...profile, '--list-extensions', '--show-versions'], { env: childEnv });
    if (listed.code !== 0) {
      return broken(`the extension did not install: the editor's --list-extensions exited ${listed.code}: ${tail(`${listed.stdout}\n${listed.stderr}`)}`);
    }
    const lines = listed.stdout.split(/\r?\n/).map((line) => line.trim()).filter((line) => line !== '');
    if (!lines.some((line) => line.toLowerCase() === expected.toLowerCase())) {
      return broken(`the extension did not install: ${expected} is not listed by the editor (listed: ${lines.join(', ') || 'nothing'})`);
    }
  } finally {
    removeTemp(folder);
  }
  say(`extension: ${expected} installs into VS Code ${version} and is listed`);

  if (args.exportEnv !== undefined) {
    try {
      appendEnv(args.exportEnv, `COAI_HOST_VSCODE=${executablePath}\n`);
    } catch (reason) {
      return broken(`the editor's path could not be handed on: ${args.exportEnv} cannot be written (${reasonOf(reason)})`);
    }
    say(`the scenarios will launch ${executablePath} (COAI_HOST_VSCODE)`);
  }
  say('the setup is sound');

  return 0;
}

// Importable for its own test; still a script when node is pointed at it.
if (isMain(import.meta.url)) {
  process.exit(await preflight({ argv: process.argv.slice(2) }));
}
