import { credsSession } from './credsSession';
import type { Clock } from './credsMcpSession';
import type { DropSignal } from './credsSpikeFacts';
import { classifyClose, SessionReconnect, type AttachResult, type CloseKind } from './sessionReconnect';

/**
 * The wiring of the reconnect machines to the terminals of a window (epoch 4 E2, story s3, tasks t2 and t3): one {@link SessionReconnect} for each SAVED session whose
 * terminal is open. No import of `vscode`: the window is a seam (`onDidOpenTerminal`, `onDidCloseTerminal`), so the module gives the real one and a test a fake.
 *
 * <p>A terminal that is not named `Creds: <host> / <session>`, or whose session is not saved as a creds entry, gets no machine. The attach of a machine is
 * the attach of the node (`attach(name)`): nothing else can be started from here. A close by the person (`TerminalExitReason.User`), exit code 0 and a session that is
 * no longer saved start no try; what the spike found about a dropped session is read through {@link ReconnectDeps.signal}.</p>
 */

/** `vscode.TerminalExitReason.User`, as a number: this file imports no editor type. */
export const EXIT_REASON_USER = 3;

export interface TerminalLike {
  readonly name: string;
  readonly exitStatus: { readonly code: number | undefined; readonly reason?: number } | undefined;
}

export interface Subscription {
  readonly dispose: () => void;
}

/** What the wiring needs of the editor's window. */
export interface TerminalWindow {
  readonly onDidOpenTerminal: (listener: (terminal: TerminalLike) => void) => Subscription;
  readonly onDidCloseTerminal: (listener: (terminal: TerminalLike) => void) => Subscription;
}

export interface ReconnectDeps {
  readonly window: TerminalWindow;
  readonly clock: Clock;
  /** Whether `terminalName` is the terminal of a session that is saved as a creds entry (the tree's own answer). */
  readonly isSaved: (terminalName: string) => boolean;
  /** The attach of the node for this terminal's session: `opened` when creds opened a terminal, `failed` for a refusal, a deadline or no creds MCP. */
  readonly attach: (terminalName: string) => Promise<AttachResult>;
  /** What the spike found about a dropped session. */
  readonly signal: () => DropSignal;
  /** The one message after the last try. */
  readonly say: (message: string) => void;
  /** See `ReconnectOptions.aliveMs`. */
  readonly aliveMs?: number;
}

export class SessionsReconnector {
  private readonly machines = new Map<string, SessionReconnect>();
  private readonly subscriptions: readonly Subscription[];

  public constructor(private readonly deps: ReconnectDeps) {
    this.subscriptions = [
      deps.window.onDidOpenTerminal((terminal) => { this.opened(terminal); }),
      deps.window.onDidCloseTerminal((terminal) => { this.closed(terminal); }),
    ];
  }

  /** The names of the terminals that have a machine; a test reads it. */
  public tracked(): readonly string[] {
    return [...this.machines.keys()];
  }

  /** The state of a session's machine, or `undefined` when it has none. */
  public stateOf(terminalName: string): ReturnType<SessionReconnect['state']> | undefined {
    return this.machines.get(terminalName)?.state();
  }

  /** The tree was read again: a session that is no longer saved stops its tries. */
  public sessionsChanged(): void {
    for (const [name, machine] of this.machines) {
      if (!this.deps.isSaved(name)) {
        machine.dispose();
        this.machines.delete(name);
      }
    }
  }

  /** The window ends: every timer is cleared and no try is made again. */
  public dispose(): void {
    this.subscriptions.forEach((one) => { one.dispose(); });
    this.machines.forEach((machine) => { machine.dispose(); });
    this.machines.clear();
  }

  private machineFor(name: string, session: string): SessionReconnect {
    let machine = this.machines.get(name);
    if (machine === undefined) {
      machine = new SessionReconnect({ clock: this.deps.clock, label: session, attach: () => this.deps.attach(name), onGiveUp: (message) => { this.deps.say(message); }, ...(this.deps.aliveMs === undefined ? {} : { aliveMs: this.deps.aliveMs }) });
      this.machines.set(name, machine);
    }

    return machine;
  }

  private opened(terminal: TerminalLike): void {
    const read = credsSession(terminal.name);
    if (read.kind === 'session' && this.deps.isSaved(terminal.name)) {
      this.machineFor(terminal.name, read.session).opened();
    }
  }

  private kindOf(terminal: TerminalLike): CloseKind {
    const status = terminal.exitStatus;

    return classifyClose({ code: status?.code, byPerson: status?.reason === EXIT_REASON_USER, removed: !this.deps.isSaved(terminal.name) }, this.deps.signal());
  }

  private closed(terminal: TerminalLike): void {
    const machine = this.machines.get(terminal.name);
    if (machine === undefined) {
      return;
    }
    const kind = this.kindOf(terminal);
    machine.closed(kind);
    if (kind !== 'drop') {
      machine.dispose();
      this.machines.delete(terminal.name);
    }
  }
}
