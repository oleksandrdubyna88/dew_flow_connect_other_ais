/** The rounds log: its table, one opened round, what the AI keeps missing, the cards of the databases and the Team server tab. */
import { allDates, finding, openRow, round, rowsOf, state } from './rows.mjs';

const both = (one, two, seconds = [141, 97]) => [state('codex', 'Architecture', one, seconds[0]), state('gemini', 'Architecture', two, seconds[1])];
const DATES = `${allDates}`;

const FOUND = [
  finding({ title: 'The delivery price is added twice', why: 'The total already holds the delivery price when a voucher is used. It is added again on line 42.', fix: 'Add the delivery price in one place, after the voucher.' }),
  finding({ severity: 'Minor', isGating: false, category: 'Clarity', file: 'src/cart/line.ts', line: 18, title: 'The name “calc” says too little', why: 'A reader cannot see what is worked out.', fix: 'Call it “deliveryPrice”.', providers: 'gemini', resolution: 'reject', reason: 'The function is renamed in the next step of the plan.' }),
];

function roundsOf(kit) {
  return [
    round(kit, { began: 4, status: 'running', verdict: '', subject: 'The log-in page asks again after a break', branch: kit.data.BRANCHES.login, session: 'shop-login', states: [state('codex', 'Architecture', 0, 0, 'running'), state('gemini', 'Architecture', 0, 0, 'running')], tokens: [0, 0] }),
    round(kit, { began: 48, subject: 'Show the delivery price in the cart total', states: both(1, 1), found: FOUND }),
    round(kit, { began: 130, stage: 'PlanReview', subject: 'Plan: the delivery price in the cart total', states: both(1, 0, [88, 64]), tokens: [96_000, 9_000], found: [finding({ category: 'Completeness', file: '', line: 0, title: 'The plan does not say what happens without a delivery', why: 'A cart can hold only files to download.', fix: 'Say that no price is shown then.' })] }),
    round(kit, { began: 1500, repo: kit.data.REPOS.api, branch: 'feat/order-list', session: 'api-orders', verdict: 'good_enough', subject: 'The list of orders can be sorted', states: both(0, 1, [120, 101]), tokens: [150_000, 11_000], found: [finding({ severity: 'Minor', isGating: false, file: 'src/orders/list.ts', line: 30, title: 'Two orders of one second change their places', why: 'The sort looks only at the time.', fix: 'Sort by the number too.', providers: 'gemini' })] }),
  ];
}

function missing(kit) {
  const spot = (kind, rows) => rows.map(([name, accepted, total]) => ({ kind, name, accepted, total }));

  return kit.from('roundsLog.js').blindSpotsHtml({
    rounds: [], consultations: [], paged: true, read: true, spotsSince: kit.data.ago(30 * 24 * 60), totals: { rounds: 64, findings: 120, accepted: 84, rejected: 36, gating: 50, tokensIn: 0, tokensOut: 0, costUsd: 0 },
    blindSpots: [
      ...spot('category', [['Reliability', 27, 31], ['Completeness', 24, 33], ['Architecture', 16, 22], ['Clarity', 9, 24]]),
      ...spot('role', [['Architecture', 41, 58], ['Security', 19, 27], ['UI', 16, 25]]),
      ...spot('providers', [['codex', 49, 66], ['gemini', 27, 44]]),
    ],
    defended: [{ ...finding({ title: 'The icon test checks only a colour', severity: 'Minor', file: 'test/cart/icon.test.ts', line: 8, category: 'Completeness', reason: 'The colour tells a person that the delivery is free.', resolution: 'reject', reRaised: true }), repoPath: kit.data.REPOS.shop, branch: kit.data.BRANCHES.cart, stage: 'CodeReview', number: 2 }],
  }, 'month');
}

function databases(kit) {
  const now = new Date(kit.data.NOW);
  const here = { key: 'own', own: true, here: true, claude: true, label: 'This window', folder: '/home/alex/coai-data', newest: kit.data.ago(4), state: 'ready' };
  const windows = { key: 'windows', label: 'Windows', folder: 'C:\\Users\\alex\\coai-data', newest: kit.data.ago(1_600), state: 'ready' };
  const server = { key: 'server:build', label: kit.data.HOSTS.build, folder: '', newest: '', state: 'ask' };

  return kit.from('roundStoresHtml.js').storesHtml({ stores: [here, windows, server], shown: here, offer: undefined, problem: undefined }, now);
}

const spent = (vendor, runs, tokensIn, failed = 0) => ({ vendor, runs, failed, tokensIn, tokensOut: Math.round(tokensIn / 15), seconds: runs * 90, models: [{ model: vendor === 'codex' ? 'gpt-5.6-sol' : 'gemini-3.1-pro', runs, failed, tokensIn, tokensOut: Math.round(tokensIn / 15) }] });

/** The push the extension makes, built by its own renderer from a made-up company. */
function team(kit) {
  const { teamTabPush } = kit.from('teamServerTab.js');
  const { NO_SELECTION, withShown } = kit.from('teamTabSelection.js');
  const person = (name, hours) => ({ email: `${name}@example.com`, displayName: name[0].toUpperCase() + name.slice(1), lastUsedUtc: kit.data.ago(hours * 60) });
  const day = (back) => new Date(kit.data.NOW - back * 86_400_000).toISOString().slice(0, 10);
  const days = Array.from({ length: 30 }, (_, i) => ({ day: day(29 - i), vendors: [{ vendor: 'codex', runs: [6, 9, 12, 8, 10, 2, 0][i % 7] }, { vendor: 'gemini', runs: [3, 5, 4, 6, 4, 1, 0][i % 7] }] }));
  const usage = {
    window: 'week', vendors: [spent('codex', 47, 8_400_000, 1), spent('gemini', 23, 3_100_000)], unreadableLines: 0,
    people: [
      { email: 'sam@example.com', vendors: [spent('codex', 28, 5_200_000, 1), spent('gemini', 12, 1_700_000)] },
      { email: 'alex@example.com', vendors: [spent('codex', 19, 3_200_000), spent('gemini', 11, 1_400_000)] },
    ],
    daily: { fromUtc: day(29), toUtc: day(0), days },
  };
  const cell = { usage, problem: '', answeredAt: kit.data.NOW };
  const states = [{ server: { id: 'work', name: 'Work', url: 'https://coai.example.com' }, email: 'alex@example.com', problem: '', stale: false, catalog: { serverVersion: '0.14.0', isAdmin: true, vendors: [], error: '' } }];

  return { type: 'team', ...teamTabPush({
    states, selection: withShown(NO_SELECTION, true), cell: () => cell, asking: () => false, palette: (vendor) => (vendor === 'codex' ? 'var(--vscode-charts-blue)' : 'var(--vscode-charts-orange)'),
    people: () => ({ people: [person('sam', 3), person('alex', 1), person('kim', 200)], problem: '', answeredAt: kit.data.NOW }), peopleAsking: () => false, price: (model) => ({ inPerMillion: model === 'gpt-5.6-sol' ? 2 : 1, outPerMillion: model === 'gpt-5.6-sol' ? 10 : 6 }), now: kit.data.NOW,
  }) };
}

export async function pictures(kit) {
  const rows = rowsOf(kit, roundsOf(kit));

  return {
    rounds: { html: kit.log(rows, { then: DATES }), width: 1080, height: 620 },
    opened: { html: kit.log(rows, { then: DATES + openRow(1) }), width: 955, height: 900, cut: '#log' },
    missing: { html: kit.log([], { messages: [{ type: 'spots', html: missing(kit) }], tab: 'spots' }), width: 760, height: 900 },
    databases: { html: kit.log(rows, { messages: [{ type: 'cards', stores: databases(kit) }], then: DATES }), width: 900, height: 620, cut: '#stores' },
    team: { html: kit.log([], { messages: [team(kit)], tab: 'team' }), width: 900, height: 712 },
  };
}
