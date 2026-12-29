import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { test } from 'node:test';
import { HELP } from '../help';
import { HELP_ARTICLES, HELP_LANGUAGES, bodyFor } from '../helpContent';
import { COPY_ANSWER } from '../chatPage';
import { REASON_CODES } from '../gaugeWords';
import { BLOCK_CONTROL_TERMS } from '../renderAnswer';
import { TEAM_TAB_LABEL } from '../teamServerTabPage';
import { TEAM_SERVER_WITH_PEOPLE } from '../teamServerTab';

/**
 * Every command in the manifest, and every setting, is described somewhere in the help.
 *
 * <p>A one-off audit finds the gaps once. This test finds them on the commit that ADDS the next
 * command, which is the only moment it is cheap to write the article — and it is why the help
 * cannot quietly rot into a description of a product that no longer exists.</p>
 *
 * <p><b>The shape is a forced choice, not a pass mark.</b> A command clears this one of three
 * ways: the help names it verbatim, an ALIAS declares the words the help uses instead, or
 * SELF_EVIDENT declares — in a sentence, on the record — why it needs no article. There is no
 * fourth way and no silent default, so a new command cannot merely be forgotten.</p>
 */

test('every language’s chat article names the header button, not just the article key', () => {
  // THIS TEST EXISTS BECAUSE THE ONE BELOW CANNOT SEE IT. `bodyFor` marks a translation that is
  // MISSING; it cannot mark one that is merely a release out of date, and a reader of the Russian
  // help is then told about a page that has moved. The control's own label is English in every
  // language — as every other control name in this catalogue is — so it is the one string all five
  // can be asked for. (codex, D2's plan round.)
  const article = HELP_ARTICLES.find((one) => one.id === 'chat-with-other-ai');
  assert.ok(article !== undefined, 'the chat article has been renamed, and this test is now asserting nothing');

  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} chat article is missing, so a reader of it gets English`);
    assert.match(
      Object.values(body).join(' '),
      /New chat/u,
      `the ${language} chat article does not mention the New chat button, so a reader of it never learns `
      + 'where the reset is — the article is a release out of date rather than absent, which nothing else here can see',
    );
  }
});

test('every language’s chat article names the terminal door by its own English label', () => {
  // The button's title is English in every language, as every control name in this catalogue is, so it is the one string all
  // five can be asked for. `bodyFor` marks a missing translation, not one written before the door existed.
  const article = HELP_ARTICLES.find((one) => one.id === 'chat-with-other-ai');
  assert.ok(article !== undefined, 'the chat article has been renamed, and this test is now asserting nothing');

  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} chat article is missing, so a reader of it gets English`);
    assert.ok(
      Object.values(body).join(' ').includes('**Ask other AI**'),
      `the ${language} chat article never names Ask other AI, so a reader of it never learns that a terminal is a door`,
    );
  }
});

test('S1r-T7 every language’s chat article gives the terminal door’s new sentence and not the old', () => {
  // The terminal door reads the clipboard (epoch 2, change 1.2). The sentence is English in every language, like the control
  // names, so all five can be asked for it; the old sentences must be gone, or a reader is told to select text that is not read.
  const article = HELP_ARTICLES.find((one) => one.id === 'chat-with-other-ai');
  assert.ok(article !== undefined, 'the chat article has been renamed, and this test is now asserting nothing');

  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} chat article is missing, so a reader of it gets English`);
    const text = Object.values(body).join(' ');
    assert.ok(
      !text.includes('Select text in the terminal first') && !/no selection/iu.test(text),
      `the ${language} chat article still tells a reader to select text in the terminal`,
    );
    assert.ok(
      text.includes('Copy the text first, then press Ask other AI.'),
      `the ${language} chat article does not give the sentence an empty clipboard shows`,
    );
  }
});

test('S4-T10 every language’s chat article names the two terminal items, the hosts command and the remote paragraph', () => {
  // The titles are English in every language, like every control name here, so all five can be asked for them. The paragraph is
  // the one that says a `Creds: <host> / <session>` terminal reads its session over ssh; the census also holds `coai.terminalHosts` to an
  // article now (it was SELF_EVIDENT until this story), so that command has to be named in the article of the chat.
  const article = HELP_ARTICLES.find((one) => one.id === 'chat-with-other-ai');
  assert.ok(article !== undefined, 'the chat article has been renamed, and this test is now asserting nothing');

  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} chat article is missing, so a reader of it gets English`);
    const text = Object.values(body).join(' ');
    assert.ok(text.includes('**CoAI: hosts read over ssh**'), `the ${language} chat article never says the session is read over ssh, or where the answer is changed`);
    assert.ok(text.includes('`Creds: <host> / <session>`'), `the ${language} chat article does not name the terminal whose session is read`);
    assert.ok(text.includes('**CoAI: add the question**') && text.includes('**CoAI: take the question**'), `the ${language} chat article does not name both items`);
    assert.ok(/\bssh\b/u.test(text) && text.includes('tmux'), `the ${language} chat article does not say what is read, or how`);
  }
  assert.ok(!Object.keys(SELF_EVIDENT).includes('coai.terminalHosts'), 'coai.terminalHosts is SELF_EVIDENT again: its help is in the chat article');
});

test('S2-T13 every language’s chat article names the terminal go-to, its chord and both skip-list ids', () => {
  // The title and the chord are English in every language, like every control name here, so all five can be asked for them; the two
  // ids are what the skip-list sentences name (the default holds both).
  const article = HELP_ARTICLES.find((one) => one.id === 'chat-with-other-ai');
  assert.ok(article !== undefined, 'the chat article has been renamed, and this test is now asserting nothing');

  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} chat article is missing, so a reader of it gets English`);
    const text = Object.values(body).join(' ');
    assert.ok(text.includes("**CoAI: go to this terminal's conversation**"), `the ${language} chat article never names go to from a terminal`);
    assert.ok(text.includes('`Ctrl+Alt+G`'), `the ${language} chat article never names the chord of go to from a terminal`);
    assert.ok(text.includes('`coai.goToFromTerminal`') && text.includes('`coai.askFromTerminal`'), `the ${language} chat article names only one of the two skip-list ids`);
  }
});

test('S1r-T8 no language’s chat article says the terminal door uses VS Code’s copy command', () => {
  // Epoch 1's "what can go wrong" sentence outlived change 1.2 in all five languages: the door no longer runs a copy command,
  // it only reads the clipboard. Each language's epoch-1 wording is named here, because a translation cannot be matched by
  // one English phrase.
  const article = HELP_ARTICLES.find((one) => one.id === 'chat-with-other-ai');
  assert.ok(article !== undefined, 'the chat article has been renamed, and this test is now asserting nothing');
  const epochOne: Record<string, string> = {
    en: 'it uses VS Code’s own copy command',
    de: 'sie nutzt den eigenen Kopierbefehl von VS Code',
    es: 'usa el propio comando de copia de VS Code',
    ru: 'она использует собственную команду копирования VS Code',
    uk: 'вони використовують власну команду копіювання VS Code',
  };
  assert.deepEqual(Object.keys(epochOne).sort(), [...HELP_LANGUAGES].sort(), 'a help language has no epoch-1 wording named here');

  for (const language of HELP_LANGUAGES) {
    const text = Object.values(bodyFor(article, language).body).join(' ');
    assert.ok(
      !text.includes(epochOne[language]),
      `the ${language} chat article still says the terminal door uses VS Code’s copy command; since change 1.2 it only reads the clipboard`,
    );
  }
});

test('every language describes the sides seen and the path-fields switch, by the controls\' own English labels (paths per side E2.3)', () => {
  // The operator's ruling: the help is in FIVE languages. bodyFor marks a MISSING translation, not a stale one, so each
  // language is asked for the labels a person meets on Setup › This side — English in every language, as every control
  // name in this catalogue is.
  const article = HELP_ARTICLES.find((one) => one.id === 'settings-and-the-server');
  assert.ok(article !== undefined, 'the settings article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    const said = Object.values(body).join(' ');
    assert.equal(fallback, false, `the ${language} settings article is missing`);
    for (const label of ['**Path fields per side**', '**Forget**', '*Automatic*', '*Always two*', '*Always one*', '90']) {
      assert.ok(said.includes(label), `the ${language} settings article never says ${label} — the side registry is undocumented there`);
    }
  }
});

test('every language says a CLI path is kept per side, and names the older-extension limit (paths per side E3)', () => {
  // Design (c) of research/PLAN_paths_per_side.md: "Said in the help and in the CHANGELOG when E3 ships." The two example
  // paths are the same in every language, so they are what all five are asked for; `PATH` is the lookup an emptied
  // field — and a side whose own value an older extension's save dropped — falls back to.
  const article = HELP_ARTICLES.find((one) => one.id === 'settings-and-the-server');
  assert.ok(article !== undefined, 'the settings article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const marker of ['`C:\\tools\\codex.cmd`', '`/usr/local/bin/codex`', 'PATH']) {
      assert.ok(said.includes(marker), `the ${language} settings article never says ${marker} — the CLI path per side is undocumented there`);
    }
    // E3 as built (2026-10-11): a value an older save dropped is said once, with **Restore** — the button the notice offers.
    assert.ok(said.includes('**Restore**'), `the ${language} settings article never says **Restore** — the way back to a dropped CLI path is undocumented there`);
  }
});

test('every language describes the two fields the pages draw, by the labels the pages carry (paths per side E4)', () => {
  // The labels and the caption are English on the page in every language, as every control name here is — so they are what
  // all five are asked for: this side's field, the other side's caption, the third group of folders, and the read-only
  // data directory's "from a window on that side".
  const article = HELP_ARTICLES.find((one) => one.id === 'settings-and-the-server');
  assert.ok(article !== undefined, 'the settings article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const label of ['**This side — Windows**', '*Used by the server on that side. This window does not check it.*', '*Both sides / unclear*', 'Setup › MCP server']) {
      assert.ok(said.includes(label), `the ${language} settings article never says ${label} — the two fields are undocumented there`);
    }
    assert.equal(said.includes('comes in a following release'), false, `the ${language} settings article still promises the other side's field for a later release`);
  }
});

test('every language says why the other side\'s boxes are gone while each side keeps its own settings (paths per side E4, own review)', () => {
  // The sentence the page draws in their place is English in every language, as every control text here is.
  const article = HELP_ARTICLES.find((one) => one.id === 'settings-and-the-server');
  assert.ok(article !== undefined, 'the settings article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    assert.ok(said.includes('*This side keeps its own settings — set the other side\'s value from a window on that side.*'),
      `the ${language} settings article never says why the other side's CLI path and folder box are not shown while each side keeps its own settings`);
  }
});

test('every language says the MCP server does not create a missing named data folder either (names and a missing root, story 3)', () => {
  // research/PLAN_names_and_a_missing_root.md: the paid **Check** is not started, the server's own modes stop, and a client
  // that starts the server gets one that refuses every tool naming the folder. `COAI_DATA_DIR` and **Check** are English
  // in every language — a variable and a control — so they are what all five are asked for.
  const article = HELP_ARTICLES.find((one) => one.id === 'where-your-data-lives');
  assert.ok(article !== undefined, 'the data article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const words of ['**Check**', '`COAI_DATA_DIR`']) {
      assert.ok(said.includes(words), `the ${language} data article never says ${words} — that the MCP server makes no missing named folder is undocumented there`);
    }
  }
});

test('every language names the Team server tab where the help lists the tabs of the log and the spending tab points at it', () => {
  // The same blind spot as the chat test above: bodyFor marks a MISSING translation, not a stale one, and the old
  // help promised a "Show the whole company" button that no longer exists (todo/PLAN_team_usage_by_person.md, D6).
  // The tab's label is English in every language, as every control name here is, so it is the string all five carry.
  const named = `**${TEAM_TAB_LABEL}**`;
  for (const id of ['the-rounds-log', 'what-each-ai-has-used', 'team-servers']) {
    const article = HELP_ARTICLES.find((one) => one.id === id);
    assert.ok(article !== undefined, `the ${id} article has been renamed, and this test is now asserting nothing`);
    for (const language of HELP_LANGUAGES) {
      const said = Object.values(bodyFor(article, language).body).join(' ');
      assert.ok(said.includes(named), `the ${language} ${id} article never names the ${TEAM_TAB_LABEL} tab — stale rather than missing`);
      assert.ok(!said.includes('Show the whole company'), `the ${language} ${id} article still promises the removed Company toggle`);
    }
  }
});

test('every language says what the Team server tab shows from a newer server — names, last seen, ~$, the chart — and what an older one says', () => {
  // Epic 3 of todo/PLAN_team_usage_by_person.md. The control names are English in every language, as everywhere here,
  // and the version is read from the one constant the tab prints, so a release that moves it moves the help's check too.
  const article = HELP_ARTICLES.find((one) => one.id === 'the-rounds-log');
  assert.ok(article !== undefined, 'the rounds-log article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const named of ['**last seen**', '**~$**', '**≥**', '**launches per day**', '**The numbers**', `needs Team server ≥ ${TEAM_SERVER_WITH_PEOPLE}`]) {
      assert.ok(said.includes(named), `the ${language} rounds-log article never says “${named}” — stale rather than missing`);
    }
  }
});

test('every language says the Team server tab shows the server\'s own rounds, the runs without a round apart, and count unavailable for an older server', () => {
  // Story 5.2 of research/PLAN_every_round_is_counted.md: the tab's Vendors column gains a Rounds block counted by the SERVER
  // over 5 h / 24 h / 7 d. The block's words are English in every language, as every control name here is.
  const article = HELP_ARTICLES.find((one) => one.id === 'the-rounds-log');
  assert.ok(article !== undefined, 'the rounds-log article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const named of ['**Rounds**', '**5 h**', '**24 h**', '**7 d**', '**runs without a round**', '**budget refusals**', '*count unavailable*']) {
      assert.ok(said.includes(named), `the ${language} rounds-log article never says “${named}” — stale rather than missing`);
    }
  }
});

test('every language says the spending tab prices each line at its own model and marks a floor ≥', () => {
  // Story 2.5 of research/PLAN_every_round_is_counted.md: the tab now prices line by line and shows `≥` when a line could not
  // be priced. Same blind spot as above — a translation a release out of date is not a MISSING one — so the one string
  // every language carries, the mark and its example figure, is asked for in all five.
  const article = HELP_ARTICLES.find((one) => one.id === 'what-each-ai-has-used');
  assert.ok(article !== undefined, 'the spending article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const named of ['**≥**', '`≥ ~$2.40`']) {
      assert.ok(said.includes(named), `the ${language} spending article never says “${named}” — stale rather than missing`);
    }
  }
});

test('every language says the Rounds block comes first on the spending tab, and that a count nobody has is words, never 0', () => {
  // Stories 2.2–2.4 of research/PLAN_every_round_is_counted.md: the tab's FIRST block counts rounds per vendor row over
  // 5 h / 24 h / 7 d, and a read that failed (an older coai-mcp, a database that would not open) says *count unavailable*
  // rather than drawing a zero. The block's own words are English in every language, as every control name here is.
  const article = HELP_ARTICLES.find((one) => one.id === 'what-each-ai-has-used');
  assert.ok(article !== undefined, 'the spending article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const named of ['**Rounds**', '*count unavailable*', '**5 h**', '**7 d**', '--round-counts-merged', '--round-counts']) {
      assert.ok(said.includes(named), `the ${language} spending article never says “${named}” — stale rather than missing`);
    }
    // `--round-counts` is a prefix of `--round-counts-merged`, so the loop above cannot tell the fallback from the merged call: ask again with the merged one removed.
    assert.ok(said.replaceAll('--round-counts-merged', '').includes('--round-counts'), `the ${language} spending article names --round-counts-merged but never the single-store fallback --round-counts`);
  }
});

test('every language says the stores are counted together, names launches per round, and no longer says the other side is never counted', () => {
  // E6.S4 of todo/PLAN_the_round_counter_tail_E6.md: the Rounds block counts this side and the other side (Windows / WSL)
  // TOGETHER, from a snapshot the other side's coai-mcp writes after every round; a side that could not be counted is *not
  // included* with the reason; and a new column, launches per round. The block's words are English in every language, as every
  // control name here is. The stale sentence is a different sentence in each language, so each is named.
  const stale: Readonly<Record<string, string>> = {
    en: 'it is never opened across the boundary', de: 'er wird nie über die Grenze hinweg geöffnet',
    es: 'nunca se abre a través de la frontera', ru: 'через границу оно никогда не открывается',
    uk: 'через межу воно ніколи не відкривається',
  };
  const article = HELP_ARTICLES.find((one) => one.id === 'what-each-ai-has-used');
  assert.ok(article !== undefined, 'the spending article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const named of ['counted together', 'launches per round', 'round-counts-snapshot.json', '*not included*', '*as of*']) {
      assert.ok(said.includes(named), `the ${language} spending article never says “${named}” — stale rather than missing`);
    }
    assert.ok(stale[language] !== undefined, `${language} has no stale phrase on record — add the one its article used`);
    assert.ok(!said.includes(stale[language]!), `the ${language} spending article still says “${stale[language]}”: the other side is counted now`);
  }
});

test('every language says a probe sits beside the rounds as its own kind, and that every paid launch is its own ledger line', () => {
  // Story 3.3 of research/PLAN_every_round_is_counted.md: `coai-mcp --probe-api --model` writes a line per paid completion,
  // shown on the Rounds block as **probe** and never as a round; and a repair, a follow-up, a retry and a rotated
  // Team-server attempt each write a line of their own, so a vendor's runs count them. The command and the kind's name
  // are English in every language, as every control name here is.
  const article = HELP_ARTICLES.find((one) => one.id === 'what-each-ai-has-used');
  assert.ok(article !== undefined, 'the spending article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const named of ['**probe**', '--probe-api --model', '`turn`']) {
      assert.ok(said.includes(named), `the ${language} spending article never says “${named}” — stale rather than missing`);
    }
  }
});

test('no language still says the product ships no price table — every one names the list the default price comes from', () => {
  // Untrue since the list prices (research/PLAN_models_card_prices_every_row.md): a model is priced at its public list
  // price unless a rate is typed, so "leave it empty and it stays a dash" sent a reader to type a rate the tab no
  // longer needs. The stale sentence is a different sentence in each language, so each is named; the list's own name is
  // the one word all five share.
  const stale: Readonly<Record<string, string>> = {
    en: 'ships no price table', de: 'keine Preistabelle', es: 'no incluye tabla de precios',
    ru: 'Прайс-лист продукт не поставляет', uk: 'Прайс-листа цей продукт навмисно не постачає',
  };
  const article = HELP_ARTICLES.find((one) => one.id === 'what-each-ai-has-used');
  assert.ok(article !== undefined, 'the spending article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    assert.ok(stale[language] !== undefined, `${language} has no stale phrase on record — add the one its article used`);
    assert.ok(!said.includes(stale[language]!), `the ${language} spending article still says “${stale[language]}”, which has been untrue since the list prices`);
    assert.ok(said.includes('OpenRouter'), `the ${language} spending article never names the list the default price comes from`);
  }
});

test('every language’s chat article names both copy controls and the reserved reply tag', () => {
  // The same blind spot as the test above, on the change that introduced a SECOND copy control. Three
  // English strings every language has to carry: the two labels, whose difference is the entire point
  // of renaming one of them, and the fence tag, which is the only thing the extension recognises — a
  // reader whose help omits it never learns how to make a model produce one, and the feature is
  // invisible to them. (codex, the plan round.)
  const article = HELP_ARTICLES.find((one) => one.id === 'chat-with-other-ai');
  assert.ok(article !== undefined, 'the chat article has been renamed, and this test is now asserting nothing');

  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    // DERIVED from the renderer, not retyped: a list a test repeats will not notice the next control
    // added beside it, and would stay green while a language stopped covering the page.
    for (const named of [COPY_ANSWER, ...BLOCK_CONTROL_TERMS]) {
      assert.ok(
        said.includes(named),
        `the ${language} chat article never says “${named}”, so a reader of it cannot use the control `
        + 'or cannot make a model produce the block it is for — stale rather than missing, which nothing else here can see',
      );
    }
  }
});

interface Manifest {
  contributes: {
    commands: Array<{ command: string; title: string }>;
    configuration: { properties: Record<string, unknown> };
  };
}

const manifest = JSON.parse(
  fs.readFileSync(path.join(__dirname, '..', '..', 'package.json'), 'utf8'),
) as Manifest;

/** Every English word of every article, lowercased — the corpus a reader actually gets. */
const corpus = HELP_ARTICLES.map((a) => Object.values(a.en).join(' '))
  .join(' ')
  .toLowerCase();

/** A menu title as prose: no trailing ellipsis, no parenthetical aside. */
function asProse(title: string): string {
  return title
    .replace(/(\.\.\.|…)\s*$/u, '')
    .replace(/\s*\(.*?\)\s*$/u, '')
    .trim()
    .toLowerCase();
}

/**
 * The help says it in different words. The phrase IS the assertion: rewrite the article and drop
 * the phrase, and this goes red rather than quietly losing the coverage.
 */
const ALIAS: Record<string, string> = {
  // `coai.editRoles` and `coai.editChatPresets` need no alias since E5.2: the pages they opened are
  // gone, and the Settings tab's article names the three by their titles as the redirects they are for one release.
  'coai.copyConfigBlock': 'copy the mcp config block',
  'coai.copyClaudeSnippet': 'copy the claude.md snippet',
  'coai.showRounds': 'show review rounds',
  // Its title is one word that every article uses, so the title alone would pass whether or not the gear
  // was ever explained — the phrase is the article's own.
  'coai.openSettings': 'the gear beside the help button',
  // The panel section and the page are both called *Notifications*; nothing in the product says
  // "show notifications" to a person, and an article written to satisfy this test rather than to
  // be read is the thing an alias exists to avoid.
  'coai.showNotifications': 'every message this extension has shown you',
  // It is hidden from the palette (`when: false`), because from there it would act on a list that is
  // not open. The help therefore describes what the KEYBINDING does rather than naming a command a
  // reader can never type — which is exactly what an alias is for.
  'coai.forgetPickedConversation': 'forgets the conversation under the cursor',
};

/** Why a command needs no article. A sentence, on the record — never an empty string. */
const SELF_EVIDENT: Record<string, string> = {
  'coai.help': 'It opens this help. An article explaining how to open the thing you are reading would be a joke at the reader’s expense.',
  'coai.refreshSessions': 'It is the refresh button on the title bar of the “Saved sessions” view, which says what it lists in its first row; the view has no article before the real pass of epoch 4 E2 story s4 writes one.',
  'coai.createSession': 'It is the plus button on the title bar of the “Saved sessions” view; it asks three questions (host entry, session name, an optional Claude session id), creds asks you before it opens the terminal, and coai saves the session in its own storage only after the terminal opened; the view has no article before the real pass of epoch 4 E2 story s4 writes one.',
  'coai.attachSession': 'It is the play button on a session row of the “Saved sessions” view, hidden from the command palette because it needs the row; the view has no article before the real pass of epoch 4 E2 story s4 writes one.',
  'coai.resumeSession': 'It is the continue button on a session row of the “Saved sessions” view, hidden from the command palette because it needs the row; the view has no article before the real pass of epoch 4 E2 story s4 writes one.',
  'coai.removeSession': 'It is the “Remove the session” entry of the menu of a session row of the “Saved sessions” view, hidden from the command palette because it needs the row; after you confirm it ends the tmux session through creds and removes coai’s own record only when the session ended or was not there (a row a creds entry also saves loses coai’s record only), and never deletes a creds entry; the view has no article yet (issue #1141).',
  'coai.endSession': 'It is the “End the tmux session” entry of the menu of a session row of the “Saved sessions” view, hidden from the command palette because it needs the row; it asks first, ends the tmux session through creds, and keeps the row (issue #1141).',
  'coai.excludeSession': 'It is the minus button on a session row of the “Saved sessions” view, hidden from the command palette because it needs the row: the row greys out and “Resume the sessions under this row” skips it (issue #1141).',
  'coai.includeSession': 'It is the plus button on an excluded session row of the “Saved sessions” view, hidden from the command palette because it needs the row: it undoes the minus (issue #1141).',
  'coai.resumeAllSessions': 'It is the button on a VM row or a user row of the “Saved sessions” view, hidden from the command palette because it needs the row: it resumes the sessions under that row one after another and says what it did in one notice (issue #1141).',
  'coai.cancelSessionsWait': 'It is the cancel button on a row that says “Waiting for your answer in creds”; the row itself tells the person to use it, and the command is hidden from the command palette.',
  // The pages built on the kit (v2 epoch 4 E4): the command of a page needs no article, because the page says what it is for in its own title and its buttons say what they do.
  'coai.openPage': 'It is hidden from the palette: it takes the id of a page (prompts or plans) as its argument, opens Settings on that tab, and a menu entry or another command gives it one, so there is nothing for a reader to type.',
  'coai.openPromptsPage': 'It opens Settings on the Prompts & Commands tab, which lists every text coai sends to a model or gives to the main AI, with its size, and says on the tab itself what each button does.',
  'coai.showPlans': 'It opens Settings on the Plans tab, which shows every plan of the open folders as a tree with a status and a progress, and says on the tab itself what each chip and button does.',
};

const SETTING_ALIAS: Record<string, string> = {
  'coai.bugzModel': 'ranking model',
  'coai.bugzServer': 'review bugs',
  'coai.chatPrompt': 'the prompt the passage travels with',
  'coai.chatPromptChoice': 'which of your saved prompts a chat opens with',
  'coai.chatModelName': 'which of its models answers',
  'coai.phrases': 'a list of sentences you keep',
  'coai.chatPromptPresets': 'your saved prompts, each with a name',
  'coai.chatModelPresets': 'your saved models, each with a name',
  'coai.chatLanguage': 'the language the other ai answers in',
  'coai.chatAutoSend': 'whether it sends at once or waits',
  'coai.chatModel': 'which model a chat opens on',
  'coai.vendors': 'every model this side can use',
  'coai.teamServers': 'a team server is the other way to get a reviewer',
  'coai.planPrices': 'subscription prices',
  'coai.onExhausted': 'when the rounds run out',
  'coai.maxConcurrency': 'reviewers at once',
  'coai.maxPerProvider': 'per vendor',
  'coai.reviewerTimeoutMinutes': 'reviewer timeout',
  'coai.roundTimeoutMinutes': 'a whole round',
  'coai.rounds': 'rounds',
  'coai.thresholds': 'passes at or under',
  'coai.roleEnabled': 'its **active** tick in **reviews › roles & prompts**',
  'coai.codeWorkspace': 'what a reviewer gets',
  'coai.credsKey': 'credsfordevs config key',
  'coai.roles': 'the roles you add are your own',
  'coai.uiScale': 'text size',
  'coai.textTone': 'text tone',
  'coai.helpLanguage': 'language switch',
  // The three gate switches. They shipped undeclared, so this guard never saw them: a setting that
  // VS Code does not know about is a setting nothing checks the help for either.
  // Issue #117: the switch names the caller's own strongest model now, and the three models are chosen
  // per kind of assistant — the key keeps its historical name.
  // Issue #131: the article names both choices and says what neither of them is.
  'coai.perSideSettings': 'separate settings for each side',
  // research/PLAN_paths_per_side.md E2.3: the switch, by the label Setup › This side gives it.
  'coai.pathFieldsPerSide': 'path fields per side',
  // The consultant's five. The caller map and each cap is a setting of its own, so each one is
  // covered by the words the article actually uses for it.
  'coai.consultants': 'who a stuck ai asks',
  'coai.consultTurns': 'turns per consultation',
  'coai.consultCallsPerSession': 'calls per session',
  'coai.consultIdleMinutes': 'close an idle consultation after, minutes',
  'coai.consultEnabled': 'let an ai use cons',
  // The question consultant's eight (todo/PLAN_question_consultant.md, S4), by the tab's own labels.
  'coai.qconsultEnabled': 'let an ai ask consask first',
  'coai.qconsultRows': 'who answers',
  'coai.qconsultPrompts': 'base prompts',
  'coai.qconsultRoots': 'folders a disk row may read',
  'coai.vibeHomesDirectory': 'vibe and kimi homes folder',
  // E4.S1 of research/PLAN_data_folder_backup.md: the two backup settings, by the words the backup article uses for them.
  'coai.backupDirectory': 'choose the backup folder',
  'coai.backupSchedule': 'every 12 hours',
  // E6 of PLAN_kimi_and_vibe_on_linux.md (DL6): the Kimi card's tick-box, by its own label, said in the choose-reviewers article.
  'coai.kimiAllowNetworkSignIn': 'allow a kimi sign-in on network storage',
  'coai.qconsultRowMinutes': 'minutes one row may run',
  'coai.qconsultQuestionsPerSession': 'questions per session',
  // The storage pair (issue #115). Their article is the one a person reaches for after reinstalling
  // an operating system, which is the moment these two settings exist for.
  'coai.dataDirectory': 'where your data lives',
  'coai.dataSide': 'a name for this installation',
  // The one that only bites when two installations share a person: the other side's consultants and rounds are in a folder this window
  // does not read unless it is named.
  'coai.alsoWatchDataDirectories': 'data folders of other installations',
  // The model catalog's one-time move (PLAN_one_model_catalog.md E1.3): the marker and the backup, both written by
  // the extension, by the words the article uses for them.
  'coai.catalogMigration': 'moved into the catalog',
  'coai.migratedFrom': 'a copy of them as they were',
  // The chat presets' move (E4.6a): its record.
  'coai.chatPresetsMoved': 'remembers which chat presets moved',
  // The one-time reset of When the rounds run out to Auto (E2.S2): the witness the extension writes, by the words the gate
  // article uses for it — the words S3's own sentence keeps.
  'coai.onExhaustedResetToAuto': 'reset to auto once',
};

test('every command is described in the help, or declared self-evident with a reason', () => {
  for (const { command, title } of manifest.contributes.commands) {
    if (SELF_EVIDENT[command] !== undefined) {
      assert.ok(SELF_EVIDENT[command]!.length > 20, `${command}: the reason must be a sentence`);
      continue;
    }
    const alias = ALIAS[command];
    const needle = alias ?? asProse(title);
    assert.ok(
      corpus.includes(needle),
      `${command} ("${title}") is in no article. Write one, add an ALIAS for the words the help uses, or declare it SELF_EVIDENT with a reason.`,
    );
  }
});

test('every setting is described in the help', () => {
  for (const key of Object.keys(manifest.contributes.configuration.properties)) {
    const needle = SETTING_ALIAS[key];
    assert.ok(needle !== undefined, `${key} has no SETTING_ALIAS — add the words the help uses for it.`);
    assert.ok(corpus.includes(needle), `${key}: the help no longer says "${needle}".`);
  }
});

test('the aliases are honest: nothing declared covered by a phrase nobody wrote', () => {
  for (const [command, phrase] of Object.entries(ALIAS)) {
    assert.ok(corpus.includes(phrase), `${command}: ALIAS phrase "${phrase}" is in no article.`);
  }
});

test('the first four articles are what a person does in their first ten minutes', () => {
  // The order is the whole navigation: a reader who opens help after installing the extension
  // should find "install the server" at the top, not alphabetically somewhere in the middle.
  assert.deepEqual(
    HELP_ARTICLES.slice(0, 4).map((a) => a.id),
    ['install-the-server', 'choose-reviewers', 'teach-your-ai', 'the-gate'],
  );
});

test('every article carries all five sections in every language it claims', () => {
  for (const article of HELP_ARTICLES) {
    for (const language of HELP_LANGUAGES) {
      const { body } = bodyFor(article, language);
      for (const [section, text] of Object.entries(body)) {
        // A title is a title; the five ANSWERS are what have to be substantial. Holding a title
        // to the same floor was the first version of this test, and it failed on a good title.
        const floor = section === 'title' ? 10 : 60;
        assert.ok(
          text.trim().length > floor,
          `${article.id}/${language}: "${section}" is missing or too short to be an answer`,
        );
      }
    }
  }
});

test('article ids are unique, because a lookup returns the first match', () => {
  const ids = HELP_ARTICLES.map((a) => a.id);
  assert.equal(new Set(ids).size, ids.length);
});

/**
 * The fallback is honest, which is exactly why it needs a test of its own.
 *
 * <p>{@link bodyFor} answers an untranslated article with the English body and a visible note, so
 * every test above passes whether or not a translation exists. That is right for a reader and
 * wrong for a build: a new article would quietly become English-only in four languages and
 * nothing would say so.</p>
 */
test('every article exists in every language the switch offers', () => {
  const missing: string[] = [];
  for (const article of HELP_ARTICLES) {
    for (const language of HELP_LANGUAGES) {
      if (language !== 'en' && bodyFor(article, language).fallback) {
        missing.push(`${article.id}/${language}`);
      }
    }
  }
  assert.deepEqual(missing, [], `untranslated: ${missing.join(', ')}`);
});

test('a translation is a translation, not the English text pasted across', () => {
  for (const article of HELP_ARTICLES) {
    for (const language of HELP_LANGUAGES) {
      if (language === 'en') {
        continue;
      }
      const { body } = bodyFor(article, language);
      assert.notEqual(
        body.whatItIs.trim(),
        article.en.whatItIs.trim(),
        `${article.id}/${language}: the body is the English one, so the fallback would have been more honest`,
      );
    }
  }
});

test('every language says the logs move, not only English', () => {
  // `bodyFor` marks a translation that is MISSING and says nothing about one that is BEHIND, which
  // is this repository's own recorded trap — the audit-log article was a release out of date in four
  // languages and nothing caught it. The five were edited together when the logs started moving
  // (2026-09-15); this is what catches the next change that forgets one. (codex, plan round.)
  const article = HELP_ARTICLES.find((one) => one.id === 'where-your-data-lives');
  assert.ok(article !== undefined, 'the storage article has been renamed, and this asserts nothing');

  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} storage article is missing, so a reader gets English`);
    assert.match(
      Object.values(body).join(' '),
      // Two alphabets. The Russian and Ukrainian articles say "логи", which a Latin-only pattern
      // reads as an absence — the first version of this test did exactly that and accused a
      // translation that was perfectly correct.
      /log|лог/iu,
      `the ${language} storage article never mentions the logs, so a reader of it moves their data `
      + 'believing the logs stayed behind — or does not know to look for them',
    );
  }
});

test('every language says what a Vibe question row reads, that its web prompt is refused, and that it runs on Windows and WSL2 (S3 of PLAN_vibe_and_kimi_runtimes.md, E3 of PLAN_kimi_and_vibe_on_linux.md)', () => {
  // Vibe reads only its working folder (M-V11): none is an empty folder, disk a COPY of the folders, web unmeasured and so
  // refused, and every Vibe cell is Windows or WSL2 (D18, lifted for WSL2 by DL1). bodyFor marks a MISSING translation, not a stale one, so each language
  // is asked for the names a person meets on the page — English in every language, as every control name here is.
  const article = HELP_ARTICLES.find((one) => one.id === 'the-question-consultant');
  assert.ok(article !== undefined, 'the question consultant article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    const said = Object.values(body).join(' ');
    assert.equal(fallback, false, `the ${language} question consultant article is missing`);
    for (const word of ['**Mistral Vibe**', '**none**', '**disk**', '**web**', 'Windows', 'WSL2', '`AGENTS.md`']) {
      assert.ok(said.includes(word), `the ${language} question consultant article never says ${word} — a Vibe row is undocumented there`);
    }
  }
});

/**
 * The phrase each language's `the-rounds-log` article uses for each reason code the gauge words know
 * (`REASON_CODES`, from `gaugeWords.ts` — the source of truth). Two codes share a phrase where the article says them as one
 * clause (a reading is missing or stale). A code with no phrase here fails the test below: a new reason must be written
 * into every language's article before it ships.
 */
const REASON_PHRASES: Record<string, Readonly<Record<string, string>>> = {
  en: {
    'too-few-readings': 'fewer than two readings',
    'percent-did-not-rise': 'the percentage has not risen yet',
    'window-reset': 'the window reset',
    'stale-reading': 'a reading is missing or stale',
    'missing-reading': 'a reading is missing or stale',
    'run-without-round': 'a launch sent no round id',
    'no-rounds': 'no round ran between the readings',
    'local-capture-deferred': 'a local codex card says this machine does not read the gauge',
  },
  de: {
    'too-few-readings': 'weniger als zwei Lesungen',
    'percent-did-not-rise': 'der Prozentwert ist noch nicht gestiegen',
    'window-reset': 'das Fenster wurde zurückgesetzt',
    'stale-reading': 'eine Lesung fehlt oder ist veraltet',
    'missing-reading': 'eine Lesung fehlt oder ist veraltet',
    'run-without-round': 'ein Start schickte keine Runden-ID',
    'no-rounds': 'zwischen den Lesungen lief keine Runde',
    'local-capture-deferred': 'eine lokale codex-Karte sagt, dass diese Maschine die Anzeige nicht liest',
  },
  es: {
    'too-few-readings': 'menos de dos lecturas',
    'percent-did-not-rise': 'el porcentaje aún no ha subido',
    'window-reset': 'la ventana se reinició',
    'stale-reading': 'falta una lectura o está anticuada',
    'missing-reading': 'falta una lectura o está anticuada',
    'run-without-round': 'un lanzamiento no envió id de ronda',
    'no-rounds': 'no corrió ninguna ronda entre las lecturas',
    'local-capture-deferred': 'una tarjeta local de codex dice que esta máquina no lee el indicador',
  },
  ru: {
    'too-few-readings': 'меньше двух чтений',
    'percent-did-not-rise': 'процент ещё не поднялся',
    'window-reset': 'окно сбросилось',
    'stale-reading': 'чтения нет или оно устарело',
    'missing-reading': 'чтения нет или оно устарело',
    'run-without-round': 'запуск не прислал id раунда',
    'no-rounds': 'между чтениями не было раунда',
    'local-capture-deferred': 'локальная карточка codex говорит, что эта машина датчик не читает',
  },
  uk: {
    'too-few-readings': 'менше двох читань',
    'percent-did-not-rise': 'відсоток ще не зріс',
    'window-reset': 'вікно скинулося',
    'stale-reading': 'читання немає або воно застаріле',
    'missing-reading': 'читання немає або воно застаріле',
    'run-without-round': 'запуск не надіслав id раунду',
    'no-rounds': 'між читаннями не було раунду',
    'local-capture-deferred': 'локальна картка codex каже, що ця машина датчик не читає',
  },
};

// The two phrases that are not a reason code: the replacement for "launches from an older extension", and a line the
// server wrote before it read the round id.
const ROUNDS_ARTICLE_PHRASES: Record<string, readonly string[]> = {
  en: ['whose client sent no round id', 'before it read the round id'],
  de: ['deren Client keine Runden-ID schickte', 'älter als 0.49.0 oder ein anderer Aufrufer der API des Servers oder eine Zeile', 'bevor er die Runden-ID las'],
  es: ['cuyo cliente no envió id de ronda', 'antes de leer el id de ronda'],
  ru: ['чей клиент — coai-mcp до 0.49.0', 'до того, как прочитал id раунда'],
  uk: ['без id раунду', 'ще не прочитавши id раунду'],
};

// Wordings a back-translation review found ambiguous or wrong. Each must stay gone: the joined clause made the
// last reason read as part of the one before it, and the old terms named a unit or a version loosely.
const STALE_ROUNDS_PHRASES: Record<string, readonly string[]> = {
  en: ['launches from an older extension'],
  de: ['keine Runde oder ein Start ohne', 'Starts einer älteren Erweiterung'],
  es: ['lecturas o un lanzamiento sin', 'llamador de la API', 'lo envió sin id de ronda'],
  ru: ['раунда или запуск без', 'старше 0.49.0', 'запуски от старого расширения', 'клиент его не прислал'],
  uk: ['раунду або запуск без', 'старший за 0.49.0', 'запуски від старого розширення'],
};

const STALE_USAGE_PHRASES: Record<string, readonly string[]> = {
  en: ['a Team server attempt moved to another account each write one', 'is not yet split'],
  de: ['und ein Versuch des Team servers, der auf ein anderes Konto wechselte, schreiben je eine', 'noch nicht aufgeteilt', 'Die Protokollzeile einer Team-server-Zeile', 'wo eine Zeile mehr als einen Start', 'die mittlere Ausgabe pro Start', 'ihres Jobs'],
  es: ['y un intento del Team server que pasó a otra cuenta escriben', 'aún no se divide'],
  ru: ['итог её задания', 'где в строке может быть', 'и попытка Team server, переведённая на другой аккаунт, пишут', 'пока не разделено'],
  uk: ['підсумок його завдання', 'де в рядку може бути', 'складає виправлення', 'й спроба Team server, переведена на інший обліковий запис, пишуть', 'поки не розділене'],
};

test('EveryLanguagesRoundsArticle_NamesEveryReasonTheGaugeWordsKnow (the rounds labels plan, story 1.5)', () => {
  const article = HELP_ARTICLES.find((one) => one.id === 'the-rounds-log');
  assert.ok(article !== undefined, 'the rounds article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const phrases = ROUNDS_ARTICLE_PHRASES[language];
    assert.ok(phrases !== undefined, `the test has no phrases for ${language}, so it would assert nothing there`);
    const reasons = REASON_PHRASES[language];
    assert.ok(reasons !== undefined, `the test maps no reason phrases for ${language}, so it would assert nothing there`);
    const { body, fallback } = bodyFor(article, language);
    const said = Object.values(body).join(' ');
    assert.equal(fallback, false, `the ${language} rounds article is missing`);
    assert.ok(REASON_CODES.length > 0, 'REASON_CODES is empty, so no reason is checked');
    for (const code of REASON_CODES) {
      const reason = reasons[code];
      assert.ok(reason !== undefined, `reason code "${code}" has no ${language} phrase in REASON_PHRASES — a reason the gauge words know is not mapped, so no article can be checked for it — add it to REASON_PHRASES in src_vs_code/src/test/helpCoverage.test.ts`);
      assert.ok(said.includes(reason), `the ${language} rounds article never says "${reason}" (reason "${code}") — a reader cannot learn that reason; add it to the article, or fix REASON_PHRASES in src_vs_code/src/test/helpCoverage.test.ts`);
    }
    for (const phrase of phrases) {
      assert.ok(said.includes(phrase), `the ${language} rounds article never says "${phrase}" — a reader cannot learn that reason; add it to the article, or fix ROUNDS_ARTICLE_PHRASES in src_vs_code/src/test/helpCoverage.test.ts`);
    }
  }
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const stale of STALE_ROUNDS_PHRASES[language] ?? []) {
      assert.ok(!said.includes(stale), `the ${language} rounds article still says "${stale}" — a wording the back-translation review rejected`);
    }
  }
});

const FOLLOW_UP_PHRASE: Record<string, string> = {
  en: 'has its own line, but its usage may include the first launch',
  de: 'hat eine eigene Zeile, doch ihr Verbrauch kann den des ersten Starts',
  es: 'tiene su propia línea, pero su uso puede incluir el del primer lanzamiento',
  ru: 'есть своя строка, но её расход может включать расход первого запуска',
  uk: 'має власний рядок, але його витрата може містити витрату першого запуску',
};

const PER_LAUNCH_PHRASE: Record<string, string> = {
  en: 'per launch',
  de: 'pro Start',
  es: 'por lanzamiento',
  ru: 'на запуск',
  uk: 'на запуск',
};

test('EveryLanguagesUsageArticle_SaysTheMedianIsPerLaunch (the rounds labels plan, story 1.5)', () => {
  const article = HELP_ARTICLES.find((one) => one.id === 'what-each-ai-has-used');
  assert.ok(article !== undefined, 'the usage article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const phrase = PER_LAUNCH_PHRASE[language];
    assert.ok(phrase !== undefined, `the test has no phrase for ${language}, so it would assert nothing there`);
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} usage article is missing`);
    assert.ok(
      Object.values(body).join(' ').includes(phrase),
      `the ${language} usage article never says "${phrase}" — it still names the median's unit as the recorded turn only`,
    );
    const said = Object.values(body).join(' ');
    const followUp = FOLLOW_UP_PHRASE[language];
    assert.ok(followUp !== undefined && said.includes(followUp), `the ${language} usage article never says "${followUp}" — the antigravity follow-up is described as unsplit, or not at all`);
    for (const stale of STALE_USAGE_PHRASES[language] ?? []) {
      assert.ok(!said.includes(stale), `the ${language} usage article still says "${stale}" — a wording the back-translation review rejected`);
    }
  }
});

/** The three reasons a consult line carries no id, in each language's own words (E3.S4): the field's arrival, the check, the refusal. */
const ID_LESS_REASONS: Record<string, readonly string[]> = {
  en: ['written before the consultation field existed', 'consultant **Check**', 'refused before its launch'],
  de: ['bevor es das Beratungsfeld gab', '**Check** des Beraters', 'vor ihrem Start abgelehnt'],
  es: ['antes de que existiera el campo de consulta', '**Check** del consultor', 'rechazada antes de su lanzamiento'],
  ru: ['до появления поля консультации', '**Check** консультанта', 'отклонённая до запуска'],
  uk: ['до появи поля консультації', '**Check** консультанта', 'відхилена до запуску'],
};

test('every language says consultation money is per consultation, and what the label says for older lines', () => {
  // E3.S4 of todo/PLAN_the_round_counter_tail_E3.md: the Rounds block divides a consult line's money by CONSULTATIONS
  // (the new `consultation` field), and a window holding a line without one says *per consultation (some lines per turn)*.
  // The label's words are English in every language, as every control name here is.
  const article = HELP_ARTICLES.find((one) => one.id === 'what-each-ai-has-used');
  assert.ok(article !== undefined, 'the spending article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const said = Object.values(bodyFor(article, language).body).join(' ');
    for (const named of ['*per consultation*', '*per consultation (some lines per turn)*']) {
      assert.ok(said.includes(named), `the ${language} spending article never says “${named}” — stale rather than missing`);
    }
    assert.ok(!said.includes('older lines per turn'), `the ${language} spending article still says the label is “older lines per turn” — it is false for a check and a refused consultation`);
    for (const reason of ID_LESS_REASONS[language] ?? []) {
      assert.ok(said.includes(reason), `the ${language} spending article never names the reason “${reason}” a consult line carries no id`);
    }
  }
});

test('S5.7.6 theQuestionConsultantHelpNamesKimiInFiveLanguages: a Kimi row, the tick, the disabled web prompt, Windows and WSL2', () => {
  // E5.7 decision 5. A Kimi row stands in a copy of each folder (disk) or an empty folder (none), and on BOTH it can read this machine:
  // Grep and Glob read the disk directly (M-K6) — so the tick is on and cannot be taken off. Nothing has measured Kimi on the web. The
  // names a person meets on the page are English in every language, so each language is asked for them inside its Kimi paragraph.
  const article = HELP_ARTICLES.find((one) => one.id === 'the-question-consultant');
  assert.ok(article !== undefined, 'the question consultant article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    const said = Object.values(body).join('\n\n');
    assert.equal(fallback, false, `the ${language} question-consultant article is missing`);
    const at = said.indexOf('**Kimi Code**');
    assert.ok(at >= 0, `the ${language} question-consultant article does not mention Kimi`);
    const kimi = said.slice(at, said.indexOf('\n\n', at) < 0 ? undefined : said.indexOf('\n\n', at));
    for (const word of ['**none**', '**disk**', '**Can read this machine**', '**web**', 'Windows', 'WSL2', 'Vibe']) {
      assert.ok(kimi.includes(word), `the ${language} question-consultant article's Kimi row never says ${word}: ${kimi}`);
    }
  }
});

test('S5.7.6 (decision e) every language says a Kimi consult turn can time out behind a Kimi review, and is then interrupted and resumable', () => {
  // E5.3 decision e: the consultant's launches take the same sign-in gate as a round's Kimi reviewers, and the wait is inside the turn's
  // timeout. A turn that times out there is *interrupted* — the sidebar reads *resumable* — as any killed turn is. Stated, not hidden.
  const article = HELP_ARTICLES.find((one) => one.id === 'the-consultant');
  assert.ok(article !== undefined, 'the consultant article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} consultant article is missing`);
    const paragraphs = Object.values(body).join('\n\n').split('\n\n');
    const told = paragraphs.find((one) => one.includes('Kimi') && one.includes('*interrupted*') && one.includes('*resumable*'));
    assert.ok(told !== undefined, `the ${language} consultant article never says a Kimi consult turn that waits behind a Kimi review can time out, *interrupted* and *resumable*`);
  }
});

test('S3-T11 every language’s chat article says what Add does for the skip list', () => {
  // The ids, the button and `settings.json` are not translated; the sentence about a workspace or folder list is, so it is asked for
  // by a word of its own in each language. Each language's E1 sentence (only `coai.askFromTerminal`, "add it to your list") is named
  // as gone: a translation cannot be matched by one English phrase.
  const article = HELP_ARTICLES.find((one) => one.id === 'chat-with-other-ai');
  assert.ok(article !== undefined, 'the chat article has been renamed, and this test is now asserting nothing');
  const workspaceWord: Record<string, string> = { en: 'workspace or a folder', de: 'Workspace oder einen Ordner', es: 'espacio de trabajo o una carpeta', ru: 'рабочей области или папки', uk: 'робочої області або теки' };
  const epochOne: Record<string, string> = {
    en: 'to bring it back.',
    de: 'um sie zurückzuholen.',
    es: 'para recuperarlo.',
    ru: 'чтобы вернуть его.',
    uk: 'щоб повернути його.',
  };
  assert.deepEqual(Object.keys(workspaceWord).sort(), [...HELP_LANGUAGES].sort(), 'a help language has no workspace wording named here');

  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} chat article is missing, so a reader of it gets English`);
    const text = Object.values(body).join(' ');
    const where = `the ${language} chat article does not say what Add does`;
    assert.ok(text.includes('`coai.askFromTerminal`') && text.includes('`coai.goToFromTerminal`'), `${where}: it does not name both ids`);
    assert.ok(text.includes('**Add**'), `${where}: it never names the button`);
    assert.ok(text.includes(workspaceWord[language]), `${where}: it does not say a workspace or folder list is not changed`);
    assert.ok(text.includes('`settings.json`') && text.includes('*Preferences: Open User Settings (JSON)*'), `${where}: it does not name the user settings.json for adding the ids by hand`);
    assert.ok(!text.includes(epochOne[language]), `${where}: it still has the E1 sentence that only names coai.askFromTerminal`);
  }
});

test('A4-T17: the accounts list has an article in all five languages with five sections each, and every language names the command and its two title buttons', () => {
  const article = HELP_ARTICLES.find((one) => one.id === 'ai-accounts-and-usage');
  assert.ok(article !== undefined, 'the article ai-accounts-and-usage does not exist');
  assert.ok(article.en.title.includes('AI accounts and usage'), 'the English title does not name the command');

  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `untranslated: ai-accounts-and-usage/${language}`);
    for (const [section, text] of Object.entries(body)) {
      assert.ok(text.trim().length > (section === 'title' ? 10 : 60), `ai-accounts-and-usage/${language}: "${section}" is too short to be an answer`);
    }
    const said = Object.values(body).join(' ');
    for (const word of ['**AI accounts and usage**', '**Refresh now**', '**Stop the round**', '**Allow reading**']) {
      assert.ok(said.includes(word), `the ${language} article never names ${word}`);
    }
  }
});

// ─────────── E1.S5 of the accounts plan: the documents ───────────
// The control names are English in every language, so the articles can be asked for them. A sentence that a translation says in its own
// words is asked for by a phrase of that language, named here: an English phrase would pass a file that was never translated.

const accountsArticleText = (language: (typeof HELP_LANGUAGES)[number], id: string): string => {
  const article = HELP_ARTICLES.find((one) => one.id === id);
  assert.ok(article !== undefined, `the article ${id} has been renamed, and this test is now asserting nothing`);
  const { body, fallback } = bodyFor(article, language);
  assert.equal(fallback, false, `untranslated: ${id}/${language}`);

  return Object.values(body).join(' ');
};

/** The sentence of the chat article that said a host is asked once at its first read: gone, in every language. */
const ASKED_ONCE: Readonly<Record<string, string>> = {
  en: 'The first time for each host you are asked once',
  de: 'Beim ersten Mal wird für jeden Host einmal gefragt',
  es: 'La primera vez que se usa un host se le pregunta una sola vez',
  ru: 'Для каждого хоста вас спросят один раз при первом чтении',
  uk: 'Для кожного хоста вас запитають один раз під час першого читання',
};

/** The sentence that said the reads change nothing on the machine, as every language had it. The usage read of Claude Code writes its own files, so it is no longer said so. */
const CHANGE_NOTHING: Readonly<Record<string, string>> = {
  en: 'They only read: they change nothing on that machine',
  de: 'Sie ändern nichts auf dem anderen Rechner',
  es: 'no cambian nada en esa máquina',
  ru: 'ничего не меняют на той машине',
  uk: 'нічого не змінюють на тій машині',
};

/** The clause of the parent's entry 1.2 (S1's W3): a "Not this host" is kept on the side of the machine where it was given. */
const KEPT_ON_ITS_SIDE: Readonly<Record<string, string>> = {
  en: 'is kept on the side of this machine where you gave it',
  de: 'wird auf der Seite dieses Rechners gespeichert, auf der Sie es gegeben haben',
  es: 'se guarda en el lado de esta máquina donde lo dio',
  ru: 'хранится на той стороне этой машины, где вы его дали',
  uk: 'зберігається на тому боці цієї машини, де ви його дали',
};

test('A5-T1: every language’s accounts article names its controls, the setting and jq', () => {
  for (const language of HELP_LANGUAGES) {
    const text = accountsArticleText(language, 'ai-accounts-and-usage');
    for (const word of ['**AI accounts and usage**', '**Refresh now**', '**Stop the round**', '**Not this host**', '**Allow reading**', '**Withdraw the permission**', 'jq']) {
      assert.ok(text.includes(word), `the ${language} accounts article never names ${word}`);
    }
    for (const word of ['**Claude Code**', '**Codex**', '**Antigravity**', '`codex app-server`', '`agy -p /quota`', '`~/.claude`']) {
      assert.ok(text.includes(word), `the ${language} accounts article does not say what is read on each program, or what Claude Code writes (${word})`);
    }
  }
});

test('A5-T2: every language’s chat article says the answer covers the accounts, what Forget does, and on which side a refusal is kept', () => {
  for (const language of HELP_LANGUAGES) {
    const text = accountsArticleText(language, 'chat-with-other-ai');
    assert.ok(text.includes('**CoAI: hosts read over ssh**'), `the ${language} chat article never names the hosts command`);
    assert.ok(text.includes('**AI accounts and usage**'), `the ${language} chat article does not say that its answer covers the AI accounts`);
    assert.ok(text.includes('**Allow reading**') && text.includes('**Withdraw the permission**'), `the ${language} chat article does not name the one permission and its withdrawal`);
    assert.ok(text.includes('**Forget**'), `the ${language} chat article does not say what Forget does`);
    assert.ok(text.includes(KEPT_ON_ITS_SIDE[language] as string), `the ${language} chat article does not say that a refusal is kept on the side where it was given, and lifted from any window of that side`);
    assert.ok(!text.includes(ASKED_ONCE[language] as string), `the ${language} chat article still says a host is asked once, at its first read`);
  }
});

test('A5-T3: no language’s chat article still says the reads change nothing on that machine', () => {
  for (const language of HELP_LANGUAGES) {
    const text = accountsArticleText(language, 'chat-with-other-ai');
    assert.ok(!text.includes(CHANGE_NOTHING[language] as string), `the ${language} chat article still has the sentence that the reads change nothing on the machine`);
  }
});

/** The clause that says the one permission covers the hosts opened later (E2S5-T3), as each language has it. */
const OPENED_LATER: Readonly<Record<string, string>> = {
  en: 'the ones open now and the ones you open later',
  de: 'die jetzt offenen und die, die Sie später öffnen',
  es: 'los abiertos ahora y los que abra más tarde',
  ru: 'открытые сейчас и те, что вы откроете позже',
  uk: 'відкриті зараз і ті, що ви відкриєте пізніше',
};

test('E2S5-T3: every language’s chat article says the one permission, that it covers the hosts opened later, and how to withdraw it', () => {
  for (const language of HELP_LANGUAGES) {
    const text = accountsArticleText(language, 'chat-with-other-ai');
    assert.ok(text.includes(OPENED_LATER[language] as string), `the ${language} chat article does not say that the permission covers the hosts opened later`);
    for (const word of ['**Allow reading**', '**Withdraw the permission**', '**Not this host**', '**Read this host again**', '**Forget**']) {
      assert.ok(text.includes(word), `the ${language} chat article never names ${word}`);
    }
  }
});

/** What the retired setting and the cut said, which no help text may keep (E2S5-T2). */
const RETIRED_HELP_WORDS: readonly RegExp[] = [/terminalAccountsAllowNewHosts/u, /Allow new hosts by themselves/u, /Not in this build/u, /accounts reading is off/u];

test('E2S5-T2: no help text in any language names the retired setting, says a host is allowed by itself, or keeps the cut’s "not in this build" sentence', () => {
  for (const language of HELP_LANGUAGES) {
    for (const id of ['ai-accounts-and-usage', 'chat-with-other-ai']) {
      const text = accountsArticleText(language, id);
      for (const word of RETIRED_HELP_WORDS) {
        assert.ok(!word.test(text), `the ${language} ${id} article still says ${String(word)}`);
      }
    }
  }
  assert.ok(RETIRED_HELP_WORDS[0]?.test('x terminalAccountsAllowNewHosts y') === true && RETIRED_HELP_WORDS[2]?.test('Not in this build: x') === true, 'companion: the scan finds a sentence put back');
});
test('E2.S5: every language’s consultant article says that a caller can ask up to three models at once, and names the three controls by their own English labels', () => {
  // The controls' names are English in every language (as every control name here is), so they are the strings all five can be asked for:
  // `bodyFor` marks a translation that is missing, not one written before several models existed.
  const article = HELP_ARTICLES.find((one) => one.id === 'the-consultant');
  assert.ok(article !== undefined, 'the consultant article has been renamed, and this test is now asserting nothing');

  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    assert.equal(fallback, false, `the ${language} consultant article is missing, so a reader of it gets English`);
    const text = Object.values(body).join(' ');
    for (const label of ['**Also ask**', '**Remove**', '**Ask first**', '**Calls per session**']) {
      assert.ok(text.includes(label), `the ${language} consultant article never names ${label}, so a reader of it never learns that a caller can ask several models`);
    }
    assert.ok(/three|трёх|трьох|drei|tres/u.test(text), `the ${language} consultant article does not say how many`);
  }
});

test('E2.S5: the help of a caller’s picker is written for one model or several, and says the call counts once', () => {
  assert.match(HELP.consultCaller, /up to three/u);
  assert.match(HELP.consultCaller, /counts once/u);
  assert.match(HELP.consultCaller, /own fence/u);
});

test('every language says what the Backup block offers, by the controls own English labels (E4.S6 of the data folder backup)', () => {
  // The control names are English in every language, as every control name in this catalogue is, so they are what all five are asked for;
  // `bodyFor` marks a missing translation, not one written before the block existed.
  const article = HELP_ARTICLES.find((one) => one.id === 'backing-up-your-data');
  assert.ok(article !== undefined, 'the backup article has been renamed, and this test is now asserting nothing');
  for (const language of HELP_LANGUAGES) {
    const { body, fallback } = bodyFor(article, language);
    const said = Object.values(body).join(' ');
    assert.equal(fallback, false, `the ${language} backup article is missing`);
    for (const label of ['**Choose…**', '**Back up now**', '**Restore a backup…**', '**Continue this series here**', '**Use it anyway**', '`coai.backupDirectory`', '`coai.backupSchedule`', '`COAI_BACKUP_DIR`', '--repair-rounds', 'restore-by-hand']) {
      assert.ok(said.includes(label), `the ${language} backup article never says ${label}`);
    }
  }
});
