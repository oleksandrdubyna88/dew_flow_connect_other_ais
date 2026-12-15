import { UPDATE_CREDS_SENTENCE } from './credsSessionContract';
import { CREDS_TOOLS } from './credsSpikeFacts';

/**
 * What the creds MCP client says, as values: the outcome of a call, the sentences of the failures, and the reading of one
 * JSON-RPC line (epoch 4 E2, story s2, task t2).
 *
 * <p>No import of `vscode` and none of `node`, so the tree, the controller and the tests read the same shapes.</p>
 */

/** Why a call ended without an answer from creds. */
export type CredsFailureKind = 'absent' | 'not-started' | 'too-old' | 'too-old-argument' | 'silent' | 'deadline' | 'cancelled' | 'closed' | 'protocol' | 'unknown-tool';

/** How a call ended. Every end is a value: an expected failure is never thrown at the person. */
export type CredsOutcome =
  /** creds answered; `body` is the JSON of its answer, not read further here. */
  | { readonly kind: 'ok'; readonly body: unknown }
  /** creds refused with `{error, hint}`; both texts are creds' own words. */
  | { readonly kind: 'refused'; readonly error: string; readonly hint: string }
  /** No answer came; `sentence` says what happened and what to do, in one sentence. */
  | { readonly kind: 'failed'; readonly why: CredsFailureKind; readonly sentence: string };

/** A call that waits for something the person must do (`consent`), for another call (`queued`), or for the creds MCP to start and list its tools (`starting`: nothing was asked yet). */
export interface WaitingCall {
  readonly id: number;
  readonly tool: string;
  readonly phase: 'consent' | 'queued' | 'starting';
}

/** The deadline of a call that never asks the person (`creds_list`, `creds_folders`) and of the handshake. */
export const PLAIN_DEADLINE_MS = 30_000;

/** The deadline of a call that can open a consent dialog: the person may take their time. */
export const CONSENT_DEADLINE_MS = 5 * 60_000;

/** A consent call is shown as waiting only after this long: a call that creds answers from its policy never flickers in the view. */
export const WAITING_SHOWN_AFTER_MS = 1_500;

/** What the view says while a consent call waits. */
export const WAITING_SENTENCE = 'Waiting for your answer in creds';

const CURE_INSTALL = 'Install the CredsForDevs extension in VS Code, open its vault, and try again.';

/** The sentence of each failure: one sentence, and a failure that has a cure names it. `detail` is a tool name or a length of time. */
const SENTENCES: { readonly [K in CredsFailureKind]: (detail: string) => string } = {
  'absent': (detail) => `The creds MCP was not found. ${detail === '' ? CURE_INSTALL : detail}`,
  'not-started': (detail) => `The creds MCP is there but could not be started (${detail}). Check that the file may be run, or install the CredsForDevs extension again, then try again.`,
  'too-old': (detail) => `The creds MCP is too old: it has no tool “${detail}”. Update the CredsForDevs extension in VS Code, reload its window, and try again.`,
  'too-old-argument': () => UPDATE_CREDS_SENTENCE,
  'silent': () => 'The creds MCP does not answer. Open the CredsForDevs window, unlock the vault, and refresh.',
  'deadline': (detail) => `No answer came from creds in ${detail}. If a dialog is open in creds, answer it, then try again.`,
  'cancelled': () => 'You cancelled the wait. A dialog in creds may still be open: close it there.',
  'closed': () => 'The creds MCP stopped. It starts again with the next request.',
  'protocol': () => 'The creds MCP gave an answer that coai cannot read. Update the CredsForDevs extension and coai.',
  'unknown-tool': (detail) => `coai does not call the creds tool “${detail}”. The tools it calls are: ${CREDS_TOOLS.join(', ')}.`,
};

/** The sentence of a failure. `detail` is a tool name or a length of time, for the failures that name one. */
export const failureSentence = (why: CredsFailureKind, detail = ''): string => SENTENCES[why](detail);

/** A failed outcome with its sentence. */
export const failed = (why: CredsFailureKind, detail = ''): CredsOutcome => ({ kind: 'failed', why, sentence: failureSentence(why, detail) });

/** How a request ended. */
export type Reply =
  | { readonly kind: 'result'; readonly result: unknown }
  | { readonly kind: 'error'; readonly code: number; readonly message: string }
  | { readonly kind: 'timeout' }
  | { readonly kind: 'closed' }
  | { readonly kind: 'cancelled' };

/** A JSON-RPC message that matters to the client: an answer to one of its requests, or a request of the server. */
export type WireMessage =
  | { readonly kind: 'result'; readonly id: number; readonly result: unknown }
  | { readonly kind: 'error'; readonly id: number; readonly code: number; readonly message: string }
  | { readonly kind: 'request'; readonly id: number | string; readonly method: string }
  | { readonly kind: 'ignored' };

const IGNORED: WireMessage = { kind: 'ignored' };

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);
const isId = (value: unknown): value is number | string => typeof value === 'number' || typeof value === 'string';
const numberOr = (value: unknown, fallback: number): number => (typeof value === 'number' ? value : fallback);
const textOr = (value: unknown, fallback: string): string => (typeof value === 'string' ? value : fallback);

const asRequest = (message: Record<string, unknown>): WireMessage | undefined =>
  (typeof message.method === 'string' && isId(message.id) ? { kind: 'request', id: message.id, method: message.method } : undefined);

const asError = (message: Record<string, unknown>): WireMessage | undefined =>
  (typeof message.id === 'number' && isObject(message.error)
    ? { kind: 'error', id: message.id, code: numberOr(message.error.code, 0), message: textOr(message.error.message, '') }
    : undefined);

const asResult = (message: Record<string, unknown>): WireMessage | undefined =>
  (typeof message.id === 'number' && 'result' in message ? { kind: 'result', id: message.id, result: message.result } : undefined);

/** Parses JSON; `undefined` when the text is not JSON. A JSON `null` is a value too, so the answer is boxed. */
function parse(line: string): { readonly value: unknown } | undefined {
  try {
    return { value: JSON.parse(line) };
  } catch {
    return undefined;
  }
}

/** Reads one stdout line of the child. A line that is not a JSON-RPC 2.0 message (not JSON, not an object, or no `jsonrpc: "2.0"`) is `ignored`: it matches no call, and a deadline ends the call it was for. */
export function readLine(line: string): WireMessage {
  const parsed = parse(line);

  return parsed !== undefined && isObject(parsed.value) ? messageOf(parsed.value) : IGNORED;
}

/** The version that every message of the wire carries: an object without it, or with another one, is not a message of this protocol. */
const JSONRPC_VERSION = '2.0';

const kindOf = (message: Record<string, unknown>): WireMessage => asRequest(message) ?? asError(message) ?? asResult(message) ?? IGNORED;

const messageOf = (message: Record<string, unknown>): WireMessage => (message.jsonrpc === JSONRPC_VERSION ? kindOf(message) : IGNORED);

/** The id and the reply that a message of the child is, when it answers one of our requests. */
export function replyOf(message: WireMessage): { readonly id: number; readonly reply: Reply } | undefined {
  if (message.kind === 'result') {
    return { id: message.id, reply: { kind: 'result', result: message.result } };
  }

  return message.kind === 'error' ? { id: message.id, reply: { kind: 'error', code: message.code, message: message.message } } : undefined;
}

const isTextPart = (part: unknown): part is { readonly type: 'text'; readonly text: string } => isObject(part) && part.type === 'text' && typeof part.text === 'string';

/** The text of an MCP tool result: its text parts, joined. `undefined` when it has none. */
function textOf(result: unknown): string | undefined {
  const content = isObject(result) && Array.isArray(result.content) ? result.content : [];
  const parts = content.filter(isTextPart).map((part) => part.text);

  return parts.length === 0 ? undefined : parts.join('\n');
}

const isRefusal = (body: unknown): body is { readonly error: string; readonly hint?: unknown } => isObject(body) && typeof body.error === 'string';

/** The longest text of an answer that is shown as a sentence when it is not a `{error, hint}` of creds. */
export const REFUSAL_TEXT_MAX = 300;

/** What is said when creds refuses and its `error` is not text: never the whole answer (security verify E2S-17). */
export const UNREADABLE_REFUSAL = 'creds refused the call without a message that coai can read.';

const refusedText = (text: string): CredsOutcome => ({ kind: 'refused', error: text.length > REFUSAL_TEXT_MAX ? `${text.slice(0, REFUSAL_TEXT_MAX)}…` : text, hint: '' });

/** A body that has an `error` member that is not text. */
const hasOddError = (body: unknown): boolean => isObject(body) && 'error' in body && typeof body.error !== 'string';

/** The outcome of a body that parsed. A `{error, hint}` is a refusal whatever `isError` says; a JSON body that `isError` marks, or whose `error` is not text, is a refusal with a FIXED sentence (never the answer's own text). */
function outcomeOfBody(body: unknown, isError: boolean): CredsOutcome {
  if (isRefusal(body)) {
    return { kind: 'refused', error: body.error, hint: textOr(body.hint, '') };
  }

  if (hasOddError(body) || isError) {
    return { kind: 'refused', error: UNREADABLE_REFUSAL, hint: '' };
  }

  return { kind: 'ok', body };
}

/**
 * The outcome of a `tools/call` result. The body is read BEFORE the call is believed: creds answers a refusal as a normal result
 * whose body is `{error, hint}` (SPEC section C), and that is never an empty list or a success.
 */
export function outcomeOfToolResult(result: unknown): CredsOutcome {
  const text = textOf(result);

  return text === undefined ? failed('protocol') : outcomeOfText(text, isObject(result) && result.isError === true);
}

/** The outcome of the text of a result: its JSON, or — when it is not JSON — a refusal in its own words if the result says it is an error. */
function outcomeOfText(text: string, isError: boolean): CredsOutcome {
  const body = parse(text);
  if (body !== undefined) {
    return outcomeOfBody(body.value, isError);
  }

  return isError ? refusedText(text) : failed('protocol');
}

/** What the outcome of a reply depends on besides the reply: which tool it was for, and whether that tool can wait for the person. */
export interface ReplyContext {
  readonly tool: string;
  readonly consent: boolean;
}

/** The outcome of an error answer: a creds MCP that has no such method or tool is too old; any other error is an answer that cannot be read. */
const outcomeOfError = (reply: Extract<Reply, { kind: 'error' }>, context: ReplyContext): CredsOutcome =>
  (reply.code === -32601 || /unknown tool/iu.test(reply.message) ? failed('too-old', context.tool) : failed('protocol'));

/** A length of time in words, for a sentence. */
export const spoken = (ms: number): string => (ms >= 60_000 ? `${ms / 60_000} minutes` : `${ms / 1000} seconds`);

/** The outcome of each kind of reply. */
const OUTCOMES: { readonly [K in Reply['kind']]: (reply: Extract<Reply, { kind: K }>, context: ReplyContext) => CredsOutcome } = {
  result: (reply) => outcomeOfToolResult(reply.result),
  error: outcomeOfError,
  timeout: (_reply, context) => failed('deadline', spoken(context.consent ? CONSENT_DEADLINE_MS : PLAIN_DEADLINE_MS)),
  cancelled: () => failed('cancelled'),
  closed: () => failed('closed'),
};

/** The outcome of a reply. */
export function outcomeOfReply(reply: Reply, context: ReplyContext): CredsOutcome {
  // The table is typed per kind; a reply is looked up by its own kind, so the handler it gets is the one for its shape.
  return (OUTCOMES[reply.kind] as (one: Reply, where: ReplyContext) => CredsOutcome)(reply, context);
}
