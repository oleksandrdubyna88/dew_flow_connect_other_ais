import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { placeOf } from '../catalogPlaces';
import type { CountsAnswer } from '../gateCounts';
import { GATE_MAP } from '../gateMap.generated';
import { STOPS } from '../gateMapModel';
import type { GateMapHost } from '../gateMapPanel';
import { mapWords, type StopKey } from '../gateMapWords';
import { HELP_LANGUAGES, type HelpLanguage } from '../helpContent';
import { logPlaceOf } from '../logPlace';
import { type CoaiSettings, settingsFrom } from '../settingsShape';
import { type Vendor, vendorsFrom } from '../vendors';
import { compileScript, mappedBundle } from './mappedScript';
import { DomDocument, type DomElement } from './pageDom';
import { bundledLogModule, runningDomPage } from './roundsLogPageHarness';

/**
 * Issue #1274: the map of the gates, run whole: the real panel, the page it writes, and the messages both ways. A miss is a map that shows a way the
 * machine does not go, names a model that is never asked, says "0" for a count that nobody made, or leads to another database than it counted.
 */

type Settings = Readonly<Record<string, unknown>>;

const ROWS = [
  { id: 'codex', name: 'Codex one', runtime: 'codex', enabled: true, plan: true, code: true },
  { id: 'claude', name: 'Claude two', runtime: 'claude', enabled: true, plan: true, code: false },
  { id: 'far', name: 'Far three', runtime: 'remote', enabled: true, plan: true, code: true },
  { id: 'gone', name: 'Gone four', runtime: 'codex', enabled: false, plan: true, code: true },
];

const counted = (stops: readonly unknown[], store = { key: 'wsl:Ubuntu', label: 'WSL: Ubuntu', folder: '/data/wsl' }): CountsAnswer =>
  ({ store, run: { code: 0, output: JSON.stringify({ fromUtc: '', toUtc: '', stops }) } });
const PLAN_ONLY = counted([{ key: 'PlanReview', unit: 'round', count: 7, lastUtc: '2026-12-30T10:00:00Z' }]);

class World {
  document!: DomDocument;
  readonly settingsOpened: string[] = [];
  readonly logs: unknown[] = [];
  installs = 0;
  asked = 0;
  clock = 0;
  width = 1200;
  language: HelpLanguage = 'en';
  private heard: (message: unknown) => void = () => undefined;
  private toPage: (message: unknown) => void = () => undefined;
  private changed: () => void = () => undefined;
  private seen: () => void = () => undefined;
  private readonly panels: typeof import('../gateMapPanel');

  constructor(public settings: Settings = {}, public answer: CountsAnswer | Promise<CountsAnswer> = PLAN_ONLY) {
    const bundle = mappedBundle(process.cwd(), 'gateMapPanel', 'src/gateMapPanel.ts', { format: 'cjs', platform: 'node', external: ['vscode'] });
    const shim = { exports: {} as Record<string, unknown> };
    const run = (html: string): void => { this.run(html); };
    const webview = {
      set html(html: string) { run(html); },
      onDidReceiveMessage: (hear: (message: unknown) => void) => { this.heard = hear; },
      postMessage: (message: unknown) => { this.toPage(message); return Promise.resolve(true); },
    };
    const panel = { webview, visible: true, reveal() { /* shown */ }, onDidDispose() { /* stays */ }, onDidChangeViewState: (seen: () => void) => { this.seen = seen; } };
    const workspace = {
      getConfiguration: () => ({ get: (_key: string, other: unknown) => other }),
      onDidChangeConfiguration: (hear: (change: unknown) => void) => {
        const before = this.changed;
        this.changed = () => { before(); hear({ affectsConfiguration: (key: string) => key === 'coai' }); };
        return { dispose() { /* stays */ } };
      },
    };
    const real = require;
    compileScript(bundle.text, ['module', 'exports', 'require'], bundle.url)(shim, shim.exports,
      (name: string) => (name === 'vscode' ? { ViewColumn: { Active: -1 }, Disposable: { from: () => ({ dispose() { /* stays */ } }) }, window: { createWebviewPanel: () => panel }, workspace } : real(name) as unknown));
    this.panels = shim.exports as unknown as typeof import('../gateMapPanel');
  }

  async open(): Promise<this> {
    const host: GateMapHost = {
      settings: () => this.read(), language: () => this.language, now: () => this.clock,
      keepLanguage: (language) => { this.language = language; this.changed(); return Promise.resolve(); },
      count: () => { this.asked += 1; return Promise.resolve(this.answer); },
      openSettings: (place) => { this.settingsOpened.push(place); }, openLog: (place) => { this.logs.push(place); },
      install: () => { this.installs += 1; return Promise.resolve(); },
    };
    this.panels.showGateMap(host);

    return this.settled();
  }

  private read(): { settings: CoaiSettings; vendors: readonly Vendor[] } {
    const settings = { vendors: ROWS, ...this.settings } as Settings;

    return { settings: settingsFrom((key) => settings[key]), vendors: vendorsFrom(settings['vendors']) };
  }

  private run(html: string): void {
    this.document = new DomDocument(html);
    this.document.body!.clientWidth = this.width;
    const script = /<script nonce="[^"]+">([\s\S]*)<\/script>/.exec(html)![1]!;
    let state: unknown;
    new Function('document', 'window', 'acquireVsCodeApi', 'getComputedStyle', script)(
      this.document,
      { addEventListener: (_type: string, hear: (event: unknown) => void) => { const before = this.toPage; this.toPage = (data) => { before(data); hear({ data }); }; } },
      () => ({ postMessage: (message: unknown) => { this.heard(message); }, getState: () => state, setState: (next: unknown) => { state = next; } }), () => ({ fontSize: '13px' }));
  }

  async settled(): Promise<this> {
    for (let turn = 0; turn < 5; turn += 1) { await new Promise((resolve) => { setImmediate(resolve); }); }
    return this;
  }

  async change(settings: Settings): Promise<void> { this.settings = settings; this.changed(); await this.settled(); }
  async shownAgain(): Promise<void> { this.seen(); await this.settled(); }
  async storeIs(key: string): Promise<void> { this.panels.gateMapStoreChanged(key); await this.settled(); }
  all(selector: string): DomElement[] { return this.document.querySelectorAll(selector); }
  text(selector: string): string { return this.all(selector).map((one) => one.textContent).join(' '); }
  async press(selector: string): Promise<void> {
    const at = this.document.querySelector(selector);
    assert.ok(at, `${selector} is on the page`);
    this.document.dispatch('click', at);
    await this.settled();
  }
  /** Presses the name inside the stop, as a person does. */
  async stop(key: string): Promise<DomElement> { await this.press(`#stop-${key} strong`); return this.card(); }
  card(): DomElement {
    const open = this.all('[data-card]').filter((card) => !card.hidden);
    assert.equal(open.length, 1, 'one card is open');
    return open[0]!;
  }
}

test('a press on any stop opens its own card and only that; what is no check cannot be pressed', async () => {
  const world = await new World().open();

  assert.equal(world.card().getAttribute('data-card'), 'PlanReview');
  for (const { key } of STOPS) {
    const card = await world.stop(key);
    assert.equal(card.getAttribute('data-card'), key);
    assert.match(card.textContent, new RegExp(mapWords('en').stops[key].when.slice(0, 30)));
    assert.deepEqual(world.all('[data-stop][aria-pressed="true"]').map((one) => one.getAttribute('data-stop')), [key]);
  }
  assert.ok(world.all('[data-stop]').every((one) => one.tagName === 'BUTTON'), 'the keyboard presses a button by itself');
  await world.press('.mile span');
  assert.equal(world.card().getAttribute('data-card'), STOPS.at(-1)!.key, 'a milestone opens nothing');
});

test('the map draws every way of the machine and no other, and every card says each word the machine can answer there', async () => {
  const world = await new World().open();
  const drawn = world.all('#road svg path[data-way]').flatMap((path) => path.getAttribute('data-way')!.split(' ').map((way) => [way, path.getAttribute('class')] as const));
  const isBack = ({ from, to }: { from: string; to: string }): boolean => from === to || to === 'CodeReview' && ['Done', 'TestsReview'].includes(from);
  // The document has a way of its own, with no line on this map: its card says it.
  const ways = GATE_MAP.transitions.filter(({ from }) => from !== 'DocumentReview');

  assert.deepEqual(drawn.map(([way]) => way).sort(), ways.map(({ from, to }) => `${from}>${to}`).sort());
  for (const way of ways) {
    assert.equal(drawn.find(([name]) => name === `${way.from}>${way.to}`)![1] === 'back', isBack(way), `${way.from}>${way.to}`);
  }
  for (const language of HELP_LANGUAGES) {
    world.language = language;
    await world.change({});
    for (const { key, kind } of STOPS.filter((stop) => stop.kind === 'stage')) {
      const answers = new Set<string>(GATE_MAP.transitions.filter(({ from }) => from === key).flatMap(({ on }) => [...on]).filter((word) => word !== 'again' && word !== 'tests'));
      const said = world.all(`#card-${key} [data-ending]`).map((one) => one.getAttribute('data-ending')!);
      assert.deepEqual(said.filter((word) => word !== 'skipped').sort(), [...answers].sort(), `${language} ${kind} ${key}`);
    }
  }
});

test('the card names who is asked with THESE settings: a switched-off row, a server that is never asked here, a role that is off, and who chooses', async () => {
  const world = await new World({ designGatePicker: 'models', consultEnabled: false }).open();
  const who = (key: StopKey, kind = 'pill'): string[] => world.all(`#card-${key} .pill`).filter((one) => one.className.trim() === kind).map((one) => one.textContent);

  assert.deepEqual(who('PlanReview'), ['Codex one', 'Claude two', 'Far three']);
  assert.deepEqual(who('CodeReview'), ['Codex one', 'Far three']);
  assert.deepEqual(who('TestsReview'), ['Codex one']);
  assert.deepEqual(who('TestsReview', 'pill out'), ['Far three']);
  assert.deepEqual(who('DesignGate'), ['Codex one', 'Claude two']);
  assert.equal(world.text('#stop-DesignGate .sign'), 'models');
  assert.equal(world.text('#stop-ArchitectureGate .sign'), 'you');
  assert.deepEqual([world.text('#stop-ManualTests .sign'), world.text('#card-ManualTests .sign'), ...who('ManualTests')], ['you', 'you'], 'the person is asked, and no model');
  assert.doesNotMatch(world.text('#card-ManualTests'), /Nobody is switched on/);
  assert.match(world.text('#card-cons'), /switched off in the settings/);

  await world.change({ vendors: ROWS.map((row) => ({ ...row, code: false })), roleEnabled: { PlanCritic: false, Tests: false, TestsCritic: false } });
  assert.match(world.text('#card-CodeReview'), /Nobody is switched on/);
  await world.change({ rounds: { Architecture: 9, FeatureReview: 9 }, thresholds: { Architecture: 0 } });
  assert.match(world.text('#card-CodeReview'), /Architecture: In the settings now: rounds – 9 at most; open findings with which a role still passes – 0 at most/, 'a stricter role is not hidden behind a wider one');
  assert.match(world.text('#card-FeatureReview'), /rounds – 2 at most/, 'never more than two, whatever the setting says');
  await world.change({ vendors: [{ ...ROWS[2], code: false }] });
  assert.deepEqual([...who('CodeReview', 'pill out'), ...who('TestsReview', 'pill out')], [], 'a server that is not set for code is not called left out');
  assert.deepEqual(who('ArchitectureGate', 'pill out'), ['Far three']);

  // Two rows can share one key; the person knows a row by its own name. And a role of one's own has the limits that the server ships.
  const high = { id: 'high', name: 'High effort', vaultKeyName: 'shared', runtime: 'codex', enabled: true, uses: ['consultant', 'qconsult'] };
  await world.change({
    vendors: [high, { ...high, id: 'shared', name: 'Another one' }], consultants: { claude: { vendor: 'high' } }, qconsultRows: [{ id: 'q', vendor: 'high', enabled: true }],
    roles: [{ id: 'Mine', name: 'Mine', stage: 'result', bucket: 'code', prompt: 'look' }], thresholds: { PlanCritique: 2 },
  });
  assert.ok(who('cons').includes('High effort'), who('cons').join());
  assert.deepEqual(who('consask'), ['High effort']);
  assert.match(world.text('#card-CodeReview'), /Limits *In the settings now: rounds – 1 at most; open findings with which a role still passes – 5 at most/, 'one sentence: no role has other limits');
});

test('a count that was not made is never a nought, and each reason has its own sentence and its own button', async () => {
  const world = await new World({}, counted([
    { key: 'PlanReview', unit: 'round', count: 7, lastUtc: '2026-12-30T10:00:00Z' }, { key: 'FeatureReview', unit: 'round', count: 0, skipped: 3, lastUtc: '2026-12-01T10:00:00Z' },
    { key: 'consask', unit: 'question' },
  ])).open();

  assert.match(world.text('#stop-PlanReview small'), /^7 in 30 days$/);
  assert.match(world.text('#card-PlanReview'), /7 in 30 days · last Dec 30, 2026/);
  assert.match(world.text('#card-FeatureReview'), /no record in 30 days · last Dec 1, 2026 · skipped 3/);
  assert.match(world.text('#stop-consask small'), /^not tracked in this database$/);
  assert.match(world.text('#strip'), /WSL: Ubuntu · \/data\/wsl/);

  const store = { key: 'own', label: 'Windows', folder: 'D:/data' };
  const failures: readonly (readonly [CountsAnswer, RegExp, string])[] = [
    ['missing', /is not installed/, 'install'],
    [{ store: { ...store, here: true }, run: { code: 64, output: '' } }, /is older than this page/, 'install'],
    [{ store: { ...store, key: 'wsl:Ubuntu' }, run: { code: 64, output: '' } }, /is older than this page/, 'recount'],
    [{ store: { ...store, here: true }, run: { code: 127, output: '' } }, /is not installed/, 'install'],
    [{ store: { ...store, label: 'WSL: Ubuntu' }, run: { code: 127, output: '' } }, /was not found on WSL: Ubuntu/, 'recount'],
    [{ store, run: { code: -1, output: '', ended: 'timeout' } }, /did not answer in time/, 'recount'],
    [{ store, run: { code: 74, output: '', stderrTail: 'the file is locked' } }, /the file is locked/, 'recount'],
    [{ store, run: { code: 0, output: 'not json' } }, /could not be read/, 'recount'],
  ];
  for (const [answer, sentence, button] of failures) {
    world.answer = answer;
    await world.shownAgain();
    world.clock += 60_000;
    await world.shownAgain();
    assert.match(world.text('#strip'), sentence);
    assert.deepEqual(world.all('#strip [data-act]').map((one) => one.getAttribute('data-act')), [button]);
    if (button === 'install') {
      const before = world.installs;
      world.document.dispatch('click', world.document.querySelector('#strip [data-act="install"]')!);
      await world.press('#strip [data-act="install"]');
      assert.equal(world.installs, before + 1, 'two presses are one install');
    }
    assert.deepEqual([...new Set(world.all('[data-stop] small').map((one) => one.textContent))], ['no numbers']);
    assert.equal((await world.stop('CodeReview')).getAttribute('data-card'), 'CodeReview', 'the map itself works');
  }
  world.answer = Promise.reject(new Error('the window is closing'));
  await world.shownAgain();
  assert.match(world.text('#strip'), /the window is closing/, 'a count that broke does not stay on its way');
  // After a failure the page asks as soon as it is shown again; after a good answer not within a minute, unless the log shows another database.
  world.answer = PLAN_ONLY;
  await world.press('#strip [data-act="recount"]');
  const asked = world.asked;
  await world.shownAgain();
  assert.equal(world.asked, asked);
  await world.storeIs('wsl:Ubuntu');
  assert.equal(world.asked, asked);
  await world.storeIs('own');
  assert.equal(world.asked, asked + 1);
  // The same side with another folder behind it is another database.
  world.answer = { store: { key: 'wsl:Ubuntu', label: 'WSL: Ubuntu', folder: '/a' }, run: { code: 0, output: JSON.stringify({ stops: [], store: { id: 'a1', dataDir: '/a' } }) } };
  await world.press('#strip [data-act="recount"]');
  const again = world.asked;
  await world.storeIs('wsl:Ubuntu#a1');
  assert.equal(world.asked, again);
  await world.storeIs('wsl:Ubuntu#b2');
  assert.equal(world.asked, again + 1);
});

test('the log that turns to another database is counted once, also while a count is on its way, and the older answer is dropped', async () => {
  const world = await new World().open();
  let late: (answer: CountsAnswer) => void = () => undefined;
  world.answer = new Promise((resolve) => { late = resolve; });
  await world.press('#strip [data-act="recount"]');
  assert.match(world.text('#strip'), /Counting/);
  world.answer = counted([{ key: 'PlanReview', unit: 'round', count: 9 }], { key: 'own', label: 'Windows', folder: 'D:/data' });
  await world.storeIs('server:x');
  const asked = world.asked;
  await world.storeIs('server:x');
  assert.equal(world.asked, asked, 'a server is never counted, and the log says its name at every look');
  late(counted([{ key: 'PlanReview', unit: 'round', count: 1 }]));
  await world.settled();
  assert.match(world.text('#stop-PlanReview small'), /^9 in 30 days/);
  // The log closed, and the map counted another one: the log that opens on the first one again is news.
  await world.storeIs('');
  assert.equal(world.asked, asked);
  await world.storeIs('server:x');
  assert.equal(world.asked, asked + 1);
});

test('a changed setting or language is drawn at once with the same card open and the focus where it was', async () => {
  const world = await new World().open();
  await world.stop('TestsReview');
  world.document.querySelector('#card-TestsReview [data-act="log"]')!.focus();
  const before = world.document.activeElement;
  await world.change({ vendors: [{ ...ROWS[0], name: 'Renamed' }] });

  assert.equal(world.card().getAttribute('data-card'), 'TestsReview');
  assert.match(world.card().textContent, /Renamed/);
  assert.notEqual(world.document.activeElement, before);
  assert.equal(world.document.activeElement, world.document.querySelector('#card-TestsReview [data-act="log"]'));

  // A count that lands changes its own parts only, and gives the focus back to its button.
  const select = world.document.getElementById('language')!;
  world.document.querySelector('#strip [data-act="recount"]')!.focus();
  await world.press('#strip [data-act="recount"]');
  assert.equal(world.document.activeElement, world.document.querySelector('#strip [data-act="recount"]'));
  assert.equal(world.document.getElementById('language'), select, 'an open list of languages stays open');

  select.value = 'de';
  world.document.dispatch('change', select);
  await world.settled();
  assert.equal(world.text('h1'), 'Karte der Prüfungen');
  assert.equal(world.card().getAttribute('data-card'), 'TestsReview');
});

test('a name with markup in it is text, on every part of the page', async () => {
  const evil = '<img src=x onerror=alert(1)>';
  const store = { key: 'own', label: evil, folder: `${evil}{0}` };
  const world = await new World({ vendors: [{ ...ROWS[0], name: evil }], qconsultRows: [{ id: 'codex', vendor: 'codex', runtime: 'codex', enabled: true }] }, counted([], store)).open();

  assert.equal(world.all('img').length, 0);
  for (const key of ['PlanReview', 'cons', 'consask']) {
    assert.ok(world.text(`#card-${key} .pill`).includes(evil), key);
  }
  assert.ok(world.text('#strip').includes(evil));
});

test('the two buttons of every card lead to a place that exists: its settings, and its own part of the log in the counted database', async () => {
  const world = await new World().open();
  const log = bundledLogModule();

  for (const stop of STOPS) {
    await world.stop(stop.key);
    await world.press(`#card-${stop.key} [data-act="settings"]`);
    await world.press(`#card-${stop.key} [data-act="log"]`);
    const settings = world.settingsOpened.at(-1)!;
    assert.equal(settings, stop.settings);
    assert.equal(placeOf(settings, ''), settings, 'the Settings page knows this place');

    const place = logPlaceOf(world.logs.at(-1));
    assert.equal(place?.store, 'wsl:Ubuntu');
    const page = runningDomPage(log);
    page.message({ type: 'goto', place });
    assert.ok(page.document.querySelectorAll('[data-tab]').some((tab) => tab.className === 'tab on' && tab.getAttribute('data-tab') === stop.log.tab), stop.key);
  }
  for (const wrong of [undefined, 'rounds', { tab: 'elsewhere' }, { tab: 7 }]) {
    assert.equal(logPlaceOf(wrong), undefined);
  }
  assert.deepEqual(logPlaceOf({ tab: 'rounds', stage: 'Nothing', store: 3 }), { tab: 'rounds' });
});

test('the log shows the stage over all dates, and once more when the rows of the counted database come', () => {
  const log = bundledLogModule();
  const page = runningDomPage(log);
  const stage = page.document.querySelector('[data-filter="stage"]')!;
  const rows = (): number => page.document.querySelectorAll('tr[data-key]').length;
  const old = log.rowsFrom([{
    state: { sessionId: 's', repoPath: '/w', branch: 'b', stage: 'CodeReview', awaitingResolve: false },
    rounds: [{ stage: 'TestsReview', number: 1, verdict: 'proceed', gatingCount: 0, reviewers: '', status: 'done', startedUtc: '2020-01-01T10:00:00.000Z', completedUtc: '2020-01-01T10:01:00.000Z', subject: '', reviewerStates: [] }],
  }], Date.now());
  const place = logPlaceOf({ tab: 'rounds', stage: 'TestsReview', store: 'wsl:Ubuntu' })!;
  page.element('search').value = 'nothing like this';
  page.document.dispatch('input', page.element('search'));

  page.message({ type: 'goto', place });
  assert.equal(stage.value, place.stage);
  assert.equal(rows(), 0);
  assert.match(page.element('place').textContent, /among the 1 newest rows/);
  assert.equal(page.element('search').value, '');
  assert.equal(page.element('from').value, '', 'the page opens on today');

  page.message({ type: 'rows', store: 'wsl:Ubuntu#a1', stores: '', rows: old });
  assert.equal(stage.value, place.stage);
  assert.equal(page.element('from').value, '');
  assert.equal(rows(), 1);
  assert.equal(page.element('place').hidden, true);

  // A press of the person in between is their own way.
  page.message({ type: 'goto', place: { ...place, store: 'server:x' } });
  page.document.dispatch('click', page.document.querySelector('[data-tab="gates"]')!);
  page.message({ type: 'rows', store: 'server:x#b2', stores: '', rows: old });
  assert.ok(page.document.querySelector('[data-tab="gates"]')!.classList.contains('on'));
});
