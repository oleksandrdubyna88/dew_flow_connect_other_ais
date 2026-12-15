import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Plugin } from 'esbuild';

import { pageBundle, pageRow, runPage, type PageRun } from './runPage';

/**
 * The facet chips and the harness, RUN (v2 epoch 4 E4 s1 t3). The page is `pages/demo.ts`, bundled and minified as `npm run bundle` bundles it and run against a DOM: the
 * chips are pressed, the kit's DataTable below them shows the rows that pass, and the text search works with them. Nothing here reads the page's source.
 *
 * <p>HOW THE FILTER LINE WAS CHECKED. The page gives its table the filtered rows in one place, `table.setRows(ROWS.filter(keep))`. The last test builds the page again with
 * that call's argument replaced by the whole list (a plugin of this file, in memory, nothing written) and requires the SAME scenario to fail on it. The scenario passing
 * on the real bundle and failing on that one is what shows the chips' predicate is what filters the table — and it is run again on every `npm test`, not once by hand.</p>
 */

/** The names of the rows a person sees: the table's data rows, not the ones the search hides and not its empty-state row. */
const names = (page: PageRun): string[] => page.all('tr')
  .filter((row) => !row.hidden && !row.className.includes('kit-table__empty') && row.querySelectorAll('td').length > 0)
  .map((row) => row.querySelectorAll('td')[0]?.textContent ?? '');
const chip = (page: PageRun, group: string, value: string) => page.one(`button[data-kit-group="${group}"][data-kit-value="${value}"]`);
const chipText = (page: PageRun, group: string, value: string): string => chip(page, group, value).textContent;

/** The scenario every page build must pass: it is run on the real bundle and again on the planted defect. */
function scenario(page: PageRun): void {
  const all = ['gate plan', 'gate code', 'review security', 'review tests', 'both lists', 'document gate'];
  assert.deepEqual([...names(page)].sort(), [...all].sort(), 'the table does not start with every row');
  assert.deepEqual(['gates', 'review', 'documents'].map((value) => chipText(page, 'facet', value)), ['gates 3', 'review 3', 'documents 1']);
  assert.equal(chipText(page, 'state', 'overridden'), 'overridden 2');

  // one chip filters
  page.click(chip(page, 'facet', 'gates'));
  assert.deepEqual([...names(page)].sort(), ['both lists', 'gate code', 'gate plan']);
  assert.equal(chip(page, 'facet', 'gates').getAttribute('aria-pressed'), 'true');
  // a chip's count ignores its OWN group's pressed chips (pressing gates does not turn the review chip into "gates AND review"), and follows the other groups
  assert.deepEqual(['gates', 'review', 'documents'].map((value) => chipText(page, 'facet', value)), ['gates 3', 'review 3', 'documents 1']);
  assert.equal(chipText(page, 'state', 'overridden'), 'overridden 1');

  // OR inside a group: gates OR review; the row that has both is shown once
  page.click(chip(page, 'facet', 'review'));
  assert.deepEqual([...names(page)].sort(), ['both lists', 'gate code', 'gate plan', 'review security', 'review tests']);

  // AND between groups: (gates OR review) AND overridden
  page.click(chip(page, 'state', 'overridden'));
  assert.deepEqual([...names(page)].sort(), ['gate code', 'review tests']);
  // the other group's chips count what would be shown if they were added: documents has no overridden row
  assert.equal(chipText(page, 'facet', 'documents'), 'documents 0');
  assert.equal(chipText(page, 'state', 'overridden'), 'overridden 2');

  // the text search of the table works with the chips
  page.type(page.one('input'), 'gate');
  assert.deepEqual(names(page), ['gate code']);
  page.type(page.one('input'), '');

  // releasing a chip widens the result again
  page.click(chip(page, 'state', 'overridden'));
  assert.equal(chip(page, 'state', 'overridden').getAttribute('aria-pressed'), 'false');
  page.click(chip(page, 'facet', 'gates'));
  assert.deepEqual([...names(page)].sort(), ['both lists', 'review security', 'review tests']);
  page.click(chip(page, 'facet', 'review'));
  assert.deepEqual([...names(page)].sort(), [...all].sort(), 'releasing every chip does not show every row');
}

test('the demo page, as bundled and minified: the chips filter the kit table, OR inside a group and AND between groups, and the search works with them', async () => {
  scenario(await runPage('demo'));
});

test('a page that has no row in bundle-entries.json is a failure that names the rows there are', async () => {
  await assert.rejects(() => runPage('no-such-page'), /no row page-no-such-page; the page rows are page-demo/);
});

test('the harness: the page said ready once, kept nothing, took no editor API, and a message from the host reaches its listener; a missing button is named', async () => {
  const page = await runPage('demo');

  assert.deepEqual(page.posted, [{ type: 'ready' }]);
  assert.deepEqual(page.states, [], 'a page keeps nothing it was not asked to keep (and never calls acquireVsCodeApi: the harness throws if it does)');
  assert.equal(page.listening(), 0, 'the demo page asked to hear the host, which it has no use for');
  assert.throws(() => page.button('nope'), /0 buttons say "nope"; the buttons say: "gates 3"/);
  assert.throws(() => page.one('.no-such-class'), /0 elements match/);
  page.deliver({ type: 'anything' });
});

test('the page bundle row has a byte budget, builds inside it as a browser bundle, and is not under dist/pages (which holds the pages that ship)', () => {
  const row = pageRow('demo');

  assert.ok(typeof row.budgetBytes === 'number' && row.budgetBytes > 0, 'the page row has no byte budget');
  assert.equal(row.out, 'dist/test-pages/demo.js');
  assert.deepEqual(row.options, { platform: 'browser', format: 'iife', external: [] });
});

test('the bundle is the minified bundle: it holds no source text of the page and fits its budget', async () => {
  const script = await pageBundle('demo');

  assert.ok(script.length <= (pageRow('demo').budgetBytes ?? 0), `${script.length} bytes is over the budget`);
  assert.ok(!script.includes('Search the demo prompts\n'), 'the bundle looks unminified');
  assert.ok(script.split('\n').length < 20, 'the bundle has many lines: it is not minified');
});

/** Replaces the one place the demo gives its table the filtered rows by the whole list: the page's filter line, taken out. */
const withoutTheFilterLine: Plugin = {
  name: 'without-the-filter-line',
  setup(b) {
    b.onLoad({ filter: /pages[/\\]demo\.ts$/ }, async (args) => {
      const { readFileSync } = await import('node:fs');
      const source = readFileSync(args.path, 'utf8');
      const changed = source.replace('table.setRows(ROWS.filter(keep));', 'table.setRows(ROWS);');
      assert.notEqual(changed, source, 'the filter line is not where this test expects it: update the test with the page');

      return { contents: changed, loader: 'ts', resolveDir: process.cwd() + '/pages' };
    });
  },
};

test('the test is not vacuous: with the filter line taken out of the page, the same scenario fails', async () => {
  const planted = await runPage('demo', { plugins: [withoutTheFilterLine] });

  assert.throws(() => scenario(planted), assert.AssertionError, 'the scenario passed on a page whose chips filter nothing');
});
