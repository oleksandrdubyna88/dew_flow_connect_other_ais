/** The Tests stage of the Settings page, and one round of it in the rounds log. */
import { allDates, finding, oneRound, round, rowsOf, state } from '../the-rounds-log/rows.mjs';

export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const rounds = [round(kit, {
    stage: 'TestsReview', began: 40, subject: 'Show the delivery price in the cart total',
    states: [state('codex', 'TestsReview', 1, 96), state('gemini', 'TestsReview', 1, 71)],
    found: [
      finding({ category: 'Completeness', file: 'test/cart/total.test.ts', line: 12, title: 'No Critical test for an empty cart', why: 'The total of an empty cart must be 0 and no delivery price may be added. No test checks this.', fix: 'Add one Critical test for an empty cart.', role: 'TestsReview' }),
      finding({ severity: 'Minor', isGating: false, category: 'Completeness', file: 'test/cart/icon.test.ts', line: 8, title: 'The icon test checks only a colour', why: 'A wrong colour breaks nothing. The test could go.', role: 'TestsReview', providers: 'gemini', resolution: 'reject', reason: 'The colour tells a person that the delivery is free, so it stays as an Additional test.' }),
    ],
  })];

  return {
    stage: { html: kit.settings('reviews/stages', { settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS } }), width: 900, height: 3600, cut: '[data-pane="reviews/stages"] .role-group:nth-of-type(5)' },
    round: { html: kit.log(rowsOf(kit, rounds), { then: allDates + oneRound }), width: 760, height: 900, cut: '#rows .detail td' },
  };
}
