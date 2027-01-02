/** The tab What each AI has used: the cards of a week, and the block Rounds above them. */
const H = 3_600_000;

function ledger(now) {
  const line = (provider, model, hours, over) => ({
    utc: new Date(now - hours * H).toISOString(), provider, model, role: 'Architecture', stage: 'CodeReview', seconds: 96, tokensIn: 210_000, tokensOut: 9_000,
    costUsd: null, outcome: 'ok', tokensCached: 120_000, tokensReasoning: 0, kind: 'review', ...over,
  });
  const many = (count, every, make) => Array.from({ length: count }, (_, i) => make(1 + i * every));

  return [
    ...many(14, 11, (h) => line('codex', 'gpt-5.6-sol', h, { outcome: h === 34 ? 'timed_out' : 'ok' })),
    ...many(9, 17, (h) => line('claude', 'claude-opus-5', h, { costUsd: 0.31, seconds: 74, tokensIn: 150_000 })),
  ];
}

function roundsBlock(kit, now, lines, prices) {
  const { roundsBlock: blockHtml } = kit.from('roundsBlock.js');
  const { parseRoundCounts } = kit.from('roundCounts.js');
  const row = (provider, model, plan, code, reviewers) => ({ provider, rounds: { plan, code, document: 0, feature: 0 }, reviewers, models: [{ model, rounds: plan + code }] });
  const window = (name, hours, codex, claude) => ({ name, fromUtc: new Date(now - hours * H).toISOString(), toUtc: new Date(now).toISOString(), rows: [row('codex', 'gpt-5.6-sol', ...codex), row('claude', 'claude-opus-5', ...claude)] });
  const answer = parseRoundCounts(JSON.stringify({
    nowUtc: new Date(now).toISOString(), modelsKnownSince: new Date(now - 900 * H).toISOString(),
    windows: [window('5h', 5, [0, 1, 2], [0, 1, 2]), window('24h', 24, [1, 2, 6], [1, 1, 4]), window('7d', 168, [5, 9, 28], [3, 6, 18])],
  }));

  return blockHtml({
    snapshot: { read: { state: 'counted', answer }, ledger: lines, ledgerFailure: '', atMs: now }, chat: [], rateOf: (_provider, model) => prices[model], ranOn: () => '',
    store: { side: '', directory: '/home/alex/coai-data', others: [] },
  });
}

export async function pictures(kit) {
  // The page itself counts a week back from the clock of the PC, not from the made-up day.
  const now = Date.now();
  const { usageTabHtml } = kit.from('roundsLog.js');
  const { VENDORS } = await vendorsOf(kit);
  const prices = { 'gpt-5.6-sol': { inPerMillion: 2, outPerMillion: 10 }, 'gemini-3.1-pro': { inPerMillion: 1, outPerMillion: 6 } };
  const lines = ledger(now);
  const turn = (hours) => ({ utc: new Date(now - hours * H).toISOString(), provider: 'gemini', model: 'gemini-3.1-pro', tokensIn: 42_000, tokensOut: 2_400, costUsd: null, seconds: 21, outcome: 'ok', conversation: 'a', title: 'Which name is better?' });
  const chat = { turns: [turn(3), turn(20), turn(50)], doors: [3, 20, 50].map((hours) => ({ utc: new Date(now - hours * H).toISOString(), door: 'choose', provider: 'gemini', model: 'gemini-3.1-pro' })) };
  const push = (rounds) => ({ type: 'usage', html: usageTabHtml(lines, 'week', VENDORS, prices, { chat, rounds }) });

  return {
    usage: { html: kit.log([], { messages: [push('')], tab: 'usage' }), width: 1000, height: 900 },
    rounds: { html: kit.log([], { messages: [push(roundsBlock(kit, now, lines, prices))], tab: 'usage' }), width: 1062, height: 900, cut: '.rounds-block' },
  };
}

async function vendorsOf(kit) {
  const { panelState } = kit.from('test/panelPageHarness.js');

  return { VENDORS: panelState('reviewers').vendors };
}
