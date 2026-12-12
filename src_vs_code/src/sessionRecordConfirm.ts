import type { Clock } from './credsMcpSession';
import { terminalMatches } from './credsSessionContract';
import { reasonFor } from './sessionReconnect';
import type { SavedRecord } from './sessionRecords';
import type { TerminalWindow } from './sessionsReconnector';

/**
 * The record of a NEW session is provisional (re-review finding 4, 2026-12-12; epoch 4 E2, story s3, task t1). `opened` from creds says that the editor made a terminal, not that ssh connected,
 * that tmux attached or that Claude Code started. So the record is written when the session's terminal has stayed up {@link CONFIRM_MS}, or has ended without a failing number; it is
 * dropped, with the reason, when the terminal ends with a failing number sooner (255 ssh could not connect, 127 `claude` was not found on the host, any other number). A terminal that creds
 * only showed (it was already open) has proved itself and is confirmed at once. Nothing here calls creds, and a window that ends first writes nothing.
 *
 * <p>The reconnect is armed for a new terminal only by a confirmation (re-review round 2, finding 0): a terminal that ended with a failing number within {@link CONFIRM_MS} is dropped and was never a
 * session that dropped, so it makes no reconnect try. A confirmation says if the terminal is still alive; only an alive one is armed ({@link armWhenAlive}).</p>
 */

/** How long the terminal of a new session must stay up for the record to be written. */
export const CONFIRM_MS = 15_000;

/** A record waiting for the proof of its terminal. */
export interface PendingRecord {
  readonly record: SavedRecord;
  /** True when creds showed a terminal that was already open. */
  readonly reused: boolean;
  /** True when the open asked for Claude Code (a `start`): a 127 then means that `claude` was not found. */
  readonly started: boolean;
}

/** What a confirmation tells: the record that was written, the terminal's name from creds' answer, whether the terminal is still open, and whether the open asked for Claude Code. */
export interface Confirmed {
  readonly record: SavedRecord;
  readonly terminal: string;
  readonly alive: boolean;
  readonly started: boolean;
}

/** Arms the reconnect for a confirmed session whose terminal is still open: `rowKey` names its row, `arm` is the reconnect's `attached`. A terminal that already ended is not armed. */
export function armWhenAlive(info: Confirmed, rowKey: (record: SavedRecord) => string, arm: (key: string, session: string, terminal: string, started: boolean) => void): void {
  if (info.alive) {
    arm(rowKey(info.record), info.record.sessionName, info.terminal, info.started);
  }
}

export interface ConfirmDeps {
  readonly window: TerminalWindow;
  readonly clock: Clock;
  /** Writes the record to the store; `false` when it was refused. */
  readonly add: (record: SavedRecord) => Promise<boolean>;
  /** The one message when a record is dropped. */
  readonly say: (message: string) => void;
  /** A record was written: the view is drawn again, and the reconnect is armed when the terminal is alive. */
  readonly confirmed: (info: Confirmed) => void;
  readonly confirmMs?: number;
}

/** The reason of a failing number for a new session. 255 is ssh's own: it could not connect, or the connection was lost. */
const reasonOf = (code: number, started: boolean): string => (code === 255 ? 'ssh could not connect to the host, or the connection was lost.' : reasonFor(code, started));

/** The ONE message when a record is dropped: the session is not saved, and why. */
export const droppedMessage = (name: string, code: number, started: boolean): string =>
  `The session “${name}” was not saved: its terminal ended with exit code ${code} within ${CONFIRM_MS / 1000} seconds. ${reasonOf(code, started)}`;

interface Waiting {
  readonly pending: PendingRecord;
  readonly terminal: string;
  readonly timer: unknown;
}

export class ProvisionalRecords {
  private readonly waiting = new Map<string, Waiting>();
  private readonly subscription: { readonly dispose: () => void };

  public constructor(private readonly deps: ConfirmDeps) {
    this.subscription = deps.window.onDidCloseTerminal((terminal) => { this.closed(terminal.name, terminal.exitStatus?.code); });
  }

  /** Starts to wait for the proof of the session's terminal (`terminal` is the `terminal` of creds' answer). */
  public start(pending: PendingRecord, terminal: string): void {
    const key = `${pending.record.hostEntryId}/${pending.record.sessionName}`;
    this.forget(key);
    if (pending.reused) {
      void this.confirm({ pending, terminal }, true);

      return;
    }
    const timer = this.deps.clock.setTimeout(() => { this.forget(key); void this.confirm({ pending, terminal }, true); }, this.deps.confirmMs ?? CONFIRM_MS);
    this.waiting.set(key, { pending, terminal, timer });
  }

  /** The window ends: nothing is written, no timer or listener is left. */
  public dispose(): void {
    this.subscription.dispose();
    for (const key of [...this.waiting.keys()]) {
      this.forget(key);
    }
  }

  private forget(key: string): Waiting | undefined {
    const held = this.waiting.get(key);
    if (held !== undefined) {
      this.deps.clock.clearTimeout(held.timer);
      this.waiting.delete(key);
    }

    return held;
  }

  private async confirm(held: { readonly pending: PendingRecord; readonly terminal: string }, alive: boolean): Promise<void> {
    if (await this.deps.add(held.pending.record)) {
      this.deps.confirmed({ record: held.pending.record, terminal: held.terminal, alive, started: held.pending.started });
    }
  }

  /** A terminal closed: when it is one of the waiting sessions', a failing number drops the record, anything else confirms it. */
  private closed(name: string, code: number | undefined): void {
    const found = [...this.waiting.entries()].find(([, held]) => terminalMatches(name, held.terminal));
    if (found === undefined) {
      return;
    }
    const held = this.forget(found[0]);
    if (held !== undefined) {
      this.settle(held, code);
    }
  }

  /** A failing number drops the record with its reason; anything else (0, none, a close by the person) confirms it. */
  private settle(held: Waiting, code: number | undefined): void {
    if (typeof code === 'number' && code !== 0) {
      this.deps.say(droppedMessage(held.pending.record.sessionName, code, held.pending.started));
    } else {
      void this.confirm(held, false);
    }
  }
}
