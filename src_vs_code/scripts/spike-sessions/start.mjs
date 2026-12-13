#!/usr/bin/env node
// The one command that starts the spike of epoch 4 E2 story s1 (see RUNBOOK.md):
//
//   node start.mjs                      (from this folder, on the Windows side in PowerShell, and again inside WSL for the Remote-WSL run)
//
// It copies the driver into a fresh run folder under ./out/, writes a config, opens ONE new editor window with the driver loaded as a
// development extension, and waits until the results draft says the run is finished. The draft is ./out/<run>/results-<label>.md.
// Nothing is installed, nothing outside ./out/ is written (the private working folders of the creds MCP child are under the run folder), no credential is read, and the real creds MCP is only started by that window.
import { spawn } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve, win32 } from 'node:path';
import { fileURLToPath } from 'node:url';
import { platform } from 'node:os';
import { isAbsolutePath } from './mcpStdio.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const FILES = ['driver.mjs', 'mcpStdio.mjs', 'results.mjs'];
/** The name of a run: lower case letters, digits and `-`, at most 20. It becomes part of a file name, so no `/`, `\`, `.` or `..` (security verify E2S-23). */
export const LABEL = /^[a-z0-9-]{1,20}$/u;

const sleep = (ms) => new Promise((resolve_) => { setTimeout(resolve_, ms); });

/** `--name value` and `--flag` words into an object. An unknown word is an error: a typo must not start a run. */
export function parseArgs(argv) {
  const known = { '--host': 'host', '--dialog-host': 'dialogHost', '--folder': 'folder', '--creds-mcp': 'road', '--terminal': 'terminal', '--code': 'code', '--label': 'label', '--out': 'out', '--creds-windows-binary': 'windowsBinary' };
  const flags = { '--no-wait-test': 'noWaitTest', '--skip-long': 'skipLong', '--long-test': 'longTest', '--only-s2': 'onlyS2', '--auto-cases': 'autoCases', '--prepare-only': 'prepareOnly', '--help': 'help' };
  const options = {};
  for (let at = 0; at < argv.length; at += 1) {
    const word = argv[at];
    if (word in flags) {
      options[flags[word]] = true;
    } else if (word in known && argv[at + 1] !== undefined) {
      options[known[word]] = argv[at + 1];
      at += 1;
    } else {
      throw new Error(`Unknown or incomplete argument: ${word}. Run with --help.`);
    }
  }

  if (options.label !== undefined && !LABEL.test(options.label)) {
    throw new Error('--label: use lower case letters, digits and -, at most 20 characters.');
  }
  for (const name of ['road', 'code']) {
    if (options[name] !== undefined && !isAbsolutePath(options[name])) {
      throw new Error(`--${name === 'road' ? 'creds-mcp' : 'code'}: give a full (absolute) path.`);
    }
  }

  return options;
}

export const HELP = `Usage: node start.mjs [options]
  --host NAME         the host entry of the PNG test and the sessions     (default ai1-dev2)
  --dialog-host NAME  the host entry of the dialog tests                  (default ai2-dev2)
  --folder NAME       the creds folder for sessions                       (default "coai sessions")
  --terminal NAME     use this terminal entry instead of the first one in the folder
  --creds-mcp PATH    the creds-mcp binary, a full path (default: searched in the storage folder of the creds extension)
  --creds-windows-binary PATH   on WSL: the Windows creds-mcp.exe that the WSL creds-mcp relays to (given to it as CREDS_MCP_WINDOWS_BINARY)
  --label NAME        windows or wsl; names the results file               (default: by this system)
  --long-test         offer the 5-minute test of how long creds waits (default: it is skipped)
  --skip-long         skip the long test (this is the default; the flag wins over --long-test)
  --no-wait-test      the same as --skip-long
  --auto-cases        the driver does the three cases itself (fixed lines typed into the terminal, then the terminal is disposed); you only answer the creds dialogs
  --only-s2           measure only S1, S4-plain and S2 (the close events); skip the PNG step and the dialog-wait step
  --code PATH         the editor program, a full path (default: found by the system)
  --out FOLDER        where the run folder goes                            (default ./out next to this file)
  --prepare-only      make the run folder and the config, do not open the editor`;

/** The config of the run: names only, never a secret. */
export function configFor(options, runDir, stamp) {
  const label = options.label ?? (platform() === 'win32' ? 'windows' : (process.env.WSL_DISTRO_NAME ? 'wsl' : platform()));
  const outBase = join(runDir, `results-${label}`);

  return {
    label, runDir, outBase, stamp, workParent: join(runDir, 'work'),
    road: options.road, folder: options.folder ?? 'coai sessions', host: options.host ?? 'ai1-dev2', dialogHost: options.dialogHost ?? 'ai2-dev2', terminal: options.terminal, windowsBinary: options.windowsBinary,
    openWaitMs: 30_000, closeWaitMs: 5 * 60_000, waitTest: options.longTest === true && options.skipLong !== true && options.noWaitTest !== true, onlyS2: options.onlyS2 === true, autoCases: options.autoCases === true, waitTestMs: 6 * 60_000, pngSizes: [2_000, 48_000],
  };
}

/** The first `code.cmd` in the PATH names, when one exists: its install folder holds `Code.exe` one level up. */
function installOf(env, exists) {
  const dirs = String(env.PATH ?? env.Path ?? '').split(';').filter((one) => one !== '');
  const shim = dirs.map((dir) => win32.join(dir, 'code.cmd')).find((one) => exists(one));

  return shim === undefined ? undefined : win32.dirname(win32.dirname(shim));
}

/**
 * The editor command as an executable and an argument list. NEVER through `cmd.exe`: the run folder is an argument, and a `&` or `%NAME%` in its path would run a second command
 * (security verify E2S-16). On Windows the program is `Code.exe` as an absolute path that exists: in the usual install folders, or next to the `code.cmd` that the PATH names.
 * When there is none the run stops and asks for `--code`. A `--code` that is not an absolute path is refused.
 */
export function editorCommand(options, args, env = process.env, exists = existsSync, system = platform()) {
  if (options.code !== undefined) {
    if (!isAbsolutePath(options.code, system)) {
      throw new Error('--code: give a full (absolute) path.');
    }

    return { target: options.code, args };
  }
  if (system === 'win32') {
    const install = installOf(env, exists);
    const usual = [win32.join(env.LOCALAPPDATA ?? '', 'Programs', 'Microsoft VS Code', 'Code.exe'), win32.join(env.ProgramFiles ?? '', 'Microsoft VS Code', 'Code.exe'), install === undefined ? '' : win32.join(install, 'Code.exe')];
    const found = usual.find((one) => isAbsolutePath(one, system) && exists(one));
    if (found === undefined) {
      throw new Error('No Code.exe found. Give its full path with --code, for example --code "C:\\Users\\<you>\\AppData\\Local\\Programs\\Microsoft VS Code\\Code.exe".');
    }

    return { target: found, args };
  }

  return { target: 'code', args };
}

async function main() {
  const options = parseArgs(process.argv.slice(2));
  if (options.help === true) {
    console.log(HELP);

    return;
  }
  const stamp = new Date().toISOString().replaceAll(/[:.]/gu, '-');
  const runDir = resolve(options.out ?? join(HERE, 'out'), `run-${stamp}`);
  const extDir = join(runDir, 'ext');
  mkdirSync(join(runDir, 'workspace'), { recursive: true });
  mkdirSync(extDir, { recursive: true });
  mkdirSync(join(runDir, 'work'), { recursive: true });
  // The manifest is kept as manifest.json here: a package.json in the tree is a node project to the toolchain detection, which asks for a lock file beside it.
  copyFileSync(join(HERE, 'ext', 'manifest.json'), join(extDir, 'package.json'));
  copyFileSync(join(HERE, 'ext', 'extension.cjs'), join(extDir, 'extension.cjs'));
  for (const name of FILES) { copyFileSync(join(HERE, name), join(extDir, name)); }
  const config = configFor(options, runDir, stamp);
  writeFileSync(join(extDir, 'config.json'), JSON.stringify(config, null, 2));
  console.log(`Run folder: ${runDir}\nResults draft: ${config.outBase}.md`);
  if (options.prepareOnly === true) {
    return;
  }
  // --disable-workspace-trust: each run opens a new folder, so the window starts in Restricted Mode and creds (no untrusted support) stays off; this flag is for this one window only (owner run 4, 2026-12-04).
  const { target, args } = editorCommand(options, ['--new-window', '--disable-workspace-trust', `--extensionDevelopmentPath=${extDir}`, join(runDir, 'workspace')]);
  const child = spawn(target, args, { stdio: 'ignore', shell: false, windowsHide: false, detached: true });
  child.on('error', (reason) => { console.error(`Could not start the editor (${target}): ${reason.code ?? reason.message}. Give its path with --code.`); process.exitCode = 1; });
  child.unref();
  console.log('The editor window opens now. Follow the messages in that window (RUNBOOK.md). This command waits until the run is finished (at most 60 minutes).');
  const deadline = Date.now() + 60 * 60_000;
  while (Date.now() < deadline) {
    await sleep(2_000);
    try {
      if (JSON.parse(readFileSync(`${config.outBase}.json`, 'utf8')).finishedAt !== undefined) {
        console.log(`Finished. Results draft: ${config.outBase}.md`);

        return;
      }
    } catch { /* not written yet, or being written */ }
    if (process.exitCode === 1) {
      return;
    }
  }
  console.log(`The run is not finished after 60 minutes. The draft so far: ${config.outBase}.md`);
}

if (process.argv[1] !== undefined && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  main().catch((reason) => { console.error(reason instanceof Error ? reason.message : String(reason)); process.exitCode = 1; });
}
