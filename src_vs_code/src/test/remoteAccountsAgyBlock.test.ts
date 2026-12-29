import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import type { AgyBlocks } from '../remoteAccountsAgyBlocks';
import type { AccountsRead, AgyUsage } from '../remoteAccountsReply';
import { ACCOUNTS_SKIP_AGY } from '../remoteAccountsScript';
import type { WslPlace } from '../remotePlaces';
import { accountsArgv } from '../remoteSsh';
import { wslAccountsArgv } from '../remoteWsl';
import { claudeFound, roundOf, world } from './roundFakes';

/**
 * Antigravity's quota command (revision 3 of the accounts script, and the review of PR #1066): an unknown slash command is sent to the model, and a real
 * model turn usually outlives the command's four seconds. So ANY outcome that is not a read — it asked the model, it printed no known bucket, it timed out,
 * it ended with an error — blocks the place at that agy version, and the place's first call then carries `no-agy-quota`. The block is kept apart from the round's
 * memory (a Stop, a closed terminal and a refusal clear that), in the store the window keeps in `globalState`, with no email in it.
 */

type Reading = Extract<AccountsRead, { kind: 'read' }>;

const withAgy = (usage: AgyUsage, version: string | null = '1.5.18'): Reading => ({ ...claudeFound('x@example.test'), agy: { state: 'found', version, signInFile: true, email: '', usage } });
const FIGURES: AgyUsage = { state: 'read', windows: [{ group: 'gemini', window: '5h', leftPercent: 90, resetsAtMs: null }] };

/** A host whose agy behaves as the script does: with the operand it prints `skipped`, without it the quota is what the test says; its version is `version(round)`. */
function host(quota: AgyUsage, version: (round: number) => string | null = () => '1.5.18', options: { readonly agy?: AgyBlocks; readonly absentAt?: number } = {}) {
  let round = 0;
  const w = world({
    hosts: ['b'],
    ...(options.agy === undefined ? {} : { agy: options.agy }),
    reply: (_host, mode) => {
      if (mode === 'claude-usage') {
        return claudeFound('x@example.test');
      }
      if (options.absentAt === round) {
        return claudeFound('x@example.test');
      }
      const skip = w.calls.filter((call) => call.mode === 'no-claude-usage').at(-1)?.digest === ACCOUNTS_SKIP_AGY;

      return withAgy(skip ? { state: 'skipped' } : quota, version(round));
    },
  });

  return { w, next: () => { round += 1; return roundOf(w, new Map(), round); }, first: () => roundOf(w, new Map(), 0) };
}

const firstOperands = (w: ReturnType<typeof world>): readonly (string | undefined)[] => w.calls.filter((call) => call.mode === 'no-claude-usage').map((call) => call.digest);

test('R3-T7: ANY quota outcome that is not a read blocks — model-call, format, timeout, error — with its reason; no-jq and figures do not, and figures end a block', async () => {
  for (const why of ['model-call', 'format', 'timeout', 'error'] as const) {
    const run = host({ state: 'failed', why });
    await run.first();
    await run.next();
    assert.deepEqual(firstOperands(run.w), [undefined, ACCOUNTS_SKIP_AGY], why);
    assert.deepEqual(run.w.agy.get('b'), { version: '1.5.18', why }, why);
    assert.equal(run.w.agy.get('b')?.why, why, 'the reason is kept for the row\'s sentence');
  }
  for (const usage of [{ state: 'failed', why: 'no-jq' }, FIGURES] as const) {
    const run = host(usage);
    await run.first();
    await run.next();
    assert.deepEqual(firstOperands(run.w), [undefined, undefined], JSON.stringify(usage));
    assert.equal(run.w.agy.get('b'), undefined);
  }
});

test('R3-T7: the operand reaches the argv of ssh (single-quoted) and of wsl.exe, and nothing else is accepted there', () => {
  assert.deepEqual(accountsArgv('ai1-dev2', 'no-claude-usage').slice(-4), ['sh', '-s', '--', '\'no-claude-usage\'']);
  assert.deepEqual(accountsArgv('ai1-dev2', 'no-claude-usage', ACCOUNTS_SKIP_AGY).slice(-5), ['sh', '-s', '--', '\'no-claude-usage\'', '\'no-agy-quota\'']);
  const place: WslPlace = { kind: 'wsl', distro: 'Ubuntu', user: 'alice', uid: 1000 };
  assert.deepEqual([...wslAccountsArgv(place, 'no-claude-usage', ACCOUNTS_SKIP_AGY)], ['-d', 'Ubuntu', '-u', 'alice', '--cd', '/', '--exec', '/bin/sh', '-s', '--', 'no-claude-usage', 'no-agy-quota']);
  for (const operand of ['no-agy-quota ', 'NO-AGY-QUOTA', '', 'no-agy-quota;id', 'someone@example.test']) {
    assert.throws(() => accountsArgv('ai1-dev2', 'no-claude-usage', operand), /^Error: The remote read was asked in a form/u, JSON.stringify(operand));
    assert.throws(() => wslAccountsArgv(place, 'no-claude-usage', operand), /^Error: The WSL read was asked in a form/u, JSON.stringify(operand));
  }
  assert.throws(() => accountsArgv('ai1-dev2', 'claude-usage', ACCOUNTS_SKIP_AGY), /^Error/u, 'the usage mode takes a digest only');
  assert.throws(() => wslAccountsArgv(place, 'claude-usage', ACCOUNTS_SKIP_AGY), /^Error/u);
});
