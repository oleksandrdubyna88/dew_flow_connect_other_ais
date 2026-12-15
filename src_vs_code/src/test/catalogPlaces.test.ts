import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CATALOG_TABS, OLD_TAB_PLACES, moduleOfPlace, placeLabel, placeOf } from '../catalogPlaces';

/**
 * Where the new Settings page opens (research/PLAN_one_model_catalog.md, E3.1; D11): the tabs, their sub-tabs, and a place
 * for every id the OLD page answered to — `coai.openSettings('gate')` from a help article, a notification or another
 * extension must land on the gate, not on the first tab.
 */

const PLACES = CATALOG_TABS.flatMap((tab) => (tab.subs.length === 0 ? [tab.id] : tab.subs.map((sub) => `${tab.id}/${sub.id}`)));

test('the seven tabs, in order, with the sub-tabs the design gives them', () => {
  assert.deepEqual(CATALOG_TABS.map((tab) => tab.id), ['models', 'reviews', 'consultants', 'chat', 'setup', 'promptsCommands', 'plans']);
  assert.deepEqual(CATALOG_TABS.find((tab) => tab.id === 'reviews')?.subs.map((sub) => sub.id),
    ['stages', 'roles', 'gate', 'limits']);
  assert.deepEqual(CATALOG_TABS.find((tab) => tab.id === 'setup')?.subs.map((sub) => sub.id), ['keys', 'team', 'mcp', 'side']);
});

/**
 * Every id the old Settings page answered to, in its order — LISTED, not read off the old page's sections as it was until
 * E5's prerequisite (b): E5.1 deletes those sections, and a loop over them would then check nothing and pass. The ids
 * outlive the page: a help article, a notification or another extension goes on naming them to `coai.openSettings`.
 */
const OLD_IDS = ['reviewers', 'chat', 'consultant', 'questionconsultant', 'securityLane', 'prompts', 'gate', 'limits', 'keys', 'teamServers', 'side', 'server'];

test('every old tab id has a place on the new page, and each place is one the page has', () => {
  assert.deepEqual(Object.keys(OLD_TAB_PLACES), OLD_IDS, 'an old id dropped is a deep link that opens the first tab instead');
  let checked = 0;
  for (const id of OLD_IDS) {
    const place = OLD_TAB_PLACES[id];
    assert.ok(place !== undefined, `the old tab '${id}' has no place on the new page`);
    assert.ok(PLACES.includes(place), `'${id}' maps to '${place}', which is not a place on the new page`);
    checked += 1;
  }
  assert.equal(checked, 12, 'twelve old tab ids, each with a place');
});

test('an old id, a new place or a bare tab is taken; anything else leaves the held place as it was', () => {
  assert.equal(placeOf('gate', 'models'), 'reviews/gate', 'an old id opens its new place');
  assert.equal(placeOf('setup/team', 'models'), 'setup/team');
  assert.equal(placeOf('reviews', 'models'), 'reviews/stages', 'a bare tab opens its first sub-tab');
  assert.equal(placeOf('security', 'models'), 'models', 'the Security lane tab is gone, so its name is no place');
  assert.equal(placeOf('securityLane', 'models'), 'reviews/stages', 'an old id of a removed place opens the nearest one that is left');
  for (const stray of [undefined, 42, { tab: 'gate' }, 'nonsense', 'reviews/nonsense', '']) {
    assert.equal(placeOf(stray, 'chat'), 'chat', `${JSON.stringify(stray)} changes nothing`);
  }
  assert.equal(placeOf(undefined, ''), 'models', 'nothing held opens the first tab');
});

test('the Prompts & Commands tab and the Plans tab each name the embedded page they show, and no other tab names one', () => {
  const modules = Object.fromEntries(CATALOG_TABS.filter((tab) => tab.module !== undefined).map((tab) => [tab.id, tab.module]));

  assert.deepEqual(modules, { promptsCommands: 'prompts', plans: 'plans' }, 'a tab row without its module shows an empty pane');
  for (const tab of CATALOG_TABS.filter((one) => one.module !== undefined)) {
    assert.deepEqual(tab.subs, [], `${tab.id} is one pane: a tab with a module has no sub-tabs`);
  }
});

test('the two embedded tabs are places: they open by name, hold, and read back as sentences', () => {
  assert.equal(placeOf('plans', 'models'), 'plans');
  assert.equal(placeOf('promptsCommands', 'models'), 'promptsCommands');
  assert.equal(placeOf('prompts', 'models'), 'reviews/stages', 'the old Settings id prompts still opens Roles & prompts: a deep link of an older build keeps its place');
  assert.equal(placeOf('plans/anything', 'chat'), 'chat', 'a tab with no sub-tabs has no sub-place');
  assert.equal(placeLabel('promptsCommands'), 'Prompts & Commands');
  assert.equal(placeLabel('plans'), 'Plans');
});

test('moduleOfPlace names the page a place shows, from the tab row, and nothing for a place that shows none', () => {
  assert.equal(moduleOfPlace('plans'), 'plans');
  assert.equal(moduleOfPlace('promptsCommands'), 'prompts');
  for (const place of ['models', 'reviews/gate', 'setup/mcp', 'nonsense', '']) {
    assert.equal(moduleOfPlace(place), undefined, `${place} shows no page`);
  }
});
