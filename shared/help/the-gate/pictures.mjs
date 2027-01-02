/** The boxes of the plan and code stages with their two numbers, and the tab The gate. */
const roles = (kit) => ({ conventionsSource: kit.data.CONVENTIONS });

export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const settings = { ...DEFAULTS, ...roles(kit) };

  return {
    stages: { html: kit.settings('reviews/stages', { settings }), width: 900, height: 1500, cut: '[data-pane="reviews/stages"] .role-group:nth-of-type(2)' },
    'when-rounds-run-out': { html: kit.settings('reviews/gate', { settings }, { then: "document.querySelectorAll('[role=tablist]').forEach((one) => { one.style.visibility = 'hidden'; });" }), width: 900, height: 900, cut: '[data-pane="reviews/gate"]' },
  };
}
