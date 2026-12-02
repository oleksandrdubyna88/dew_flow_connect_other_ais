import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { rmSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { ACCOUNTS_CONNECT_SECONDS, ACCOUNTS_REPLY_BYTES_MAX, ACCOUNTS_SCRIPT, worstSeconds } from '../remoteAccountsScript';
import {
  SHELL_ARGS, NO_SH, NO_JQ, onPath, Shell, SHELLS, JQ, shellTest, jqTest, Tree, ACCOUNT, AGY, write, tree, codexOut, quotaJson, agyLog, put, USAGE_TEXT, usageJson,
  claudeFixtures, digestOf, operandsOf, started, calls, argsOf, lines, read, readUsage, whole, timed, noneAlive, codexLinesOf, codexWith, agyLinesOf, agyWith,
  jqRowCount, countJqRow,
} from './accountsRunsHarness';

/**
 * The REAL accounts script, run by a real shell (the harness is `accountsRunsHarness.ts`): what `codex app-server` and `agy -p /quota` said and what is sent of it, the bounds of the
 * script's own reply, its stdin, the worst path of each mode, and the leaks of the usage mode. Holds the row that makes a missing sh or jq a failure on CI.
 */
test('A2-T23: on the Linux runner of CI the sh and jq rows RUN — a missing sh or jq is a failure, not a skip', () => {
  if (process.env['CI'] === 'true' && process.platform === 'linux') {
    assert.ok(SHELLS.some((shell) => shell.label === 'sh'), `${NO_SH}: the sh rows of this file would be skipped in CI`);
    assert.ok(JQ !== undefined, `${NO_JQ}: the jq rows of this file would be skipped in CI`);
  }
  assert.ok(jqRowCount() > 5, `this file has ${jqRowCount()} rows marked jq; the gate would pass on an empty set`);
});
// ───────────────── R3-T6 (the script's half): what codex app-server said, and what is sent of it ─────────────────

jqTest('R3-T6: the measured replies — the account, the plan, the weekly window; and both windows when there are two', async (shell) => {
  assert.deepEqual(await codexWith(shell, codexOut()), [':account cox@example.test', ':version 0.171.0', ':plan prolite', 'COAI-USAGE codex read', ':window 19 10080 1796123826']);
  const two = codexOut({ secondary: { usedPercent: 3.456, windowDurationMins: 300, resetsAt: 1795500000 } });
  assert.deepEqual(await codexWith(shell, two), [':account cox@example.test', ':version 0.171.0', ':plan prolite', 'COAI-USAGE codex read', ':window 19 10080 1796123826', ':window 3.46 300 1795500000']);
});

jqTest('R3-T6: no rate limits — failed none, with the account and plan that were said; no reply, no JSON and an error reply are failed error', async (shell) => {
  const empty = codexOut({ rateLimits: { primary: null, secondary: null, planType: 'prolite' } });
  assert.deepEqual(await codexWith(shell, empty), [':account cox@example.test', ':version 0.171.0', ':plan prolite', 'COAI-USAGE codex failed none']);
  // only a real reply without rate limits is none: no reply at all, a reply that is no JSON and a reply that is an error are errors
  assert.deepEqual(await codexWith(shell, 'not json at all\n{"id":3\n'), ['COAI-USAGE codex failed error']);
  assert.deepEqual(await codexWith(shell, ''), ['COAI-USAGE codex failed error']);
  assert.deepEqual(await codexWith(shell, '{"id":1,"result":{}}\n{"id":3,"error":{"code":-32600,"message":"not signed in"}}\n'), ['COAI-USAGE codex failed error'], 'an error reply is no rate limits that were stated');
  const onlyRates = codexOut().split('\n').filter((line) => !line.includes('"id":2')).join('\n');
  assert.deepEqual(await codexWith(shell, onlyRates), [':version 0.171.0', ':plan prolite', 'COAI-USAGE codex read', ':window 19 10080 1796123826'], 'no account reply: the rate limits are still shown');
});

jqTest('R3-S4: the exit code of codex app-server — the figures are accepted when the rate limits came (even on 124 or 3), no rate limits reply with a bad exit is an error, 124 is a timeout, and a reply without id 1 is no reply', async (shell) => {
  const withCode = async (out: string, code: string): Promise<readonly string[]> => {
    const t = tree({ jq: true });
    put(t, 'codex.out', out);
    put(t, 'codex.code', code);

    return codexLinesOf((await read(shell, t, 'no-claude-usage')).outcome);
  };
  const figures = [':account cox@example.test', ':version 0.171.0', ':plan prolite', 'COAI-USAGE codex read', ':window 19 10080 1796123826'];
  assert.deepEqual(await withCode(codexOut(), '0'), figures);
  assert.deepEqual(await withCode(codexOut(), '124'), figures, 'the reply came and the program was ended after it');
  assert.deepEqual(await withCode(codexOut(), '3'), figures, 'the reply came');
  const noRates = codexOut().split('\n').filter((line) => !line.includes('"id":3')).join('\n');
  assert.deepEqual(await withCode(noRates, '124'), [':account cox@example.test', ':version 0.171.0', ':plan prolite', 'COAI-USAGE codex failed timeout']);
  assert.deepEqual(await withCode(noRates, '137'), [':account cox@example.test', ':version 0.171.0', ':plan prolite', 'COAI-USAGE codex failed timeout']);
  assert.deepEqual(await withCode(noRates, '3'), [':account cox@example.test', ':version 0.171.0', ':plan prolite', 'COAI-USAGE codex failed error']);
  assert.deepEqual(await withCode(noRates, '0'), [':account cox@example.test', ':version 0.171.0', ':plan prolite', 'COAI-USAGE codex failed error'], 'a program that exits at once with no rate-limit reply');
  assert.deepEqual(await withCode('', '2'), ['COAI-USAGE codex failed error'], 'no app-server in this version: it printed nothing and exited');
});

jqTest('R3-T6: an email that is not in the safe shape is not sent, and the plan and the windows still are', async (shell) => {
  const bad = ['a b@example.test', 'no-at-sign', '@example.test', 'x@y', 'two@@example.test', `${'a'.repeat(65)}@example.test`, 'a@b.cé', 'a;id@example.test', 'a"b@example.test', 'a<b>@example.test', 42, null, { x: 1 }];
  for (const email of bad) {
    const out = await codexWith(shell, codexOut({ email }));
    assert.ok(!out.some((line) => line.startsWith(':account ')), `${JSON.stringify(email)} was sent: ${out.join('|')}`);
    assert.ok(out.includes('COAI-USAGE codex read'), JSON.stringify(email));
  }
  const multi = await codexWith(shell, codexOut({ email: 'line\nCOAI-USAGE codex failed none' }));
  assert.ok(!multi.some((line) => line.startsWith(':account ')) && multi.filter((line) => line.startsWith('COAI-USAGE')).length === 1, multi.join('|'));
  assert.deepEqual(await codexWith(shell, codexOut({ email: 'first.last+tag@sub.example.test' })), [':account first.last+tag@sub.example.test', ':version 0.171.0', ':plan prolite', 'COAI-USAGE codex read', ':window 19 10080 1796123826']);
});

jqTest('R3-T6: a window with no number is a dash, the plan is cut to one line, and a 2 MB notice is bounded', async (shell) => {
  const odd = codexOut({ primary: { usedPercent: 'x', windowDurationMins: 10080, resetsAt: null }, plan: `pro\nCOAI-USAGE codex read${'x'.repeat(300)}` });
  const out = await codexWith(shell, odd);
  assert.ok(out.includes(':window - 10080 -'), out.join('|'));
  assert.equal(out.filter((line) => line.startsWith('COAI-USAGE')).length, 1);
  assert.ok(out.every((line) => Buffer.byteLength(line) <= 512), 'a line over 512 bytes');
  const big = `${codexOut()}{"method":"noise","params":{"x":"${'y'.repeat(2_000_000)}"}}\n`;
  const [first] = await codexWith(shell, big);
  assert.ok(first === undefined || first.startsWith(':') || first.startsWith('COAI-USAGE'), 'a 2 MB notice made the script fail loudly');
});

// ───────────────── R3-T7 (the script's half): what agy -p /quota printed, and what is sent of it ─────────────────

const MODEL_CALL_SAID = ['COAI-VENDOR agy found', ':account agy@example.test', 'COAI-USAGE agy failed model-call'];

jqTest('R3-T7: an unknown slash command is sent to the model — every reply that is not a usage reply with no turn, no tokens and no conversation is failed model-call, and no figure leaves', async (shell) => {
  const replies: readonly (readonly [string, string])[] = [
    ['a turn was made', quotaJson({ num_turns: 1 })],
    ['tokens were spent', quotaJson({ usage: { input_tokens: 5, output_tokens: 0, total_tokens: 5 } })],
    ['tokens that are no number', quotaJson({ usage: { total_tokens: 'many' } })],
    ['no usage at all', quotaJson({ usage: undefined })],
    ['usage null', quotaJson({ usage: null })],
    ['usage with no total', quotaJson({ usage: { input_tokens: 0, output_tokens: 0 } })],
    ['total null', quotaJson({ usage: { total_tokens: null } })],
    ['total false', quotaJson({ usage: { total_tokens: false } })],
    ['total an empty list', quotaJson({ usage: { total_tokens: [] } })],
    ['a usage that is no object', quotaJson({ usage: 'x' })],
    ['a conversation was created', quotaJson({ conversation_id: 'CONVERSATION-MARK' })],
    ['another command', quotaJson({ command: { name: 'help', data: { groups: [] } } })],
    ['no command at all', quotaJson({ command: undefined })],
    ['a command that is not an object', quotaJson({ command: 'usage' })],
    ['a model answer', JSON.stringify({ conversation_id: 'C1', status: 'SUCCESS', response: 'MODEL-ANSWER-MARK', num_turns: 2, usage: { total_tokens: 99 } })],
    ['no conversation_id', JSON.stringify({ status: 'SUCCESS', num_turns: 0, command: { name: 'usage', data: { groups: [] } } })],
  ];
  for (const [what, reply] of replies) {
    const out = await agyWith(shell, reply);
    assert.deepEqual(out.filter((line) => line.startsWith('COAI-USAGE')), ['COAI-USAGE agy failed model-call'], what);
    assert.ok(!out.some((line) => line.startsWith(':quota ')) && !out.join('').includes('MARK'), `${what}: ${out.join('|')}`);
  }
  assert.deepEqual(await agyWith(shell, quotaJson({ num_turns: 1 })), MODEL_CALL_SAID);
});

jqTest('R3-T7: no reply, a reply that is no JSON, an exit code, a hang — failed error, failed timeout; a reply of no known bucket is read with no :quota line', async (shell) => {
  const usageOf = (out: readonly string[]): readonly string[] => out.filter((line) => line.startsWith('COAI-USAGE') || line.startsWith(':quota '));
  assert.deepEqual(usageOf(await agyWith(shell, '')), ['COAI-USAGE agy failed error']);
  assert.deepEqual(usageOf(await agyWith(shell, 'this is not json\n')), ['COAI-USAGE agy failed error']);
  assert.deepEqual(usageOf(await agyWith(shell, quotaJson(), '1')), ['COAI-USAGE agy failed error'], 'a non-zero exit code is an error, whatever was printed');
  assert.deepEqual(usageOf(await agyWith(shell, quotaJson().slice(0, 300))), ['COAI-USAGE agy failed error'], 'a reply cut in the middle');
  const none = quotaJson({}, [{ id: 'other-weekly', window: 'weekly', remaining_fraction: 0.5, reset_time: '2026-12-03T07:42:14Z' }]);
  const out = usageOf(await agyWith(shell, none));
  assert.deepEqual(out.filter((line) => line.startsWith(':quota ')), [':quota third-party weekly 100 -', ':quota third-party 5h 100 -'], 'a bucket whose id has an unknown prefix is left out; the other group is kept');
  const empty = quotaJson({ command: { name: 'usage', data: { groups: [] } } });
  assert.deepEqual(usageOf(await agyWith(shell, empty)), ['COAI-USAGE agy read'], 'a usage reply with no bucket is read, and the parser says format');
});

jqTest('R3-T7: the buckets — the group by the id prefix, the window by its closed word, the percent left rounded to an integer in 0..100, the reset as epoch seconds or a dash', async (shell) => {
  const bucket = (id: unknown, window: unknown, fraction: unknown, reset: unknown): Record<string, unknown> => ({ id, window, remaining_fraction: fraction, reset_time: reset });
  const quota = async (...buckets: readonly Record<string, unknown>[]): Promise<readonly string[]> => (await agyWith(shell, quotaJson({}, buckets))).filter((line) => line.startsWith(':quota ')).filter((line) => !line.startsWith(':quota third-party'));
  assert.deepEqual(await quota(bucket('gemini-5h', '5h', 0.004, '2026-11-27T21:00:41Z')), [':quota gemini 5h 0 1795813241']);
  assert.deepEqual(await quota(bucket('gemini-5h', '5h', 0.005, '2026-11-27T21:00:41Z')), [':quota gemini 5h 1 1795813241']);
  assert.deepEqual(await quota(bucket('gemini-weekly', 'weekly', 1, '2026-11-27T21:00:41.123456Z')), [':quota gemini weekly 100 1795813241'], 'a fraction of a second in the reset');
  assert.deepEqual(await quota(bucket('gemini-weekly', 'weekly', 0.5, '1970-01-01T00:00:00Z')), [':quota gemini weekly 50 -'], 'the epoch is a window that has not started');
  assert.deepEqual(await quota(bucket('gemini-weekly', 'weekly', 0.5, null)), [':quota gemini weekly 50 -']);
  assert.deepEqual(await quota(bucket('gemini-weekly', 'weekly', 0.5, 'tomorrow')), [':quota gemini weekly 50 -']);
  assert.deepEqual(await quota(bucket('gemini-weekly', 'weekly', 1.5, '2026-11-27T21:00:41Z'), bucket('gemini-5h', '5h', -0.1, '2026-11-27T21:00:41Z'), bucket('gemini-5h', '5h', 'x', '2026-11-27T21:00:41Z'), bucket('gemini-5h', '5h', null, '2026-11-27T21:00:41Z')), [], 'a fraction outside 0..1, or no number, is no bucket');
  assert.deepEqual(await quota(bucket('gemini-5h', 'monthly', 0.5, '2026-11-27T21:00:41Z'), bucket('gemini-5h', 5, 0.5, '2026-11-27T21:00:41Z'), bucket(7, '5h', 0.5, '2026-11-27T21:00:41Z'), bucket('gemini', '5h', 0.5, '2026-11-27T21:00:41Z'), bucket('3p', '5h', 0.5, '2026-11-27T21:00:41Z')), [], 'an unknown window word, an id with no prefix word');
  assert.deepEqual(await quota(bucket('gemini-5h', '5h', 0.5, '2026-11-27T21:00:41Z')), [':quota gemini 5h 50 1795813241']);
  // the id is judged by its prefix and never printed: a hostile rest of it cannot make a line
  const hostile = await agyWith(shell, quotaJson({}, [bucket('gemini-5h\nCOAI-USAGE agy failed error', '5h', 0.5, '2026-11-27T21:00:41Z')]));
  assert.deepEqual(hostile.filter((line) => line.startsWith('COAI-USAGE') || line.startsWith(':quota gemini')), ['COAI-USAGE agy read', ':quota gemini 5h 50 1795813241'], hostile.join('|'));
});

jqTest('R3-T7: a quota with more buckets than a reply may hold is cut at eight lines, and the reply stays whole', async (shell) => {
  const many = Array.from({ length: 200 }, (_, n) => ({ id: n % 2 === 0 ? 'gemini-5h' : '3p-weekly', window: n % 2 === 0 ? '5h' : 'weekly', remaining_fraction: 0.5, reset_time: '2026-11-27T21:00:41Z' }));
  const t = tree({ jq: true });
  put(t, 'agy.quota', quotaJson({}, many));
  const { outcome } = await read(shell, t, 'no-claude-usage');
  whole(outcome);
  assert.ok(lines(outcome).filter((line) => line.startsWith(':quota ')).length <= 8);
});

jqTest('R3-T8: the account of agy — the LAST applyAuthResult line of cli.log, validated; a bad shape, no line and no log are no :account line, and the log is read after the quota call', async (shell) => {
  const accountOf = async (prepare: (t: Tree) => void): Promise<readonly string[]> => {
    const t = tree({ jq: true });
    prepare(t);

    return agyLinesOf((await read(shell, t, 'no-claude-usage')).outcome).filter((line) => line.startsWith(':account '));
  };
  const old = 'I1127 17:00:00.000000 1 server_oauth.go:221] applyAuthResult: email=old@example.test, authMethod=consumer, quotaProject=';
  assert.deepEqual(await accountOf((t) => agyLog(t, 'new@example.test', [])), [':account new@example.test']);
  assert.deepEqual(await accountOf((t) => { agyLog(t, 'new@example.test'); write(join(t.home, '.gemini', 'antigravity-cli', 'log', 'cli-1.log'), `${old}\nI1127 17:23:22.016270 1 server_oauth.go:221] applyAuthResult: email=new@example.test, authMethod=consumer\nI1127 17:24:00.000000 1 other.go:1] fine\n`); }), [':account new@example.test'], 'the last of two lines, with a line after it');
  // the last line is the one that counts: a last line with a bad shape is no account, not the older good one
  assert.deepEqual(await accountOf((t) => { agyLog(t, 'x'); write(join(t.home, '.gemini', 'antigravity-cli', 'log', 'cli-1.log'), `${old}\nI1127 17:23:22.016270 1 server_oauth.go:221] applyAuthResult: email=not an email, authMethod=consumer\n`); }), []);
  for (const bad of ['a;id@example.test', 'x@y', '@example.test', 'a@@example.test', `${'a'.repeat(65)}@example.test`, 'a"b@example.test', 'a b@example.test', 'a@b.cé']) {
    assert.deepEqual(await accountOf((t) => agyLog(t, bad)), [], `${JSON.stringify(bad)} was sent`);
  }
  assert.deepEqual(await accountOf((t) => rmSync(join(t.home, '.gemini'), { recursive: true, force: true })), [], 'no log, no line');
  assert.deepEqual(await accountOf((t) => write(join(t.home, '.gemini', 'antigravity-cli', 'log', 'cli-1.log'), 'nothing of the kind\n')), []);
  assert.deepEqual(await accountOf((t) => write(join(t.home, '.gemini', 'antigravity-cli', 'log', 'cli-1.log'), `${'x'.repeat(2_000_000)}\n${old}\n`)), [':account old@example.test'], 'a line in the last megabyte of a big log');
  assert.deepEqual(await accountOf((t) => write(join(t.home, '.gemini', 'antigravity-cli', 'log', 'cli-1.log'), `${old}\n${'x'.repeat(2_000_000)}\n`)), [], 'a line further from the end than the last megabyte is not found');
  // the log is read after the quota call: the false agy writes the log line as its quota call runs, and the account is the one it wrote
  const t = tree({ jq: true });
  rmSync(join(t.home, '.gemini'), { recursive: true, force: true });
  const log = join(t.home, '.gemini', 'antigravity-cli', 'cli.log');
  write(join(t.local, 'agy'), `${AGY(t.fx).replace('exit $code', `case "$1" in -p) mkdir -p "${join(t.home, '.gemini', 'antigravity-cli')}" && echo 'I1127 17:23:22.016270 1 server_oauth.go:221] applyAuthResult: email=fresh@example.test, authMethod=consumer' > "${log}" ;; esac\nexit $code`)}`, 0o755);
  assert.deepEqual(agyLinesOf((await read(shell, t, 'no-claude-usage')).outcome).filter((line) => line.startsWith(':account ')), [':account fresh@example.test']);
});

// ───────────────── A2-T22: the script bounds its own reply ─────────────────

jqTest('A2-T22: a 10 MB result, 16 000 good lines, and an email and an organization of hostile size', async (shell) => {
  const big = tree({ jq: true });
  claudeFixtures(big, { usage: usageJson('x'.repeat(10_000_000)) });
  const huge = await readUsage(shell, big);
  assert.ok(lines(huge.outcome).includes('COAI-USAGE claude failed error'), 'a 10 MB result is not failed error');

  const many = tree({ jq: true });
  const goodLine = `Current session: 1% used \u00b7 resets Nov 19, 3pm (UTC)`;
  const count = 16_000;
  claudeFixtures(many, { usage: usageJson(`${Array.from({ length: count }, () => goodLine).join('\n')}\n`) });
  const wide = await readUsage(shell, many);
  assert.equal(lines(wide.outcome).filter((line) => line.startsWith(':line ')).length, 8);
  assert.ok(lines(wide.outcome).includes(`:unmatched ${count - 8}`), lines(wide.outcome).filter((line) => line.startsWith(':unmatched')).join());

  const hostile = tree({ jq: true });
  claudeFixtures(hostile, { auth: JSON.stringify({ ...ACCOUNT, email: 'a b '.repeat(2500), orgName: 'Org\nCOAI-USAGE claude read' }) });
  const small = await read(shell, hostile, 'no-claude-usage');
  assert.equal(lines(small.outcome).filter((line) => line.startsWith(':email ')).length, 0, 'an email of that size is not sent, and not cut into another one');
  assert.equal(lines(small.outcome).filter((line) => line.startsWith(':org ')).length, 1);
  for (const done of [huge, wide, small]) {
    const all = done.outcome.stdout.split('\n');
    assert.ok(all.length - 1 <= 66 && all.every((line) => Buffer.byteLength(line) <= 512), 'more than 64 lines in the frame, or a line over 512 bytes');
    assert.ok(Buffer.byteLength(done.outcome.stdout) <= ACCOUNTS_REPLY_BYTES_MAX);
  }
});

// ───────────────── A2-T30: no command waits for the script's stdin, and a reader that is gone stops the script ─────────────────

shellTest('A2-T30: the end line comes with stdin still open; then closing it ends the shell with code 0', async (shell) => {
  const t = tree();
  const child = started(shell, t, ['no-claude-usage']);
  let stdout = '';
  child.stdout?.setEncoding('utf8');
  child.stdout?.on('data', (text: string) => {
    stdout += text;
  });
  const ended = new Promise<number>((resolve) => child.on('close', (code) => resolve(code ?? -1)));
  // a bounded cleanup: a shell that is still there after the test failed is killed, whatever the failure was
  const killer = setTimeout(() => { child.kill('SIGKILL'); }, 15_000);
  void ended.then(() => { clearTimeout(killer); });
  try {
    child.stdin?.write(ACCOUNTS_SCRIPT);
    const began = Date.now();
    while (!stdout.endsWith('COAI-ACCOUNTS-END\n') && Date.now() - began < 5000) {
      await new Promise((resolve) => setTimeout(resolve, 50));
    }
    // before EOF, so a script that waits for it is still seen
    assert.ok(stdout.endsWith('COAI-ACCOUNTS-END\n'), `no end line within 5 s with stdin open: ${stdout.slice(-200)}`);
  } finally {
    child.stdin?.end();
  }
  assert.equal(await ended, 0);
});

shellTest('A2-T30: a reader that goes away stops the script — also with SIGPIPE ignored', async (shell) => {
  for (const ignore of [false, true]) {
    const t = tree({ jq: true });
    claudeFixtures(t);
    put(t, 'slow-auth', '');
    // The shell path and its arguments are positional parameters of the wrapper, so a path with a space is not split.
    const child = ignore
      ? spawn('/bin/sh', ['-c', 'trap "" PIPE; exec "$@"', 'sh', shell.path, ...shell.args, ...SHELL_ARGS, ...operandsOf(t, 'claude-usage')], { cwd: t.root, env: { HOME: t.home, PATH: t.bin }, stdio: ['pipe', 'pipe', 'ignore'] })
      : started(shell, t, operandsOf(t, 'claude-usage'));
    const ended = new Promise<void>((resolve) => child.on('close', () => resolve()));
    let heard = false;
    child.stdout?.once('data', () => { heard = true; child.stdout?.destroy(); });
    child.stdin?.on('error', () => undefined);
    child.stdin?.end(ACCOUNTS_SCRIPT);
    const began = Date.now();
    await Promise.race([ended, new Promise((resolve) => setTimeout(resolve, 5000))]);
    assert.ok(Date.now() - began < 5000, `the shell did not end within 5 s after its reader was gone (SIGPIPE ignored: ${ignore})`);
    assert.equal(heard, true, `the shell ended without ever writing: no reader was disconnected, so nothing was tested (SIGPIPE ignored: ${ignore})`);
    if (JQ !== undefined) {
      // With jq the account command (made slow on purpose) is running when the reader leaves, so the next step must not start.
      assert.equal(calls(t, 'claude').filter((line) => argsOf(line).startsWith('[-p]')).length, 0, `the usage command started after the reader was gone (SIGPIPE ignored: ${ignore})`);
      assert.equal(calls(t, 'agy').length, 0, `agy started after the reader was gone (SIGPIPE ignored: ${ignore})`);
    }
  }
});

// ───────────────── E3S2-T13: T46, the run — the worst path of each mode ends inside its sum plus one second ─────────────────

countJqRow();
test('E3S2-T13: T46, the run — a false claude --version, codex and agy that ignore TERM, the usage step reached; each run ends inside its sum plus 1 s with its end line', { timeout: 60_000, ...(SHELLS.length === 0 ? { skip: NO_SH } : (JQ === undefined ? { skip: NO_JQ } : {})) }, async () => {
  const sh = SHELLS[0] as Shell;
  const realSum = onPath('sha256sum');
  assert.ok(realSum !== undefined, 'no sha256sum on this machine');
  const make = (usage: boolean): Tree => {
    const t = tree({ jq: true });
    claudeFixtures(t);
    // a run that measures time has the real sleep: the two seconds of codex app-server's input are part of the sum
    t.prelude = '';
    put(t, 'slow-auth', '2.5');
    put(t, 'deaf-version', '');
    put(t, 'deaf-agy', '');
    put(t, 'deaf-codex', '');
    if (usage) {
      put(t, 'slow-usage', '7');
      // the digest is made just under its limit of 1 s, and is the TRUE one: a digest killed at its limit would skip the usage step and this run would measure 8 s, not 17
      write(join(t.local, 'sha256sum'), `#!/bin/sh\nsleep 0.9\nexec ${realSum} "$@"\n`, 0o755);
    }

    return t;
  };
  const first = make(false);
  const usage = make(true);
  const [f, u] = await Promise.all([timed(sh, first, 'no-claude-usage'), timed(sh, usage, 'claude-usage')]);
  whole(f.outcome);
  whole(u.outcome);
  // inside the sum of the steps (the ssh connect is not part of a local run) plus one second
  assert.ok(f.seconds <= worstSeconds('no-claude-usage') - ACCOUNTS_CONNECT_SECONDS + 1, `the first mode took ${f.seconds} s`);
  assert.ok(u.seconds <= worstSeconds('claude-usage') - ACCOUNTS_CONNECT_SECONDS + 1, `the usage mode took ${u.seconds} s`);
  assert.ok(f.seconds >= 2.5 + 1.8 + 3.8 + 1.8 + 3.8, `the first mode ended after ${f.seconds} s, before its deaf programs were killed`);
  // the usage step must be REACHED (gate E3-G1, F2): the false sha256sum's true digest, then the usage command ended by its own limit
  assert.ok(lines(u.outcome).includes('COAI-USAGE claude failed timeout') || lines(u.outcome).includes('COAI-USAGE claude read'), `the usage step was not reached: ${u.outcome.stdout}`);
  assert.ok(lines(u.outcome).includes('COAI-USAGE claude read'), `the slow usage step did not end with its figures: ${u.outcome.stdout}`);
  assert.equal(calls(usage, 'claude').filter((line) => argsOf(line).startsWith('[-p]')).length, 1, 'the usage command was not started');
  assert.ok(u.seconds >= 2.5 + 2.8 + 0.8 + 6.8, `the usage mode ended after ${u.seconds} s, before the usage step`);
  // a quota command that ignores TERM is killed one second later, at the end of its readers' limit: they may have gone by then, and the reply is a timeout or an error, never figures
  assert.ok((lines(f.outcome).includes('COAI-USAGE agy failed timeout') || lines(f.outcome).includes('COAI-USAGE agy failed error')) && !f.outcome.stdout.includes(':version 1.5') && !f.outcome.stdout.includes(':quota '), `the deaf agy: ${f.outcome.stdout}`);
  // a codex that ignores TERM is killed one second later, at the very end of its readers' limit: they have gone by then, and Codex is said not to have answered
  assert.ok(lines(f.outcome).includes('COAI-USAGE codex failed error') || lines(f.outcome).includes('COAI-USAGE codex failed timeout'), `the deaf codex: ${f.outcome.stdout}`);
  for (const t of [first, usage]) {
    await noneAlive(t);
  }
});

// ───────────────── E3S2-T22, T23: leaks in the usage mode, and in the path ─────────────────

jqTest('E3S2-T22: leak, the usage mode — a marker in a Codex session file, in the false agy\'s output and in a field of the usage JSON that no pattern names is in no byte of stdout; the digest is in no line', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t, { usage: usageJson(USAGE_TEXT('Requests in the last 24 hours: 3\n'), { stray_field: 'STRAY-FIELD-MARK', session_id: 'SESSION-MARK', permission_denials: ['DENIAL-MARK'] }) });
  put(t, 'codex.out', `CODEX-FILE-MARK\n${codexOut()}`);
  put(t, 'agy.version', 'Antigravity CLI v1.5.12 AGY-OUTPUT-MARK\n');
  write(join(t.local, 'agy'), `${AGY(t.fx)}echo AGY-OUTPUT-MARK\n`, 0o755);
  const { outcome, got } = await readUsage(shell, t);
  for (const mark of ['STRAY-FIELD-MARK', 'SESSION-MARK', 'DENIAL-MARK', 'CODEX-FILE-MARK', 'AGY-OUTPUT-MARK', 'ORG-ID-MARK']) {
    assert.ok(!outcome.stdout.includes(mark), `${mark} is in stdout`);
    assert.ok(!outcome.stderr.includes(mark), `${mark} is in stderr`);
    assert.ok(!JSON.stringify(got).includes(mark), `${mark} is in the typed result`);
  }
  assert.ok(!outcome.stdout.includes(digestOf(t)), 'the digest is in a line of the reply');
  assert.deepEqual(calls(t, 'agy'), [], 'the agy ran in the usage mode');
  assert.equal(got.claude.state, 'found');
});

