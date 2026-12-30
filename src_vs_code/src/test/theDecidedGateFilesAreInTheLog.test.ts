import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { gateLogHtml } from '../gateLog';
import { gatesBody, type GateRow, type SideGates } from '../gatesList';
import { DomDocument } from './pageDom';
import { runningDomPage } from './roundsLogPageHarness';

/**
 * Issue #1228: the sidebar holds only the gate files that wait for the person, and every other one is on the Gates tab of the Review rounds page. A miss hides a file that an agent waits at among old ones, or loses what
 * was decided: a file that is in neither place, or a side that nobody could read and nobody named.
 */

const CARDS = [
  { id: 'v1', name: 'Two lists', summary: 's', good: [], bad: [], effort: 'S', risk: 'Low' },
  { id: 'v2', name: 'One list', summary: 's', good: [], bad: [], effort: 'M', risk: 'High' },
];
const file = (title: string, more: Partial<GateRow>): GateRow => ({
  fileId: `${title}.design-1`, gate: 'design', repo: '/work/garden', branch: 'feat/plants', title, created: '2026-12-29T10:00:00Z', state: 'waiting', path: '/data/gate.html', sha256: 'a'.repeat(64),
  pageScriptHash: 'x', frameScriptHash: 'x', cards: CARDS, recommended: 'v1', ...more,
});

test('a decided file is in the log with what was chosen and what else was offered, and not in the sidebar; an unread side is named in both', () => {
  const garden = { key: 'wsl:Garden', label: 'WSL: Garden' };
  const own = { kind: 'rows', rows: [file('Waits', {}), file('Picked', { state: 'picking' }), file('Mine', { state: 'chosen', chosen: 'v2', by: 'person', note: 'mind <the> gap', decided: '2026-12-30T12:05:00Z' })] } as const;
  const sides: SideGates[] = [
    { side: garden, rows: [file('Theirs', { side: garden, state: 'chosen', chosen: 'v1', by: 'models', decided: '2026-12-30T12:06:00Z' }), file('Redrawn', { side: garden, state: 'redraw', chosen: 'neither', by: 'person' })] },
    { side: { key: 'wsl:Hung', label: 'WSL: Hung' }, rows: [], unread: 'it did not answer in 15 seconds' },
  ];

  const sidebar = new DomDocument(gatesBody(own, 'design', sides));
  assert.deepEqual(sidebar.querySelectorAll('.gate-file .subject').map((one) => one.textContent), ['Waits']);
  assert.match(sidebar.querySelector('.gate-side')!.textContent, /^WSL: Hung was not read/);

  const page = runningDomPage();
  const body = page.element('gates-body');
  page.message({ type: 'gates', html: gateLogHtml(own, sides) });
  assert.deepEqual(body.querySelectorAll('.unfold').map((one) => one.textContent), ['Theirs', 'Mine', 'Picked', 'Redrawn'], 'newest first, and not the one that waits');
  assert.match(body.textContent, /WSL: Garden · garden · feat\/plants\s*Variant 1 · Two lists\s*Models/);
  assert.match(body.textContent, /Variant 2 · One list\s*You/);
  assert.match(body.textContent, /WSL: Hung was not read: it did not answer in 15 seconds\./);

  const mine = body.querySelectorAll('.unfold')[1]!;
  const under = (key: string) => body.querySelectorAll('[data-unfolded]').find((one) => one.getAttribute('data-unfolded') === key)!;
  assert.equal(under('Mine.design-1').hidden, true);
  page.document.dispatch('click', mine);
  assert.equal(under('Mine.design-1').hidden, false);
  assert.match(under('Mine.design-1').textContent, /^Variant 1 · Two lists · Effort: S · Risk: Low · Recommended✓ Variant 2 · One list · Effort: M · Risk: HighNote: mind <the> gap$/);
  mine.focus();
  page.message({ type: 'gates', html: gateLogHtml(own, sides) });
  assert.equal(under('Mine.design-1').hidden, false, 'a new listing folds nothing');
  assert.equal(page.document.activeElement, body.querySelectorAll('.unfold')[1], 'and leaves the keyboard where it was');

  page.document.dispatch('click', body.querySelector('[data-command="openGate"]')!);
  assert.equal(page.sent.at(-1)!['id'], 'wsl:Garden/Theirs.design-1');
});
