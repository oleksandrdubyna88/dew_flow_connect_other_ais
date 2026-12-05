#!/usr/bin/env node
/**
 * Finds the pinned Claude Code native binary of this folder and, with arguments, runs it in a clean environment.
 *
 *   node scripts/claude-bin.mjs                      prints the path of the binary
 *   node scripts/claude-bin.mjs plugin validate .    runs `claude plugin validate .` with an empty HOME, no ANTHROPIC_* variable
 *                                                    and no sign-in, and passes its exit code on
 *
 * `npm ci --ignore-scripts` leaves only the stub of the package; the native binary is in the optional dependency of the
 * platform (node_modules/@anthropic-ai/claude-code-<platform>-<arch>/claude). This tool is the one place that says where it is
 * and that it is exactly the version package.json pins. It exits 1 with the reason on stderr when the file is absent, is a
 * stub, or reports another version. Only node: builtins. Pattern of tools/claude-bin.mjs in dew_flow_mods.
 */
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import process from 'node:process';
import { fileURLToPath } from 'node:url';

const PACKAGE = '@anthropic-ai/claude-code';
const STUB_BYTES = 4096; // the stub is a few hundred bytes; the binary is megabytes
const VERSION_TIMEOUT_MS = 60_000;
const RUN_TIMEOUT_MS = 10 * 60_000;

function fail(message) {
  console.error(`claude-bin: ${message}`);
  process.exitCode = 1;
}

function findBinary(root) {
  let pinned;
  try {
    pinned = JSON.parse(fs.readFileSync(path.join(root, 'package.json'), 'utf8')).devDependencies?.[PACKAGE];
  } catch (error) {
    return { error: `package.json cannot be read in ${root}: ${error.message}` };
  }
  if (typeof pinned !== 'string' || !/^\d+\.\d+\.\d+$/.test(pinned)) {
    return { error: `package.json has no exact devDependency ${PACKAGE} (found ${JSON.stringify(pinned)})` };
  }
  const packageName = `claude-code-${process.platform}-${process.arch}`;
  const binary = path.join(root, 'node_modules', '@anthropic-ai', packageName, process.platform === 'win32' ? 'claude.exe' : 'claude');
  let size;
  try {
    size = fs.statSync(binary).size;
  } catch {
    return { error: `the native binary is absent: ${binary} (run npm ci --ignore-scripts; the optional dependency ${PACKAGE}-${process.platform}-${process.arch} must install)` };
  }
  if (size < STUB_BYTES) return { error: `${binary} is a stub (${size} bytes), not the native binary` };
  const run = spawnSync(binary, ['--version'], { encoding: 'utf8', timeout: VERSION_TIMEOUT_MS, env: { PATH: process.env.PATH ?? '' } });
  if (run.error) return { error: `${binary} does not run: ${run.error.message}` };
  const reported = String(run.stdout).trim();
  const wanted = `${pinned} (Claude Code)`;
  if (run.status !== 0 || reported !== wanted) {
    return { error: `${binary} reports ${JSON.stringify(reported)} (exit ${run.status}), package.json pins ${JSON.stringify(wanted)}` };
  }
  return { binary };
}

function main(argv) {
  const root = path.join(path.dirname(fileURLToPath(import.meta.url)), '..');
  const found = findBinary(root);
  if (found.error !== undefined) return fail(found.error);
  if (argv.length === 0) {
    console.log(found.binary);
    return;
  }
  // A clean environment: a step that needs a login cannot borrow one. The empty HOME is a new folder of this run.
  const home = fs.mkdtempSync(path.join(os.tmpdir(), 'coai-band-home-'));
  try {
    const run = spawnSync(found.binary, argv, {
      stdio: 'inherit',
      timeout: RUN_TIMEOUT_MS,
      cwd: root,
      env: { HOME: home, PATH: process.env.PATH ?? '', AGENT_MODELS_MOD: 'off', COAI_BAND: process.env.COAI_BAND ?? '' },
    });
    if (run.error) return fail(`the run failed: ${run.error.message}`);
    process.exitCode = run.status ?? 1;
  } finally {
    fs.rmSync(home, { recursive: true, force: true });
  }
}

main(process.argv.slice(2));
