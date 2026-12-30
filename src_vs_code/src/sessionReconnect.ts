import type { Clock } from './credsMcpSession';

/**
 * The reconnect of a dropped session: a PURE state machine with a timer seam (epoch 4 E2, story s3, task t2; SPEC section F).
 *
 * <p>It owns no process, no terminal and no creds call. The caller tells it what happened (`attached`, `closed`, `cancel`) and gives it ONE action,
 * `attach()`: the attach of the node, nothing else. The machine can never create an entry and never send keys, because the only thing it is able to call
 * takes no argument and answers only whether a terminal opened. The clock is the one of `credsMcpSession.ts` (`setTimeout` and `clearTimeout`), so a test
 * drives the delays by hand and waits no real second.</p>
 *
 * <ul>
 *   <li><b>A drop</b> (a close with exit code {@link DROP_CODE}, or {@link WINDOWS_DROP_CODE} on Windows, which {@link classifyClose} calls `drop`) asks for an attach after 1, 2, 4, 8, 16, 30 and 60 s, then 60 s again; at most
 *       {@link MAX_TRIES} tries; after the last one fails there is ONE message ({@link giveUpMessage}) and no more tries.</li>
 *   <li><b>An attach that fails before a terminal opens</b> counts as a try when a retry could mend it (a deadline, a child of creds that ended), and the next try comes by the same backoff and
 *       the same limit. One that no retry mends (a refusal or a decline, a cancel, no creds MCP, an older creds, a session that is gone) is `stopped`: the tries end at once and ONE message ({@link stoppedMessage})
 *       names why and offers the manual attach (re-review finding 2, 2026-12-12).</li>
 *   <li><b>A session that stayed alive {@link ALIVE_RESET_MS}</b> resets the count. A terminal that closes earlier does not.</li>
 *   <li><b>No try</b> after exit code 0 (the person detached, or tmux ended), after any other code (it says why: {@link endedMessage}), after a close by the person, after a session the person removed.</li>
 *   <li>Nothing is stored here: a window reload ends every machine. The tabs that were open are remembered by `openTabs.ts` and attached again by `restoreTabs.ts` (issue #1221), which arms a new machine for each.</li>
 * </ul>
 */

/** The delays of the tries, in milliseconds; the last one is used again for every later try. */
export const BACKOFF_MS: readonly number[] = [1_000, 2_000, 4_000, 8_000, 16_000, 30_000, 60_000];

/** The most tries one drop may use. */
export const MAX_TRIES = 10;

/** A session that stayed alive this long has held: the count of tries is reset. */
export const ALIVE_RESET_MS = 30_000;

/** ssh's own exit code for a connection that could not be made or was lost. */
export const DROP_CODE = 255;

/**
 * The code the editor reported on Windows for OpenSSH's ssh.exe when the server ended the ssh session of a saved session (the owner's pass of
 * 2026-12-28: "exit code: -1", not 255). Read as the same drop as {@link DROP_CODE}; other losses on Windows (a network cut on the PC) were not measured.
 */
export const WINDOWS_DROP_CODE = -1;

/** Whether a number is a lost connection: 255, or -1 from ssh.exe on Windows. */
export const isDropCode = (code: number): boolean => code === DROP_CODE || code === WINDOWS_DROP_CODE;

/** What a close of the session's terminal looks like to the caller (`vscode.TerminalExitStatus`, read by the caller; no editor type here). */
export interface CloseInfo {
  /** `exitStatus.code`; `undefined` when the editor gave none. */
  readonly code: number | undefined;
  /** The person closed the terminal (`exitStatus.reason` is User, or the person's own close command). */
  readonly byPerson: boolean;
  /** The window is shutting down (a reload, a quit): the editor closes the terminal, not the person, and not the server. */
  readonly byShutdown?: boolean;
  /** The person removed the session (the creds entry or the node). */
  readonly removed?: boolean;
}

/** How a close is read: `failed` is a number that is neither 0 nor a drop code (ssh or tmux ended with an error that a retry would not mend). */
export type CloseKind = 'shutdown' | 'drop' | 'clean' | 'person' | 'removed' | 'failed' | 'no-signal';

/**
 * Reads a close by the exit code of the session terminal, whose process is ssh (creds plan sections 1 and 6.2). A close by the person or of a removed session is never a drop; code 0 is a
 * clean end (tmux detached or exited); code 255 (or -1 from ssh.exe on Windows) is a lost connection, the only drop; any other number is a failure, and no retry is made for it (attach-only on a session the host
 * does not have ends with tmux's 1: trying again would end the same way). A close that carries no number is no signal; one that the window's shutdown made is none either, whatever its code.
 */
export function classifyClose(info: CloseInfo): CloseKind {
  return info.byShutdown === true ? 'shutdown' : (fixedKind(info) ?? codeKind(info.code));
}

/** The closes that no code can change: a removed session, a close by the person, and a clean end. */
function fixedKind(info: CloseInfo): CloseKind | undefined {
  if (info.removed === true) {
    return 'removed';
  }
  if (info.byPerson) {
    return 'person';
  }

  return info.code === 0 ? 'clean' : undefined;
}

function codeKind(code: number | undefined): CloseKind {
  if (typeof code !== 'number') {
    return 'no-signal';
  }

  return isDropCode(code) ? 'drop' : 'failed';
}

/** The reason that is said for a code that is not a drop: the one number whose meaning is known, and a plain line for the rest. */
const reasonOf = (code: number): string => (code === 1
  ? 'tmux answers 1 when the host has no such session (it may have been restarted), and ssh answers 1 for some of its own errors.'
  : 'ssh or tmux ended with an error that is not a lost connection (that is 255, or -1 on Windows).');

/** The reason for 127 when the open sent a `start`: creds ran `claude` and the login shell of the host did not find it. */
const NO_CLAUDE = 'Claude Code (“claude”) was not found on the host: it is not on the PATH of the host\'s login shell. Install it there, or put it on that PATH, and try again.';

/** The reason for 127 when no start was sent: a program that the session needs (tmux) was not found on the host. */
const NO_PROGRAM = 'A program was not found on the host: tmux, or one that the session runs, is not on the PATH of the host\'s login shell.';

/** The reason for a code, said after "exit code N": a start of Claude makes 127 mean "claude was not found". */
export function reasonFor(code: number, started: boolean): string {
  if (code !== 127) {
    return reasonOf(code);
  }

  return started ? NO_CLAUDE : NO_PROGRAM;
}

/** The ONE message after a close with a code that is neither 0 nor a drop code: no try is made, and the way out is named. `started` is whether the open asked for Claude Code. */
export const endedMessage = (label: string, code: number, started = false): string =>
  `The session “${label}” ended with exit code ${code}, so it is not attached again by itself. ${reasonFor(code, started)} Use “Attach” on its node when the cause is gone.`;

/** What `attach` answers: a terminal opened; it did not and a retry may mend that (`failed`); or it did not and no retry mends it (`stopped`). */
export type AttachResult = 'opened' | 'failed' | 'stopped';

/** Where the machine is. */
export type ReconnectState =
  | { readonly phase: 'idle' }
  | { readonly phase: 'waiting'; readonly tries: number; readonly inMs: number }
  | { readonly phase: 'attaching'; readonly tries: number }
  | { readonly phase: 'alive'; readonly tries: number }
  | { readonly phase: 'gave-up'; readonly tries: number }
  | { readonly phase: 'stopped'; readonly tries: number };

/** The ONE message when an attach is `stopped`: the sentence of why (creds' own words, or the client's), and the way out. */
export const stoppedMessage = (label: string, sentence: string): string =>
  `The session “${label}” dropped and is not attached again by itself: ${sentence} Use “Attach” on its node, or the button of this message, when the cause is gone.`;

/** The ONE message after the last try; it names the way out. */
export const giveUpMessage = (label: string): string =>
  `The session “${label}” dropped and could not be attached again after ${MAX_TRIES} tries. Use “Attach” on its node when the connection is back.`;

export interface ReconnectOptions {
  readonly clock: Clock;
  /** The attach of the node: no argument, so it cannot create anything or send keys. */
  readonly attach: () => Promise<AttachResult>;
  /** Called once when the limit is reached. */
  readonly onGiveUp: (message: string) => void;
  /** Called once when an attach is `stopped`: no retry mends it. */
  readonly onStopped?: () => void;
  /** The name that the message shows. */
  readonly label: string;
  /** Called when the state changes (the tree may show it). */
  readonly onState?: (state: ReconnectState) => void;
  /** How long a session must stay alive to reset the count; {@link ALIVE_RESET_MS} unless a host scenario that runs on a scaled clock says otherwise. */
  readonly aliveMs?: number;
}

/** The phases in which a new drop signal changes nothing. */
const BUSY: ReadonlySet<string> = new Set(['waiting', 'attaching', 'gave-up', 'stopped']);

/** The delay of try number `tries` (1-based). */
export const delayOfTry = (tries: number): number => BACKOFF_MS[Math.min(tries, BACKOFF_MS.length) - 1];

export class SessionReconnect {
  private readonly options: ReconnectOptions;
  private tries = 0;
  private phase: ReconnectState['phase'] = 'idle';
  private timer: unknown;
  private aliveTimer: unknown;
  private pendingMs = 0;
  /** Changes with every stop: an attach that answers after a cancel is ignored. */
  private epoch = 0;

  public constructor(options: ReconnectOptions) {
    this.options = options;
  }

  public state(): ReconnectState {
    if (this.phase === 'idle') {
      return { phase: 'idle' };
    }

    return this.phase === 'waiting' ? { phase: 'waiting', tries: this.tries, inMs: this.pendingMs } : { phase: this.phase, tries: this.tries };
  }

  /** A terminal of the session opened (the first attach, or one of the machine's own). The 30 s clock of "it held" starts. */
  public opened(): void {
    this.clearTimers();
    this.epoch += 1;
    this.enter('alive');
    const epoch = this.epoch;
    this.aliveTimer = this.options.clock.setTimeout(() => {
      if (epoch === this.epoch && this.phase === 'alive') {
        this.tries = 0;
        this.enter('alive');
      }
    }, this.options.aliveMs ?? ALIVE_RESET_MS);
  }

  /** The person attached by hand (the node's action): the count starts from zero and the 30 s clock starts. */
  public openedByPerson(): void {
    this.tries = 0;
    this.opened();
  }

  /** The terminal closed. Only a `drop` starts or continues the tries. */
  public closed(kind: CloseKind): void {
    if (kind === 'drop') {
      this.dropped();

      return;
    }
    this.cancel();
  }

  /** A drop. A second signal of the same drop is ignored: the try that is planned or running is the answer, and a machine that gave up said so once. */
  private dropped(): void {
    if (!BUSY.has(this.phase)) {
      this.clearTimers();
      this.schedule();
    }
  }

  /** The person closed the terminal or removed the session while a try waits or runs: nothing more is tried, and the count is forgotten. */
  public cancel(): void {
    this.clearTimers();
    this.epoch += 1;
    this.tries = 0;
    this.enter('idle');
  }

  /** The end of the module: timers are cleared, nothing is called again. */
  public dispose(): void {
    this.cancel();
  }

  private schedule(): void {
    if (this.tries >= MAX_TRIES) {
      this.epoch += 1;
      this.enter('gave-up');
      this.options.onGiveUp(giveUpMessage(this.options.label));

      return;
    }
    this.tries += 1;
    const epoch = this.epoch + 1;
    this.epoch = epoch;
    this.pendingMs = delayOfTry(this.tries);
    this.enter('waiting');
    this.timer = this.options.clock.setTimeout(() => { void this.attempt(epoch); }, this.pendingMs);
  }

  /** An attach that no retry mends: no timer is left, and the one message is asked for. */
  private stop(): void {
    this.clearTimers();
    this.epoch += 1;
    this.enter('stopped');
    this.options.onStopped?.();
  }

  private async attempt(epoch: number): Promise<void> {
    if (epoch !== this.epoch) {
      return;
    }
    this.enter('attaching');
    const result = await this.tryAttach();
    if (epoch !== this.epoch) {
      return;
    }
    this.after(result);
  }

  /** What an attach came to: the session is alive, no retry mends the failure, or another try is scheduled. */
  private after(result: AttachResult): void {
    if (result === 'opened') {
      this.opened();
    } else if (result === 'stopped') {
      this.stop();
    } else {
      this.schedule();
    }
  }

  /** The attach of the caller; a throw is a failed attach. */
  private async tryAttach(): Promise<AttachResult> {
    try {
      return await this.options.attach();
    } catch {
      return 'failed';
    }
  }

  private enter(phase: ReconnectState['phase']): void {
    this.phase = phase;
    this.options.onState?.(this.state());
  }

  private clearTimers(): void {
    if (this.timer !== undefined) {
      this.options.clock.clearTimeout(this.timer);
      this.timer = undefined;
    }
    if (this.aliveTimer !== undefined) {
      this.options.clock.clearTimeout(this.aliveTimer);
      this.aliveTimer = undefined;
    }
  }
}
