import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { join } from 'node:path';
import test from 'node:test';
import { ACCOUNTS_CONNECT_SECONDS, worstSeconds } from '../remoteAccountsScript';
import {
  NO_SH, NO_JQ, onPath, Shell, SHELLS, JQ, jqTest, Tree, write, tree, quotaJson, put,
  claudeFixtures, calls, argsOf, lines, whole, timed, noneAlive, agyWith,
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
  assert.ok(jqRowCount() >= 2, `this file has ${jqRowCount()} rows marked jq; the gate would pass on an empty set`);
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
