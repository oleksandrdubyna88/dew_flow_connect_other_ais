import { pickRefusal } from './catalogPicks';
import { CALLER_KINDS, firstOf, DEFAULT_CONSULT } from './consultSettings';
import { MAX_CONSULTANTS, rawEntriesOf, valueOfEntries } from './consultantList';
import type { Vendor } from './vendors';

/**
 * What a person's presses on the Cons tab write — choose, add, remove and promote one of a caller's consultants — as PURE functions
 * of the stored `coai.consultants` map (E2.S3 of todo/PLAN_cons_asks_several_consultants.md, D14). The host saves what they return;
 * the page never decides what is stored.
 *
 * <p>The stored value is rebuilt from RAW entries ({@link rawEntriesOf}), so an entry a person wrote by hand — a definition, a
 * model, an endpoint — survives a press on its neighbour. The one entry a press changes is replaced whole by a reference to a catalog
 * row (`{ vendor: '<row id>' }`), as a pick has always done; the others are left exactly as written.</p>
 *
 * <p>Each refusal is a sentence, and a refused press writes nothing. The messages come from a webview, so every one of them is
 * checked here whether or not the page could have posted it.</p>
 */

/** One setting the host saves, in order. */
export interface PickWrite {
  readonly key: string;
  readonly value: unknown;
}

/** What a press asks the host to save — nothing, with the reason, when the press is not one the page offers. */
export interface PickWrites {
  readonly writes: readonly PickWrite[];
  readonly refusal: string;
}

/** A stored consultant entry as written — raw, so a hand-written definition survives a press on its neighbour. */
export type Entry = Record<string, unknown>;

const NOTHING: PickWrites = { writes: [], refusal: '' };

function refused(refusal: string): PickWrites {
  return { writes: [], refusal };
}

function saving(value: unknown): PickWrites {
  return { writes: [{ key: 'consultants', value }], refusal: '' };
}

/** A caller as the page names it — "Claude Code" — or its id for one this build does not list. */
export function callerLabel(caller: string): string {
  return CALLER_KINDS.find((one) => one.id === caller)?.label ?? caller;
}

/** An id this build does not emit is refused before it indexes anything (`__proto__` would read Object.prototype). */
function unknownCaller(caller: string): string {
  return CALLER_KINDS.some((one) => one.id === caller) ? '' : `There is no caller called ${caller}.`;
}

/**
 * A place that is not a whole number from 0 to `last` — it arrives in a webview message. A choice may name the place just past the
 * maximum (the add picker of a full caller, which it then refuses by name); a removal or a promotion may not.
 */
function unplaceable(position: number, last: number): string {
  return Number.isInteger(position) && position >= 0 && position <= last ? '' : `There is no place ${String(position)} in a caller's consultants.`;
}

/** The name an entry asks for — its `vendor`, trimmed — or '' when it has none. */
export const nameOf = (entry: Entry): string => (typeof entry['vendor'] === 'string' ? entry['vendor'].trim() : '');

/** The caller's stored entries — an entry with no vendor is no entry, as the reader reads it. */
function storedEntries(current: Readonly<Record<string, unknown>>, caller: string): readonly Entry[] {
  const entries = rawEntriesOf(current[caller]);

  return nameOf(entries[0] ?? {}).length === 0 ? [] : entries.filter((one) => nameOf(one).length > 0);
}

/** The caller's shipped pair as a stored reference: what the first picker shows as "The shipped pair". */
export function shippedEntry(caller: string): Entry {
  return { vendor: firstOf(DEFAULT_CONSULT.stored, caller)?.vendor ?? '' };
}

/** What the caller asks NOW: its stored entries, or its shipped pair where it has none. */
function askedNow(current: Readonly<Record<string, unknown>>, caller: string): readonly Entry[] {
  const stored = storedEntries(current, caller);

  return stored.length > 0 ? stored : [shippedEntry(caller)];
}

/** Whether an entry is exactly the caller's shipped pair as a bare reference — which is what absence means. */
function isShippedPair(entry: Entry, caller: string): boolean {
  return Object.keys(entry).length === 1 && nameOf(entry) === nameOf(shippedEntry(caller));
}

/** Whether the entries that remain are the caller's shipped pair alone, as a bare reference, and the press is one that returns a caller to it. */
function backToPair(entries: readonly Entry[], caller: string, collapse: boolean): boolean {
  const only = entries.length === 1 ? entries[0] : undefined;

  return collapse && only !== undefined && isShippedPair(only, caller);
}

/**
 * The map with this caller's entries written back — or the key removed when they are back to the shipped pair alone.
 *
 * @param collapse whether one remaining entry that IS the shipped pair means absence: a press that returns a caller to its pair
 *   (removing the last `also`, choosing "The shipped pair") writes today's shape, while an explicit pick of a row keeps its reference.
 */
function written(current: Readonly<Record<string, unknown>>, caller: string, entries: readonly Entry[], collapse: boolean): PickWrites {
  const { [caller]: _was, ...others } = current;

  return saving(entries.length === 0 || backToPair(entries, caller, collapse) ? others : { ...others, [caller]: valueOfEntries(entries) });
}

/** The sentence for a name that is already one of the caller's other consultants — '' when it is not. */
function alreadyOne(name: string, others: readonly Entry[], caller: string): string {
  return others.some((one) => nameOf(one).toLowerCase() === name.toLowerCase()) ? `${name} is already one of ${callerLabel(caller)}'s consultants.` : '';
}

/** A choice at a place just past the last one the caller has is refused when the caller already asks the most. */
function fullFault(caller: string, position: number, count: number): string {
  return position === count && count >= MAX_CONSULTANTS ? `${callerLabel(caller)} asks at most ${MAX_CONSULTANTS} models at once.` : '';
}

/** A choice past the next free place is one the page could not have drawn. */
function beyondNext(caller: string, position: number, count: number): string {
  return position > count ? `There is no place ${position + 1} for ${callerLabel(caller)}'s consultants yet.` : '';
}

/** Why a choice at this place cannot be made — '' when it can: an unknown caller, a place that is not one, past the next free one, or a fourth. */
function placeFault(caller: string, position: number, count: number): string {
  return unknownCaller(caller) || unplaceable(position, MAX_CONSULTANTS) || beyondNext(caller, position, count) || fullFault(caller, position, count);
}

/** The "shipped pair" choice: at the first place it is the pair; past the last it is the add prompt; anywhere else a place is emptied by Remove. */
function chooseShipped(current: Readonly<Record<string, unknown>>, caller: string, position: number, entries: readonly Entry[]): PickWrites {
  if (position > 0) {
    return position === entries.length ? NOTHING : refused('Use Remove to take a model away.');
  }
  const pair = shippedEntry(caller);
  const taken = alreadyOne(nameOf(pair), entries.slice(1), caller);

  return taken.length > 0 ? refused(taken) : written(current, caller, [pair, ...entries.slice(1)], true);
}

/** The entries with a row chosen at a place: in the place of the one there, or after the last. */
function placed(entries: readonly Entry[], position: number, rowId: string): readonly Entry[] {
  return position === entries.length ? [...entries, { vendor: rowId }] : entries.map((one, at) => (at === position ? { vendor: rowId } : one));
}

/** A row chosen at a place: a reference to the row, refused when it is another of the caller's or one a pick has always refused. */
function chooseRow(
  current: Readonly<Record<string, unknown>>, caller: string, position: number, rowId: string, rows: readonly Vendor[], entries: readonly Entry[],
): PickWrites {
  const others = entries.filter((_one, at) => at !== position);
  const refusal = alreadyOne(rowId, others, caller) || pickRefusal('consultant', rowId, rows);

  return refusal.length > 0 ? refused(refusal) : written(current, caller, placed(entries, position, rowId), false);
}

/**
 * Choose a consultant at a place: replace the one there, or — at the place just past the last — add another.
 *
 * <p>An empty `rowId` at place 0 is "the shipped pair" and removes nothing else; at the place past the last it is the "Add
 * another model…" prompt itself, which asks for nothing; at any other place it is refused, because a place is emptied by Remove.</p>
 */
export function chooseConsultant(
  current: Readonly<Record<string, unknown>>, caller: string, position: number, rowId: string, rows: readonly Vendor[],
): PickWrites {
  const entries = askedNow(current, caller);
  const fault = placeFault(caller, position, entries.length);
  if (fault.length > 0) {
    return refused(fault);
  }

  return rowId === '' ? chooseShipped(current, caller, position, entries) : chooseRow(current, caller, position, rowId, rows, entries);
}

/** Why a removal or a promotion at this place cannot be made — '' when it can: an unknown caller, a place that is not one, or nobody in it. */
function occupiedFault(caller: string, position: number, count: number): string {
  return unknownCaller(caller) || unplaceable(position, MAX_CONSULTANTS - 1) || (position >= count ? `${callerLabel(caller)} has no consultant in place ${position + 1}.` : '');
}

/**
 * Take the consultant at a place away. Removing the first makes the next one the first. Removing the last `also` returns the
 * stored value to today's shape — one entry, or no key when that entry is the shipped pair.
 */
export function removeConsultant(current: Readonly<Record<string, unknown>>, caller: string, position: number): PickWrites {
  const entries = askedNow(current, caller);
  const fault = occupiedFault(caller, position, entries.length);
  if (fault.length > 0) {
    return refused(fault);
  }

  return entries.length < 2
    ? refused(`${callerLabel(caller)} asks one model, and a caller always asks one — pick another, or the shipped pair.`)
    : written(current, caller, entries.filter((_one, at) => at !== position), true);
}

/** Make the consultant at a place the FIRST: the one an older coai-mcp asks alone, and the one whose health is `<kind>`'s. The old first takes its place. */
export function promoteConsultant(current: Readonly<Record<string, unknown>>, caller: string, position: number): PickWrites {
  const entries = [...askedNow(current, caller)];
  const fault = occupiedFault(caller, position, entries.length);
  if (fault.length > 0) {
    return refused(fault);
  }
  if (position === 0) {
    return refused(`That model is already the one ${callerLabel(caller)} asks first.`);
  }
  const [chosen] = entries.splice(position, 1);

  return written(current, caller, [chosen!, ...entries], false);
}
