/** The callers with their picks and what is known of each model, and the limits under them. */
const CARDS = [
  { id: 'codex', enabled: true, runtime: 'codex', model: 'gpt-5.6-sol', plan: true, code: true, uses: ['consultant', 'qconsult'] },
  { id: 'claude', enabled: true, runtime: 'claude', model: 'opus', plan: false, code: false, uses: ['consultant', 'qconsult'] },
  { id: 'gemini', enabled: true, runtime: 'antigravity', model: 'gemini-3.1-pro', plan: true, code: true, uses: ['consultant', 'qconsult'] },
];
const CONSULTANTS = { claude: { vendor: 'codex', also: [{ vendor: 'gemini' }] }, codex: { vendor: 'claude' } };

export async function pictures(kit) {
  const { settingsFrom } = kit.from('settingsShape.js');
  const { vendorsFrom } = kit.from('vendors.js');
  const { parseConsultantsAnswer } = kit.from('consultantHealth.js');
  const raw = { consultants: CONSULTANTS, vendors: CARDS, conventionsSource: kit.data.CONVENTIONS };
  const settings = settingsFrom((key) => raw[key]);
  const about = (callerKind, vendor, runtime, model, version, over = {}) => ({ callerKind, available: true, vendor, runtime, model, cli: { probed: true, found: true, version, authSource: 'its own sign-in', note: '' }, agy: null, ...over });
  const rows = [about('claude', 'codex', 'codex', 'gpt-5.6-sol', '0.99.0'), about('claude', 'gemini', 'antigravity', 'gemini-3.1-pro', '1.1.5', { consultant: 'gemini' }), about('codex', 'claude', 'claude', 'opus', '2.2.0'), about('gemini', 'codex', 'codex', '', '0.99.0'), about('other', 'codex', 'codex', '', '0.99.0')];
  const probe = parseConsultantsAnswer(0, JSON.stringify({ utc: kit.data.ago(3), side: 'wsl', consultants: rows }));
  const consultantHealth = { thisSide: { label: 'WSL', probe, files: { report: undefined, checks: {} }, checking: [], runs: {} }, otherSides: [], nowMs: kit.data.NOW };
  const over = { settings, vendors: vendorsFrom(CARDS), consultantHealth };
  const only = (from, to) => `const pane = document.querySelector('[data-pane="consultants/consultant"]'); document.querySelectorAll('[role=tablist]').forEach((one) => { one.style.visibility = 'hidden'; });
    const parts = [...pane.querySelector('.moved').children]; const at = (words) => parts.findIndex((one) => one.matches(words)); const from = ${from}; const to = ${to}; parts.forEach((one, i) => { if (i < from || i >= to) { one.remove(); } });`;

  return {
    settings: { html: kit.settings('consultants/consultant', over, { then: only('0', "at('[data-caller=codex]')") }), width: 900, height: 1400, cut: '[data-pane="consultants/consultant"]' },
    limits: { html: kit.settings('consultants/consultant', over, { then: only("at('.field:has(#consultTurns)')", 'parts.length') }), width: 900, height: 1200, cut: '[data-pane="consultants/consultant"]' },
  };
}
