#!/usr/bin/env node
// The one command that starts the spike of epoch 4 E2 story s1 (see RUNBOOK.md):
//
//   node start.mjs                      (from this folder, on the Windows side in PowerShell, and again inside WSL for the Remote-WSL run)
//
// It copies the driver into a fresh run folder under ./out/, writes a config, opens ONE new editor window with the driver loaded as a
// development extension, and waits until the results draft says the run is finished. The draft is ./out/<run>/results-<label>.md.
// Nothing is installed, nothing outside ./out/ is written, no credential is read, and the real creds MCP is only started by that window.
import { spawn } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { platform } from 'node:os';

const HERE = dirname(fileURLToPath(import.meta.url));
const FILES = ['driver.mjs', 'mcpStdio.mjs', 'results.mjs'];
const sleep = (ms) => new Promise((resolve_) => { setTimeout(resolve_, ms); });

/** `--name value` and `--flag` words into an object. An unknown word is an error: a typo must not start a run. */
export function parseArgs(argv) {
  const known = { '--host': 'host', '--dialog-host': 'dialogHost', '--folder': 'folder', '--creds-mcp': 'road', '--terminal': 'terminal', '--code': 'code', '--label': 'label', '--out': 'out' };
  const flags = { '--no-wait-test': 'noWaitTest', '--prepare-only': 'prepareOnly', '--help': 'help' };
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

  return options;
}

export const HELP = `Usage: node start.mjs [options]
  --host NAME         the host entry of the PNG test and the sessions     (default ai1-dev2)
  --dialog-host NAME  the host entry of the dialog tests                  (default ai2-dev2)
  --folder NAME       the creds folder for sessions                       (default "coai sessions")
  --terminal NAME     use this terminal entry instead of the first one in the folder
  --creds-mcp PATH    the creds-mcp binary (default: searched in the VS Code storage folders)
  --label NAME        windows or wsl; names the results file               (default: by this system)
  --no-wait-test      never offer the 6-minute test of how long creds waits
  --code PATH         the editor program (default: found by the system)
  --out FOLDER        where the run folder goes                            (default ./out next to this file)
  --prepare-only      make the run folder and the config, do not open the editor`;

/** The config of the run: names only, never a secret. */
export function configFor(options, runDir, stamp) {
  const label = options.label ?? (platform() === 'win32' ? 'windows' : (process.env.WSL_DISTRO_NAME ? 'wsl' : platform()));
  const outBase = join(runDir, `results-${label}`);

  return {
    label, runDir, outBase, stamp,
    road: options.road, folder: options.folder ?? 'coai sessions', host: options.host ?? 'ai1-dev2', dialogHost: options.dialogHost ?? 'ai2-dev2', terminal: options.terminal,
    openWaitMs: 30_000, closeWaitMs: 5 * 60_000, waitTest: options.noWaitTest !== true, waitTestMs: 6 * 60_000, pngSizes: [2_000, 48_000],
  };
}

/** The editor command as an executable and an argument list. On Windows the `.cmd` shim is started through cmd.exe, with fixed words only. */
export function editorCommand(options, args, env = process.env, exists = existsSync, system = platform()) {
  if (options.code !== undefined) {
    return { target: options.code, args };
  }
  if (system === 'win32') {
    const found = [join(env.LOCALAPPDATA ?? '', 'Programs', 'Microsoft VS Code', 'Code.exe'), join(env.ProgramFiles ?? '', 'Microsoft VS Code', 'Code.exe')].find((one) => exists(one));

    return found === undefined ? { target: env.ComSpec ?? 'cmd.exe', args: ['/d', '/c', 'code', ...args] } : { target: found, args };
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
  copyFileSync(join(HERE, 'ext', 'package.json'), join(extDir, 'package.json'));
  copyFileSync(join(HERE, 'ext', 'extension.cjs'), join(extDir, 'extension.cjs'));
  for (const name of FILES) { copyFileSync(join(HERE, name), join(extDir, name)); }
  const config = configFor(options, runDir, stamp);
  const { writeFileSync } = await import('node:fs');
  writeFileSync(join(extDir, 'config.json'), JSON.stringify(config, null, 2));
  console.log(`Run folder: ${runDir}\nResults draft: ${config.outBase}.md`);
  if (options.prepareOnly === true) {
    return;
  }
  const { target, args } = editorCommand(options, ['--new-window', `--extensionDevelopmentPath=${extDir}`, join(runDir, 'workspace')]);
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
