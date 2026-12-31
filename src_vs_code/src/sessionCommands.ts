import type { CredsArgs, CredsCall } from './credsMcpClient';
import type { CredsOutcome } from './credsMcpWire';
import { isOldWindowRefusal, optional, readOpenAnswer, sessionArgs, type OpenAnswer, type SessionArgs, type SessionCallArgs, type SessionMode, type SessionStart } from './credsSessionContract';
import type { PendingRecord } from './sessionRecordConfirm';
import { isHostId, isSessionNameOfRecord, recordOf, type SavedRecord, type SavedRecords } from './sessionRecords';
import type { SavedStart } from './sessionsTmux';
import { isLocalId } from './sessionLocalId';
import type { SessionLeaf } from './sessionsTree';

/**
 * The commands of the saved sessions: create, attach, resume and remove (epoch 4 E2, story s3, task t1; SPEC section E). No import of `vscode`: the module gives the ports (a creds client, the saved records, the reader of
 * a Claude session id) and shows the returned sentence.
 *
 * <p><b>Free text never reaches a call.</b> A new session is built from THREE checked fields: the host entry id (a short id of creds' alphabet), a session name of the session class of `credsSession.ts`, and an optional
 * resume id that is a UUID; the host's name and user are shown text, cleaned by the record. A field that fails its class is refused with a sentence BEFORE any call is made. No tree label, no terminal name and no
 * text from the VM is a field.</p>
 *
 * <p><b>Create</b> is `creds_open_terminal` of the host entry with `session`, `sessionMode: create-or-attach` and a structured `start` of Claude Code (the contract of the creds repository,
 * `credsSessionContract.ts`). creds cannot make a terminal entry that depends on a host entry (owner decision 2026-12-12, option b), so the saved record is coai's own (`sessionRecords.ts`), written only AFTER the terminal
 * opened: a dialog the person declined, a refusal or a failure leaves no record. <b>Remove</b> removes coai's record; it never deletes a creds entry. Since the follow-ups of the E2 pass (issue #1141) the module
 * ends the tmux session first (`sessionEnd.ts`) and removes the record only when it ended or was not there.</p>
 *
 * <p><b>The named start</b> (creds 1.29.0 / creds-mcp 0.14.0): when the creds MCP declares it, a session gets a Claude session id that coai makes or keeps (`sessionId` with `resumeIfSaved`, so a Resume after
 * /exit continues that conversation, or starts it with that id when it was never saved) and the coai session's name (`name`). An older creds gets exactly the start of E2.</p>
 */

/** A UUID, as the Claude session ids are. */
const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/iu;

/** The three checked fields of a new session, and the text that is shown of its host. */
export interface CreateInput {
  readonly hostEntryId: string;
  readonly sessionName: string;
  /** The name of the host entry, as the list of creds shows it: shown, not trusted for any call. */
  readonly hostName: string;
  readonly user?: string | undefined;
  /** A UUID of an earlier Claude session; absent for a new one. */
  readonly resumeId?: string | undefined;
  /** The folder of the conversation `resumeId` on a local target, when coai knows it: read from the running Claude, or kept in the record. */
  readonly folder?: string | undefined;
  /** The id that coai made for the new Claude session (a UUID): set ONLY when this creds knows the named start. It is made before the call, so the arguments of the call (a late answer's identity) are fixed. */
  readonly madeId?: string | undefined;
  /** True when this creds-mcp declares `greet` (0.15.0) and coai made the id: a NEW conversation gets creds' fixed first message, so Claude Code saves it before anybody types. */
  readonly greet?: true | undefined;
  /** The folder of the host entry ('' for none), as the list of creds shows it: not stored and not sent, it only tells the terminal of this session from another host entry's of the same name. */
  readonly hostFolder?: string | undefined;
}

/** The checks of a new session, in order; the first that fails gives its sentence. */
const CHECKS: readonly { readonly ok: (input: CreateInput) => boolean; readonly sentence: string }[] = [
  { ok: (input) => isHostId(input.hostEntryId), sentence: 'The host entry is not one that creds can name safely. Pick a host entry from the list.' },
  {
    ok: (input) => isSessionNameOfRecord(input.sessionName),
    sentence: 'A session name has letters, digits, “_” and “-” only, does not start with “_” or “-”, and has at most 64 characters. A “.” is not allowed (tmux changes it).',
  },
  { ok: (input) => input.resumeId === undefined || UUID.test(input.resumeId), sentence: 'A resume id is the id of a Claude session: a UUID like 123e4567-e89b-12d3-a456-426614174000.' },
  { ok: (input) => input.madeId === undefined || UUID.test(input.madeId), sentence: 'coai could not make a Claude session id for the new session. Try again.' },
  { ok: (input) => recordOf(input) !== undefined, sentence: 'The host entry has no name to show. Refresh the view and pick the host entry again.' },
];

/** The first sentence of a check that fails, or `undefined` when the input is safe to send. */
const refusalOf = (input: CreateInput): string | undefined => CHECKS.find((one) => !one.ok(input))?.sentence;

/** What a command reports to the module: the sentence to show, and whether the tree must be read again. */
export interface CommandResult {
  readonly sentence: string;
  /** True only when creds changed something (an entry was made); a refusal changes nothing. */
  readonly changed: boolean;
  /** True when creds opened a terminal (attach and resume): the reconnect machine counts it as an attach that worked. */
  readonly opened?: boolean | undefined;
  /** The `terminal` of creds' answer (the last part of the tab's title) when it opened one: the editor's terminal is matched with it. */
  readonly terminal?: string | undefined;
  /** True when the call that opened the terminal sent a `start` (Claude Code is asked for): an exit code 127 of it means that `claude` was not found. */
  readonly started?: boolean | undefined;
  /** True when the creds is older than the session road: the person is told to update it, in a notice of its own. */
  readonly update?: boolean | undefined;
  /** True when creds showed a terminal that was already open (the session is real). */
  readonly reused?: boolean | undefined;
  /** The record of a new session that opened a terminal: provisional until its terminal proves itself (`sessionRecordConfirm.ts`). */
  readonly pending?: PendingRecord | undefined;
  /** The Claude session id that a resume read (a UUID, lower case): the record of the session keeps it. */
  readonly learnedId?: string | undefined;
  /** True when the call ended because coai gave up waiting (a deadline or a cancel): creds may still answer it, and a late answer is this call's. */
  readonly gaveUp?: boolean | undefined;
  /** True when creds refused because another dialog holds its one place (or too many prompts came too quickly): the same call may go through a little later. */
  readonly busy?: boolean | undefined;
  /** Set when nothing may be asked again by itself: creds refused (the person said no, or a switch is off), or nobody answered its dialog, which then may still be open. Not for a busy creds, one that is not there, or a window that does not answer. */
  readonly refused?: 'refused' | 'unanswered' | undefined;
  /** The `window.pid` of creds' answer when it opened a terminal: the extension host of the window that has the tab. */
  readonly windowPid?: number | undefined;
  /** True when there is no creds MCP to ask (it was not found, or did not start): nothing else can be asked either. */
  readonly noCreds?: boolean | undefined;
  /** True when a create or a resume opened a terminal with no Claude session id (none typed, kept, read or made): coai cannot continue that conversation later. */
  readonly noClaudeId?: boolean | undefined;
  /** True when a create asked creds for its first message and the window was too old to send it (creds-mcp 0.15.0 asked again without it). */
  readonly greetSkipped?: boolean | undefined;
}

/** What the commands need of the creds client. */
export interface CredsPort {
  readonly call: (tool: string, args: CredsArgs) => Pick<CredsCall, 'result'>;
  /** Whether a call of `tool` with these arguments that coai gave up may still be answered by creds (a local cancel or deadline does not cancel creds' dialog). */
  readonly lingering?: (tool: string, args: CredsArgs) => boolean;
}

/** What a call says when an earlier one for the same host entry and session may still be answered: a second call could open a second terminal. */
export const LATE_SENTENCE = 'An earlier open of this session may still be answered by creds (you stopped waiting, but its dialog is still open there). Answer or close that dialog, and try again in a few minutes: another terminal is not opened meanwhile.';

/** An outcome that is not a success, in the words the person reads: creds' error and hint as they came, or the client's own sentence. */
function problemOf(outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): string {
  if (outcome.kind !== 'refused') {
    return outcome.sentence;
  }

  return outcome.hint === '' ? outcome.error : `${outcome.error} ${outcome.hint}`;
}

/**
 * The `id` of a row that a button of the view was pressed on: an object with a text `id`, or nothing. Anything else (a string, a number, an array, an object without a text `id`) is not a row,
 * and the module says so instead of looking a session up with it.
 */
const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

export const rowIdOf = (row: unknown): string | undefined => (isObject(row) && typeof row.id === 'string' ? row.id : undefined);

/** `{greet: true}` for a create that asks creds for the first message, else nothing. */
const greetOf = (input: CreateInput): { readonly greet?: true } => (input.greet === true ? { greet: true } : {});

/**
 * The start of a new session. With the named start (a made id is there): the typed id, else the made one, as `sessionId` with `resumeIfSaved` (resume it when it was saved, else start it with that id), and the
 * session's name, and `greet` when this creds-mcp declares it (creds sends its fixed first message only when the conversation is new). Without it: Claude Code, resuming the typed id when there is one (the start of E2).
 */
const newStart = (input: CreateInput): SessionStart => (isLocalId(input.hostEntryId) ? localStart(input.sessionName, input.resumeId, input.madeId, input.folder) : credsStart(input));

/** The start of a LOCAL session (issue #1233): a known conversation is resumed and never replaced by a new one; only an id that coai made just now starts one. */
const localStart = (name: string, known: string | undefined, made: string | undefined, folder?: string): SessionStart => ({
  program: 'claude', name, ...(known === undefined ? optional('sessionId', made?.toLowerCase()) : { resume: known.toLowerCase() }), ...optional('folder', folder),
});

const credsStart = (input: CreateInput): SessionStart => (input.madeId === undefined
  ? { program: 'claude', ...optional('resume', input.resumeId?.toLowerCase()) }
  : { program: 'claude', sessionId: (input.resumeId ?? input.madeId).toLowerCase(), resumeIfSaved: true, name: input.sessionName, ...greetOf(input) });

/** The arguments that the create of `input` sends to `creds_open_terminal`, or `undefined` when the input is refused before any call: what a late answer of that call carries back, so that the answer is known for the call it answers (`sessionsLate.ts`). */
export function createCallArgs(input: CreateInput): SessionCallArgs | undefined {
  const built = refusalOf(input) === undefined ? sessionArgs(input.hostEntryId, input.sessionName, 'create-or-attach', newStart(input)) : undefined;

  return built?.kind === 'args' ? built.args : undefined;
}

/** The folder of a pending record, as a field that is there only when it is known. */
const optionalFolder = (folder: string | undefined): { readonly hostFolder?: string } => (folder === undefined ? {} : { hostFolder: folder });

/** What a person is told when the session is opened and saved in coai. */
export const CREATED_SENTENCE = (name: string): string => `Opened in a terminal. The session “${name}” is saved in coai (not in creds) once its terminal has stayed up for a few seconds; a new session starts Claude Code there, an existing one is only attached.`;

/** What a person is told when the terminal opened but the record could not be written (it cannot be: the fields were checked first). */
const NOT_SAVED_SENTENCE = 'Opened in a terminal, but the session could not be saved in coai.';

/** The record of a create: the three checked fields, the shown text and the Claude session id that was typed or made (a UUID, or none). */
export const recordOfInput = (input: CreateInput): SavedRecord | undefined => recordOf({ hostEntryId: input.hostEntryId, sessionName: input.sessionName, hostName: input.hostName, user: input.user, claudeSessionId: input.resumeId ?? input.madeId, folder: input.folder });

/** `{noClaudeId: true}` when no Claude session id went with the start, else nothing. */
const noIdFlag = (id: string | undefined): { readonly noClaudeId?: true } => (id === undefined ? { noClaudeId: true } : {});

/**
 * Makes a session: opens it (`creds_open_terminal`, which asks the person), and when creds answers that the terminal opened hands back the record as PROVISIONAL (`pending`): `opened` is not proof that
 * ssh connected or that Claude started, so the record is written when the terminal has proved itself (`sessionRecordConfirm.ts`). A declined dialog, a refusal, a deadline, an old creds or a failed start
 * hands back no record: the sentence is creds' own.
 */
export async function createSession(port: CredsPort, input: CreateInput): Promise<CommandResult> {
  const refusal = refusalOf(input);
  if (refusal !== undefined) {
    return { sentence: refusal, changed: false };
  }
  const attached = await attachSession(port, { hostEntryId: input.hostEntryId, session: input.sessionName }, 'create-or-attach', newStart(input));
  if (attached.opened !== true) {
    return attached;
  }

  return createdResult(attached, input);
}

/** What a create that opened a terminal answers: the provisional record, and whether the start went with no Claude session id. */
function createdResult(attached: CommandResult, input: CreateInput): CommandResult {
  const record = recordOfInput(input);
  const opened = { ...attached, ...noIdFlag(input.resumeId ?? input.madeId) };

  const saved = record === undefined ? { ...opened, sentence: NOT_SAVED_SENTENCE } : { ...opened, sentence: CREATED_SENTENCE(input.sessionName), pending: { record, reused: attached.reused === true, started: true, ...optionalFolder(input.hostFolder) } };

  return withGreetNote(saved, attached.greetSkipped === true);
}

/** What a create says when creds could not send Claude its first message: the conversation is saved only after the person types one. */
export const GREET_SKIPPED_SENTENCE =
  'Your CredsForDevs extension is older than the first message that makes Claude Code save a new conversation without typing, so creds sent none. If Claude shows a new, empty conversation, type one message in it before you leave Claude, so that Resume finds it; a resumed conversation needs nothing. Updating the CredsForDevs extension fixes this.';

/** A create's result with the note of a first message that was not sent added, saved or not. */
const withGreetNote = (result: CommandResult, greetSkipped: boolean): CommandResult => (greetSkipped ? { ...result, sentence: `${result.sentence} ${GREET_SKIPPED_SENTENCE}` } : result);

export const SESSION_UNTOUCHED = 'The tmux session on the host is not touched.';

/** What remove says for a session that only a creds entry saves: coai never deletes a creds entry. */
const credsOnlySentence = (leaf: SessionLeaf): string =>
  `“${leaf.name}” is saved as the creds entry “${leaf.entryName}”. coai never deletes a creds entry: remove it in creds, then refresh the view. ${SESSION_UNTOUCHED}`;

/** What remove says for a session that creds saves too: the row stays until the creds entry is removed. */
const bothSentence = (leaf: SessionLeaf, tail: string): string =>
  `The record of “${leaf.name}” is removed from coai, but the row stays because creds still has the entry “${leaf.entryName}”. Remove that entry in creds to remove the row. ${tail}`;

/** What remove needs of the saves that are still waiting for the proof of their terminal: the pending save of one host entry and session is called off. */
export interface PendingSaves {
  readonly cancel: (hostEntryId: string, sessionName: string) => void;
}

/**
 * Remove: what it does depends on where the session is saved. A coai record is deleted. A creds entry is never deleted by coai (the sentence says to do it in creds). A session in both loses its coai
 * record only. No call is made to creds, and the tmux session on the host is never touched.
 */
export const removeSession = (records: SavedRecords, leaf: SessionLeaf, pending: PendingSaves): Promise<CommandResult> => removeRecord(records, leaf, pending, SESSION_UNTOUCHED);

/** The remove of the record after its tmux session was ended (or was not there): the same, without the sentence that the tmux session is not touched. */
export const removeAfterEnd = (records: SavedRecords, leaf: SessionLeaf, pending: PendingSaves): Promise<CommandResult> => removeRecord(records, leaf, pending, '');

async function removeRecord(records: SavedRecords, leaf: SessionLeaf, pending: PendingSaves, tail: string): Promise<CommandResult> {
  if (leaf.source === 'creds') {
    return { sentence: credsOnlySentence(leaf), changed: false };
  }
  // Called off BEFORE the write: a confirmation that fires while the removal is stored would write the record back.
  pending.cancel(leaf.hostEntryId, leaf.name);
  const removed = await records.remove(leaf.hostEntryId, leaf.name);
  if (!removed) {
    return { sentence: `There is no record of “${leaf.name}” in coai any more. Refresh the view.`, changed: false };
  }

  return { sentence: (leaf.source === 'both' ? bothSentence(leaf, tail) : `“${leaf.name}” is removed from coai. ${tail}`).trim(), changed: true };
}

/** What attach says when creds opened the terminal. */
export const OPENED_SENTENCE = 'Opened in a terminal.';

/** What attach says when creds showed a tab that was already open and opened nothing. */
export const REUSED_SENTENCE = 'The terminal of this session is already open: it was shown.';

/** What attach says when the host entry of a session is not one entry of creds: the tool takes the host entry, and the tree does not guess one. */
export const NO_HOST_SENTENCE = 'The host entry of this session is not one entry of creds, so it is not opened. Open the host entry in creds, then refresh the view.';

/** What is said for a session whose host entry this machine lacks (a record synced from another machine, or a host entry no longer opened to agents): creds is never called with an id that is not listed here. */
export const HOST_MISSING_SENTENCE = 'The host entry of this session is not found on this machine: creds does not list it here (a session saved on another machine, or a host entry that is no longer opened to agents). Open that host in creds and refresh the view, or use Remove.';

/** What is said for a LOCAL session (a WSL distro, this machine) that this window cannot open (issue #1167). */
export const LOCAL_MISSING_SENTENCE = 'This local session cannot be opened from this window: it is on another PC (a record synced from there), or it is a WSL distro other than the one this WSL window runs in. Open it from a Windows window of that PC or from a window of that distro, or use Remove.';

/** Why a session has no target: its host entry (or local target) is not on this machine, or it is not one entry of creds. */
export const noTargetSentence = (session: SessionLeaf): string => {
  if (!session.hostMissing) {
    return NO_HOST_SENTENCE;
  }

  return isLocalId(session.hostEntryId) ? LOCAL_MISSING_SENTENCE : HOST_MISSING_SENTENCE;
};

/** What attach says when a new session starts Claude Code (and an existing one is only attached). */
export const OPENED_STARTS_SENTENCE = 'Opened in a terminal. A new session starts Claude Code there; an existing session is only attached.';

/** What attach says when the saved command runs something coai does not start: it is not sent in any form. */
export const OPENED_OTHER_SENTENCE = 'Opened in a terminal. The saved command of this session is not “claude” or “claude --resume <id>”, so a new session starts no program.';

/** What a session call needs: the host entry (it holds the ssh connection), the name of the tmux session on it, and what its saved command starts in a NEW session. All are checked before any call. */
export interface SessionTarget {
  readonly hostEntryId: string;
  readonly session: string;
  readonly saved?: SavedStart | undefined;
  /** The Claude session id of the coai record of this session (a UUID): it comes before the id of the saved command. */
  readonly recordId?: string | undefined;
  /** The folder of the coai record of a local session: a new tmux session starts there. */
  readonly recordFolder?: string | undefined;
  /** True when a coai record of this session keeps an id that a resume makes or learns (a row saved only in creds has none). */
  readonly recordKept?: boolean | undefined;
  /** True when this creds knows the named start (`name`, `sessionId`, `resumeIfSaved`; creds-mcp 0.14.0): the module asks the client before the call. */
  readonly named?: boolean | undefined;
}

/**
 * Opens the tmux session of `target` through `creds_open_terminal` of the host entry, with the contract of the creds repository (`credsSessionContract.ts`): the terminal's own process is ssh, so
 * it closes with ssh's exit code. `create-or-attach` is what a PERSON asks for (attach, and make the session when the host has none); `attach-only` is what the reconnect asks for
 * (it never makes a session: a host that was restarted ends the terminal with a code, and the person is told). The answer is read strictly: an old creds (no echo of the session) is the
 * "update creds" state and never a success.
 */
export async function attachSession(port: CredsPort, target: SessionTarget, mode: SessionMode, start: SessionStart | undefined = savedStartOf(target, mode)): Promise<CommandResult> {
  return (await attachDetailed(port, target, mode, start)).result;
}

/** The result of an attach, and whether no retry mends it (`stop`): a refusal or a decline, a cancel, no creds MCP, an older creds, an answer that is not understood. A deadline, a child of creds that ended and a held-back open are not. */
interface Attached {
  readonly result: CommandResult;
  readonly stop: boolean;
}

async function attachDetailed(port: CredsPort, target: SessionTarget, mode: SessionMode, start: SessionStart | undefined): Promise<Attached> {
  const built = argsOf(target, mode, start);
  const before = beforeCall(port, built);
  if (before !== undefined) {
    return before;
  }
  const outcome = await port.call('creds_open_terminal', (built as { readonly args: CredsArgs }).args).result;
  if (outcome.kind !== 'ok') {
    return { result: problem(outcome), stop: !isTransient(outcome) };
  }
  const answer = readOpenAnswer(outcome.body, { session: target.session, sessionMode: mode, start });

  return { result: answered(answer, target.saved, start !== undefined), stop: answer.kind !== 'opened' };
}

/** What is answered with no call: a host entry, a name or a start that is refused (no retry mends it), or an earlier open that may still be answered (a later try may). `undefined` when the call goes. */
function beforeCall(port: CredsPort, built: SessionArgs): Attached | undefined {
  if (built.kind === 'refused') {
    return { result: { sentence: built.sentence, changed: false }, stop: true };
  }

  return port.lingering?.('creds_open_terminal', built.args) === true ? { result: { sentence: LATE_SENTENCE, changed: false }, stop: false } : undefined;
}

/** The saved command when it starts Claude Code, else `undefined`. */
const savedClaude = (target: SessionTarget): Extract<SavedStart, { readonly kind: 'claude' }> | undefined => (target.saved?.kind === 'claude' ? target.saved : undefined);

/** The start of a PERSON's attach: what the saved command starts, as structured fields. A reconnect, and a saved command that starts nothing or runs another program, have none. */
function savedStartOf(target: SessionTarget, mode: SessionMode): SessionStart | undefined {
  const saved = savedClaude(target);

  return mode === 'create-or-attach' && saved !== undefined ? claudeStart(target, claudeIdOf(target.recordId) ?? saved.resume) : undefined;
}

/**
 * The start of Claude Code for a session, with the id to go on with (or none) and the folder of the saved command. With the named start: the session's name, and the id as `sessionId` with `resumeIfSaved`
 * (so a session whose conversation was never saved starts one with that id instead of failing). Without it: the start of E2 (`resume`).
 */
const claudeStart = (target: SessionTarget, id: string | undefined, made?: string): SessionStart =>
  (isLocalId(target.hostEntryId) ? localStart(target.session, made === undefined ? id : undefined, made, target.recordFolder) : credsClaudeStart(target, id));

function credsClaudeStart(target: SessionTarget, id: string | undefined): SessionStart {
  const folder = optional('folder', savedClaude(target)?.folder);
  if (target.named !== true) {
    return { program: 'claude', ...optional('resume', id), ...folder };
  }

  return { program: 'claude', name: target.session, ...(id === undefined ? {} : { sessionId: id, resumeIfSaved: true }), ...folder };
}

/** The arguments of the call, or the sentence that refuses the host entry, the name or the start. */
const argsOf = (target: SessionTarget, mode: SessionMode, start: SessionStart | undefined): SessionArgs => (isHostId(target.hostEntryId)
  ? sessionArgs(target.hostEntryId, target.session, mode, start)
  : { kind: 'refused', sentence: 'The host entry of this session is not one that creds can name safely, so it is not opened.' });

/** `{name: true}` when `on`, else nothing: the result carries a flag only when it is set. */
type Flag = 'reused' | 'started' | 'update' | 'greetSkipped';

const flag = (name: Flag, on: boolean): Partial<Record<Flag, true>> => (on ? { [name]: true } : {});

/** What a read answer comes to: an opened terminal, or the sentence of why not (the "update creds" flag for an older creds). */
function answered(answer: OpenAnswer, saved: SavedStart | undefined, started: boolean): CommandResult {
  return answer.kind === 'opened'
    ? { sentence: openedSentence(answer.reused, saved), changed: false, opened: true, terminal: answer.terminal, windowPid: answer.window.pid, ...flag('reused', answer.reused), ...flag('started', started), ...flag('greetSkipped', answer.greetSkipped === true) }
    : { sentence: answer.sentence, changed: false, ...flag('update', answer.kind === 'old-creds') };
}

/** What attach says by what the saved command starts (a person's attach, when the terminal opened and was not already open). */
const OPENED_BY_SAVED: Readonly<Record<SavedStart['kind'], string>> = { claude: OPENED_STARTS_SENTENCE, other: OPENED_OTHER_SENTENCE, none: OPENED_SENTENCE };

/** What a person is told when creds opened the terminal: it was shown, or what the saved command starts in a new session. */
const openedSentence = (reused: boolean, saved: SavedStart | undefined): string => (reused ? REUSED_SENTENCE : OPENED_BY_SAVED[saved?.kind ?? 'none']);

/** What the reconnect asks of the attach: a terminal that creds named, or none. The same shape as `AttachAnswer` of `sessionsReconnector.ts`. */
export type ReconnectAttach =
  | { readonly kind: 'opened'; readonly terminal: string }
  | { readonly kind: 'failed' }
  | { readonly kind: 'stopped'; readonly sentence: string; readonly refused?: true; readonly busy?: true };

/** What is said when the session of a reconnect is gone (removed, or its host is not one entry): nothing is tried again. */
export const GONE_SENTENCE = 'This session is no longer in the list, or its host entry is not one that creds lists.';

/** The attach of the reconnect: attach only, so a host that was restarted ends the terminal with a code (which is said) and never gets a new, empty session. No target (the session is gone or its host is not one entry) is `stopped` with no call; so is every failure that no retry mends (re-review finding 2). */
export async function reconnectAttach(port: CredsPort, target: SessionTarget | undefined): Promise<ReconnectAttach> {
  if (target === undefined) {
    return { kind: 'stopped', sentence: GONE_SENTENCE };
  }
  return reconnectAnswer(await attachDetailed(port, target, 'attach-only', undefined));
}

/** What the reconnect makes of an attach: the terminal, a stop that no retry mends, or a failed try. */
function reconnectAnswer(attached: Attached): ReconnectAttach {
  const { result } = attached;
  if (result.opened === true && result.terminal !== undefined) {
    return { kind: 'opened', terminal: result.terminal };
  }

  return attached.stop ? { kind: 'stopped', sentence: result.sentence, ...stopFlags(result) } : { kind: 'failed' };
}

/** Why an attach was stopped, for the lane (a busy creds is asked again) and for the tabs that come back after a reload (a refused one does not). */
const stopFlags = (result: CommandResult): { readonly refused?: true; readonly busy?: true } => ({ ...(result.refused === undefined ? {} : { refused: true }), ...(result.busy === true ? { busy: true } : {}) });

/** The failures that a retry may mend: a deadline, a child of creds that ended, a child that did not answer. Everything else (a refusal, a cancel, no creds MCP, an older creds, an answer not understood) is not. */
const TRANSIENT: ReadonlySet<string> = new Set(['deadline', 'closed', 'silent']);

/** Whether the call ended because coai stopped waiting (its deadline, or a cancel): creds may still answer it. A refusal or a failure of any other kind is an answer, or no call at all. */
const gaveUp = (outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): boolean => outcome.kind === 'failed' && (outcome.why === 'deadline' || outcome.why === 'cancelled');

const isTransient = (outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): boolean => outcome.kind === 'failed' && TRANSIENT.has(outcome.why);

/** An outcome that is not a success as a result: its sentence, and the "update creds" flag when the creds is older than the session road. */
function problem(outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): CommandResult {
  const update = outcome.kind === 'failed' ? outcome.why === 'too-old-argument' : isOldWindowRefusal(outcome.error);

  return { sentence: problemOf(outcome), changed: false, ...(update ? { update: true } : {}), ...(gaveUp(outcome) ? { gaveUp: true } : {}), ...whyFlags(outcome), ...refusedFlag(outcome) };
}

/** The starts of creds' refusals that say another dialog holds its one place: its hint for too many prompts, and the window's busy answer. */
const BUSY_STARTS = ['Too many prompts too quickly', 'Another request holds this window\'s dialog place'] as const;

/** Whether a refusal is creds' busy answer (read by the start of its error or hint, as `isOldWindowRefusal`). */
export const isBusy = (outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): boolean => outcome.kind === 'refused' && BUSY_STARTS.some((start) => outcome.error.startsWith(start) || outcome.hint.startsWith(start));

/** No creds MCP to ask: it was not found, or it did not start. */
const NO_CREDS: ReadonlySet<string> = new Set(['absent', 'not-started']);

/** The flags of a busy refusal and of a creds MCP that is not there. */
const whyFlags = (outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): Pick<CommandResult, 'busy' | 'noCreds'> => ({
  ...(isBusy(outcome) ? { busy: true } : {}), ...(outcome.kind === 'failed' && NO_CREDS.has(outcome.why) ? { noCreds: true } : {}),
});

/** What creds-mcp says when no window took the call: nobody was asked. */
const NO_WINDOW_START = 'No CredsForDevs window answered';

/** The start of the error of a Deny (and of an Escape), and the start of the hint of a dialog that nobody answered: creds' own words (`brokerRequests.ts`, `UseTools.cs`). */
const DENIED_START = 'The human did not allow';
const UNANSWERED_START = 'Nobody answered the prompt';

/** Whether a refusal says that nobody answered the dialog; an Escape has the same hint, and the error of a Deny. */
const isUnanswered = (outcome: { readonly error: string; readonly hint: string }): boolean => outcome.hint.startsWith(UNANSWERED_START) && !outcome.error.startsWith(DENIED_START);

/** Whether creds refused for a reason that a later call of the same kind would meet again: not a busy creds, and not a window that does not answer. */
const isFinal = (outcome: { readonly kind: 'refused'; readonly error: string; readonly hint: string }): boolean => !isBusy(outcome) && !outcome.error.startsWith(NO_WINDOW_START);

/** See `CommandResult.refused`. */
function refusedFlag(outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): Pick<CommandResult, 'refused'> {
  if (outcome.kind === 'failed') {
    return gaveUp(outcome) ? { refused: 'unanswered' } : {};
  }

  return isFinal(outcome) ? { refused: whyRefused(outcome) } : {};
}

const whyRefused = (outcome: { readonly error: string; readonly hint: string }): 'refused' | 'unanswered' => (isUnanswered(outcome) ? 'unanswered' : 'refused');

/** The result of an outcome that is not a success: for a caller of another tool of the session road (`sessionEnd.ts`). */
export const problemResult = (outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): CommandResult => problem(outcome);

/** The sentence when no Claude session id was found: the command attaches and says so. */
export const NO_ID_SENTENCE = 'No Claude session id was found for this session, so it was attached without “--resume”.';

/** The sentence when an id was found: a new session resumes it; an existing session is only attached, so the person is given the line to run in it. */
export const resumeLine = (id: string): string => `claude --resume ${id}`;
export const RESUME_SENTENCE = (id: string): string =>
  `Opened in a terminal. A new session resumes the Claude session ${id}; an existing session is only attached, so run “${resumeLine(id)}” in it if Claude is not running.`;

/** The sentence of a resume with the named start: the id is resumed when it was saved, else a conversation starts with it; the name finds it by hand. */
export const RESUME_NAMED_SENTENCE = (id: string, name: string): string =>
  `Opened in a terminal. A new session resumes the Claude session ${id} when it was saved, else starts a new one with that id, named “${name}”; an existing session is only attached (run “${resumeLine(name)}” in it if Claude is not running).`;

/** The sentence of a resume of a local session: the conversation is continued, or the terminal says that it was not found. */
export const RESUME_LOCAL_SENTENCE = (id: string): string =>
  `Opened in a terminal. A new session resumes the Claude session ${id}; a session that was already running is only attached. When Claude does not find that conversation, the terminal says so, and no new one is started.`;

/** The sentence of a resume that made the first id of a session (a record from before the named start): no earlier conversation is continued. */
export const MADE_ID_SENTENCE = (id: string, name: string): string =>
  `Opened in a terminal. coai had no Claude session id for this session, so a new session starts a new Claude conversation with the id ${id}, named “${name}”, and the next Resume continues it. A session that was already running is only attached, and the Claude in it keeps its own conversation.`;

/** What resume needs: the session as the tree knows it, and the reader of the Claude session id of its open terminal. */
export interface ResumeInput {
  /** The host entry and the session name; `undefined` when the host entry is not one entry of creds. */
  readonly target: SessionTarget | undefined;
  /** The id of the Claude session that runs in the session's terminal; `undefined` when none is read (the reader of `remoteSessionHost.ts`). */
  readonly readId: () => Promise<string | undefined>;
  /** Makes a new Claude session id (a UUID): used, with the named start, for a session whose coai record has none. */
  readonly newId?: (() => string) | undefined;
}

/** The id that a reader read, when it is a UUID (lower case); anything else is no id. */
const claudeIdOf = (read: string | undefined): string | undefined => (read !== undefined && UUID.test(read) ? read.toLowerCase() : undefined);

/**
 * Resume: the session is attached (`create-or-attach`) with a `start` of Claude Code: the id of the Claude session when one is read, else the one the saved command has (anything that is not a UUID is "no id": it goes into a field only after
 * the check, and never into a command), and the folder of the saved command. A NEW session runs `claude --resume <id>`; an existing session is only attached, which the sentence says, with the one line to run.
 * With no id the session is attached with a start with no id and the sentence says that none was found: no resume part is written anywhere. Nothing is created in creds, and no command string is sent.
 */
export async function resumeSession(port: CredsPort, input: ResumeInput): Promise<CommandResult> {
  if (input.target === undefined) {
    return { sentence: NO_HOST_SENTENCE, changed: false };
  }
  const ids = withMadeId(input.target, input.newId, await resumeIds(input.target, input.readId));
  const attached = await attachSession(port, input.target, 'create-or-attach', claudeStart(input.target, ids.id, ids.made));

  return attached.opened === true ? resumedResult(attached, input.target, usedIds(ids, attached.reused === true)) : attached;
}

/** What a resume that opened a terminal answers: its sentence, and the id coai keeps (the one read, else the one made and used). */
function resumedResult(attached: CommandResult, target: SessionTarget, used: ResumeIds): CommandResult {
  const sentence = attached.reused === true && used.id === undefined ? REUSED_SENTENCE : resumedSentence(target, used);

  return { ...attached, sentence, ...learned(used.read ?? used.made), ...noIdFlag(used.id) };
}

/** The ids of a resume, and the id that was made for it (with the named start, when nothing gave one and a coai record keeps it). */
interface ResumeIds {
  readonly read: string | undefined;
  readonly id: string | undefined;
  readonly made?: string | undefined;
}

/** The ids with a made one when the named start is known, a coai record keeps it and no id was found; a maker that gives no UUID makes nothing. */
function withMadeId(target: SessionTarget, newId: (() => string) | undefined, ids: ResumeIds): ResumeIds {
  const made = ids.id === undefined && makesIds(target) ? madeBy(newId) : undefined;

  return made === undefined ? ids : { ...ids, id: made, made };
}

/** The ids that the call used: a terminal that was already open was only shown, so a made id was not used, and it is neither said nor kept. */
const usedIds = (ids: ResumeIds, reused: boolean): ResumeIds => (reused && ids.made !== undefined ? { read: ids.read, id: undefined } : ids);

/** A new id from the maker, when it gives a UUID. */
const madeBy = (newId: (() => string) | undefined): string | undefined => claudeIdOf(newId?.());

/** Whether a resume of this target may make an id: creds knows the named start and a coai record keeps the id. */
const makesIds = (target: SessionTarget): boolean => target.named === true && target.recordKept === true;

/** What a resume that opened a terminal says, by the id it went on with and whether creds knows the named start. */
function resumedSentence(target: SessionTarget, ids: ResumeIds): string {
  if (ids.id === undefined) {
    return NO_ID_SENTENCE;
  }
  if (ids.made !== undefined) {
    return MADE_ID_SENTENCE(ids.made, target.session);
  }


  return isLocalId(target.hostEntryId) ? RESUME_LOCAL_SENTENCE(ids.id) : credsSentence(target, ids.id);
}

const credsSentence = (target: SessionTarget, id: string): string => (target.named === true ? RESUME_NAMED_SENTENCE(id, target.session) : RESUME_SENTENCE(id));

/** The id that the reader read, and the id to resume, in ONE order: the id the reader read (`readRemoteSession`), then the id of the coai record, then the id of the saved command of the creds entry; with none, attach only and say so. Anything that is not a UUID is no id. */
async function resumeIds(target: SessionTarget, readId: () => Promise<string | undefined>): Promise<{ readonly read: string | undefined; readonly id: string | undefined }> {
  const read = claudeIdOf(await readId().catch(() => undefined));

  return { read, id: read ?? claudeIdOf(target.recordId) ?? claudeIdOf(savedClaude(target)?.resume) };
}

/** The id that a resume read, as the field of the result: the record of the session keeps it. */
const learned = (read: string | undefined): { readonly learnedId?: string } => (read === undefined ? {} : { learnedId: read });



