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

export interface ConfirmDeps {
  readonly window: TerminalWindow;
  readonly clock: Clock;
  /** Writes the record to the store; `false` when it was refused. */
  readonly add: (record: SavedRecord) => Promise<boolean>;
  /** The one message when a record is dropped. */
  readonly say: (message: string) => void;
  /** A record was written: the view is drawn again. */
  readonly saved: () => void;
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
      void this.confirm(pending.record);

      return;
    }
    const timer = this.deps.clock.setTimeout(() => { this.forget(key); void this.confirm(pending.record); }, this.deps.confirmMs ?? CONFIRM_MS);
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

  private async confirm(record: SavedRecord): Promise<void> {
    if (await this.deps.add(record)) {
      this.deps.saved();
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
      void this.confirm(held.pending.record);
    }
  }
}
