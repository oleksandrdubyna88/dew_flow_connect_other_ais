import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdirSync, readFileSync, renameSync, statSync, utimesSync } from 'node:fs';
import { join } from 'node:path';
import { readAccounts } from '../remoteAccountsReply';
import { NOW } from './accountsFrames';
import { ownedTemp } from './ownedTemp';
import {
  shellTest, jqTest, write, tree, AGY_MAIL, CODEX_MAIL, codexOut, put, USAGE_TEXT, usageJson, claudeFixtures, operandsOf, run, calls, argsOf, envFiles, lines, read,
  readUsage, MODES, AUTH_ARGS, VERSION_ARGS, QUOTA_ARGS, APP_SERVER_ARGS, USAGE_ARGS, YEAR_2001, plantCredentials,
} from './accountsRunsHarness';

/**
 * The REAL accounts script, run by a real shell (the harness is `accountsRunsHarness.ts`): each vendor state, each usage state and each mode, the command lines of every vendor
 * program word for word, and that no credential file is opened.
 */
// ───────────────── A2-T5: each vendor state, each usage state, each mode ─────────────────

const ZERO_TURNS = USAGE_TEXT();

jqTest('A2-T5: Claude — found with the measured fixtures, signed out, absent, an account that is no JSON', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t);
  const found = (await readUsage(shell, t)).got.claude;
  assert.ok(found.state === 'found' && found.email === 'someone@example.com' && found.org === 'Example Org' && found.plan === 'team' && found.version === '2.1.326', JSON.stringify(found));
  assert.ok(found.state === 'found' && found.usage.state === 'read' && found.usage.windows.length === 3, JSON.stringify(found));

  const out = tree({ jq: true });
  claudeFixtures(out, { auth: '{"loggedIn":false}' });
  put(out, 'claude.auth.code', '1');
  assert.deepEqual((await readUsage(shell, out)).got.claude, { state: 'signed-out' });
  assert.equal(calls(out, 'claude').length, 1, 'a signed-out account started a second claude program');

  const none = tree({ jq: true });
  renameSync(join(none.local, 'claude'), join(none.root, 'claude-away'));
  assert.deepEqual((await readUsage(shell, none)).got.claude, { state: 'absent' });

  const bad = tree({ jq: true });
  claudeFixtures(bad, { auth: 'this is not json' });
  assert.deepEqual((await readUsage(shell, bad)).got.claude, { state: 'unreadable', why: 'auth' });
});

jqTest('A2-T5: Claude usage — a model call, no line of the forms, an error; and the mode no-claude-usage skips it', async (shell) => {
  const usageOf = async (usage: string, code?: string): Promise<unknown> => {
    const t = tree({ jq: true });
    claudeFixtures(t, { usage });
    if (code !== undefined) {
      put(t, 'claude.usage.code', code);
    }
    const { outcome, got } = await readUsage(shell, t);
    const claude = got.claude;

    return claude.state === 'found' ? { usage: claude.usage, text: outcome.stdout } : claude;
  };
  const turns = (await usageOf(usageJson(ZERO_TURNS, { num_turns: 3 }))) as { usage: unknown; text: string };
  assert.deepEqual(turns.usage, { state: 'failed', why: 'model-call' });
  assert.ok(turns.text.includes(':turns 3') && !turns.text.includes(':line '), 'the answer of a model call left the VM');
  assert.deepEqual(((await usageOf(usageJson('You are using your subscription\n\nNo lines here\n'))) as { usage: unknown }).usage, { state: 'failed', why: 'format' });
  assert.deepEqual(((await usageOf(usageJson(ZERO_TURNS), '1')) as { usage: unknown }).usage, { state: 'failed', why: 'error' }, 'code 1');
  assert.deepEqual(((await usageOf(usageJson(ZERO_TURNS, { is_error: true }))) as { usage: unknown }).usage, { state: 'failed', why: 'error' }, 'is_error true');
  assert.deepEqual(((await usageOf('not json at all')) as { usage: unknown }).usage, { state: 'failed', why: 'error' }, 'no JSON');

  const t = tree({ jq: true });
  claudeFixtures(t);
  const skipped = (await read(shell, t, 'no-claude-usage')).got.claude;
  assert.ok(skipped.state === 'found' && skipped.usage.state === 'skipped');
  assert.equal(calls(t, 'claude').filter((line) => argsOf(line).startsWith('[-p]')).length, 0, 'the usage command ran for no-claude-usage');
});

jqTest('R3-T5: Codex — found with its account, its plan and its window from codex app-server; absent; no rate limits; no reply', async (shell) => {
  const t = tree({ jq: true });
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.deepEqual(got.codex, { state: 'found', version: '0.171.0', signInFile: false, email: CODEX_MAIL, plan: 'prolite', usage: { state: 'read', windows: [{ minutes: 10080, usedPercent: 19, resetsAtMs: 1796123826000 }] } });
  assert.ok(!outcome.stdout.includes(':as-of'), 'a time of a session file is still printed');

  const absent = tree({ jq: true });
  renameSync(join(absent.local, 'codex'), join(absent.root, 'codex-away'));
  assert.deepEqual((await read(shell, absent, 'no-claude-usage')).got.codex, { state: 'absent' });

  const folderOnly = tree({ jq: true });
  renameSync(join(folderOnly.local, 'codex'), join(folderOnly.root, 'codex-away'));
  mkdirSync(join(folderOnly.home, '.codex', 'sessions', '2026', '11', '17'), { recursive: true });
  assert.deepEqual((await read(shell, folderOnly, 'no-claude-usage')).got.codex, { state: 'found', version: null, signInFile: false, email: '', plan: null, usage: { state: 'failed', why: 'not-started' } }, 'a ~/.codex with no program on the script\'s PATH is a Codex that was not started, not one that vanished');
  assert.equal(calls(folderOnly, 'codex').length, 0);
  const nowhere = tree({ jq: true });
  renameSync(join(nowhere.local, 'codex'), join(nowhere.root, 'codex-away'));
  assert.deepEqual((await read(shell, nowhere, 'no-claude-usage')).got.codex, { state: 'absent' }, 'no program and no ~/.codex is no Codex');
  const noJq = tree({ hide: ['jq'] });
  renameSync(join(noJq.local, 'codex'), join(noJq.root, 'codex-away'));
  mkdirSync(join(noJq.home, '.codex'), { recursive: true });
  assert.deepEqual((await read(shell, noJq, 'no-claude-usage')).got.codex, { state: 'unreadable', why: 'no-jq' }, 'the no-jq word keeps its place beside COAI-JQ missing');

  const none = tree({ jq: true });
  put(none, 'codex.out', codexOut({ rateLimits: { limitId: 'codex', primary: null, secondary: null, planType: 'prolite' } }));
  const noLimits = (await read(shell, none, 'no-claude-usage')).got.codex;
  assert.deepEqual(noLimits, { state: 'found', version: '0.171.0', signInFile: false, email: CODEX_MAIL, plan: 'prolite', usage: { state: 'failed', why: 'none' } });

  const silent = tree({ jq: true });
  put(silent, 'codex.out', '');
  assert.deepEqual((await read(shell, silent, 'no-claude-usage')).got.codex, { state: 'found', version: null, signInFile: false, email: '', plan: null, usage: { state: 'failed', why: 'error' } }, 'no reply at all is no rate limits, with no account');
});

jqTest('R3-T5: agy — the quota of both groups, the reset epoch of a window that has started, a dash for one that has not, and the account from the log', async (shell) => {
  const t = tree({ jq: true });
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.deepEqual(lines(outcome).filter((line) => line.startsWith(':quota ') || line.startsWith('COAI-USAGE agy')), [
    'COAI-USAGE agy read', ':quota gemini weekly 60 1796283734', ':quota gemini 5h 92 1795813241', ':quota third-party weekly 100 -', ':quota third-party 5h 100 -',
  ]);
  assert.ok(got.agy.state === 'found' && got.agy.email === AGY_MAIL && got.agy.usage.state === 'read' && got.agy.usage.windows.length === 4, JSON.stringify(got.agy));
});

shellTest('A2-T5: agy — found, and absent', async (shell) => {
  const t = tree();
  assert.equal((await read(shell, t, 'no-claude-usage')).got.agy.state, 'found');
  const gone = tree();
  renameSync(join(gone.local, 'agy'), join(gone.root, 'agy-away'));
  assert.equal((await read(shell, gone, 'no-claude-usage')).got.agy.state, 'absent');
});

shellTest('A2-T5 companion: a missing tool is said as COAI-BAD tool, not read as an account fault', async (shell) => {
  const t = tree({ hide: ['tail'] });
  const outcome = await run(shell, t, ['no-claude-usage']);
  assert.deepEqual(lines(outcome), ['COAI-ACCOUNTS 1', 'COAI-BAD tool', 'COAI-ACCOUNTS-END']);
  assert.deepEqual(readAccounts(outcome, 'no-claude-usage', NOW), { kind: 'unreadable', why: 'tool' });
});

// ───────────────── A2-T6: every vendor command is the parent's, word for word ─────────────────

jqTest('A2-T6: the commands, their order, their folder, their stdin and their TZ', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t);
  await readUsage(shell, t);
  const claude = calls(t, 'claude');
  assert.deepEqual(claude.map(argsOf), [AUTH_ARGS, VERSION_ARGS, USAGE_ARGS], 'the claude commands, in order');
  assert.deepEqual(calls(t, 'agy').map(argsOf), [], 'agy was started in the usage mode');
  for (const line of claude) {
    assert.ok(line.includes(' cwd=/ stdin=/dev/null '), `a program was started from another folder or with another stdin: ${line}`);
    assert.equal(line.endsWith(' tz=UTC'), argsOf(line) === USAGE_ARGS, `TZ is UTC on the -p line and only there: ${line}`);
  }
  assert.ok(envFiles(t).every((env) => !env.includes('LC_ALL=')), 'a vendor program saw an LC_ALL');

  const plain = tree({ jq: true });
  claudeFixtures(plain);
  await read(shell, plain, 'no-claude-usage');
  assert.deepEqual(calls(plain, 'claude').map(argsOf), [AUTH_ARGS, VERSION_ARGS], 'the usage command ran for no-claude-usage');
  assert.deepEqual(calls(plain, 'agy').map(argsOf), [VERSION_ARGS, QUOTA_ARGS]);
  assert.deepEqual(calls(plain, 'codex').map(argsOf), [APP_SERVER_ARGS]);
  for (const line of calls(plain, 'codex')) {
    assert.ok(line.includes(' cwd=/ stdin=pipe:') && line.endsWith(' tz=unset'), `codex was started from another folder, with a stdin that is no pipe or with a TZ: ${line}`);
  }
  for (const line of calls(plain, 'agy')) {
    assert.ok(line.includes(' cwd=/ stdin=/dev/null ') && line.endsWith(' tz=unset'), `agy was started from another folder, with another stdin or with a TZ: ${line}`);
  }
});

// ───────────────── A2-T7: agy gets --version and /quota, codex gets app-server; no credential file is opened ─────────────────

jqTest('A2-T7: agy gets --version and /quota, codex gets app-server in the first mode only, and no credential file is opened', async (shell, context) => {
  const probe = join(ownedTemp('accounts-probe'), 'probe');
  write(probe, 'x');
  utimesSync(probe, YEAR_2001, YEAR_2001);
  readFileSync(probe);
  const shows = statSync(probe).atimeMs > YEAR_2001 * 1000 + 86_400_000;
  if (!shows && process.env['CI'] === 'true' && process.platform === 'linux') {
    assert.fail('the file system does not show a read, so the access-time half of A2-T7 proves nothing on CI');
  }
  for (const mode of MODES) {
    const t = tree({ jq: true });
    claudeFixtures(t);
    const files = plantCredentials(t);
    await run(shell, t, operandsOf(t, mode));
    // agy and Codex are read by the first mode only (E3.S2: the usage mode reads Claude and nothing else)
    assert.deepEqual(calls(t, 'agy').map(argsOf), mode === 'no-claude-usage' ? [VERSION_ARGS, QUOTA_ARGS] : [], `${mode}: agy got more than --version and /quota`);
    assert.ok(calls(t, 'agy').every((line) => line.includes(' cwd=/ stdin=/dev/null ')), `${mode}: agy was started from another folder or with another stdin: ${calls(t, 'agy')[0]}`);
    assert.deepEqual(calls(t, 'codex').map(argsOf), mode === 'no-claude-usage' ? [APP_SERVER_ARGS] : [], `${mode}: codex got more than app-server, or was started in the usage mode`);
    if (shows) {
      for (const file of files) {
        assert.equal(statSync(file).atimeMs, YEAR_2001 * 1000, `${mode}: ${file} was opened`);
      }
    }
  }
  if (!shows) {
    context.diagnostic('the file system does not show a read: the access-time half was skipped');
  }
});

