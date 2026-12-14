import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join, sep } from 'node:path';
import { test, type TestContext } from 'node:test';
import type { Plugin } from 'esbuild';

import { CHAT_REASON, chatRow, overridePath, PromptsHost, RESTORED_TEXT, SAVED_TEXT, UPDATE_THE_SERVER, type Message, type PromptsPorts, type RunResult } from '../promptsPageHost';
import type { DomElement } from './pageDom';
import { runPage, type PageRun } from './runPage';

/**
 * The Prompts and Commands page, RUN (v2 epoch 4 E4 s3 t1 to t3). The page is `pages/prompts.ts`, bundled and minified as `npm run bundle` bundles it and run against a DOM; the host is
 * `src/promptsPageHost.ts` run against a fake disk and a fake server. Nothing here reads the source text of the page for behaviour.
 *
 * <p><b>The recorded answers.</b> `fixtures/prompts-json.json` and `fixtures/commands-json.json` are the output of `coai-mcp --prompts-json` and `--commands-json` (the server of this branch, a fresh
 * data directory, 2026-12-05). Fifteen prompts and six commands were kept, covering every facet, an editable and a read-only prompt, a long text and a prompt with a dot in its id; the texts
 * of the kept rows were cut to 120 characters, and every size, estimate and mark is as the server wrote it.</p>
 *
 * <p><b>WHAT THE TEST SAW WHEN THE BEHAVIOUR WAS REMOVED.</b> Every behaviour has a second test that builds the page again with one line of its source taken out (a plugin of this file; in memory,
 * nothing written) and requires the SAME scenario to fail on it. The sentence the scenario failed with is written into the result of that test (`# ...` under its name), so the result says
 * what was seen without the behaviour; the scenarios run again on every `npm test`.</p>
 */

const FIXTURES = join(process.cwd(), 'src', 'test', 'fixtures');
const PROMPTS_TEXT = readFileSync(join(FIXTURES, 'prompts-json.json'), 'utf8');
const COMMANDS_TEXT = readFileSync(join(FIXTURES, 'commands-json.json'), 'utf8');

type Json = Record<string, unknown>;
const promptsJson = (): { prompts: Json[]; longBytes: number } => JSON.parse(PROMPTS_TEXT) as { prompts: Json[]; longBytes: number };

const PRESETS = [{ id: 'p1', name: 'My opener', text: 'Please read the diff first.' }, { id: 'p2', name: 'Long preset', text: 'x'.repeat(3100) }];

/** The prompt with one row changed, as the server answers after a person saved an override for it: the source, the text and the sizes follow the file. */
function withOverride(id: string, text: string): string {
  const data = promptsJson();
  const bytes = Buffer.byteLength(text, 'utf8');
  data.prompts = data.prompts.map((row) => (row.id === id ? { ...row, source: 'override', override: text, overrideBytes: bytes, effective: text, effectiveBytes: bytes, tokensEstimate: Math.ceil(bytes / 4), long: bytes > data.longBytes } : row));

  return JSON.stringify(data);
}

// ---------------------------------------------------------------------------------------------------------------------------------------------- the host

interface Fakes {
  readonly ports: PromptsPorts;
  readonly runs: string[][];
  readonly disk: Map<string, string>;
  readonly removed: string[];
  readonly copied: string[];
  opened: number;
  /** What `--prompts-json` and `--commands-json` answer; a test replaces them. */
  prompts: () => RunResult | Promise<RunResult>;
  commands: () => RunResult | Promise<RunResult>;
  failWrite: boolean;
}

/** A server that reads its overrides from `disk` the way the real one does, a disk, a clipboard. */
function fakes(): Fakes {
  const state: Fakes = {
    runs: [], disk: new Map(), removed: [], copied: [], opened: 0, failWrite: false,
    prompts: () => ({ code: 0, output: overridesOf(state.disk) }),
    commands: () => ({ code: 0, output: COMMANDS_TEXT }),
    ports: {
      run: async (args) => { state.runs.push([...args]); return args[0] === '--prompts-json' ? state.prompts() : state.commands(); },
      presets: () => PRESETS,
      dataDir: () => '/data',
      write: async (path, text) => { if (state.failWrite) { throw new Error('disk is full'); } state.disk.set(path, text); },
      remove: async (path) => { state.removed.push(path); state.disk.delete(path); },
      copy: async (text) => { state.copied.push(text); },
      openSetting: async () => { state.opened += 1; },
    },
  };

  return state;
}

function overridesOf(disk: Map<string, string>): string {
  let output = PROMPTS_TEXT;
  for (const [path, text] of disk) {
    output = withOverrideFrom(output, path.replace('/data/prompts/', '').replace(/\.md$/, ''), text);
  }

  return output;
}

function withOverrideFrom(output: string, id: string, text: string): string {
  const data = JSON.parse(output) as { prompts: Json[]; longBytes: number };
  const bytes = Buffer.byteLength(text, 'utf8');
  data.prompts = data.prompts.map((row) => (row.id === id ? { ...row, source: 'override', override: text, effective: text, effectiveBytes: bytes, tokensEstimate: Math.ceil(bytes / 4), long: bytes > data.longBytes } : row));

  return JSON.stringify(data);
}

/** What a host sent, in order. */
async function say(host: PromptsHost, message: Message): Promise<Message[]> {
  const sent: Message[] = [];
  await host.handle(message, (one) => { sent.push(one); });

  return sent;
}

const rowOf = (data: Message, list: 'prompts' | 'commands', id: string): Json | undefined => ((data[list] as Record<string, Json[]> | null)?.[list] ?? []).find((row) => row.id === id);

test('ready: the host starts both reader modes as a program with an argument list, and sends the prompts, the commands and the chat presets as rows with the facet chat', async () => {
  const world = fakes();
  const sent = await say(new PromptsHost(world.ports), { type: 'ready' });

  assert.deepEqual([...world.runs].sort(), [['--commands-json'], ['--prompts-json']]);
  assert.equal(sent.length, 1);
  const data = sent[0] as Message;
  assert.equal(data.type, 'data');
  assert.deepEqual(data.problems, { prompts: '', commands: '' });
  assert.equal((data.prompts as { prompts: unknown[] }).prompts.length, 15);
  assert.equal((data.commands as { commands: unknown[] }).commands.length, 6);
  const chat = data.chat as Json[];
  assert.deepEqual(chat.map((row) => [row.id, row.facet, row.editable, row.reason, row.source]), PRESETS.map((one) => [`chat:${one.id}`, 'chat', false, CHAT_REASON, 'setting']));
  assert.deepEqual(chat.map((row) => [row.effectiveBytes, row.tokensEstimate, row.long]), [[27, 7, false], [3100, 775, true]]);
});

test('exit 64 shows "update the server" for that mode and the other mode still lists; another failure shows its own sentence; none of them is an empty answer', async () => {
  const world = fakes();
  world.prompts = () => ({ code: 64, output: '' });
  const old = (await say(new PromptsHost(world.ports), { type: 'ready' }))[0] as Message;
  assert.equal(old.prompts, null);
  assert.equal((old.problems as Json).prompts, UPDATE_THE_SERVER);
  assert.match(UPDATE_THE_SERVER, /update the server/);
  assert.equal((old.problems as Json).commands, '');
  assert.equal((old.commands as { commands: unknown[] }).commands.length, 6);

  const failing: [string, () => RunResult | Promise<RunResult>, RegExp][] = [
    ['exit 74', () => ({ code: 74, output: '' }), /could not list the prompts: it exited with 74/],
    ['no answer in time', () => ({ code: -1, output: '' }), /did not answer when asked for the prompts/],
    ['not json', () => ({ code: 0, output: 'hello' }), /not a list of the prompts/],
    ['json without the list', () => ({ code: 0, output: '{"commands":[]}' }), /not a list of the prompts/],
    ['no server to run', () => { throw new Error('The server is not installed on this side'); }, /not installed/],
  ];
  for (const [name, answer, sentence] of failing) {
    const one = fakes();
    one.prompts = answer;
    const data = (await say(new PromptsHost(one.ports), { type: 'ready' }))[0] as Message;
    assert.match(String((data.problems as Json).prompts), sentence, name);
    assert.equal(data.prompts, null, name);
  }
});

test('Save writes the override file of that prompt id through the writer, asks the server again, and sends what the server now uses', async () => {
  const world = fakes();
  const host = new PromptsHost(world.ports);
  await say(host, { type: 'ready' });
  const sent = await say(host, { type: 'save', id: 'scout', text: 'My own scout text' });

  assert.deepEqual([...world.disk], [['/data/prompts/scout.md', 'My own scout text']]);
  assert.equal(world.runs.length, 4, 'the server was not asked again after the write');
  assert.deepEqual(sent.map((one) => one.type), ['data', 'note']);
  assert.equal(sent[1]?.text, SAVED_TEXT);
  const row = rowOf(sent[0] as Message, 'prompts', 'scout');
  assert.equal(row?.source, 'override');
  assert.equal(row?.effective, 'My own scout text');
});

test('the answer to a Save or a Restore carries back the ref the page put on it, the refusals too; a request with no ref gets an answer with none', async () => {
  const world = fakes();
  const host = new PromptsHost(world.ports);
  await say(host, { type: 'ready' });
  const saved = await say(host, { type: 'save', id: 'scout', text: 'My own scout text', ref: '7' });
  assert.equal(saved.find((one) => one.type === 'note')?.ref, '7');
  assert.equal(saved.find((one) => one.type === 'data')?.ref, undefined, 'the data message of the host is nobody\'s answer');
  const refused = await say(host, { type: 'save', id: 'ba', text: 'x', ref: '8' });
  assert.equal(refused[0]?.type, 'refused');
  assert.equal(refused[0]?.ref, '8');
  const restored = await say(host, { type: 'restore', id: 'scout' });
  assert.equal('ref' in (restored.find((one) => one.type === 'note') as Message), false);
});

test('a prompt with a dot in its id (coder.codex) is saved to coder.codex.md; an empty part, a path and a reserved name are refused', async () => {
  const world = fakes();
  const host = new PromptsHost(world.ports);
  await say(host, { type: 'ready' });
  await say(host, { type: 'save', id: 'coder.codex', text: 'codex words' });
  assert.deepEqual([...world.disk.keys()], ['/data/prompts/coder.codex.md']);

  for (const id of ['..', '.hidden', 'a..b', 'trailing.', '../x', 'a/b', 'a\\b', '', 'CON', 'con.txt', 'x'.repeat(5) + '/']) {
    assert.equal(overridePath('/data', id), undefined, `"${id}" became a path`);
  }
  assert.equal(overridePath('/data', 'coder.codex'), '/data/prompts/coder.codex.md');
});

test('Restore deletes the file and the row turns back to shipped; an empty text, or only blanks, is a Restore too, never an empty file', async () => {
  const world = fakes();
  const host = new PromptsHost(world.ports);
  await say(host, { type: 'save', id: 'scout', text: 'My own scout text' });
  const restored = await say(host, { type: 'restore', id: 'scout' });

  assert.deepEqual(world.removed, ['/data/prompts/scout.md']);
  assert.equal(world.disk.size, 0);
  assert.equal(restored[1]?.text, RESTORED_TEXT);
  assert.equal(rowOf(restored[0] as Message, 'prompts', 'scout')?.source, 'shipped');

  await say(host, { type: 'save', id: 'scout', text: '  \n ' });
  await say(host, { type: 'save', id: 'scout', text: '' });
  assert.equal(world.disk.size, 0, 'a blank text was written as a file');
  assert.equal(world.removed.length, 3);
});

test('a Save or a Restore for an id the server calls editable false is refused by the host, whatever the page showed, and writes and removes nothing', async () => {
  const world = fakes();
  const host = new PromptsHost(world.ports);
  const refused: [Message, RegExp][] = [
    [{ type: 'save', id: 'ba', text: 'x' }, /no override/],
    [{ type: 'restore', id: 'ba' }, /no override/],
    [{ type: 'save', id: 'plan-assumptions', text: 'x' }, /no invocation selects this lens/],
    [{ type: 'save', id: 'tool:open', text: 'x' }, /not a name a prompt file may have/],
    [{ type: 'save', id: 'server-instructions', text: 'x' }, /not a prompt of the server/],
    [{ type: 'save', id: 'chat:p1', text: 'x' }, /not a name a prompt file may have/],
    [{ type: 'save', id: 'no-such-prompt', text: 'x' }, /not a prompt of the server/],
    [{ type: 'save', id: '../../etc/passwd', text: 'x' }, /not a name a prompt file may have/],
    [{ type: 'save', id: '', text: 'x' }, /not a name a prompt file may have/],
  ];
  for (const [message, sentence] of refused) {
    const sent = await say(host, message);
    assert.equal(sent.length, 1, JSON.stringify(message));
    assert.equal(sent[0]?.type, 'refused');
    assert.match(String(sent[0]?.text), sentence, JSON.stringify(message));
  }
  assert.equal(world.disk.size, 0);
  assert.deepEqual(world.removed, []);
});

/** The cap the server reads an override up to, as the recorded answer carries it (`overrideCapBytes`, the server's `RolePrompts.OverrideCapBytes`). */
const SERVER_CAP = (JSON.parse(PROMPTS_TEXT) as { overrideCapBytes: number }).overrideCapBytes;

test('a text above the cap the SERVER reads is refused before anything is written, naming the limit, and the saved override stays', async () => {
  assert.equal(SERVER_CAP, 64 * 1024, 'the recorded answer carries the server cap');
  const world = fakes();
  const host = new PromptsHost(world.ports);
  const saved = await say(host, { type: 'save', id: 'scout', text: 'The override that works' });
  assert.equal(saved[1]?.text, SAVED_TEXT);
  const file = overridePath('/data', 'scout') ?? '';

  // one byte over: the server would refuse to read it and fall back to the shipped text, so the page must not write it
  const sent = await say(host, { type: 'save', id: 'scout', text: 'x'.repeat(SERVER_CAP + 1) });
  assert.deepEqual(sent.map((one) => one.type), ['refused']);
  assert.match(String(sent[0]?.text), /the server reads an override of at most 64 KiB/);
  assert.match(String(sent[0]?.text), /The text is 64\.0 KiB/);
  assert.equal(world.disk.get(file), 'The override that works', 'the override that worked is still the file');
  // the cap counts BYTES: half the cap in characters of two bytes each, plus one, is over it
  const wide = await say(host, { type: 'save', id: 'scout', text: 'é'.repeat(SERVER_CAP / 2 + 1) });
  assert.equal(wide[0]?.type, 'refused');
  assert.equal(world.disk.get(file), 'The override that works');

  const atCap = await say(host, { type: 'save', id: 'scout', text: 'x'.repeat(SERVER_CAP) });
  assert.equal(atCap[1]?.text, SAVED_TEXT);
  assert.equal(world.disk.get(file)?.length, SERVER_CAP);
});

test('a server answer that names no override cap refuses every save, and writes nothing', async () => {
  const world = fakes();
  world.prompts = () => {
    const data = JSON.parse(overridesOf(world.disk)) as Json;
    delete data.overrideCapBytes;

    return { code: 0, output: JSON.stringify(data) };
  };
  const sent = await say(new PromptsHost(world.ports), { type: 'save', id: 'scout', text: 'short' });

  assert.deepEqual(sent.map((one) => one.type), ['refused']);
  assert.match(String(sent[0]?.text), /did not say how large an override it reads/);
  assert.equal(world.disk.size, 0);
});

test('a disk that cannot be written is told to the page as a sentence, and nothing says it was saved', async () => {
  const world = fakes();
  world.failWrite = true;
  const sent = await say(new PromptsHost(world.ports), { type: 'save', id: 'scout', text: 'x' });

  assert.deepEqual(sent.map((one) => one.type), ['refused']);
  assert.match(String(sent[0]?.text), /override of scout could not be written: disk is full/);
});

test('Copy gives the clipboard the text of that row; a row the host does not know gives it nothing; an unknown message does nothing', async () => {
  const world = fakes();
  const host = new PromptsHost(world.ports);
  await say(host, { type: 'ready' });
  await say(host, { type: 'copy', kind: 'prompt', id: 'scout' });
  await say(host, { type: 'copy', kind: 'command', id: 'tool:open' });
  await say(host, { type: 'copy', kind: 'chat', id: 'chat:p1' });
  await say(host, { type: 'copy', kind: 'command', id: 'scout' });
  await say(host, { type: 'constructor' });
  await say(host, { type: 'openSetting' });

  assert.equal(world.copied.length, 3);
  assert.match(world.copied[0] ?? '', /^# Your role: scout of a coai job/);
  assert.equal(world.copied[2], 'Please read the diff first.');
  assert.equal(world.opened, 1);
});

// ---------------------------------------------------------------------------------------------------------------------------------------------- the page

/** What the host posts when it has read both modes: the recorded answers and two chat presets. */
const dataMessage = (prompts: string = PROMPTS_TEXT, commands: string = COMMANDS_TEXT): Json => ({
  type: 'data', prompts: JSON.parse(prompts), commands: JSON.parse(commands), chat: PRESETS.map((one) => chatRow(one, 3000)), problems: { prompts: '', commands: '' },
});

async function openedPage(plugins: readonly Plugin[] = []): Promise<PageRun> {
  const page = await runPage('prompts', { plugins });
  page.deliver(dataMessage());

  return page;
}

const shown = (element: DomElement): boolean => element.closest('[hidden]') === null;
/** The rows of the table a person sees: of the open tab, not hidden by a search. */
const rows = (page: PageRun): DomElement[] => page.all('tr[data-kit-row]').filter((row) => shown(row) && !row.hidden);
const names = (page: PageRun): string[] => rows(page).map((row) => row.querySelectorAll('td')[0]?.textContent ?? '');
const cell = (row: DomElement, header: string): string => row.querySelectorAll('td').find((td) => td.getAttribute('data-kit-label') === header)?.textContent ?? '(no such cell)';
const rowNamed = (page: PageRun, title: string): DomElement => {
  const found = rows(page).filter((row) => cell(row, 'Name') === title);
  assert.equal(found.length, 1, `${found.length} rows are named "${title}"; the rows are ${names(page).join(', ')}`);

  return found[0] as DomElement;
};
const chip = (page: PageRun, group: string, value: string): DomElement => {
  const found = page.all(`button[data-kit-group="${group}"][data-kit-value="${value}"]`).filter(shown);
  assert.equal(found.length, 1, `${found.length} chips ${group}/${value} are shown`);

  return found[0] as DomElement;
};
const chips = (page: PageRun, values: readonly string[]): string[] => values.map((value) => chip(page, 'facet', value).textContent);
const search = (page: PageRun): DomElement => page.all('input[type="search"]').filter(shown)[0] as DomElement;
const detail = (page: PageRun): DomElement => page.one('.coai-detail');
const inDetail = (page: PageRun, tag: string): DomElement[] => detail(page).querySelectorAll(tag);
const buttons = (page: PageRun): string[] => inDetail(page, 'button').map((one) => one.textContent);
const detailText = (page: PageRun): string => detail(page).textContent;
const open = (page: PageRun, title: string): void => { page.click(rowNamed(page, title)); };
const last = (page: PageRun): Record<string, unknown> | undefined => page.posted.at(-1);

const FACETS = ['gates', 'review', 'documents', 'cons', 'consask', 'chat', 'roles', 'coder'];

// ----- the scenarios: each is run on the real bundle, and again on a bundle with one behaviour removed

function chipsScenario(page: PageRun): void {
  assert.equal(rows(page).length, 17, 'the Prompts tab does not start with the 15 prompts and the 2 chat presets');
  assert.deepEqual(chips(page, FACETS), ['gates 4', 'review 2', 'documents 2', 'cons 1', 'consask 1', 'chat 2', 'roles 3', 'coder 2']);
  assert.equal(chip(page, 'state', 'overridden').textContent, 'overridden 0');

  page.click(chip(page, 'facet', 'roles'));
  assert.deepEqual([...names(page)].sort(), ['The BA', 'The judge', 'The scout']);
  // a chip and the text search work together
  page.type(search(page), 'judge');
  assert.deepEqual(names(page), ['The judge']);
  page.type(search(page), '');
  page.click(chip(page, 'facet', 'coder'));
  page.type(search(page), 'codex');
  assert.deepEqual(names(page), ['The coder (codex)']);
  page.type(search(page), '');
  page.click(chip(page, 'facet', 'roles'));
  page.click(chip(page, 'facet', 'coder'));
  assert.equal(rows(page).length, 17, 'releasing the chips does not show every row');

  // the Commands tab counts its own rows
  page.click(page.button('Commands'));
  assert.equal(rows(page).length, 6);
  assert.deepEqual(chips(page, FACETS), ['gates 2', 'review 0', 'documents 0', 'cons 2', 'consask 0', 'chat 0', 'roles 2', 'coder 0']);
  page.click(page.button('Prompts'));
}

function sortScenario(page: PageRun): void {
  const bytes = (): number[] => rows(page).map((row) => Number(cell(row, 'Bytes')));
  const sorted = [...bytes()].sort((a, b) => b - a);
  assert.deepEqual(bytes(), sorted, 'the table does not start with the biggest text first');
  assert.equal(bytes()[0], 4586);
  page.click(page.all('button[data-kit-sort="bytes"]').filter(shown)[0] as DomElement);
  assert.deepEqual(bytes(), [...sorted].reverse(), 'a second press of the Bytes header does not turn the order round');
}

function longScenario(page: PageRun): void {
  assert.deepEqual(['The judge', 'The BA', 'FeatureReview: Universal', 'Long preset'].map((title) => cell(rowNamed(page, title), 'Long')), ['long', 'long', 'long', 'long']);
  assert.deepEqual(['The scout', 'consask: Projects on this disk', 'My opener'].map((title) => cell(rowNamed(page, title), 'Long')), ['', '', '']);
  // the tokens are an estimate and the cell says so
  assert.equal(cell(rowNamed(page, 'The judge'), 'Tokens (estimate)'), '~827');
  assert.equal(cell(rowNamed(page, 'The judge'), 'Bytes'), '3307');
  assert.equal(cell(rowNamed(page, 'The judge'), 'Source'), 'shipped');
  assert.equal(cell(rowNamed(page, 'My opener'), 'Source'), 'setting');
}

function saveScenario(page: PageRun): void {
  open(page, 'The scout');
  assert.deepEqual(buttons(page), ['Copy', 'Save', 'Cancel', 'Restore']);
  const box = inDetail(page, 'textarea')[0] as DomElement;
  page.type(box, 'My own scout text');
  page.click(page.button('Save'));
  assert.deepEqual(last(page), { type: 'save', id: 'scout', text: 'My own scout text', ref: '1' });

  // the host answered: the server now reads the file, and the row turns to override, with its text and its size
  page.deliver(dataMessage(withOverride('scout', 'My own scout text')));
  page.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '1' });
  assert.equal(cell(rowNamed(page, 'The scout'), 'Source'), 'override');
  assert.equal(cell(rowNamed(page, 'The scout'), 'Bytes'), '17');
  assert.equal(chip(page, 'state', 'overridden').textContent, 'overridden 1');
  assert.equal((inDetail(page, 'textarea')[0] as DomElement).value, 'My own scout text');
  assert.match(detailText(page), /Saved\. The server now uses this text\./);
  assert.match(detailText(page), /Shipped text/);

  page.click(page.button('Restore'));
  assert.deepEqual(last(page), { type: 'restore', id: 'scout', ref: '2' });
  page.deliver(dataMessage());
  page.deliver({ type: 'note', id: 'scout', text: RESTORED_TEXT, ref: '2' });
  assert.equal(cell(rowNamed(page, 'The scout'), 'Source'), 'shipped');
  assert.equal(chip(page, 'state', 'overridden').textContent, 'overridden 0');
  assert.doesNotMatch(detailText(page), /Shipped text/);
}

function capScenario(page: PageRun): void {
  open(page, 'The scout');
  const before = page.posted.length;
  // the cap is the one the SERVER's answer carries (overrideCapBytes), not a number of the page
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'x'.repeat(SERVER_CAP + 1));
  page.click(page.button('Save'));
  assert.equal(page.posted.length, before, 'a text above the cap was posted');
  assert.match(detailText(page), /the server reads an override of at most 64 KiB/);
  assert.match(detailText(page), /The text is 64\.0 KiB/);
  assert.match(detailText(page), /Nothing was saved/);

  // a text of exactly the cap goes to the host, which holds the same number
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'x'.repeat(SERVER_CAP));
  page.click(page.button('Save'));
  assert.equal(page.posted.length, before + 1, 'a text of exactly the cap was not posted');
  assert.equal(String(last(page)?.id), 'scout');

  // an empty text is a restore
  page.type(inDetail(page, 'textarea')[0] as DomElement, '  ');
  page.click(page.button('Save'));
  assert.deepEqual(last(page), { type: 'restore', id: 'scout', ref: '2' });
}

function readOnlyScenario(page: PageRun): void {
  open(page, 'The BA');
  assert.deepEqual(buttons(page), ['Copy'], 'a prompt the server calls editable false has a Save or a Restore');
  assert.equal(inDetail(page, 'textarea').length, 0);
  assert.match(detailText(page), /Read-only: the BA job reads its shipped template and looks up no override/);
  assert.match(detailText(page), /^The BA \(ba\)/);
  page.click(page.button('Copy'));
  assert.deepEqual(last(page), { type: 'copy', kind: 'prompt', id: 'ba' });

  open(page, 'My opener');
  assert.deepEqual(buttons(page), ['Copy', 'Open the setting']);
  assert.match(detailText(page), new RegExp(CHAT_REASON));
  assert.match(detailText(page), /Please read the diff first\./);
  page.click(page.button('Open the setting'));
  assert.deepEqual(last(page), { type: 'openSetting' });

  page.click(page.button('Commands'));
  open(page, 'Server instructions');
  assert.deepEqual(buttons(page), ['Copy'], 'a command has a Save or a Restore');
  assert.match(detailText(page), /A command is a text that coai gives the main AI/);
  page.click(page.button('Copy'));
  assert.deepEqual(last(page), { type: 'copy', kind: 'command', id: 'server-instructions' });
  page.click(page.button('Prompts'));
}

/** A prompt text that is a script tag is shown as that text, never made into an element. */
function textScenario(page: PageRun): void {
  const scripts = page.all('script').length;
  const hostile = '<script>window.hacked = 1</script><img src=x onerror="hacked()">';
  const data = promptsJson();
  data.prompts = data.prompts.map((row) => (row.id === 'ba' ? { ...row, effective: hostile, shipped: hostile } : row));
  page.deliver(dataMessage(JSON.stringify(data)));
  open(page, 'The BA');

  assert.equal((inDetail(page, 'pre')[0] as DomElement).textContent, hostile);
  assert.equal(page.all('script').length, scripts, 'a script element appeared in the page');
  assert.equal(page.all('img').length, 0, 'an img element appeared in the page');
  assert.match((inDetail(page, 'pre')[0] as DomElement).innerHTML, /^&lt;script&gt;window\.hacked = 1&lt;\/script&gt;&lt;img/);
}

// ----- the tests that run the scenarios on the real bundle

test('the chips show their counts for each tab, a chip and the text search work together, and the Commands tab counts its own rows', async () => {
  chipsScenario(await openedPage());
});

test('the table starts with the biggest text first and sorts by size', async () => {
  sortScenario(await openedPage());
});

test('a long text has its mark, the tokens have the sign of an estimate, and a chat preset has the source setting', async () => {
  longScenario(await openedPage());
});

test('Save posts the id and the text, the row turns to override after the host answers, and Restore turns it back', async () => {
  saveScenario(await openedPage());
});

test('a text above the cap the server stated shows the refusal with the number and posts nothing; an empty text is a restore', async () => {
  capScenario(await openedPage());
});

test('a row with editable false, a chat preset and a command have no Save and no Restore, and say why; Copy and the chat preset setting post their messages', async () => {
  readOnlyScenario(await openedPage());
});

test('a prompt text with a script tag is shown as text and never becomes an element', async () => {
  textScenario(await openedPage());
});

test('the page says it waits before the host answers; a failure of the host and a failed mode are sentences, and neither is an empty table', async () => {
  const page = await runPage('prompts');
  assert.deepEqual(page.posted, [{ type: 'ready' }]);
  assert.match(page.text(), /Reading the list from the server/);
  assert.equal(rows(page).length, 0);

  page.deliver({ type: 'data', prompts: null, commands: JSON.parse(COMMANDS_TEXT), chat: [], problems: { prompts: UPDATE_THE_SERVER, commands: '' } });
  assert.doesNotMatch(page.text(), /Reading the list/);
  assert.match(page.text(), /update the server/);
  assert.equal(rows(page).length, 0, 'the Prompts tab drew rows from nothing');
  assert.equal(page.all('table').filter(shown).length, 0, 'an empty table is shown in place of the sentence');
  page.click(page.button('Commands'));
  assert.equal(rows(page).length, 6);

  page.deliver({ type: 'failed', text: 'This page could not finish that request.' });
  assert.match(page.text(), /could not finish that request/);
  page.deliver({ type: 'nothing-known' });
  page.deliver('not an object');
  page.deliver({ type: 'constructor' });
});

test('page and host together: a Save with a script tag in its text is written byte for byte, the server reads it back, and the page shows it as text', async () => {
  const world = fakes();
  const host = new PromptsHost(world.ports);
  const page = await runPage('prompts');
  const toPage = (message: Message): void => { page.deliver(message); };
  await host.handle(last(page) as Message, toPage);
  const scripts = page.all('script').length;
  open(page, 'The scout');
  const hostile = '<script>window.hacked = 1</script>\nSecond line';
  page.type(inDetail(page, 'textarea')[0] as DomElement, hostile);
  page.click(page.button('Save'));
  await host.handle(last(page) as Message, toPage);

  assert.equal(world.disk.get('/data/prompts/scout.md'), hostile);
  assert.equal(cell(rowNamed(page, 'The scout'), 'Source'), 'override');
  assert.equal((inDetail(page, 'textarea')[0] as DomElement).value, hostile);
  assert.match((inDetail(page, 'pre')[0] as DomElement).textContent, /^# Your role: scout of a coai job/);
  assert.equal(page.all('script').length, scripts);
  assert.equal([detail(page)].map((one) => one.innerHTML).filter((html) => html.includes('<script')).length, 0, 'a script tag is in the markup of the open row');
  assert.match(detailText(page), /Saved\. The server now uses this text\./);
});

// ----- an unsaved text survives a repaint of the Settings document (research/PLAN_settings_tabs.md, D3): kept before the input handler returns, dropped only by the host's confirmation, Cancel or another row

/** What the next mount of the page would be handed, after the page was repainted: a fresh page given what the old one kept. */
async function repainted(old: PageRun): Promise<PageRun> {
  const page = await runPage('prompts', { saved: old.saved() });
  page.deliver(dataMessage());

  return page;
}

test('a text typed in the box is kept the moment it is typed, with the open row; an immediate repaint shows the same row with the same text and says it is not saved', async () => {
  const page = await openedPage();
  open(page, 'The scout');
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'half a sentence');

  assert.deepEqual(page.saved(), { open: 'prompt:scout', draft: 'half a sentence' }, 'the draft was not kept by the time the input handler returned');
  const again = await repainted(page);
  assert.equal((inDetail(again, 'textarea')[0] as DomElement).value, 'half a sentence');
  assert.match(detailText(again), /not saved yet/);
  assert.match(detailText(again), /The scout \(scout\)/);
});

test('the host\'s data does not overwrite a restored draft; a row that is gone says so and drops the draft', async () => {
  const page = await openedPage();
  open(page, 'The scout');
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'my draft');
  const again = await repainted(page);
  again.deliver(dataMessage());
  again.deliver(dataMessage());
  assert.equal((inDetail(again, 'textarea')[0] as DomElement).value, 'my draft', 'a second answer of the host replaced the draft');

  const gone = promptsJson();
  gone.prompts = gone.prompts.filter((row) => row.id !== 'scout');
  again.deliver(dataMessage(JSON.stringify(gone)));
  assert.equal(inDetail(again, 'textarea').length, 0);
  assert.match(again.text(), /no longer in the list, so the text you had typed in it was dropped/);
  assert.equal('draft' in again.saved(), false, 'a draft of a row that is gone was kept');
});

test('a Save the host refused keeps the draft and the box, and says the host\'s sentence; after a repaint the retry saves it', async () => {
  const page = await openedPage();
  open(page, 'The scout');
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'my text');
  page.click(page.button('Save'));
  assert.deepEqual(last(page), { type: 'save', id: 'scout', text: 'my text', ref: '1' });
  assert.equal(page.saved().draft, 'my text', 'pressing Save dropped the draft before the host confirmed');

  page.deliver({ type: 'refused', id: 'scout', text: 'The disk said no.', ref: '1' });
  assert.match(detailText(page), /The disk said no\./);
  assert.equal((inDetail(page, 'textarea')[0] as DomElement).value, 'my text');
  assert.equal(page.saved().draft, 'my text', 'a refused Save dropped the draft');

  const again = await repainted(page);
  assert.equal((inDetail(again, 'textarea')[0] as DomElement).value, 'my text');
  again.click(again.button('Save'));
  assert.deepEqual(last(again), { type: 'save', id: 'scout', text: 'my text', ref: '1' });
  again.deliver(dataMessage(withOverride('scout', 'my text')));
  again.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '1' });
  assert.equal('draft' in again.saved(), false, 'a confirmed Save left the draft behind');
  assert.match(detailText(again), /Saved\./);
});

test('a Save confirmation drops the draft only when the box still holds what was saved: text typed after the press survives the host\'s answer, also across a repaint in between', async () => {
  const page = await openedPage();
  open(page, 'The scout');
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'first text');
  page.click(page.button('Save'));
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'first text and more typed while the host was writing');
  page.deliver(dataMessage(withOverride('scout', 'first text')));
  page.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '1' });

  assert.equal(page.saved().draft, 'first text and more typed while the host was writing', 'the confirmation of the first Save threw away what was typed after it');
  assert.equal((inDetail(page, 'textarea')[0] as DomElement).value, 'first text and more typed while the host was writing');
  assert.match(detailText(page), /Saved\./);

  const sent = await openedPage();
  open(sent, 'The scout');
  sent.type(inDetail(sent, 'textarea')[0] as DomElement, 'sent text');
  sent.click(sent.button('Save'));
  const again = await repainted(sent);
  again.deliver(dataMessage(withOverride('scout', 'sent text')));
  again.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '1' });
  assert.equal('draft' in again.saved(), false, 'a Save confirmed after a repaint left its own text as a draft');
});

test('two Saves of one prompt in flight: the answer of the first never clears the draft of the second, whichever answer comes first, and the Save that failed keeps its text', async () => {
  const page = await openedPage();
  open(page, 'The scout');
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'first');
  page.click(page.button('Save'));
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'second');
  page.click(page.button('Save'));
  assert.deepEqual(page.posted.slice(-2), [{ type: 'save', id: 'scout', text: 'first', ref: '1' }, { type: 'save', id: 'scout', text: 'second', ref: '2' }]);

  // the second write fails while the first still waits for its refresh
  page.deliver({ type: 'refused', id: 'scout', text: 'The disk said no.', ref: '2' });
  assert.equal(page.saved().draft, 'second', 'the refusal of the second Save dropped its text');
  page.deliver(dataMessage(withOverride('scout', 'first')));
  page.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '1' });
  assert.equal(page.saved().draft, 'second', 'the confirmation of the FIRST Save threw away the text of the second, which was never saved');
  assert.equal((inDetail(page, 'textarea')[0] as DomElement).value, 'second');

  // both confirmed, in the other order: the box holds what the second sent, so it goes
  const both = await openedPage();
  open(both, 'The scout');
  both.type(inDetail(both, 'textarea')[0] as DomElement, 'first');
  both.click(both.button('Save'));
  both.type(inDetail(both, 'textarea')[0] as DomElement, 'second');
  both.click(both.button('Save'));
  both.deliver(dataMessage(withOverride('scout', 'second')));
  both.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '2' });
  assert.equal('draft' in both.saved(), false, 'the confirmation of the second Save left its own text as a draft');
  both.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '1' });
  assert.equal('sent' in both.saved(), false, 'answered Saves were still waited for');
});

test('a late answer of an earlier Save never clears a draft typed after it, even when the person typed the same text again — also across a repaint', async () => {
  const page = await openedPage();
  open(page, 'The scout');
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'first');
  page.click(page.button('Save'));
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'second');
  page.click(page.button('Save'));
  page.deliver(dataMessage(withOverride('scout', 'second')));
  page.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '2' });
  assert.equal('draft' in page.saved(), false, 'the confirmation of the second Save left its own text as a draft');

  page.type(inDetail(page, 'textarea')[0] as DomElement, 'first');
  const again = await repainted(page);
  again.deliver(dataMessage(withOverride('scout', 'second')));
  again.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '1' });
  assert.equal(again.saved().draft, 'first', 'the late answer of the FIRST Save threw away the same text typed again after the second was saved');
  assert.equal((inDetail(again, 'textarea')[0] as DomElement).value, 'first');
});

test('Saves of two prompts in flight: the confirmation of one never touches the pending Save of the other', async () => {
  const page = await openedPage();
  open(page, 'The scout');
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'scout text');
  page.click(page.button('Save'));
  open(page, 'The judge');
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'judge text');
  page.click(page.button('Save'));
  assert.deepEqual(page.posted.slice(-2).map((one) => [one.id, one.ref]), [['scout', '1'], ['judge', '2']]);

  page.deliver({ type: 'note', id: 'scout', text: SAVED_TEXT, ref: '1' });
  assert.equal(page.saved().draft, 'judge text', 'the confirmation of scout dropped the draft of judge');
  page.deliver(dataMessage(withOverride('judge', 'judge text')));
  page.deliver({ type: 'note', id: 'judge', text: SAVED_TEXT, ref: '2' });
  assert.equal('draft' in page.saved(), false, 'the confirmation of judge could not clear its draft after scout had been answered');
  assert.equal('sent' in page.saved(), false);
});

test('a prompt list that could not be read is not a row that is gone: the restored draft and the open row stay, and come back when the list can be read', async () => {
  const page = await openedPage();
  open(page, 'The scout');
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'my draft');

  const again = await runPage('prompts', { saved: page.saved() });
  again.deliver({ type: 'data', prompts: null, commands: JSON.parse(COMMANDS_TEXT), chat: [], problems: { prompts: UPDATE_THE_SERVER, commands: '' } });
  assert.deepEqual(again.saved(), { open: 'prompt:scout', draft: 'my draft' }, 'a failed read of the list dropped the draft or the open row');
  assert.doesNotMatch(again.text(), /no longer in the list/);

  again.deliver(dataMessage());
  assert.equal((inDetail(again, 'textarea')[0] as DomElement).value, 'my draft', 'the draft did not come back with the list');
  assert.match(detailText(again), /not saved yet/);

  // a list that was read, and has no such row, still drops it
  const gone = promptsJson();
  gone.prompts = gone.prompts.filter((row) => row.id !== 'scout');
  again.deliver(dataMessage(JSON.stringify(gone)));
  assert.equal('draft' in again.saved(), false);
});

test('Cancel puts back the text the server uses and drops the draft; opening another row and closing the pane drop it too; the open row itself stays kept', async () => {
  const page = await openedPage();
  open(page, 'The scout');
  const shippedText = (inDetail(page, 'textarea')[0] as DomElement).value;
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'changed');
  page.click(page.button('Cancel'));
  assert.equal((inDetail(page, 'textarea')[0] as DomElement).value, shippedText);
  assert.equal('draft' in page.saved(), false, 'Cancel left the draft');
  assert.equal(page.saved().open, 'prompt:scout');

  page.type(inDetail(page, 'textarea')[0] as DomElement, 'changed again');
  open(page, 'The BA');
  assert.equal('draft' in page.saved(), false, 'opening another row kept the draft of the first');
  assert.equal(page.saved().open, 'prompt:ba');
  open(page, 'The scout');
  assert.equal((inDetail(page, 'textarea')[0] as DomElement).value, shippedText, 'the draft came back after another row was opened');
});

// ----- WHAT THE TEST SAW WHEN THE BEHAVIOUR WAS REMOVED

/** A plugin that takes one line of a page's source out (`from` must be in the file exactly once) and puts `to` in its place. */
function without(file: string, from: string, to: string): Plugin {
  return {
    name: `without ${file}`,
    setup(build) {
      build.onLoad({ filter: /pages[/\\][A-Za-z]+\.ts$/ }, (args) => {
        if (!args.path.endsWith(`${sep}pages${sep}${file}`)) {
          return undefined;
        }
        const source = readFileSync(args.path, 'utf8');
        assert.equal(source.split(from).length, 2, `${file} holds the line ${JSON.stringify(from)} ${source.split(from).length - 1} times, not once`);

        return { contents: source.replace(from, to), loader: 'ts' };
      });
    },
  };
}

/** What a failed assertion saw, in a line: its message, and for a comparison the two values. */
function seenOf(error: unknown): string {
  if (error instanceof assert.AssertionError && error.generatedMessage) {
    return `${error.message.split('\n')[0] ?? ''} actual ${JSON.stringify(error.actual)} expected ${JSON.stringify(error.expected)}`;
  }

  return error instanceof Error ? error.message.split('\n')[0] ?? '' : String(error);
}

/** The scenario must pass on the real bundle (the tests above) and fail on the bundle without the behaviour; what it failed with is written into the result. */
async function failsWithout(t: TestContext, behaviour: string, scenario: (page: PageRun) => void, plugin: Plugin): Promise<void> {
  const page = await openedPage([plugin]);
  let seen = '';
  try {
    scenario(page);
  } catch (error) {
    seen = seenOf(error);
  }
  assert.notEqual(seen, '', `the scenario still passed with ${behaviour} removed: the test does not hold that behaviour`);
  t.diagnostic(`without ${behaviour} the test saw: ${seen.slice(0, 220)}`);
}

test('without the chip filter line, the chips scenario fails', async (t) => {
  await failsWithout(t, 'the chip filter (the table is given every row)', chipsScenario, without('promptsList.ts', 'shown = all.filter(keep);', 'shown = all;'));
});

test('without the long mark, the long scenario fails', async (t) => {
  await failsWithout(t, 'the long mark', longScenario, without('promptsList.ts', "format: (value) => (value === 1 ? 'long' : '')", "format: () => ''"));
});

test('without the sign of an estimate on the tokens, the long scenario fails', async (t) => {
  await failsWithout(t, 'the sign of an estimate', longScenario, without('promptsList.ts', '`~${String(value)}`', 'String(value)'));
});

test('without the order by size at first, the sort scenario fails', async (t) => {
  await failsWithout(t, 'the first order by size', sortScenario, without('promptsList.ts', "sort: { key: 'bytes', direction: 'descending' },", ''));
});

test('without the post of a Save, the save scenario fails', async (t) => {
  await failsWithout(t, 'the post of a Save', saveScenario, without('promptDetail.ts', "post({ type: 'save', id: row.id, text: typed });", 'void typed;'));
});

test('without the source read from the server, the save scenario fails', async (t) => {
  await failsWithout(t, 'the source of a row', saveScenario, without('promptsRows.ts', "source: text(raw.source, 'shipped')", "source: 'shipped'"));
});

test('without the cap check, the cap scenario fails', async (t) => {
  await failsWithout(t, 'the check of the cap', capScenario, without('promptDetail.ts', 'return bytes > capBytes ? overCap(bytes, capBytes) : \'\';', "return '';"));
});

test('a page whose server answer names no override cap posts no Save, and says why', async () => {
  const page = await runPage('prompts');
  const answer = JSON.parse(PROMPTS_TEXT) as Json;
  delete answer.overrideCapBytes;
  page.deliver(dataMessage(JSON.stringify(answer)));
  open(page, 'The scout');
  const before = page.posted.length;
  page.type(inDetail(page, 'textarea')[0] as DomElement, 'short');
  page.click(page.button('Save'));

  assert.equal(page.posted.length, before, 'a Save was posted with no cap stated');
  assert.match(detailText(page), /did not say how large an override it reads/);
});

test('without the rule that only an editable prompt has Save and Restore, the read-only scenario fails', async (t) => {
  await failsWithout(t, 'the rule that a read-only row has no Save', readOnlyScenario, without('promptDetail.ts', "if (row.editable) {\n    actions.appendChild(button(doc, 'Save'", "if (true) {\n    actions.appendChild(button(doc, 'Save'"));
});

test('without the text set as text, the text scenario fails', async (t) => {
  await failsWithout(t, 'the text set as text', textScenario, without('promptDetail.ts', "return made(doc, 'pre', 'coai-detail__text', row.text);", "const unsafe = made(doc, 'pre', 'coai-detail__text');\n    unsafe.innerHTML = row.text;\n\n    return unsafe;"));
});

// ----- the bundle

test('the page bundle is a row of bundle-entries.json that writes dist/pages/prompts.js', () => {
  const rowsOfBundles = (JSON.parse(readFileSync(join(process.cwd(), 'scripts', 'bundle-entries.json'), 'utf8')) as { bundles: { id: string; out: string }[] }).bundles;
  assert.ok(rowsOfBundles.some((row) => row.id === 'page-prompts' && row.out === 'dist/pages/prompts.js'));
});
