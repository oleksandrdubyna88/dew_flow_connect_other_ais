/** The Document and Feature stages of the Settings page, and a feature review in the rounds log. */
import { allDates, finding, oneRound, round, rowsOf, state } from '../the-rounds-log/rows.mjs';

export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const html = kit.settings('reviews/stages', { settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS } },
    { then: "document.querySelectorAll('[data-pane=\"reviews/stages\"] .role-group').forEach((group, i) => { if (i !== 2 && i !== 3) { group.remove(); } }); document.querySelector('[data-goto=\"reviews/roles\"]').closest('.field').remove(); document.querySelectorAll('.tabs, [role=tablist]').forEach((one) => { one.style.visibility = 'hidden'; });" });
  const rounds = [round(kit, {
    stage: 'FeatureReview', began: 75, ran: 6, subject: 'Delivery prices: the table, the cart total, the page of the order',
    states: [state('codex', 'FeatureReview', 1, 311), state('gemini', 'FeatureReview', 0, 264)],
    found: [finding({ severity: 'Blocking', file: 'src/order/page.ts', line: 88, title: 'The order page still shows the total without the delivery price', why: 'The cart uses the new total, the order page reads the old field. A person would see two different sums.', fix: 'Read the same total on both pages.', role: 'FeatureReview' })],
  })];

  return {
    stages: { html, width: 900, height: 1800, cut: '[data-pane="reviews/stages"]' },
    'feature-round': { html: kit.log(rowsOf(kit, rounds), { then: allDates + oneRound }), width: 760, height: 900, cut: '#rows .detail td' },
  };
}
