/** A `consultStats` as the contract of issue #1266 has it, with made-up names: what coai-mcp answers for one week. */
const cell = (step: string, over: Readonly<Record<string, unknown>> = {}): Record<string, unknown> =>
  ({ step, cons: 0, mandatory: 0, allAnswered: 0, partly: 0, nobody: 0, notCounted: 0, consask: 0, duty: '', ...over });
const done = (step: string, consask = 0, extra = 0): Record<string, unknown> => cell(step, { cons: 1 + extra, mandatory: 1, allAnswered: 1 + extra, consask, duty: 'answered' });
const duty = (step: string, word: string, consask = 0): Record<string, unknown> => cell(step, { duty: word, consask });

const answer = (consultant: string, over: Readonly<Record<string, unknown>> = {}): Record<string, unknown> =>
  ({ consultant, model: consultant === 'codex' ? 'gpt-5.6-sol' : '', outcome: 'answered', reason: '', sinceUtc: '', resetUtc: '', tokensIn: 41_000, tokensOut: 2_300, advice: `The advice of ${consultant}.\nIts second line.`, ...over });

const GARDEN = { repoPath: '/w/garden', repo: 'garden', branch: 'feat/beds' };
const SHED = { repoPath: '/w/shed', repo: 'shed', branch: 'feat/common-db' };
const call = (id: string, over: Readonly<Record<string, unknown>>): Record<string, unknown> => ({
  id, tool: 'cons', step: 'code', mandatory: false, sessionId: 's', ...GARDEN, callerKind: 'claude', callerModel: '', startedUtc: '2026-12-30T12:20:00Z', endedUtc: '2026-12-30T12:22:00Z',
  problem: 'Would a person understand this drawing?\nIt has two tables.', outcome: 'solved', outcomeBy: 'caller', consultationId: `group-${id}`, kind: 'stuck', plan: '', epics: '', turn: 1,
  consultants: [answer('codex'), answer('antigravity', { costUsd: 0.12 })], ...over,
});

export const NOW_UTC = '2026-12-30T16:00:00Z';

export const WIRE = {
  steps: [
    cell('before_plan', { cons: 12, mandatory: 12, allAnswered: 10, partly: 1, nobody: 1, consask: 3 }),
    cell('after_plan', { cons: 13, mandatory: 12, allAnswered: 13, consask: 2 }),
    cell('gate_architecture', { cons: 7, mandatory: 7, allAnswered: 6, partly: 1, consask: 4 }),
    cell('gate_design', { cons: 9, mandatory: 9, allAnswered: 8, partly: 1, consask: 6 }),
    cell('gate_manual', { cons: 3, mandatory: 3, allAnswered: 3, consask: 1 }),
    cell('code', { cons: 5, allAnswered: 4, partly: 1, consask: 21 }),
    cell('tests', { cons: 1, allAnswered: 1, consask: 2 }),
    cell('other', { cons: 2, allAnswered: 2, consask: 14 }),
    cell('before_version', { cons: 6, allAnswered: 6, consask: 9 }),
  ],
  works: [
    { key: 'a1', ...GARDEN, newestUtc: NOW_UTC, cells: [done('before_plan', 1), done('after_plan'), done('gate_architecture', 2), cell('gate_design', { cons: 1, mandatory: 1, partly: 1, consask: 2, duty: 'partly' }), duty('gate_manual', 'not_yet'), cell('code', { cons: 1, allAnswered: 1, consask: 4 }), duty('tests', 'not_yet')] },
    { key: 'a2', repoPath: '/w/garden', repo: 'garden', branch: 'fix/watering', newestUtc: NOW_UTC, cells: [cell('before_plan', { cons: 1, mandatory: 1, nobody: 1, duty: 'not_answered' }), done('after_plan'), duty('gate_architecture', 'not_needed'), duty('gate_design', 'not_needed'), duty('gate_manual', 'not_needed'), duty('code', '', 3), duty('tests', '', 1)] },
    { key: 'a3', ...SHED, newestUtc: NOW_UTC, cells: [done('before_plan', 2), done('after_plan', 1, 1), done('gate_architecture', 1), done('gate_design', 1), done('gate_manual'), cell('code', { cons: 2, allAnswered: 2, consask: 6 }), cell('tests', { cons: 1, allAnswered: 1 })] },
    { key: 'a4', repoPath: '/w/garden', repo: 'garden', branch: 'fix/stale-save', newestUtc: NOW_UTC, cells: [done('before_plan'), done('after_plan'), duty('gate_architecture', 'not_needed'), duty('gate_design', 'not_needed'), duty('gate_manual', 'not_needed'), duty('code', '', 1)] },
  ],
  worksTotal: 12,
  consultants: [
    { consultant: 'codex', model: '', asked: 120, answered: 116, refused: 3, refusedWhy: [{ why: 'quota', count: 3 }], failed: 1, failedWhy: [{ why: 'time limit', count: 1 }], checks: 480, checksFailed: 9 },
    { consultant: 'antigravity', model: '', asked: 120, answered: 113, refused: 5, refusedWhy: [{ why: 'sign-in', count: 4 }, { why: 'disabled', count: 1 }], failed: 2, failedWhy: [{ why: 'time limit', count: 2 }] },
  ],
  calls: [
    call('c1', { startedUtc: '2026-12-30T14:31:00Z', outcome: '', outcomeBy: '', problem: 'The same test is red after two fixes' }),
    call('c2', { step: 'gate_design', mandatory: true, consultants: [answer('codex', { outcome: 'refused', reason: 'quota', sinceUtc: '2026-12-30T11:05:00Z', advice: '', tokensIn: undefined, tokensOut: undefined }), answer('antigravity')] }),
    call('c3', { tool: 'consask', consultationId: '', outcome: '', outcomeBy: '', startedUtc: '2026-12-30T10:58:00Z', problem: 'Is an empty bed a row of its own?' }),
    call('c4', { step: 'before_plan', mandatory: true, branch: 'fix/watering', outcome: '', consultants: [answer('codex', { outcome: 'timed_out', advice: '' }), answer('antigravity', { outcome: 'refused', reason: 'sign-in', advice: '' })] }),
    call('c5', { ...SHED, step: 'before_version', startedUtc: '2026-12-26T10:30:00Z', consultants: [answer('codex')] }),
  ],
  callsTotal: 120,
};
