import type { Clock } from './credsMcpSession';
import type { CredsOutcome } from './credsMcpWire';
import { type CommandResult, type CredsPort, isBusy } from './sessionCommands';
import type { SessionLeaf } from './sessionsTree';

/**
 * The one lane of a person's session calls (issue #1141, items 1 and 3). creds shows one consent dialog at a time per window and refuses a second asking call while one stands, so the person's opens and ends
 * of saved sessions are sent ONE AFTER ANOTHER: a click returns at once, the call waits its turn, and the next is sent when creds has answered the one before (with a quiet consent setting the opens follow in
 * milliseconds; with "ask every time" the dialogs come one after another). Per session (host entry and name) at most one call is queued or in flight: a second press is answered at once and sends nothing.
 * creds' busy refusal (another caller's dialog holds the place) is tried again after 5, 10 and 20 seconds, then given up with creds' words. Nothing here imports the editor.
 */

/** The waits before a busy call is tried again. */
export const BUSY_WAITS_MS: readonly number[] = [5_000, 10_000, 20_000];

/** What the lane reads of a result: whether creds was busy. */
interface LaneResult {
  readonly busy?: boolean | undefined;
}

/** The key of a session in the lane: its host entry and its name (a row with no host entry stands for its row id). */
export const laneKeyOf = (session: Pick<SessionLeaf, 'hostEntryId' | 'name' | 'id'>): string => (session.hostEntryId === '' ? session.id : `${session.hostEntryId}/${session.name}`);

/** What the person is told when a session already has a call queued or in flight. */
export const LANE_BUSY_SENTENCE = (name: string): string => `“${name}” is already being opened or ended: wait for that to finish (its dialog in creds may be open). Nothing more was sent.`;

export class SessionsLane {
  private tail: Promise<unknown> = Promise.resolve();
  private readonly held = new Set<string>();

  public constructor(private readonly clock: Pick<Clock, 'setTimeout'>, private readonly waits: readonly number[] = BUSY_WAITS_MS) {}

  /** Whether the session `key` has a call queued or in flight. */
  public holds(key: string): boolean {
    return this.held.has(key);
  }

  /** How many sessions have a call queued or in flight: a call run now waits when this is not 0. */
  public busyCount(): number {
    return this.held.size;
  }

  /**
   * Runs `call` for the session `key` after every call queued before it; `undefined` (and nothing run) when the session already has one queued or in flight. A busy answer is tried again by the waits.
   * `started` is told when the call's turn has come (before it is sent).
   */
  public run<T extends LaneResult>(key: string, call: () => Promise<T>, started: () => void = () => undefined): Promise<T> | undefined {
    if (this.held.has(key)) {
      return undefined;
    }
    this.held.add(key);
    const turn = this.tail.then(() => { started(); return this.tried(call, 0); });
    this.tail = turn.catch(() => undefined);

    return turn.finally(() => { this.held.delete(key); });
  }

  private async tried<T extends LaneResult>(call: () => Promise<T>, attempt: number): Promise<T> {
    const result = await call();
    if (result.busy !== true || attempt >= this.waits.length) {
      return result;
    }
    await new Promise<void>((resolve) => { this.clock.setTimeout(resolve, this.waits[attempt]); });

    return this.tried(call, attempt + 1);
  }
}

let turns = 0;

/**
 * One call of creds for the gate files of a server (issue #1218), in the lane when it may open a dialog: creds would refuse it beside the dialog of a session, and the session beside this one. Each has a key of its own,
 * because it belongs to no session. The list opens no dialog and waits for nobody.
 *
 * @param before asked right before each sending, a busy retry included, because the turn may come minutes later: its sentence says why the call may not be sent any more
 */
export async function credsInTurn(lane: SessionsLane, creds: CredsPort, tool: string, args: Readonly<Record<string, string>>, before: () => Promise<string | undefined> = () => Promise.resolve(undefined)): Promise<CredsOutcome> {
  const call = async (): Promise<{ readonly outcome: CredsOutcome; readonly busy: boolean }> => {
    const why = await before();
    const outcome: CredsOutcome = why === undefined ? await creds.call(tool, args).result : { kind: 'refused', error: why, hint: '' };

    return { outcome, busy: outcome.kind !== 'ok' && isBusy(outcome) };
  };
  turns += 1;

  return (await ((tool === 'creds_list' ? undefined : lane.run(`gates ${turns}`, call)) ?? call())).outcome;
}

/** One session of "resume all": its lane key, its name, and the resume. */
export interface BatchItem {
  readonly key: string;
  readonly name: string;
  readonly run: () => Promise<CommandResult>;
}

/** A session that was tried and not opened, and why. */
interface Failed {
  readonly name: string;
  readonly sentence: string;
}

/** How "resume all" ended. */
export interface BatchOutcome {
  readonly opened: readonly string[];
  readonly failed: readonly Failed[];
  /** The sessions that were not tried, because the batch stopped or was cancelled. */
  readonly notTried: readonly string[];
  /** Why the batch stopped early (the sentence of the result that stopped it, or the cancel); `''` when it ran to the end. */
  readonly stoppedBy: string;
}

/** The sentence when the person cancelled "resume all". */
export const CANCELLED_SENTENCE = 'You cancelled resume all.';

/** Whether a result stops the batch: an older creds, no creds MCP, or a call coai gave up waiting for (creds may still hold its dialog, so the next would be refused). */
const stops = (result: CommandResult): boolean => result.update === true || result.gaveUp === true || result.noCreds === true;

/** What one step came to: opened, failed and go on, failed and stop, or cancelled before it was sent. */
type Step = { readonly kind: 'opened' } | { readonly kind: 'failed'; readonly sentence: string; readonly stop: boolean } | { readonly kind: 'cancelled' };

const stepOf = (result: CommandResult): Step => (result.opened === true ? { kind: 'opened' } : { kind: 'failed', sentence: result.sentence, stop: stops(result) });

/** Sends one session through the lane. The cancel is asked again when its turn comes, so a session that waited in the lane while the person cancelled is never sent. */
async function step(lane: SessionsLane, item: BatchItem, cancelled: () => boolean): Promise<Step> {
  let skipped = false;
  const run = (): Promise<CommandResult> => {
    skipped = cancelled();

    return skipped ? Promise.resolve({ sentence: CANCELLED_SENTENCE, changed: false }) : item.run();
  };
  const result = await (lane.run(item.key, run) ?? Promise.resolve<CommandResult>({ sentence: LANE_BUSY_SENTENCE(item.name), changed: false }));

  return skipped ? { kind: 'cancelled' } : stepOf(result);
}

/** The progress of a batch: told before each session is sent (its place, from 1, and its name). */
export type BatchProgress = (place: number, name: string) => void;

/** What the batch has so far. */
interface Tally {
  readonly opened: readonly string[];
  readonly failed: readonly Failed[];
}

/** The tally with one more step (a new copy), and the sentence that stops the batch, or `''`. */
function tallied(tally: Tally, name: string, done: Step): { readonly tally: Tally; readonly stoppedBy: string } {
  if (done.kind === 'cancelled') {
    return { tally, stoppedBy: CANCELLED_SENTENCE };
  }
  if (done.kind === 'opened') {
    return { tally: { ...tally, opened: [...tally.opened, name] }, stoppedBy: '' };
  }

  return { tally: { ...tally, failed: [...tally.failed, { name, sentence: done.sentence }] }, stoppedBy: done.stop ? done.sentence : '' };
}

/**
 * Runs "resume all" through the lane, one session after another: an opened session is counted; a refusal is recorded and the batch goes on; an older creds, no creds MCP or a call coai gave up waiting for
 * stops it (the rest are not tried); a cancel stops it before the next session is sent, also one that already waits in the lane.
 */
export async function runBatch(lane: SessionsLane, items: readonly BatchItem[], progress: BatchProgress, cancelled: () => boolean): Promise<BatchOutcome> {
  let tally: Tally = { opened: [], failed: [] };
  for (const [index, item] of items.entries()) {
    progress(index + 1, item.name);
    const next = tallied(tally, item.name, cancelled() ? { kind: 'cancelled' } : await step(lane, item, cancelled));
    tally = next.tally;
    if (next.stoppedBy !== '') {
      return { ...tally, notTried: notTriedFrom(items, index, next.stoppedBy), stoppedBy: next.stoppedBy };
    }
  }

  return { ...tally, notTried: [], stoppedBy: '' };
}

/** The names not tried when the batch stopped at `index`: a cancel stops before that session, a stop after it. */
const notTriedFrom = (items: readonly BatchItem[], index: number, stoppedBy: string): readonly string[] => items.slice(index + (stoppedBy === CANCELLED_SENTENCE ? 0 : 1)).map((one) => one.name);

/** Why a session under the row is not resumed by "resume all". */
export type SkipWhy = 'excluded' | 'host-missing' | 'open' | 'no-host';

/** What "resume all" does with the sessions under a row: the ones it resumes, and the ones it skips with why. */
export interface ResumeAllPlan {
  readonly resume: readonly SessionLeaf[];
  readonly skipped: readonly { readonly name: string; readonly why: SkipWhy }[];
}

/** Why a session is skipped, or `undefined` when it is resumed. */
const SKIPS: readonly (readonly [SkipWhy, (session: SessionLeaf) => boolean])[] = [
  ['excluded', (session) => session.excluded === true],
  ['host-missing', (session) => session.hostMissing],
  ['open', (session) => session.state === 'open-here'],
];

function skipOf(session: SessionLeaf, hasTarget: (session: SessionLeaf) => boolean): SkipWhy | undefined {
  const found = SKIPS.find(([, applies]) => applies(session))?.[0];

  return found ?? (hasTarget(session) ? undefined : 'no-host');
}

/** Splits the sessions under a row into those that "resume all" resumes and those it skips: excluded, host not on this machine, already open in this window, no host entry. */
export function resumeAllPlan(sessions: readonly SessionLeaf[], hasTarget: (session: SessionLeaf) => boolean): ResumeAllPlan {
  const judged = sessions.map((session) => ({ session, why: skipOf(session, hasTarget) }));

  return {
    resume: judged.flatMap((one) => (one.why === undefined ? [one.session] : [])),
    skipped: judged.flatMap((one) => (one.why === undefined ? [] : [{ name: one.session.name, why: one.why }])),
  };
}

const SKIP_WORDS: Readonly<Record<SkipWhy, string>> = { excluded: 'excluded', 'host-missing': 'host not on this machine', open: 'already open here', 'no-host': 'no host entry' };

const names = (list: readonly string[]): string => list.map((name) => `“${name}”`).join(', ');

/** The one summary of "resume all" on the row `label`. */
export function batchSummary(label: string, plan: ResumeAllPlan, outcome: BatchOutcome): string {
  const parts = [
    `Resume all on “${label}”: ${outcome.opened.length} opened${outcome.opened.length === 0 ? '' : ` (${names(outcome.opened)})`}.`,
    ...plan.skipped.map((one) => `Skipped “${one.name}”: ${SKIP_WORDS[one.why]}.`),
    ...outcome.failed.map((one) => `Not opened “${one.name}”: ${one.sentence}`),
    ...(outcome.notTried.length === 0 ? [] : [`Not tried: ${names(outcome.notTried)}.`]),
  ];

  return parts.join(' ');
}
