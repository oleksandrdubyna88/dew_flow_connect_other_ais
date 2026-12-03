import type { Clock } from './credsMcpSession';
import type { DropSignal } from './credsSpikeFacts';

/**
 * The reconnect of a dropped session: a PURE state machine with a timer seam (epoch 4 E2, story s3, task t2; SPEC section F).
 *
 * <p>It owns no process, no terminal and no creds call. The caller tells it what happened (`attached`, `closed`, `cancel`) and gives it ONE action,
 * `attach()`: the attach of the node, nothing else. The machine can never create an entry and never send keys, because the only thing it is able to call
 * takes no argument and answers only whether a terminal opened. The clock is the one of `credsMcpSession.ts` (`setTimeout` and `clearTimeout`), so a test
 * drives the delays by hand and waits no real second.</p>
 *
 * <ul>
 *   <li><b>A drop</b> (a close that {@link classifyClose} calls `drop`) asks for an attach after 1, 2, 4, 8, 16, 30 and 60 s, then 60 s again; at most
 *       {@link MAX_TRIES} tries; after the last one fails there is ONE message ({@link giveUpMessage}) and no more tries.</li>
 *   <li><b>An attach that fails before a terminal opens</b> (a refusal, a deadline, no creds MCP) counts as a try, and the next try comes by the same backoff and
 *       the same limit.</li>
 *   <li><b>A session that stayed alive {@link ALIVE_RESET_MS}</b> resets the count. A terminal that closes earlier does not.</li>
 *   <li><b>No try</b> after exit code 0, after a close by the person, after a session the person removed.</li>
 *   <li>Nothing is stored: a window reload starts from zero when the terminal comes back (SPEC section H).</li>
 * </ul>
 */

/** The delays of the tries, in milliseconds; the last one is used again for every later try. */
export const BACKOFF_MS: readonly number[] = [1_000, 2_000, 4_000, 8_000, 16_000, 30_000, 60_000];

/** The most tries one drop may use. */
export const MAX_TRIES = 10;

/** A session that stayed alive this long has held: the count of tries is reset. */
export const ALIVE_RESET_MS = 30_000;

/** What a close of the session's terminal looks like to the caller (`vscode.TerminalExitStatus`, read by the caller; no editor type here). */
export interface CloseInfo {
  /** `exitStatus.code`; `undefined` when the editor gave none. */
  readonly code: number | undefined;
  /** The person closed the terminal (`exitStatus.reason` is User, or the person's own close command). */
  readonly byPerson: boolean;
  /** The person removed the session (the creds entry or the node). */
  readonly removed?: boolean;
}

/** How a close is read. */
export type CloseKind = 'drop' | 'clean' | 'person' | 'removed' | 'no-signal';

/**
 * Reads a close by the spike's signal. A close by the person or of a removed session is never a drop; code 0 is a clean end. Only with the signal `non-zero-code`
 * (the spike measured it) is a non-zero number a drop. With `none` the spike saw nothing that tells a drop from a clean end, and with `unknown` it has not run: rule R1,
 * nothing reconnects by itself, and the node shows the reattach action.
 */
export function classifyClose(info: CloseInfo, signal: DropSignal): CloseKind {
  return fixedKind(info) ?? (readsAsDrop(info, signal) ? 'drop' : 'no-signal');
}

/** The closes that no signal can change: a removed session, a close by the person, and a clean end. */
const fixedKind = (info: CloseInfo): CloseKind | undefined => (info.removed === true ? 'removed' : (info.byPerson ? 'person' : (info.code === 0 ? 'clean' : undefined)));

/** Whether a close with this code is a drop under the spike's signal. */
const readsAsDrop = (info: CloseInfo, signal: DropSignal): boolean => signal === 'non-zero-code' && typeof info.code === 'number';

/** What `attach` answers: a terminal opened, or it did not (a refusal, a deadline, no creds MCP). */
export type AttachResult = 'opened' | 'failed';

/** Where the machine is. */
export type ReconnectState =
  | { readonly phase: 'idle' }
  | { readonly phase: 'waiting'; readonly tries: number; readonly inMs: number }
  | { readonly phase: 'attaching'; readonly tries: number }
  | { readonly phase: 'alive'; readonly tries: number }
  | { readonly phase: 'gave-up'; readonly tries: number };

/** The ONE message after the last try; it names the way out. */
export const giveUpMessage = (label: string): string =>
  `The session “${label}” dropped and could not be attached again after ${MAX_TRIES} tries. Use “Attach” on its node when the connection is back.`;

export interface ReconnectOptions {
  readonly clock: Clock;
  /** The attach of the node: no argument, so it cannot create anything or send keys. */
  readonly attach: () => Promise<AttachResult>;
  /** Called once when the limit is reached. */
  readonly onGiveUp: (message: string) => void;
  /** The name that the message shows. */
  readonly label: string;
  /** Called when the state changes (the tree may show it). */
  readonly onState?: (state: ReconnectState) => void;
  /** How long a session must stay alive to reset the count; {@link ALIVE_RESET_MS} unless a host scenario that runs on a scaled clock says otherwise. */
  readonly aliveMs?: number;
}

/** The phases in which a new drop signal changes nothing. */
const BUSY: ReadonlySet<string> = new Set(['waiting', 'attaching', 'gave-up']);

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

  private async attempt(epoch: number): Promise<void> {
    if (epoch !== this.epoch) {
      return;
    }
    this.enter('attaching');
    const result = await this.tryAttach();
    if (epoch !== this.epoch) {
      return;
    }
    if (result === 'opened') {
      this.opened();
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
