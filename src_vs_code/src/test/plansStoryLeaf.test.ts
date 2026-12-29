import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import type { DomElement } from './pageDom';
import { runPage, type PageRun } from './runPage';

/**
 * The Plans page when a story is the last level of a plan (issue #1161): the server writes a story as an item of work — kind, complexity, dod, its own events — with no `counts`
 * and no item below it, and its epic counts it once. The page is `pages/plans.ts` as it SHIPS (bundled and minified, run by `runPage.ts`), fed a small tree in the shape the
 * server of this branch writes (`PlanTreeJson.WriteItem`): a feature, an epoch, an epic and two stories, one done.
 */

const totals = (rounds: number): Record<string, unknown> => ({
  gates: rounds, rounds, cons: 0, consask: 0, roleJobs: { count: 0, succeeded: 0 }, firstUtc: '', wallSeconds: 0, wallPartial: false,
  sizeIn: { known: false, tokens: null, partial: false }, sizeOut: { known: false, tokens: null, partial: false }, partial: false,
});

const parent = (path: string, up: string, level: string, title: string, done: number, total: number): Record<string, unknown> => ({
  path, parent: up, level, folder: path.split('/').at(-1) ?? '', title, loaded: true, status: done === total ? 'done' : 'in-progress',
  counts: { done, inProgress: total - done, open: 0, total, notGated: 0 }, errors: [], notes: [], report: totals(0), rollup: totals(7),
});

const story = (path: string, title: string, status: string, dod: string): Record<string, unknown> => ({
  path, parent: 'epoch-1/e1-core', level: 'story', folder: path.split('/').at(-1) ?? '', title, loaded: true, kind: 'code', complexity: 4, security: null, dependsOn: [],
  dod: [{ id: 'd1', item: dod }], declaredStatus: '', status, statusReason: '', statusMismatch: false, notGated: false, notReviewed: false, gateOutcome: '', greenBy: '',
  errors: [], notes: [], report: totals(2), rollup: totals(2),
});

const TREE = {
  featureDir: 'plan', valid: true, truncated: false, errors: [], notes: [],
  items: [
    parent('', '', 'feature', 'Demo', 0, 1),
    parent('epoch-1', '', 'epoch', 'Foundation', 0, 1),
    parent('epoch-1/e1-core', 'epoch-1', 'epic', 'Core', 1, 2),
    story('epoch-1/e1-core/s1-first', 'First story', 'done', 'the first part is proved by a test'),
    story('epoch-1/e1-core/s2-second', 'Second story', 'in-progress', 'the second part is proved by a test'),
  ],
};

const rowsOf = (page: PageRun): DomElement[] => page.all('tr').filter((row) => row.getAttribute('data-kit-row') !== null);
const cellOf = (row: DomElement, at: number): string => row.querySelectorAll('td')[at]?.textContent ?? '';
const rowOf = (page: PageRun, path: string): DomElement => {
  const found = rowsOf(page).find((row) => row.querySelectorAll('button').some((one) => one.getAttribute('data-coai-key') === `item:${path}`));
  assert.ok(found !== undefined, `no row for ${path}`);

  return found;
};

test('a story is the leaf of the plan tree: its row shows its complexity and no progress, its epic counts it once, and its report shows its own numbers and its dod', async () => {
  const page = await runPage('plans');
  page.deliver({ type: 'plans', plans: [{ path: '/work/plan', label: 'plan', kept: false }], cuts: [], selected: '/work/plan' });
  page.deliver({ type: 'tree', folder: '/work/plan', tree: TREE });

  const first = rowOf(page, 'epoch-1/e1-core/s1-first');
  assert.equal(cellOf(first, 2), '—', 'a story has no progress of its own and says so with the dash');
  assert.equal(cellOf(first, 3), '4', 'a story shows its complexity');
  assert.equal(cellOf(rowOf(page, 'epoch-1/e1-core'), 2), '1 of 2', 'the epic counts each story once');
  assert.equal(page.all('button[data-coai-key]').filter((one) => one.getAttribute('data-coai-key') === 'fold:epoch-1/e1-core/s1-first').length, 0, 'a story has nothing below it to fold');

  page.click(page.one('button[data-coai-key="item:epoch-1/e1-core/s1-first"]'));
  const report = page.one('section.coai-report');
  const text = report.textContent;
  assert.ok(text.includes('d1: the first part is proved by a test'), `the report of a story shows its dod: ${text.slice(0, 300)}`);
  assert.ok(report.querySelectorAll('h3').some((one) => one.textContent === 'Numbers'), 'the numbers of a story are its own, not those of everything below it');
  assert.ok(text.includes('Rounds2'), `the report of a story shows its own events: ${text.slice(0, 300)}`);
});
