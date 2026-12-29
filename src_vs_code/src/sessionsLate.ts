import type { LateAnswer } from './credsMcpClient';
import { readOpenAnswer, type SessionCallArgs, type SessionMode, type SessionStart } from './credsSessionContract';
import type { CreateInput } from './sessionCommands';
import type { PendingRecord } from './sessionRecordConfirm';
import { createCallArgs, recordOfInput } from './sessionCommands';

/**
 * What coai does with an "opened" that creds answers AFTER coai stopped waiting (re-review finding 5, 2026-12-12; epic E2 SPEC section C). A cancel or a deadline in coai does not cancel the dialog in creds,
 * so the person may still answer it, and creds then opens a terminal. Such a terminal is never opened and forgotten:
 * <ul>
 *   <li>a create that was waited for becomes a PROVISIONAL record with that terminal (it is written when the terminal has proved itself, as for any new session);</li>
 *   <li>an attach of a row that coai knows is tracked by the reconnect, so its drop is seen;</li>
 *   <li>any other terminal is only said.</li>
 * </ul>
 * An answer that is not an opened session of the call (a refusal, an older creds, a closed child, another tool, another session) is not a terminal: nothing is recorded, tracked or said. The module
 * keeps no other state than the creates that may still be answered.
 */

/** A late answer: the same shape as the client's `LateAnswer`. */
export type Late = LateAnswer;

export interface LateDeps {
  /** Starts the provisional record of a new session whose terminal opened late. */
  readonly provisional: { readonly start: (pending: PendingRecord, terminal: string) => void; readonly proving: (hostEntryId: string, sessionName: string, terminal: string) => boolean };
  /** The key of the row of the session on the host entry, or `undefined` when coai knows none. */
  readonly rowKeyOf: (hostEntryId: string, session: string) => string | undefined;
  /** The reconnect tracks the terminal of a row. */
  readonly attached: (key: string, session: string, terminal: string, started: boolean) => void;
  /** The one message that a terminal opened late. */
  readonly say: (message: string) => void;
  /** Whether an earlier open of this host entry and session was given up and may still be answered: a second create is refused while it is, so it is not expected either. */
  readonly lingering: (hostEntryId: string, session: string) => boolean;
}

/** What the person is told when a second create of the same host and session is asked while the first still waits for them in creds. */
export const createBusySentence = (session: string): string =>
  `A session named "${session}" is already being made on this host: answer its dialog in creds, or wait for it to end, then try again. Nothing was sent.`;

const keyOf = (hostEntryId: string, session: string): string => `${hostEntryId}/${session}`;

/** What the person is told when a create was answered after they stopped waiting. */
export const LATE_CREATED_SENTENCE = (terminal: string): string =>
  `A terminal opened after you stopped waiting (${terminal}). The new session is kept and saved in coai once its terminal has stayed up for a few seconds.`;

/** What the person is told when another session's terminal opened late. */
export const LATE_OPENED_SENTENCE = (terminal: string): string => `A terminal opened after you stopped waiting (${terminal}). It is the session you asked for earlier.`;

const isText = (value: unknown): value is string => typeof value === 'string';

/** The start that the call sent, when it sent one (the client carries only flat objects of texts). */
const startOf = (value: unknown): SessionStart | undefined => (typeof value === 'object' && value !== null && (value as { program?: unknown }).program === 'claude' ? (value as SessionStart) : undefined);

/** The body of an answer of `creds_open_terminal` that is ok, or `undefined`. */
const bodyOf = (late: Late): unknown => (late.tool === 'creds_open_terminal' && late.outcome.kind === 'ok' ? late.outcome.body : undefined);

/** The texts of the named arguments, all of them, or `undefined`. */
const textsOf = (args: LateAnswer['args'], names: readonly string[]): readonly string[] | undefined => {
  const found = names.map((name) => args[name]).filter(isText);

  return found.length === names.length ? found : undefined;
};

/** The session that a late answer opened. */
interface Opened {
  readonly entry: string;
  readonly session: string;
  readonly terminal: string;
  readonly reused: boolean;
  readonly started: boolean;
}

/** The session that a late answer opened, or `undefined` when it is not an opened session of the call. */
function openedOf(late: Late): Opened | undefined {
  const texts = textsOf(late.args, ['entry', 'session', 'sessionMode']);
  const body = bodyOf(late);
  if (texts === undefined || body === undefined) {
    return undefined;
  }
  const start = startOf(late.args.start);
  const read = readOpenAnswer(body, { session: texts[1], sessionMode: texts[2] as SessionMode, start });

  return read.kind === 'opened' ? { entry: texts[0], session: texts[1], terminal: read.terminal, reused: read.reused, started: start !== undefined } : undefined;
}

/** A create that may still be answered: the checked input, and the arguments that its call sent (the identity of that request). */
interface Expected {
  readonly input: CreateInput;
  readonly args: SessionCallArgs;
}

/** The result of a create, as far as the expectation needs it: whether coai gave up waiting for the call. */
interface Ended {
  readonly gaveUp?: boolean | undefined;
}

/** The keys of an object, in one order, as one text. */
const namesOf = (value: object): string => Object.keys(value).sort((left, right) => left.localeCompare(right)).join();

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

/** Whether two values of a call are the same: equal texts, or objects (the `start`) with the same fields and the same texts. */
function sameValue(left: unknown, right: unknown): boolean {
  if (isObject(left) && isObject(right)) {
    return namesOf(left) === namesOf(right) && Object.entries(left).every(([key, value]) => sameValue(value, right[key]));
  }

  return left === right;
}

/** The key of the host entry and session that a late answer of `creds_open_terminal` names, or `undefined` when it is no such answer. */
function keyOfCall(late: Late): string | undefined {
  const named = late.tool === 'creds_open_terminal' ? textsOf(late.args, ['entry', 'session']) : undefined;

  return named === undefined ? undefined : keyOf(named[0], named[1]);
}

/** Whether a late answer answers the call that sent `expected`: the same arguments, the start and its resume id included. An open of the same host entry and session that sent other arguments is another request. */
const answers = (expected: Expected, args: Late['args']): boolean => sameValue(expected.args, args);

export class LateOpens {
  private readonly creates = new Map<string, Expected>();
  /** The host entries and sessions whose create has been sent and not answered yet (an answer, a deadline or a cancel ends it). */
  private readonly inFlight = new Set<string>();

  public constructor(private readonly deps: LateDeps) {}

  /**
   * A create is being waited for: if creds answers it late, the record is made then. A create of a session whose earlier open still lingers is refused before it is sent, so it is NOT expected:
   * the expectation of the open that creds did get (and its Claude session id) stays what a late answer reconciles. The expectation holds the arguments of its call: only an answer that
   * carries them is its answer.
   */
  public expectCreate(input: CreateInput): void {
    const args = createCallArgs(input);
    if (args !== undefined && !this.deps.lingering(input.hostEntryId, input.sessionName)) {
      this.creates.set(keyOf(input.hostEntryId, input.sessionName), { input, args });
    }
  }

  /**
   * Runs `run` (the create) with its expectation, and ends the expectation with the create unless THIS create gave up and lingers (its late answer is still to come). A create that was answered in time
   * leaves no expectation, whatever other open of the same session lingers: that open is not this create. A second create of a host entry and session whose first create is still IN FLIGHT is not run:
   * it would replace the first's expectation, and the first one's late answer would then save the second's Claude session id. It returns `undefined` for that refusal, and the caller says so. An earlier open
   * that already lingers is refused by the client's own guard and keeps its expectation.
   */
  public async expecting<T extends Ended>(input: CreateInput, run: () => Promise<T>): Promise<T | undefined> {
    const key = keyOf(input.hostEntryId, input.sessionName);
    const lingered = this.deps.lingering(input.hostEntryId, input.sessionName);
    if (!lingered && this.inFlight.has(key)) {
      return undefined;
    }
    this.expectCreate(input);
    this.inFlight.add(key);
    let result: T | undefined;
    try {
      result = await run();

      return result;
    } finally {
      this.inFlight.delete(key);
      this.endCreate(input, lingered, result?.gaveUp === true);
    }
  }

  /** The create ended: its expectation ends too, unless this create gave up and lingers now (its late answer is still to come) or an earlier lingering open owns the expectation. */
  private endCreate(input: CreateInput, lingered: boolean, gaveUp: boolean): void {
    if (!lingered && !(gaveUp && this.deps.lingering(input.hostEntryId, input.sessionName))) {
      this.forgetCreate(input.hostEntryId, input.sessionName);
    }
  }

  /** The create ended in time (opened, or refused): there is nothing to reconcile. */
  public forgetCreate(hostEntryId: string, sessionName: string): void {
    this.creates.delete(keyOf(hostEntryId, sessionName));
  }

  /** An answer that came late. One that is no opened session ends the call it answers: the create that sent those arguments is over. */
  public answer(late: Late): void {
    const opened = openedOf(late);
    if (opened !== undefined) {
      this.reconcile(opened, late.args);
    } else {
      this.retire(late);
    }
  }

  /** The create that `late` answered is over (a refusal, an old creds, an answer that is not understood): a later late answer for them is another call's. Another open of the same host entry and session is not that create. */
  private retire(late: Late): void {
    const key = keyOfCall(late);
    if (key !== undefined && this.expectedBy(key, late.args) !== undefined) {
      this.creates.delete(key);
    }
  }

  /** The create under `key` when the answer that carries `args` is the answer of its call, else `undefined`. */
  private expectedBy(key: string, args: Late['args']): Expected | undefined {
    const own = this.creates.get(key);

    return own !== undefined && answers(own, args) ? own : undefined;
  }

  private reconcile(opened: Opened, args: Late['args']): void {
    const create = this.expectedBy(keyOf(opened.entry, opened.session), args);
    if (create !== undefined && this.provisionalFrom(create, opened)) {
      return;
    }
    this.track(opened);
    this.deps.say(LATE_OPENED_SENTENCE(opened.terminal));
  }

  /** A late attach of a known row is tracked by the reconnect, unless its terminal is a new session's still being confirmed (the confirmation arms it). */
  private track(opened: Opened): void {
    const row = this.deps.rowKeyOf(opened.entry, opened.session);
    if (row !== undefined && !this.deps.provisional.proving(opened.entry, opened.session, opened.terminal)) {
      this.deps.attached(row, opened.session, opened.terminal, opened.started);
    }
  }

  /** The create that was waited for opened late: it becomes a provisional record with that terminal. `false` when its input makes no record. */
  private provisionalFrom(create: Expected, opened: Opened): boolean {
    const record = recordOfInput(create.input);
    if (record === undefined) {
      return false;
    }
    this.creates.delete(keyOf(opened.entry, opened.session));
    const folder = create.input.hostFolder;
    this.deps.provisional.start({ record, reused: opened.reused, started: opened.started, ...(folder === undefined ? {} : { hostFolder: folder }) }, opened.terminal);
    this.deps.say(LATE_CREATED_SENTENCE(opened.terminal));

    return true;
  }
}
