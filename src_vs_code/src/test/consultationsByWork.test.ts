import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { type ConsultStats, consultStatsOf } from '../consultStats';
import { consultStatsHtml } from '../consultStatsHtml';
import { ALL_CALLS, type ConsultChoice, ConsultTab } from '../consultTab';
import { closeTarget } from '../consultKind';
import type { LogPeriod } from '../logPeriod';
import { type DbLog, EMPTY_LOG, parseLog } from '../roundsDb';
import { logCommandOf } from '../roundsLogMessages';
import { NOW_UTC, WIRE } from './consultStatsFixture';
import { bundledLogModule, type DomPage, runningDomPage } from './roundsLogPageHarness';

/** The Consultations tab of a server that counts them (issue #1266): the page is run, and the host's half is run beside it. */

const module_ = bundledLogModule();
const statsOf = (over: Readonly<Record<string, unknown>> = {}): ConsultStats => consultStatsOf({ ...WIRE, ...over })!;
const drawn = (stats = statsOf(), choice: ConsultChoice = ALL_CALLS, period: LogPeriod = 'week'): string =>
  consultStatsHtml({ kind: 'stats', stats, period, choice }, { vendors: [], listed: () => undefined }, new Date(NOW_UTC));

function shownOn(html: string, token = 'own#1'): DomPage {
  const page = runningDomPage(module_);
  page.message({ type: 'rows', rows: [], store: token, stores: '' });
  page.message({ type: 'consultations', html, store: token });

  return page;
}

const textOf = (page: DomPage, selector: string): string[] => page.document.querySelectorAll(selector).map((one) => one.textContent.replace(/\s+/g, ' ').trim());
/** The cells of a row, each as its lines. */
const row = (page: DomPage, table: string, index: number): string[][] =>
  page.document.querySelectorAll(`.${table} tbody tr`)[index]!.querySelectorAll('td').map((cell) => cell.querySelectorAll('span').map((one) => one.textContent));
const commands = (page: DomPage, name: string): unknown[] => page.sent.filter((one) => one['command'] === name).map((one) => [one['id'], one['store']]);
function press(page: DomPage, selector: string, index = 0): void {
  const one = page.document.querySelectorAll(selector)[index];
  assert.ok(one !== undefined, `the page draws no ${selector}`);
  one.click();
}

test('the table says for each work what every step owed and got, and one not answering is not the same as nobody', () => {
  const page = shownOn(drawn());

  assert.deepEqual(row(page, 'consult-works', 0)[1], ['cons 12', '12 mandatory', '1 with 1 of 2', '1 with nobody', 'consask 3']);
  assert.deepEqual(page.document.querySelectorAll('.consult-works tbody tr').slice(0, 2).map((one) => one.querySelectorAll('td')[0]!.textContent), ['All work of the week', 'garden · feat/beds']);
  assert.deepEqual(row(page, 'consult-works', 1).slice(1), [['✓ cons', 'consask 1'], ['✓ cons'], ['✓ cons', 'consask 2'], ['cons, 1 of 2', 'consask 2'], ['not yet'], ['cons +1', 'consask 4'], ['not yet']]);
  assert.deepEqual(row(page, 'consult-works', 2).slice(1, 4), [['✗ nobody answered'], ['✓ cons'], ['not needed']]);
  assert.deepEqual(row(page, 'consult-works', 4).at(-1), ['–'], 'a step that the server does not name is not a zero');
  assert.match(textOf(page, '.consult-aside')[0]!, /The newest 4 works of 12 are drawn\. Documents, features, no task: cons 2, consask 14\. Before this version: cons 6, consask 9\./);
  assert.deepEqual(textOf(page, '.consult-who tbody td').slice(0, 8), ['codex', '120', '116', '3', 'quota', '1', 'time limit', '480, 9 failed']);
  assert.equal(textOf(page, '.consult-who tbody td').at(-1), '—', 'a consultant whose checks are not in the answer has no number');
});

test('with three consultants in the period a partial answer is not called 1 of 2, and a second model is no third consultant', () => {
  const more = (over: Readonly<Record<string, string>>): string => drawn(statsOf({ consultants: [...WIRE.consultants, { ...WIRE.consultants[0], ...over }] }));
  const html = more({ consultant: 'gemini' });

  assert.doesNotMatch(html, /1 of 2<\/span>/);
  assert.match(html, /1 not all answered/);
  assert.match(more({ model: 'another' }), /1 of 2<\/span>/);
});

test('a call is one row with everybody it asked, and who did not answer says why', () => {
  const page = shownOn(drawn());
  const rows = page.document.querySelectorAll('.consult-calls tbody tr').map((one) => one.querySelectorAll('td').map((cell) => cell.textContent.replace(/\s+/g, ' ').trim()));

  assert.equal(rows.length, 5);
  assert.match(rows[0]![1]!, /^Writing code · extra$/);
  assert.match(rows[1]![1]!, /^Design gate · mandatory$/);
  assert.match(rows[1]![3]!, /^Claude Code → codex · gpt-5\.6-sol→ antigravity$/);
  assert.match(rows[1]![6]!, /^1 of 2 answeredcodex: quota, since \d\d:\d\d$/);
  assert.match(rows[1]![8]!, /^—/, 'no tokens are known of the one that refused');
  assert.match(rows[2]![1]!, /consask$/);
  assert.match(rows[3]![6]!, /^nobody answeredcodex: time limitantigravity: sign-in$/);
  assert.match(rows[4]![6]!, /^answered$/);
  // Only c1 was answered, is a cons and has no verdict.
  assert.deepEqual(page.document.querySelectorAll('[data-command="closeConsultation"]').map((one) => one.getAttribute('data-id')), ['group-c1']);
});

test('a work, a cell and Show all ask the host, with the database of the rows; a cell without calls is no control', () => {
  const page = shownOn(drawn(), 'wsl:Ubuntu#9');
  press(page, '[data-place="a1|"]');
  press(page, '[data-place="a2|before_plan"]');
  press(page, '[data-place="|other"]');
  assert.deepEqual(commands(page, 'consultChoice'), [['a1|', 'wsl:Ubuntu#9'], ['a2|before_plan', 'wsl:Ubuntu#9'], ['|other', 'wsl:Ubuntu#9']]);
  assert.equal(page.document.querySelectorAll('[data-place="a1|gate_manual"]').length, 0);

  page.message({ type: 'consultations', html: drawn(statsOf({ calls: [WIRE.calls[1]], callsTotal: 1 }), { work: 'a1', step: 'gate_design' }), store: 'wsl:Ubuntu#9' });
  assert.equal(page.document.querySelectorAll('.pick.on').length, 1);
  assert.match(textOf(page, 'h3.chosen')[0]!, /^garden · feat\/beds, Design gate: cons 1, consask 2 Show all$/);
  press(page, 'h3.chosen button');
  press(page, '.pick.on');
  assert.deepEqual(commands(page, 'consultChoice').slice(-2), [['|', 'wsl:Ubuntu#9'], ['|', 'wsl:Ubuntu#9']]);
});

test('the numbers stay when nothing of the newest rows is in the period, and the page marks the period they are of', () => {
  const page = shownOn(drawn(statsOf({ calls: [], callsTotal: 0 }), ALL_CALLS, 'month'));
  const on = (): string[] => textOf(page, '[data-periods="consultations"] .tab.on');

  assert.deepEqual(on(), ['Month']);
  assert.equal(page.document.querySelectorAll('table.consult-works')[0]!.hidden, false);
  assert.equal(page.element('consultations-none').hidden, true);
  press(page, '[data-periods="consultations"] [data-period="year"]');
  assert.deepEqual(commands(page, 'consultPeriod').map((one) => (one as string[])[0]), ['year']);
  assert.deepEqual(on(), ['Year']);
  assert.equal(page.document.querySelectorAll('table.consult-works')[0]!.hidden, false);
});

test('a push keeps the open text, the place in a table and the place of the keyboard', () => {
  const page = shownOn(drawn());
  const open = (): string[] => page.document.querySelectorAll('details').filter((one) => one.open).map((one) => one.getAttribute('data-fold') ?? '');
  const advice = page.document.querySelectorAll('details').find((one) => one.getAttribute('data-fold') === 'c2:antigravity:advice');
  assert.ok(advice !== undefined);
  advice.open = true;
  page.document.querySelectorAll('.consult-box')[1]!.scrollTop = 130;
  page.document.querySelectorAll('[data-place="a3|code"]')[0]!.focus();

  page.message({ type: 'consultations', html: drawn(statsOf({ calls: [{ ...WIRE.calls[0], id: 'c0' }, ...WIRE.calls] })), store: 'own#1' });

  assert.deepEqual(open(), ['c2:antigravity:advice']);
  assert.equal(page.document.querySelectorAll('.consult-box')[1]!.scrollTop, 130);
  assert.equal(page.document.activeElement?.getAttribute('data-place'), 'a3|code');
});

test('a repository, a branch and the words of a model are text on the page', () => {
  const bad = '<img src=x onerror=alert(1)>';
  const html = drawn(statsOf({
    works: [{ ...WIRE.works[0], repo: bad, branch: `"${bad}` }],
    calls: [{ ...WIRE.calls[0], repo: bad, branch: bad, problem: bad, step: bad, plan: bad, consultationId: `"${bad}`, consultants: [{ consultant: bad, model: bad, outcome: bad, reason: bad, sinceUtc: bad, advice: bad }] }],
    consultants: [{ consultant: bad, model: bad, asked: 1, refusedWhy: [{ why: bad, count: 1 }] }],
  }), { work: 'a1', step: '' });

  assert.doesNotMatch(html, /<img/);
  assert.match(html, /&lt;img/);
});

test('an older server: the page hides the rows itself as it always did, and no work is drawn', async () => {
  const log = parseLog(JSON.stringify({ rounds: [], consultations: [] }), true);
  const tab = new ConsultTab(() => Promise.reject(new Error('nothing may be asked')));
  assert.equal(await tab.shown(log, 'own#1', 'day'), undefined);
  const page = shownOn(`<table><tr data-started="${Date.now() - 20 * 86_400_000}"><td>old</td></tr></table>`);

  assert.equal(page.element('consultations-none').hidden, false);
  press(page, '[data-periods="consultations"] [data-period="all"]');
  assert.equal(page.element('consultations-none').hidden, true);
  assert.equal(page.document.querySelectorAll('#consultations-body tr')[0]!.hidden, false);
});

// ---- the host's half

const LOG_: DbLog = { ...EMPTY_LOG, read: true, consultStats: statsOf() };
const only = (id: string): DbLog => ({ ...LOG_, consultStats: statsOf({ calls: [{ ...WIRE.calls[0], id, consultationId: `of-${id}` }] }) });
const firstCall = (shown: Awaited<ReturnType<ConsultTab['shown']>>): string => (shown?.kind === 'stats' ? shown.stats.calls[0]?.id ?? '' : `unread: ${shown?.kind === 'unread' ? shown.why : ''}`);

test('the log itself is enough for its own period; another period or a work is one more read, and it is made once for a log', async () => {
  const asked: unknown[] = [];
  const tab = new ConsultTab((token, since, words) => { asked.push([token, since.length > 0, ...words]); return Promise.resolve(only('read')); });

  assert.equal(firstCall(await tab.shown(LOG_, 'own#1', 'day')), 'c1');
  assert.deepEqual(asked, []);
  tab.setPeriod('all');
  tab.choose({ work: 'a1', step: 'code' }, 'own#1');
  assert.equal(firstCall(await tab.shown(LOG_, 'own#1', 'day')), 'read');
  await tab.shown(LOG_, 'own#1', 'day');
  assert.deepEqual(asked, [['own#1', false, '--calls-work', 'a1', '--calls-step', 'code']]);
  await tab.shown({ ...LOG_ }, 'own#1', 'day');
  assert.equal(asked.length, 2, 'a new log means new numbers');
  assert.equal(closeTarget(tab.drawnCalls().map((one) => ({ ...one, id: one.consultationId })), 'of-read').kind, 'pick');
});

test('a choice belongs to its database: another one starts with everything, and a late press in the old rows is none', async () => {
  const asked: string[][] = [];
  const tab = new ConsultTab((token, _since, words) => { asked.push([token, ...words]); return Promise.resolve(only('read')); });
  await tab.shown(LOG_, 'own#1', 'day');
  tab.choose({ work: 'a1', step: '' }, 'own#1');
  await tab.shown(LOG_, 'own#1', 'day');

  assert.equal(firstCall(await tab.shown(LOG_, 'wsl:Ubuntu#9', 'day')), 'c1');
  tab.choose({ work: 'a2', step: '' }, 'own#1');
  assert.equal(firstCall(await tab.shown(LOG_, 'wsl:Ubuntu#9', 'day')), 'c1');
  assert.deepEqual(asked, [['own#1', '--calls-work', 'a1']]);
});

test('a press that comes while the page reads is the one that is drawn', async () => {
  const held: ((log: DbLog) => void)[] = [];
  const tab = new ConsultTab(() => new Promise((done) => { held.push(done); }));
  await tab.shown(LOG_, 'own#1', 'day');
  tab.setPeriod('week');
  const drawing = tab.shown(LOG_, 'own#1', 'day');
  tab.setPeriod('year');
  held[0]!(only('of the week'));
  await new Promise(setImmediate);
  held[1]!(only('of the year'));

  assert.equal(firstCall(await drawing), 'of the year');
});

test('what could not be read says so, keeps a way to try again, and is asked again', async () => {
  const answers: (DbLog | string)[] = ['that side uses another folder now', only('at last')];
  const tab = new ConsultTab(() => Promise.resolve(answers.shift()!));
  await tab.shown(LOG_, 'own#1', 'day');
  tab.choose({ work: 'a1', step: '' }, 'own#1');
  const failed = await tab.shown(LOG_, 'own#1', 'day');
  assert.equal(failed?.kind, 'unread');

  const page = shownOn(consultStatsHtml(failed!, { vendors: [], listed: () => undefined }));
  assert.match(textOf(page, '#consult-stats')[0]!, /could not be read: that side uses another folder now\./);
  press(page, '#consult-stats button');
  assert.deepEqual(commands(page, 'consultChoice'), [['a1|', 'own#1']]);
  assert.equal(firstCall(await tab.shown(LOG_, 'own#1', 'day')), 'at last');
});

test('only a key and a step that coai knows go into the command line', () => {
  const of = (id: string): string => logCommandOf({ type: 'command', command: 'consultChoice', id, store: 'own#1' }).kind;

  assert.deepEqual(['a1|code', '|other', 'a1|', '|'].map(of), Array(4).fill('consultChoice'));
  assert.deepEqual(['a1', '--x|code', '/w/garden|code', 'a1|rm', 'a1|code --x', ''].map(of), Array(6).fill('ignore'));
});
