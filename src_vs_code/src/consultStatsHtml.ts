/**
 * The Consultations tab when coai-mcp counts them (issue #1266; the drawing that the person chose is the table by work).
 *
 * <p>Strings only, built by the host; the repository, the branch and every word of a model are data, and escaped. The page's own half is {@link CONSULT_STATS_SCRIPT}.</p>
 */
import { foldedCell } from './consultationFold';
import { outcomeBySaid, outcomeSaid } from './consultations';
import { coveredSaid, kindOf } from './consultKind';
import { type ConsultAnswer, type ConsultantCount, type ConsultCall, type ConsultStats, type ConsultWork, OTHER_STEPS, type ReasonCount, type StepCount, stepSaid, WORK_STEPS } from './consultStats';
import { ALL_CALLS, type ConsultChoice, choiceId, type ConsultShown } from './consultTab';
import { escapeHtml } from './escapeHtml';
import type { LogPeriod } from './logPeriod';
import { repoNameOf } from './pathTail';
import { consultationCost, type PriceLookup, priceOfLine, shortNumber } from './usage';
import type { Vendor } from './vendors';

const PERIODS: Readonly<Record<LogPeriod, string>> = { day: 'All work of today', week: 'All work of the week', month: 'All work of the month', year: 'All work of the year', all: 'All work' };

/** What the calls are priced with: the rows of the panel and the public lists, as everywhere on this page. */
export interface ConsultPrices {
  readonly vendors: readonly Vendor[];
  readonly listed: PriceLookup;
}

/** The tab. The period is in the markup, so that the page marks the one that these numbers are of. */
export function consultStatsHtml(shown: ConsultShown, prices: ConsultPrices, now = new Date()): string {
  return `<div id="consult-stats" data-of-period="${shown.period}">${shown.kind === 'stats' ? tables(shown, prices, now) : unread(shown.why, shown.choice)}</div>`;
}

const unread = (why: string, choice: ConsultChoice): string =>
  `<div class="failed" role="status">The consultations could not be read: ${escapeHtml(why.replace(/\.$/, ''))}. ${press(choice, 'Try again', 'secondary')}</div>`;

const tables = ({ stats, period, choice }: Extract<ConsultShown, { kind: 'stats' }>, prices: ConsultPrices, now: Date): string => [
  '<h3>Consultations by work</h3>',
  worksTable(stats, period, choice),
  aside(stats, choice),
  listHead(stats, choice),
  callsTable(stats.calls, prices, now),
  '<h3>Who answered, cons and consask together</h3>',
  whoTable(stats.consultants),
].join('\n');

/** A button that chooses what the list shows. The page sends it to the host, which asks coai-mcp. */
function press(choice: ConsultChoice, html: string, kind: string): string {
  return `<button type="button" class="${kind}" data-command="consultChoice" data-id="${escapeHtml(choiceId(choice))}">${html}</button>`;
}

/** A work or a cell: pressed again, it shows every consultation again. */
function pick(choice: ConsultChoice, chosen: ConsultChoice, html: string): string {
  const on = choiceId(choice) === choiceId(chosen);

  return `<button type="button" class="pick${on ? ' on' : ''}" aria-pressed="${on}" title="${on ? 'Show every consultation again' : 'Show only these consultations below'}" data-place="${escapeHtml(choiceId(choice))}" data-command="consultChoice" data-id="${escapeHtml(choiceId(on ? ALL_CALLS : choice))}">${html}</button>`;
}

// ---- the works

function worksTable({ steps, works, consultants }: ConsultStats, period: LogPeriod, chosen: ConsultChoice): string {
  const part = partSaid(consultants);
  const cell = (cells: readonly StepCount[], work: string, lines: (one: StepCount, part: string) => readonly string[]) => ({ id }: { readonly id: string }): string => {
    const one = cells.find(({ step }) => step === id);

    return `<td>${one === undefined ? line('dim', '–') : cellHtml(one, { work, step: id }, chosen, lines(one, part).join(''))}</td>`;
  };
  const rows = works.map((work) => `<tr><td>${pick({ work: work.key, step: '' }, chosen, escapeHtml(workName(work)))}</td>${WORK_STEPS.map(cell(work.cells, work.key, dutyLines)).join('')}</tr>`).join('');

  return `<div class="wrap consult-box"><table class="consult-works"><thead><tr><th>Work</th>${WORK_STEPS.map(({ label }) => `<th>${label}</th>`).join('')}</tr></thead><tbody>`
    + `<tr class="sum"><td>${PERIODS[period]}</td>${WORK_STEPS.map(cell(steps, '', sumLines)).join('')}</tr>${rows}</tbody></table></div>`;
}

/** Only a cell that has calls leads to them; what a step still owes is plain text. */
const cellHtml = (one: StepCount, choice: ConsultChoice, chosen: ConsultChoice, html: string): string => (one.cons + one.consask > 0 ? pick(choice, chosen, html) : html);

const workName = ({ repo, repoPath, branch }: Pick<ConsultWork, 'repo' | 'repoPath' | 'branch'>): string => [repo || repoNameOf(repoPath), branch].filter((one) => one !== '').join(' · ') || 'no repository';

const line = (kind: string, text: string): string => `<span class="${kind}">${text}</span>`;
const some = (count: number, kind: string, text: string): readonly string[] => (count > 0 ? [line(kind, text)] : []);

/** `1 of 2` is true only where no more than two were ever asked; one of them may have had two models. */
const partSaid = (consultants: readonly ConsultantCount[]): string => (new Set(consultants.map((one) => one.consultant)).size === 2 ? '1 of 2' : NOT_ALL);
const NOT_ALL = 'not all';

const sumLines = (one: StepCount, part: string): readonly string[] => [
  ...some(one.cons, 'plain', `cons ${one.cons}`),
  ...some(one.mandatory, 'dim', `${one.mandatory} mandatory`),
  ...some(one.partly, 'bad', part === NOT_ALL ? `${one.partly} not all answered` : `${one.partly} with ${part}`),
  ...some(one.nobody, 'bad', `${one.nobody} with nobody`),
  ...some(one.notCounted, 'dim', `${one.notCounted} stopped`),
  ...some(one.consask, 'plain', `consask ${one.consask}`),
];

const DUTIES: Readonly<Record<string, (part: string) => string>> = {
  answered: () => line('good', '✓ cons'),
  partly: (part) => line('bad', `cons, ${part}`),
  not_answered: () => line('bad', '✗ nobody answered'),
  not_yet: () => line('dim', 'not yet'),
  not_needed: () => line('dim', 'not needed'),
};

/** What the step owed first, then what was asked beyond that. */
function dutyLines(one: StepCount, part: string): readonly string[] {
  const lines = [
    ...(Object.hasOwn(DUTIES, one.duty) ? [DUTIES[one.duty]!(part)] : []),
    ...some(one.cons - one.mandatory, 'plain', `cons +${one.cons - one.mandatory}`),
    ...some(one.consask, 'dim', `consask ${one.consask}`),
  ];

  return lines.length === 0 ? [line('dim', '–')] : lines;
}

/** How many works there are beside the drawn ones, and the calls that belong to no step of a work. */
function aside({ works, worksTotal, steps }: ConsultStats, chosen: ConsultChoice): string {
  const more = worksTotal > works.length ? [`The newest ${works.length} works of ${worksTotal} are drawn.`] : [];
  const others = OTHER_STEPS.flatMap(({ id }) => steps.filter((one) => one.step === id && one.cons + one.consask > 0))
    .map((one) => `${pick({ work: '', step: one.step }, chosen, stepSaid(one.step))}: ${counts([one])}.`);

  return [...more, ...others].length === 0 ? '' : `<p class="consult-aside">${[...more, ...others].join(' ')}</p>`;
}

const sum = (cells: readonly StepCount[], of: 'cons' | 'consask'): number => cells.reduce((all, one) => all + one[of], 0);
const counts = (cells: readonly StepCount[]): string => `cons ${sum(cells, 'cons')}, consask ${sum(cells, 'consask')}`;

// ---- the list

const joined = (...parts: readonly string[]): string => parts.filter((one) => one !== '').join(', ');

function listHead(stats: ConsultStats, choice: ConsultChoice): string {
  const { calls, callsTotal } = stats;
  const capped = callsTotal > calls.length ? `the newest ${calls.length} of ${callsTotal} are drawn` : '';
  if (choiceId(choice) === choiceId(ALL_CALLS)) {
    return `<h3>${joined('Consultations, newest first', capped)}</h3>`;
  }
  const { name, cells } = choice.work === '' ? { name: '', cells: stats.steps } : chosenWork(stats, choice.work);
  const ofStep = cells.filter((one) => ['', one.step].includes(choice.step));

  return `<h3 class="chosen"><span>${escapeHtml(joined(name, stepSaid(choice.step)))}: ${joined(counts(ofStep), capped)}</span> ${press(ALL_CALLS, 'Show all', 'secondary')}</h3>`;
}

/** In another period the work may be in no row of the table. */
function chosenWork({ works }: ConsultStats, key: string): { readonly name: string; readonly cells: readonly StepCount[] } {
  const work = works.find((one) => one.key === key);

  return work === undefined ? { name: 'The chosen work', cells: [] } : { name: workName(work), cells: work.cells };
}

const COLUMNS = ['Started', 'Step', 'For', 'Who asked whom', 'Where', 'Turns', 'How it ended', 'Outcome', 'Tokens', 'Cost', 'What was asked', 'What was advised'];
const NUMBERS: readonly string[] = ['Turns', 'Tokens', 'Cost'];

function callsTable(calls: readonly ConsultCall[], prices: ConsultPrices, now: Date): string {
  if (calls.length === 0) {
    return '<div class="empty">No consultation here in this period.</div>';
  }
  const head = COLUMNS.map((one) => `<th${NUMBERS.includes(one) ? ' class="num"' : ''}>${one}</th>`).join('');
  // A verdict is of the whole consultation, so its button stands once: in the newest of its calls.
  const closable = new Set(calls.map((one) => calls.find((other) => other.consultationId === one.consultationId)));

  return `<div class="wrap consult-box"><table class="consult-calls"><thead><tr>${head}</tr></thead><tbody>${calls.map((one) => callRow(one, closable.has(one), prices, now)).join('')}</tbody></table></div>`;
}

function callRow(call: ConsultCall, closable: boolean, prices: ConsultPrices, now: Date): string {
  return `<tr><td>${escapeHtml(momentOf(call.startedUtc, now))}</td><td>${stepCell(call)}</td><td>${forCell(call)}</td><td>${whoCell(call)}</td><td>${escapeHtml(workName(call))}</td>
    <td class="num">${call.turn || '—'}</td><td>${endCell(call, now)}</td><td>${outcomeCell(call)}${closable ? closeControl(call) : ''}</td>
    <td class="num">${each(call, tokensOf)}</td><td class="num cost">${each(call, (one) => costOf(one, prices))}</td>
    <td class="what">${foldedCell(call.problem, `${call.id}:problem`)}</td><td class="what">${adviceCell(call)}</td></tr>`;
}

const each = (call: ConsultCall, draw: (one: ConsultAnswer, index: number) => string): string => call.consultants.map((one, index) => `<div>${draw(one, index)}</div>`).join('') || '—';

function stepCell(call: ConsultCall): string {
  if (call.step === 'before_version') {
    return line('dim', 'before this version');
  }
  const how = call.tool === 'consask' ? 'consask' : call.mandatory ? '<b>mandatory</b>' : 'extra';

  return `${escapeHtml(stepSaid(call.step))} · ${how}`;
}

/** The epics and the plan of an ordered consultation, as the column always had them. */
function forCell({ kind, epics, plan }: ConsultCall): string {
  const said = [kindOf(kind), coveredSaid(kind, epics)].filter((one) => one !== '' && one !== 'stuck').join(' · ');
  const file = plan === '' ? '' : `<div class="dim" title="${escapeHtml(plan)}">${escapeHtml(repoNameOf(plan))}</div>`;

  return `${escapeHtml(said)}${file}` || '—';
}

const CALLERS: Readonly<Record<string, string>> = { claude: 'Claude Code', codex: 'Codex', gemini: 'Gemini', '': 'An AI' };
const callerOf = (kind: string): string => (Object.hasOwn(CALLERS, kind) ? CALLERS[kind]! : 'Another client');
const nameOf = ({ consultant, model }: Pick<ConsultAnswer, 'consultant' | 'model'>): string => [consultant, model].filter((one) => one !== '').join(' · ');

/** One line for each consultant, level with its tokens and its cost. */
function whoCell(call: ConsultCall): string {
  const caller = escapeHtml(callerOf(call.callerKind));

  return call.consultants.map((one, index) => `<div>${index === 0 ? `${caller} ` : ''}→ ${escapeHtml(nameOf(one))}</div>`).join('') || caller;
}

const ENDS: Readonly<Record<string, string>> = { refused: 'refused', failed: 'failed', timed_out: 'time limit', cancelled: 'stopped', withheld: 'held back', not_called: 'not asked' };

function endCell(call: ConsultCall, now: Date): string {
  const without = call.consultants.filter((one) => one.outcome !== 'answered');

  return (call.endedUtc === '' ? line('dim', 'running') : headline(call, without.length)) + without.map((one) => `<div>${escapeHtml(`${one.consultant}: ${whyOf(one, now)}`)}</div>`).join('');
}

function headline(call: ConsultCall, without: number): string {
  const all = call.consultants.length;
  if (without === 0) {
    return NOBODY_MISSED[all] ?? line('good', 'all answered');
  }

  return line('bad', without === all ? 'nobody answered' : `${all - without} of ${all} answered`);
}

/** No answer is missing of no consultant at all, and of the only one. */
const NOBODY_MISSED: readonly string[] = [line('dim', 'no answer on record'), line('good', 'answered')];

const whyOf = ({ outcome, reason, sinceUtc, resetUtc }: ConsultAnswer, now: Date): string =>
  [reason || (ENDS[outcome] ?? outcome.replace(/_/g, ' ')), moment('since', sinceUtc, now), moment('back at', resetUtc, now)].filter((one) => one !== '').join(', ');

const moment = (word: string, utc: string, now: Date): string => (utc === '' ? '' : `${word} ${momentOf(utc, now)}`);

/** `12:05` today, else the day too; local time. What is no moment is shown as it came. */
function momentOf(utc: string, now: Date): string {
  const at = new Date(utc);
  if (Number.isNaN(at.getTime())) {
    return utc;
  }
  const time = at.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', hour12: false });

  return at.toDateString() === now.toDateString() ? time : `${dayOf(at, now)}, ${time}`;
}

const dayOf = (at: Date, now: Date): string => at.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', ...(at.getFullYear() === now.getFullYear() ? {} : { year: 'numeric' }) });

/** `consask` has no verdict. */
function outcomeCell({ tool, outcome, outcomeBy }: ConsultCall): string {
  const by = outcome === '' ? '' : outcomeBySaid(outcomeBy);

  return tool === 'consask' ? '—' : `${escapeHtml(outcomeSaid(outcome))}${by === '' ? '' : ` ${line('dim', by)}`}`;
}

/** As in the table before: for a consultation that somebody answered and nobody judged. */
function closeControl({ consultationId, outcome, consultants }: ConsultCall): string {
  const open = ['', 'lapsed'].includes(outcome) && consultants.some((one) => one.outcome === 'answered');

  return consultationId !== '' && open
    ? ` <button type="button" class="decided" data-command="closeConsultation" data-id="${escapeHtml(consultationId)}" title="Record how this consultation ended">record…</button>`
    : '';
}

const tokensOf = ({ tokensIn = 0, tokensOut = 0 }: ConsultAnswer): string => (tokensIn + tokensOut > 0 ? escapeHtml(shortNumber(tokensIn + tokensOut)) : '—');

function costOf({ consultant, model, costUsd, ...tokens }: ConsultAnswer, { vendors, listed }: ConsultPrices): string {
  const cost = consultationCost(costUsd ?? null, orNone(tokens.tokensIn), orNone(tokens.tokensOut), priceOfLine(consultant, model, vendors, listed));

  return `<span${cost.estimated ? ' class="est"' : ''}>${escapeHtml(cost.text)}</span>`;
}

const orNone = (count: number | undefined): number => count ?? 0;

function adviceCell(call: ConsultCall): string {
  const said = call.consultants.filter((one) => one.advice !== '');
  const name = (one: ConsultAnswer): string => (said.length > 1 ? `<b>${escapeHtml(one.consultant)}</b> ` : '');

  return said.map((one) => `<div>${name(one)}${foldedCell(one.advice, `${call.id}:${nameOf(one)}:advice`)}</div>`).join('') || '—';
}

// ---- who answered

function whoTable(consultants: readonly ConsultantCount[]): string {
  if (consultants.length === 0) {
    return '<div class="empty">Nobody was asked in this period.</div>';
  }
  const rows = consultants.map((one) => `<tr><td>${escapeHtml(nameOf(one))}</td><td class="num">${one.asked}</td><td class="num">${one.answered}</td>${without(one.refused, one.refusedWhy)}${without(one.failed, one.failedWhy)}<td class="num">${checksOf(one)}</td></tr>`).join('');

  return `<div class="wrap consult-box"><table class="consult-who"><thead><tr><th>Consultant</th><th class="num">Asked</th><th class="num">Answered</th><th class="num">Refused</th><th>Why</th><th class="num">Failed</th><th>Why</th><th class="num">Checks by coai</th></tr></thead><tbody>${rows}</tbody></table></div>`;
}

const without = (count: number, why: readonly ReasonCount[]): string => `<td class="num${count > 0 ? ' bad' : ''}">${count}</td><td>${why.map((one) => escapeHtml(why.length === 1 ? one.why : `${one.why} ${one.count}`)).join(', ')}</td>`;

function checksOf({ checks, checksFailed = 0 }: ConsultantCount): string {
  if (checks === undefined) {
    return '—';
  }

  return checksFailed > 0 ? `${checks}, ${checksFailed} failed` : String(checks);
}
