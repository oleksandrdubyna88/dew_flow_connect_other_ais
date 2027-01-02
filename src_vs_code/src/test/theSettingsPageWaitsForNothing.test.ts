import assert from 'node:assert/strict';
import { afterEach, mock, test } from 'node:test';
import { askedSoFar, NEVER, panel, type Page, type Rig, turn, until, words } from './panelRig';
import { runPanel } from './panelPageHarness';
import { DISCOVERY_KEY } from '../chatDiscovery';
import type { PanelState } from '../panelView';

/**
 * The Settings page is there at once (issue #1291). It used to wait for about twenty reads, one after another: CLIs, the network, files on a slow disk. These run
 * the real provider on a world whose slow things answer when the test says.
 */

const row = (id: string, runtime: string, more: object = {}): object => ({ id, runtime, name: id, enabled: true, plan: true, code: true, model: '', baseUrl: '', executablePath: '', pricePerMillionIn: 0, pricePerMillionOut: 0, ...more });
const VENDORS = [row('codex', 'codex', { model: 'my-codex-model' }), row('anti', 'antigravity', { model: 'my-agy-model' }), row('claude', 'claude'), row('vibe', 'vibe'), row('mine', 'local', { model: 'my-local-model' })];

let rig: Rig | undefined;
afterEach(() => { rig?.provider.dispose(); });

/** The newest document, run: its own script over the controls it drew. */
const run = (page: Page): ReturnType<typeof runPanel> => runPanel({} as PanelState, { html: page.documents.at(-1)! });

const last = (page: Page): string => words(page.documents.at(-1) ?? '');

/** The place of one control in the newest document. */
const has = (page: Page, id: string): boolean => (page.documents.at(-1) ?? '').includes(` id="${id}"`);

async function turns(count: number): Promise<void> {
  for (let one = 0; one < count; one += 1) {
    await turn();
  }
}

/** The repaint that joins what has landed. */
async function shows(page: Page, text: string): Promise<void> {
  await until(text, () => last(page).includes(text));
}

test('CRITICAL: with every read hanging, the first page is there, says what it is reading, and nothing untrue', async () => {
  rig = panel(() => NEVER, { vendors: VENDORS });
  const page = rig.openSettings();
  await until('the first page', () => page.documents.length > 0);

  const text = last(page);
  for (const said of ['Reading which coai-mcp is installed', 'Reading which version is published', 'Reading the list of models', 'Reading the roles', 'reading the version']) {
    assert.ok(text.includes(said), `${said} is not on the page`);
  }
  for (const untrue of [/is not installed/i, /could not be read/i, /did not answer/i, /version not read/i, /no longer offered/i, /\bgone\b/i, /Install coai-mcp/, /no model list/i, /no engine/i]) {
    assert.equal(untrue.exec(text)?.[0], undefined);
  }
  for (const model of ['my-codex-model', 'my-agy-model', 'my-local-model']) {
    assert.ok(page.documents.at(-1)!.includes(`<option value="${model}" selected>`), `${model} is not the chosen one`);
  }
  assert.equal(has(page, 'consultPrompt'), false, 'a prompt nobody has read must not be a box somebody can save over');
});

test('CRITICAL: a part that answers fills its own place while the others still hang', async () => {
  rig = panel((what) => (what.startsWith('net:') && what.includes('/releases') ? '[{"tag_name":"mcp-v99.1.0","draft":false,"prerelease":false}]' : NEVER), { vendors: VENDORS });
  const page = rig.openSettings();
  await shows(page, '99.1.0 is published');

  assert.ok(last(page).includes('Reading the list of models'));
  assert.ok(last(page).includes('Reading which coai-mcp is installed'));
});

test('CRITICAL: a changed setting is shown and settled while every read hangs, and it starts none of them again', async () => {
  rig = panel(() => NEVER, { vendors: VENDORS, consultTurns: 2 });
  const page = rig.openSettings();
  await until('the first page', () => page.documents.length > 0);
  const before = askedSoFar().length;
  page.say({ type: 'setting', key: 'consultTurns', value: 7, seq: 1, doc: 'd' });
  await until('settled', () => page.posted.some((one) => one['type'] === 'settled' && one['seq'] === 1 && one['ok'] === true));

  assert.equal(run(page).controls.find((one) => one.dataset['setting'] === 'consultTurns')?.value, '7');
  assert.deepEqual(askedSoFar().slice(before).filter((what) => !/notif|notices|health/.test(what)), []);
});

test('CRITICAL: a prompt that was just saved is not replaced by a read that began before it', async () => {
  let answer: (text: string) => void = () => undefined;
  const old = new Promise<string>((resolve) => { answer = resolve; });
  let reads = 0;
  rig = panel((what) => (what === 'file:data/prompts/consult.md' && (reads += 1) === 1 ? old : undefined), { vendors: VENDORS });
  const page = rig.openSettings();
  await until('the prompt is being read', () => askedSoFar().includes('file:data/prompts/consult.md'));
  page.say({ type: 'setting', key: 'consultPrompt', value: 'the words I just typed', seq: 2, doc: 'd' });
  await until('saved', () => page.posted.some((one) => one['type'] === 'settled' && one['seq'] === 2));
  answer('the older words of the file');
  await until('the box of the prompt', () => has(page, 'consultPrompt'));

  assert.ok(page.documents.at(-1)!.includes('>the words I just typed</textarea>'));
  assert.ok(!page.documents.some((one) => one.includes('the older words of the file')));
});

test('CRITICAL: a prompt file that cannot be read is said, and is never an empty box', async () => {
  let readable = true;
  rig = panel((what) => (what !== 'file:data/prompts/consult.md' ? undefined : readable ? 'my own words' : new Error('EIO')), { vendors: VENDORS });
  const page = rig.openSettings();
  await until('the prompt', () => (page.documents.at(-1) ?? '').includes('>my own words</textarea>'));
  readable = false;
  void rig.provider.renderAfresh();

  await shows(page, 'This prompt file could not be read');
  assert.equal(has(page, 'consultPrompt'), false);
});

test('CRITICAL: the models the chat was given before stay while one list cannot be read and the other never answers, also after the time limit', async () => {
  rig = panel((what) => (what.includes('models_cache') ? new Error('EIO') : NEVER), { vendors: VENDORS });
  await rig.memory.update(DISCOVERY_KEY, { codex: [{ id: 'c-1', label: 'C 1' }], agy: [{ id: 'a-1', label: 'A 1' }], catalogs: {} });
  const page = rig.openSettings();
  await until('the first page', () => page.documents.length > 0);
  mock.timers.tick(60_000);
  await until('the page after the limit', () => !last(page).includes('Reading the list of models'));

  const kept = rig.memory.get(DISCOVERY_KEY) as { codex: { id: string }[]; agy: { id: string }[] };
  assert.deepEqual([kept.codex.map((one) => one.id), kept.agy.map((one) => one.id)], [['c-1'], ['a-1']]);
});

test('CRITICAL: an answer never repaints under a control somebody is in, however long they stay; leaving it draws the answer', async () => {
  let answer: (text: string) => void = () => undefined;
  const list = new Promise<string>((resolve) => { answer = resolve; });
  rig = panel((what) => (what.startsWith('run:agy') && what.includes('models') ? list : NEVER), { vendors: VENDORS });
  const page = rig.openSettings();
  await until('the first page', () => page.documents.length > 0);
  page.say({ type: 'focus', editing: true, id: 'model-anti', start: 0, end: 0 });
  const before = page.documents.length;
  answer('a-new-model\tA New Model\n');
  await turns(100);
  mock.timers.tick(45_000); // past the half minute after which a repaint that is wanted asks the page and lands
  await turns(100);
  assert.equal(page.documents.length, before, 'the document was replaced under an open dropdown');

  page.say({ type: 'focus', editing: false });
  await until('the list', () => (page.documents.at(-1) ?? '').includes('a-new-model'));
});
