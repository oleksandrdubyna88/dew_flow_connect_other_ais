import type { CredsArgs, CredsCall } from './credsMcpClient';
import type { CredsOutcome } from './credsMcpWire';
import { isSessionName } from './credsSession';
import type { CredsSpikeFacts } from './credsSpikeFacts';

/**
 * The three commands of the saved sessions: create, attach and resume (epoch 4 E2, story s3, task t1; SPEC section E). No import of `vscode`: the module gives the
 * ports (a creds client, the reader of a Claude session id) and shows the returned sentence.
 *
 * <p><b>Free text never reaches a command.</b> The saved command of a new entry is built from THREE checked fields only: the host entry id (a short id of creds'
 * alphabet), a session name of the session class of `credsSession.ts`, and an optional resume id that is a UUID. Everything else in the command line is fixed
 * here. A field that fails its class is refused with a sentence BEFORE any call is made. No tree label, no terminal name and no text from the VM is a field.</p>
 *
 * <p><b>What waits for the spike.</b> The tool that attaches (`attachTool`) and the argument that binds the new entry to its host entry (`createShape`) are
 * read from {@link CredsSpikeFacts}, which every function is given: they are the plan's values until the spike has measured what creds takes, and a refusal of
 * creds is shown in creds' own words and changes nothing. The id that `creds_create` answers for the new entry is read tolerantly; when it cannot be read, the
 * entry is made and the person is told to attach it from the tree.</p>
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

/** Opens the entry through the tool of the spike. The terminal has the name creds gives it, so the readers of `credsSession.ts` work on it. */
export async function attachSession(port: CredsPort, entryId: string, facts: CredsSpikeFacts): Promise<CommandResult> {
  if (!ENTRY_ID.test(entryId)) {
    return { sentence: 'The entry of this session is not one that creds can name safely, so it is not opened.', changed: false };
  }
  const outcome = await port.call(facts.attachTool, { entry: entryId }).result;

  return outcome.kind === 'ok' ? { sentence: OPENED_SENTENCE, changed: false, opened: true } : { sentence: problemOf(outcome), changed: false };
}

/** The sentence when no Claude session id was found: the command attaches and says so. */
export const NO_ID_SENTENCE = 'No Claude session id was found for this session, so it was attached without “--resume”.';

/** What resume needs: the session as the tree knows it, and the reader of the Claude session id of its open terminal. */
export interface ResumeInput {
  readonly hostEntryId: string | undefined;
  readonly sessionName: string;
  /** The creds entry that saves this session (attach with no id goes through it). */
  readonly entryId: string;
  /** The id of the Claude session that runs in the session's terminal; `undefined` when none is read (the reader of `remoteSessionHost.ts`). */
  readonly readId: () => Promise<string | undefined>;
}

/** No id: the saved entry is attached, and the sentence says that no id was found. */
async function resumeWithoutId(port: CredsPort, entryId: string, facts: CredsSpikeFacts): Promise<CommandResult> {
  const attached = await attachSession(port, entryId, facts);

  return attached.opened === true ? { sentence: NO_ID_SENTENCE, changed: false, opened: true } : attached;
}

/** An id: a new entry whose command has `--resume <id>` is made, and opened when creds says which entry it made. */
async function resumeWithId(port: CredsPort, input: ResumeInput & { readonly hostEntryId: string }, id: string, facts: CredsSpikeFacts): Promise<CommandResult> {
  const made = await createSession(port, { hostEntryId: input.hostEntryId, sessionName: `${input.sessionName}-resume`, resumeId: id }, facts);
  if (!made.changed) {
    return made;
  }
  if (made.entryId === undefined) {
    return { sentence: `${made.sentence} Attach it from the tree after a refresh.`, changed: true };
  }
  const attached = await attachSession(port, made.entryId, facts);

  return { sentence: attached.sentence, changed: true, opened: attached.opened };
}

/**
 * Resume: with the id of the Claude session, a new entry is made whose command has `--resume <id>` and it is opened; with no id, the saved entry is attached and
 * the sentence says so. The fallback is the tested path: its command line has no resume part.
 */
export async function resumeSession(port: CredsPort, input: ResumeInput, facts: CredsSpikeFacts): Promise<CommandResult> {
  const id = await input.readId().catch(() => undefined);

  return id === undefined || input.hostEntryId === undefined ? resumeWithoutId(port, input.entryId, facts) : resumeWithId(port, { ...input, hostEntryId: input.hostEntryId }, id, facts);
}
