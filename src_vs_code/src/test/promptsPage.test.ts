import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import type { Plugin } from 'esbuild';

import { overridePath } from '../rolesPrompts';
import { chatRow, PromptsHost, SAVED_TEXT, type Message, type PromptsPorts, type RunResult } from '../promptsPageHost';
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

test('a disk that cannot be written is told to the page as a sentence, and nothing says it was saved', async () => {
  const world = fakes();
  world.failWrite = true;
  const sent = await say(new PromptsHost(world.ports), { type: 'save', id: 'scout', text: 'x' });

  assert.deepEqual(sent.map((one) => one.type), ['refused']);
  assert.match(String(sent[0]?.text), /override of scout could not be written: disk is full/);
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
const detail = (page: PageRun): DomElement => page.one('.coai-detail');
const inDetail = (page: PageRun, tag: string): DomElement[] => detail(page).querySelectorAll(tag);
const detailText = (page: PageRun): string => detail(page).textContent;
const open = (page: PageRun, title: string): void => { page.click(rowNamed(page, title)); };
const last = (page: PageRun): Record<string, unknown> | undefined => page.posted.at(-1);

// ----- the scenarios: each is run on the real bundle, and again on a bundle with one behaviour removed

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

// ----- an unsaved text survives a repaint of the Settings document (D3): kept before the input handler returns, dropped only by the host's confirmation, Cancel or another row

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

// ----- WHAT THE TEST SAW WHEN THE BEHAVIOUR WAS REMOVED
