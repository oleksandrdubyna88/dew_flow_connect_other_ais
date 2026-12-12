// The same object as fixtures/band.json, as code: a test file of the mod cannot import a .json file, and the plain Node test
// (tests/fixtures.test.mjs) holds the two equal, so neither can drift.
export const BAND = {
  phrases: [
    { id: 'phrase-1', text: 'Check the diff first,\n\tthen run the tests.\nNo shortcuts.' },
    { id: 'phrase-2', text: 'Short one' },
  ],
  consultations: [
    { id: 'cons-1', kind: 'cons', status: 'asking', repo: '/work/alpha', branch: 'feat/x', vendor: 'codex', model: 'gpt-x', startedUtc: '2026-12-03T10:00:00Z', updatedUtc: '2026-12-03T10:01:00Z' },
    { id: 'ask-1', kind: 'consask', status: 'consulting', repo: '/work/beta', branch: 'main', vendor: 'agy', model: 'gem-y', startedUtc: '2026-12-03T10:00:00Z', updatedUtc: '2026-12-03T10:01:00Z' },
  ],
  failures: [
    { utc: '2026-12-03T09:00:00Z', code: 'E_DISK', source: 'server', title: 'Disk is full', detail: 'no space left', cure: 'free some space' },
    { utc: '2026-12-03T09:30:00Z', code: 'E_TERM', source: 'server', title: 'Bad \u001b[31mred\u001b[0m title\nwith a second line \u001b]0;owned\u0007and an osc', detail: '', cure: '' },
  ],
}
