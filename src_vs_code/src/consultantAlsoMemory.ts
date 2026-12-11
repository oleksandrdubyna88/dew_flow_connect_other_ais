import type { ConsultantChoice } from './consultSettings';
import { CALLER_KINDS } from './consultSettings';
import { type Entry, type PickWrites, callerLabel, nameOf, shippedEntry } from './consultantEdit';
import { MAX_CONSULTANTS, rawEntriesOf, valueOfEntries } from './consultantList';

/**
 * The last `also` list this extension wrote for each caller, kept in its own state — the guard against an OLDER extension
 * (D14 of todo/PLAN_cons_asks_several_consultants.md, from the plan gate of 2026-12-10).
 *
 * <p>An extension from before `also` saves a pick by writing a NEW object for that caller, `{ vendor }`, and the `also` the entry
 * carried is gone. Measured against the released 2.3.0 (`consultantPickWrites`): only the caller whose pick was changed loses its
 * list; every other caller's entry is copied as it was. The person who opened a second window on an older extension, or kept an old
 * VS Code profile, would otherwise find a model removed with nothing saying so.</p>
 *
 * <p>So the new extension remembers, per caller, the first consultant and the `also` it last wrote. When it later reads a caller whose
 * `also` is gone and whose first consultant is the SAME, the Cons tab says the other models were removed by another window or version
 * and offers to put them back. <b>Nothing is restored without that press</b> — the person may have removed them on purpose. A press
 * of ours on that caller (a pick, a Remove) updates the memory, so a removal made here is never offered back.</p>
 *
 * <p><b>The limit, said where it is kept:</b> the memory is brought level only by this extension's own presses and by reading the
 * stored map when the panel is drawn. A removal made by hand in settings.json, or by an older window, is indistinguishable from the
 * thing the guard exists for, and is offered back — never restored on its own.</p>
 */

/** Where the memory lives: the extension's own `globalState`, shared by every window of this extension. */
export const ALSO_MEMORY_KEY = 'coai.consultAlsoMemory';

/** What is remembered for one caller. */
export interface RememberedAlso {
  /** The first consultant's name when the list was written — what makes the memory still about the same entry. */
  readonly first: string;
  /** The `also` entries as written, raw. */
  readonly also: readonly Entry[];
}

export type AlsoMemory = Readonly<Record<string, RememberedAlso>>;

/** An object that is not a list, or nothing. */
function recordOf(value: unknown): Record<string, unknown> | undefined {
  return typeof value === 'object' && value !== null && !Array.isArray(value) ? value as Record<string, unknown> : undefined;
}

/** Whether a value is an `also` entry with a name. */
function isNamedEntry(each: unknown): each is Entry {
  const entry = recordOf(each);

  return entry !== undefined && nameOf(entry).length > 0;
}

/** The named entries of a stored `also` — a value that is not a list has none. */
function namedEntries(value: unknown): readonly Entry[] {
  return Array.isArray(value) ? value.filter(isNamedEntry) : [];
}

/** What is remembered, when it is a first consultant with at least one further entry — cut to what the server would ask. */
function remembered(first: unknown, also: readonly Entry[]): RememberedAlso | undefined {
  return typeof first === 'string' && first.length > 0 && also.length > 0 ? { first, also: also.slice(0, MAX_CONSULTANTS - 1) } : undefined;
}

/** One caller's memory as `globalState` hands it back. */
function rememberedOne(raw: unknown): RememberedAlso | undefined {
  const entry = recordOf(raw) ?? {};

  return remembered(entry['first'], namedEntries(entry['also']));
}

/** The memory as `globalState` hands it back: anything that is not exactly the shape is nothing. */
export function memoryFrom(raw: unknown): AlsoMemory {
  const stored = recordOf(raw) ?? {};

  return Object.fromEntries(CALLER_KINDS.flatMap(({ id }) => {
    const one = rememberedOne(stored[id]);

    return one === undefined ? [] : [[id, one]];
  }));
}

/** What a stored entry asks beside its first — nothing when it has no `also`. */
function entryOf(value: unknown): RememberedAlso | undefined {
  const [first, ...also] = rawEntriesOf(value);

  return first === undefined || also.length === 0 ? undefined : { first: nameOf(first), also };
}

/**
 * The memory after this extension WROTE `value` as a caller's stored entry: its `also`, or nothing when there is none — a removal
 * made here is a decision, and is forgotten with it.
 */
export function rememberedAfter(memory: AlsoMemory, caller: string, value: unknown): AlsoMemory {
  const { [caller]: _was, ...others } = memory;
  const now = entryOf(value);

  return now === undefined ? others : { ...others, [caller]: now };
}

/** The memory with one caller's entry brought level — the same object when it already is. */
function withEntry(memory: AlsoMemory, caller: string, now: RememberedAlso | undefined): AlsoMemory {
  return now === undefined || JSON.stringify(memory[caller]) === JSON.stringify(now) ? memory : { ...memory, [caller]: now };
}

/**
 * The memory after READING the stored map: every caller that has an `also` is remembered with it, so a list written by hand or by
 * another window is guarded too. Nothing is ever forgotten here — an absent `also` is the case the guard exists for; only a press
 * of ours forgets ({@link rememberedAfter}). The same object comes back when nothing changed, so the host writes only on a change.
 */
export function rememberedFrom(memory: AlsoMemory, stored: Readonly<Record<string, unknown>>): AlsoMemory {
  return CALLER_KINDS.reduce<AlsoMemory>((acc, { id }) => withEntry(acc, id, entryOf(stored[id])), memory);
}

/** The name of a caller's first consultant as stored, '' when it has none. */
function firstName(stored: readonly ConsultantChoice[]): string {
  return stored[0]?.vendor ?? '';
}

/** Whether the first consultant is still the one a memory was written beside, compared without case. */
function sameFirst(first: string, memory: RememberedAlso): boolean {
  return first.toLowerCase() === memory.first.toLowerCase();
}

/** The names of the models an older window or version took away from a caller — or `undefined` when nothing is missing. */
export function lostAlso(memory: AlsoMemory, caller: string, stored: readonly ConsultantChoice[]): readonly string[] | undefined {
  const known = memory[caller];

  return known !== undefined && stored.length <= 1 && sameFirst(firstName(stored), known) ? known.also.map(nameOf) : undefined;
}

/** The sentence a press of "Put them back" is refused with — '' when it can go ahead. */
function restoreRefusal(known: RememberedAlso | undefined, stored: readonly Entry[], first: Entry, caller: string): string {
  if (known === undefined) {
    return `There are no models to put back for ${callerLabel(caller)}.`;
  }

  return stored.length > 1 || !sameFirst(nameOf(first), known) ? `${callerLabel(caller)} has been changed since — its models are not put back over that.` : '';
}

/** The remembered further entries as they will be written: a name twice once, and the three the server asks in all. */
function furtherOf(known: RememberedAlso, first: Entry): readonly Entry[] {
  const seen = new Set([nameOf(first).toLowerCase()]);
  const fresh = (one: Entry): boolean => !seen.has(nameOf(one).toLowerCase()) && seen.add(nameOf(one).toLowerCase()).size > 0;

  return known.also.filter(fresh).slice(0, MAX_CONSULTANTS - 1);
}

/**
 * What the press "Put them back" saves: the caller's first entry as it is now, with the remembered `also` after it. Refused — with the
 * reason, nothing written — when there is nothing remembered, the caller already asks more than one, or its first consultant is
 * no longer the one the memory is about. The list is cut to what the server would ask: a name twice once, three in all.
 */
export function restoreAlso(current: Readonly<Record<string, unknown>>, caller: string, memory: AlsoMemory): PickWrites {
  const known = CALLER_KINDS.some((one) => one.id === caller) ? memory[caller] : undefined;
  const stored = rawEntriesOf(current[caller]).filter((one) => nameOf(one).length > 0);
  const first = stored[0] ?? shippedEntry(caller);
  const refusal = restoreRefusal(known, stored, first, caller);

  // A refusal always stands in for a missing memory (restoreRefusal says so first), so `known` is there when none is given.
  return refusal.length > 0
    ? { writes: [], refusal }
    : { writes: [{ key: 'consultants', value: { ...current, [caller]: valueOfEntries([first, ...furtherOf(known!, first)]) } }], refusal: '' };
}
