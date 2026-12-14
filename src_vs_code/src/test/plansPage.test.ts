import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';

import type { DomElement } from './pageDom';
import { behaviour, runPage, without, type PageRun } from './runPage';

/**
 * The Plans page, as it SHIPS (v2 epoch 4 E5 s2 t4): `pages/plans.ts` bundled and minified by its row of `scripts/bundle-entries.json`, run through the harness of E4 (`runPage.ts`) against
 * RECORDED answers of the real `coai-mcp --plan-tree`. The tests click, press keys, deliver the host's messages and read what a person would read; none reads the page's source.
 *
 * <p><b>The recorded answers</b> are made by ONE command each, run at the top of the repository (the data folder is an empty one, so no event of the machine is in them):
 * <br><code>COAI_DATA_DIR=&lt;an empty folder&gt; coai-mcp --plan-tree v2 --json &gt; src_vs_code/src/test/fixtures/plan-tree-v2.json</code>
 * <br><code>COAI_DATA_DIR=&lt;an empty folder&gt; coai-mcp --plan-tree src_vs_code/src/test/fixtures/plan-broken-source --json &gt; src_vs_code/src/test/fixtures/plan-tree-broken.json</code>
 * <br>`ThePlansEpicAcceptanceTests` (src_mcp) runs the real binary and holds the shape of the first one to the live answer.</p>
 *
 * <p><b>WHAT EACH TEST SAW WITHOUT ITS BEHAVIOUR (d6).</b> A behaviour test is a SCENARIO run twice: on the real bundle, which must pass, and on the same page built again with the
 * one line of that behaviour taken out in memory (a plugin of this file; nothing is written), which must FAIL. The failure is written into the result as a diagnostic, "without X the test
 * saw: ...", so the result of a run says what each check sees when its behaviour is gone.</p>
 */

const FIXTURES = join(process.cwd(), 'src', 'test', 'fixtures');
const load = (name: string): Tree => JSON.parse(readFileSync(join(FIXTURES, name), 'utf8')) as Tree;

interface Totals { [key: string]: unknown }
interface Item { path: string; parent: string; level: string; title: string; status: string; counts?: { done: number; total: number }; errors: { code: string; message: string }[]; rollup: Totals; report: Totals; [key: string]: unknown }
interface Tree { featureDir: string; valid: boolean; items: Item[]; [key: string]: unknown }

const clone = <T>(value: T): T => JSON.parse(JSON.stringify(value)) as T;
const V2 = '/work/v2';

const rowsOf = (page: PageRun): DomElement[] => page.all('tr').filter((row) => row.getAttribute('data-kit-row') !== null);
const cellOf = (row: DomElement, at: number): string => row.querySelectorAll('td')[at]?.textContent ?? '';
const titleOf = (row: DomElement): string => row.querySelectorAll('button').find((one) => (one.getAttribute('data-coai-key') ?? '').startsWith('item:'))?.textContent ?? '';
const foldOf = (page: PageRun, path: string): DomElement => page.one(`button[data-coai-key="fold:${path}"]`);
const itemButton = (page: PageRun, path: string): DomElement => page.one(`button[data-coai-key="item:${path}"]`);
/** The key of the button that has the focus, only while that button is IN the page: a button the page drew over keeps its key, but a person's focus is not on it any more. */
const focusKey = (page: PageRun): string | null => {
  const focused = page.document.activeElement;

  return focused !== null && page.all('button[data-coai-key]').includes(focused) ? focused.getAttribute('data-coai-key') : null;
};
const chip = (page: PageRun, group: string, value: string): DomElement => page.one(`button[data-kit-group="${group}"][data-kit-value="${value}"]`);
const snapshot = (page: PageRun): string[] => rowsOf(page).map((row) => row.querySelectorAll('td').map((one) => one.textContent).join(' | '));

const show = (page: PageRun, tree: Tree, plans = [{ path: V2, label: 'v2', kept: false }], cuts: { kind: string; limit: number }[] = []): void => {
  page.deliver({ type: 'plans', plans, cuts, selected: plans[0]?.path ?? '' });
  page.deliver({ type: 'tree', folder: plans[0]?.path ?? '', tree });
};

/** The rows a person sees at first: the feature, its epochs, and everything under the first epoch that is not done. */
const firstRows = (tree: Tree): Item[] => {
  const open = tree.items.find((one) => one.level === 'epoch' && one.status !== 'done');

  return tree.items.filter((one) => one.level === 'feature' || one.level === 'epoch' || (open !== undefined && one.path.startsWith(`${open.path}/`)));
};

test('the page says ready once, keeps nothing before anything happened, and shows no table body of its own before the host answers', async () => {
  const page = await runPage('plans');

  assert.deepEqual(page.posted, [{ type: 'ready' }]);
  assert.deepEqual(page.states, [], 'the page kept something before the person did anything');
  assert.equal(rowsOf(page).length, 0);
  assert.ok(page.button('Open a plan by path'));
  assert.equal(page.text().includes('No plan was found'), false, 'the page says there is no plan before the host said which plans there are');
  page.deliver({ type: 'plans', plans: [], cuts: [], selected: '' });
  assert.equal(page.text().includes('No plan was found in the open folders.'), true, 'an answer with no plan is not said');
});

test('the recorded answer for v2: the rows, the status marks, the progress of an epoch, the complexity and the security mark', async (t) => {
  const tree = load('plan-tree-v2.json');
  const page = await runPage('plans');
  show(page, tree);

  const expected = firstRows(tree);
  const rows = rowsOf(page);
  assert.equal(rows.length, expected.length, 'the rows at first are the feature, its epochs and the first epoch that is not done, opened');
  assert.deepEqual(rows.map(titleOf), expected.map((one) => one.title.length > 0 ? one.title : one['folder'] as string));

  const feature = expected[0] as Item;
  assert.equal(cellOf(rows[0] as DomElement, 2), `${feature.counts?.done} of ${feature.counts?.total}`);
  const epochs = expected.filter((one) => one.level === 'epoch');
  assert.equal(epochs.length, 5);
  const fourth = rows.find((row) => titleOf(row) === (epochs[3] as Item).title) as DomElement;
  assert.equal(cellOf(fourth, 2), `${epochs[3]?.counts?.done} of ${epochs[3]?.counts?.total}`, 'the progress of an epoch is its done of its total');
  assert.match(cellOf(fourth, 1), /in progress/);
  const epic = expected.find((one) => one.level === 'epic' && one.counts !== undefined) as Item;
  const epicRow = rows.find((row) => row.querySelectorAll('button').some((one) => one.getAttribute('data-coai-key') === `item:${epic.path}`)) as DomElement;
  assert.equal(cellOf(epicRow, 2), `${epic.counts?.done} of ${epic.counts?.total}`, 'the progress of an epic is its done of its total');
  assert.deepEqual([rows[0], fourth, epicRow].map((row) => row?.querySelectorAll('td')[0]?.className), ['kit-table__cell coai-plans__level-0', 'kit-table__cell coai-plans__level-1', 'kit-table__cell coai-plans__level-2'], 'a row is not indented by its level');
  assert.equal(page.all('.kit-mark--info').length > 0, true, 'a status has no kit mark');
  assert.ok(page.all('.kit-mark__word').some((one) => one.textContent === 'open'));

  const task = expected.find((one) => one.level === 'task' && one['complexity'] !== undefined) as Item;
  const taskRow = rows.find((row) => row.querySelectorAll('button').some((one) => one.getAttribute('data-coai-key') === `item:${task.path}`)) as DomElement;
  assert.equal(cellOf(taskRow, 3), String(task['complexity']));
  assert.equal(cellOf(taskRow, 2), '—', 'a task has no progress and says so with the dash');

  // The open epoch of the recording has no security task, so one is marked in a copy: an assertion on a task that is not there would see nothing.
  const flagged = clone(tree);
  const tasks = firstRows(flagged).filter((one) => one.level === 'task');
  const [secure, plain] = [tasks[0] as Item, tasks[1] as Item];
  secure['security'] = true;
  plain['security'] = false;
  const rowOfItem = (page: PageRun, path: string): DomElement => rowsOf(page).find((row) => row.querySelectorAll('button').some((one) => one.getAttribute('data-coai-key') === `item:${path}`)) as DomElement;
  const marked = (page: PageRun): void => {
    show(page, flagged);
    assert.equal(cellOf(rowOfItem(page, secure.path), 4), '⚠security', 'a security task has no mark');
    assert.notEqual(cellOf(rowOfItem(page, plain.path), 4), '⚠security', 'a task that is not a security task has the mark');
  };
  await behaviour(t, 'plans', 'the security mark', without(/pages[/\\]plans\.ts$/, 'this.securityCell(cells[4], item);', ''), marked);
});

test('fold and unfold by the keyboard keep the focus on the button; a click folds too; the epochs start folded except the first that is not done', async (t) => {
  const tree = load('plan-tree-v2.json');
  const epochs = tree.items.filter((one) => one.level === 'epoch');
  const first = epochs[0] as Item;

  const scenario = (page: PageRun): void => {
    show(page, tree);
    assert.ok(foldOf(page, first.path).getAttribute('aria-label')?.startsWith('Fold '), 'the first epoch that is not done does not start open');
    assert.equal(page.all('button[data-coai-key]').filter((one) => (one.getAttribute('data-coai-key') ?? '') === `fold:${(epochs[1] as Item).path}`)[0]?.getAttribute('aria-expanded'), 'false', 'a later epoch does not start folded');
    const open = rowsOf(page).length;

    foldOf(page, first.path).focus();
    page.key(foldOf(page, first.path), 'Enter');
    assert.equal(rowsOf(page).length, 1 + epochs.length, 'Enter did not fold the epoch');
    assert.equal(focusKey(page), `fold:${first.path}`, 'the focus left the button after Enter');
    page.key(foldOf(page, first.path), ' ');
    assert.equal(rowsOf(page).length, open, 'Space did not unfold the epoch');
    assert.equal(focusKey(page), `fold:${first.path}`, 'the focus left the button after Space');
    page.click(foldOf(page, first.path));
    assert.equal(rowsOf(page).length, 1 + epochs.length, 'a click did not fold');
    page.key(foldOf(page, first.path), 'a');
    assert.equal(rowsOf(page).length, 1 + epochs.length, 'another key folded or unfolded');
  };
  await behaviour(t, 'plans', 'the fold', without(/pages[/\\]plans\.ts$/, 'if (!this.folded.delete(path)) {\n      this.folded.add(path);\n    }', ''), scenario);
});

test('the key press is the page\'s own and the browser\'s press of the button is stopped, so one key presses once; the focus comes back after the rows are drawn again', async (t) => {
  const tree = load('plan-tree-v2.json');
  const first = tree.items.find((one) => one.level === 'epoch') as Item;
  const scenario = (page: PageRun): void => {
    show(page, tree);
    const button = foldOf(page, first.path);
    button.focus();
    const space = page.key(button, ' ');
    assert.equal(space.defaultPrevented, true, 'the key was not taken: the browser would press the button a second time');
    assert.equal(focusKey(page), `fold:${first.path}`, 'the focus was lost when the rows were drawn again');
  };
  await behaviour(t, 'plans', 'the focus given back', without(/pages[/\\]plans\.ts$/, '(again as HTMLElement | undefined)?.focus();', ''), scenario);
  await behaviour(t, 'plans', 'the browser\'s own press stopped', without(/pages[/\\]plans\.ts$/, 'event.preventDefault();\n      this.act(key);', 'this.act(key);'), scenario);
});

test('a status chip with a level chip gives the rows that match both, folds ignored; releasing the chips gives the tree back', async (t) => {
  const tree = load('plan-tree-v2.json');
  const matching = tree.items.filter((one) => one.status === 'in-progress' && one.level === 'task');
  assert.ok(matching.length > 0, 'the recorded answer has no task in progress');
  const scenario = (page: PageRun): void => {
    show(page, tree);
    const start = snapshot(page);
    page.click(chip(page, 'status', 'in-progress'));
    page.click(chip(page, 'level', 'task'));
    assert.equal(rowsOf(page).length, matching.length, 'the rows are not the tasks that are in progress');
    assert.deepEqual(rowsOf(page).map((row) => cellOf(row, 1)), matching.map(() => 'ℹin progress'));
    assert.equal(page.all('button[data-coai-key]').filter((one) => (one.getAttribute('data-coai-key') ?? '').startsWith('fold:')).length, 0, 'a filtered list has fold buttons');
    page.click(chip(page, 'status', 'in-progress'));
    page.click(chip(page, 'level', 'task'));
    assert.deepEqual(snapshot(page), start, 'the tree did not come back');
  };
  await behaviour(t, 'plans', 'the chips filtering the table', without(/pages[/\\]plans\.ts$/, 'this.filter = Object.keys(this.chips.selected()).length === 0 ? undefined : keep;', 'this.filter = undefined;'), scenario);
});

test('a second answer that differs only in the status of one task changes that row and keeps the fold state and the focus; the same answer again draws nothing', async (t) => {
  const tree = load('plan-tree-v2.json');
  const epoch = tree.items.find((one) => one.level === 'epoch') as Item;
  const epic = tree.items.find((one) => one.level === 'epic' && one.parent === epoch.path) as Item;
  const task = tree.items.find((one) => one.level === 'task' && one.status === 'open' && one.path.startsWith(`${epoch.path}/`) && !one.path.startsWith(`${epic.path}/`)) as Item;
  const second = clone(tree);
  (second.items.find((one) => one.path === task.path) as Item).status = 'done';

  const scenario = (page: PageRun): void => {
    show(page, tree);
    page.click(foldOf(page, epic.path));
    const folded = rowsOf(page).length;
    foldOf(page, epic.path).focus();
    const before = snapshot(page);
    const one = rowsOf(page)[2] as DomElement;

    page.deliver({ type: 'tree', folder: V2, tree: clone(tree) });
    assert.equal(rowsOf(page)[2], one, 'the same answer was drawn again');

    page.deliver({ type: 'tree', folder: V2, tree: second });
    const after = snapshot(page);
    assert.equal(rowsOf(page).length, folded, 'the fold state was lost');
    assert.equal(focusKey(page), `fold:${epic.path}`, 'the focus was lost');
    const changed = after.map((line, at) => (line === before[at] ? -1 : at)).filter((at) => at >= 0);
    assert.equal(changed.length, 1, `${changed.length} rows changed, not one`);
    assert.match(after[changed[0] ?? 0] ?? '', /done/);
  };
  await behaviour(t, 'plans', 'the page drawing only an answer that changed', without(/pages[/\\]plans\.ts$/, 'if (text === this.treeText) {\n      return;\n    }', ''), scenario);
});

test('an answer for a plan that is no longer the one shown is dropped', async (t) => {
  const tree = load('plan-tree-v2.json');
  const two = [{ path: V2, label: 'v2', kept: false }, { path: '/work/other', label: 'other', kept: false }];
  const late = (page: PageRun): void => {
    show(page, tree, two);
    const before = snapshot(page);
    page.deliver({ type: 'tree', folder: '/work/other', tree: load('plan-tree-broken.json') });
    assert.deepEqual(snapshot(page), before, 'an answer for another plan was drawn');
  };
  await behaviour(t, 'plans', 'dropping an answer for another plan', without(/pages[/\\]plans\.ts$/, 'if (folder === this.selected) {\n      this.gotTree(tree);\n    }', 'this.gotTree(tree);'), late);

  const page = await runPage('plans');
  show(page, tree, two);
  page.click(page.button('other'));
  assert.deepEqual(page.posted.at(-1), { type: 'select', folder: '/work/other' });
});

test('an answer that says the search was cut shows the notice with the limit and the action "open a plan by path", which asks the host for the folder dialog', async (t) => {
  const tree = load('plan-tree-v2.json');
  const scenario = (page: PageRun): void => {
    show(page, tree, [{ path: V2, label: 'v2', kept: false }], [{ kind: 'depth', limit: 3 }, { kind: 'count', limit: 20 }]);
    const notice = page.one('.coai-page__failed');
    assert.equal(notice.hidden, false, 'the notice is hidden');
    assert.match(notice.textContent, /3 levels/);
    assert.match(notice.textContent, /20 plans/);
    page.click(page.button('Open a plan by path'));
    assert.deepEqual(page.posted.at(-1), { type: 'openByPath' });
  };
  await behaviour(t, 'plans', 'the cut being said with its limit', without(/pages[/\\]plans\.ts$/, '`The search for plans stopped at ${cut.limit} levels below the open folders; a plan deeper than that is not listed.`', "'The search stopped.'"), scenario);

  const clean = await runPage('plans');
  show(clean, tree);
  assert.equal(clean.one('.coai-page__failed').hidden, true, 'a search that met no limit says it did');
});

test('the plan chooser is shown when there is more than one plan, and not for one', async (t) => {
  const tree = load('plan-tree-v2.json');
  const single = (page: PageRun): void => {
    show(page, tree);
    assert.equal(page.all('button[aria-pressed]').filter((b) => b.textContent === 'v2').length, 0, 'a chooser for a single plan');
  };
  await behaviour(t, 'plans', 'no chooser for one plan', without(/pages[/\\]plans\.ts$/, 'if (this.plans.length < 2) {\n      return [];\n    }\n', ''), single);

  const many = await runPage('plans');
  show(many, tree, [{ path: V2, label: 'v2', kept: false }, { path: '/elsewhere/plan', label: '/elsewhere/plan', kept: true }]);
  assert.equal(many.button('v2').getAttribute('aria-pressed'), 'true');
  assert.equal(many.button('/elsewhere/plan').getAttribute('aria-pressed'), 'false');
  many.click(many.button('/elsewhere/plan'));
  assert.deepEqual(many.posted.at(-1), { type: 'select', folder: '/elsewhere/plan' });
});

test('the broken fixture shows the errors of the server as text and no blank table; a problem sentence of the host and the failed sentence are shown as text', async (t) => {
  const broken = load('plan-tree-broken.json');
  const epoch = broken.items.find((one) => one.level === 'epoch') as Item;
  const scenario = (page: PageRun): void => {
    show(page, broken, [{ path: V2, label: 'broken', kept: false }]);
    assert.ok(rowsOf(page).length >= 2, 'a broken plan is a blank table');
    assert.equal(titleOf(rowsOf(page)[1] as DomElement), epoch['folder'], 'an item with no title shows its folder name');
    page.click(itemButton(page, epoch.path));
    const text = page.one('.coai-report').textContent;
    for (const error of epoch.errors) {
      assert.ok(text.includes(error.message), `the report does not show the error: ${error.message}`);
      assert.ok(text.includes(error.code));
    }
  };
  await behaviour(t, 'plans', 'the errors being shown', without(/pages[/\\]planReport\.ts$/, "...listOf(doc, 'Errors of the validator', item.errors.map((one) => `${one.code}: ${one.message}`)),", ''), scenario);

  const page = await runPage('plans');
  page.deliver({ type: 'problem', folder: '', text: 'Update the server: <b>old</b>' });
  assert.equal(page.one('.coai-page__failed').textContent, 'Update the server: <b>old</b>', 'a sentence is text, never markup');
  page.deliver({ type: 'failed', text: 'This page could not finish that request.' });
  assert.equal(page.one('.coai-page__failed').textContent, 'This page could not finish that request.');
});

test('a failed read after a good one keeps the last tree, marks it stale and says why in a banner; the next good answer clears the mark, also when it is the same tree', async (t) => {
  const tree = load('plan-tree-v2.json');
  const timedOut = 'The server did not answer within 20 seconds. The plan may be very large or the machine busy; the page asks again at the next poll.';
  const exit65 = 'The server says this folder is not a work plan it can read (exit 65): it needs a feature.yaml inside a git checkout.';
  const stale = (page: PageRun): boolean => page.one('table').closest('[data-coai-stale="true"]') !== null;
  const scenario = (page: PageRun): void => {
    show(page, tree);
    const before = snapshot(page);
    assert.equal(page.one('.coai-plans__stale').hidden, true, 'a fresh tree has a stale banner');
    assert.equal(stale(page), false);

    page.deliver({ type: 'problem', folder: V2, text: timedOut });
    assert.deepEqual(snapshot(page), before, 'a timeout took the last tree away');
    const banner = page.one('.coai-plans__stale');
    assert.equal(banner.hidden, false, 'a timeout after a good tree shows no stale banner');
    assert.ok(banner.textContent.includes(timedOut), 'the banner does not say why');
    assert.match(banner.textContent, /out of date/);
    assert.equal(stale(page), true, 'the table is not marked stale');

    page.deliver({ type: 'problem', folder: V2, text: exit65 });
    assert.deepEqual(snapshot(page), before, 'exit 65 took the last tree away');
    assert.ok(page.one('.coai-plans__stale').textContent.includes(exit65));

    page.deliver({ type: 'tree', folder: V2, tree });
    assert.equal(page.one('.coai-plans__stale').hidden, true, 'the same good tree again left the stale banner');
    assert.equal(stale(page), false, 'the same good tree again left the table marked stale');
  };
  await behaviour(t, 'plans', 'the stale mark', without(/pages[/\\]plans\.ts$/, 'this.markStale(text);', 'this.say(text);'), scenario);
  await behaviour(t, 'plans', 'clearing the stale mark on the same tree', without(/pages[/\\]plans\.ts$/, 'this.markFresh();\n    if (text === this.treeText) {', 'if (text === this.treeText) {'), scenario);

  const first = await runPage('plans');
  first.deliver({ type: 'plans', plans: [{ path: V2, label: 'v2', kept: false }], cuts: [], selected: V2 });
  first.deliver({ type: 'problem', folder: V2, text: exit65 });
  assert.equal(first.one('.coai-plans__stale').hidden, true, 'with no tree yet there is nothing stale to mark');
  assert.equal(first.one('.coai-page__failed').textContent, exit65, 'a failure with no tree yet is said in the notice');
});

test('exit 64 (a coai-mcp older than --plan-tree) says that the server is too old for the Plans page and how to update coai, above the last tree', async (t) => {
  const { UPDATE_THE_SERVER } = await import('../plansPageHost');
  assert.match(UPDATE_THE_SERVER, /too old for the Plans page/);
  assert.match(UPDATE_THE_SERVER, /update the server/i, 'the words of t1 d3');
  assert.match(UPDATE_THE_SERVER, /ConnectOtherAIs menu/, 'the sentence does not say where to update');
  const tooOld = (page: PageRun): void => {
    show(page, load('plan-tree-v2.json'));
    page.deliver({ type: 'problem', folder: V2, text: UPDATE_THE_SERVER });
    assert.ok(rowsOf(page).length > 0, 'the last tree is gone');
    assert.ok(page.one('.coai-plans__stale').textContent.includes(UPDATE_THE_SERVER), 'the sentence is not above the last tree');
  };
  await behaviour(t, 'plans', 'the update sentence above the last tree', without(/pages[/\\]plans\.ts$/, 'this.markStale(text);', 'this.say(text);'), tooOld);
});

test('the report of a parent shows the numbers the server computed for it; a number that is not known is a dash and a partial one says partial; the time is hours and minutes', async (t) => {
  const tree = clone(load('plan-tree-v2.json'));
  const epoch = tree.items.find((one) => one.level === 'epoch') as Item;
  epoch.rollup = { ...epoch.rollup, gates: 4, rounds: 9, cons: 2, consask: 3, roleJobs: { count: 5, succeeded: 4 }, firstUtc: '2026-12-02T10:00:00.000Z', wallSeconds: 3900, wallPartial: true, sizeIn: { known: true, tokens: 1234, partial: false }, sizeOut: { known: true, tokens: 5, partial: true }, partial: true };
  epoch.report = { ...epoch.report, gates: 99 };
  const task = tree.items.find((one) => one.level === 'task') as Item;

  const dd = (page: PageRun, name: string): string => {
    const terms = page.all('dt');
    const at = terms.findIndex((one) => one.textContent === name);
    assert.ok(at >= 0, `the report has no "${name}"`);

    return page.all('dd')[at]?.textContent ?? '';
  };
  const scenario = (page: PageRun): void => {
    show(page, tree);
    page.click(itemButton(page, epoch.path));
    assert.equal(dd(page, 'Gates run'), '4', 'a parent shows its own events and everything below, not its own alone');
    assert.equal(dd(page, 'Rounds'), '9');
    assert.equal(dd(page, 'Consultations (cons)'), '2');
    assert.equal(dd(page, 'Questions (consask)'), '3');
    assert.equal(dd(page, 'Role jobs'), '5, 4 succeeded');
    assert.equal(dd(page, 'Execution time'), '1 h 5 min (partial)');
    assert.equal(dd(page, 'Tokens in'), '1234');
    assert.equal(dd(page, 'Tokens out'), '5 (partial)');
    assert.match(page.one('h3').textContent, /partial/, 'a parent number that the server marks partial is not marked');

    page.click(itemButton(page, task.path));
    assert.equal(dd(page, 'Tokens in'), '—', 'a size nobody recorded is a dash');
    assert.equal(dd(page, 'Execution time'), '—', 'a task with no event has no time');
    assert.match(page.one('.coai-report').textContent, /Definition of done/);
    for (const item of (task['dod'] as { id: string; item: string }[])) {
      assert.ok(page.one('.coai-report').textContent.includes(`${item.id}: ${item.item}`));
    }
  };
  await behaviour(t, 'plans', 'the dash for a size that is not known', without(/pages[/\\]planReport\.ts$/, 'size.known && size.tokens !== null ? String(size.tokens) : DASH', 'String(size.tokens)'), scenario);
  await behaviour(t, 'plans', 'the word partial', without(/pages[/\\]planReport\.ts$/, "flag ? PARTIAL : ''", "''"), scenario);
});

test('a status that differs from the declared one shows both, and "not gated" and "not reviewed" are shown as text', async (t) => {
  const tree = clone(load('plan-tree-v2.json'));
  const task = tree.items.find((one) => one.level === 'task' && one['declaredStatus'] === 'done') as Item;
  assert.ok(task !== undefined, 'the recorded answer has no task that declares done');
  task['notReviewed'] = true;
  const words = (page: PageRun): void => {
    show(page, tree);
    const epochPath = task.path.split('/').slice(0, 2).join('/');
    if (foldOf(page, epochPath).getAttribute('aria-expanded') === 'false') {
      page.click(foldOf(page, epochPath));
    }
    page.click(itemButton(page, task.path));
    assert.match(page.one('.coai-report').textContent, /Status: in progress, declared done, not gated, not reviewed/);
  };
  await behaviour(t, 'plans', 'the word not reviewed', without(/pages[/\\]planReport\.ts$/, "[item.notReviewed === true, 'not reviewed'],", ''), words);
  await behaviour(t, 'plans', 'the declared status beside the status', without(/pages[/\\]planReport\.ts$/, '[item.statusMismatch === true, `declared ${item.declaredStatus ?? DASH}`],', ''), words);
});

test('a plan whose feature.yaml is at the top of the repository (the feature\'s path and parent are both empty) is drawn and indented by level', async (t) => {
  const rooted = clone(load('plan-tree-v2.json'));
  const strip = (path: string): string => (path === 'v2' ? '' : path.replace(/^v2\//u, ''));
  for (const item of rooted.items) {
    item.path = strip(item.path);
    item.parent = strip(item.parent);
  }
  rooted.featureDir = '';
  const expected = firstRows(rooted);
  const drawn = (page: PageRun): void => {
    show(page, rooted);
    const rows = rowsOf(page);
    assert.equal(rows.length, expected.length, 'the rows of a plan at the top of the repository');
    assert.deepEqual(rows.slice(0, 2).map((row) => row.querySelectorAll('td')[0]?.className), ['kit-table__cell coai-plans__level-0', 'kit-table__cell coai-plans__level-1'], 'the feature is not at level 0, or an epoch not at 1');
  };
  // Without the end at an item already met, the walk still ends at its bound of levels: the feature is drawn too deep, never in a loop.
  await behaviour(t, 'plans', 'the walk ending at the feature', without(/pages[/\\]planModel\.ts$/, ' && !met.has(at.path)', ''), drawn);
});

test('the report of a feature at the top of the repository (its path is empty) opens on a click and closes on the next; nothing is open before', async (t) => {
  const rooted = clone(load('plan-tree-v2.json'));
  const strip = (path: string): string => (path === 'v2' ? '' : path.replace(/^v2\//u, ''));
  for (const item of rooted.items) {
    item.path = strip(item.path);
    item.parent = strip(item.parent);
  }
  const reports = (page: PageRun): number => page.all('.coai-report').length;
  const toggled = (page: PageRun): void => {
    show(page, rooted);
    assert.equal(reports(page), 0, 'a report is open before anything was clicked: the empty path of the feature was taken for "no report"');
    page.click(itemButton(page, ''));
    assert.equal(reports(page), 1, 'a click on the feature did not open its report');
    page.click(itemButton(page, ''));
    assert.equal(reports(page), 0, 'a second click on the feature did not close its report');
  };
  await behaviour(t, 'plans', 'no report being a value of its own', without(/pages[/\\]plans\.ts$/, 'const item = this.reported === undefined ? undefined : byPath.get(this.reported);', 'const item = byPath.get(this.reported ?? \'\');'), toggled);
});

test('the open report of a feature at the top of the repository survives a repaint of the Settings document: the empty path is kept as a path, not as "none"', async () => {
  const rooted = clone(load('plan-tree-v2.json'));
  const strip = (path: string): string => (path === 'v2' ? '' : path.replace(/^v2\//u, ''));
  for (const item of rooted.items) {
    item.path = strip(item.path);
    item.parent = strip(item.parent);
  }
  const first = await runPage('plans');
  show(first, rooted);
  first.click(itemButton(first, ''));
  assert.equal(first.all('.coai-report').length, 1);
  assert.equal(first.saved()['reported'], '');

  const again = await runPage('plans', { saved: first.saved() });
  show(again, rooted);
  assert.equal(again.all('.coai-report').length, 1, 'the report of the feature at the top was closed by the repaint');

  const none = await runPage('plans', { saved: { reported: null } });
  show(none, rooted);
  assert.equal(none.all('.coai-report').length, 0, 'a kept "no report" opened one');
});

test('choosing another plan clears the counts of the chips until its tree comes', async (t) => {
  const tree = load('plan-tree-v2.json');
  const two = [{ path: V2, label: 'v2', kept: false }, { path: '/work/other', label: 'other', kept: false }];
  const chips = (page: PageRun): string[] => page.all('button[data-kit-group]').map((one) => one.textContent);
  const fresh = await runPage('plans');
  fresh.deliver({ type: 'plans', plans: two, cuts: [], selected: '/work/other' });
  const empty = chips(fresh);
  const switched = (page: PageRun): void => {
    show(page, tree, two);
    assert.notDeepEqual(chips(page), empty, 'the chips of v2 have counts');
    page.deliver({ type: 'plans', plans: two, cuts: [], selected: '/work/other' });
    assert.deepEqual(chips(page), empty, 'the chips still count the plan before');
  };
  await behaviour(t, 'plans', 'the chips cleared', without(/pages[/\\]plans\.ts$/, 'this.chips.setRows([]);', ''), switched);
});

test('an answer whose lists of errors and notes the server cut says so beside the plan', async (t) => {
  const cut = clone(load('plan-tree-v2.json'));
  cut['truncated'] = true;
  const said = (page: PageRun): void => {
    show(page, cut);
    const notice = page.one('.coai-page__failed');
    assert.equal(notice.hidden, false);
    assert.match(notice.textContent, /more errors or notes than the server lists/);
  };
  await behaviour(t, 'plans', 'the cut lists being said', without(/pages[/\\]plans\.ts$/, ', ...(this.tree?.truncated === true ? [TRUNCATED] : [])', ''), said);

  const whole = await runPage('plans');
  show(whole, load('plan-tree-v2.json'));
  assert.equal(whole.one('.coai-page__failed').hidden, true, 'an answer that was not cut says nothing');
});

// ----- the pressed chips survive a repaint of the Settings document (research/PLAN_settings_tabs.md, D5)

test('the pressed chips are kept the moment they are pressed, and a repainted page presses them again: the filtered rows come back with the tree', async () => {
  const tree = load('plan-tree-v2.json');
  const matching = tree.items.filter((one) => one.status === 'in-progress' && one.level === 'task');
  assert.ok(matching.length > 0, 'the recorded answer has no task in progress');
  const first = await runPage('plans');
  show(first, tree);
  first.click(chip(first, 'status', 'in-progress'));
  first.click(chip(first, 'level', 'task'));
  assert.deepEqual(first.saved()['filter'], { status: ['in-progress'], level: ['task'] }, 'the chips were not kept when they were pressed');

  const again = await runPage('plans', { saved: first.saved() });
  show(again, tree);
  assert.equal(chip(again, 'status', 'in-progress').getAttribute('aria-pressed'), 'true');
  assert.equal(chip(again, 'level', 'task').getAttribute('aria-pressed'), 'true');
  assert.equal(rowsOf(again).length, matching.length, 'the repainted page did not show the filtered rows');

  again.click(chip(again, 'status', 'in-progress'));
  again.click(chip(again, 'level', 'task'));
  assert.deepEqual(again.saved()['filter'], {}, 'releasing the chips kept them');
});

test('a chip of another build in the kept state is let go, and the page still starts', async () => {
  const page = await runPage('plans', { saved: { filter: { status: ['no-such-status'], nonsense: ['x'], level: 'task' } } });

  assert.deepEqual(page.posted, [{ type: 'ready' }]);
  show(page, load('plan-tree-v2.json'));
  assert.equal(page.all('button[aria-pressed="true"]').filter((one) => one.getAttribute('data-kit-group') !== null).length, 0, 'a chip nobody pressed is pressed');
  assert.deepEqual(page.saved()['filter'], {}, 'what the page keeps still holds the chips of another build');
});

test('the kept chips are pressed again by one line of the page: planted away, the repainted page shows the whole tree, so the test above holds that line', async () => {
  const tree = load('plan-tree-v2.json');
  const matching = tree.items.filter((one) => one.status === 'in-progress' && one.level === 'task');
  const first = await runPage('plans');
  show(first, tree);
  first.click(chip(first, 'status', 'in-progress'));
  first.click(chip(first, 'level', 'task'));
  const planted = await runPage('plans', { saved: first.saved(), plugins: [without(/pages[/\\]plans\.ts$/, '    this.pressChips();\n', '')] });
  show(planted, tree);

  assert.notEqual(rowsOf(planted).length, matching.length, 'the page showed the filtered rows without pressing the kept chips: the test does not hold that behaviour');
});
