import type { CredsArgs, CredsCall } from './credsMcpClient';
import type { CredsOutcome } from './credsMcpWire';
import { isSessionName } from './credsSession';
import { isOldWindowRefusal, optional, readOpenAnswer, sessionArgs, type OpenAnswer, type SessionArgs, type SessionMode, type SessionStart } from './credsSessionContract';
import type { CredsSpikeFacts } from './credsSpikeFacts';
import type { SavedStart } from './sessionsTmux';

/**
 * The three commands of the saved sessions: create, attach and resume (epoch 4 E2, story s3, task t1; SPEC section E). No import of `vscode`: the module gives the
 * ports (a creds client, the reader of a Claude session id) and shows the returned sentence.
 *
 * <p><b>Free text never reaches a command.</b> The saved command of a new entry is built from THREE checked fields only: the host entry id (a short id of creds'
 * alphabet), a session name of the session class of `credsSession.ts`, and an optional resume id that is a UUID. Everything else in the command line is fixed
 * here. A field that fails its class is refused with a sentence BEFORE any call is made. No tree label, no terminal name and no text from the VM is a field.</p>
 *
 * <p><b>Attach and resume</b> use the contract of the creds repository (`credsSessionContract.ts`): `creds_open_terminal` of the HOST entry with `session` and `sessionMode`. What is still
 * the plan's value is the shape of `creds_create` for the saved record (`createShape` of `credsSpikeFacts.ts`): the spike was refused there ("not open to agents for creating"), so a refusal of
 * creds is shown in creds' own words and changes nothing. The id that `creds_create` answers for the new entry is read tolerantly.</p>
 */

/** A host entry id: creds' ids are short names or GUIDs; no space, quote, slash or shell character is in the class. */
const ENTRY_ID = /^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$/u;

/** A UUID, as the Claude session ids are. */
const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/iu;

/** The longest session name: tmux and `Creds: <host> / <session>` stay readable. */
const NAME_MAX = 64;

/** The three checked fields of a new session. */
export interface CreateInput {
  readonly hostEntryId: string;
  readonly sessionName: string;
  /** A UUID of an earlier Claude session; absent for a new one. */
  readonly resumeId?: string | undefined;
}

/** The request that is safe to send, or the first field that fails its class with the sentence for the person. */
export type CreateRequest =
  | { readonly kind: 'request'; readonly args: CredsArgs; readonly command: string }
  | { readonly kind: 'refused'; readonly sentence: string };

/** The ONE place the saved command is made: fixed words and the checked session name and resume id. */
export function commandLine(sessionName: string, resumeId: string | undefined): string {
  return resumeId === undefined ? `tmux new-session -A -s ${sessionName} claude` : `tmux new-session -A -s ${sessionName} claude --resume ${resumeId}`;
}

/** The checks of the three fields, in order; the first that fails gives its sentence. */
const CHECKS: readonly { readonly ok: (input: CreateInput) => boolean; readonly sentence: string }[] = [
  { ok: (input) => ENTRY_ID.test(input.hostEntryId), sentence: 'The host entry is not one that creds can name safely. Pick a host entry from the list.' },
  {
    ok: (input) => isSessionName(input.sessionName) && input.sessionName.length <= NAME_MAX,
    sentence: `A session name has letters, digits, “_” and “-” only, does not start with “_” or “-”, and has at most ${NAME_MAX} characters. A “.” is not allowed (tmux changes it).`,
  },
  { ok: (input) => input.resumeId === undefined || UUID.test(input.resumeId), sentence: 'A resume id is the id of a Claude session: a UUID like 123e4567-e89b-12d3-a456-426614174000.' },
];

/** Checks the three fields and builds the request of `creds_create`. Nothing is sent from here. */
export function createRequest(input: CreateInput, facts: CredsSpikeFacts): CreateRequest {
  const problem = CHECKS.find((one) => !one.ok(input));
  if (problem !== undefined) {
    return { kind: 'refused', sentence: problem.sentence };
  }
  const command = commandLine(input.sessionName, input.resumeId?.toLowerCase());

  return {
    kind: 'request',
    command,
    args: { name: input.sessionName, kind: 'terminal', folder: facts.createShape.folder, [facts.createShape.hostArg]: input.hostEntryId, fields: { command } },
  };
}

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
}

/** What the commands need of the creds client. */
export interface CredsPort {
  readonly call: (tool: string, args: CredsArgs) => Pick<CredsCall, 'result'>;
}

/** An outcome that is not a success, in the words the person reads: creds' error and hint as they came, or the client's own sentence. */
function problemOf(outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): string {
  return outcome.kind === 'refused' ? (outcome.hint === '' ? outcome.error : `${outcome.error} ${outcome.hint}`) : outcome.sentence;
}

/**
 * The `id` of a row that a button of the view was pressed on: an object with a text `id`, or nothing. Anything else (a string, a number, an array, an object without a text `id`) is not a row,
 * and the module says so instead of looking a session up with it.
 */
const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

export const rowIdOf = (row: unknown): string | undefined => (isObject(row) && typeof row.id === 'string' ? row.id : undefined);

/** The `id` text of a value that is an object with one. */
const textId = (value: unknown): string | undefined => (isObject(value) && typeof value.id === 'string' ? value.id : undefined);

/** An id of creds' alphabet, or nothing. */
const legal = (id: string | undefined): string | undefined => (id !== undefined && ENTRY_ID.test(id) ? id : undefined);

/** The id of the entry that `creds_create` answered, when the answer says it in a shape that is read: `{id}` or `{entry: {id}}`. */
export const createdId = (body: unknown): string | undefined => legal(textId(body) ?? (isObject(body) ? textId(body.entry) : undefined));

/** Makes the session entry: `creds_create`, which asks the person. A refusal is shown with its hint and changes nothing. */
export async function createSession(port: CredsPort, input: CreateInput, facts: CredsSpikeFacts): Promise<CommandResult & { readonly entryId?: string | undefined }> {
  const request = createRequest(input, facts);
  if (request.kind === 'refused') {
    return { sentence: request.sentence, changed: false };
  }
  const outcome = await port.call('creds_create', request.args).result;

  return outcome.kind === 'ok'
    ? { sentence: `The session “${input.sessionName}” is saved in creds.`, changed: true, entryId: createdId(outcome.body) }
    : { sentence: problemOf(outcome), changed: false };
}

/** What attach says when creds opened the terminal. */
export const OPENED_SENTENCE = 'Opened in a terminal.';

/** What attach says when creds showed a tab that was already open and opened nothing. */
export const REUSED_SENTENCE = 'The terminal of this session is already open: it was shown.';

/** What attach says when the host entry of a session is not one entry of creds: the tool takes the host entry, and the tree does not guess one. */
export const NO_HOST_SENTENCE = 'The host entry of this session is not one entry of creds, so it is not opened. Open the host entry in creds, then refresh the view.';

/** What attach says when a new session starts Claude Code (and an existing one is only attached). */
export const OPENED_STARTS_SENTENCE = 'Opened in a terminal. A new session starts Claude Code there; an existing session is only attached.';

/** What attach says when the saved command runs something coai does not start: it is not sent in any form. */
export const OPENED_OTHER_SENTENCE = 'Opened in a terminal. The saved command of this session is not “claude” or “claude --resume <id>”, so a new session starts no program.';

/** What a session call needs: the host entry (it holds the ssh connection), the name of the tmux session on it, and what its saved command starts in a NEW session. All are checked before any call. */
export interface SessionTarget {
  readonly hostEntryId: string;
  readonly session: string;
  readonly saved?: SavedStart | undefined;
}

/**
 * Opens the tmux session of `target` through `creds_open_terminal` of the host entry, with the contract of the creds repository (`credsSessionContract.ts`): the terminal's own process is ssh, so
 * it closes with ssh's exit code. `create-or-attach` is what a PERSON asks for (attach, and make the session when the host has none); `attach-only` is what the reconnect asks for
 * (it never makes a session: a host that was restarted ends the terminal with a code, and the person is told). The answer is read strictly: an old creds (no echo of the session) is the
 * "update creds" state and never a success.
 */
export async function attachSession(port: CredsPort, target: SessionTarget, mode: SessionMode, start: SessionStart | undefined = savedStartOf(target, mode)): Promise<CommandResult> {
  const built = argsOf(target, mode, start);
  if (built.kind === 'refused') {
    return { sentence: built.sentence, changed: false };
  }
  const outcome = await port.call('creds_open_terminal', built.args).result;

  return outcome.kind === 'ok' ? answered(readOpenAnswer(outcome.body, { session: target.session, sessionMode: mode, start }), target.saved, start !== undefined) : problem(outcome);
}

/** The saved command when it starts Claude Code, else `undefined`. */
const savedClaude = (target: SessionTarget): Extract<SavedStart, { readonly kind: 'claude' }> | undefined => (target.saved?.kind === 'claude' ? target.saved : undefined);

/** The start of a PERSON's attach: what the saved command starts, as structured fields. A reconnect, and a saved command that starts nothing or runs another program, have none. */
function savedStartOf(target: SessionTarget, mode: SessionMode): SessionStart | undefined {
  const saved = savedClaude(target);

  return mode === 'create-or-attach' && saved !== undefined ? { program: 'claude', ...optional('resume', saved.resume), ...optional('folder', saved.folder) } : undefined;
}

/** The arguments of the call, or the sentence that refuses the host entry, the name or the start. */
const argsOf = (target: SessionTarget, mode: SessionMode, start: SessionStart | undefined): SessionArgs => (ENTRY_ID.test(target.hostEntryId)
  ? sessionArgs(target.hostEntryId, target.session, mode, start)
  : { kind: 'refused', sentence: 'The host entry of this session is not one that creds can name safely, so it is not opened.' });

/** What a read answer comes to: an opened terminal, or the sentence of why not (the "update creds" flag for an older creds). */
function answered(answer: OpenAnswer, saved: SavedStart | undefined, started: boolean): CommandResult {
  return answer.kind === 'opened'
    ? { sentence: openedSentence(answer.reused, saved), changed: false, opened: true, terminal: answer.terminal, ...(started ? { started } : {}) }
    : { sentence: answer.sentence, changed: false, ...(answer.kind === 'old-creds' ? { update: true } : {}) };
}

/** What attach says by what the saved command starts (a person's attach, when the terminal opened and was not already open). */
const OPENED_BY_SAVED: Readonly<Record<SavedStart['kind'], string>> = { claude: OPENED_STARTS_SENTENCE, other: OPENED_OTHER_SENTENCE, none: OPENED_SENTENCE };

/** What a person is told when creds opened the terminal: it was shown, or what the saved command starts in a new session. */
const openedSentence = (reused: boolean, saved: SavedStart | undefined): string => (reused ? REUSED_SENTENCE : OPENED_BY_SAVED[saved?.kind ?? 'none']);

/** What the reconnect asks of the attach: a terminal that creds named, or none. The same shape as `AttachAnswer` of `sessionsReconnector.ts`. */
export type ReconnectAttach = { readonly kind: 'opened'; readonly terminal: string } | { readonly kind: 'failed' };

/** The attach of the reconnect: attach only, so a host that was restarted ends the terminal with a code (which is said) and never gets a new, empty session. No target (the session is gone or its host is not one entry) is a failed try with no call. */
export async function reconnectAttach(port: CredsPort, target: SessionTarget | undefined): Promise<ReconnectAttach> {
  if (target === undefined) {
    return { kind: 'failed' };
  }
  const attached = await attachSession(port, target, 'attach-only');

  return attached.opened === true && attached.terminal !== undefined ? { kind: 'opened', terminal: attached.terminal } : { kind: 'failed' };
}

/** An outcome that is not a success as a result: its sentence, and the "update creds" flag when the creds is older than the session road. */
function problem(outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): CommandResult {
  const update = outcome.kind === 'failed' ? outcome.why === 'too-old-argument' : isOldWindowRefusal(outcome.error);

  return { sentence: problemOf(outcome), changed: false, ...(update ? { update: true } : {}) };
}

/** The sentence when no Claude session id was found: the command attaches and says so. */
export const NO_ID_SENTENCE = 'No Claude session id was found for this session, so it was attached without “--resume”.';

/** The sentence when an id was found: a new session resumes it; an existing session is only attached, so the person is given the line to run in it. */
export const resumeLine = (id: string): string => `claude --resume ${id}`;
export const RESUME_SENTENCE = (id: string): string =>
  `Opened in a terminal. A new session resumes the Claude session ${id}; an existing session is only attached, so run “${resumeLine(id)}” in it if Claude is not running.`;

/** What resume needs: the session as the tree knows it, and the reader of the Claude session id of its open terminal. */
export interface ResumeInput {
  /** The host entry and the session name; `undefined` when the host entry is not one entry of creds. */
  readonly target: SessionTarget | undefined;
  /** The id of the Claude session that runs in the session's terminal; `undefined` when none is read (the reader of `remoteSessionHost.ts`). */
  readonly readId: () => Promise<string | undefined>;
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
  const id = await resumeIdOf(input.target, input.readId);
  const attached = await attachSession(port, input.target, 'create-or-attach', resumeStart(input.target, id));

  return attached.opened === true ? { ...attached, sentence: id === undefined ? NO_ID_SENTENCE : RESUME_SENTENCE(id) } : attached;
}

/** The start of a resume: claude with the id (when there is one) and the folder of the saved command. */
const resumeStart = (target: SessionTarget, id: string | undefined): SessionStart => ({ program: 'claude', ...optional('resume', id), ...optional('folder', savedClaude(target)?.folder) });

/** The id to resume: the one the reader read, else the one the saved command has; anything that is not a UUID is no id. */
const resumeIdOf = async (target: SessionTarget, readId: () => Promise<string | undefined>): Promise<string | undefined> =>
  claudeIdOf(await readId().catch(() => undefined)) ?? claudeIdOf(savedClaude(target)?.resume);
