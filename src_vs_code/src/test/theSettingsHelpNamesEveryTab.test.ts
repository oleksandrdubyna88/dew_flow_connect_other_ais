import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { HELP_ARTICLES, HELP_LANGUAGES, bodyFor } from '../helpContent';
import { CATALOG_TABS } from '../catalogPlaces';

/**
 * The help's tour of the Settings tab names every tab the page draws, in the order it draws them,
 * in every language. The tabs are read from `CATALOG_TABS` — the list the page itself is built
 * from — so a tab added there is a tab this test asks the help about, rather than one a hand-kept
 * copy of the list never heard of. (The Security lane tab shipped without a word here.)
 *
 * <p>It waited as a TODO through E5.1, whose step 5 removed the page the article toured; E5.2 of
 * research/PLAN_one_model_catalog.md rewrote the article in five languages around `CATALOG_TABS`, and it holds again.</p>
 */
for (const language of HELP_LANGUAGES) {
  test(`the ${language} Settings tab article names every Settings tab, in the order the page draws them`, () => {
    const article = HELP_ARTICLES.find((one) => one.id === 'the-settings-tab');
    assert.ok(article, 'there is no the-settings-tab article');
    const { body, fallback } = bodyFor(article, language);
    // The language's OWN article: a missing translation falls back to the English, which would pass for every language.
    assert.equal(fallback, false, `the ${language} article is missing and the English stands in for it`);
    const text = body.whatItIs;
    const titles = CATALOG_TABS.map((tab) => tab.label);
    assert.ok(titles.length > 4, 'the Settings page drew almost no tabs, so this compared nothing');

    let after = -1;
    for (const title of titles) {
      const at = text.indexOf(title, after + 1);
      assert.ok(at > after, `the ${language} article does not name "${title}" after the tab before it`);
      after = at;
    }
  });

  test(`the ${language} Settings tab article names no tab or sub-tab the page does not draw, and every one it draws`, () => {
    const article = HELP_ARTICLES.find((one) => one.id === 'the-settings-tab');
    assert.ok(article, 'there is no the-settings-tab article');
    const text = bodyFor(article, language).body.whatItIs;
    // The tour runs from the first tab to the last; the bold names in it are tabs and sub-tabs, in every language, so a name the page does not draw is one the article invented or kept after the page dropped it.
    const last = `**${CATALOG_TABS.at(-1)?.label}**`;
    const tour = text.slice(text.indexOf(`**${CATALOG_TABS[0]?.label}**`), text.indexOf(last) + last.length);
    const named = [...tour.matchAll(/\*\*([^*]+)\*\*/gu)].map((one) => one[1]);
    const drawn = CATALOG_TABS.flatMap((tab) => [tab.label, ...tab.subs.map((sub) => sub.label)]);
    assert.deepEqual(named.filter((name) => !drawn.includes(name ?? '')), [], `the ${language} article names tabs the page does not draw`);
    assert.deepEqual(drawn.filter((name) => !named.includes(name)), [], `the ${language} article leaves out tabs the page draws`);
  });
}
