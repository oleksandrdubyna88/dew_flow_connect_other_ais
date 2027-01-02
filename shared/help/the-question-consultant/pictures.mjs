/** Three rows that answer, and the prompts, folders and limits under them. */
const CARDS = [
  { id: 'codex', enabled: true, runtime: 'codex', model: 'gpt-5.6-sol', plan: true, code: true, uses: ['qconsult'] },
  { id: 'claude', enabled: true, runtime: 'claude', model: 'opus', plan: false, code: false, uses: ['qconsult'] },
  { id: 'gemini', enabled: true, runtime: 'antigravity', model: 'gemini-3.1-pro', plan: true, code: true, uses: ['qconsult'] },
];

export async function pictures(kit) {
  const { settingsFrom } = kit.from('settingsShape.js');
  const { vendorsFrom } = kit.from('vendors.js');
  const raw = {
    vendors: CARDS, conventionsSource: kit.data.CONVENTIONS, qconsultRoots: [kit.data.REPOS.shop, kit.data.REPOS.api],
    qconsultRows: [
      { id: 'q1', vendor: 'claude', runtime: '', model: '', prompt: 'question-disk', enabled: true },
      { id: 'q2', vendor: 'codex', runtime: '', model: '', prompt: 'question-web', enabled: true },
      { id: 'q3', vendor: 'gemini', runtime: '', model: '', prompt: 'question-opinion', enabled: true },
    ],
  };
  const over = { settings: settingsFrom((key) => raw[key]), vendors: vendorsFrom(CARDS) };
  const only = (from, to) => `const pane = document.querySelector('[data-pane="consultants/qconsult"]'); document.querySelectorAll('[role=tablist]').forEach((one) => { one.style.visibility = 'hidden'; });
    const parts = [...pane.querySelector('.moved').children]; const at = (words) => parts.findIndex((one) => one.textContent.includes(words)); const from = ${from}; const to = ${to}; parts.forEach((one, i) => { if (i < from || i >= to) { one.remove(); } });`;

  return {
    rows: { html: kit.settings('consultants/qconsult', over, { then: only('0', "at('Base prompts')") }), width: 900, height: 1400, cut: '[data-pane="consultants/qconsult"]' },
    prompts: { html: kit.settings('consultants/qconsult', over, { then: only("at('Base prompts')", 'parts.length') }), width: 900, height: 1600, cut: '[data-pane="consultants/qconsult"]' },
  };
}
