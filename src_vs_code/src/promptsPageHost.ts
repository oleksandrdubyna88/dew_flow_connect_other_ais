import { promptFile, promptsDir } from './rolesPrompts';
import { EX_UNKNOWN_MODE } from './setupClients';

/**
 * What the Prompts and Commands page asks of the editor's side (v2 epoch 4 E4 s3 t1, t2): lists the prompts and the commands through the two reader modes of the server, adds the
 * chat presets, and — for a prompt the server calls editable — writes or deletes its override file.
 *
 * <p>Free of `vscode`: every effect (a program, a file, the clipboard, a setting) comes in through {@link PromptsPorts}, so a test runs the real decisions against a fake disk. The page
 * is `pages/prompts.ts`; the list of messages it may post and the real ports are `shell/modules/pages/promptsPage.ts`.</p>
 *
 * <p><b>The server stays the reader</b> (SPEC decision 4). The extension never reads a prompt file: after a write the host runs `--prompts-json` again and the page shows what the server
 * now uses. <b>Only the server's `editable: true` is editable</b>, and a message that names any other id is refused here, whatever the page showed.</p>
 */

export const PROMPTS_MODE = '--prompts-json';
export const COMMANDS_MODE = '--commands-json';

/** What a run of the server comes to: its exit code (`-1` when it did not run or did not finish) and what it printed. */
export interface RunResult {
  readonly code: number;
  readonly output: string;
}

/** A chat preset, as far as this page needs it. */
export interface PresetText {
  readonly id: string;
  readonly name: string;
  readonly text: string;
}

export interface PromptsPorts {
  /** The server as a program with an argument list and a timeout. Rejects with a sentence when there is no server to run. */
  run(args: readonly string[]): Promise<RunResult>;
  /** The chat's prompt presets, read where the chat reads them. */
  presets(): readonly PresetText[];
  /** The data directory of this window. */
  dataDir(): string;
  /** The atomic writer: the file is written beside and renamed over. */
  write(path: string, text: string): Promise<void>;
  /** Deletes a file; a file that is not there is not an error. */
  remove(path: string): Promise<void>;
  copy(text: string): Promise<void>;
  /** Opens the setting that holds the chat presets. */
  openSetting(): Promise<void>;
}

export type Message = Readonly<Record<string, unknown>>;
export type Send = (message: Message) => void;

/** What a person is told for exit 64: the server is older than the page. */
export const UPDATE_THE_SERVER = 'The installed server does not have this list yet: update the server.';
export const CHAT_REASON = 'A chat preset is edited in its setting, not on this page.';
export const SAVED_TEXT = 'Saved. The server now uses this text.';
export const RESTORED_TEXT = 'Restored. The server uses the shipped text again.';
/** What a Save is told when the server's answer named no override cap: nothing is written that the server might not read. */
export const NO_CAP = 'The server did not say how large an override it reads, so nothing was saved: update the server.';

/** The `long` mark's size when the server's answer has none; the server's own is `longBytes` of the object. */
const LONG_BYTES_DEFAULT = 3000;
const BYTES_PER_TOKEN = 4;
const BYTES_PER_KIB = 1024;

type Kind = 'prompt' | 'command' | 'chat';

interface Known {
  readonly editable: boolean;
  readonly reason: string;
  readonly text: string;
}

interface Mode {
  /** The server's object, or `undefined` when the mode failed. */
  readonly data?: Record<string, unknown>;
  /** The sentence of the failure, or empty. */
  readonly problem: string;
}

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);
const stringOf = (value: unknown): string => (typeof value === 'string' ? value : '');

/**
 * Where the override of a prompt id lives — or nothing, for an id that may not become a path. The id passes the EXISTING guard (`promptFile`: a slug, no reserved device name) part by part,
 * because the server has ids with a dot (`coder.codex`, the file `coder.codex.md`) that the guard alone would refuse; an empty part (`..`, a leading or a trailing dot) fails it.
 */
export function overridePath(dataDir: string, id: string): string | undefined {
  return id.split('.').every((part) => promptFile('.', part) !== undefined) ? `${promptsDir(dataDir)}/${id}.md` : undefined;
}

function problemOf(code: number, what: string): string {
  if (code === EX_UNKNOWN_MODE) {
    return UPDATE_THE_SERVER;
  }

  return code === -1 ? `The server did not answer when asked for the ${what}.` : `The server could not list the ${what}: it exited with ${code}.`;
}

/** The object of a mode's output when it holds the list the page needs, else `undefined`. */
function listed(output: string, key: string): Record<string, unknown> | undefined {
  try {
    const parsed: unknown = JSON.parse(output);

    return isObject(parsed) && Array.isArray(parsed[key]) ? parsed : undefined;
  } catch {
    return undefined;
  }
}

const messageOf = (error: unknown): string => (error instanceof Error ? error.message : String(error));

function modeOf(result: RunResult, key: string): Mode {
  if (result.code !== 0) {
    return { problem: problemOf(result.code, key) };
  }
  const data = listed(result.output, key);

  return data === undefined ? { problem: `The server answered with something that is not a list of the ${key}.` } : { data, problem: '' };
}

async function readMode(ports: PromptsPorts, mode: string, key: string): Promise<Mode> {
  try {
    return modeOf(await ports.run([mode]), key);
  } catch (error) {
    return { problem: messageOf(error) };
  }
}

/** A chat preset as a row of the page: the facet `chat`, read-only, sized the way the server sizes its own rows. */
export function chatRow(preset: PresetText, longBytes: number): Record<string, unknown> {
  const bytes = Buffer.byteLength(preset.text, 'utf8');

  return {
    id: `chat:${preset.id}`, facet: 'chat', title: preset.name, source: 'setting', editable: false, reason: CHAT_REASON,
    effective: preset.text, shipped: preset.text, effectiveBytes: bytes, shippedBytes: bytes,
    tokensEstimate: Math.ceil(bytes / BYTES_PER_TOKEN), long: bytes > longBytes,
  };
}

/**
 * The sentence for a text above the SERVER's override cap (`overrideCapBytes` of `--prompts-json`, its `RolePrompts.OverrideCapBytes`), naming the size and the cap; {@link NO_CAP} when the
 * answer named none; empty for a text within it. Checked BEFORE the file is written: a file over the cap is one the server does not read, so writing it would replace a working override with
 * one that is silently ignored.
 */
function capRefusal(text: string, capBytes: number | undefined): string {
  if (text.trim().length === 0) {
    return ''; // a Restore writes nothing
  }
  const bytes = Buffer.byteLength(text, 'utf8');

  return capBytes === undefined ? NO_CAP : sizeRefusal(bytes, capBytes);
}

function sizeRefusal(bytes: number, capBytes: number): string {
  return bytes > capBytes
    ? `The text is ${(bytes / BYTES_PER_KIB).toFixed(1)} KiB; the server reads an override of at most ${capBytes / BYTES_PER_KIB} KiB. Nothing was saved, and the text it uses now stays.`
    : '';
}

/** The cap the server stated in its answer: a whole number of bytes above zero, else not stated. */
function capOf(mode: Mode): number | undefined {
  const value: unknown = mode.data?.overrideCapBytes;

  return Number.isInteger(value) && Number(value) > 0 ? Number(value) : undefined;
}

const failureOf = (id: string, restore: boolean, error: unknown): string => `The override of ${id} could not be ${restore ? 'removed' : 'written'}: ${messageOf(error)}`;

function rowsOf(mode: Mode, key: string): readonly Record<string, unknown>[] {
  const list = mode.data?.[key];

  return Array.isArray(list) ? list.filter(isObject) : [];
}

/**
 * How one Save or Restore is answered: `send` is the page's own way, `verdict` is the `note` or the `refused` of THAT request, which carries back the `ref` the page put on it. Two requests may be
 * in flight at once and the page cannot tell their answers apart by the prompt id alone (two Saves of one prompt, or of two prompts, answered out of order), so the answer names its request.
 */
interface Answer {
  readonly send: Send;
  readonly verdict: Send;
}

function echoing(message: Message, send: Send): Answer {
  const ref = stringOf(message.ref);

  return { send, verdict: (answer) => { send(ref === '' ? answer : { ...answer, ref }); } };
}

export class PromptsHost {
  private known = new Map<string, Known>();

  /** The server's override cap from its last answer, or `undefined` when it named none. */
  private overrideCap: number | undefined;

  private readonly handlers: Readonly<Record<string, (message: Message, send: Send) => Promise<void>>>;

  constructor(private readonly ports: PromptsPorts) {
    this.handlers = {
      ready: (_message, send) => this.refresh(send),
      save: (message, send) => this.change(stringOf(message.id), stringOf(message.text), echoing(message, send)),
      restore: (message, send) => this.change(stringOf(message.id), '', echoing(message, send)),
      copy: (message) => this.copy(stringOf(message.kind), stringOf(message.id)),
      openSetting: () => this.ports.openSetting(),
    };
  }

  /** What the page definition gives the host: one message, and a way to answer. */
  async handle(message: Message, send: Send): Promise<void> {
    const handler = Object.hasOwn(this.handlers, String(message.type)) ? this.handlers[String(message.type)] : undefined;
    await handler?.(message, send);
  }

  /** Reads both modes, adds the chat presets, remembers what each row allows and tells the page. */
  private async refresh(send: Send): Promise<void> {
    const { prompts, commands, chat } = await this.read();
    send({
      type: 'data', prompts: prompts.data ?? null, commands: commands.data ?? null, chat,
      problems: { prompts: prompts.problem, commands: commands.problem },
    });
  }

  private async read(): Promise<{ prompts: Mode; commands: Mode; chat: readonly Record<string, unknown>[] }> {
    const [prompts, commands] = await Promise.all([readMode(this.ports, PROMPTS_MODE, 'prompts'), readMode(this.ports, COMMANDS_MODE, 'commands')]);
    const longBytes = typeof prompts.data?.longBytes === 'number' ? prompts.data.longBytes : LONG_BYTES_DEFAULT;
    const chat = this.ports.presets().map((preset) => chatRow(preset, longBytes));
    this.known = this.remember(rowsOf(prompts, 'prompts'), rowsOf(commands, 'commands'), chat);
    this.overrideCap = capOf(prompts);

    return { prompts, commands, chat };
  }

  private remember(prompts: readonly Record<string, unknown>[], commands: readonly Record<string, unknown>[], chat: readonly Record<string, unknown>[]): Map<string, Known> {
    const known = new Map<string, Known>();
    const add = (kind: Kind, rows: readonly Record<string, unknown>[], textKey: string): void => {
      for (const row of rows) {
        known.set(`${kind}:${stringOf(row.id)}`, { editable: row.editable === true, reason: stringOf(row.reason), text: stringOf(row[textKey]) });
      }
    };
    add('prompt', prompts, 'effective');
    add('command', commands, 'text');
    add('chat', chat, 'effective');

    return known;
  }

  /** Why this id may not be written with this text, or empty when it may. The server's `editable` decides; the id is a name before it is a path. */
  private async refusal(id: string, text: string): Promise<string> {
    if (overridePath(this.ports.dataDir(), id) === undefined) {
      return `"${id.slice(0, 40)}" is not a name a prompt file may have.`;
    }
    if (this.known.size === 0) {
      await this.read();
    }
    const refused = this.editRefusal(id);

    return refused === '' ? capRefusal(text, this.overrideCap) : refused;
  }

  /** Why the server's list does not let this id be written, or empty when it does. */
  private editRefusal(id: string): string {
    const entry = this.known.get(`prompt:${id}`);
    if (entry === undefined) {
      return `"${id.slice(0, 40)}" is not a prompt of the server.`;
    }

    return entry.editable ? '' : entry.reason;
  }

  /** A Save (text) or a Restore (no text; an empty text is the same): the file is written or deleted, then the server is asked again. */
  private async change(id: string, text: string, answer: Answer): Promise<void> {
    const refused = await this.refusal(id, text);
    if (refused !== '') {
      answer.verdict({ type: 'refused', id, text: refused });

      return;
    }
    const restore = text.trim().length === 0;
    const failure = await this.apply(id, text, restore);
    if (failure !== '') {
      answer.verdict({ type: 'refused', id, text: failure });

      return;
    }
    await this.refresh(answer.send);
    answer.verdict({ type: 'note', id, text: restore ? RESTORED_TEXT : SAVED_TEXT });
  }

  /** The file written or deleted; the sentence of the failure, or empty. */
  private async apply(id: string, text: string, restore: boolean): Promise<string> {
    try {
      const path = overridePath(this.ports.dataDir(), id) ?? '';
      await (restore ? this.ports.remove(path) : this.ports.write(path, text));

      return '';
    } catch (error) {
      return failureOf(id, restore, error);
    }
  }

  private async copy(kind: string, id: string): Promise<void> {
    const entry = this.known.get(`${kind}:${id}`);
    if (entry !== undefined) {
      await this.ports.copy(entry.text);
    }
  }
}
