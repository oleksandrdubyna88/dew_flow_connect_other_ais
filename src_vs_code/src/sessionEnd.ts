import type { CredsOutcome } from './credsMcpWire';
import { sessionArgs } from './credsSessionContract';
import { problemResult, type CommandResult, type CredsPort } from './sessionCommands';
import { isEntryId } from './sessionRecords';

/**
 * The ONE adapter of `creds_end_session` (creds-mcp 0.14.0, extension 1.29.0; issue #1141, items 4 and 5): only this file knows the tool's name, its arguments and its answer. The window runs
 * `tmux kill-session` for exactly that name over ssh; no terminal opens, and a tab attached to the session closes. The answer is `{session, outcome, exitCode, reason?}`:
 * `ended`; `not_there` (no session of that name, or no tmux server); `declined` (the person said no, or nobody answered); `unreachable` (ssh could not connect or did not answer in time: the session may
 * or may not have ended); `failed` (tmux is missing or could not end it: it may still run). An older creds-mcp has no such tool (the client ends the call as "too old" before anything is sent); an older window
 * answers an error whose hint says it may be older than `creds_end_session`. Both are the "update creds" state.
 */

/** What creds says became of the session. */
export const END_OUTCOMES = ['ended', 'not_there', 'declined', 'unreachable', 'failed'] as const;

export type EndOutcome = (typeof END_OUTCOMES)[number];

/** The result of an end: a command result, and the outcome when creds answered one. */
export interface EndResult extends CommandResult {
  readonly outcome?: EndOutcome | undefined;
}

/** What an end needs: the host entry and the name of the tmux session on it. */
export interface EndTarget {
  readonly hostEntryId: string;
  readonly session: string;
}

/** The sentence when the creds is older than the end call. */
export const UPDATE_CREDS_END_SENTENCE =
  'Update creds: this CredsForDevs cannot end a tmux session. Install the CredsForDevs extension 1.29.0 or newer (its creds-mcp 0.14.0 or newer), reload its window, and try again. Nothing was ended.';

/** The sentence when the answer is not one that coai can read: it does not say that the session ended. */
const UNREADABLE_END = 'creds answered the end of the session in a shape that coai cannot read, so it does not say that the session ended. Update the CredsForDevs extension and coai.';

/** The longest reason of creds that is shown. */
const REASON_MAX = 300;

/** What each outcome says. */
const SAID: Readonly<Record<EndOutcome, (name: string) => string>> = {
  ended: (name) => `The tmux session “${name}” was ended on the host.`,
  not_there: (name) => `The tmux session “${name}” was not running on the host (no session of that name).`,
  declined: (name) => `The tmux session “${name}” was not ended: the dialog in creds was declined or not answered.`,
  unreachable: (name) => `The tmux session “${name}” may still be running: the host could not be reached or did not answer in time.`,
  failed: (name) => `The tmux session “${name}” may still be running: tmux could not end it.`,
};

/** Whether the session is gone after this outcome: it ended, or it was not there. */
export const isGone = (outcome: EndOutcome | undefined): boolean => outcome === 'ended' || outcome === 'not_there';

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

const isOutcome = (value: unknown): value is EndOutcome => (END_OUTCOMES as readonly unknown[]).includes(value);

/** `exitCode` is a whole number, or `null` when the command did not run or did not end. */
const isExitCode = (value: unknown): boolean => value === null || Number.isInteger(value);

/** creds' reason, as one line of shown text (control characters dropped, cut), or `''`. */
const reasonOf = (value: unknown): string => (typeof value === 'string' ? value.replace(/\p{Cc}/gu, ' ').trim().slice(0, REASON_MAX) : '');

/** Reads the answer of `creds_end_session` for `session`: the echoed session, a known outcome and an exit code, else unreadable (never "ended"). */
export function readEndAnswer(body: unknown, session: string): EndResult {
  if (!isEndAnswer(body, session)) {
    return { sentence: UNREADABLE_END, changed: false };
  }

  return { sentence: [SAID[body.outcome](session), reasonOf(body.reason)].filter((part) => part !== '').join(' '), changed: false, outcome: body.outcome };
}

/** An answer of this session: an object with the echoed session, a known outcome and an exit code. */
const isEndAnswer = (body: unknown, session: string): body is Record<string, unknown> & { readonly outcome: EndOutcome } =>
  isObject(body) && body.session === session && isOutcome(body.outcome) && isExitCode(body.exitCode);

/** Whether a failure is the creds that is older than the end call: an older creds-mcp has no such tool, an older window says so in its hint. */
const isTooOld = (outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): boolean =>
  (outcome.kind === 'failed' ? outcome.why === 'too-old' : outcome.hint.includes('older than creds_end_session'));

/** An outcome that is not an answer: the "update creds" state for an older creds, else the words of the refusal or the failure. */
function notAnswered(outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): EndResult {
  if (!isTooOld(outcome)) {
    return problemResult(outcome);
  }

  return { sentence: outcome.kind === 'failed' ? UPDATE_CREDS_END_SENTENCE : problemResult(outcome).sentence, changed: false, update: true };
}

/** The sentence that refuses the host entry or the name before any call, or `undefined` when they may be sent. */
function endRefusal(target: EndTarget): string | undefined {
  if (!isEntryId(target.hostEntryId)) {
    return 'The host entry of this session is not one that creds can name safely, so nothing was ended.';
  }
  const built = sessionArgs(target.hostEntryId, target.session, 'create-or-attach');

  return built.kind === 'args' ? undefined : built.sentence;
}

/** Ends the tmux session of `target` through creds (which asks the person when the entry's consent says so). A host entry or a name that fails its class is refused before any call. */
export async function endSession(port: CredsPort, target: EndTarget): Promise<EndResult> {
  const refusal = endRefusal(target);
  if (refusal !== undefined) {
    return { sentence: refusal, changed: false };
  }
  const outcome = await port.call('creds_end_session', { entry: target.hostEntryId, session: target.session }).result;

  return outcome.kind === 'ok' ? readEndAnswer(outcome.body, target.session) : notAnswered(outcome);
}

/** What Remove makes of an end: the record is removed only when the session is gone; else the row stays, and the person may still remove it from coai only. */
export interface RemoveAfterEnd extends CommandResult {
  /** True when the end did not end the session and the record was kept: the module offers "Remove from coai only". */
  readonly kept?: boolean | undefined;
}

/**
 * Remove of a session that has a host entry here: the tmux session is ended first, and the record is removed only when it ended or was not there (owner decision 2026-12-29: a session is never left running
 * unnoticed). Any other end (declined, unreachable, failed, an older creds, a refusal) keeps the record, and the result says so.
 */
export async function endThenRemove(end: () => Promise<EndResult>, remove: () => Promise<CommandResult>): Promise<RemoveAfterEnd> {
  const ended = await end();
  if (!isGone(ended.outcome)) {
    return { ...ended, sentence: `${ended.sentence} The session is kept in coai's list; use “Remove from coai only” to remove it anyway.`, kept: true };
  }
  const removed = await remove();

  return { ...removed, sentence: `${ended.sentence} ${removed.sentence}` };
}
