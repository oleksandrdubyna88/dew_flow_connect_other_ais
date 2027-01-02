/** The callers with their picks and what is known of each model, the limits under them, and the statistics of a made-up week. */
const CARDS = [
  { id: 'codex', enabled: true, runtime: 'codex', model: 'gpt-5.6-sol', plan: true, code: true, uses: ['consultant', 'qconsult'] },
  { id: 'claude', enabled: true, runtime: 'claude', model: 'opus', plan: false, code: false, uses: ['consultant', 'qconsult'] },
  { id: 'gemini', enabled: true, runtime: 'antigravity', model: 'gemini-3.1-pro', plan: true, code: true, uses: ['consultant', 'qconsult'] },
];
const hello = (kit, over) => ({ state: 'answers', reason: '', sinceUtc: '', checkedUtc: kit.data.ago(2), resetUtc: '', ...over });

const cell = (step, over = {}) => ({ step, cons: 0, mandatory: 0, allAnswered: 0, partly: 0, nobody: 0, notCounted: 0, consask: 0, duty: '', ...over });
const done = (step, over = {}) => cell(step, { cons: 1, mandatory: 1, allAnswered: 1, duty: 'answered', ...over });
const owes = (step, duty, over = {}) => cell(step, { duty, ...over });
/** A week of demo-shop and demo-api: what each step owed and what it got. */
function week(kit) {
  const { REPOS, BRANCHES } = kit.data;
  const work = (key, repo, branch, cells) => ({ key, repo, repoPath: repo === 'demo-shop' ? REPOS.shop : REPOS.api, branch, newestUtc: kit.data.ago(20), cells });
  const answer = (consultant, over = {}) => ({ consultant, model: consultant === 'codex' ? 'gpt-5.6-sol' : 'gemini-3.1-pro', outcome: 'answered', reason: '', sinceUtc: '', resetUtc: '', tokensIn: 41_000, tokensOut: 2_300, advice: 'Say in the plan what the cart shows when there is no delivery.', ...over });
  const refused = answer('gemini', { outcome: 'refused', reason: 'quota', sinceUtc: kit.data.ago(95), resetUtc: kit.data.ago(-150), advice: '', tokensIn: undefined, tokensOut: undefined });

  return {
    steps: [cell('before_plan', { cons: 3, mandatory: 3, allAnswered: 2, nobody: 1 }), cell('after_plan', { cons: 3, mandatory: 3, allAnswered: 2, partly: 1 }), cell('gate_architecture', { cons: 1, mandatory: 1, allAnswered: 1, consask: 1 }),
      cell('gate_design', { cons: 2, mandatory: 2, allAnswered: 2, consask: 2 }), cell('gate_manual', { cons: 1, mandatory: 1, allAnswered: 1 }), cell('code', { cons: 1, allAnswered: 1, consask: 4 }), cell('tests', { consask: 1 })],
    works: [
      work('w1', 'demo-shop', BRANCHES.cart, [done('before_plan'), owes('after_plan', 'partly', { cons: 1, mandatory: 1, partly: 1 }), owes('gate_architecture', 'not_needed'), done('gate_design', { consask: 2 }), owes('gate_manual', 'not_yet'), cell('code', { cons: 1, allAnswered: 1, consask: 3 }), cell('tests')]),
      work('w2', 'demo-api', 'feat/order-list', [done('before_plan'), done('after_plan'), done('gate_architecture', { consask: 1 }), done('gate_design'), done('gate_manual'), cell('code', { consask: 1 }), cell('tests', { consask: 1 })]),
      work('w3', 'demo-shop', BRANCHES.login, [owes('before_plan', 'not_answered', { cons: 1, mandatory: 1, nobody: 1 }), done('after_plan'), owes('gate_architecture', 'not_needed'), owes('gate_design', 'not_needed'), owes('gate_manual', 'not_needed'), cell('code'), cell('tests')]),
    ],
    worksTotal: 3,
    consultants: [
      { consultant: 'codex', model: '', asked: 19, answered: 18, refused: 0, refusedWhy: [], failed: 1, failedWhy: [{ why: 'time limit', count: 1 }], checks: 210, checksFailed: 2 },
      { consultant: 'gemini', model: '', asked: 19, answered: 17, refused: 2, refusedWhy: [{ why: 'quota', count: 2 }], failed: 0, failedWhy: [], checks: 208, checksFailed: 31 },
    ],
    calls: [{
      id: 'c1', tool: 'cons', step: 'after_plan', mandatory: true, sessionId: 's', repo: 'demo-shop', repoPath: REPOS.shop, branch: BRANCHES.cart, callerKind: 'claude', callerModel: '', startedUtc: kit.data.ago(70), endedUtc: kit.data.ago(67),
      problem: 'Is this plan whole?', outcome: 'solved', outcomeBy: 'caller', consultationId: 'g1', kind: 'stuck', plan: '', epics: '', turn: 1, consultants: [answer('codex'), refused],
    }],
    callsTotal: 1,
  };
}

const CONSULTANTS = { claude: { vendor: 'codex', also: [{ vendor: 'gemini' }] }, codex: { vendor: 'claude' } };

export async function pictures(kit) {
  const { settingsFrom } = kit.from('settingsShape.js');
  const { vendorsFrom } = kit.from('vendors.js');
  const { parseConsultantsAnswer } = kit.from('consultantHealth.js');
  const raw = { consultants: CONSULTANTS, vendors: CARDS, conventionsSource: kit.data.CONVENTIONS };
  const settings = settingsFrom((key) => raw[key]);
  const about = (callerKind, vendor, runtime, model, version, over = {}) => ({ callerKind, available: true, vendor, runtime, model, cli: { probed: true, found: true, version, authSource: 'its own sign-in', note: '' }, agy: null, ...over });
  const rows = [about('claude', 'codex', 'codex', 'gpt-5.6-sol', '0.99.0', { hello: hello(kit) }), about('claude', 'gemini', 'antigravity', 'gemini-3.1-pro', '1.1.5', { consultant: 'gemini', hello: hello(kit, { state: 'refuses', reason: 'quota', sinceUtc: kit.data.ago(95), resetUtc: kit.data.ago(-150) }) }), about('codex', 'claude', 'claude', 'opus', '2.2.0'), about('gemini', 'codex', 'codex', '', '0.99.0'), about('other', 'codex', 'codex', '', '0.99.0')];
  const probe = parseConsultantsAnswer(0, JSON.stringify({ utc: kit.data.ago(3), side: 'wsl', consultants: rows }));
  const consultantHealth = { thisSide: { label: 'WSL', probe, files: { report: undefined, checks: {} }, checking: [], runs: {} }, otherSides: [], nowMs: kit.data.NOW };
  const over = { settings, vendors: vendorsFrom(CARDS), consultantHealth };
  const only = (from, to) => `const pane = document.querySelector('[data-pane="consultants/consultant"]'); document.querySelectorAll('[role=tablist]').forEach((one) => { one.style.visibility = 'hidden'; });
    const parts = [...pane.querySelector('.moved').children]; const at = (words) => parts.findIndex((one) => one.matches(words)); const from = ${from}; const to = ${to}; parts.forEach((one, i) => { if (i < from || i >= to) { one.remove(); } });`;

  const { consultStatsHtml } = kit.from('consultStatsHtml.js');
  const { consultStatsOf } = kit.from('consultStats.js');
  const { ALL_CALLS } = kit.from('consultTab.js');
  const html = consultStatsHtml({ kind: 'stats', stats: consultStatsOf(week(kit)), period: 'week', choice: ALL_CALLS }, { vendors: vendorsFrom(CARDS), listed: () => undefined }, new Date(kit.data.NOW));
  const log = kit.log([], { messages: [{ type: 'rows', rows: [], store: 'own#1', stores: '' }, { type: 'consultations', html, store: 'own#1' }], tab: 'consultations' });

  return {
    settings: { html: kit.settings('consultants/consultant', over, { then: only('0', "at('[data-caller=codex]')") }), width: 900, height: 1400, cut: '[data-pane="consultants/consultant"]' },
    limits: { html: kit.settings('consultants/consultant', over, { then: only("at('.field:has(#consultTurns)')", 'parts.length') }), width: 900, height: 1200, cut: '[data-pane="consultants/consultant"]' },
    statistics: { html: log, width: 1180, height: 620 },
  };
}
