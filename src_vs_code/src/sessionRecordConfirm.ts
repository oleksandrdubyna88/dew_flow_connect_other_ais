import type { Clock } from './credsMcpSession';
import { uniqueTitleMatch, type TitleHost } from './credsSessionContract';
import { isDropCode, reasonFor } from './sessionReconnect';
import type { SavedRecord } from './sessionRecords';
import type { TerminalLike, TerminalWindow } from './sessionsReconnector';

/**
 * The record of a NEW session is provisional (re-review finding 4, 2026-12-12; epoch 4 E2, story s3, task t1). `opened` from creds says that the editor made a terminal, not that ssh connected,
 * that tmux attached or that Claude Code started. So the record is written when the session's terminal has stayed up {@link CONFIRM_MS}, or has ended without a failing number; it is
 * dropped, with the reason, when the terminal ends with a failing number sooner (255 ssh could not connect, 127 `claude` was not found on the host, any other number). A terminal that creds
 * only showed (it was already open) has proved itself and is confirmed at once. Nothing here calls creds, and a window that ends first writes nothing.
 *
 * <p>The reconnect is armed for a new terminal only by a confirmation (re-review round 2, finding 0): a terminal that ended with a failing number within {@link CONFIRM_MS} is dropped and was never a
 * session that dropped, so it makes no reconnect try. A confirmation says if the terminal is still alive; only an alive one is armed ({@link armWhenAlive}).</p>
 *
 * <p>The terminal is watched until the reconnect has been armed, not only until the write starts: a close that arrives while the record is written, or while the confirmation is handed over, is kept and
 * delivered after the arming ({@link ConfirmDeps.closedWhileConfirming}), so a drop in that time is a drop. A record that cannot be written is said as not saved and is never confirmed.</p>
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
  /** The folder of the host entry ('' for none), when it is known: the title of the terminal holds the entry's name and this folder, never its id, so it is what tells two host entries of one name apart. */
  readonly hostFolder?: string | undefined;
}

/** What a confirmation tells: the record that was written, the terminal's name from creds' answer, whether the terminal is still open, and whether the open asked for Claude Code. */
export interface Confirmed {
  readonly record: SavedRecord;
  readonly terminal: string;
  readonly alive: boolean;
  readonly started: boolean;
}

/** The sentence when the record WAS written and a later step failed (the view, the arming): the session is saved, and only that step is not done. */
export const savedButMessage = (name: string): string =>
  `The session “${name}” was saved, but coai could not finish setting it up. Refresh the view; if the connection drops and does not come back by itself, attach the session again.`;

/**
 * Waits for the view to be drawn again and then arms the reconnect: a view that could not be read does not keep the reconnect from being armed, and its failure is passed on after the arming, so that it is said.
 * `open` says whether the window that asked is still the window (the wait may be a creds call, and the window may end meanwhile): an ended window arms nothing, so no machine and no timer outlive it.
 */
export async function armAfterRefresh(info: Confirmed, refresh: Promise<unknown>, rowKey: (record: SavedRecord) => string, arm: (key: string, session: string, terminal: string, started: boolean) => void, open: () => boolean = () => true): Promise<void> {
  try {
    await refresh;
  } finally {
    if (open()) {
      armWhenAlive(info, rowKey, arm);
    }
  }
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
  /** A record was written: the view is drawn again, and the reconnect is armed when the terminal is alive. The answer ends when that is done. */
  readonly confirmed: (info: Confirmed) => void | Promise<void>;
  /** A close of the session's terminal that came while the record was written and the reconnect armed: the reconnect is told after it is armed, as if it had seen the close itself. */
  readonly closedWhileConfirming: (terminal: TerminalLike) => void;
  /** Every host entry that creds lists: see `ReconnectDeps.hosts`. */
  readonly hosts: () => readonly TitleHost[];
  readonly confirmMs?: number;
}

/** The reason of a failing number for a new session. 255 (-1 from ssh.exe on Windows) is ssh's own: it could not connect, or the connection was lost. */
const reasonOf = (code: number, started: boolean): string => (isDropCode(code) ? 'ssh could not connect to the host, or the connection was lost.' : reasonFor(code, started));

/** The ONE message when a record is dropped: the session is not saved, and why. */
export const droppedMessage = (name: string, code: number, started: boolean): string =>
  `The session “${name}” was not saved: its terminal ended with exit code ${code} within ${CONFIRM_MS / 1000} seconds. ${reasonOf(code, started)}`;

/** The ONE message when a record could not be written: the session is not saved. It says what became of the terminal: still open, or closed before or during the write. */
export const notWrittenMessage = (name: string, terminalOpen: boolean): string =>
  `The session “${name}” was not saved: coai could not write its record. ${terminalOpen ? 'The terminal stays open' : 'The terminal has closed'}; create the session again to save it.`;

/** A record that is being written and handed over: the closes of its terminal that came meanwhile. */
interface Confirming {
  readonly terminal: string;
  readonly hostEntryId: string;
  readonly sessionName: string;
  readonly folder: string | undefined;
  readonly closes: readonly TerminalLike[];
}

interface Waiting {
  readonly pending: PendingRecord;
  readonly terminal: string;
  readonly timer: unknown;
}

/** A terminal that was only shown again did not start Claude with the id that was typed now: the record keeps the id that it has, and the folder of that conversation. */
function withoutTypedId(pending: PendingRecord): PendingRecord {
  const { claudeSessionId: _typed, folder: _of, ...record } = pending.record;

  return { ...pending, record };
}

export class ProvisionalRecords {
  private readonly waiting = new Map<string, Waiting>();
  /** What is being confirmed, by a key of its own; a close puts a new value in its place. */
  private readonly confirming = new Map<symbol, Confirming>();
  private readonly subscription: { readonly dispose: () => void };

  public constructor(private readonly deps: ConfirmDeps) {
    this.subscription = deps.window.onDidCloseTerminal((terminal) => { this.closed(terminal); });
  }

  /** Starts to wait for the proof of the session's terminal (`terminal` is the `terminal` of creds' answer). */
  public start(pending: PendingRecord, terminal: string): void {
    const key = `${pending.record.hostEntryId}/${pending.record.sessionName}`;
    if (pending.reused) {
      this.startReused(key, { pending: withoutTypedId(pending), terminal });

      return;
    }
    this.forget(key);
    const timer = this.deps.clock.setTimeout(() => { this.forget(key); void this.confirm({ pending, terminal }, true); }, this.deps.confirmMs ?? CONFIRM_MS);
    this.waiting.set(key, { pending, terminal, timer });
  }

  /** A terminal that creds only showed again. When its first open still waits for its proof, that wait goes on: showing a terminal proves nothing of it. */
  private startReused(key: string, held: { readonly pending: PendingRecord; readonly terminal: string }): void {
    if (!this.waiting.has(key)) {
      void this.confirm(held, true);
    }
  }

/**
   * Whether this terminal of this host entry and session is a new session's terminal that still waits for its proof or is being confirmed: its confirmation arms the reconnect, so an Attach that reused it
   * in the meantime does not (re-review of 2026-12-28). Another host entry or session with the same terminal text is not this one.
   */
  public proving(hostEntryId: string, sessionName: string, terminal: string): boolean {
    const waiting = this.waiting.get(`${hostEntryId}/${sessionName}`);
    if (waiting?.terminal === terminal) {
      return true;
    }

    return [...this.confirming.values()].some((held) => held.hostEntryId === hostEntryId && held.sessionName === sessionName && held.terminal === terminal);
  }

  /** A removal of the record of this host entry and session: the save that still waits for the proof of its terminal is called off, so the confirmation does not write the record back. Another session's save, and a later start for this one, are not touched. */
  public cancel(hostEntryId: string, sessionName: string): void {
    this.forget(`${hostEntryId}/${sessionName}`);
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

  /**
   * Writes the record and hands the confirmation over. The terminal is watched meanwhile when it is still alive: what closes it is delivered after the reconnect is armed. An unwritten record
   * (a rejected write, or a store that refuses it) is said, and nothing is confirmed. Never rejects: it is the unit boundary of a record.
   */
  private async confirm(held: { readonly pending: PendingRecord; readonly terminal: string }, alive: boolean): Promise<void> {
    const watch = Symbol(held.terminal);
    if (alive) {
      this.confirming.set(watch, { terminal: held.terminal, hostEntryId: held.pending.record.hostEntryId, sessionName: held.pending.record.sessionName, folder: held.pending.hostFolder, closes: [] });
    }
    try {
      if (await this.written(held.pending.record)) {
        await this.handOver(held, alive, watch);
      } else {
        this.notWritten(held.pending.record.sessionName, alive, watch);
      }
    } finally {
      this.confirming.delete(watch);
    }
  }

  /** The closes that came while this confirmation ran. */
  private closesOf(watch: symbol): readonly TerminalLike[] {
    return this.confirming.get(watch)?.closes ?? [];
  }

  /** Writes the record: `true` only when the store took it; a rejected write and a store that refuses it are both `false`. Never rejects. */
  private async written(record: SavedRecord): Promise<boolean> {
    try {
      return await this.deps.add(record);
    } catch {
      return false;
    }
  }

  /**
   * The record is written: the view is drawn again and the reconnect armed, and the closes that came meanwhile are delivered after. A failure of this part is its own boundary: it says
   * that the session was saved but not set up, never that the record is missing, and the closes are delivered all the same.
   */
  private async handOver(held: { readonly pending: PendingRecord; readonly terminal: string }, alive: boolean, watch: symbol): Promise<void> {
    try {
      await this.deps.confirmed({ record: held.pending.record, terminal: held.terminal, alive, started: held.pending.started });
    } catch {
      this.deps.say(savedButMessage(held.pending.record.sessionName));
    }
    this.closesOf(watch).forEach((terminal) => { this.deps.closedWhileConfirming(terminal); });
  }

  /** The record could not be written: the person is told, and the words follow the terminal's real state (open only when it was alive at the start and nothing has closed it since). */
  private notWritten(name: string, alive: boolean, watch: symbol): void {
    this.deps.say(notWrittenMessage(name, alive && this.closesOf(watch).length === 0));
  }

  /**
   * A terminal closed: when it is one of the waiting sessions', a failing number drops the record, anything else confirms it; when its record is being written, the close is kept for after the arming.
   * The title names an entry and a folder, not a host entry id: of two sessions that answer to it, only the folder decides (`uniqueTitleMatch`), and a close that cannot be told apart is nobody's.
   */
  private closed(closing: TerminalLike): void {
    const found = uniqueTitleMatch(closing.name, [...this.waiting.entries()].map(([key, held]) => ({ key, terminal: held.terminal, folder: held.pending.hostFolder, hostEntryId: held.pending.record.hostEntryId })), this.deps.hosts());
    if (found === undefined) {
      this.keepWhileWriting(closing);

      return;
    }
    const held = this.forget(found.key);
    if (held !== undefined) {
      this.settle(held, closing.exitStatus?.code);
    }
  }

  /** The close of a terminal whose record is being written: kept for after the arming (only for the one confirmation that the title names). */
  private keepWhileWriting(closing: TerminalLike): void {
    const writing = uniqueTitleMatch(closing.name, [...this.confirming.entries()].map(([watch, one]) => ({ watch, terminal: one.terminal, folder: one.folder, hostEntryId: one.hostEntryId })), this.deps.hosts());
    const one = writing === undefined ? undefined : this.confirming.get(writing.watch);
    if (writing !== undefined && one !== undefined) {
      this.confirming.set(writing.watch, { ...one, closes: [...one.closes, closing] });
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
