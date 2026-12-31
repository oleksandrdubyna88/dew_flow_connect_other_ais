import { win32 } from 'node:path';
import type { CredsArgs } from './credsMcpClient';
import type { CredsOutcome } from './credsMcpWire';
import { LOCAL_TITLE_PREFIX, SESSION_MODES, type SessionMode } from './credsSessionContract';
import { isLocalId, LOCAL_DISTRO_CLASS, localIdOf, parseLocalId, type LocalTarget } from './sessionLocalId';
import { isClaudeSessionId, isSessionFolder, isSessionNameOfRecord, type SavedRecords } from './sessionRecords';
import { PUT_IMAGE_TOOL } from './credsSpikeFacts';
import type { CommandResult, CredsPort } from './sessionCommands';
import { imageIn, type SessionImage } from './imageFormat';
import { imageName, storedPath, storeScript } from './imageStore';
import { wslDecoded, wslNames } from './remotePlaces';
import { launch, type ProcessHandle } from './processLauncher';

/**
 * The LOCAL road of the saved sessions (issue #1167): a WSL distro of this PC, or this machine itself, with no creds, no ssh, no credential and no consent dialog.
 *
 * <p>{@link LocalPort} is a `CredsPort` that answers `creds_open_terminal` and `creds_end_session` in creds' own answer shapes, so the commands of `sessionCommands.ts` and `sessionEnd.ts` (create, attach,
 * resume, the reconnect, end, remove, resume all) and their sentences are the same for both roads. The module sends a call here only for a local id (`sessionLocalId.ts`), and creds never gets one.</p>
 *
 * <p><b>No free text reaches a process.</b> Every word of an argv is a fixed word or a value that passed its class HERE, again, whatever the caller checked: the local id (and that this window can open
 * it), the tmux session name, the Claude ids (UUIDs), the Claude name (the session class), the folder (creds' folder class) and the program (`claude` only). A call that fails one is refused with a
 * creds-shaped `{error, hint}` before anything starts. No shell reads an argv: the terminal starts `wsl.exe` or `tmux` itself, and only the one script below is read by `/bin/sh`, built from those
 * words alone (no `'` can be in it). Since this file, `remoteWsl.ts` is not the only file that holds the word that makes `wsl.exe` start a program; it is written once here too.</p>
 *
 * <p>No import of `vscode`: the module gives the terminals of the editor and the process runner as seams.</p>
 */

/** The window this code runs in: a Windows one (WSL is reached through `wsl.exe` in `System32`), a WSL one (its own distro), or another Linux or macOS one. */
export type LocalWindow =
  | { readonly kind: 'windows'; readonly system32: string }
  | { readonly kind: 'wsl'; readonly distro: string }
  | { readonly kind: 'unix' };

/** What this window is: the hashes of its machine and its host name (`sessionLocalId.ts`), the kind of window, its home and, when known, the OS user. */
export interface LocalHere {
  readonly machine: string;
  readonly host: string;
  /** The host name as it is shown (`This machine (<name>)`). */
  readonly hostLabel: string;
  readonly window: LocalWindow;
  readonly home: string;
  readonly user?: string | undefined;
}

/** What a new terminal is started with: its title, the program and its words, the folder, and the variables to remove (`null`). */
export interface LocalLaunch {
  readonly name: string;
  readonly shellPath: string;
  readonly shellArgs: readonly string[];
  readonly cwd?: string | undefined;
  readonly env?: Readonly<Record<string, string | null>> | undefined;
}

/** The editor's terminals: show the one with exactly this title (`false` when none is open), or start a new one. */
export interface LocalTerminals {
  readonly show: (name: string) => boolean;
  readonly open: (launch: LocalLaunch) => void;
}

/** What a run of a short command came to: the exit code (`-1` when it did not end by itself), stdout and the tail of stderr, and why it did not end by itself. */
export interface LocalRun {
  readonly code: number;
  readonly stdout: string;
  readonly stderr: string;
  readonly ended?: string | undefined;
}

/** Runs a program; `input` is its whole stdin (nothing when it is left out). */
export type LocalExec = (file: string, args: readonly string[], input?: string) => Promise<LocalRun>;

/** The ceilings of a short command (a list, an end): 15 s and 64 KiB. */
const RUN_MS = 15_000;
/** The time of a run that is sent an input: an image. */
const INPUT_MS = 30_000;
const RUN_BYTES = 64 * 1024;

/**
 * Names taken out of the environment of a child. `TMUX` always: a tmux client that inherits it talks to THAT server (the editor may run inside a tmux of its own), while the terminal starts
 * without it, so a list or an end would reach another server than the one the session was opened on. For `wsl.exe` also `WSLENV` (it would send variables into the distro) and `HOME` (the
 * distro's own), as `remoteWsl.ts` does.
 */
const WITHOUT_ENV: readonly string[] = ['TMUX'];
const WITHOUT_ENV_WSL: readonly string[] = ['TMUX', 'WSLENV', 'HOME'];

/** A run that did not end by itself. */
const notEnded = (ended: string): LocalRun => ({ code: -1, stdout: '', stderr: '', ended });

/**
 * The real runner, over the one launcher (`processLauncher.ts`; `capture` of `versionProbe.ts` would pull the CLI probes into this bundle): no shell, only the given input on stdin, stdout kept to 64 KiB, and at
 * 15 s (30 s with an input) the WHOLE tree is ended and the answer waits until it is gone. Never rejects.
 */
export const realLocalExec: LocalExec = (file, args, input) => runShort(file, args, { input: input ?? '', ms: input === undefined ? RUN_MS : INPUT_MS, chars: RUN_BYTES });

/** One short run with its own ceilings: what {@link realLocalExec} does, also for the clipboard (whose answer is larger). */
export const runShort = (file: string, args: readonly string[], limits: { readonly input: string; readonly ms: number; readonly chars: number }): Promise<LocalRun> => new Promise((resolve) => {
  let child: ProcessHandle;
  try {
    child = launch(file, args, { killTree: true, withoutEnv: file.endsWith('.exe') ? WITHOUT_ENV_WSL : WITHOUT_ENV });
  } catch {
    resolve(notEnded('not-started'));

    return;
  }
  const parts: string[] = [];
  let room = limits.chars;
  const timer = setTimeout(() => { void child.terminate().then(() => { resolve(notEnded('timeout')); }); }, limits.ms);
  const settle = (run: LocalRun): void => { clearTimeout(timer); resolve(run); };
  child.writeAndEnd(limits.input);
  child.onStdout((chunk) => {
    if (room > 0) {
      parts.push(chunk.slice(0, room));
      room -= chunk.length;
    }
  });
  child.onError(() => { settle(notEnded('not-started')); });
  child.onExit((code) => { settle({ code, stdout: parts.join(''), stderr: child.stderrTail() }); });
});

/** The word that makes `wsl.exe` start a program with no shell. */
const EXEC = '--exec';

/** The first prompt of every conversation that coai starts (the same fixed word as the creds road): a conversation is saved by Claude only after a first message, so Resume finds it. */
export const FIRST_PROMPT = 'Hello';

/** The fields a `start` may have. */
const START_KEYS: ReadonlySet<string> = new Set(['program', 'resume', 'folder', 'name', 'sessionId']);

/** A checked start: the words a new session runs. */
interface LocalStart {
  readonly resume?: string | undefined;
  readonly folder?: string | undefined;
  readonly name?: string | undefined;
  readonly sessionId?: string | undefined;
}

/** A checked open: the target, the session, the mode and the start. */
interface LocalOpen {
  readonly target: LocalTarget;
  readonly label: string;
  readonly session: string;
  readonly mode: SessionMode;
  readonly start: LocalStart | undefined;
}

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

/** The label of a local target: `WSL: <distro>`, or `This machine (<name>)` with the host name of this window. */
export const localLabel = (target: LocalTarget, here: LocalHere): string => (target.kind === 'wsl' ? `WSL: ${target.distro}` : `This machine (${here.hostLabel})`);

/** The title of a local session's terminal: what the editor shows, and the WHOLE `terminal` text of the session (`credsSessionContract.ts`, LOCAL_TITLE_PREFIX). */
export const localTitle = (label: string, session: string): string => `${LOCAL_TITLE_PREFIX}${label} [${session}]`;

/** The local target of `id` when this window can open it, else `undefined`: the same PC, and a WSL distro from a Windows window or from a window of that distro; this machine from a window that runs on it. */
export function targetHere(id: string, here: LocalHere): LocalTarget | undefined {
  const target = parseLocalId(id);

  return target?.machine === here.machine && opensFrom(target, here) ? target : undefined;
}

/** The title that the terminal of a record has in this window, or `undefined` for a record of creds or of a target that this window cannot open. */
export function localTitleOf(record: { readonly hostEntryId: string; readonly sessionName: string }, here: LocalHere): string | undefined {
  const target = targetHere(record.hostEntryId, here);

  return target === undefined ? undefined : localTitle(localLabel(target, here), record.sessionName);
}

/** Whether this window can open the local target of `id`. */
export const openableHere = (id: string, here: LocalHere): boolean => targetHere(id, here) !== undefined;

/** A target of this PC, from this window: this machine from a window that runs on it; a WSL distro from a Windows window, or from a window of that distro. */
const opensFrom = (target: LocalTarget, here: LocalHere): boolean => (target.kind === 'this' ? here.window.kind === 'unix' && target.host === here.host : opensWsl(target.distro, here.window));

const opensWsl = (distro: string, window: LocalWindow): boolean => window.kind === 'windows' || (window.kind === 'wsl' && window.distro === distro);

/** The words of an option that has a value, else none. */
const option = (flag: string, value: string | undefined): string => (value === undefined ? '' : ` ${flag} ${value}`);

/**
 * The line that starts Claude Code: `resume` goes on with that conversation and with nothing else ({@link startScript} says what happens when it cannot), `sessionId` starts a new one with that id and the first
 * prompt. The `resumeIfSaved` of the creds road (resume, else a new conversation) is refused here (issue #1233): an id that Claude did not find opened an empty conversation, and nobody was told.
 */
export const claudeLine = (start: LocalStart): string =>
  `exec claude${option('--resume', start.resume)}${option('--session-id', start.sessionId)}${option('--name', start.name)}${firstOf(start)}`;

/** The first prompt of a line that starts a NEW conversation (an id to start with and none to resume), else nothing. */
const firstOf = (start: LocalStart): string => (start.sessionId !== undefined && start.resume === undefined ? ` ${FIRST_PROMPT}` : '');

/**
 * The script of `/bin/sh -c`: Claude Code is started by the account's LOGIN shell, so its `~/.profile` puts `claude` on `PATH` (csh and tcsh take `-l` only alone, so they get `sh`). The line is one
 * single-quoted word of it; every word of the line comes from a class with no `'`, and a line with one is refused (it cannot be: this is a guard).
 */
export function startScript(start: LocalStart): string {
  const line = claudeLine(start);
  if (line.includes("'")) {
    throw new Error('A start line holds a quote.');
  }

  return start.resume === undefined ? `${LOGIN_SHELL} exec $s -l -c '${line}'` : `${LOGIN_SHELL} $s -l -c '${line}'; ${AFTER_RESUME}`;
}

/** The account's login shell, as `$s`. */
const LOGIN_SHELL = 's=${SHELL:-sh}; case $s in *csh) s=sh;; esac;';

/**
 * After a resume: an end without an error closes the session, and so does 127 (no `claude`: the message of the closed terminal says it). After any other end the words of Claude stay on the screen, with this line
 * under them and a shell: whatever the error was (the conversation was not found, or a later failure), nothing new is started in its place. No quote is in it: from Windows the words go through `wsl.exe`.
 */
const AFTER_RESUME = 'c=$?; case $c in 0|127) exit $c;; esac; echo; echo coai: Claude Code ended with an error. No new conversation was started. To look for the earlier one run claude --resume and press Ctrl+A.; exec $s -l';

/** The tmux words of an open: `attach-only` attaches and never makes a session; `create-or-attach` makes it when there is none, with Claude Code when a start was sent. */
export function tmuxOpenWords(open: Pick<LocalOpen, 'session' | 'mode' | 'start'>): readonly string[] {
  if (open.mode === 'attach-only') {
    return ['attach-session', '-t', `=${open.session}`];
  }
  return ['new-session', '-A', '-s', open.session, ...folderWords(open.start), ...programWords(open.start)];
}

const folderWords = (start: LocalStart | undefined): readonly string[] => (start?.folder === undefined ? [] : ['-c', start.folder]);

const programWords = (start: LocalStart | undefined): readonly string[] => (start === undefined ? [] : ['--', '/bin/sh', '-c', startScript(start)]);

/** The program and the words that run `tmux <words>` on the target, from this window: `wsl.exe -d <distro> --cd ~ --exec tmux …` from Windows, `tmux …` on the machine itself. `socket` is a test's private tmux server. */
export function onTarget(target: LocalTarget, here: LocalHere, words: readonly string[], socket?: string): { readonly file: string; readonly args: readonly string[] } {
  return programOn(target, here, 'tmux', [...(socket === undefined ? [] : ['-S', socket]), ...words]);
}

/** The `wsl.exe` of Windows itself, never one that `PATH` finds. */
const wslExe = (system32: string): string => win32.join(system32, 'wsl.exe');

/** The program and the words that run `program <words>` on the target, from this window. */
function programOn(target: LocalTarget, here: LocalHere, program: 'tmux' | '/bin/sh' | 'id', words: readonly string[]): { readonly file: string; readonly args: readonly string[] } {
  if (target.kind === 'wsl' && here.window.kind === 'windows') {
    return { file: wslExe(here.window.system32), args: ['-d', target.distro, '--cd', '~', EXEC, program, ...words] };
  }

  return { file: program, args: words };
}

/** The program and the words that run `/bin/sh <words>` on the target of the local id `id` from this window; `undefined` when this window cannot open it. The caller passes checked words only. */
export function shellOn(id: string, here: LocalHere, words: readonly string[]): { readonly file: string; readonly args: readonly string[] } | undefined {
  const target = targetHere(id, here);

  return target && programOn(target, here, '/bin/sh', words);
}

/** The terminal of an open: its title, and `wsl.exe` or `tmux` with the words; on the machine itself it starts in the home folder and without `TMUX` (a tmux inside the editor's own would be refused). */
export function localLaunch(open: LocalOpen, here: LocalHere, socket?: string): LocalLaunch {
  const run = onTarget(open.target, here, tmuxOpenWords(open), socket);
  const own = here.window.kind === 'windows' ? {} : { cwd: here.home, env: { TMUX: null } };

  return { name: localTitle(open.label, open.session), shellPath: run.file, shellArgs: run.args, ...own };
}

// ───────────────── the checks of a call ─────────────────

/** A refusal in creds' shape. */
const refused = (error: string, hint = ''): CredsOutcome => ({ kind: 'refused', error, hint });

const NOT_HERE = 'This local session cannot be opened from this window.';
const NOT_HERE_HINT = 'A WSL session opens from a Windows window of the same PC or from a window of that distro; "this machine" opens from a window of that machine. Nothing was started.';
const BAD_SESSION = 'A session name has 1 to 64 letters, digits, “_” and “-”, and it does not start with “_” or “-”. Nothing was started.';
const BAD_START = 'The start of this session is not one that coai sends: claude only, ids that are UUIDs, a name of the session class, a folder of letters, digits, spaces and / . _ - + @. Nothing was started.';

/** The target of a call's `entry`, when it is a local id that this window can open. */
const targetOf = (args: CredsArgs, here: LocalHere): LocalTarget | undefined => targetHere(typeof args.entry === 'string' ? args.entry : '', here);

const textOr = (value: unknown): string | undefined => (typeof value === 'string' ? value : undefined);

/** An id that is absent, or a Claude session id in lower case (as the commands send it). */
const idOrNone = (value: unknown): boolean => value === undefined || (isClaudeSessionId(value) && value === value.toLowerCase());

const isName = (value: unknown): value is string => typeof value === 'string' && isSessionNameOfRecord(value);

/** Every field of a start in its class, and `sessionId` and `resume` not both. */
const START_RULES: readonly ((raw: Record<string, unknown>) => boolean)[] = [
  (raw) => raw.program === 'claude',
  (raw) => idOrNone(raw.resume) && idOrNone(raw.sessionId),
  (raw) => raw.name === undefined || isName(raw.name),
  (raw) => raw.folder === undefined || isSessionFolder(raw.folder),
  (raw) => raw.resume === undefined || raw.sessionId === undefined,
];

/** A start object of known fields only, every rule kept, sent with `create-or-attach`. */
const startShaped = (raw: unknown, mode: SessionMode): raw is Record<string, unknown> =>
  isObject(raw) && mode === 'create-or-attach' && Object.keys(raw).every((key) => START_KEYS.has(key)) && START_RULES.every((rule) => rule(raw));

/** The checked start of a call, `undefined` for none, or `'bad'`. A start is accepted only with `create-or-attach`. */
function startOf(raw: unknown, mode: SessionMode): LocalStart | undefined | 'bad' {
  if (raw === undefined) {
    return undefined;
  }

  return startShaped(raw, mode) ? { resume: textOr(raw.resume), folder: textOr(raw.folder), name: textOr(raw.name), sessionId: textOr(raw.sessionId) } : 'bad';
}

const isMode = (value: unknown): value is SessionMode => (SESSION_MODES as readonly unknown[]).includes(value);

/** The session of a call, when it is a name of the session class. */
const sessionOf = (args: CredsArgs): string | undefined => (isName(args.session) ? args.session : undefined);

const modeOf = (args: CredsArgs): SessionMode | undefined => (isMode(args.sessionMode) ? args.sessionMode : undefined);

/** The checked open of a call, or the refusal. */
function openOf(args: CredsArgs, here: LocalHere): LocalOpen | CredsOutcome {
  const target = targetOf(args, here);
  const session = sessionOf(args);
  const mode = modeOf(args);
  if (target === undefined) {
    return refused(NOT_HERE, NOT_HERE_HINT);
  }
  if (session === undefined || mode === undefined) {
    return refused(BAD_SESSION);
  }

  return withStart(args, { target, label: localLabel(target, here), session, mode });
}

/** The open with its checked start, or the refusal of the start. */
function withStart(args: CredsArgs, base: Omit<LocalOpen, 'start'>): LocalOpen | CredsOutcome {
  const start = startOf(args.start, base.mode);

  return start === 'bad' ? refused(BAD_START) : { ...base, start };
}

const isOutcome = (value: LocalOpen | CredsOutcome): value is CredsOutcome => 'kind' in value;

// ───────────────── the end of a session ─────────────────

/** What tmux says when there is no such session or no server: the session is surely not there. A server that cannot be reached for another reason (a socket that may not be opened) is NOT this. */
const ABSENT = [/can't find session/u, /no server running/u, /error connecting to .*\(No such file or directory\)/u];

const saysAbsent = (stderr: string): boolean => ABSENT.some((one) => one.test(wslDecoded(stderr) ?? stderr));

/** The one line of what tmux or `wsl.exe` said, control characters out, 300 characters. */
const reasonOf = (stderr: string): string => (wslDecoded(stderr) ?? '').replace(/\p{Cc}/gu, ' ').trim().slice(0, 300);

/** The end of `session` on the target, as creds' `creds_end_session` answers: `ended`, `not_there` (surely gone), `unreachable` (no answer), else `failed` (it may still run). */
export async function endLocal(target: LocalTarget, here: LocalHere, session: string, exec: LocalExec, socket?: string): Promise<Record<string, unknown>> {
  const run = onTarget(target, here, ['kill-session', '-t', `=${session}`], socket);

  return endAnswer(session, target, await exec(run.file, run.args));
}

/** Who did not answer an end: WSL, or tmux on this machine. */
const SILENT: Readonly<Record<LocalTarget['kind'], string>> = { wsl: 'WSL', this: 'tmux' };

function endAnswer(session: string, target: LocalTarget, got: LocalRun): Record<string, unknown> {
  if (got.ended !== undefined) {
    return { session, outcome: 'unreachable', exitCode: null, reason: `${SILENT[target.kind]} did not answer (${got.ended}).` };
  }

  return got.code === 0 ? { session, outcome: 'ended', exitCode: 0 } : { session, outcome: saysAbsent(got.stderr) ? 'not_there' : 'failed', exitCode: got.code, reason: reasonOf(got.stderr) };
}

// ───────────────── an image for a session ─────────────────

const NOT_STORED = 'The image could not be stored in the home folder of this session.';

/** Whether `run` was started with the words that open `session` on the target of the local id `id` from this window: the program, the distro, and tmux with exactly this session. */
export function startedLocal(run: { readonly shellPath?: unknown; readonly shellArgs?: unknown }, id: string, session: string, here: LocalHere): boolean {
  const target = targetHere(id, here);

  return target !== undefined && Array.isArray(run.shellArgs) && OPEN_MODES.some((mode) => {
    const wanted = onTarget(target, here, tmuxOpenWords({ session, mode, start: undefined }));

    return run.shellPath === wanted.file && sameWords(run.shellArgs as readonly unknown[], wanted.args, mode === 'attach-only');
  });
}

const OPEN_MODES: readonly SessionMode[] = ['attach-only', 'create-or-attach'];

/** The words of a new session may be followed by its start; the words of an attach are all of it. */
const sameWords = (words: readonly unknown[], wanted: readonly string[], whole: boolean): boolean => wanted.every((word, at) => words[at] === word) && (!whole || words.length === wanted.length);

/** Stores the image of a call in the home of the target's user, with the one fixed script, as creds' `creds_put_image` is asked to (issue #1187). */
async function putCall(args: CredsArgs, deps: LocalDeps): Promise<CredsOutcome> {
  const target = targetOf(args, deps.here);
  const session = sessionOf(args);
  if (target === undefined || session === undefined) {
    return refused(NOT_HERE, NOT_HERE_HINT);
  }
  const stored = await storeOn(target, deps, imageOfCall(args));

  return stored === undefined ? refused(NOT_STORED) : { kind: 'ok', body: { stored: true, session, ...stored } };
}

/** The image of a call: its bytes are an image in the limit, of the format that the call names. */
function imageOfCall(args: CredsArgs): SessionImage | undefined {
  const image = imageIn(Buffer.from(String(args.data), 'base64'));

  return typeof image !== 'string' && image.format === args.format ? image : undefined;
}

/** Runs the script on the target: the path and the size of the stored file; `undefined` when nothing was stored, or there is no image. */
async function storeOn(target: LocalTarget, deps: LocalDeps, image: SessionImage | undefined): Promise<{ readonly path: string; readonly bytes: number } | undefined> {
  if (image === undefined) {
    return undefined;
  }
  const name = imageName();
  const run = programOn(target, deps.here, '/bin/sh', []);
  const got = await deps.exec(run.file, run.args, storeScript(image, name));
  const path = got.code === 0 ? storedPath(got.stdout, name, image.format) : undefined;

  return path === undefined ? undefined : { path, bytes: image.bytes.length };
}

// ───────────────── the port ─────────────────

/** What the port needs: this window, the editor's terminals, the runner, and (tests only) a private tmux server. */
export interface LocalDeps {
  readonly here: LocalHere;
  readonly terminals: LocalTerminals;
  readonly exec: LocalExec;
  readonly socket?: string | undefined;
}

/** The answer of an open, in the shape of creds' `creds_open_terminal` answer (`readOpenAnswer`): the echo, the flag, the title, a window, and the start as it was sent. */
function openAnswer(args: CredsArgs, open: LocalOpen, reused: boolean): CredsOutcome {
  return { kind: 'ok', body: { opened: true, session: open.session, sessionMode: open.mode, reused, terminal: localTitle(open.label, open.session), window: { pid: 0, remote: 'local' }, ...(args.start === undefined ? {} : { start: args.start }) } };
}

/** Opens a session: an open terminal of that title is shown, else a new one starts (a start or an argv that cannot be built is refused). */
function openLocal(args: CredsArgs, deps: LocalDeps): CredsOutcome {
  const open = openOf(args, deps.here);
  if (isOutcome(open)) {
    return open;
  }
  if (deps.terminals.show(localTitle(open.label, open.session))) {
    return openAnswer(args, open, true);
  }
  deps.terminals.open(localLaunch(open, deps.here, deps.socket));

  return openAnswer(args, open, false);
}

/** Ends a session through tmux on the target. */
async function endCall(args: CredsArgs, deps: LocalDeps): Promise<CredsOutcome> {
  const target = targetOf(args, deps.here);
  const session = sessionOf(args);
  if (target === undefined) {
    return refused(NOT_HERE, NOT_HERE_HINT);
  }
  if (session === undefined) {
    return refused(BAD_SESSION);
  }

  return { kind: 'ok', body: await endLocal(target, deps.here, session, deps.exec, deps.socket) };
}

/** The local port: the session tools of creds and the image, answered here; any other tool is refused (the module never sends one). */
export class LocalPort implements CredsPort {
  public constructor(private readonly deps: LocalDeps) {}

  public call(tool: string, args: CredsArgs): { readonly result: Promise<CredsOutcome> } {
    if (tool === 'creds_open_terminal') {
      return { result: Promise.resolve().then(() => openLocal(args, this.deps)) };
    }
    if (tool === 'creds_end_session') {
      return { result: endCall(args, this.deps) };
    }
    if (tool === PUT_IMAGE_TOOL) {
      return { result: putCall(args, this.deps) };
    }

    return { result: Promise.resolve(refused(`A local session has no tool ${tool}.`)) };
  }
}

// ───────────────── the targets and the sessions on one ─────────────────

/** A local target of the picker: its id and its label. */
export interface LocalChoice {
  readonly id: string;
  readonly label: string;
  /** True for the machine the window runs on. */
  readonly own: boolean;
}

/** Distros that are not a place to work: Docker Desktop's own. */
const NOT_WORK = new Set(['docker-desktop', 'docker-desktop-data']);

/** The local targets of this window, and a note when the list of WSL distros could not be read: from Windows every installed distro, from WSL its own distro, elsewhere this machine. */
export async function localChoices(here: LocalHere, exec: LocalExec): Promise<{ readonly choices: readonly LocalChoice[]; readonly note: string }> {
  const window = here.window;

  return window.kind === 'windows' ? wslChoices(here, window.system32, exec) : { choices: [choiceOf(ownTarget(here, window), here, true)], note: '' };
}

/** The machine a WSL or Linux window runs on: its distro, or this machine. */
const ownTarget = (here: LocalHere, window: Exclude<LocalWindow, { readonly kind: 'windows' }>): LocalTarget =>
  (window.kind === 'wsl' ? { kind: 'wsl', machine: here.machine, distro: window.distro } : { kind: 'this', machine: here.machine, host: here.host });

/** The installed WSL distros (`wsl.exe --list --quiet`), Docker Desktop's left out. */
async function wslChoices(here: LocalHere, system32: string, exec: LocalExec): Promise<{ readonly choices: readonly LocalChoice[]; readonly note: string }> {
  const got = await exec(wslExe(system32), ['--list', '--quiet']);
  const names = got.ended === undefined ? wslNames(got.stdout) : 'undecodable';
  if (names === 'undecodable') {
    return { choices: [], note: listNote(got) };
  }

  return { choices: names.names.filter(isWorkDistro).map((distro) => choiceOf({ kind: 'wsl', machine: here.machine, distro }, here, false)), note: '' };
}

const isWorkDistro = (name: string): boolean => LOCAL_DISTRO_CLASS.test(name) && !NOT_WORK.has(name);

const listNote = (got: LocalRun): string => (got.ended === undefined ? 'The list of WSL distros could not be read.' : `WSL did not answer (${got.ended}).`);

const choiceOf = (target: LocalTarget, here: LocalHere, own: boolean): LocalChoice => ({ id: localIdOf(target), label: localLabel(target, here), own });

/** The tmux sessions that run on a target, or why they could not be listed. No server (or no socket yet) is an empty list. */
export type RunningSessions = { readonly kind: 'names'; readonly names: readonly string[] } | { readonly kind: 'failed'; readonly sentence: string };

/** The names of the tmux sessions on the target of `id` (`tmux ls -F #{session_name}`); a name outside the session class is left out (coai could not name it safely). */
export async function runningSessions(id: string, here: LocalHere, exec: LocalExec, socket?: string): Promise<RunningSessions> {
  const target = targetHere(id, here);
  if (target === undefined) {
    return { kind: 'failed', sentence: NOT_HERE };
  }
  const run = onTarget(target, here, ['list-sessions', '-F', '#{session_name}'], socket);

  return listAnswer(await exec(run.file, run.args));
}

/** What a list came to: the names (no server, or no socket yet, is none), or why it failed. */
function listAnswer(got: LocalRun): RunningSessions {
  if (got.ended !== undefined) {
    return { kind: 'failed', sentence: `The tmux sessions could not be listed (${got.ended}).` };
  }
  if (got.code === 0) {
    return { kind: 'names', names: [...new Set(got.stdout.split('\n').map((line) => line.replace(/\r$/u, '')).filter(isSessionNameOfRecord))] };
  }

  return saysAbsent(got.stderr) ? { kind: 'names', names: [] } : { kind: 'failed', sentence: listFailed(got) };
}

function listFailed(got: LocalRun): string {
  const reason = reasonOf(got.stderr);

  return `The tmux sessions could not be listed (exit ${got.code}${reason === '' ? '' : `: ${reason}`}).`;
}

// ───────────────── the OS user of a target ─────────────────

/** What `id -un` prints: one line. More of it, or none, is no name. */
const ONE_LINE = /^(.+)\r?\n$/u;

const nameIn = (got: LocalRun): string | undefined => (got.code === 0 ? ONE_LINE.exec(got.stdout)?.[1] : undefined);

/**
 * The OS user that a session on the target of `id` runs as: a LABEL of the tree, never a word of an argv (`wsl.exe -u` is not used: a session runs as the distro's default user). The window's own user on the
 * machine itself, with no process; from a Windows window what `id -un` prints in the distro, by the road of the sessions. `undefined` when it cannot be read.
 *
 * <p>That run would start a stopped distro, so a caller asks only when the distro is started anyway: beside the list of its tmux sessions, or after a terminal of it was opened ({@link keepLocalUser}).</p>
 */
export async function localUserOf(id: string, here: LocalHere, exec: LocalExec): Promise<string | undefined> {
  const target = targetHere(id, here);
  if (target === undefined || here.window.kind !== 'windows') {
    return target && here.user;
  }
  const run = programOn(target, here, 'id', ['-un']);

  return nameIn(await exec(run.file, run.args));
}

type Runner = Pick<LocalDeps, 'here' | 'exec'>;

/** Whether the target runs now: this machine does; of a distro WSL is asked, which starts nothing (`false` when its list fails or cannot be read). The id ends with `:` and the distro, whose class has no `:`. */
export async function isRunning(id: string, { here, exec }: Runner): Promise<boolean> {
  if (here.window.kind !== 'windows') {
    return true;
  }
  const got = await exec(wslExe(here.window.system32), ['--list', '--running', '--quiet']);
  const names = wslNames(got.stdout);

  return got.code === 0 && names !== 'undecodable' && names.names.some((distro) => id.endsWith(`:${distro}`));
}

/** Whether the read starts nothing: a new terminal was opened on the local target, or it was only shown (which is no proof that its distro still runs) and the target runs. */
const mayRead = async (id: string, result: CommandResult, on: Runner): Promise<boolean> => isLocalId(id) && result.opened === true && (result.reused !== true || isRunning(id, on));

/**
 * After an attach or a resume of a local session: the record keeps the OS user as it is now, so a record of an older coai gets one and a changed default user is corrected. `true` when the record changed.
 * The session is open already, so a name that cannot be read changes nothing.
 */
export async function keepLocalUser(session: { readonly hostEntryId: string; readonly name: string }, result: CommandResult, deps: Runner & { readonly records: SavedRecords }): Promise<boolean> {
  const user = await mayRead(session.hostEntryId, result, deps) ? await localUserOf(session.hostEntryId, deps.here, deps.exec) : undefined;

  return user !== undefined && deps.records.learnUser(session.hostEntryId, session.name, user);
}
