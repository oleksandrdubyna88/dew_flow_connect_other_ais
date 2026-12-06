/**
 * The contract of `creds_open_terminal` with a tmux session (epoch 4 E2, story s2 task t2 and story s3).
 *
 * <p>Read from the plan of the creds repository (`dew_flow_creds_for_devs` · `todo/PLAN_open_terminal_attaches_a_session.md`, sections 5, 6 and 15) and from its tool
 * contract (`contract/mcp-tools-v1.json`), which the owner's decision of 2026-12-05 ("creds change first") asked for. It replaces the facts that the spike had to guess
 * (`attachTool`, `dropSignal`): a call with `session` opens a terminal whose process IS ssh (`tmux new-session -A -s <name>`, or
 * `tmux attach-session -t '=<name>'` with `attach-only`), so the tab closes when ssh ends and the editor reports ssh's exit code:
 * 0 = tmux detached or exited, 255 = the connection was lost, any other code = a failure (attach-only on a session that is not there ends with tmux's 1).</p>
 *
 * <p>Nothing here starts a process or imports the editor, and it imports nothing (the client and the wire import it, so an import back would be a cycle).</p>
 */

/** The two ways to attach. `create-or-attach` is creds' default. */
export const SESSION_MODES = ['create-or-attach', 'attach-only'] as const;

export type SessionMode = (typeof SESSION_MODES)[number];

/** The arguments of `creds_open_terminal` that an older creds does not know. */
export const SESSION_ARGS = ['session', 'sessionMode'] as const;

/**
 * The versions of creds that know `session`: the extension and the `creds-mcp` binary ship on their own lines. These are the versions that release-please is expected to cut for the feature
 * (creds plan section 13: extension 1.26.0, mcp 0.13.0); they are not released at the time of writing, so a reader confirms them against the first release that holds the change.
 */
export const CREDS_SESSION_SINCE = { extension: '1.26.0', mcp: '0.13.0' } as const;

/** The sentence of the "update creds" state: a creds that cannot open a saved tmux session. One sentence that names the cure. */
export const UPDATE_CREDS_SENTENCE =
  `Update creds: this CredsForDevs cannot open a saved tmux session. Install the CredsForDevs extension ${CREDS_SESSION_SINCE.extension} or newer (its creds-mcp ${CREDS_SESSION_SINCE.mcp} or newer), reload its window, and try again.`;

/** The name rule of creds: 1 to 64 letters, digits, `_` and `-`, never a leading `-` (no `.` and no `:`: tmux changes them). */
const NAME = /^[A-Za-z0-9_][A-Za-z0-9_-]{0,63}$/u;

/** The longest `terminal` text that is believed: a title is an entry name plus a session, and a long text is not one. */
const TERMINAL_MAX = 300;

/** The arguments of one session call: texts only (assignable to the client's `CredsArgs`). */
export type SessionCallArgs = Readonly<Record<string, string>>;

/** The arguments of one session call, or the sentence that says which field is wrong. Nothing is sent from here. */
export type SessionArgs =
  | { readonly kind: 'args'; readonly args: SessionCallArgs }
  | { readonly kind: 'refused'; readonly sentence: string };

/** Builds the arguments: the entry id, the session name and the mode, and nothing else. The name is checked against the rule of creds (a JavaScript `$` without the `m` flag matches only at the very end, so a final newline is refused; creds' own check is character by character for the same reason). */
export function sessionArgs(entry: string, session: string, mode: SessionMode): SessionArgs {
  if (!NAME.test(session)) {
    return { kind: 'refused', sentence: 'A session name has 1 to 64 letters, digits, “_” and “-”, and it does not start with “-”.' };
  }

  return { kind: 'args', args: { entry, session, sessionMode: mode } };
}

/** What a session call that creds accepted tells: the process started, which tab, which window. */
export interface OpenedSession {
  readonly kind: 'opened';
  /** The last part of the tab's title (`<entry> [<session>]`); the editor's terminal is matched with it ({@link terminalMatches}). */
  readonly terminal: string;
  /** True when creds showed a tab that was already open and opened nothing. */
  readonly reused: boolean;
  readonly window: { readonly pid: number; readonly remote: string };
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
const isEchoOf = (answer: Record<string, unknown>, asked: { readonly session: string; readonly sessionMode: SessionMode }): boolean =>
  answer.opened === true && answer.session === asked.session && answer.sessionMode === asked.sessionMode;

/** The rest of the answer: a flag, one line of text, and a window. */
const hasShape = (answer: Record<string, unknown>): answer is Record<string, unknown> & { readonly reused: boolean; readonly terminal: string; readonly window: { readonly pid: number; readonly remote: string } } =>
  typeof answer.reused === 'boolean' && isTerminal(answer.terminal) && isWindow(answer.window);

/**
 * Reads the answer of `creds_open_terminal` for a call that sent `asked`. Strictly: `opened` is `true`, the echo of the session and the mode is the one that was sent, `reused` is
 * a flag, `terminal` is one line of text, `window` has a whole `pid` and a text `remote`. A field that coai does not know is ignored (a later creds may add one).
 * An OBJECT with no echo of the session is an OLD creds ("update creds"), never a success: an older creds-mcp ignores `session` and answers `{opened: true}` after it opened a plain shell.
 * A body that is not an object is no answer of this tool.
 */
export function readOpenAnswer(body: unknown, asked: { readonly session: string; readonly sessionMode: SessionMode }): OpenAnswer {
  if (!isObject(body)) {
    return { kind: 'unreadable', sentence: UNREADABLE };
  }

  return typeof body.session === 'string' ? readEchoed(body, asked) : { kind: 'old-creds', sentence: UPDATE_CREDS_SENTENCE };
}

function readEchoed(answer: Record<string, unknown>, asked: { readonly session: string; readonly sessionMode: SessionMode }): OpenAnswer {
  return isEchoOf(answer, asked) && hasShape(answer)
    ? { kind: 'opened', terminal: answer.terminal, reused: answer.reused, window: { pid: answer.window.pid, remote: answer.window.remote } }
    : { kind: 'unreadable', sentence: UNREADABLE };
}

/**
 * Whether the error of a refusal is the one that a NEW `creds-mcp` gives when the window it reached is older than the argument (creds plan section 6.5): a terminal opened, but it is a
 * plain shell. It is the "update creds" state too; the person is shown creds' own words. Only the start of the sentence is read, so a rewording of its end changes nothing.
 */
export const isOldWindowRefusal = (error: string): boolean => error.startsWith('A terminal opened, but it is a plain shell');

/** The part of a terminal's title that creds puts before the folder and the entry. */
const TITLE_PREFIX = 'Creds SSH: ';

/**
 * Whether the editor's terminal named `name` is the one that the answer called `terminal`: creds titles it `Creds SSH: <folder> / <entry> [<session>]`, or
 * `Creds SSH: <entry> [<session>]` with no folder, and the answer holds the last part. The part is matched whole (after the prefix or after a ` / `), so an entry whose name only
 * ends like the answer is not taken.
 */
export function terminalMatches(name: string, terminal: string): boolean {
  if (terminal === '' || !name.startsWith(TITLE_PREFIX)) {
    return false;
  }

  return name === `${TITLE_PREFIX}${terminal}` || name.endsWith(` / ${terminal}`);
}
