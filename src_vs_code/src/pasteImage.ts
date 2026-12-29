import { NOT_SUPPORTED, type ClipboardAnswer } from './clipboardImage';
import type { CredsOutcome } from './credsMcpWire';
import { LOCAL_TITLE_PREFIX, TITLE_PREFIX, uniqueTitleMatch, type TitleHost } from './credsSessionContract';
import { PUT_IMAGE_TOOL } from './credsSpikeFacts';
import type { SessionImage } from './imageFormat';
import { isImagePath } from './imageStore';
import type { CredsPort } from './sessionCommands';
import { isLocalId, parseLocalId } from './sessionLocalId';
import type { SavedRecord } from './sessionRecords';
import type { HostAddress, TitledSession } from './sessionsController';
import { localLabel, localTitle, openableHere, startedLocal, type LocalHere } from './sessionsLocal';

/**
 * Paste an image into the Claude session of the active terminal (issue #1187): the clipboard's image is stored where the session runs, and its path goes into Claude's input. Enter is never sent.
 *
 * <p><b>The right session or nothing.</b> The terminal must name exactly one saved session by its title, AND the process it was started with must be that session's: `ssh` to the host entry's address as
 * creds lists it NOW with tmux on exactly that session, or `wsl.exe`/`tmux` with the words this coai starts it with. A renamed tab, a plain shell under a session's title, and an old tab of a host entry that was edited
 * since are refused before the clipboard is read. The path goes to the same terminal object, if it is still open.</p>
 *
 * <p><b>Nothing of the image is said.</b> Every refusal is a fixed sentence of coai; the words of creds, WSL or PowerShell may hold a host or a path and are not repeated.</p>
 *
 * <p>No `vscode` here: every effect is a port.</p>
 */

/** The editor's terminal, as far as this module reads it. `creationOptions` is what the terminal was started with, by any extension. */
export interface PasteTerminal {
  readonly name: string;
  readonly creationOptions: { readonly shellPath?: unknown; readonly shellArgs?: unknown };
  readonly sendText: (text: string, shouldExecute: boolean) => void;
  readonly show: () => void;
}

/** What creds lists: read again for each press. */
export interface CredsSide {
  /** Reads the list again; `false` when creds could not be read. */
  readonly read: () => Promise<boolean>;
  readonly sessions: () => readonly TitledSession[];
  readonly hosts: () => readonly TitleHost[];
  readonly addressOf: (hostEntryId: string) => HostAddress | undefined;
  readonly takesImages: () => Promise<'yes' | 'no' | 'unknown'>;
  readonly port: CredsPort;
}

export interface PasteDeps {
  readonly active: () => PasteTerminal | undefined;
  readonly isOpen: (terminal: PasteTerminal) => boolean;
  readonly here: LocalHere;
  readonly records: () => readonly SavedRecord[];
  readonly local: CredsPort;
  readonly creds: CredsSide;
  readonly clipboard: () => Promise<ClipboardAnswer>;
}

export const NO_TERMINAL = 'No terminal is active. Open the terminal of a saved session, then press the button again.';
export const NOT_A_SESSION = 'This terminal is not a saved session of coai, so nothing was pasted. Open the session from the Saved sessions view. A Claude Code that runs on this computer takes an image with its own paste key.';
export const NOT_MATCHED = 'coai cannot say for certain which saved session this terminal shows, so nothing was sent. Close it and attach the session again from the Saved sessions view.';
export const CREDS_UNREAD = 'creds could not be read, so coai cannot check which server this terminal is on. Nothing was sent. Open the CredsForDevs window, unlock the vault, and try again.';
export const CREDS_TOO_OLD = 'The installed creds cannot take an image for a server yet, so nothing was read or sent. A newer CredsForDevs is needed for this.';
export const NOT_STORED = 'The image was not stored on the machine of this session, so nothing was pasted.';
export const BAD_ANSWER = 'The answer about the stored image does not fit what was sent, so nothing was pasted.';
export const TERMINAL_CHANGED = 'Another terminal became active before the clipboard was read, so nothing was sent. Press the button again in the terminal of the session.';
export const TERMINAL_GONE = 'The terminal was closed while the image was sent, so nothing was pasted.';

/** The session of the terminal and the road to it. */
interface Matched {
  readonly port: CredsPort;
  readonly hostEntryId: string;
  readonly session: string;
  /** Where a creds session runs: creds must write there and its answer must name it. A local session has none. */
  readonly address?: HostAddress | undefined;
}

const PROGRAM = /(?:^|[\\/])ssh(?:\.exe)?$/iu;

/** The remote command of creds for exactly this tmux session: an attach, or a new session, alone or with creds' start (a folder, then the program). */
function opensSession(command: unknown, session: string): boolean {
  const start = `tmux new-session -A -s ${session}`;

  return [`tmux attach-session -t '=${session}'`, start].includes(String(command)) || [` -c '/`, ' -- '].some((next) => String(command).startsWith(`${start}${next}`));
}

/** The words creds puts before the destination: the flags alone, and the flags with a value. An option can send ssh elsewhere (`-o HostName=`, `-F`, `-l`, `-p2222`), so any other word is refused; so is a jump host (`-J`): creds does not list it, and the same
 * address behind another jump host is another server. */
const ALONE: ReadonlySet<unknown> = new Set(['-t', '-A']);
const WITH_VALUE: ReadonlySet<unknown> = new Set(['-i', '-p', '-L', '-R', '-o']);
const PLAIN_OPTION = /^(?:StrictHostKeyChecking|UserKnownHostsFile|BatchMode|NumberOfPasswordPrompts|ConnectTimeout|ServerAliveInterval|ServerAliveCountMax)=/u;

/** How many words the option at the start of `words` takes; 0 for one that is not creds'. */
const taken = ([flag, value]: readonly unknown[]): number => (ALONE.has(flag) ? 1 : Number(isPair(flag, value)) * 2);

/** Whether every word before the destination is one that creds writes there. */
function onlyCredsWords(words: readonly unknown[]): boolean {
  const count = taken(words);

  return words.length === 0 || (count > 0 && onlyCredsWords(words.slice(count)));
}

/** The ports that the words before the destination name. */
const portsOf = (words: readonly unknown[]): readonly unknown[] => words.flatMap((word, at) => (word === '-p' ? [words[at + 1]] : []));

const isPair = (flag: unknown, value: unknown): boolean => WITH_VALUE.has(flag) && typeof value === 'string' && (flag !== '-o' || PLAIN_OPTION.test(value));

/** Whether the port words are the entry's: none for the default port, else exactly one with it. */
const fitsPort = (ports: readonly unknown[], port: number): boolean => ports.join() === (port === 22 ? '' : String(port));

/** Whether `run` is creds' own ssh to `address` with tmux on `session`: `ssh … [-p port] … -- user@host '<tmux command>'`. */
export function startedSsh(run: PasteTerminal['creationOptions'], address: HostAddress, session: string): boolean {
  const words: readonly unknown[] = Array.isArray(run.shellArgs) ? run.shellArgs : [];
  const [dash, destination, command] = words.slice(-3);

  return [
    PROGRAM.test(String(run.shellPath)),
    dash === '--',
    destination === address.destination,
    opensSession(command, session),
    onlyCredsWords(words.slice(0, -3)),
    fitsPort(portsOf(words.slice(0, -3)), address.port),
  ].every(Boolean);
}

/** The local session of the terminal: the one record that this window can open, whose title and start words are the terminal's; else the refusal. */
function localMatch(terminal: PasteTerminal, deps: PasteDeps): Matched | string {
  const found = deps.records().filter((one) => titleOf(one, deps.here) === terminal.name && startedLocal(terminal.creationOptions, one.hostEntryId, one.sessionName, deps.here));

  return found.length === 1 ? { port: deps.local, hostEntryId: found[0].hostEntryId, session: found[0].sessionName } : NOT_MATCHED;
}

/** The title of a record's local terminal, or `undefined` for a record of creds or of another machine. */
function titleOf(record: SavedRecord, here: LocalHere): string | undefined {
  const target = isLocalId(record.hostEntryId) && openableHere(record.hostEntryId, here) ? parseLocalId(record.hostEntryId) : undefined;

  return target === undefined ? undefined : localTitle(localLabel(target, here), record.sessionName);
}

/** The creds session of the terminal, against the list as creds gives it now, on a creds that takes an image; else the refusal. */
async function credsMatch(terminal: PasteTerminal, creds: CredsSide): Promise<Matched | string> {
  if (!await creds.read()) {
    return CREDS_UNREAD;
  }
  const matched = checkedSsh(terminal, creds);

  return matched === undefined ? NOT_MATCHED : TAKES[await creds.takesImages()] ?? matched;
}

/** The one saved session that the title names, when the terminal's own ssh goes to its host entry and its tmux session. */
function checkedSsh(terminal: PasteTerminal, creds: CredsSide): Matched | undefined {
  const found = uniqueTitleMatch(terminal.name, creds.sessions(), creds.hosts());
  const hostEntryId = found?.hostEntryId;

  return found === undefined || hostEntryId === undefined ? undefined : sshMatch(terminal, { hostEntryId, session: found.session, port: creds.port }, creds.addressOf(hostEntryId));
}

/** The session with the address of its host entry, when the terminal's own ssh goes there. */
const sshMatch = (terminal: PasteTerminal, found: Matched, address: HostAddress | undefined): Matched | undefined =>
  (address !== undefined && startedSsh(terminal.creationOptions, address, found.session) ? { ...found, address } : undefined);

/** Why an image cannot go through this creds; nothing when it can. */
const TAKES: Readonly<Record<'yes' | 'no' | 'unknown', string | undefined>> = { yes: undefined, no: CREDS_TOO_OLD, unknown: CREDS_UNREAD };

/** The saved session of the terminal, or the refusal. */
function sessionOf(terminal: PasteTerminal, deps: PasteDeps): Promise<Matched | string> | Matched | string {
  if (terminal.name.startsWith(LOCAL_TITLE_PREFIX)) {
    return localMatch(terminal, deps);
  }

  return terminal.name.startsWith(TITLE_PREFIX) ? credsMatch(terminal, deps.creds) : NOT_A_SESSION;
}

/** The path of the stored image, or `undefined` when the answer is not about this image, this session and this server. */
function pathOf(outcome: Extract<CredsOutcome, { readonly kind: 'ok' }>, matched: Matched, image: SessionImage): string | undefined {
  const body = Object(outcome.body) as Readonly<Record<string, unknown>>;
  const expected = { stored: true, bytes: image.bytes.length, session: matched.session, ...matched.address };
  const fits = Object.entries(expected).every(([key, value]) => body[key] === value);

  return fits && isImagePath(body.path, image.format) ? body.path : undefined;
}

/** A path as a paste: Claude Code turns a pasted image path into an image, and leaves a typed one as text. No Enter is in it. */
export const asPaste = (path: string): string => `\u001b[200~${path}\u001b[201~`;

async function store(matched: Matched, image: SessionImage): Promise<{ readonly path: string } | string> {
  const outcome = await matched.port.call(PUT_IMAGE_TOOL, { entry: matched.hostEntryId, session: matched.session, ...matched.address, format: image.format, data: image.bytes.toString('base64') }).result;
  if (outcome.kind !== 'ok') {
    return NOT_STORED;
  }
  const path = pathOf(outcome, matched, image);

  return path === undefined ? BAD_ANSWER : { path };
}

/**
 * Reads the clipboard and stores its image. Not when the person went to another terminal while creds was read (what they copied since is for that one), and not for a terminal that was closed meanwhile
 * (nothing is left behind for it).
 */
async function storeClipboard(terminal: PasteTerminal, matched: Matched, deps: PasteDeps): Promise<{ readonly path: string } | string> {
  if (deps.active() !== terminal) {
    return TERMINAL_CHANGED;
  }
  const clipboard = await deps.clipboard();
  if (clipboard.kind === 'none') {
    return clipboard.sentence;
  }

  return deps.isOpen(terminal) ? store(matched, clipboard.image) : TERMINAL_GONE;
}

/** Stores the image and pastes its path into the same terminal; the sentence when it did not. */
async function deliver(terminal: PasteTerminal, matched: Matched, deps: PasteDeps): Promise<string | undefined> {
  const stored = await storeClipboard(terminal, matched, deps);
  if (typeof stored === 'string') {
    return stored;
  }
  if (!deps.isOpen(terminal)) {
    return TERMINAL_GONE;
  }
  terminal.sendText(asPaste(stored.path), false);
  if (deps.active() === terminal) {
    terminal.show(); // the focus goes back from the title bar; never away from a terminal the person went to meanwhile
  }

  return undefined;
}

/** The whole road of one press: `undefined` when the path was pasted, else the one sentence that says why not. */
export async function pasteImageInto(deps: PasteDeps): Promise<string | undefined> {
  if (deps.here.window.kind === 'unix') {
    return NOT_SUPPORTED;
  }
  const terminal = deps.active();
  if (terminal === undefined) {
    return NO_TERMINAL;
  }
  const matched = await sessionOf(terminal, deps);

  return typeof matched === 'string' ? matched : deliver(terminal, matched, deps);
}
