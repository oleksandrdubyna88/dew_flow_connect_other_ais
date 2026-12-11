import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { FEATURES } from '../binaryFeatures';
import { type CheckRecord, type HealthFile, parseCheckDocument, parseConsultantsAnswer } from '../consultantHealth';
import { type ConsultantHealthState } from '../consultantHealthState';
import { consultSettingsFrom } from '../consultSettings';
import { type PanelState } from '../panelView';
import { DEFAULTS } from '../settingsShape';
import { DEFAULT_VENDORS, type Vendor } from '../vendors';
import { bundleOf } from './bundleOf';
import { type Page, panelState, runPanel, withoutSeq } from './panelPageHarness';
import { type PageNode, pageTree } from './pageTree';

/**
 * E2.S4 of todo/PLAN_cons_asks_several_consultants.md, as a person meets it: the Consultant tab as it SHIPS (bundled, minified, its own
 * script run), with the server's survey and check files of TWO consultants of one caller. Nothing here reads the page's source: every
 * assertion is about what the RUN page draws or posts, and each says what it would see if the behaviour were deleted.
 */

const PLACE = 'consultants/consultant';
const row = (id: string, runtime: Vendor['runtime'] = 'codex'): Vendor => ({ ...DEFAULT_VENDORS[0]!, id, runtime, model: '', plan: false, code: false, uses: ['consultant'], enabled: false });
const ROWS: readonly Vendor[] = [row('codex'), row('codex-2'), row('agy-2', 'antigravity')];

type CatalogHtml = (state: unknown, nonce: string, place: string) => string;
const shipped = ((): CatalogHtml => {
  const shim = { exports: {} as Record<string, unknown> };
  new Function('module', 'exports', bundleOf('catalogPage.ts', 'catalogHtml'))(shim, shim.exports);

  return shim.exports['catalogHtml'] as CatalogHtml;
})();

const KEY = 'also-claude-agy-2';
const NOW = Date.parse('2026-10-03T10:01:00.0000000Z');

function surveyRow(over: Record<string, unknown>): Record<string, unknown> {
  return {
    callerKind: 'claude', available: true, vendor: 'codex', runtime: 'codex', model: '',
    cli: { probed: true, found: true, version: '0.1.0', authSource: 'own auth', note: '' }, agy: null, failureCurrent: false, ...over,
  };
}

/** The survey of a caller that asks codex-2 and then agy-2, and the check the second one has on disk. */
function health(over: { checking?: string[]; one?: boolean } = {}): ConsultantHealthState {
  const rows = [
    surveyRow({ consultant: 'codex-2', vendor: 'codex-2' }),
    ...(over.one === true ? [] : [surveyRow({ consultant: 'agy-2', vendor: 'agy-2', runtime: 'antigravity', cli: { probed: true, found: true, version: '1.2.15', authSource: 'agy auth', note: '' } })]),
  ];
  const answer = parseConsultantsAnswer(0, JSON.stringify({ utc: '2026-10-03T10:00:00.0000000Z', side: 'windows', consultants: rows }));
  assert.ok(answer.kind === 'answered', 'the fixture survey does not parse');
  const checked = parseCheckDocument(JSON.stringify({
    callerKind: KEY, state: 'answered', startedUtc: '2026-10-03T09:00:00.0000000Z', finishedUtc: '2026-10-03T09:01:00.0000000Z',
    deadlineUtc: '2026-10-03T09:07:00.0000000Z', heartbeatUtc: '2026-10-03T09:01:00.0000000Z', vendor: 'agy-2', model: '', seconds: 99, markerRead: true,
  })) as CheckRecord;
  const found: HealthFile<CheckRecord> = { kind: 'found', value: checked };

  return {
    thisSide: { label: 'Windows', probe: answer, files: { report: undefined, checks: { [KEY]: found } }, checking: over.checking ?? [], runs: {} },
    otherSides: [], nowMs: NOW,
  };
}

function pageWith(stored: Record<string, unknown>, state: ConsultantHealthState, features: readonly string[] | undefined): Page {
  const consult = consultSettingsFrom((key) => ({ consultants: stored, vendors: ROWS } as Record<string, unknown>)[key]);
  const panel: PanelState = { ...panelState('consultant', { settings: { ...DEFAULTS, consult } }), catalogRows: ROWS, consultantHealth: state, serverFeatures: features };

  return runPanel(panel, { html: shipped(panel, 'test-nonce', PLACE) });
}

const TWO = { claude: { vendor: 'codex-2', also: [{ vendor: 'agy-2' }] } };
const MANY: readonly string[] = [FEATURES.consultantRow, FEATURES.consultantsMany];

/** The claude caller's section as a tree. */
function claudeNode(page: Page): PageNode {
  return pageTree(page.html).one((node) => node.dataset['caller'] === 'claude' && node.className === 'consult-caller', 'the claude caller');
}

/** The consultant pickers of the caller, each as the tree under it: the picker, its hints, its health block. */
function pickersOf(page: Page): readonly PageNode[] {
  return claudeNode(page).find((node) => node.className.split(' ').includes('consult-pick') && !node.className.split(' ').includes('consult-add'));
}

const blocksIn = (node: PageNode): readonly PageNode[] => node.find((one) => one.className.split(' ').includes('consultant-health'));
const checkButtonsIn = (node: PageNode): readonly PageNode[] => node.find((one) => one.dataset['command'] === 'checkConsultant');

test('two consultants of one caller: each picker has ITS OWN health block, each block ITS OWN check — the second\'s verdict is not the first\'s', () => {
  const page = pageWith(TWO, health(), MANY);
  const pickers = pickersOf(page);

  assert.equal(pickers.length, 2);
  // Would see one block (under the first picker only) if the page still drew the caller's health once.
  assert.deepEqual(pickers.map((one) => blocksIn(one).length), [1, 1]);
  assert.match(blocksIn(pickers[1]!)[0]!.text(), /antigravity CLI 1\.2\.15/u, 'the second block is about the second consultant\'s CLI');
  assert.match(blocksIn(pickers[0]!)[0]!.text(), /codex CLI 0\.1\.0/u);
  // Would see the answered check (99 s) under the first picker too if both blocks read the kind's file.
  assert.match(blocksIn(pickers[1]!)[0]!.text(), /answered in 99 s/u);
  assert.doesNotMatch(blocksIn(pickers[0]!)[0]!.text(), /answered in 99 s/u);
});

test('each block says which consultant it is about when the caller asks several, so a screen reader hears two different headings', () => {
  const headings = pickersOf(pageWith(TWO, health(), MANY)).map((one) => blocksIn(one)[0]!.find((node) => node.tagName === 'H4')[0]!.text());

  assert.match(headings[0]!, /codex-2/u);
  assert.match(headings[1]!, /agy-2/u);
});

test('pressing the second Check posts the SECOND consultant\'s key — a press can never pay for the first model by accident', () => {
  const page = pageWith(TWO, health(), MANY);
  const buttons = page.commands.filter((one) => one.dataset['command'] === 'checkConsultant');

  assert.deepEqual(buttons.map((one) => one.dataset['id']), ['claude', KEY]);
  buttons[1]!.fire('click');
  // Would see id 'claude' if the second button carried the caller kind.
  assert.deepEqual(withoutSeq(page.posted.at(-1)!), { type: 'command', command: 'checkConsultant', id: KEY });
});

test('a check in flight disables only its own button and says Checking… only in its own block', () => {
  const pickers = pickersOf(pageWith(TWO, health({ checking: [KEY] }), MANY));
  const [first, second] = pickers.map((one) => checkButtonsIn(one)[0]!);

  assert.equal(second!.disabled, true);
  assert.equal(second!.text(), 'Checking…');
  assert.equal(first!.disabled, false, 'the first consultant can still be checked while the second is');
});

test('against an older coai-mcp the second Check is drawn DISABLED with the reason, and the first is a button as ever', () => {
  const page = pageWith(TWO, health({ one: true }), [FEATURES.consultantRow]);
  const [first, second] = pickersOf(page).map((one) => checkButtonsIn(one)[0]!);

  // Would see no second button at all if the page only drew a Check for a row the server reported — the person is left guessing.
  assert.ok(second !== undefined, 'the second Check is not drawn');
  assert.equal(second.disabled, true);
  assert.match(second.attrs['title'] ?? '', /asks only the first model/u, 'the button says why, on hover');
  assert.match(blocksIn(pickersOf(page)[1]!)[0]!.text(), /asks only the first model/u, 'and the block says it where it is read without hovering');
  assert.equal(first!.disabled, false);
});

test('a caller with ONE consultant draws one block and no consultant name in its heading — what it drew before', () => {
  const page = pageWith({}, health({ one: true }), MANY);
  const only = pickersOf(page);

  assert.equal(only.length, 1);
  assert.equal(blocksIn(only[0]!).length, 1);
  assert.doesNotMatch(blocksIn(only[0]!)[0]!.find((node) => node.tagName === 'H4')[0]!.text(), /codex/u);
});
