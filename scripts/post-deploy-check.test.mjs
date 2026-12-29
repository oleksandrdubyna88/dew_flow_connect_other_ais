// node scripts/run-lib-tests.mjs scripts/post-deploy-check.test.mjs — the release checklist runner: the shape of POST_DEPLOY.md and what running an item answers.
import '../src_vs_code/scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { inspect, main, parseTable, runShell } from './post-deploy-check.mjs';

const REPO = resolve(dirname(fileURLToPath(import.meta.url)), '..');

const DOCUMENT = [
  'Target: the released version',
  'Last verified: 2026-12-12',
  '',
  '| What a person loses | Check | auto/manual |',
  '|---|---|---|',
  '| the release | `test "$TARGET" = 1.0 \\|\\| exit 3` | auto |',
  '| the page | open it | manual |',
].join('\n');

test('this repository’s own checklist has the shape the runner reads', () => {
  const { findings, items } = inspect(readFileSync(join(REPO, 'POST_DEPLOY.md'), 'utf8'));

  assert.deepEqual(findings, []);
  assert.ok(items.some((item) => !item.manual), 'the list runs something');
});

test('an escaped pipe stays inside its cell, and a list without a date or a command is said so', () => {
  assert.equal(parseTable(DOCUMENT).rows[0][1], '`test "$TARGET" = 1.0 || exit 3`');
  const bad = inspect(DOCUMENT.replace('2026-12-12', 'yesterday').replace('open it | manual', 'open it | auto'));

  assert.deepEqual(bad.findings, ['the "Last verified:" stamp carries no date: yesterday', 'item 2 claims to be automated but its check holds no `command`']);
});

test('a command answers its exit code, its output and whether it ran out of time', { skip: process.platform === 'win32' ? 'the commands of the list are POSIX shell' : false }, async () => {
  const done = await runShell('echo "$TARGET"; exit 3', { env: { ...process.env, TARGET: 'one' }, timeoutMs: 10_000 });
  const slow = await runShell('sleep 30', { env: process.env, timeoutMs: 200 });

  assert.deepEqual([done.code, done.out.trim(), done.timedOut], [3, 'one', false]);
  assert.equal(slow.timedOut, true);
});

test('a file outside the repository and a timeout that is no number are refused before anything runs', async () => {
  const log = [];
  const io = { root: REPO, log: (line) => log.push(line) };

  assert.equal(await main(['--file', '../POST_DEPLOY.md'], io), 4);
  assert.equal(await main(['--timeout', 'soon', '--target', '1.0'], io), 4);
  assert.ok(!log.some((line) => /PASS|FAIL/u.test(line)));
});
