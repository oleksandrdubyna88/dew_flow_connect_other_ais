import assert from 'node:assert/strict';
import { afterEach, mock, test } from 'node:test';

import { NEVER } from './panelRig';
import { CATALOG, teamWorld, updating, withOperation, type World } from './teamServerPageWorld';
import type { Catalog } from '../teamServerApi';

/**
 * The CLIs and the model lists of a Team server, changed from Setup › Team servers (issue #1292): the real panel and the real page against a made-up server.
 */

let world: World | undefined;
afterEach(() => { world?.rig.provider.dispose(); });

const open = async (catalog?: Catalog): Promise<World> => {
  world = await teamWorld(catalog);
  await world.shows('CLIs on this server');
  await world.shows('⬆ 0.181.0');

  return world;
};

/** The controls that change something on the server. */
const changing = (one: World): readonly string[] => one.browser.labels().filter((label) => /^(Update|Try again|Go back|Save the|Make default|Add$|[▸▾])/.test(label));

test('CRITICAL: an update is asked for once, its steps are drawn in place while it runs, and then its end', async () => {
  const { browser, server, shows, page, rest } = await open();
  assert.deepEqual(changing(world!).slice(0, 2), ['Update', 'Go back to 0.179.0'], 'only codex is behind');
  await rest();
  const documents = page.documents.length;
  server.answer = () => { server.catalog = withOperation(updating()); return { status: 202, body: updating() }; };
  browser.press('Update');
  await shows('Started by mia@garden.example');
  assert.equal(browser.button('Go back to 0.179.0').disabled, true);

  for (const [step, words] of [['downloading', 'Downloading'], ['trying', 'Trying one review']] as const) {
    server.catalog = withOperation(updating({ step }));
    mock.timers.tick(3_000);
    await world!.until(words, () => browser.tab().querySelector('.ts-steps .now')?.textContent === words);
  }
  const ended = new Date(Date.now()).toISOString();
  const codex = { ...CATALOG.vendors[1]!, health: { cliFound: true, version: '0.181.0', note: '' } };
  server.catalog = withOperation(updating({ step: 'done', to: '0.181.0', endedUtc: ended }), { ...CATALOG, vendors: [CATALOG.vendors[0]!, codex, CATALOG.vendors[2]!] });
  mock.timers.tick(3_000);
  await shows('One review was tried with it.');

  assert.deepEqual(server.asked.map((one) => [one.method, one.route, one.body]), [['POST', 'api/clis/codex/update', undefined]]);
  assert.equal(browser.labels().includes('Update'), false, 'nothing is behind any more');
  assert.equal(page.documents.length, documents, 'the page was loaded again under the person');
  const looks = server.looks;
  mock.timers.tick(30_000);
  await rest();
  assert.equal(server.looks, looks, 'a finished update is still being watched');
});

test('CRITICAL: an update that somebody began before this page was opened is shown and watched, and nothing else can be begun', async () => {
  const { browser, server, shows } = await open(withOperation(updating({ by: 'noah@garden.example', step: 'checking' })));
  await shows('Started by noah@garden.example');
  assert.deepEqual(['Update', 'Go back to 0.179.0'].map((label) => browser.button(label).disabled), [true, true]);

  server.catalog = withOperation(updating({ step: 'failed', reason: 'The new version does not start on this server.', endedUtc: new Date(Date.now()).toISOString() }));
  mock.timers.tick(3_000);
  await shows('The new version does not start on this server. 0.180.0 stays in use.');
  assert.equal(browser.button('Try again').disabled, false);
});

const { manage: _none, platform: _unsaid, modelsRevision: _old, ...OLD } = CATALOG;
const OFF = 'This server is changed only on its own machine. An operator can allow it with Coai:RemoteManagement=true.';
const NOTHING_CHANGES: readonly (readonly [string, Catalog, string])[] = [
  ['somebody who is no admin', { ...CATALOG, isAdmin: false, manage: { models: false, modelsNote: '', clis: false, clisNote: '' } }, 'Only an admin of this server can update a CLI or change the models.'],
  ['a server from before this', OLD, 'This server is too old to be changed from here.'],
  ['a server whose operator has not allowed it', { ...CATALOG, manage: { models: false, modelsNote: OFF, clis: false, clisNote: OFF } }, 'set Coai__RemoteManagement=true for the server'],
];

for (const [who, catalog, words] of NOTHING_CHANGES) {
  test(`CRITICAL: ${who}: the versions are shown, the reason is said, and no control that the server would refuse`, async () => {
    world = await teamWorld(catalog);
    await world.shows(words);
    await world.shows('⬆ 0.181.0');

    assert.ok(world.browser.text().includes('2.1.358'));
    assert.deepEqual(changing(world), []);
  });
}

test('CRITICAL: nothing is sent before Save; Save sends the ticks in order with the revision, and the next Save the new one', async () => {
  const { browser, server, shows, rest } = await open();
  browser.press('▸ codex (GPT): 2 offered');
  await shows('Save the codex list');
  assert.equal(browser.button('Save the codex list').disabled, true);

  browser.box('gpt-6.3-astra').click();
  await rest();
  assert.equal(browser.box('gpt-6.3-mini').disabled, true, 'the last ticked model can be taken away');
  browser.type('gpt-6.4-astra');
  browser.press('Add');
  await rest();
  browser.press('Make default');
  await rest();
  assert.deepEqual(server.asked, []);

  const saved = ['gpt-6.4-astra', 'gpt-6.3-mini'];
  const save = (models: readonly string[], modelsRevision: string): void => {
    server.answer = () => {
      server.catalog = { ...server.catalog, modelsRevision, vendors: server.catalog.vendors.map((one) => (one.id === 'codex' ? { ...one, models } : one)) };

      return { status: 200, body: { models, modelsRevision } };
    };
  };
  save(saved, 'R2');
  browser.press('Save the codex list');
  await shows('List saved at');
  browser.box('gpt-6.3-mini').click();
  await rest();
  save(['gpt-6.4-astra'], 'R3');
  browser.press('Save the codex list');
  await shows('codex (GPT): 1 offered');

  assert.deepEqual(server.asked, [
    { method: 'PUT', route: 'api/vendors/codex/models', body: { models: saved, revision: 'R1' } },
    { method: 'PUT', route: 'api/vendors/codex/models', body: { models: ['gpt-6.4-astra'], revision: 'R2' } },
  ]);
});

/** The same server after somebody else offered one model more. */
const byAnother: Catalog = { ...CATALOG, modelsRevision: 'R2', vendors: CATALOG.vendors.map((one) => (one.id === 'codex' ? { ...one, models: [...one.models, 'gpt-6.4-mini'] } : one)) };
const MOVED = 'This list was changed after you opened it: gpt-6.4-mini was added. Your ticks are kept.';

test('CRITICAL: a list that somebody else changed is not overwritten: the save is refused, the ticks stay, and the page says what came', async () => {
  const { browser, server, shows, rest } = await open();
  browser.press('▸ codex (GPT): 2 offered');
  await shows('Save the codex list');
  browser.box('gpt-6.3-mini').click();
  await rest();
  server.catalog = byAnother;
  server.answer = () => ({ status: 409, body: { error: 'the model lists changed', reason: 'stale_revision', models: byAnother.vendors[1]!.models, modelsRevision: 'R2' } });
  browser.press('Save the codex list');
  await shows(MOVED);

  assert.deepEqual(browser.ticked(), ['gpt-6.3-astra']);
  browser.press('Save the codex list');
  await world!.until('the second save', () => server.asked.length === 2);
  assert.deepEqual(server.asked.map((one) => one.body), [{ models: ['gpt-6.3-astra'], revision: 'R1' }, { models: ['gpt-6.3-astra'], revision: 'R2' }]);
});

test('CRITICAL: what one list learns from a refusal does not let another list be saved over a change that nobody has seen', async () => {
  const { browser, server, shows, rest } = await open();
  for (const [fold, list] of [['▸ claude: 2 offered', 'claude'], ['▸ codex (GPT): 2 offered', 'codex']] as const) {
    browser.press(fold);
    await shows(`Save the ${list} list`);
  }
  browser.box('sonnet').click();
  await rest();
  server.catalog = byAnother;
  const { looks } = server;
  let answerCatalog = (): void => undefined;
  server.silence = new Promise((done) => { answerCatalog = done; });
  server.answer = () => ({ status: 409, body: { error: 'the model lists changed', reason: 'stale_revision', models: ['opus', 'sonnet'], modelsRevision: 'R2' } });
  browser.press('Save the claude list');
  await world!.until('the refusal', () => server.looks > looks);
  browser.box('gpt-6.3-mini').click();
  await rest();
  browser.press('Save the codex list');
  await world!.until('the second save', () => server.asked.length === 2);

  assert.deepEqual(server.asked[1]!.body, { models: ['gpt-6.3-astra'], revision: 'R1' });
  answerCatalog();
  await shows(MOVED);
});

test('CRITICAL: a change by somebody else that arrives with the catalog is said before the person saves over it', async () => {
  const { browser, server, shows, rest, rig } = await open();
  browser.press('▸ codex (GPT): 2 offered');
  await shows('Save the codex list');
  browser.box('gpt-6.3-mini').click();
  await rest();
  server.catalog = byAnother;
  mock.timers.tick(61_000);
  void rig.provider.renderAfresh();

  await shows(MOVED);
  assert.deepEqual(browser.ticked(), ['gpt-6.3-astra']);
  assert.deepEqual(server.asked, []);
});

test('CRITICAL: a broken vendors.json and a server that does not answer are said, and the ticks stay', async () => {
  const { browser, server, shows, rest } = await open();
  browser.press('▸ codex (GPT): 2 offered');
  await shows('Save the codex list');
  browser.box('gpt-6.3-mini').click();
  await rest();
  server.answer = () => ({ status: 409, body: { error: 'vendors.json cannot be read: line 4. Repair vendors.json on the server first; nothing was saved', reason: 'file_invalid', models: [], modelsRevision: '' } });
  browser.press('Save the codex list');
  await shows('Repair vendors.json on the server first; nothing was saved. The server still uses its last good list. Your ticks are kept.');
  assert.deepEqual(browser.ticked(), ['gpt-6.3-astra']);

  server.answer = () => NEVER;
  browser.press('Save the codex list');
  await shows('Saving…');
  assert.equal(browser.button('Update').disabled, false, 'a save holds up the rest of the card');
});

test('CRITICAL: a name being typed, its caret and the focus stay while the card around them is drawn anew', async () => {
  const { browser, server, shows } = await open(withOperation(updating({ step: 'downloading' })));
  browser.press('▸ codex (GPT): 2 offered');
  await shows('Save the codex list');
  browser.type('gpt-6.4-a');
  browser.name().setSelectionRange(3, 5);
  const before = browser.name();
  server.catalog = withOperation(updating({ step: 'checking' }));
  mock.timers.tick(3_000);
  await world!.until('the next step', () => browser.tab().querySelector('.ts-steps .now')?.textContent === 'Checking');

  assert.notEqual(browser.name() === before, true, 'the card was not drawn anew, so nothing was tested');
  assert.deepEqual([browser.name().value, browser.document.activeElement === browser.name(), browser.name().caret], ['gpt-6.4-a', true, [3, 5]]);
});
