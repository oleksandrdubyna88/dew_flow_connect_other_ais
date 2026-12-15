// The rows of the Prompts and Commands page (v2 epoch 4 E4 s3 t1): what the host posts, read once at the page's door. The host sends the objects of `coai-mcp --prompts-json` and
// `--commands-json` as they are and the chat presets in the same shape; a field of the wrong kind is read as absent here, and a row with no id is dropped, so the page never
// draws from a value it has not checked. Every text in a row is DATA: the page puts it into the document with `textContent` and never as markup.

/** Where a row came from, which is also what the host is told when a person copies it. */
export type Kind = 'prompt' | 'command' | 'chat';

export interface Row {
  readonly kind: Kind;
  readonly id: string;
  readonly title: string;
  readonly facet: string;
  /** `shipped` or `override` for a prompt; `setting` for a chat preset. */
  readonly source: string;
  readonly editable: boolean;
  /** Why the row is read-only, in the server's words; empty for an editable one. */
  readonly reason: string;
  /** The text the server uses. */
  readonly text: string;
  /** The text the server ships, shown beside an override. */
  readonly shipped: string;
  readonly bytes: number;
  /** An ESTIMATE: bytes divided by four, rounded up. Never shown without its sign. */
  readonly tokens: number;
  readonly long: boolean;
  /** The server's reason for not using the override file that is there, or empty. */
  readonly refused: string;
}

export interface Problems {
  readonly prompts: string;
  readonly commands: string;
}

export interface Data {
  readonly prompts: readonly Row[];
  readonly commands: readonly Row[];
  readonly problems: Problems;
  /** The most bytes the server reads of an override file (`overrideCapBytes` of its answer), or `undefined` when the answer did not say: then nothing is saved. */
  readonly overrideCapBytes: number | undefined;
}

/** What is said of a command: the server lists them, and no page changes them. */
export const COMMAND_REASON = 'A command is a text that coai gives the main AI. It is shipped with the server and is read-only.';

export const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);
const text = (value: unknown, fallback = ''): string => (typeof value === 'string' ? value : fallback);
const count = (value: unknown): number => (typeof value === 'number' && Number.isFinite(value) ? value : 0);
/** A size the server stated: a whole number above zero, else not stated. */
const stated = (value: unknown): number | undefined => (Number.isInteger(value) && Number(value) > 0 ? Number(value) : undefined);
/** The override cap of the server's prompts answer, or `undefined` when it named none. */
const capOfPrompts = (prompts: unknown): number | undefined => (isRecord(prompts) ? stated(prompts.overrideCapBytes) : undefined);

/** The field names a row is read from: a command's text is `text` and its size `bytes`; a prompt's are `effective` and `effectiveBytes`. */
const KEYS = {
  prompt: { text: 'effective', shipped: 'shipped', bytes: 'effectiveBytes' },
  command: { text: 'text', shipped: 'text', bytes: 'bytes' },
};

const reasonOf = (kind: Kind, raw: Record<string, unknown>): string => (kind === 'command' ? COMMAND_REASON : text(raw.reason));

function build(kind: Kind, raw: Record<string, unknown>, id: string): Row {
  const keys = kind === 'command' ? KEYS.command : KEYS.prompt;

  return {
    kind, id, title: text(raw.title, id), facet: text(raw.facet), source: text(raw.source, 'shipped'),
    editable: kind === 'prompt' && raw.editable === true, reason: reasonOf(kind, raw),
    text: text(raw[keys.text]), shipped: text(raw[keys.shipped]), bytes: count(raw[keys.bytes]), tokens: count(raw.tokensEstimate),
    long: raw.long === true, refused: text(raw.overrideRefused),
  };
}

function rowOf(kind: Kind, raw: unknown): Row | undefined {
  return isRecord(raw) && typeof raw.id === 'string' && raw.id !== '' ? build(kind, raw, raw.id) : undefined;
}

function rowsOf(kind: Kind, list: unknown): readonly Row[] {
  return Array.isArray(list) ? list.map((raw) => rowOf(kind, raw)).filter((row): row is Row => row !== undefined) : [];
}

/** The page's data from the host's `data` message. The chat presets join the prompts. */
export function dataOf(message: Record<string, unknown>): Data {
  const prompts = isRecord(message.prompts) ? message.prompts.prompts : undefined;
  const commands = isRecord(message.commands) ? message.commands.commands : undefined;
  const problems = isRecord(message.problems) ? message.problems : {};

  return {
    prompts: [...rowsOf('prompt', prompts), ...rowsOf('chat', message.chat)],
    commands: rowsOf('command', commands),
    problems: { prompts: text(problems.prompts), commands: text(problems.commands) },
    overrideCapBytes: capOfPrompts(message.prompts),
  };
}

const keyFor = (kind: string, id: string): string => `${kind}:${id}`;

/** The key of a row among all rows: a prompt and a command may share an id, and the page must not confuse them. */
export const keyOf = (row: Row): string => keyFor(row.kind, row.id);

/** The key of the PROMPT row with this id: what the host's `note` names when it confirms a Save or a Restore. */
export const promptKey = (id: string): string => keyFor('prompt', id);
