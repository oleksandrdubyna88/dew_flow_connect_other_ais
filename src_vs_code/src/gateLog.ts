import { escapeHtml } from './escapeHtml';
import { type LogEntry, manualEntries } from './gateLogManual';
import { allFeatures, allRows, chosenName, type GateCard, gateKey, type GateRow, type GatesRead, gateStateText, isDecided, LOOK_BUTTON, notRead, type OtherGates, ownNotRead, placeHtml, sidesOf, unreadLine, variantName, wordsOf, whenText, whereRead } from './gatesList';

/**
 * The *Gates* tab of the Review rounds page (issue #1228): every gate file that does not wait for the person, on this side and the others. The files that wait are in the sidebar.
 *
 * <p>It is drawn from the same listings as the sidebar, so a server is read only on a press of ⟳, here as there. A row is short; a press on its title shows what was offered and the note.
 * The rows are HTML from the host, so the page's own script only folds them ({@link GATE_TAB_SCRIPT}). No import of `vscode`.</p>
 */
export function gateLogHtml(read: GatesRead | undefined, others: OtherGates): string {
  const rows = allRows(read, others);
  const drawn: readonly LogEntry[] = rows.filter((row) => row.gate !== 'manual' && row.state !== 'waiting').map((row) => ({ time: timeOf(row), html: fileRows(row) }));
  const entries = [...drawn, ...manualEntries(rows, allFeatures(read, others))].sort((a, b) => b.time.localeCompare(a.time));

  return [tools(read, others), ...ownNotRead(read), ...(entries.length === 0 ? empty(read, others) : [table(entries)]), ...sidesOf(others).filter(notRead).map(unreadLine)].join('\n');
}

/** The time a row is sorted by: of the decision, or of the drawing when nobody decided or an older server does not say when. */
const timeOf = (row: GateRow): string => row.decided ?? row.created;

const LOOK = LOOK_BUTTON.replace('data-command="refreshGates"', 'data-command="refreshGates" data-id="all"');
const MORE = 'Only the newest decided files are listed. The database of their side, <code>coai.db</code>, has all of them.';

const hasMore = (read: GatesRead | undefined, others: OtherGates): boolean => (read?.kind === 'rows' && read.more === true) || sidesOf(others).some((one) => one.more === true);

const tools = (read: GatesRead | undefined, others: OtherGates): string => `<div class="gate-tools"><span>Look again</span>${LOOK}${hasMore(read, others) ? `<span class="dim">${MORE}</span>` : ''}</div>`;

/** Nothing to list. It is said only of sides that were read; of this one, {@link ownNotRead} says why it was not. */
function empty(read: GatesRead | undefined, others: OtherGates): readonly string[] {
  if (read?.kind !== 'rows') {
    return [];
  }

  return [others === 'reading'
    ? '<div class="empty">Reading the gate files…</div>'
    : `<div class="empty">No decided gate files${escapeHtml(whereRead(others))}. A file comes here once you or the models chose at it; one that waits for you is in the sidebar.</div>`];
}

const table = (entries: readonly LogEntry[]): string => `<table class="gates"><thead><tr>
  <th>When</th><th>Title</th><th>Chosen</th><th>By</th><th></th>
</tr></thead><tbody>${entries.map((one) => one.html).join('')}</tbody></table>`;

/** One file: its row, and under it what the title unfolds. */
function fileRows(row: GateRow): string {
  const key = escapeHtml(gateKey(row));

  return `<tr>
  <td>${escapeHtml(whenText(timeOf(row)))}${row.decided === undefined ? ' <span class="dim">(drawn)</span>' : ''}</td>
  <td class="what"><button type="button" class="unfold" data-unfold="${key}" aria-expanded="false">${escapeHtml(row.title)}</button><div class="dim">${row.gate === 'design' ? 'Design' : 'Architecture'} · ${placeHtml(row)}</div></td>
  <td class="what">${escapeHtml(row.state === 'chosen' ? chosenName(row) : gateStateText(row))}</td>
  <td>${by(row)}</td>
  <td class="actions"><button type="button" data-command="openGate" data-id="${key}">Open</button></td>
</tr><tr class="detail" data-unfolded="${key}" hidden><td colspan="5">${row.cards.map((one) => offer(row, one)).join('')}${note(row)}</td></tr>`;
}

const by = (row: GateRow): string => (isDecided(row) ? (row.by === 'models' ? 'Models' : 'You') : '—');

function offer(row: GateRow, one: GateCard): string {
  const facts = [variantName(one.id), one.name, `Effort: ${one.effort}`, `Risk: ${one.risk}`, ...(one.id === row.recommended ? ['Recommended'] : [])];
  const said = escapeHtml(facts.join(' · '));

  return isDecided(row) && one.id === row.chosen ? `<div class="offer took">✓ ${said}</div>` : `<div class="offer">${said}</div>`;
}

const note = (row: GateRow): string => (wordsOf(row) === '' ? '' : `<div class="note">Note: ${escapeHtml(wordsOf(row))}</div>`);

/** The tab's look, in the page's own sheet. */
export const GATE_TAB_CSS = `  .gate-tools { display: flex; align-items: center; gap: 8px; margin: 0 0 6px; }
  .gate-tools .look { background: transparent; color: inherit; border: none; padding: 0 4px; }
  .gate-tools .look:hover:not(:disabled) { background: var(--vscode-toolbar-hoverBackground, transparent); }
  .gate-side { margin: 6px 0; }
  table.gates th { cursor: default; }
  table.gates .dim, .gate-tools .dim { color: var(--vscode-descriptionForeground); font-size: .92em; }
  table.gates .unfold, table.gates .unfold:hover:not(:disabled) { background: none; border: none; padding: 0; color: var(--vscode-textLink-foreground); text-align: left; }
  table.gates .unfold::before { content: '▸ '; }
  table.gates .unfold[aria-expanded="true"]::before { content: '▾ '; }
  table.gates .offer { margin: 2px 0; }
  table.gates .passed { color: color-mix(in srgb, var(--vscode-charts-green) 75%, var(--vscode-foreground)); }
  table.gates .took { font-weight: 600; color: color-mix(in srgb, var(--vscode-charts-green) 75%, var(--vscode-foreground)); }
  table.gates .note { margin-top: 4px; white-space: pre-wrap; overflow-wrap: anywhere; }`;

/** The tab's script: a title folds its row, and a push keeps what is unfolded and where the keyboard is. */
export const GATE_TAB_SCRIPT = `  function unfoldGate(button, on) {
    button.setAttribute('aria-expanded', String(on));
    Array.prototype.forEach.call(document.getElementById('gates-body').querySelectorAll('[data-unfolded]'), function (one) {
      if (one.getAttribute('data-unfolded') === button.getAttribute('data-unfold')) { one.hidden = !on; }
    });
  }
  function gatesPushed(html) {
    var body = document.getElementById('gates-body');
    var open = Array.prototype.map.call(body.querySelectorAll('[data-unfold][aria-expanded="true"]'), function (one) { return one.getAttribute('data-unfold'); });
    var name = function (one) { return [one.getAttribute('data-unfold'), one.getAttribute('data-command'), one.getAttribute('data-id')].join('|'); };
    var on = document.activeElement ? name(document.activeElement) : '';
    body.innerHTML = html;
    Array.prototype.forEach.call(body.querySelectorAll('button'), function (one) {
      if (name(one) === on) { one.focus(); }
    });
    Array.prototype.forEach.call(body.querySelectorAll('[data-unfold]'), function (one) {
      if (open.indexOf(one.getAttribute('data-unfold')) >= 0) { unfoldGate(one, true); }
    });
  }
`;
