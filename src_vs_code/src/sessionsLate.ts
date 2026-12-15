import type { LateAnswer } from './credsMcpClient';
import { readOpenAnswer, type SessionMode, type SessionStart } from './credsSessionContract';
import type { CreateInput } from './sessionCommands';
import type { PendingRecord } from './sessionRecordConfirm';
import { recordOfInput } from './sessionCommands';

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
  readonly provisional: { readonly start: (pending: PendingRecord, terminal: string) => void };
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

/** The session that a late answer opened, or `undefined` when it is not an opened session of the call. */
function openedOf(late: Late): { readonly entry: string; readonly session: string; readonly terminal: string; readonly reused: boolean; readonly started: boolean } | undefined {
  const texts = textsOf(late.args, ['entry', 'session', 'sessionMode']);
  const body = bodyOf(late);
  if (texts === undefined || body === undefined) {
    return undefined;
  }
  const start = startOf(late.args.start);
  const read = readOpenAnswer(body, { session: texts[1], sessionMode: texts[2] as SessionMode, start });

  return read.kind === 'opened' ? { entry: texts[0], session: texts[1], terminal: read.terminal, reused: read.reused, started: start !== undefined } : undefined;
}

export class LateOpens {
  private readonly creates = new Map<string, CreateInput>();
  /** The host entries and sessions whose create has been sent and not answered yet (an answer, a deadline or a cancel ends it). */
  private readonly inFlight = new Set<string>();

  public constructor(private readonly deps: LateDeps) {}

  /**
   * A create is being waited for: if creds answers it late, the record is made then. A create of a session whose earlier open still lingers is refused before it is sent, so it is NOT expected:
   * the expectation of the open that creds did get (and its Claude session id) stays what a late answer reconciles.
   */
  public expectCreate(input: CreateInput): void {
    if (!this.deps.lingering(input.hostEntryId, input.sessionName)) {
      this.creates.set(keyOf(input.hostEntryId, input.sessionName), input);
    }
  }

  /**
   * Runs `run` (the create) with its expectation, and ends the expectation with the create unless the create lingers (its late answer is still to come). A second create of a host entry and
   * session whose first create is still IN FLIGHT is not run: it would replace the first's expectation, and the first one's late answer would then save the second's Claude session id.
   * It returns `undefined` for that refusal, and the caller says so. An earlier open that already lingers is refused by the client's own guard and keeps its expectation.
   */
  public async expecting<T>(input: CreateInput, run: () => Promise<T>): Promise<T | undefined> {
    const key = keyOf(input.hostEntryId, input.sessionName);
    const lingered = this.deps.lingering(input.hostEntryId, input.sessionName);
    if (!lingered && this.inFlight.has(key)) {
      return undefined;
    }
    this.expectCreate(input);
    this.inFlight.add(key);
    try {
      return await run();
    } finally {
      this.inFlight.delete(key);
      this.endCreate(input, lingered);
    }
  }

  /** The create ended: its expectation ends too, unless the create lingers now (its late answer is still to come) or an earlier lingering open owns the expectation. */
  private endCreate(input: CreateInput, lingered: boolean): void {
    if (!lingered && !this.deps.lingering(input.hostEntryId, input.sessionName)) {
      this.forgetCreate(input.hostEntryId, input.sessionName);
    }
  }

  /** The create ended in time (opened, or refused): there is nothing to reconcile. */
  public forgetCreate(hostEntryId: string, sessionName: string): void {
    this.creates.delete(keyOf(hostEntryId, sessionName));
  }

  /** An answer that came late. One that is no opened session ends the call it answers: the create that was expected for that host entry and session is over. */
  public answer(late: Late): void {
    const opened = openedOf(late);
    if (opened !== undefined) {
      this.reconcile(opened.entry, opened.session, opened.terminal, opened.reused, opened.started);
    } else {
      this.retire(late);
    }
  }

  /** The create of the host entry and session that `late` answered is over (a refusal, an old creds, an answer that is not understood): a later late answer for them is another call's. */
  private retire(late: Late): void {
    const named = late.tool === 'creds_open_terminal' ? textsOf(late.args, ['entry', 'session']) : undefined;
    if (named !== undefined) {
      this.creates.delete(keyOf(named[0], named[1]));
    }
  }

  private reconcile(hostEntryId: string, session: string, terminal: string, reused: boolean, started: boolean): void {
    const create = this.creates.get(keyOf(hostEntryId, session));
    const record = create === undefined ? undefined : recordOfInput(create);
    if (record !== undefined) {
      this.creates.delete(keyOf(hostEntryId, session));
      this.deps.provisional.start({ record, reused, started }, terminal);
      this.deps.say(LATE_CREATED_SENTENCE(terminal));

      return;
    }
    const row = this.deps.rowKeyOf(hostEntryId, session);
    if (row !== undefined) {
      this.deps.attached(row, session, terminal, started);
    }
    this.deps.say(LATE_OPENED_SENTENCE(terminal));
  }
}
