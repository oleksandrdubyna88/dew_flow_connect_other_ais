import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { usageTabHtml } from '../roundsLog';
import type { ChatTurnRecord } from '../chatUsage';
import type { UsageEntry } from '../usage';

/**
 * The ✕ on a chat row, from the markup to the message the host receives.
 *
 * <p><b>This file exists because the markup was right and the page dropped the field.</b> The chat
 * row's button carries `data-model` — a chat row is a vendor AND a model, and one id cannot name the
 * pair — but the page's delegated `[data-command]` handler posted only `id`. Every assertion over
 * the rendered HTML was green; the button forgot nothing, because the half that says WHICH model
 * never left the page. That is the defect the gate's "run the page" findings were pointing at, and
 * it is why the middle test below EXECUTES the page's own script rather than reading it.</p>
 *
 * <p>The script is run the way the webview runs it: the listener the page registers on `document` is
 * captured and then called with an event whose target answers `closest` the way a real one would.
 * Nothing here stubs the function under test.</p>
 */

/**
 * Local NOON, and the hour matters as much as the day: the window is built from the local calendar
 * day, and noon is the only hour no inhabited offset can move out of its own day. The neighbouring
 * `chatSpendRows.test.ts` says the same, and this file used 09:00 until the code round said so.
 */
function todayAtNoon(): string {
  const day = new Date();
  day.setHours(12, 0, 0, 0);

  return day.toISOString();
}

const REVIEWER: UsageEntry = {
  utc: todayAtNoon(), provider: 'codex', model: 'gpt-5.6-sol', role: 'Architecture',
  stage: 'CodeReview', seconds: 23, tokensIn: 1_000_000, tokensOut: 200_000, costUsd: null, outcome: 'ok',
};

const TURN: ChatTurnRecord = {
  utc: todayAtNoon(), provider: 'codex', model: 'gpt-5.4', vendor: 'codex',
  tokensIn: 2_000_000, tokensOut: 1_000_000, costUsd: null, seconds: 4,
  outcome: 'answered', conversation: 'c1', title: 'a tab',
};

const PRICES = { 'gpt-5.4': { inPerMillion: 1, outPerMillion: 10, source: 'openrouter' as const } };

const CHAT = { turns: [TURN], doors: [] };

/** The spending tab, with both ledgers on it. */
function spendingTab(chat: { turns: readonly ChatTurnRecord[]; doors: readonly never[] } = CHAT): string {
  return usageTabHtml([REVIEWER], 'day', [], PRICES, { chat });
}

test('a model id that would break the attribute is escaped, not trusted', () => {
  // A model id is written by a vendor. One carrying a quote would close `data-model` early and let
  // the rest of it forge another attribute — so the button would forget a pair nobody pointed at.
  // (codex, the plan round.)
  const hostile = 'gpt-5" data-model="other';
  const page = spendingTab({ turns: [{ ...TURN, model: hostile }], doors: [] });

  assert.ok(!page.includes(`data-model="${hostile}"`), 'the model id reached the attribute unescaped');
  assert.match(page, /data-model="gpt-5&quot; data-model=&quot;other"/u, 'the model id was not escaped the way the rest of the page is');
});
