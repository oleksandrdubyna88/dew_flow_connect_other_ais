#!/usr/bin/env node
/**
 * `POST_DEPLOY.md` — checked for shape, and RUN against the released thing after a release.
 *
 *     node scripts/post-deploy-check.mjs                     the shape only: no network, no command is run
 *     node scripts/post-deploy-check.mjs --target <version>  also runs every automated item against that target
 *
 *       --file <path>    default: POST_DEPLOY.md; it stays inside this repository
 *       --timeout <ms>   per command (default 30000)
 *       --warn           report findings but exit 0
 *
 * Only run mode produces evidence: a green build says nothing about what a user now receives.
 *
 * A check command is run through a shell, because checks pipe. The command text is this repository's own content;
 * `--target`, the one value from outside, is exported as `$TARGET` and never put into the text. Every command has a
 * timeout that ends its whole process tree.
 */
import { spawn } from 'node:child_process';
import { existsSync, readFileSync, realpathSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

/** A list somebody runs at every release stays short. */
const MAX_ITEMS = 12;
const MAX_OUTPUT = 4 * 1024 * 1024;
/** The largest delay `setTimeout` honours; a larger one fires at once. */
const MAX_TIMER_MS = 2_147_483_647;

/** Rows of the first markdown table in the document, as arrays of trimmed cells. */
export function parseTable(text) {
  const lines = text.split(/\r?\n/u);
  const start = lines.findIndex((line, i) => line.trim().startsWith('|') && /^\s*\|[\s:|-]+\|\s*$/u.test(lines[i + 1] ?? ''));
  if (start < 0) return { headers: [], rows: [] };

  // `\|` is markdown's own escape, and a checklist needs it: a shell `||` puts a pipe inside a cell.
  const cells = (line) => line.trim().replace(/^\|/u, '').replace(/(?<!\\)\|$/u, '').split(/(?<!\\)\|/u).map((cell) => cell.trim().replaceAll(String.raw`\|`, '|'));
  const rows = [];
  for (let i = start + 2; i < lines.length && lines[i].trim().startsWith('|'); i += 1) rows.push(cells(lines[i]));
  return { headers: cells(lines[start]), rows };
}

/** The columns found by their headings, so the file may add columns without breaking the check. */
function columnsOf(headers) {
  const find = (...needles) => headers.findIndex((header) => needles.some((needle) => header.toLowerCase().includes(needle)));
  return { symptom: find('lose', 'breaks', 'symptom', 'what a person'), check: find('check', 'command'), auto: find('auto', 'how') };
}

/** The command inside a cell's backticks, or '' — a cell without one has no command to run. */
const commandOf = (cell) => /`([^`]+)`/u.exec(cell)?.[1]?.trim() ?? '';

/** What is wrong with the shape of the document, and its items. */
export function inspect(text) {
  const findings = [];
  const { headers, rows } = parseTable(text);
  if (!/^[ \t]*Target:[ \t]*\S/mu.test(text)) findings.push('no "Target:" line — the file must name the thing it checks and how to reach it');
  const stamp = /^[ \t]*Last verified:[ \t]*(\S.*)$/mu.exec(text);
  if (!stamp) findings.push('no "Last verified:" stamp — a list nobody has run is the same as no list');
  else if (!/\d{4}-\d{2}-\d{2}/u.test(stamp[1])) findings.push(`the "Last verified:" stamp carries no date: ${stamp[1].trim()}`);
  if (rows.length === 0) return { findings: [...findings, 'no table of items — nothing here can be run or counted'], items: [] };

  const columns = columnsOf(headers);
  if (columns.symptom < 0 || columns.check < 0 || columns.auto < 0) {
    return { findings: [...findings, `the table's headings do not name what a person loses, the check, and auto/manual: ${headers.join(' | ')}`], items: [] };
  }
  if (rows.length > MAX_ITEMS) findings.push(`${rows.length} items — the cap is ${MAX_ITEMS}. A new item enters only with the removal of a named weaker one.`);

  const items = rows.map((row, index) => {
    const number = index + 1;
    const symptom = row[columns.symptom] ?? '';
    const auto = (row[columns.auto] ?? '').toLowerCase();
    const command = commandOf(row[columns.check] ?? '');
    if (symptom.length === 0 || symptom === '…') findings.push(`item ${number} does not say what a person loses if it is broken`);
    if (!['auto', 'manual'].includes(auto)) findings.push(`item ${number} is neither "auto" nor "manual" (found "${row[columns.auto] ?? ''}")`);
    if (auto === 'auto' && command.length === 0) findings.push(`item ${number} claims to be automated but its check holds no \`command\``);
    return { number, symptom, command, manual: auto !== 'auto' };
  });
  return { findings, items };
}

/** Ends the shell and everything it started: its process group, or `taskkill /T` on Windows. */
function killTree(child) {
  if (!child.pid) return;
  if (process.platform === 'win32') {
    // By its full path, never by name through PATH.
    spawn(path.join(process.env.SystemRoot ?? String.raw`C:\Windows`, 'System32', 'taskkill.exe'), ['/pid', String(child.pid), '/T', '/F'], { stdio: 'ignore' });
    return;
  }
  try {
    process.kill(-child.pid, 'SIGKILL');
  } catch {
    child.kill('SIGKILL');
  }
}

/** One shell command under its timeout: `{ code, out, err, timedOut }`, never a rejection. */
export function runShell(command, { env, timeoutMs }) {
  return new Promise((resolve) => {
    const child = spawn(command, [], { env, shell: true, stdio: ['ignore', 'pipe', 'pipe'], detached: process.platform !== 'win32', windowsHide: true });
    const output = { out: '', err: '' };
    let timedOut = false;
    const take = (name) => (chunk) => {
      if (output.out.length + output.err.length < MAX_OUTPUT) output[name] += chunk;
      else killTree(child);
    };
    child.stdout.setEncoding('utf8').on('data', take('out'));
    child.stderr.setEncoding('utf8').on('data', take('err'));
    const timer = setTimeout(() => { timedOut = true; killTree(child); }, timeoutMs);
    child.on('error', (error) => { output.err += error.message; });
    child.on('close', (code) => {
      clearTimeout(timer);
      resolve({ code: code ?? -1, timedOut, ...output });
    });
  });
}

/** The one line that says why a check failed: the deadline, else its first words, else its exit code. */
function whyFailed(result, timeoutMs) {
  if (result.timedOut) return `timed out after ${timeoutMs} ms`;
  const firstLine = (text) => text.trim().split('\n')[0];
  return firstLine(result.err) || firstLine(result.out) || `exit ${result.code}`;
}

async function runItems(items, target, timeoutMs, log) {
  const env = { ...process.env, TARGET: target };
  let failed = 0;
  for (const item of items.filter((one) => !one.manual && one.command.length > 0)) {
    const result = await runShell(item.command, { env, timeoutMs });
    const ok = result.code === 0 && !result.timedOut;
    // A passing item's last line is kept: an item that prints how many days a certificate has left is the early warning.
    const said = ok ? result.out.trim().split('\n').findLast(Boolean) : '';
    const tail = said ? `  — ${said}` : '';
    log(`  ${ok ? 'PASS' : 'FAIL'}  ${item.number}. ${item.symptom}${tail}`);
    if (ok) continue;
    failed += 1;
    log(`        ${item.command}`);
    log(`        ${whyFailed(result, timeoutMs)}`);
  }
  return failed;
}

/** The command; answers its exit code. */
export async function main(argv, { root = process.cwd(), log = console.log } = {}) {
  const { values: flags } = parseArgs({
    args: argv,
    options: { file: { type: 'string', default: 'POST_DEPLOY.md' }, target: { type: 'string' }, timeout: { type: 'string', default: '30000' }, warn: { type: 'boolean', default: false } },
  });
  const file = path.resolve(root, flags.file);
  const timeoutMs = Number(flags.timeout);
  const lenient = (code) => (flags.warn ? 0 : code);
  if (!file.startsWith(path.resolve(root) + path.sep)) {
    log(`post-deploy-check: --file "${flags.file}" is outside the repository ${root}.`);
    return 4;
  }
  if (!Number.isSafeInteger(timeoutMs) || timeoutMs < 1 || timeoutMs > MAX_TIMER_MS) {
    log(`post-deploy-check: --timeout must be a whole number of milliseconds from 1 to ${MAX_TIMER_MS}.`);
    return 4;
  }
  if (!existsSync(file)) {
    log(`post-deploy-check: ${flags.file} is missing.`);
    return lenient(1);
  }

  const { findings, items } = inspect(readFileSync(file, 'utf8'));
  const automated = items.filter((item) => !item.manual).length;
  log(`post-deploy-check: ${flags.file} — ${items.length} item(s), ${automated} automated, cap ${MAX_ITEMS}.`);
  for (const finding of findings) log(`  ${finding}`);
  if (!flags.target) {
    if (findings.length > 0) return lenient(1);
    log('post-deploy-check: shape OK. Pass --target <value> to actually run it.');
    return 0;
  }

  log(`post-deploy-check: running ${automated} automated item(s) against ${flags.target}`);
  const failed = await runItems(items, flags.target, timeoutMs, log);
  const manual = items.filter((item) => item.manual);
  for (const item of manual) log(`  MANUAL  ${item.number}. ${item.symptom}`);
  if (manual.length > 0) log(`post-deploy-check: ${manual.length} item(s) need a person — this run does not cover them.`);
  if (failed > 0) {
    log(`\n${failed} check(s) FAILED against ${flags.target}. The deploy is not done.`);
    return 1;
  }
  if (findings.length > 0) return lenient(1);
  log('post-deploy-check: every automated item passed. Update the "Last verified:" stamp.');
  return 0;
}

const isMain = () => {
  try {
    return process.argv[1] !== undefined && realpathSync(process.argv[1]) === realpathSync(fileURLToPath(import.meta.url));
  } catch {
    return false;
  }
};

if (isMain()) {
  process.exitCode = await main(process.argv.slice(2));
}
