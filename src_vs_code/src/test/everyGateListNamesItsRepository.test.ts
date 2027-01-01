import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { gateLogHtml } from '../gateLog';
import { type GatesRead, gatesBody, readGates, sidesOf } from '../gatesList';
import { GateSides, type OtherRow, type SideCall } from '../gateSides';
import { DomDocument } from './pageDom';

/**
 * The three lists of the sidebar and the log (issue #1264). A worktree's folder does not say which repository it is, so the person goes to the wrong project; and a round that is in no list is never answered.
 */

const script = (letter: string): string => `sha256-${letter.repeat(43)}=`;
const file = (gate: string, over: object = {}): object => ({
  fileId: `abc.${gate}-1`, gate, repo: '/work/wt-plants', repoName: 'garden', branch: 'feat/plants', title: `The ${gate} one`, created: '2026-12-30T10:00:00Z', state: 'waiting', path: '/data/x', sha256: 'a'.repeat(64),
  pageScriptHash: script('A'), frameScriptHash: script('B'), cards: [], recommended: 'v1', ...over,
});
const round = (n: number, over: object = {}, part: object = {}): object =>
  file('manual', { fileId: `abc-m1.manual-${n}`, pageScriptHash: '', frameScriptHash: '', manual: { record: 'abc-m1', kind: 'before', round: n, tests: 2, ...part }, ...over });
const listing = (files: object[], features: object[] = []): GatesRead => readGates(0, JSON.stringify({ files, manualFeatures: features }));

test('each list names the repository and keeps the folder in a tooltip; a file of an older server has only the folder', () => {
  const read = listing([file('design'), file('architecture', { repoName: '<b>x' }), round(3, {}, { kind: 'after', version: '2.4.0' }), file('design', { fileId: 'old.design-1', repoName: undefined, title: 'Old' })]);

  const place = (gate: 'design' | 'architecture' | 'manual'): (string | null)[][] => new DomDocument(gatesBody(read, gate)).querySelectorAll('.line b').map((one) => [one.textContent, one.getAttribute('title')]);
  assert.deepEqual(place('design'), [['garden · feat/plants', '/work/wt-plants'], ['wt-plants · feat/plants', '/work/wt-plants']]);
  assert.deepEqual(place('architecture'), [['<b>x · feat/plants', '/work/wt-plants']], 'the name is text, never markup');
  assert.deepEqual(place('manual'), [['garden · feat/plants', '/work/wt-plants']]);

  const row = new DomDocument(gatesBody(read, 'manual')).querySelector('.gate-file')!;
  assert.match(row.textContent, /After the release · 2\.4\.0\s*Round 3 · 2 tests · asked \d+ d ago/);
  assert.equal(row.querySelector('[data-command="openGate"]')!.getAttribute('data-id'), 'abc-m1.manual-3');

  const both = listing([round(3, { created: '2026-12-31T10:00:00Z' }, { kind: 'after', version: '2.4.0' }), round(1)]);
  assert.deepEqual(new DomDocument(gatesBody(both, 'manual')).querySelectorAll('[data-id]').map((one) => one.getAttribute('data-id')), ['abc-m1.manual-1', 'abc-m1.manual-3'], 'what holds a release stands first');
});

test('the checks for after a release are one quiet line, and the log has one row for a piece of work with its rounds', () => {
  const read = listing([
    round(1, { state: 'answered', decided: '2026-12-31T10:00:00Z' }, { answers: { passed: 1, failed: 1 } }), round(2, { state: 'replaced' }, { replaceReason: 'a wrong step' }),
    round(3, { state: 'answered', decided: '2026-12-31T12:00:00Z' }, { answers: { passed: 1 } }), round(4),
  ], [
    { record: 'abc-m2', repoName: 'garden', branch: 'feat/shop', created: '', later: ['The shop'], open: [] },
    { record: 'abc-m3', repoName: 'garden', branch: 'feat/given-up', created: '', later: [], open: ['Never seen'], closed: 'not needed', closedAt: '2026-12-29T10:00:00Z' },
  ]);

  assert.match(new DomDocument(gatesBody(read, 'manual')).querySelector('.gate-later')!.textContent, /^After a release: 1 test, nothing to do yetThe shop · garden · feat\/shop$/);
  assert.equal(new DomDocument(gatesBody(read, 'design')).querySelector('.gate-later'), null);
  const log = new DomDocument(gateLogHtml(read, []));
  assert.deepEqual(log.querySelectorAll('.unfold').map((one) => one.textContent), ['The manual one', 'Never seen']);
  assert.deepEqual(log.querySelectorAll('.offer').map((one) => one.textContent), [
    'Open Round 1 · Before the release · 1 passed, 1 failed', 'Open Round 2 · Before the release · Replaced by a newer round: a wrong step', 'Open Round 3 · Before the release · 1 passed']);
  const cells = log.querySelectorAll('td').map((one) => one.textContent);
  assert.equal(cells[2], '2 passed', 'the failed one passed in a later round');
  assert.match(cells.join('|'), /Closed by the agent, not tested: not needed\n· Never seen/);
});

test('the answers to a round of another side go to that side\'s own server through stdin, and its list shows them at once', async () => {
  const asked: { args: readonly string[]; input: string | undefined }[] = [];
  const side = { key: 'server:rose', label: 'rose', run: (args: readonly string[], call: SideCall) => {
    asked.push({ args, input: call.input });
    return Promise.resolve({ code: 0, output: args[0] === '--gates-json' ? JSON.stringify({ dataDir: '/d', files: [round(1)] }) : '{"sentence":"Recorded."}' });
  } };
  const sides = new GateSides([{ name: { key: 'server', label: 'Servers' }, onRequest: true, sides: () => Promise.resolve([side]) }], () => undefined);
  await sides.request();
  const held = (): OtherRow => sidesOf(sides.state())[0]!.rows[0] as OtherRow;

  const answer = await sides.manual(held(), ['--manual-tests-answer', '--file', 'abc-m1.manual-1', '--sha256', 'a'.repeat(64), '--in', '-'], 1000, 'the answers');

  assert.equal(answer.code, 0);
  assert.deepEqual(asked.at(-1), { args: ['--manual-tests-answer', '--claude-folder', '--file', 'abc-m1.manual-1', '--sha256', 'a'.repeat(64), '--in', '-'], input: 'the answers' });
  assert.equal(held().state, 'answered', 'a server is read only on a press, so the sent round must not go on waiting here');
});
