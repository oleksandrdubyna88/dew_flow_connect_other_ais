/** One round of the log, opened: two reviewers answered, two did not. */
export async function pictures(kit) {
  const { rowsFrom } = kit.from('roundsLog.js');
  const one = (provider, role, model, status, findings, note, seconds, more = {}) => ({ provider, role, model, status, findings, note, seconds, ...more });
  const round = {
    stage: 'CodeReview', number: 1, verdict: 'revise', gatingCount: 2, status: 'done',
    reviewers: '2 of 4 reviewers answered; failed: claude/Architecture (timeout), antigravity/Architecture (exit 1)',
    startedUtc: kit.data.ago(26), completedUtc: kit.data.ago(16), subject: 'Show the total in the cart', tokensIn: 84000, tokensOut: 6200, costUsd: null,
    reviewerStates: [
      one('codex', 'Architecture', 'gpt-6.3-astra', 'done', 2, '', 148, { tokensIn: 41000, tokensOut: 3100 }),
      one('codex', 'SecurityReliability', 'gpt-6.3-astra', 'done', 1, '', 171, { tokensIn: 43000, tokensOut: 3100 }),
      one('claude', 'Architecture', 'opus', 'failed', 0, 'timeout', 600),
      one('antigravity', 'Architecture', 'gemini-4-neon-high', 'failed', 0, 'exit 1: the vendor refused the credentials: the CLI is installed but not signed in here — run its login once', 4),
    ],
  };
  const session = { state: { sessionId: kit.data.SESSIONS[0], repoPath: kit.data.REPOS.shop, branch: kit.data.BRANCHES.cart, stage: 'CodeReview', awaitingResolve: false }, rounds: [round] };

  return {
    round: {
      html: kit.log(rowsFrom([session], kit.data.NOW), { then: "document.getElementById('allDates')?.click(); [...document.querySelectorAll('button')].find((one) => one.textContent === 'All dates').click(); document.querySelector('tr[data-key]').click(); [...document.querySelectorAll('tr div')].find((one) => one.textContent.startsWith('Reading what'))?.remove(); document.querySelectorAll('table tr').forEach((one) => { [...one.children].slice(11).forEach((cell) => cell.remove()); });" }),
      width: 1100, height: 700, cut: 'table',
    },
  };
}
