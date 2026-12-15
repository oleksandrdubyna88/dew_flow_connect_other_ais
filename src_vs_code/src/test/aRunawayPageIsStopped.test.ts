import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { performance } from 'node:perf_hooks';

import { behaviour, runPage, without, type PageRun } from './runPage';

/**
 * The bounds of the page harness (`runPage.ts`), proved to trip. A page runs in the test's own process, so a page that loops does not end: no timeout of the test runner can
 * stop a loop that never gives the event loop back, and a loop that allocates takes the machine's memory (2026-12-05: a planted page of `plansPage.test.ts` and the assertion
 * that caught it grew to 13.5 GB, twice, and the out-of-memory killer took WSL down). So every step of a page, and every scenario that `behaviour` runs, has a ceiling of time
 * that THROWS, and a planted defect whose scenario runs into that ceiling counts as caught.
 *
 * <p>The loops here are long but finite (3 s), so this file also ends on a harness without the bounds: there each test fails, and that failure is the red observation.</p>
 */

const LOOP_MS = 3_000;
const BOUND_MS = 200;
const QUICK_MS = 2_000;
/** Turns of a page loop that run longer than {@link BOUND_MS} by themselves: the page's context has no monotonic clock, so a wall clock that jumps forward cannot end the loop early. */
const MIN_TURNS = 1_000_000_000;

/** A page script that loops for `LOOP_MS` when `where` runs it. */
const loopingScript = (where: 'start' | 'message'): string => {
  const loop = `const start = Date.now(); let turns = 0; while (turns < ${MIN_TURNS} || Date.now() - start < ${LOOP_MS}) { turns += 1; /* a page that does not end */ }`;

  return where === 'start' ? loop : `window.coaiEmbedded = { demo: { mount: (root, connection) => { connection.onMessage(() => { ${loop} }); } } };`;
};

test('a page whose start runs past the step bound is stopped, and the failure names the bound', async () => {
  const began = performance.now();

  await assert.rejects(() => runPage('demo', { script: loopingScript('start'), stepMs: BOUND_MS }), /starting the page ran longer than 200 ms/);
  assert.ok(performance.now() - began < QUICK_MS + LOOP_MS / 2, 'the start was not stopped at its bound');
});

test('a message the page loops on is stopped at the step bound, and the failure names the step and the bound', async () => {
  const page = await runPage('demo', { script: loopingScript('message'), stepMs: BOUND_MS });
  const began = performance.now();

  assert.throws(() => page.deliver({ type: 'any' }), /delivering a message to the page ran longer than 200 ms/);
  assert.ok(performance.now() - began < QUICK_MS, 'the step was not stopped at its bound');
});

/** The rows the demo page shows (its table's data rows). */
const rowCount = (page: PageRun): number => page.all('tr').filter((row) => !row.hidden && row.querySelectorAll('td').length > 0 && !row.className.includes('kit-table__empty')).length;

test('a planted defect whose scenario runs past the scenario bound counts as caught, and the result says the bound stopped it', async () => {
  const said: string[] = [];
  const scenario = (page: PageRun): void => {
    page.click(page.one('button[data-kit-group="facet"][data-kit-value="gates"]'));
    // Waits for the filtered rows: the real page has them at once, the planted one never does (a scenario that waits on the page is how a test loops).
    const start = performance.now();
    while (rowCount(page) !== 3 && performance.now() - start < LOOP_MS) { /* waiting */ }
  };
  const began = performance.now();

  await behaviour({ diagnostic: (line) => { said.push(line); } }, 'demo', 'the filter line', without(/pages[/\\]demo\.ts$/, 'table.setRows(ROWS.filter(keep));', 'table.setRows(ROWS);'), scenario, { scenarioMs: BOUND_MS });

  assert.equal(said.length, 1);
  assert.match(said[0] ?? '', /^without the filter line the test saw: the scenario on the page without the filter line ran longer than 200 ms/);
  assert.ok(performance.now() - began < QUICK_MS + LOOP_MS, 'the planted scenario was not stopped at its bound');
});

test('the bound does not catch what it should not: a scenario that passes on the planted page still fails the test', async () => {
  await assert.rejects(
    () => behaviour({ diagnostic: () => undefined }, 'demo', 'the filter line', without(/pages[/\\]demo\.ts$/, 'table.setRows(ROWS.filter(keep));', 'table.setRows(ROWS);'), () => undefined),
    /the scenario passed on a page without the filter line: it does not test it/,
  );
});
