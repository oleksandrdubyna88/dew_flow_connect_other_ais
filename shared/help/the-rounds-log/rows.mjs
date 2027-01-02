/** The made-up rounds of demo-shop and demo-api that the pictures of several articles show. */
const at = (kit, minutes) => kit.data.ago(minutes);

const state = (provider, role, findings, seconds, status = 'done', note = '') => ({ provider, role, status, findings, note, seconds });

export const finding = (over) => ({
  ordinal: 1, severity: 'Major', category: 'Reliability', file: 'src/cart/total.ts', line: 42, title: '', why: '', fix: '',
  role: 'Architecture', isGating: true, providers: 'codex', resolution: 'accept', reason: '', reRaised: false, ...over,
});

/** One round and what the database holds of it. */
export function round(kit, { repo = kit.data.REPOS.shop, branch = kit.data.BRANCHES.cart, stage = 'CodeReview', number = 1, began, ran = 3, decided = 6, verdict = 'proceed', subject, states, found = [], tokens = [180_000, 14_000], note, status = 'done', session = 'shop-cart' }) {
  const startedUtc = at(kit, began);
  const accepted = found.filter((one) => one.resolution === 'accept').length;
  const rejected = found.filter((one) => one.resolution === 'reject').length;
  const open = found.some((one) => one.resolution === '');

  return {
    session: {
      state: { sessionId: session, repoPath: repo, branch, stage, awaitingResolve: open },
      rounds: [{
        stage, number, verdict, gatingCount: found.filter((one) => one.isGating && one.resolution !== 'reject').length,
        reviewers: states.length === 0 ? '' : `${states.filter((one) => one.status === 'done').length} of ${states.length} reviewers answered`, status,
        startedUtc, completedUtc: status === 'running' ? '' : at(kit, began - ran), subject, tokensIn: tokens[0], tokensOut: tokens[1], reviewerStates: states,
        caller: { client: 'claude-code', model: 'claude-opus-5' }, ...(note === undefined ? {} : { note }),
      }],
    },
    db: {
      repoPath: repo, branch, stage, number, startedUtc, sessionId: session, accepted: open || status === 'running' ? -1 : accepted, rejected: open || status === 'running' ? -1 : rejected,
      findings: found.map((one, i) => ({ ...one, ordinal: i + 1 })), cursor: `${startedUtc}|${number}`, foundCount: found.length, resolvedUtc: open || found.length === 0 ? '' : at(kit, began - ran - decided),
    },
  };
}

/** The rows of the log for these rounds, with their findings read already. */
export function rowsOf(kit, rounds) {
  const { rowsFrom } = kit.from('roundsLog.js');
  const log = { rounds: rounds.map((one) => one.db), blindSpots: [], defended: [], totals: { rounds: rounds.length, findings: 0, accepted: 0, rejected: 0, gating: 0, tokensIn: 0, tokensOut: 0, costUsd: 0 }, paged: false, read: true };
  const prices = (_model, provider) => ({ codex: { inPerMillion: 2, outPerMillion: 10 }, gemini: { inPerMillion: 1, outPerMillion: 6 } })[provider];
  const usage = rounds.flatMap(({ session }) => session.rounds.flatMap((r) => r.reviewerStates.map((s) => ({
    utc: r.startedUtc, provider: s.provider, model: s.provider === 'codex' ? 'gpt-5.6-sol' : 'gemini-3.1-pro', role: s.role, stage: r.stage, seconds: s.seconds,
    tokensIn: Math.round(r.tokensIn / r.reviewerStates.length), tokensOut: Math.round(r.tokensOut / r.reviewerStates.length), costUsd: null, outcome: 'ok',
  }))));

  return rowsFrom(rounds.map((one) => one.session), kit.data.NOW, prices, usage, log, ['codex', 'gemini']);
}

/** The page shows today; the made-up day is another one, so every picture of the log asks for all dates. */
export const allDates = "document.getElementById('alldates').click();";
/** Opens the row at `place` of the table. */
export const openRow = (place = 0) => `document.querySelectorAll('#rows tr[data-key]')[${place}].querySelector('.col-subject').click();`;
/** Opens the first row and hides everything but what it opened, for a picture of one round alone. */
export const oneRound = `${openRow()} document.head.insertAdjacentHTML('beforeend', '<style nonce="render">#rows tr[data-key], #log thead { visibility: hidden; } #rows td { border-color: transparent !important; }</style>');`;
export { state };
