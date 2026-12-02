import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { accessSync, constants, existsSync, lstatSync, readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { readAccounts } from '../remoteAccountsReply';
import { ACCOUNTS_SCRIPT, AccountsMode } from '../remoteAccountsScript';
import { NOW } from './accountsFrames';
import {
  NO_SH, NO_JQ, Shell, SHELLS, JQ, shellTest, jqTest, Tree, logged, write, tree, codexOut, put, USAGE_TEXT, usageJson, claudeFixtures, operandsOf, Outcome, run,
  logLines, calls, argsOf, envFiles, lines, read, readUsage, whole, MODES, scratch, VERSION_ARGS, plantCredentials, timed, noneAlive, countJqRow,
} from './accountsRunsHarness';

/**
 * The REAL accounts script, run by a real shell (the harness is `accountsRunsHarness.ts`): a command that hangs, that no secret and no activity leaves, that of a version command
 * only the version leaves, a host without `jq`, and that nothing is written.
 */
// ───────────────── A2-T8: a command that hangs, or starts a child and hangs ─────────────────

shellTest('A2-T8 (iv): agy that hangs by exec sleep is ended by its own limit; the reply still ends with its end line', async (shell) => {
  const t = tree();
  put(t, 'hang-agy', '');
  const { seconds, outcome } = await timed(shell, t, 'no-claude-usage');
  whole(outcome);
  assert.ok(seconds >= 1.8, `agy was ended after ${seconds} s, before its limit of 2 s`);
  const got = readAccounts(outcome, 'no-claude-usage', NOW);
  assert.ok(got.kind === 'read' && got.agy.state === 'found' && got.agy.version === null, JSON.stringify(got));
  assert.deepEqual(calls(t, 'agy').map(argsOf), [VERSION_ARGS], 'with no jq agy is not asked for its quota');
  assert.ok(lines(outcome).includes('COAI-USAGE agy failed no-jq'), outcome.stdout);
  await noneAlive(t);
});

countJqRow();
test('A2-T8: the six hang runs, started together in ONE test', { timeout: 40_000, ...(SHELLS.length === 0 ? { skip: NO_SH } : (JQ === undefined ? { skip: NO_JQ } : {})) }, async () => {
  const sh = SHELLS[0] as Shell;
  const bash = SHELLS.find((shell) => shell.label !== 'sh') ?? sh;
  const make = (setup: (t: Tree) => void): Tree => {
    const t = tree({ jq: true });
    claudeFixtures(t);
    setup(t);

    return t;
  };
  const version = make((t) => put(t, 'hang-version', ''));
  const account = make((t) => put(t, 'hang-auth', ''));
  const usageSh = make((t) => put(t, 'child-usage', ''));
  const usageBash = make((t) => put(t, 'child-usage', ''));
  const agy = make((t) => put(t, 'hang-quota', ''));
  const file = make((t) => put(t, 'hang-codex', ''));
  const [v, a, us, ub, g, f] = await Promise.all([
    timed(sh, version, 'claude-usage'), timed(sh, account, 'claude-usage'), timed(sh, usageSh, 'claude-usage'),
    timed(bash, usageBash, 'claude-usage'), timed(sh, agy, 'no-claude-usage'), timed(sh, file, 'no-claude-usage'),
  ]);
  for (const [name, done] of [['version', v], ['account', a], ['usage sh', us], ['usage bash', ub], ['agy quota', g], ['codex', f]] as const) {
    whole(done.outcome);
    const first = name === 'codex' || name === 'agy quota';
    assert.equal(readAccounts(done.outcome, first ? 'no-claude-usage' : 'claude-usage', NOW).kind, first ? 'read' : 'claude-only', `${name}: ${done.outcome.stdout.slice(0, 300)}`);
  }
  const claudeOf = (outcome: Outcome): string => outcome.stdout;
  assert.ok(v.seconds >= 1.8 && !claudeOf(v.outcome).includes(':version 2.1'), 'the version command: ended early, or its version was read');
  assert.ok(claudeOf(v.outcome).includes('COAI-USAGE claude read'), 'a version that hangs must not stop the usage read');
  assert.ok(a.seconds >= 2.8 && claudeOf(a.outcome).includes('COAI-VENDOR claude unreadable timeout'), 'the account command that hangs is unreadable timeout');
  assert.equal(calls(account, 'claude').filter((line) => argsOf(line).startsWith('[-p]')).length, 0, 'a usage command started after the account command timed out');
  for (const done of [us, ub]) {
    assert.ok(done.seconds >= 7.8 && done.outcome.stdout.includes('COAI-USAGE claude failed timeout'), `the usage command that starts a child and hangs: ${done.outcome.stdout.slice(0, 300)}`);
  }
  assert.ok(g.seconds >= 3.8 && g.outcome.stdout.includes('COAI-USAGE agy failed timeout') && g.outcome.stdout.includes(':version 1.5.12'), `the quota command of agy that hangs: ${g.seconds} s, ${g.outcome.stdout.slice(0, 400)}`);
  assert.ok(f.seconds >= 3.8 && f.seconds < 6.5 && f.outcome.stdout.includes('COAI-USAGE codex failed timeout') && !f.outcome.stdout.includes(':window '), `codex app-server that hangs: ${f.seconds} s, ${f.outcome.stdout.slice(0, 400)}`);
  for (const t of [version, account, usageSh, usageBash, agy, file]) {
    await noneAlive(t);
  }
});

// ───────────────── A2-T9 and A2-T10: no secret, no activity leaves — SEEN ─────────────────

/** Everything one run left that could hold a leak: stdout, stderr, the arguments, every environment, the typed result. */
function everything(t: Tree, outcome: Outcome, mode: AccountsMode): string {
  // the value parsed with the mode that RAN, and a reply that is read: a value that is not would hold no marker whatever leaked
  const parsed = readAccounts(outcome, mode, NOW);
  assert.equal(parsed.kind, mode === 'claude-usage' ? 'claude-only' : 'read', `${mode}: the reply is not read, so the scan of its typed value sees nothing: ${JSON.stringify(parsed)}`);
  const typed = JSON.stringify(parsed);

  return [outcome.stdout, outcome.stderr, existsSync(join(t.fx, 'log')) ? readFileSync(join(t.fx, 'log'), 'utf8') : '', ...envFiles(t), typed].join('\n');
}

jqTest('A2-T9: no secret leaves — the four false credential files and agy\'s log hold a marker token', async (shell) => {
  for (const mode of MODES) {
    const t = tree({ jq: true });
    claudeFixtures(t);
    plantCredentials(t);
    const calls0 = { n: 0 };
    const original = console.error;
    console.error = (): void => {
      calls0.n += 1;
    };
    let outcome: Outcome;
    try {
      outcome = await run(shell, t, operandsOf(t, mode));
      assert.equal(readAccounts(outcome, mode, NOW).kind, mode === 'claude-usage' ? 'claude-only' : 'read', `${mode}: the reply is not read`);
    } finally {
      console.error = original;
    }
    assert.equal(outcome.stderr, '', 'stderr is not empty');
    assert.equal(calls0.n, 0, 'the parser wrote to the console');
    const all = everything(t, outcome, mode);
    assert.ok(!all.includes('SECRET-MARK'), `${mode}: SECRET-MARK is in an output, an argument, an environment or the typed result`);
    for (const mark of ['LOG-SECRET-MARK', 'USER-ID-MARK', 'ACCOUNT-ID-MARK', 'RESET-CREDIT-MARK', 'INSTALLATION-MARK', 'RESPONSE-MARK', 'DESCRIPTION-MARK', 'GROUP-MARK']) {
      assert.ok(!all.includes(mark), `${mode}: ${mark} is in an output, an argument, an environment or the typed result`);
    }
    assert.ok(!outcome.stdout.includes('ORG-ID-MARK'), `${mode}: the organization id left the VM`);
  }
});

jqTest('A2-T10: the person\'s activity does not leave — Claude\'s usage text, and the fields of Codex and agy that no pattern names', async (shell) => {
  const t = tree({ jq: true });
  const activity = `${USAGE_TEXT('Requests in the last 24 hours: ACTIVITY-MARK\nCurrent sessions of ACTIVITY-MARK\n')}Current week (all models): 77% used \u00b7 resets Nov 22, 3am (UTC) ACTIVITY-MARK\n`;
  claudeFixtures(t, { usage: usageJson(activity) });
  const { outcome } = await readUsage(shell, t);
  const out = lines(outcome);
  assert.equal(out.filter((line) => line.startsWith(':line ')).length, 3);
  assert.ok(out.includes(':unmatched 2'), `unmatched: ${out.filter((line) => line.startsWith(':unmatched')).join()}`);
  assert.ok(!outcome.stdout.includes('ACTIVITY-MARK'), 'ACTIVITY-MARK is in a :line');
  // the Codex window and agy's quota are the first mode's; the fields beside them carry marks
  const first = await read(shell, t, 'no-claude-usage');
  assert.ok(lines(first.outcome).includes(':window 19 10080 1796123826'), 'the right window');
  for (const mark of ['USER-ID-MARK', 'ACCOUNT-ID-MARK', 'RESET-CREDIT-MARK', 'INSTALLATION-MARK', 'RESPONSE-MARK', 'DESCRIPTION-MARK', 'GROUP-MARK', 'LOG-SECRET-MARK']) {
    assert.ok(!first.outcome.stdout.includes(mark), `${mark} left the VM`);
  }
  assert.equal(first.got.codex.state, 'found');
});

// ───────────────── A2-T11: of a version command only the version leaves ─────────────────

shellTest('A2-T11: agy — the version is the digits and dots of its first line, and nothing else', async (shell) => {
  const cases: readonly (readonly [string, string | null])[] = [
    ['Antigravity CLI v1.5.12 (stable) VERSION-MARK\nUpdate available: 1.6.0 VERSION-MARK\n', '1.5.12'],
    ['Welcome VERSION-MARK\n1.5.12\n', null],
    [`${'1'.repeat(40)}\n`, '1'.repeat(32)],
    ['unknown\n', null],
    ['7\n', '7'],
  ];
  for (const [text, expected] of cases) {
    const t = tree();
    put(t, 'agy.version', text);
    const { outcome, got } = await read(shell, t, 'no-claude-usage');
    assert.ok(!outcome.stdout.includes('VERSION-MARK') && !outcome.stdout.includes('1.6.0'), `${JSON.stringify(text)}: a banner left the VM`);
    assert.ok(got.agy.state === 'found', JSON.stringify(got.agy));
    const lineOf = lines(outcome).find((line) => line.startsWith(':version '));
    assert.equal(lineOf === undefined ? undefined : lineOf.slice(9), expected === null ? undefined : expected, JSON.stringify(text));
  }
});

jqTest('A2-T11: claude --version — the same rule', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t);
  const { outcome } = await read(shell, t, 'no-claude-usage');
  assert.ok(lines(outcome).includes(':version 2.1.326'));
  const banner = tree({ jq: true });
  claudeFixtures(banner);
  put(banner, 'claude.version', 'Welcome VERSION-MARK\n2.1.326\n');
  // The tree's agy and codex print a version of their own; with those lines gone, any `:version` line left is the claude one.
  put(banner, 'agy.version', 'unknown\n');
  put(banner, 'codex.out', codexOut({ userAgent: 'coai' }));
  const second = await read(shell, banner, 'no-claude-usage');
  assert.ok(!second.outcome.stdout.includes('VERSION-MARK') && !second.outcome.stdout.includes(':version '), 'a banner line first leaves no version');
});

// ───────────────── A2-T12: a host without jq says so, with its manager word; agy is still read ─────────────────

const MANAGERS = [['/usr/bin/apt-get', 'apt-get'], ['/usr/bin/dnf', 'dnf'], ['/usr/bin/yum', 'yum'], ['/sbin/apk', 'apk']] as const;
const executable = (path: string): boolean => {
  try {
    accessSync(path, constants.X_OK);

    return true;
  } catch {
    return false;
  }
};

shellTest('A2-T12 (a)(c): without jq the reply says so with the manager word, starts no claude, and runs no package manager', async (shell) => {
  const t = tree();
  claudeFixtures(t);
  for (const name of ['apt-get', 'dnf', 'yum', 'apk', 'sudo']) {
    write(join(t.local, name), logged(name, t.fx), 0o755);
  }
  const word = MANAGERS.find(([path]) => executable(path))?.[1] ?? 'none';
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.ok(lines(outcome).includes(`COAI-JQ missing ${word}`), outcome.stdout);
  assert.deepEqual(got.claude, { state: 'unreadable', why: 'no-jq' });
  // the usage mode on such a place: the Claude part, no Codex, no agy
  const usage = await readUsage(shell, t);
  assert.deepEqual(usage.got.claude, { state: 'unreadable', why: 'no-jq' });
  assert.equal(usage.got.jqMissing, word);
  assert.equal(calls(t, 'claude').length, 0, 'a claude was started on a host without jq');
  assert.deepEqual(got.codex, { state: 'unreadable', why: 'no-jq' });
  assert.ok(got.agy.state === 'found' && got.agy.version === '1.5.12' && got.agy.email === '' && got.agy.usage.state === 'failed' && got.agy.usage.why === 'no-jq', JSON.stringify(got.agy));
  assert.deepEqual(calls(t, 'agy').map(argsOf), [VERSION_ARGS], 'agy was asked for its quota on a host without jq');
  assert.deepEqual(calls(t, 'codex'), [], 'codex was started on a host without jq');
  assert.equal(got.jqMissing, word);
  for (const name of ['apt-get', 'dnf', 'yum', 'apk', 'sudo']) {
    assert.deepEqual(calls(t, name), [], `a package manager was started on a host without jq: ${name}`);
  }
});

shellTest('A2-T12 (b): the five branches of coai_manager, from a temporary folder, with each file there and with none', async (shell) => {
  const body = ACCOUNTS_SCRIPT.split('\n');
  const from = body.indexOf('  coai_manager() {');
  const to = body.indexOf('  }', from);
  assert.ok(from > 0 && to > from, 'coai_manager is not in the text');
  const cases: readonly (readonly [readonly string[], string])[] = [
    [['usr/bin/apt-get'], 'apt-get'], [['usr/bin/dnf'], 'dnf'], [['usr/bin/yum'], 'yum'], [['sbin/apk'], 'apk'], [[], 'none'],
    [['usr/bin/apt-get', 'usr/bin/dnf'], 'apt-get'], [['usr/bin/dnf', 'usr/bin/yum'], 'dnf'],
  ];
  for (const [files, word] of cases) {
    const t = tree();
    const folder = scratch();
    for (const file of files) {
      write(join(folder, file), logged(file, t.fx), 0o755);
    }
    const text = `${body.slice(from, to + 1).join('\n').replaceAll('/usr/bin/', `${folder}/usr/bin/`).replaceAll('/sbin/', `${folder}/sbin/`)}\ncoai_manager\nprintf '\\n'\n`;
    const outcome = await run(shell, t, [], text);
    assert.equal(outcome.stdout.trim(), word, JSON.stringify(files));
    assert.deepEqual(logLines(t), [], 'a package manager was started: it is tested for with -x and never run');
  }
});

// ───────────────── A2-T13: nothing is written ─────────────────

/** The whole tree under a folder: path, size, time, mode. */
function listing(folder: string): readonly string[] {
  return readdirSync(folder, { withFileTypes: true }).flatMap((entry) => {
    const path = join(folder, entry.name);
    const stat = lstatSync(path);
    const here = `${path} ${stat.size} ${stat.mtimeMs} ${stat.mode}`;

    return entry.isDirectory() ? [here, ...listing(path)] : [here];
  });
}

shellTest('A2-T13: nothing is written — the home tree is identical after a run of each mode, and every program saw /', async (shell) => {
  for (const jq of [false, true]) {
    if (jq && JQ === undefined) {
      continue;
    }
    for (const mode of MODES) {
      const t = tree({ jq });
      claudeFixtures(t);
      plantCredentials(t);
      const before = listing(t.home);
      const rootBefore = readdirSync(t.root).sort();
      whole(await run(shell, t, operandsOf(t, mode)));
      assert.deepEqual(listing(t.home), before, `${mode} (jq ${jq}): the home tree changed`);
      assert.deepEqual(readdirSync(t.root).sort(), rootBefore, `${mode} (jq ${jq}): the tree's root has a new entry`);
      assert.ok(logLines(t).every((line) => line.includes(' cwd=/ ')), 'a program saw another working folder than /');
    }
  }
});

