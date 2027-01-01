/** The manual tests on the *Gates* tab (issue #1264): one row for a piece of work, and under it its rounds, each with what it came to. */
import { escapeHtml } from './escapeHtml';
import { gateKey, type GateRow, manualKindText, placeHtml, whenText } from './gatesList';
import { endsTheRound, type ManualFeature, type ManualRowPart } from './manualTests';

/** A row of the tab's table with the time it is sorted by. */
export interface LogEntry {
  readonly time: string;
  readonly html: string;
}

type ManualRow = GateRow & { readonly manual: ManualRowPart };
export const isManual = (row: GateRow): row is ManualRow => row.manual !== undefined;

const timeOf = (row: GateRow): string => row.decided ?? row.created;

/** How an answer is said after its count, in the order of the page. */
const SAID: Readonly<Record<string, string>> = { passed: 'passed', failed: 'failed', skipped: 'skipped', cannot_run: 'could not be run', automate: 'given back to the agent', open: 'not answered' };

const countsText = (counts: Readonly<Record<string, number>>): string =>
  Object.keys(SAID).filter((one) => (counts[one] ?? 0) > 0).map((one) => `<span class="${one === 'passed' ? 'passed' : ''}">${counts[one]} ${SAID[one]}</span>`).join(', ');

/** What all rounds came to: a test that passed or was skipped is not asked again, and anything else counts only in the last round. */
function together(rounds: readonly ManualRow[]): Readonly<Record<string, number>> {
  const sent = rounds.filter((row) => row.state === 'answered');
  const all = sent.flatMap((row, at) => Object.entries(row.manual.answers ?? {}).filter(([answer]) => at === sent.length - 1 || !(endsTheRound(answer) || answer === 'open')));

  return all.reduce<Record<string, number>>((sum, [answer, n]) => ({ ...sum, [answer]: (sum[answer] ?? 0) + n }), {});
}

const STATES: Readonly<Record<string, string>> = { closed: 'Closed by the agent, not tested', replaced: 'Replaced by a newer round' };

/** Why a round was never answered. */
const unansweredText = ({ state, manual }: ManualRow): string => [STATES[state] ?? state, manual.replaceReason].filter((one) => one !== undefined).join(': ');

function roundLine(row: ManualRow): string {
  const { manual } = row;
  const came = row.state === 'answered' ? countsText(manual.answers ?? {}) : escapeHtml(unansweredText(row));

  return `<div class="offer"><button type="button" data-command="openGate" data-id="${escapeHtml(gateKey(row))}">Open</button> Round ${manual.round} · ${escapeHtml(manualKindText(manual))} · ${came}</div>`;
}

function rowHtml(key: string, time: string, title: string, place: string, came: string, unfolded: string): string {
  const id = escapeHtml(key);

  return `<tr>
  <td>${escapeHtml(whenText(time))}</td>
  <td class="what"><button type="button" class="unfold" data-unfold="${id}" aria-expanded="false">${escapeHtml(title)}</button><div class="dim">Manual tests · ${place}</div></td>
  <td class="what">${came}</td>
  <td>${came.startsWith('<span') ? 'You' : '—'}</td>
  <td class="actions"></td>
</tr><tr class="detail" data-unfolded="${id}" hidden><td colspan="5">${unfolded}</td></tr>`;
}

/** Why the agent closed the work, and what nobody tested. */
const closedLine = (one: ManualFeature | undefined): string => (one?.closed === undefined ? '' : `<div class="note">Closed by the agent, not tested: ${escapeHtml(one.closed)}${one.open.map((title) => `
· ${escapeHtml(title)}`).join('')}</div>`);

function workEntry(rounds: readonly ManualRow[], feature: ManualFeature | undefined): LogEntry {
  const last = rounds.at(-1)!;
  const time = rounds.map(timeOf).sort().at(-1)!;
  const came = countsText(together(rounds)) || STATES[last.state] || '';

  return { time, html: rowHtml(workOf(last), time, last.title, placeHtml(last), came, `${rounds.map(roundLine).join('')}${closedLine(feature)}`) };
}

/** Work that was closed before any of its rounds was sent or shown. */
const unseenEntry = (one: ManualFeature): LogEntry =>
  ({ time: one.closedAt ?? '', html: rowHtml(one.record, one.closedAt ?? '', one.open[0] ?? one.branch, escapeHtml(`${one.repoName} · ${one.branch}`), STATES['closed']!, closedLine(one)) });

/** A piece of work on its side: two sides may hold copies of one. */
const workOf = (row: ManualRow): string => `${row.side?.key ?? ''}/${row.manual.record}`;

/** The manual tests of every side, without the rounds that wait: those are in the sidebar. */
export function manualEntries(rows: readonly GateRow[], features: readonly ManualFeature[]): readonly LogEntry[] {
  const mine = rows.filter(isManual).filter((row) => row.state !== 'waiting').sort((a, b) => a.manual.round - b.manual.round);
  const works = new Set(mine.map(workOf));
  const closed = features.filter((one) => one.closed !== undefined);

  return [...[...works].map((work) => mine.filter((row) => workOf(row) === work)).map((rounds) => workEntry(rounds, closed.find((one) => one.record === rounds[0]!.manual.record))),
    ...closed.filter((one) => rows.every((row) => row.manual?.record !== one.record)).map(unseenEntry)];
}
