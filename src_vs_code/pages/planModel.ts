// The model of the Plans page (v2 epoch 4 E5 s2 t2): what an answer of `coai-mcp --plan-tree` holds that the page reads, and the rules of the tree that need no document — which items
// show, which start folded, and the words and tones of a status. The server computed every status and every number; nothing here adds or recomputes one.

export const DASH = '—';

export type Status = 'open' | 'in-progress' | 'done';

/** The numbers of one set of events, as the server writes them (`PlanTotals.Write`). */
export interface Totals {
  readonly gates: number;
  readonly rounds: number;
  readonly cons: number;
  readonly consask: number;
  readonly roleJobs: { readonly count: number; readonly succeeded: number };
  readonly firstUtc: string;
  readonly wallSeconds: number;
  readonly wallPartial: boolean;
  readonly sizeIn: { readonly known: boolean; readonly tokens: number | null; readonly partial: boolean };
  readonly sizeOut: { readonly known: boolean; readonly tokens: number | null; readonly partial: boolean };
  readonly partial: boolean;
}

export interface ItemError {
  readonly code: string;
  readonly message: string;
}

export interface Item {
  readonly path: string;
  readonly parent: string;
  readonly level: string;
  readonly folder: string;
  readonly title: string;
  readonly status: Status;
  readonly counts?: { readonly done: number; readonly inProgress: number; readonly open: number; readonly total: number; readonly notGated: number };
  readonly kind?: string;
  readonly complexity?: number;
  readonly security?: boolean | null;
  readonly dependsOn?: readonly string[];
  readonly dod?: readonly { readonly id: string; readonly item: string }[];
  readonly declaredStatus?: string;
  readonly statusReason?: string;
  readonly statusMismatch?: boolean;
  readonly notGated?: boolean;
  readonly notReviewed?: boolean;
  readonly gateOutcome?: string;
  readonly greenBy?: string;
  readonly errors: readonly ItemError[];
  readonly notes: readonly string[];
  readonly report: Totals;
  readonly rollup: Totals;
}

export interface Tree {
  readonly featureDir: string;
  readonly valid: boolean;
  readonly truncated: boolean;
  readonly items: readonly Item[];
  readonly errors: readonly ItemError[];
  readonly notes: readonly string[];
}

/** The levels of a plan: a story is the last one and the unit of work (issue #1161) — an old plan's task folders are folded into their story by the server. */
export const LEVELS = ['feature', 'epoch', 'epic', 'story'] as const;

/** An item of work — a story — has no progress of its own: the server writes `counts` for a parent only. */
export const isUnit = (item: Item): boolean => item.counts === undefined;

/** What an item is called: its title, or its folder name when its file could not be read and it has no title. */
export const nameOf = (item: Item): string => (item.title.length > 0 ? item.title : item.folder);

/** The word a status is shown as. */
export const statusWord = (status: string): string => status.replace('-', ' ');

/** The tone of the kit's status mark for each status. */
export const statusTone = (status: string): 'neutral' | 'info' | 'ok' => (status === 'done' ? 'ok' : status === 'in-progress' ? 'info' : 'neutral');

/** The items below each parent path, in the order of the answer. */
export function childrenOf(items: readonly Item[]): Map<string, Item[]> {
  const found = new Map<string, Item[]>();
  for (const item of items.filter((one) => one.parent !== one.path)) {
    found.set(item.parent, [...(found.get(item.parent) ?? []), item]);
  }

  return found;
}

/**
 * The items above `item`, nearest first. The walk ends at an item it has already met: a plan whose feature.yaml is at the top of the repository has a feature whose path and parent are both
 * empty, so it is its own parent, and a walk that only looked for a missing parent would never end. A second end: no item has more ancestors than there are levels, so a walk
 * never takes more steps than that whatever the parents say.
 */
export function ancestorsOf(item: Item, byPath: ReadonlyMap<string, Item>): Item[] {
  const found: Item[] = [];
  const met = new Set<string>([item.path]);
  for (let at = byPath.get(item.parent); at !== undefined && !met.has(at.path) && found.length < LEVELS.length; at = byPath.get(at.parent)) {
    met.add(at.path);
    found.push(at);
  }

  return found;
}

/** How deep an item is: the feature is 0. */
export const depthOf = (item: Item, byPath: ReadonlyMap<string, Item>): number => ancestorsOf(item, byPath).length;

/** The epochs that start folded: every one but the first that is not done. */
export function startFolded(items: readonly Item[]): Set<string> {
  const epochs = items.filter((one) => one.level === 'epoch');
  const open = epochs.find((one) => one.status !== 'done');

  return new Set(epochs.filter((one) => one !== open).map((one) => one.path));
}

/** The items shown. With no chip pressed: the tree, with a folded item's descendants left out. With a chip pressed: every item the chips keep, folds ignored. */
export function shown(items: readonly Item[], folded: ReadonlySet<string>, filter: ((item: Item) => boolean) | undefined): Item[] {
  if (filter !== undefined) {
    return items.filter(filter);
  }
  const byPath = new Map(items.map((one) => [one.path, one]));

  return items.filter((one) => !ancestorsOf(one, byPath).some((at) => folded.has(at.path)));
}

/** The progress of a parent as "done of total"; a story (the unit of work) has none. */
export function progressOf(item: Item): string | null {
  return item.counts === undefined ? null : `${item.counts.done} of ${item.counts.total}`;
}

/** Hours and minutes of a length in seconds; a dash when there is no event to measure. */
export function duration(seconds: number, firstUtc: string): string {
  if (firstUtc.length === 0) {
    return DASH;
  }
  const minutes = Math.round(seconds / 60);
  const hours = Math.floor(minutes / 60);

  return hours > 0 ? `${hours} h ${minutes % 60} min` : minutes > 0 ? `${minutes} min` : '< 1 min';
}
