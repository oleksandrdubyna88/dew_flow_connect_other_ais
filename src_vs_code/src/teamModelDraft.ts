/**
 * The ticks a person has made in one vendor's list of models and not saved yet. Pure.
 *
 * <p>It is kept in the extension host, not in the page: the page is drawn anew whenever something on it changes, and nothing of it is sent to the server before
 * Save.</p>
 */
export interface ModelDraft {
  /** In order: the first is the default. */
  readonly ticked: readonly string[];
  /** Names typed in by the person. */
  readonly added: readonly string[];
  /** The server's list that the person has been looking at. */
  readonly seen: readonly string[];
  /** What the server called its lists when the person was shown that one: what Save goes over. Never a newer one that only this program has met. */
  readonly revision: string;
}

export interface ModelRow {
  readonly model: string;
  readonly ticked: boolean;
  readonly isDefault: boolean;
  /** The last one stays ticked: a vendor that offers nothing cannot be used. */
  readonly last: boolean;
  /** Where the name comes from, in words. */
  readonly where: string;
}

export const draftOf = (offered: readonly string[], revision = ''): ModelDraft => ({ ticked: offered, added: [], seen: offered, revision });

const sameList = (a: readonly string[], b: readonly string[]): boolean => a.length === b.length && a.every((one, at) => one === b[at]);

const without = (list: readonly string[], one: string): readonly string[] => list.filter((other) => other !== one);

/** A tick set or taken away; the last one stays. */
export function toggled(draft: ModelDraft, model: string): ModelDraft {
  const rest = without(draft.ticked, model);
  const ticked = rest.length === draft.ticked.length ? [...draft.ticked, model] : rest;

  return ticked.length === 0 ? draft : { ...draft, ticked };
}

export function withDefault(draft: ModelDraft, model: string): ModelDraft {
  return draft.ticked.includes(model) ? { ...draft, ticked: [model, ...without(draft.ticked, model)] } : draft;
}

/** A typed name, ticked. */
export function withName(draft: ModelDraft, typed: string): ModelDraft {
  const model = typed.trim();
  if (model.length === 0 || draft.ticked.includes(model)) {
    return draft;
  }

  return { ...draft, ticked: [...draft.ticked, model], added: [...without(draft.added, model), model] };
}

/** Nothing in it that the server does not hold already. */
export const isSettled = (draft: ModelDraft, offered: readonly string[]): boolean => sameList(draft.ticked, offered);

/** What somebody else did to the list while this draft was open, as a sentence; empty when it is the list the person has been looking at. */
export function whatMoved(draft: ModelDraft, offered: readonly string[]): string {
  if (sameList(draft.seen, offered)) {
    return '';
  }
  const came = said(offered.filter((one) => !draft.seen.includes(one)), 'added');
  const went = said(draft.seen.filter((one) => !offered.includes(one)), 'removed');
  const what = [...came, ...went].join(', ') || 'the order is another one';

  return `This list was changed after you opened it: ${what}.`;
}

const said = (names: readonly string[], what: string): readonly string[] => (names.length === 0 ? [] : [`${names.join(', ')} ${names.length === 1 ? 'was' : 'were'} ${what}`]);

/** Every row of the list: what the server offers, what the person typed, and what this PC knows, each name once. */
export function rowsOf(draft: ModelDraft, offered: readonly string[], known: readonly string[]): readonly ModelRow[] {
  const where = (model: string): string => (offered.includes(model) ? 'offered' : draft.added.includes(model) ? 'added by you' : known.includes(model) ? 'known on this PC' : 'not offered now');

  return [...new Set([...offered, ...draft.added, ...draft.ticked, ...known])].map((model) => ({
    model,
    ticked: draft.ticked.includes(model),
    isDefault: draft.ticked[0] === model,
    last: draft.ticked.length === 1 && draft.ticked[0] === model,
    where: where(model),
  }));
}
