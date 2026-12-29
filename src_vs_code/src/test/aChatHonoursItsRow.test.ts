import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { rowInstructed } from '../chatPrompt';
import { claudeAdapter } from '../claudeAdapter';
import { chatLaunchFor } from '../cliChatLaunch';
import { DEFAULT_VENDORS, type Vendor } from '../vendors';

/**
 * E4.6c of research/PLAN_one_model_catalog.md (D8): a row's effort and system prompt apply when it CHATS as they do when it
 * reviews — by the server's own rules (coai-mcp, E2.2). Effort: claude's `--effort`, a Team server's `effort` field, and
 * nothing for codex or agy. The system prompt: a section before the person's words, never in argv, on the first turn a
 * session hears and on every turn of a session that forgets.
 */

const row = (over: Partial<Vendor>): Vendor => ({ ...DEFAULT_VENDORS[0]!, uses: ['chat'], ...over });

test('the system prompt goes before the words on a session\'s first turn, and is never in argv', () => {
  const sent = rowInstructed('explain this', 'Be terse.', true);

  assert.match(sent, /^## What the person asked of this model\n\nBe terse\./u);
  assert.ok(sent.endsWith('explain this'), 'the person\'s words are not what the turn ends with');
  const argv = claudeAdapter.argv(chatLaunchFor(row({ runtime: 'claude', systemPrompt: 'Be terse.' }), '', '', 'text'));
  assert.ok(!argv.some((arg) => arg.includes('Be terse')), 'the system prompt is in argv, where any process listing reads it');
});
