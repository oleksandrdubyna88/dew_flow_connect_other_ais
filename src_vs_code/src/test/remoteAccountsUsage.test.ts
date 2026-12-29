import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { ClaudeUsage, readAccounts } from '../remoteAccountsReply';
import { LINES, NOW, claudeLines, claudeOnlyOf, ok } from './accountsFrames';

function claudeUsage(texts: readonly string[], at = NOW, turns = 0, unmatched = 0): ClaudeUsage {
  const claude = claudeOnlyOf(readAccounts(ok(claudeLines(texts, turns, unmatched)), 'claude-usage', at)).claude;
  assert.equal(claude.state, 'found', `the Claude side is ${JSON.stringify(claude)}`);

  return claude.state === 'found' ? claude.usage : { state: 'skipped' };
}

test('A2-T18: no matched line is failed format, and turns 1 is failed model-call whatever lines came', () => {
  assert.deepEqual(claudeUsage([], NOW, 0, 2), { state: 'failed', why: 'format' });
  assert.deepEqual(claudeUsage(['junk'], NOW, 0, 0), { state: 'failed', why: 'format' });
  assert.deepEqual(claudeUsage(LINES, NOW, 1), { state: 'failed', why: 'model-call' });
  assert.deepEqual(claudeUsage([], NOW, 3), { state: 'failed', why: 'model-call' });
});

// ───────────────── A2-T19 (the parser's half): the Codex record ─────────────────

// ───────────────── the Antigravity quota (revision 3) ─────────────────
