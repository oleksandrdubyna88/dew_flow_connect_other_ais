import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readAccounts } from '../remoteAccountsReply';
import { ACCOUNTS_SKIP_AGY } from '../remoteAccountsScript';
import { NOW } from './accountsFrames';
import {
  jqTest, tree, AGY_MAIL, claudeFixtures, run, calls, argsOf, lines, 
  whole, VERSION_ARGS, QUOTA_ARGS,
} from './accountsRunsHarness';

// ───────────────── A2-T3 / E3S2-T4 (the sh half): the operands ─────────────────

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
