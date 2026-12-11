import { CALLER_KINDS, DEFAULT_CONSULT, type ConsultantChoice, type ConsultSettings, type ResolvedConsultant, firstOf, isCallersOwnRuntime } from './consultSettings';
import { optionHtml, rowName, rowPicks, rowsFor, type PickOption } from './catalogPicks';
import { type AlsoMemory, lostAlso } from './consultantAlsoMemory';
import { callerLabel, chooseConsultant, type PickWrites } from './consultantEdit';
import { MAX_CONSULTANTS } from './consultantList';
import { type ConsultantHealthState, consultantHealth } from './consultantHealthState';
import { healthBlock } from './consultantHealthView';
import { escapeHtml } from './escapeHtml';
import { help } from './panelControls';
import type { Vendor } from './vendors';

/**
 * The Settings page's consultant picks (research/PLAN_one_model_catalog.md E4.2): a caller's consultant is CHOSEN from
 * the rows ticked Consultant on Models, where the model itself is edited — and stored as a reference to that row.
 * Pure: the page draws the view, the host applies the writes.
 *
 * <p>Absent is the shipped pair (D2). A pick of a row that is no longer ticked, or no longer there, is shown, selected
 * and named — never cleared (D3): only the person moves it. The caller's own vendor is offered like any other row, with
 * a word about it: a stronger model of the same vendor is a real choice, and the server sees the vendor, never the
 * model.</p>
 */

/** What one caller's picker shows, decided. */
export interface ConsultantPickView {
  readonly options: readonly PickOption[];
  readonly selected: string;
  /** What to say under the picker — a stranded pick, the caller's own vendor — or ''. */
  readonly note: string;
  /** The rows ticked consultant this caller does not ask while it is on its shipped pair, said by name — or ''. */
  readonly unpicked: string;
}

export type { PickWrite, PickWrites } from './consultantEdit';

/** The id of the consultant a caller asks when nothing is stored — '' for a caller this build does not list. */
function shippedVendor(caller: string): string {
  return firstOf(DEFAULT_CONSULT.stored, caller)?.vendor ?? '';
}

/**
 * The row id a stored entry picks. For the FIRST consultant '' is the caller's shipped pair, which is what absence means (D2); a
 * further consultant is always a row — the shipped pair is a choice of the first place alone.
 */
function pickedId(caller: string, stored: ConsultantChoice, position: number): string {
  return position === 0 && isShippedChoice(caller, stored) ? '' : stored.vendor;
}

/** Whether a stored entry is the caller's shipped pair itself: its vendor, with no definition of its own. */
function isShippedChoice(caller: string, stored: ConsultantChoice): boolean {
  const shipped = firstOf(DEFAULT_CONSULT.stored, caller);

  return shipped !== undefined && shipped.vendor === stored.vendor && stored.runtime === '';
}

/**
 * A word about a pick of the caller's own vendor — offered, never refused — or ''. Whether a runtime IS the caller is
 * `consultSettings`' rule: the Gemini CLI's own vendor runs on `antigravity`, so a name-to-name comparison said nothing
 * to the one caller most likely to be pointed back at itself.
 */
function sameVendorNote(caller: string, picked: string, rows: readonly Vendor[]): string {
  const row = rows.find((one) => one.id === picked);

  return row !== undefined && isCallersOwnRuntime(caller, row.runtime) ? 'The same vendor as the caller: it can be a stronger model, but it shares the caller’s blind spots.' : '';
}

/** The words a sentence about one row, or about several, takes. */
const ONE_ROW = { verb: 'is', pick: 'it' } as const;
const SOME_ROWS = { verb: 'are', pick: 'one' } as const;

/** Names as a sentence lists them: "A", "A and B", "A, B and C". */
function namesSaid(names: readonly string[]): string {
  return names.length < 2 ? names.join('') : `${names.slice(0, -1).join(', ')} and ${names.at(-1)!}`;
}

/** The rows ticked consultant other than the caller's shipped pair's own row — none once the caller has picked. */
function unpickedRows(caller: string, picked: string, rows: readonly Vendor[], taken: readonly string[]): readonly string[] {
  const shipped = shippedVendor(caller);

  return picked === '' ? rowsFor('consultant', rows).filter((row) => row.id !== shipped && !taken.includes(row.id.toLowerCase())).map(rowName) : [];
}

/**
 * Why a ticked row is not asked (operator, 2026-10-10): a tick on Models only makes a row AVAILABLE — the caller's pick
 * decides, and absence is the shipped pair (D2), which stays the rule. So a caller on its pair says, by name, which
 * ticked rows it is not asking and where to pick them. '' when it has picked, or nothing else is ticked.
 */
function unpickedNote(caller: string, picked: string, rows: readonly Vendor[], taken: readonly string[]): string {
  const names = unpickedRows(caller, picked, rows, taken);
  const words = names.length === 1 ? ONE_ROW : SOME_ROWS;

  return names.length === 0 ? '' : `${namesSaid(names)} ${words.verb} ticked cons on Models, but ${callerLabel(caller)} `
    + `still asks the shipped pair — pick ${words.pick} here to use it.`;
}

/** A quiet line under a pick, of one kind — '' when there is nothing to say. */
function hintLine(kind: string, text: string): string {
  return text.length === 0 ? '' : `\n  <div class="hint ${kind}">${escapeHtml(text)}</div>`;
}

/**
 * One picker of one caller.
 *
 * @param stored the entry as stored (`ConsultSettings.stored`, the shipped pair where the caller has none)
 * @param rows every catalog row (`PanelState.catalogRows`)
 * @param taken the row ids the caller's OTHER consultants hold — never offered here, since a row is asked once
 * @param position the place in the caller's list: 0 is the first, which alone may be "the shipped pair"
 */
export function consultantPickView(caller: string, stored: ConsultantChoice, rows: readonly Vendor[], taken: readonly string[] = [], position = 0): ConsultantPickView {
  return pickViewAt(caller, stored, rows, taken, position);
}

function pickViewAt(caller: string, stored: ConsultantChoice, rows: readonly Vendor[], taken: readonly string[], position: number): ConsultantPickView {
  const picked = pickedId(caller, stored, position);
  const shipped = shippedVendor(caller);
  const picks = rowPicks('consultant', picked, rows, 'This caller');
  const free = picks.options.filter((one) => one.value === picked || !taken.includes(one.value.toLowerCase()));

  return {
    options: position === 0 ? [{ value: '', label: `The shipped pair — ${shipped}`, disabled: false }, ...free] : free,
    selected: picked,
    note: picks.note || sameVendorNote(caller, picked, rows),
    unpicked: position === 0 ? unpickedNote(caller, picked, rows, taken) : '',
  };
}

/**
 * What a pick saves — `chooseConsultant` at a place (the first by default): the `consultants` map with this caller's entry at that place
 * a reference to the row, the places beside it left as written; removed, for the shipped pair alone. Never the rows: a pick moves which
 * row a caller asks, and a row is removed only on Models.
 *
 * @param current the stored map, read through the side-aware reader
 */
export function consultantPickWrites(current: Readonly<Record<string, unknown>>, caller: string, rowId: string, rows: readonly Vendor[], position = 0): PickWrites {
  return chooseConsultant(current, caller, position, rowId, rows);
}

/** What the caller's consultant runs on, as resolved — or why it cannot run. */
function runsOn(resolved: ResolvedConsultant): string {
  return resolved.kind === 'definition' ? `Runs on ${resolved.runtime}, ${modelWords(resolved.model)}.` : resolved.why;
}

function modelWords(model: string): string {
  return model.length > 0 ? `model ${model}` : 'its own default model';
}

/** What the Cons tab knows about the several-consultants guard beside the stored map: the last `also` this extension wrote (D14). */
export interface ManyView {
  readonly memory: AlsoMemory;
  /** What the installed coai-mcp lists, or `undefined` until it has answered — a further consultant's Check is disabled against one without `consultantsMany`. */
  readonly features?: readonly string[] | undefined;
}

/** Said under a caller that asks (or may ask) more than one model — what asking several means for the call. */
const GROUP_HINT = 'These models answer one cons call at the same time, each separately. The call waits for the slowest and counts once against Calls per session.';

/** The id of a picker: the first keeps the id it always had; a further one carries its place. */
function pickerId(caller: string, position: number): string {
  return position === 0 ? `consult-row-${caller}` : `consult-row-${caller}-p${position}`;
}

/** A quiet link that posts a command — Remove, Ask first, Put them back. */
function linkButton(command: string, id: string, text: string): string {
  return `<button type="button" class="link" data-command="${command}" data-id="${escapeHtml(id)}">${text}</button>`;
}

/** The row ids a caller's consultants hold, lower case, the shipped pair standing for the id it asks. */
function heldIds(caller: string, chosen: readonly ConsultantChoice[]): readonly string[] {
  return chosen.map((one, at) => (pickedId(caller, one, at) || shippedVendor(caller)).toLowerCase());
}

/** What a picker's links are: Remove while more than one is asked, and Ask first for a further one. */
function pickerLinks(caller: string, position: number, count: number): string {
  const remove = count > 1 ? ` ${linkButton('removeConsultant', `${caller}:${position}`, 'Remove')}` : '';
  const promote = position > 0 ? ` ${linkButton('promoteConsultant', `${caller}:${position}`, 'Ask first')}` : '';

  return remove + promote;
}

/** The facts of one caller its pickers are drawn from. */
interface CallerPicks {
  readonly caller: { id: string; label: string };
  readonly chosen: readonly ConsultantChoice[];
  readonly resolved: readonly ResolvedConsultant[];
  readonly rows: readonly Vendor[];
}

function picksOf(caller: { id: string; label: string }, consult: ConsultSettings, rows: readonly Vendor[]): CallerPicks {
  return {
    caller, rows,
    chosen: consult.stored[caller.id] ?? DEFAULT_CONSULT.stored[caller.id]!,
    resolved: consult.byCaller[caller.id] ?? DEFAULT_CONSULT.byCaller[caller.id]!,
  };
}

/** The label of a picker: the first says whose consultant it is, a further one that it asks too. */
function labelOf(caller: { id: string; label: string }, at: number): string {
  return at === 0 ? `${help('consultCaller')}${escapeHtml(caller.label)} asks` : 'and also asks';
}

/** One picker of one caller, with what it runs on, what is said about the pick, and the health block of the consultant it picks. */
function pickerHtml(picks: CallerPicks, at: number, healthHtml: string): string {
  const { caller, chosen, rows } = picks;
  const held = heldIds(caller.id, chosen);
  const view = consultantPickView(caller.id, chosen[at]!, rows, held.filter((_id, place) => place !== at), at);
  const resolved = picks.resolved[at];
  const id = pickerId(caller.id, at);

  return `<div class="field consult-pick">
  <label for="${id}">${labelOf(caller, at)}</label>
  <select id="${id}" data-setting="consultantRow" data-caller="${caller.id}" data-position="${at}">${view.options.map((one) => optionHtml(one, view.selected)).join('')}</select>${pickerLinks(caller.id, at, chosen.length)}
  <div class="hint">${escapeHtml(resolved === undefined ? '' : runsOn(resolved))}</div>${hintLine('stranded', view.note) + hintLine('unpicked', view.unpicked)}
${healthHtml}
</div>`;
}

/** The rows a caller may still add: ticked consultant, and not one of the models it already asks — none once it asks the most. */
function addableRows(caller: string, chosen: readonly ConsultantChoice[], rows: readonly Vendor[]): readonly PickOption[] {
  const held = heldIds(caller, chosen);

  return chosen.length >= MAX_CONSULTANTS ? [] : rowsFor('consultant', rows).filter((row) => !held.includes(row.id.toLowerCase())).map((row) => ({ value: row.id, label: rowName(row), disabled: false }));
}

/** The picker that adds another model — present while the caller asks fewer than the most and an unchosen row is ticked. */
function addPickerHtml(caller: string, count: number, addable: readonly PickOption[]): string {
  const options: readonly PickOption[] = [{ value: '', label: 'Add another model…', disabled: false }, ...addable];
  const id = `${pickerId(caller, count)}-add`;

  return `<div class="field consult-pick consult-add">
  <label for="${id}">Also ask</label>
  <select id="${id}" data-setting="consultantRow" data-caller="${caller}" data-position="${count}">${options.map((one) => optionHtml(one, '')).join('')}</select>
</div>`;
}

/** What the reader said about this caller's entry — a name asked once, an entry set aside, a list the server cannot parse. */
function complaintsHtml(caller: string, consult: ConsultSettings): string {
  return (consult.complaints?.[caller] ?? []).map((line) => hintLine('stale', line)).join('');
}

/**
 * The note for a caller whose `also` is gone while its first consultant is the one it was written beside: an extension from before
 * several models, or a window of this one that is older, saved a pick over the whole entry (D14). It offers the models back and puts
 * nothing back until it is pressed — they may have been removed on purpose.
 */
function lostHtml(caller: { id: string; label: string }, consult: ConsultSettings, rows: readonly Vendor[], many: ManyView): string {
  const lost = lostAlso(many.memory, caller.id, consult.stored[caller.id] ?? []);
  const names = (lost ?? []).map((name) => { const row = rows.find((one) => one.id === name); return row === undefined ? name : rowName(row); });

  return lost === undefined ? '' : `\n<div class="hint stale">${escapeHtml(`${caller.label} was asking ${namesSaid(names)} beside its first model, and they are gone from the setting — another window or an older version of the extension saved a pick over them.`)} ${linkButton('restoreAlso', caller.id, 'Put them back')}</div>`;
}

/** The line that says what asking several means — drawn once a caller asks several, or may be given more. */
function groupHtml(count: number, addable: readonly PickOption[]): string {
  return count > 1 || addable.length > 0 ? hintLine('group', GROUP_HINT) : '';
}

/** What follows a caller's pickers: the picker that adds one, what is said about asking several, the reader's complaints and the way back. */
function tailHtml(picks: CallerPicks, consult: ConsultSettings, many: ManyView): string {
  const { caller, chosen, rows } = picks;
  const addable = addableRows(caller.id, chosen, rows);
  const add = addable.length > 0 ? `\n${addPickerHtml(caller.id, chosen.length, addable)}` : '';

  return `${add}${groupHtml(chosen.length, addable)}${complaintsHtml(caller.id, consult)}${lostHtml(caller, consult, rows, many)}`;
}

/** One caller: its pickers in order, the picker that adds one, and what is said about asking several. */
function pickHtml(caller: { id: string; label: string }, consult: ConsultSettings, rows: readonly Vendor[], health: ConsultantHealthState | undefined, many: ManyView): string {
  const picks = picksOf(caller, consult, rows);
  const pickers = picks.chosen.map((_one, at) => pickerHtml(picks, at, pickHealth(caller.id, at, consult, health, many.features))).join('\n');

  return `<div class="consult-caller" data-caller="${caller.id}">
${pickers}${tailHtml(picks, consult, many)}
</div>`;
}

/**
 * The health block under one pick (each side's facts, this side's paid Check, agy's allow rule and its Copy), decided by
 * `consultantHealth` and drawn by `healthBlock` (research/PLAN_one_model_catalog.md E5.1b; one per consultant since E2.S4 of
 * todo/PLAN_cons_asks_several_consultants.md). Empty while the panel has no health to give.
 */
function pickHealth(kind: string, position: number, consult: ConsultSettings, health: ConsultantHealthState | undefined, features: readonly string[] | undefined): string {
  return healthBlock(health === undefined ? undefined : consultantHealth(kind, position, consult, health, features));
}

/**
 * Every caller's pickers — what the Consultant tab draws under its switch.
 *
 * @param health what the server says about each caller's consultant (`PanelState.consultantHealth`), or `undefined`
 *   before the first probe
 * @param many the guard's memory, or nothing before the panel has read it
 */
export function consultantPicksHtml(consult: ConsultSettings, rows: readonly Vendor[], health: ConsultantHealthState | undefined, many: ManyView = { memory: {} }): string {
  return `${CALLER_KINDS.map((caller) => pickHtml(caller, consult, rows, health, many)).join('\n')}
<div class="hint">Each caller asks the model you pick here. Its model, effort and prompt are edited on its card on Models.</div>`;
}
