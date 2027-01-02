/**
 * How often each stop of the map of the gates ran (issue #1274): `coai-mcp --gate-counts` of the database that the Review rounds page shows.
 *
 * <p>A count that could not be read is never a nought: each reason is a state of its own, and the map says it. No import of `vscode`.</p>
 */
import { type SideCall, type SideRun, whyNot } from './gateSides';

/** One stop's use. `count` absent: this database has no table for it, or one without the start times. */
export interface StopCount {
  readonly count?: number;
  /** Rows that say `skipped`: nobody was asked, so they are not in `count`. */
  readonly skipped: number;
  /** When the last one started, of all time, or nothing. */
  readonly last: string;
}

/** Which database was counted: the key that the Review rounds page knows it by, and its name for a person. */
export interface CountedStore {
  readonly key: string;
  readonly label: string;
  readonly folder: string;
  /** The id of the folder that was counted, as the log's own reads say it. */
  readonly id?: string;
  /** The coai-mcp of this side reads it, so this window can install a newer one. */
  readonly here?: true;
}

export type GateCounts =
  | { readonly state: 'counting' }
  | { readonly state: 'counted'; readonly store: CountedStore; readonly stops: Readonly<Record<string, StopCount>> }
  | { readonly state: 'none' | 'late' }
  /** `here`: it is the coai-mcp of this side, so this window can install the new one. */
  | { readonly state: 'old'; readonly here: boolean }
  | { readonly state: 'unread'; readonly why: string };

/** What was asked, and whom. `missing`: this side has no `coai-mcp` to ask. */
export type CountsAnswer = { readonly store: CountedStore; readonly run: SideRun } | 'missing';

/** Counting reads an index or two; a wait that is longer helps nobody, and the map is drawn without it. */
export const COUNTS_CALL: SideCall = { ms: 8_000, maxBytes: 64 * 1024 };
export const COUNTS_ARGS: readonly string[] = ['--gate-counts'];

const EX_USAGE = 64;
const EX_NOT_FOUND = 127;

export function gateCountsFrom(answer: CountsAnswer): GateCounts {
  if (answer === 'missing') {
    return { state: 'none' };
  }
  const { run, store } = answer;

  return run.ended === 'timeout' ? { state: 'late' } : (BY_CODE.get(run.code) ?? unread)(run, store);
}

type Reading = (run: SideRun, store: CountedStore) => GateCounts;
const unread: Reading = (run) => ({ state: 'unread', why: whyNot(run, COUNTS_CALL) });
const BY_CODE: ReadonlyMap<number, Reading> = new Map<number, Reading>([
  [0, (run, store) => parsed(run.output, store)],
  [EX_USAGE, (_run, store) => ({ state: 'old', here: store.here === true })],
  // Install works on this side only.
  [EX_NOT_FOUND, (_run, store) => (store.here === true ? { state: 'none' } : { state: 'unread', why: `coai-mcp was not found on ${store.label}` })],
]);

function parsed(output: string, store: CountedStore): GateCounts {
  try {
    const answer = JSON.parse(output) as { stops: readonly Record<string, unknown>[]; store?: { dataDir: string; id: string } };
    const { dataDir: folder, id } = answer.store ?? { dataDir: store.folder, id: '' };

    return { state: 'counted', store: { ...store, folder, id }, stops: Object.fromEntries(answer.stops.map((one) => [String(one['key']), countOf(one)])) };
  } catch {
    return { state: 'unread', why: 'its answer could not be read' };
  }
}

const countOf = (one: Readonly<Record<string, unknown>>): StopCount => ({
  ...(typeof one['count'] === 'number' ? { count: one['count'] } : {}),
  skipped: typeof one['skipped'] === 'number' ? one['skipped'] : 0,
  last: typeof one['lastUtc'] === 'string' ? one['lastUtc'] : '',
});
