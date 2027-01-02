import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { catalogHtml } from '../catalogPage';
import { parseConsultantsAnswer } from '../consultantHealth';
import type { ConsultantHealthState, OtherSideHealth, ProbeShown, ThisSideHealth } from '../consultantHealthState';
import { type PanelState } from '../panelView';
import { type Page, panelState, runPanel } from './panelPageHarness';

/**
 * The Consultant tab's health block, RUN — the Settings page's own script over the markup the panel really renders
 * (E5.2/E5.3 of the "consultant works on every vendor" plan) — on BOTH pages that draw it, from one table.
 *
 * <p>`.agents/PROJECT.md` refuses a new behavioural assertion over page source text: a template literal contains every
 * button it was meant to contain, wired or not. So the buttons below are PARSED out of the page and clicked through the
 * page's own `bindCommands`, and the `copied` acknowledgement is delivered to the page's own message listener. Ask of
 * each assertion what it would see if the behaviour were deleted: no Check button for that id, no post, a button that
 * is not disabled, a button where there must be none.</p>
 *
 * <p><b>Why every case runs twice.</b> The current page draws the block under each caller's own definition; the new
 * page's Consultants › Consultant tab (the "one model catalog" plan E4.2) drew picks only, so a person on the new page
 * had no Check, no health and no allow rule — and E5.1 step 5, which deletes the current page, would have deleted the
 * feature with it. E5.1b put the same block under each pick. Run against one page only, a case is a promise about that
 * page; run from {@link PAGES}, it is a promise about the block, wherever a person meets it.</p>
 */

/** A page that draws the Consultant tab, and how a test draws it from a panel state. */
interface ConsultantPage {
  readonly name: string;
  readonly draw: (state: PanelState) => string;
}

/**
 * The pages a person meets the consultant health block on — every case below runs on each. One since E5.1 step 5 removed
 * the current page; kept a table, so a second surface that draws the block is one row, not a copy of every case.
 */
const PAGES: readonly ConsultantPage[] = [
  { name: 'the Settings page', draw: (state) => catalogHtml(state, 'test-nonce', 'consultants/consultant') },
];

/** One case, registered once per page — so a page that stops drawing the block fails by its own name. */
function onBothPages(name: string, body: (page: ConsultantPage) => void): void {
  for (const page of PAGES) {
    test(`${page.name}: ${name}`, () => { body(page); });
  }
}

/** The shipped consultant map (`SHIPPED_PAIRS`): claude, gemini and other ask codex; codex asks claude. */
const SHIPPED: Readonly<Record<string, { readonly vendor: string; readonly model: string; readonly runtime: string }>> = {
  claude: { vendor: 'codex', model: '', runtime: 'codex' },
  codex: { vendor: 'claude', model: '', runtime: 'claude' },
  gemini: { vendor: 'codex', model: '', runtime: 'codex' },
  other: { vendor: 'codex', model: '', runtime: 'codex' },
};

function row(kind: string, over: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    callerKind: kind,
    available: true,
    ...SHIPPED[kind],
    cli: { probed: true, found: true, version: '1.0.0', authSource: 'own auth', note: '' },
    agy: null,
    ...over,
  };
}

function answered(rows: readonly Record<string, unknown>[], side = 'windows'): ProbeShown {
  const answer = parseConsultantsAnswer(0, JSON.stringify({ utc: '2026-10-03T10:00:00.0000000Z', side, consultants: rows }));
  assert.ok(answer.kind === 'answered', 'the fixture report does not parse');

  return answer;
}

const ALL = Object.keys(SHIPPED);

function thisSide(over: Partial<ThisSideHealth> = {}): ThisSideHealth {
  return { label: 'Windows', probe: answered(ALL.map((kind) => row(kind))), files: { report: undefined, checks: {} }, checking: [], runs: {}, ...over };
}

function healthOf(over: Partial<ThisSideHealth>, otherSides: readonly OtherSideHealth[]): ConsultantHealthState {
  return { thisSide: thisSide(over), otherSides, nowMs: Date.parse('2026-10-03T10:01:00.0000000Z') };
}

/** The page, drawn on its Consultant tab with this health, and running. */
function run(on: ConsultantPage, over: Partial<ThisSideHealth> = {}, otherSides: readonly OtherSideHealth[] = [], base: Partial<PanelState> = {}): Page {
  const state = panelState('consultant', { ...base, consultantHealth: healthOf(over, otherSides) });

  return runPanel(state, { html: on.draw(state) });
}

onBothPages('each consultant says whether it answers now, and a server that does not ask says nothing', (on) => {
  const hello = (over: Record<string, string>): string => {
    const page = run(on, { probe: answered(ALL.map((kind) => row(kind, kind === 'claude' ? { hello: { reason: '', sinceUtc: '', checkedUtc: '2026-10-03T09:40:00Z', resetUtc: '', ...over } } : {}))) });

    return [...page.html.matchAll(/<dt>Answers now<\/dt><dd>(.*?)<\/dd>/gu)].map((one) => one[1]!.split(/<[^>]*>/u).join('')).join('|');
  };

  assert.equal(hello({ state: 'answers' }), '● answers · checked at 2026-10-03 09:40 UTC');
  assert.equal(hello({ state: 'refuses', reason: 'sign-in', sinceUtc: '2026-10-03T09:30:00Z' }), '● does not answer: sign-in, since 2026-10-03 09:30 UTC · last checked at 2026-10-03 09:40 UTC');
  assert.match(hello({ state: 'resting' }), /^● not checked now/u);
  assert.match(hello({ state: 'off', checkedUtc: '' }), /switched off$/u);
  assert.match(hello({ state: '<b>later</b>', checkedUtc: '' }), /&lt;b&gt;later/u);
  assert.equal(hello({ state: '' }), '');
});

onBothPages('every value reaches the page escaped — a vendor\'s sentence cannot open a tag', (on) => {
  const page = run(on, { probe: answered(ALL.map((kind) => row(kind, kind === 'claude' ? { available: false, reason: '<img src=x onerror=alert(1)>' } : {}))) });

  assert.doesNotMatch(page.html, /<img src=x/u);
  assert.match(page.html, /&lt;img src=x/u);
});
