/**
 * The contract of `creds_open_terminal` with a tmux session (epoch 4 E2, story s2 task t2 and story s3).
 *
 * <p>Read from the plan of the creds repository (`dew_flow_creds_for_devs` · the "open terminal attaches a session" plan, sections 5, 6 and 15) and from its tool
 * contract (`contract/mcp-tools-v1.json`), which the owner's decision of 2026-12-05 ("creds change first") asked for. It replaces the facts that the spike had to guess
 * (`attachTool`, `dropSignal`): a call with `session` opens a terminal whose process IS ssh (`tmux new-session -A -s <name>`, or
 * `tmux attach-session -t '=<name>'` with `attach-only`), so the tab closes when ssh ends and the editor reports ssh's exit code:
 * 0 = tmux detached or exited, 255 = the connection was lost, any other code = a failure (attach-only on a session that is not there ends with tmux's 1).</p>
 *
 * <p>A call may also say what a NEW session runs: `start` (creds plan section 16, owner decision 2026-12-06), a structured request `{program: "claude", resume?, folder?}` and never a command line. creds runs
 * `tmux new-session -A -s <name> [-c '<folder>'] -- claude [--resume <id>]`: a new session starts Claude Code, an existing one is only attached, and a host without `claude` on the PATH of its
 * login shell closes the tab with 127. It is accepted only with `create-or-attach`; a reconnect never starts anything.</p>
 *
 * <p>Nothing here starts a process or imports the editor, and it imports nothing (the client and the wire import it, so an import back would be a cycle).</p>
 */

/** The two ways to attach. `create-or-attach` is creds' default. */
export const SESSION_MODES = ['create-or-attach', 'attach-only'] as const;

export type SessionMode = (typeof SESSION_MODES)[number];

/** The arguments of `creds_open_terminal` that an older creds does not know. */
export const SESSION_ARGS = ['session', 'sessionMode', 'start'] as const;

/**
 * The versions of creds that know `session` and `start`: the extension and the `creds-mcp` binary ship on their own lines. These are the first RELEASES that hold the change (creds tags `extension-v1.28.0` and `mcp-v0.13.0`, 2026-12-12; checked
 * against the published source of those tags: `creds_open_terminal` takes `entry`, `session`, `sessionMode` and `start`, and answers `{opened, session, sessionMode, start, reused, terminal, window: {pid, remote}}`). The extensions 1.26.0 and 1.27.0 do not have it.
 */
export const CREDS_SESSION_SINCE = { extension: '1.28.0', mcp: '0.13.0' } as const;

/** The sentence of the "update creds" state: a creds that cannot open a saved tmux session. One sentence that names the cure. */
export const UPDATE_CREDS_SENTENCE =
  `Update creds: this CredsForDevs cannot open a saved tmux session. Install the CredsForDevs extension ${CREDS_SESSION_SINCE.extension} or newer (its creds-mcp ${CREDS_SESSION_SINCE.mcp} or newer), reload its window, and try again.`;

/** The sentence when the session was opened and Claude Code was not started: a creds that knows `session` and not `start` (its answer has no echo of the start). The terminal is open as a plain tmux session. */
export const UPDATE_CREDS_START_SENTENCE =
  `Update creds: this CredsForDevs opened the tmux session but did not start Claude Code in it, because it does not know the start request. Install the CredsForDevs extension ${CREDS_SESSION_SINCE.extension} or newer (its creds-mcp ${CREDS_SESSION_SINCE.mcp} or newer), reload its window, close that terminal and try again.`;

/** The name rule of creds: 1 to 64 letters, digits, `_` and `-`, never a leading `-` (no `.` and no `:`: tmux changes them). */
const NAME = /^\w[\w-]{0,63}$/u;

/** The longest `terminal` text that is believed: a title is an entry name plus a session, and a long text is not one. */
const TERMINAL_MAX = 300;

/**
 * What a new session runs: the one program `claude`, the id of a Claude session to resume, the folder to start in, and (creds 1.29.0 / creds-mcp 0.14.0) the name Claude shows (`--name`), the id a new
 * conversation gets (`--session-id`, never with `resume`) and `resumeIfSaved` (with `sessionId`: resume it when it was saved, else start it with that id). The shape of creds' `start` argument; a field
 * that was not sent is left out.
 */
export interface SessionStart {
  readonly program: 'claude';
  readonly resume?: string | undefined;
  readonly folder?: string | undefined;
  readonly name?: string | undefined;
  readonly sessionId?: string | undefined;
  readonly resumeIfSaved?: true | undefined;
  /** With `sessionId` (creds-mcp 0.15.0): a NEW conversation gets creds' fixed first message, so Claude Code saves it before anybody types. creds never gives it to a resumed one. */
  readonly greet?: true | undefined;
}

/** The fields of `start` that creds 1.29.0 / creds-mcp 0.14.0 added: a call sends them only when the creds MCP's `tools/list` declares all three. */
export const NAMED_START_FIELDS = ['name', 'sessionId', 'resumeIfSaved'] as const;

/** The field of `start` that creds-mcp 0.15.0 added: a create sends it only when the creds MCP's `tools/list` declares it (an older creds-mcp refuses it). */
export const GREET_FIELD = 'greet';

/** The versions of creds that know the named start and `creds_end_session` (tags `extension-v1.29.0` and `mcp-v0.14.0`, 2026-12-29). */
export const CREDS_NAMED_SINCE = { extension: '1.29.0', mcp: '0.14.0' } as const;

/** A version that the creds MCP names in its `initialize` answer and that may be shown: digits, dots and a short tail of a plain alphabet. Anything else is not shown. */
const SERVER_VERSION = /^\d{1,6}\.\d{1,6}\.\d{1,6}[0-9A-Za-z.+-]{0,24}$/u;

/** The `serverInfo.version` of an `initialize` result when it is a version that may be shown, else `undefined`. */
export function serverVersionOf(result: unknown): string | undefined {
  const version = memberOf(memberOf(result, 'serverInfo'), 'version');

  return typeof version === 'string' && SERVER_VERSION.test(version) ? version : undefined;
}

/** The member `key` of an object, or `undefined` for anything that is not an object. */
const memberOf = (value: unknown, key: string): unknown => (typeof value === 'object' && value !== null ? (value as Readonly<Record<string, unknown>>)[key] : undefined);

/** Whether `version` is at least the named start's creds-mcp (plain `x.y.z` compare; a tail after the third number is ignored). */
const reachesNamed = (version: string): boolean => {
  const [have, need] = [version, CREDS_NAMED_SINCE.mcp].map((one) => one.split(/[^0-9]/u).slice(0, 3).map(Number));

  return (have[0] - need[0] || have[1] - need[1] || have[2] - need[2]) >= 0;
};

/** What is said of the program by its version: which one runs, and what to do with it. "The named start" is the way coai gives a new session its own Claude session id and name. */
const programPart = (version: string | undefined): string => {
  if (version === undefined) {
    return `The creds-mcp program that coai runs did not say its version and does not have the named start. Install creds-mcp ${CREDS_NAMED_SINCE.mcp} or newer`;
  }
  if (reachesNamed(version)) {
    return `The creds-mcp program that coai runs says it is ${version}, but it does not have the named start. Check that the creds-mcp you updated is the one coai starts`;
  }

  return `The creds-mcp program that coai runs is ${version}, which is too old for the named start. Install creds-mcp ${CREDS_NAMED_SINCE.mcp} or newer`;
};

/** Why a session that opened with no Claude session id cannot be continued, and what to do NOW. It is said alone when the creds MCP gave no tool list in time (whether it has the named start is not known). */
export const NO_CLAUDE_ID_SENTENCE =
  'This session has no Claude session id, so coai cannot continue its conversation after /exit or a lost connection. ' +
  'Type one message in Claude now, before you leave Claude or reload this window: Claude Code saves a conversation only after its first message.';

/**
 * What is said when the creds MCP does not have the named start (`name`, `sessionId`, `resumeIfSaved`), in plain words and in the order the person acts: why the session has no Claude session id and what to do
 * NOW (one message, before leaving Claude or reloading), then which program to update (the CredsForDevs extension's own version does not matter: creds-mcp is a program of its own) and the reload (coai keeps its
 * creds child for the life of the window).
 */
export const updateCredsNamedSentence = (version: string | undefined, noClaudeId: boolean): string =>
  (noClaudeId ? `${NO_CLAUDE_ID_SENTENCE} ` : 'A new session does not get its own Claude session id and name from coai. ') +
  `That needs the "named start" of creds-mcp ${CREDS_NAMED_SINCE.mcp}. ${programPart(version)} ` +
  '(on Windows the creds-mcp.exe of CredsForDevs; in a WSL window also ~/.local/bin/creds-mcp). Updating the CredsForDevs extension alone does not update this program. ' +
  'Then reload this window.';

/** The arguments of one session call: texts, and the flat `start` object (assignable to the client's `CredsArgs`). */
export type SessionCallArgs = Readonly<Record<string, string | Readonly<Record<string, string | boolean>>>>;

/** The sentence when a reconnect (or any attach-only call) is given a start: it never starts anything. */
export const START_ATTACH_ONLY_SENTENCE = 'A start cannot be sent with attach-only: a reconnect never starts anything.';

/** The longest folder of a start, in characters (creds' limit). */
const FOLDER_MAX = 1024;

/** The sentence when the saved folder of a session cannot be sent: it names the characters that are allowed and quotes nothing of the folder. */
export const START_FOLDER_SENTENCE =
  `The saved folder of this session cannot be sent to creds. A folder is an absolute path on the host of 1 to ${FOLDER_MAX} characters, and it uses only letters, digits, spaces and these characters: / . _ - + @ . Change the folder in the saved entry.`;

/** The sentence when the program of a start is not claude. */
export const START_PROGRAM_SENTENCE = 'A start runs claude and nothing else.';

/** The sentence when the id to resume is not a Claude session id. */
export const START_RESUME_SENTENCE = 'A resume id is the id of a Claude session: 8-4-4-4-12 hexadecimal digits, like 123e4567-e89b-12d3-a456-426614174000.';

/** The folder rule of creds: an absolute path of letters, digits, a space and `/ . _ - + @`, 1 to 1024 characters. No `#`, quote, `$`, backtick, backslash or control character. */
const FOLDER = /^\/[A-Za-z0-9 ._+@/-]{0,1023}$/u;

/** The id of a Claude session, in either case. */
const RESUME_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/iu;

/** The arguments of one session call, or the sentence that says which field is wrong. Nothing is sent from here. */
export type SessionArgs =
  | { readonly kind: 'args'; readonly args: SessionCallArgs }
  | { readonly kind: 'refused'; readonly sentence: string };

/** A field of an object that is there only when it has a value (a field that was not sent is left out, never `undefined`). */
export const optional = (key: string, value: string | undefined): Readonly<Record<string, string>> => (value === undefined ? {} : { [key]: value });

/** `{resumeIfSaved: true}` when it is set, else nothing (creds echoes it only when it is true). */
const ifSaved = (start: SessionStart): { readonly resumeIfSaved?: true } => (start.resumeIfSaved === true ? { resumeIfSaved: true } : {});

/** `{greet: true}` when it is set, else nothing (creds echoes it only when it is true). */
const ifGreet = (start: SessionStart): { readonly greet?: true } => (start.greet === true ? { greet: true } : {});

/** The `start` as it goes on the wire and as the window must echo it: the program, the ids in lower case, the other fields as given, each only when it was given. */
const wireStart = (start: SessionStart): Readonly<Record<string, string | boolean>> => ({
  program: start.program, ...optional('resume', start.resume?.toLowerCase()), ...optional('folder', start.folder), ...optional('name', start.name),
  ...optional('sessionId', start.sessionId?.toLowerCase()), ...ifSaved(start), ...ifGreet(start),
});

/** The sentence when the new fields of a start do not fit together or fail their alphabets (coai builds them, so this is a guard, not a person's error). */
export const START_NAMED_SENTENCE = 'A start takes a session id (8-4-4-4-12 hexadecimal digits) or a resume id, not both; "resume if saved" and the first message need the session id; the name has 1 to 64 letters, digits, "_" and "-".';



/** The checks of a start, in order; the first that fails gives its sentence. A reconnect never starts anything, the program is the one word `claude`, the id and the folder have their alphabets. */
const START_CHECKS: readonly ((start: SessionStart, mode: SessionMode) => string | undefined)[] = [
  (_start, mode) => (mode === 'attach-only' ? START_ATTACH_ONLY_SENTENCE : undefined),
  (start) => ((start.program as string) === 'claude' ? undefined : START_PROGRAM_SENTENCE),
  (start) => (start.resume === undefined || RESUME_ID.test(start.resume) ? undefined : START_RESUME_SENTENCE),
  (start) => (start.folder === undefined || FOLDER.test(start.folder) ? undefined : START_FOLDER_SENTENCE),
  (start) => (start.name === undefined || NAME.test(start.name) ? undefined : START_NAMED_SENTENCE),
  (start) => (start.sessionId === undefined || (RESUME_ID.test(start.sessionId) && start.resume === undefined) ? undefined : START_NAMED_SENTENCE),
  (start) => (start.resumeIfSaved === undefined || start.sessionId !== undefined ? undefined : START_NAMED_SENTENCE),
  (start) => (start.greet === undefined || start.sessionId !== undefined ? undefined : START_NAMED_SENTENCE),
];

/** The sentence that refuses a start, or `undefined` when it may be sent. */
const startRefusal = (mode: SessionMode, start: SessionStart | undefined): string | undefined =>
  (start === undefined ? undefined : START_CHECKS.map((check) => check(start, mode)).find((sentence) => sentence !== undefined));

/** The `start` field of the arguments: there only when a start is sent. */
const startField = (start: SessionStart | undefined): Readonly<Record<string, Readonly<Record<string, string | boolean>>>> => (start === undefined ? {} : { start: wireStart(start) });

/** Builds the arguments: the entry id, the session name, the mode and the start when there is one, and nothing else. The name is checked against the rule of creds (a JavaScript `$` without the `m` flag matches only at the very end, so a final newline is refused; creds' own check is character by character for the same reason). */
export function sessionArgs(entry: string, session: string, mode: SessionMode, start?: SessionStart): SessionArgs {
  if (!NAME.test(session)) {
    return { kind: 'refused', sentence: 'A session name has 1 to 64 letters, digits, “_” and “-”, and it does not start with “-”.' };
  }
  const refusal = startRefusal(mode, start);

  return refusal === undefined ? { kind: 'args', args: { entry, session, sessionMode: mode, ...startField(start) } } : { kind: 'refused', sentence: refusal };
}

/** What a session call that creds accepted tells: the process started, which tab, which window. */
export interface OpenedSession {
  readonly kind: 'opened';
  /** The last part of the tab's title (`<entry> [<session>]`); the editor's terminal is matched with it ({@link terminalMatches}). */
  readonly terminal: string;
  /** True when creds showed a tab that was already open and opened nothing. */
  readonly reused: boolean;
  readonly window: { readonly pid: number; readonly remote: string };
  /** True when the create asked for creds' first message and the window was too old to send it: Claude Code saves the conversation only after the person types one. */
  readonly greetSkipped?: true;
}

/** How the answer of a session call is read. */
export type OpenAnswer =
  | OpenedSession
  /** The answer has no echo of the session: an older creds opened a plain shell, so no tmux session is attached. */
  | { readonly kind: 'old-creds'; readonly sentence: string }
  /** The answer echoes the session and is wrong in a field, or it is no answer of this tool. */
  | { readonly kind: 'unreadable'; readonly sentence: string };

const UNREADABLE = 'creds answered the session call in a shape that coai cannot read, so it does not say that a session is attached. Update the CredsForDevs extension and coai.';

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

/** A control character anywhere in a text (the `\p{Cc}` class). */
const hasControl = (text: string): boolean => /\p{Cc}/u.test(text);

const isTerminal = (value: unknown): value is string => typeof value === 'string' && value !== '' && value.length <= TERMINAL_MAX && !hasControl(value);

const isPid = (value: unknown): value is number => typeof value === 'number' && Number.isInteger(value) && value >= 0;

const isWindow = (value: unknown): value is { readonly pid: number; readonly remote: string } => isObject(value) && isPid(value.pid) && typeof value.remote === 'string';

/** The answer that echoes the session and the mode that were sent, and says that the process started. */
const isEchoOf = (answer: Record<string, unknown>, asked: Asked): boolean =>
  answer.opened === true && answer.session === asked.session && answer.sessionMode === asked.sessionMode;

/** The rest of the answer: a flag, one line of text, and a window. */
const hasShape = (answer: Record<string, unknown>): answer is ShapedAnswer =>
  typeof answer.reused === 'boolean' && isTerminal(answer.terminal) && isWindow(answer.window);

/** What a session call asked: the session, the mode, and the start when one was sent. */
export interface Asked {
  readonly session: string;
  readonly sessionMode: SessionMode;
  readonly start?: SessionStart | undefined;
}

/** How the answer's `start` stands against the one that was sent: the same, absent (a window that does not know it), or different. */
type StartEcho = 'same' | 'no-greet' | 'absent' | 'different';

/** The keys of an object, in one order, as one text: two objects with the same fields give the same text. */
const namesOf = (value: object): string => Object.keys(value).sort((left, right) => left.localeCompare(right)).join();

/** Whether an echoed start is the sent one: an object with exactly the fields that were sent and the same texts. */
const sameStart = (echoed: Record<string, unknown>, sent: Readonly<Record<string, string | boolean>>): boolean =>
  namesOf(echoed) === namesOf(sent) && Object.entries(sent).every(([key, value]) => echoed[key] === value);

function startEcho(answer: Record<string, unknown>, sent: SessionStart | undefined): StartEcho {
  if (sent === undefined) {
    return 'same';
  }
  const echoed = answer.start;
  if (!isObject(echoed)) {
    return 'absent';
  }

  return sameStart(echoed, wireStart(sent)) ? 'same' : greetDropped(echoed, sent);
}

/**
 * The echo of a start that asked for `greet` and came back without it, and otherwise the same: creds-mcp 0.15.0 asked a window older than `greet` once more without it (the window refused the
 * field before any dialog), so the session opened and Claude got no first message. Anything else is `different`.
 */
const greetDropped = (echoed: Record<string, unknown>, sent: SessionStart): StartEcho =>
  (sent.greet === true && sameStart(echoed, wireStart({ ...sent, greet: undefined })) ? 'no-greet' : 'different');

/**
 * Reads the answer of `creds_open_terminal` for a call that sent `asked`. Strictly: `opened` is `true`, the echo of the session and the mode is the one that was sent, `reused` is
 * a flag, `terminal` is one line of text, `window` has a whole `pid` and a text `remote`, and a `start` that was sent comes back exactly as it was sent. A field that coai does not know is ignored (a later creds may add one).
 * An OBJECT with no echo of the session is an OLD creds ("update creds"), never a success: an older creds-mcp ignores `session` and answers `{opened: true}` after it opened a plain shell. An answer with no echo of a
 * start that was sent is an older window too: the session is open and Claude Code was not started in it. A body that is not an object is no answer of this tool.
 */
export function readOpenAnswer(body: unknown, asked: Asked): OpenAnswer {
  if (!isObject(body)) {
    return { kind: 'unreadable', sentence: UNREADABLE };
  }

  return typeof body.session === 'string' ? readEchoed(body, asked) : { kind: 'old-creds', sentence: UPDATE_CREDS_SENTENCE };
}

/** An answer that has the echo of the session and the mode, and the whole shape. */
type ShapedAnswer = Record<string, unknown> & { readonly reused: boolean; readonly terminal: string; readonly window: { readonly pid: number; readonly remote: string } };

function readEchoed(answer: Record<string, unknown>, asked: Asked): OpenAnswer {
  if (!(isEchoOf(answer, asked) && hasShape(answer))) {
    return { kind: 'unreadable', sentence: UNREADABLE };
  }

  return openedWith(answer, startEcho(answer, asked.start));
}

/** The answer that has the whole shape, judged by how its `start` stands: the same (opened), absent (a window that did not start Claude), or different (unreadable). */
function openedWith(answer: ShapedAnswer, echo: StartEcho): OpenAnswer {
  if (echo === 'absent') {
    return { kind: 'old-creds', sentence: UPDATE_CREDS_START_SENTENCE };
  }

  return echo === 'different'
    ? { kind: 'unreadable', sentence: UNREADABLE }
    : { kind: 'opened', terminal: answer.terminal, reused: answer.reused, window: { pid: answer.window.pid, remote: answer.window.remote }, ...(echo === 'no-greet' ? { greetSkipped: true as const } : {}) };
}

/** The starts of the two sentences of an old window: one that opened a plain shell (it ignores `session`) and one that attached the tmux session without `start`. */
const OLD_WINDOW_STARTS = ['A terminal opened, but it is a plain shell', 'A terminal opened and attached the tmux session, but that window', 'Nothing was opened: that window\'s CredsForDevs is older than the start fields'] as const;

/**
 * Whether the error of a refusal is the one that a NEW `creds-mcp` gives when the window it reached is older than the argument (creds plan section 6.5): a terminal opened, but it is a
 * plain shell. It is the "update creds" state too; the person is shown creds' own words. Only the start of the sentence is read, so a rewording of its end changes nothing.
 */
export const isOldWindowRefusal = (error: string): boolean => OLD_WINDOW_STARTS.some((start) => error.startsWith(start));

/** The part of a terminal's title that creds puts before the folder and the entry. */
export const TITLE_PREFIX = 'Creds SSH: ';

/**
 * The part of a terminal's title that coai puts before the target and the session of a LOCAL session (issue #1167): `coai local: <target> [<session>]`. The `terminal` of a local session is the WHOLE
 * title, prefix included, so a local title is matched by equality only: it is never a creds title (`Creds SSH: `) and a creds `terminal` never matches it.
 */
export const LOCAL_TITLE_PREFIX = 'coai local: ';

/**
 * Whether the editor's terminal named `name` is the one that the answer called `terminal`: creds titles it `Creds SSH: <folder> / <entry> [<session>]`, or
 * `Creds SSH: <entry> [<session>]` with no folder, and the answer holds the last part. The part is matched whole (after the prefix or after a ` / `), so an entry whose name only
 * ends like the answer is not taken.
 */
export function terminalMatches(name: string, terminal: string): boolean {
  return terminal.startsWith(LOCAL_TITLE_PREFIX) ? name === terminal : credsTitleMatches(name, terminal);
}

/** The match of a creds title: see {@link terminalMatches}. */
function credsTitleMatches(name: string, terminal: string): boolean {
  if (terminal === '' || !name.startsWith(TITLE_PREFIX)) {
    return false;
  }

  return name === `${TITLE_PREFIX}${terminal}` || name.endsWith(` / ${terminal}`);
}

/**
 * What a terminal title can be told apart by: the `terminal` text of the session (`<entry> [<session>]`, which names the entry by its NAME, never its id), the host entry, and the folder that
 * creds LISTS for it. That folder is not always the one in the title: the title has the name of the entry's direct parent folder, and `creds_list` gives the folder that gave the entry its
 * switches (it may be a folder higher up), or `''` at the root and when the agent may not view it. So an equal folder is evidence FOR a host entry, and a different one is no proof against it.
 */
export interface TitleIdentity {
  readonly terminal: string;
  /** `''` for none or not viewable; `undefined` when the host entry is not known. */
  readonly folder: string | undefined;
  /** `undefined` when the session has no host entry. */
  readonly hostEntryId: string | undefined;
}

/** A host entry that creds lists: what else may own a title. */
export interface TitleHost {
  readonly id: string;
  readonly name: string;
  readonly folder: string;
}

/** The part of a title between the prefix and the entry: the folder that creds shows, `''` when there is none. The title is known to be one of `terminal`. */
const folderPartOf = (name: string, terminal: string): string => (name === `${TITLE_PREFIX}${terminal}` || terminal.startsWith(LOCAL_TITLE_PREFIX) ? '' : name.slice(TITLE_PREFIX.length, name.length - ` / ${terminal}`.length));

/** One that may own a title: a candidate, or (`candidate` is `undefined`) a host entry that creds lists and no candidate stands for. */
interface Claim<T> {
  readonly candidate: T | undefined;
  readonly terminal: string;
  readonly folder: string | undefined;
}

/** The claims of the candidates whose terminal text the title has. */
const claimsOf = <T extends TitleIdentity>(name: string, candidates: readonly T[]): readonly (Claim<T> & { readonly candidate: T })[] =>
  candidates.filter((one) => terminalMatches(name, one.terminal)).map((one) => ({ candidate: one, terminal: one.terminal, folder: one.folder }));

/** The claims of the host entries that can own the title too: a session of the title's name on them has a terminal text that fits. A host entry of a candidate that fits is that candidate. */
function rivalsOf(name: string, hosts: readonly TitleHost[], fitting: ReadonlySet<string | undefined>): readonly Claim<never>[] {
  const session = name.slice(name.lastIndexOf(' ['));

  return hosts.filter((host) => !fitting.has(host.id) && terminalMatches(name, `${host.name}${session}`)).map((host) => ({ candidate: undefined, terminal: `${host.name}${session}`, folder: host.folder }));
}

/** The claims with the longest terminal text: an entry named like the end of another's does not own the other's terminal. */
function longestOf<T>(claims: readonly Claim<T>[]): readonly Claim<T>[] {
  const longest = Math.max(0, ...claims.map((one) => one.terminal.length));

  return claims.filter((one) => one.terminal.length === longest);
}

/**
 * The one of `candidates` that the title of an open terminal names, or `undefined`. Two host entries that share a name and have a session of the same name have the same terminal text, so a title
 * alone does not tell them apart (re-review SESSIONS-4). `hosts` is every host entry that creds lists: a caller that knows only SOME sessions (the tracked ones, the ones not saved yet) must not take
 * the terminal of another host entry for its own because it is the only one it knows. A title that only one can own is that one's, whatever its folder says. With several, the one whose listed folder
 * EQUALS the title's is the match, when it is the only one and the folder of none is unknown. Known limit: of two host entries of one name, one may be listed under a folder higher up while its own
 * folder has the same name as the other's; creds lists nothing that tells this, and refusing every pair of equal names would take the reconnect from everybody who has one. What cannot be
 * resolved is no match: a row that is "not known" is honest, and a row that is wrongly "open" is not.
 */
export function uniqueTitleMatch<T extends TitleIdentity>(name: string, candidates: readonly T[], hosts: readonly TitleHost[]): T | undefined {
  const own = claimsOf(name, candidates);
  if (own.length === 0) {
    return undefined;
  }
  const all = [...own, ...rivalsOf(name, hosts, new Set(own.map((one) => one.candidate.hostEntryId)))];
  const claims = longestOf<T>(all);

  return claims.length === 1 ? (sharesTitle(name, claims[0], all) ? undefined : claims[0].candidate) : ownerByFolder(claims, folderPartOf(name, claims[0].terminal));
}

/** Whether the claim fits the title by its own listed folder (a folder that is not known fits nothing). */
const fitsFolder = <T>(name: string, claim: Claim<T>): boolean => claim.folder !== undefined && claim.folder === folderPartOf(name, claim.terminal);

/**
 * Whether a SHORTER claim than the longest one fits the title by its listed folder: a root entry named `ops / prod` and the entry `prod` in the folder `ops` have the same title, so the title
 * does not say which one it is, and the longer name does not win by being longer (whatever its own listed folder says: that is no proof against it, and none for it). A shorter claim whose folder is not known or does not fit is no rival (an entry named like the end of another's).
 */
const sharesTitle = <T>(name: string, longest: Claim<T>, all: readonly Claim<T>[]): boolean => all.some((one) => one !== longest && fitsFolder(name, one));

/** The only claim whose folder is `part`; nobody when the folder of any claim is not known (it could be `part` too). */
function ownerByFolder<T>(claims: readonly Claim<T>[], part: string): T | undefined {
  const owners = claims.some((one) => one.folder === undefined) ? [] : claims.filter((one) => one.folder === part);

  return owners.length === 1 ? owners[0].candidate : undefined;
}
