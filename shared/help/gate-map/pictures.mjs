/** The map of the gates with made-up models and counts: the whole map, and the card of the code review. */
const CARDS = [
  { id: 'codex', enabled: true, runtime: 'codex', model: 'gpt-5.6-sol', plan: true, code: true, feature: true, uses: ['consultant', 'qconsult'] },
  { id: 'gemini', enabled: true, runtime: 'antigravity', model: 'gemini-3.1-pro', plan: true, code: true, uses: ['consultant', 'qconsult'] },
  { id: 'claude', enabled: true, runtime: 'claude', model: 'opus', plan: false, code: false, uses: ['consultant', 'qconsult'] },
];
/** How often each stop ran in 30 days, how often it was skipped, and how many minutes ago it ran last. */
const USED = { PlanReview: [23, 0, 130], ArchitectureGate: [4, 0, 4_300], DesignGate: [7, 0, 190], CodeReview: [31, 0, 48], TestsReview: [19, 0, 40], ManualTests: [5, 0, 1_500], FeatureReview: [2, 3, 9_000], DocumentReview: [3, 0, 2_900], cons: [28, 0, 65], consask: [12, 0, 220] };

export async function pictures(kit) {
  const { gateMapHtml } = kit.from('gateMapPage.js');
  const { settingsFrom } = kit.from('settingsShape.js');
  const { vendorsFrom } = kit.from('vendors.js');
  const raw = { vendors: CARDS, consultants: { claude: { vendor: 'codex', also: [{ vendor: 'gemini' }] }, codex: { vendor: 'claude' } }, conventionsSource: kit.data.CONVENTIONS };
  const stops = Object.fromEntries(Object.entries(USED).map(([key, [count, skipped, last]]) => [key, { count, skipped, last: kit.data.ago(last) }]));
  const view = {
    settings: settingsFrom((key) => raw[key]), vendors: vendorsFrom(CARDS), language: 'en',
    counts: { state: 'counted', store: { key: 'own', label: 'This window', folder: '/home/alex/coai-data', here: true }, stops },
  };
  const page = (then) => kit.page(gateMapHtml(view, 'render', { size: 0, tone: 0 }), { then });

  return {
    map: { html: page("document.getElementById('cards').remove(); const box = document.createElement('div'); box.id = 'help-map'; document.body.append(box); box.append(...document.querySelectorAll('.controls, #top, #strip, main')); document.querySelectorAll('.stop.on').forEach((one) => one.classList.remove('on'));"), width: 780, height: 1100, cut: '#help-map' },
    card: { html: page("document.getElementById('stop-CodeReview').click();"), width: 1240, height: 880, cut: '#card-CodeReview' },
  };
}
