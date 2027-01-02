import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { catalogHtml } from '../catalogPage';
import { type CoaiSettings, DEFAULTS, envBlock, settingsFrom } from '../settingsShape';
import { DEFAULT_VENDORS } from '../vendors';
import { panelState } from './panelPageHarness';
import { bubbled, pageTree, selectorsOf } from './pageTree';
import { runPageHtml } from './pageScriptHarness';

/**
 * Issue #1295: a person decides which features are reviewed as a whole. A miss is a press that looks saved and is not, or examples that promise one
 * thing while the server, which knows two numbers only, does another.
 */
type Size = Partial<Pick<CoaiSettings, 'featureReview' | 'featureCountPullRequests' | 'featureMinPullRequests' | 'featureCountStories' | 'featureMinStories'>>;

const HOOKS = ['[data-setting]', '[data-prompt]', '[data-command]', '[data-tab]', '[data-pane]'];

function page(size: Size) {
  const html = catalogHtml(panelState('reviewers', { settings: { ...DEFAULTS, ...size } }), 'test-nonce', 'reviews/stages');
  const tree = pageTree(html);

  return { tree, run: runPageHtml(html, selectorsOf(tree, HOOKS), undefined, { value: undefined }) };
}

const said = (size: Size): string => page(size).tree.one((node) => node.id === 'feature-examples', 'the examples').text();

/** The two numbers as the server gets them; the block names a number only when it differs from the server's own 3. */
function sent(size: Size): readonly [string, string] {
  const env = envBlock({ ...DEFAULTS, ...size }, DEFAULT_VENDORS);

  return [env['COAI_FEATURE_MIN_PRS'] ?? '3', env['COAI_FEATURE_MIN_STORIES'] ?? '3'];
}

test('every control of the Feature stage is saved under its own setting', () => {
  const { tree, run } = page({});
  const press = (id: string, change: (field: ReturnType<typeof tree.one>) => void): unknown => {
    const field = tree.one((node) => node.id === id, id);
    change(field);
    bubbled(run, 'change', field);

    return run.posted.filter((one) => one['type'] === 'setting').map(({ key, value }) => [key, value]).at(-1);
  };

  assert.deepEqual(['featureCountPullRequests', 'featureCountStories'].map((id) => tree.one((node) => node.id === id, id).attrs['aria-label']), ['count pull requests', 'count stories']);
  assert.deepEqual(press('featureMinPullRequests', (field) => { field.value = '5'; }), ['featureMinPullRequests', 5]);
  assert.deepEqual(press('featureMinStories', (field) => { field.value = '8'; }), ['featureMinStories', 8]);
  assert.deepEqual(press('featureCountPullRequests', (field) => { field.checked = false; }), ['featureCountPullRequests', false]);
  assert.deepEqual(press('featureCountStories', (field) => { field.checked = false; }), ['featureCountStories', false]);

  const off = tree.one((node) => node.attrs['name'] === 'featureReview' && node.attrs['value'] === 'off', 'the Off button');
  bubbled(run, 'change', off);
  const last = run.posted.filter((one) => one['type'] === 'setting').at(-1)!;
  assert.deepEqual([last['key'], last['value']], ['featureReview', 'off']);
});

test('the examples on the page and the two numbers of the server say the same', () => {
  assert.deepEqual(sent({}), ['3', '3']);
  assert.equal(said({}), '1 pull request, 2 stories: skipped, and recorded' + '2 pull requests, 4 stories: reviewed' + '3 pull requests, 1 story: reviewed');

  const storiesOnly: Size = { featureCountPullRequests: false };
  assert.deepEqual(sent(storiesOnly), ['0', '3']);
  assert.equal(said(storiesOnly), '1 pull request, 2 stories: skipped, and recorded' + '1 pull request, 4 stories: reviewed' + '3 pull requests, 1 story: skipped, and recorded');

  assert.deepEqual(sent({ featureReview: 'every', featureMinPullRequests: 9 })[0], '1');
  assert.match(said({ featureReview: 'every' }), /^Every finished feature is reviewed/);
  assert.deepEqual(sent({ featureReview: 'off' }), ['0', '0']);
  assert.match(said({ featureReview: 'off' }), /^No new review starts/);

  const nothing: Size = { featureCountPullRequests: false, featureCountStories: false };
  assert.deepEqual(sent(nothing), ['0', '0']);
  assert.match(said(nothing), /no feature is reviewed/);
});

test('a value nobody can mean is read as the default, not as off', () => {
  const read = settingsFrom((key) => ({ featureReview: 'sometimes', featureMinPullRequests: 0, featureMinStories: -1 } as Record<string, unknown>)[key]);

  const huge = settingsFrom((key) => (key === 'featureMinPullRequests' ? 2_147_483_648 : undefined));

  assert.equal(huge.featureMinPullRequests, 2_147_483_647, 'the server reads no larger number, and would take its own 3');
  assert.deepEqual([read.featureReview, read.featureMinPullRequests, read.featureMinStories], ['large', 3, 3]);
});
