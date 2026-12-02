import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { existsSync, readdirSync, renameSync } from 'node:fs';
import { join } from 'node:path';
import { createHash } from 'node:crypto';
import { readAccounts } from '../remoteAccountsReply';
import { ACCOUNTS_SCRIPT, ACCOUNTS_SKIP_AGY, accountsDigest } from '../remoteAccountsScript';
import { NOW } from './accountsFrames';
import {
  SHELL_ARGS, shellTest, jqTest, ACCOUNT, write, tree, AGY_MAIL, claudeFixtures, digestOf, operandsOf, Outcome, run, logLines, calls, argsOf, lines, read,
  readUsage, whole, MODES, scratch, VERSION_ARGS, QUOTA_ARGS,
} from './accountsRunsHarness';

/**
 * The REAL accounts script, run by a real shell (the harness is `accountsRunsHarness.ts`): its frame and what it is given — the function that is called last, the operands, the
 * inherited PATH it does not use, the usage mode that reads Claude only, the account check and the digest, a tool hidden by the prelude, and the PATH it sets for itself.
 */
// ───────────────── A2-T1: one function, called last; a cut does nothing ─────────────────

/** The text with the two `/dev/null` of its LAST line written as a temporary folder's, so a cut inside the path writes under that folder only. */
function derived(text: string, folder: string): string {
  // The function is the first lines; what comes after it is the call, and only there the path is mapped (the function's own >/dev/null stay).
  return text.split('\n').map((line, index) => (index >= FUNCTION_LINES ? line.replaceAll('/dev/null', `${folder}/dev/null`) : line)).join('\n');
}

/** The lines of the function: every line but the last, which is the call with its end line (and the empty text after the last LF). */
const FUNCTION_LINES = ACCOUNTS_SCRIPT.split('\n').length - 2;

const entries = (folder: string): readonly string[] => readdirSync(folder).sort();

shellTest('A2-T1: a whole run starts with the begin line, ends with the end line, and exits 0', async (shell) => {
  const t = tree();
  whole(await run(shell, t, ['no-claude-usage']));
});

shellTest('A2-T1: a script cut after any line of its function, or at any byte of its last line, does nothing', async (shell) => {
  const t = tree();
  const folder = scratch();
  const text = derived(ACCOUNTS_SCRIPT, folder);
  const all = text.split('\n');
  const silent = (outcome: Outcome, what: string): void => {
    assert.equal(outcome.stdout, '', `${what}: a cut text printed a line`);
    assert.deepEqual(logLines(t), [], `${what}: a cut text started a program (with the script as its stdin, or with any stdin)`);
  };
  const last = all[FUNCTION_LINES] as string;
  const prefix = `${all.slice(0, FUNCTION_LINES).join('\n')}\n`;
  const cuts: { readonly what: string; readonly script: string; readonly byLine: boolean }[] = [
    ...Array.from({ length: FUNCTION_LINES }, (_, index) => ({ what: `after line ${index + 1}`, script: `${all.slice(0, index + 1).join('\n')}\n`, byLine: true })),
    ...Array.from({ length: last.length - 1 }, (_, index) => ({ what: `at byte ${index + 1} of the last line`, script: prefix + last.slice(0, index + 1), byLine: false })),
  ];
  // Six at a time: every cut is its own shell, and none of them may start a program or write a path, so they do not meet.
  const outcomes: Outcome[] = [];
  for (let at = 0; at < cuts.length; at += 6) {
    outcomes.push(...await Promise.all(cuts.slice(at, at + 6).map((cut) => run(shell, t, ['claude-usage', '0'.repeat(64)], cut.script))));
  }
  // A path that a cut created is the worst of the faults, so it is said first, with its name.
  assert.deepEqual(entries(folder), ['dev'], `a cut text created a path under ${folder}: ${entries(folder).join(', ')}`);
  assert.deepEqual(entries(join(folder, 'dev')), ['null'], `a cut text created ${folder}/dev/${entries(join(folder, 'dev')).join(', ')}`);
  cuts.forEach((cut, index) => {
    const outcome = outcomes[index] as Outcome;
    silent(outcome, cut.what);
    if (!cut.byLine) {
      assert.notEqual(outcome.code, 0, `${cut.what}: the shell did not say that the group was cut`);
      assert.deepEqual(readAccounts(outcome, 'claude-usage', NOW), { kind: 'unreadable', why: 'exit' }, 'the parser says exit for the empty stdout of a cut script');
    }
  });
  for (const tail of ['', '\n']) {
    const outcome = await run(shell, t, ['no-claude-usage'], `${text.trimEnd()}${tail}`);
    whole(outcome);
    assert.equal(readAccounts(outcome, 'no-claude-usage', NOW).kind, 'read', 'the whole last line, with or without its line end, gives a whole reply');
  }
  assert.deepEqual(readAccounts({ code: 0, stdout: 'COAI-ACCOUNTS 1\nCOAI-JQ found\n' }, 'claude-usage', NOW), { kind: 'unreadable', why: 'cut' }, 'a stdout that lost its end line is cut');
}, { timeout: 60_000 });

shellTest('A2-T1 companion: the last line as TWO lines (the form before gate G2) creates a path when it is cut inside the path of 2>', async (shell) => {
  const t = tree();
  const folder = scratch();
  const base = ACCOUNTS_SCRIPT.split('\n').slice(0, FUNCTION_LINES);
  const call = `</dev/null 2>${folder}/dev/null coai_accounts "$@"`;
  const from = call.indexOf(`${folder}/dev/null`) + folder.length;
  for (let k = from + 2; k < from + '/dev/null'.length; k += 1) {
    await run(shell, t, ['no-claude-usage'], `${base.join('\n')}\n${call.slice(0, k)}`);
  }
  const made = ['d', 'de', 'dev/n', 'dev/nu', 'dev/nul'].filter((name) => existsSync(join(folder, name)));
  assert.ok(made.length >= 1, 'no cut of the two-line form created a path, so the test cannot see a created path');
});

// ───────────────── A2-T3 / E3S2-T4 (the sh half): the operands ─────────────────

const D64 = '0123456789abcdef'.repeat(4);

shellTest('E3S2-T4: the operands — a wrong or missing one starts nothing and says so; the right forms start what they should', async (shell) => {
  const wrong: readonly (readonly string[])[] = [
    [], ['usage'], ['CLAUDE-USAGE'], ['claude-usage;id'], ['-x'],
    ['no-claude-usage', D64],
    ['no-claude-usage', ''],
    ['claude-usage'],
    ['claude-usage', D64.slice(1)],
    ['claude-usage', `${D64}0`],
    ['claude-usage', D64.toUpperCase()],
    ['claude-usage', `${D64.slice(0, 63)} `],
    ['claude-usage', 'x'],
    ['claude-usage', D64, 'extra'],
    ['claude-usage', 'someone@example.com'],
    ['claude-usage', 'no-agy-quota'],
    ['no-claude-usage', 'no-agy-quota', 'extra'],
    ['no-claude-usage', 'no-agy-quota '],
    ['no-claude-usage', 'NO-AGY-QUOTA'],
    ['no-claude-usage', 'no-agy-quota;id'],
    ['no-claude-usage', D64, 'no-agy-quota'],
  ];
  for (const operands of wrong) {
    const t = tree();
    const outcome = await run(shell, t, operands);
    assert.deepEqual(lines(outcome), ['COAI-ACCOUNTS 1', 'COAI-BAD operands', 'COAI-ACCOUNTS-END'], `a wrong operand ${JSON.stringify(operands)} was not refused`);
    assert.deepEqual(logLines(t), [], `${JSON.stringify(operands)}: a program was started`);
    assert.deepEqual(readAccounts(outcome, 'no-claude-usage', NOW), { kind: 'unreadable', why: 'operands' });
  }
  const t = tree();
  await run(shell, t, ['no-claude-usage']);
  assert.equal(calls(t, 'agy').length, 1, 'the first mode did not start agy (a wrong operand started it, or the operand case is gone)');
});

jqTest('R3-T4: the second operand no-agy-quota — agy is asked its version and NOT its quota, the reply says skipped, and the account is still read from the log', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t);
  const asked = await run(shell, t, ['no-claude-usage']);
  assert.deepEqual(calls(t, 'agy').map(argsOf), [VERSION_ARGS, QUOTA_ARGS], 'without the operand agy is asked its version and its quota');
  assert.ok(lines(asked).includes('COAI-USAGE agy read'));
  const skip = tree({ jq: true });
  claudeFixtures(skip);
  const outcome = await run(shell, skip, ['no-claude-usage', ACCOUNTS_SKIP_AGY]);
  whole(outcome);
  assert.deepEqual(calls(skip, 'agy').map(argsOf), [VERSION_ARGS], 'agy was asked its quota with the operand that says not to');
  assert.ok(lines(outcome).includes('COAI-USAGE agy skipped') && !outcome.stdout.includes(':quota '), outcome.stdout);
  const got = readAccounts(outcome, 'no-claude-usage', NOW);
  assert.ok(got.kind === 'read' && got.agy.state === 'found' && got.agy.usage.state === 'skipped' && got.agy.email === AGY_MAIL, JSON.stringify(got));
  assert.equal(calls(skip, 'codex').length, 1, 'the operand does not touch Codex');
});

shellTest('E3S2-T3: HOME that holds a colon is COAI-BAD home and starts nothing; a relative HOME too', async (shell) => {
  for (const home of ['/a:/b', '/a:', ':/a', 'relative', '']) {
    const t = tree();
    const child = spawn(shell.path, [...shell.args, ...SHELL_ARGS, 'no-claude-usage'], { cwd: t.root, env: { HOME: home, PATH: t.bin }, stdio: ['pipe', 'pipe', 'pipe'] });
    let stdout = '';
    child.stdout?.setEncoding('utf8');
    child.stdout?.on('data', (text: string) => { stdout += text; });
    const ended = new Promise<void>((resolve) => child.on('close', () => resolve()));
    child.stdin?.on('error', () => undefined);
    child.stdin?.end(ACCOUNTS_SCRIPT);
    await ended;
    assert.deepEqual(stdout.split('\n').filter((line) => line.length > 0), ['COAI-ACCOUNTS 1', 'COAI-BAD home', 'COAI-ACCOUNTS-END'], JSON.stringify(home));
    assert.deepEqual(logLines(t), [], `${JSON.stringify(home)}: a program was started`);
  }
});

// ───────────────── E3S2-T2: the inherited PATH is not used ─────────────────

jqTest('E3S2-T2: a false claude that is only in a folder of the caller\'s PATH records no start, and the reply says absent', async (shell) => {
  for (const mode of MODES) {
    const t = tree({ jq: true });
    claudeFixtures(t);
    // the only claude and agy are in the folder the CALLER's PATH names (`bin`), never in $HOME/.local/bin
    renameSync(join(t.local, 'claude'), join(t.bin, 'claude'));
    renameSync(join(t.local, 'agy'), join(t.bin, 'agy'));
    const outcome = await run(shell, t, operandsOf(t, mode));
    whole(outcome);
    assert.ok(lines(outcome).includes('COAI-VENDOR claude absent'), `${mode}: ${outcome.stdout}`);
    assert.deepEqual(calls(t, 'claude'), [], `${mode}: a claude of the caller's PATH was started`);
    assert.deepEqual(calls(t, 'agy'), [], `${mode}: an agy of the caller's PATH was started`);
  }
});

// ───────────────── E3S2-T5: the usage mode reads Claude only ─────────────────

jqTest('E3S2-T5: the usage mode reads Claude only — the false agy records no start, no line names Codex, and the frame holds the JQ line and the Claude part', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t);
  const { outcome, got } = await readUsage(shell, t);
  assert.deepEqual(calls(t, 'agy'), [], 'the false agy was started in the usage mode');
  assert.deepEqual(calls(t, 'codex'), []);
  assert.ok(!/codex|agy|:window|:quota/iu.test(outcome.stdout), `a line of the reply names Codex or agy: ${outcome.stdout}`);
  const heads = lines(outcome).filter((line) => line.startsWith('COAI-'));
  assert.deepEqual(heads, ['COAI-ACCOUNTS 1', 'COAI-JQ found', 'COAI-VENDOR claude found', 'COAI-USAGE claude read', 'COAI-ACCOUNTS-END']);
  assert.equal(got.claude.state, 'found');
});

// ───────────────── E3S2-T6, T7: the account check, the digest fits or does not ─────────────────

jqTest('E3S2-T6: the digest fits — the false claude records ONE start with -p /usage, and the reply holds COAI-USAGE claude read', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t);
  const { outcome, got } = await readUsage(shell, t);
  const usage = calls(t, 'claude').filter((line) => argsOf(line).startsWith('[-p]'));
  assert.equal(usage.length, 1, `the usage command was started ${usage.length} times`);
  assert.equal(argsOf(usage[0] as string), '[-p][/usage][--output-format][json][--no-session-persistence][--strict-mcp-config][--setting-sources][]');
  assert.ok(lines(outcome).includes('COAI-USAGE claude read'), outcome.stdout);
  assert.ok(got.claude.state === 'found' && got.claude.usage.state === 'read');
  assert.ok(!outcome.stdout.includes(digestOf(t)), 'the digest is in a line of the reply');
});

jqTest('E3S2-T7: another digest — skipped account-changed, and the false claude records NO start with -p', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t);
  const other = digestOf(t).replace(/^./u, (c) => (c === '0' ? '1' : '0'));
  const outcome = await run(shell, t, ['claude-usage', other]);
  whole(outcome);
  assert.ok(lines(outcome).includes('COAI-USAGE claude skipped account-changed'), outcome.stdout);
  assert.equal(calls(t, 'claude').filter((line) => argsOf(line).startsWith('[-p]')).length, 0, 'the usage command ran for another digest');
  const got = readAccounts(outcome, 'claude-usage', NOW);
  assert.ok(got.kind === 'claude-only' && got.claude.state === 'found' && got.claude.usage.state === 'skipped' && 'why' in got.claude.usage, JSON.stringify(got));
  // the same account with another plan is another account for the check
  const plan = tree({ jq: true });
  claudeFixtures(plan);
  const digest = digestOf(plan);
  claudeFixtures(plan, { auth: JSON.stringify({ ...ACCOUNT, subscriptionType: 'max' }) });
  const changed = await run(shell, plan, ['claude-usage', digest]);
  assert.ok(lines(changed).includes('COAI-USAGE claude skipped account-changed'), changed.stdout);
  assert.equal(calls(plan, 'claude').filter((line) => argsOf(line).startsWith('[-p]')).length, 0);
});

// ───────────────── E3S2-T8: accountsDigest equals sha256sum of the lines the real script printed ─────────────────

jqTest('E3S2-T8: accountsDigest equals sha256sum of the lines the real script printed — all three keys, the email only, none; the version line does not change it', async (shell) => {
  const variants: readonly (readonly [string, Readonly<Record<string, unknown>>])[] = [
    ['all three keys', ACCOUNT],
    ['the email only', { loggedIn: true, email: 'only@example.com' }],
    ['none of them', { loggedIn: true }],
    ['a value with a format character', { ...ACCOUNT, orgName: 'Org\u202eEvil' }],
  ];
  for (const [name, account] of variants) {
    const t = tree({ jq: true });
    claudeFixtures(t, { auth: JSON.stringify(account) });
    const outcome = await run(shell, t, ['no-claude-usage']);
    const digest = accountsDigest(outcome.stdout);
    assert.match(digest ?? '', /^[0-9a-f]{64}$/u, name);
    // the lines as printed: the marker and the key lines after it, each with its LF
    const all = outcome.stdout.split('\n');
    const at = all.indexOf('COAI-VENDOR claude found');
    const kept = [all[at] as string];
    for (const line of all.slice(at + 1)) {
      if (!/^:(?:email|org|plan) /u.test(line)) {
        break;
      }
      kept.push(line);
    }
    assert.equal(digest, createHash('sha256').update(`${kept.join('\n')}\n`).digest('hex'), name);
    // the digest the SCRIPT would accept: a usage call with it starts the usage command (the two sides hash the same bytes)
    const usage = await run(shell, t, ['claude-usage', digest as string]);
    assert.ok(lines(usage).includes('COAI-USAGE claude read') || lines(usage).includes('COAI-USAGE claude failed error'), `${name}: the script did not accept the digest: ${usage.stdout}`);
    assert.ok(!lines(usage).includes('COAI-USAGE claude skipped account-changed'), `${name}: the script judged the account changed`);
    // the version line does not change it
    const withVersion = outcome.stdout.replace('COAI-USAGE claude skipped', ':version 9.9.9\nCOAI-USAGE claude skipped');
    assert.equal(accountsDigest(withVersion), digest, `${name}: the :version line moved the digest`);
  }
  // no found marker, no frame
  assert.equal(accountsDigest('COAI-ACCOUNTS 1\nCOAI-JQ found\nCOAI-VENDOR claude signed-out\nCOAI-ACCOUNTS-END\n'), undefined);
  assert.equal(accountsDigest('COAI-VENDOR claude found\n:email a@b\n'), undefined);
  assert.equal(accountsDigest(''), undefined);
});

// ───────────────── E3S2-T11: a tool hidden by the prelude ─────────────────

shellTest('E3S2-T11: the usage mode with sha256sum hidden → COAI-BAD tool; the first mode there reads the three parts', async (shell) => {
  const hidden = tree({ hide: ['sha256sum'] });
  const outcome = await run(shell, hidden, ['claude-usage', D64]);
  assert.deepEqual(lines(outcome), ['COAI-ACCOUNTS 1', 'COAI-BAD tool', 'COAI-ACCOUNTS-END']);
  assert.deepEqual(logLines(hidden), []);
  assert.deepEqual(readAccounts(outcome, 'claude-usage', NOW), { kind: 'unreadable', why: 'tool' });
  const first = tree({ hide: ['sha256sum'] });
  const got = (await read(shell, first, 'no-claude-usage')).got;
  assert.equal(got.agy.state, 'found', 'a place without sha256sum does not show its accounts');
  // every tool of the list, hidden, is COAI-BAD tool (id included), and nothing starts
  for (const tool of ['id', 'timeout', 'tail', 'sleep', 'sed', 'grep']) {
    const t = tree({ hide: [tool] });
    const out = await run(shell, t, ['no-claude-usage']);
    assert.deepEqual(lines(out), ['COAI-ACCOUNTS 1', 'COAI-BAD tool', 'COAI-ACCOUNTS-END'], tool);
    assert.deepEqual(logLines(t), [], tool);
  }
});

jqTest('E3S2-T11: jq hidden → COAI-JQ missing <word>', async (shell) => {
  const t = tree({ jq: true, hide: ['jq'] });
  const outcome = await run(shell, t, ['no-claude-usage']);
  const word = lines(outcome).find((line) => line.startsWith('COAI-JQ missing '));
  assert.match(word ?? '', /^COAI-JQ missing (?:apt-get|dnf|yum|apk|none)$/u, outcome.stdout);
});

// ───────────────── A2-T4: the PATH ─────────────────

shellTest('A2-T4: an agy only in $HOME/.local/bin is found, and no profile is read', async (shell) => {
  const t = tree();
  write(join(t.home, '.profile'), `: > "${t.fx}/profile-ran"\n`);
  write(join(t.home, '.bashrc'), `: > "${t.fx}/profile-ran"\n`);
  const { got } = await read(shell, t, 'no-claude-usage');
  assert.equal(got.agy.state, 'found', 'an agy in ~/.local/bin was read as absent');
  assert.equal(existsSync(join(t.fx, 'profile-ran')), false, 'a profile was read');
  renameSync(t.local, join(t.root, 'home', 'local-bin-moved'));
  const again = await read(shell, t, 'no-claude-usage');
  assert.equal(again.got.agy.state, 'absent');
  assert.equal(again.got.claude.state, 'absent');
});

jqTest('A2-T4: a claude only in $HOME/.local/bin is found', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t);
  const { got } = await read(shell, t, 'no-claude-usage');
  assert.equal(got.claude.state, 'found', 'a claude in ~/.local/bin was read as absent');
});

