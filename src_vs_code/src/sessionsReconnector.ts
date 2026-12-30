import type { Clock } from './credsMcpSession';
import { uniqueTitleMatch, type TitleHost, type TitleIdentity } from './credsSessionContract';
import type { OpenTab } from './openTabs';
import { classifyClose, endedMessage, SessionReconnect, stoppedMessage, type AttachResult, type CloseKind } from './sessionReconnect';

/**
 * The wiring of the reconnect machines to the terminals of a window (epoch 4 E2, story s3, tasks t2 and t3): one {@link SessionReconnect} for each SAVED session that has been
 * attached. No import of `vscode`: the window is a seam (`onDidCloseTerminal`), so the module gives the real one and a test a fake.
 *
 * <p><b>The signal is the close of the session terminal.</b> A call of `creds_open_terminal` with `session` opens a TRANSIENT terminal whose process is ssh itself, so the tab closes
 * when ssh ends and `exitStatus.code` is ssh's exit code (creds plan section 1; `classifyClose`): 255 is a lost connection and the only drop, 0 means the person detached (or tmux
 * ended), and any other code is a failure that a retry would not mend. The terminal is found by the `terminal` of creds' answer (the last part of its title: `terminalMatches`), never by
 * a name that coai made up, and a terminal that no answer named has no machine.</p>
 *
 * <p>The attach of a machine is the attach of the node (`attach(key)`, `attach-only` in the module): nothing else can be started from here. A close by the person
 * (`TerminalExitReason.User`), exit code 0, a close with no code and a session that is no longer saved start no try; a code that is neither 0 nor 255 starts none either and
 * says why ({@link ReconnectDeps.say}).</p>
 */

/** The exit code of an attach to a session that the server does not have. */
const NO_SUCH_SESSION = 1;

/** `vscode.TerminalExitReason.User`, as a number: this file imports no editor type. */
export const EXIT_REASON_USER = 3;

/** `vscode.TerminalExitReason.Shutdown`: the window closes the terminal because it reloads or quits. The editor sends it before the extension's `deactivate` (measured in 1.151.1), with no code. */
export const EXIT_REASON_SHUTDOWN = 1;

export interface TerminalLike {
  readonly name: string;
  readonly exitStatus: { readonly code: number | undefined; readonly reason?: number } | undefined;
}

export interface Subscription {
  readonly dispose: () => void;
}

/** What the wiring needs of the editor's window. */
export interface TerminalWindow {
  readonly onDidCloseTerminal: (listener: (terminal: TerminalLike) => void) => Subscription;
}

/** What an attach of a machine answers: a terminal that creds named, or no terminal (a refusal, a deadline, no creds MCP). */
export type AttachAnswer =
  | { readonly kind: 'opened'; readonly terminal: string }
  /** No terminal, and a retry may mend it (a deadline, a child of creds that ended). */
  | { readonly kind: 'failed' }
  /** No terminal, and no retry mends it (a refusal or decline, a cancel, no creds MCP, an older creds, a session that is gone): `sentence` says why. */
  | { readonly kind: 'stopped'; readonly sentence: string; readonly refused?: true };

/** Why a message is said: the tries ran out, or the session ended with a code that no retry would mend. */
export type SayWhy = 'gave-up' | 'ended' | 'stopped';

/** The host entry of a session: what a terminal's title cannot give (it holds the entry's NAME). */
export interface RowHost {
  readonly hostEntryId: string;
  /** The folder of the host entry ('' for none); `undefined` when it is not known. */
  readonly folder: string | undefined;
}

/** Who keeps the tabs of this window for its next start (`openTabs.ts`). */
export interface TabKeeper {
  readonly opened: (tab: OpenTab) => void;
  /** It is over for good. */
  readonly forget: (tab: OpenTab) => void;
  /** It ended by itself with an odd code: over, unless the window is going away too. */
  readonly forgetSoon: (tab: OpenTab) => void;
}

export interface ReconnectDeps {
  readonly window: TerminalWindow;
  readonly clock: Clock;
  /** Whether the row of `key` still shows the session `session` of the host entry `hostEntryId` (the tree's own answer): a saved entry that was edited keeps its key and is another session then. */
  readonly isSaved: (key: string, session: string, hostEntryId: string | undefined) => boolean;
  /** The attach of the node for the session of `key`, as the reconnect asks it (attach only). */
  readonly attach: (key: string) => Promise<AttachAnswer>;
  /** The one message after the last try, or after a close that is not a drop. */
  readonly say: (message: string, why: SayWhy, key?: string) => void;
  /** The host entry of the row of `key`: its id (a session is the same session when its host entry and its name are the same, whatever row shows it) and its folder, which is what tells two host entries of one name apart in a terminal's title; `undefined` when the row has no host entry id. */
  readonly hostOf: (key: string) => RowHost | undefined;
  /** The key of the row that now shows the session `session` of the host entry `hostEntryId`, or `undefined` when no row does. */
  readonly rowKeyOf: (hostEntryId: string, session: string) => string | undefined;
  /** Every host entry that creds lists: the terminal of another host entry of the same name is not taken for a tracked session's because only that one is tracked. */
  readonly hosts: () => readonly TitleHost[];
  /** Told which tabs are open and which are over; absent: nothing is kept. */
  readonly tabs?: TabKeeper;
  /** See `ReconnectOptions.aliveMs`. */
  readonly aliveMs?: number;
}

interface Tracked {
  /** The key of the row that shows the session now: it moves when only the row changes (`sessionsChanged`). */
  key: string;
  /** The host entry of the session, as the row said when it was attached; with the name it is the identity that outlives a change of the row key. */
  readonly host: RowHost | undefined;
  readonly machine: SessionReconnect;
  readonly label: string;
  /** The `terminal` of creds' last answer for this session. */
  terminal: string;
  /** Whether the open that made this terminal asked for Claude Code (a `start`); a reconnect never does. */
  started: boolean;
  /** The sentence of the last `stopped` attach, for the one message. */
  stoppedBecause: string;
  /** Counts the attaches by hand ({@link SessionsReconnector.attached}): an automatic attach that began before the latest one does not change the tracking when it answers. */
  handAttaches: number;
}

/** What two rows of one session share (its host entry and name); a session with no host entry id stands for its row. */
const identityOf = (key: string, tracked: Tracked): string => (tracked.host === undefined ? key : `${tracked.host.hostEntryId}/${tracked.label}`);

/** A tracked session as the title of a terminal can name it. */
interface Candidate extends TitleIdentity {
  readonly key: string;
  readonly tracked: Tracked;
}

const candidateOf = (key: string, tracked: Tracked): Candidate => ({ key, tracked, terminal: tracked.terminal, folder: tracked.host?.folder, hostEntryId: tracked.host?.hostEntryId });

/** The exit code of a closed terminal; 0 only when there is none (never read for a close that has no code: only a number is `failed`). */
const codeOf = (terminal: TerminalLike): number => terminal.exitStatus?.code ?? 0;

/** A close of a terminal held while the person's end of its row runs, with the count of attaches it was about. */
interface HeldClose {
  readonly tracked: Tracked;
  readonly terminal: TerminalLike;
  readonly attaches: number;
}

/** An end that neither the person nor the server's "no such session" explains. */
const isOdd = (kind: CloseKind, code: number): boolean => kind === 'no-signal' || (kind === 'failed' && code !== NO_SUCH_SESSION);

export class SessionsReconnector {
  private readonly machines = new Map<string, Tracked>();
  private readonly subscription: Subscription;
  /** The sessions (row keys) whose tmux session the person is ending: a close of their terminal meanwhile is the person's, so it starts no try and says nothing. */
  private readonly endingKeys = new Set<string>();
  /** A close of a terminal that came while the person's end of its row ran: read when the end answers. */
  private readonly heldCloses = new Map<string, HeldClose>();

  public constructor(private readonly deps: ReconnectDeps) {
    this.subscription = deps.window.onDidCloseTerminal((terminal) => { this.closed(terminal); });
  }

  /** The keys of the sessions that have a machine; a test reads it. */
  public tracked(): readonly string[] {
    return [...this.machines.keys()];
  }

  /** The state of a session's machine, or `undefined` when it has none. */
  public stateOf(key: string): ReturnType<SessionReconnect['state']> | undefined {
    return this.machines.get(key)?.machine.state();
  }

  /** The person attached the session (creds opened a terminal and named it): its machine starts, and the 30 s clock of "it held" with it. */
  public attached(key: string, session: string, terminal: string, started = false): void {
    const tracked = this.trackedFor(key, session, terminal);
    tracked.terminal = terminal;
    tracked.started = started;
    tracked.handAttaches += 1;
    tracked.machine.openedByPerson();
    this.keep(tracked, 'opened');
  }

  /** Tells the keeper of the tabs about a session that has a host entry. */
  private keep(tracked: Tracked, what: keyof TabKeeper): void {
    if (tracked.host !== undefined) {
      this.deps.tabs?.[what]({ hostEntryId: tracked.host.hostEntryId, sessionName: tracked.label });
    }
  }

  /**
   * The person is ending the tmux session of the row `key` (End, or Remove): until the returned function is called, a close of its terminal is read as the person's (no reconnect, no "ended" message). A
   * session that is still there afterwards (the end was declined or failed) is tracked as before.
   */
  public ending(key: string): (gone: boolean) => void {
    this.endingKeys.add(key);

    return (gone) => { this.endedOrNot(key, gone); };
  }

  /** The end of the row `key` came back: a close held while it ran is read now, as the person's when the session is gone, else as any close (a drop is followed again). */
  private endedOrNot(key: string, gone: boolean): void {
    const held = this.heldCloses.get(key);
    this.heldCloses.delete(key);
    if (!gone) {
      this.endingKeys.delete(key);
    }
    if (held !== undefined && this.stillThat(key, held)) {
      this.closedSession(key, held.tracked, held.terminal);
    }
    this.endingKeys.delete(key);
  }

  /** Whether a held close is still about what the row tracks: no newer attach (a late open, say) came while the end ran, and the row was not forgotten. */
  private stillThat(key: string, held: HeldClose): boolean {
    return this.machines.get(key) === held.tracked && held.tracked.handAttaches === held.attaches;
  }

  /** The tree was read again: a session that is no longer saved stops its tries; one that is saved under another row key (a creds entry came or went, the record stayed) is followed to that row. */
  public sessionsChanged(): void {
    for (const [key, tracked] of [...this.machines]) {
      if (!this.isSaved(key, tracked)) {
        this.followOrForget(key, tracked);
      }
    }
  }

  private isSaved(key: string, tracked: Tracked): boolean {
    return this.deps.isSaved(key, tracked.label, tracked.host?.hostEntryId);
  }

  private followOrForget(key: string, tracked: Tracked): void {
    const now = tracked.host === undefined ? undefined : this.deps.rowKeyOf(tracked.host.hostEntryId, tracked.label);
    if (now === undefined || this.machines.has(now)) {
      this.forget(key, tracked);

      return;
    }
    this.machines.delete(key);
    tracked.key = now;
    this.machines.set(now, tracked);
  }

  /** The window ends: every timer is cleared and no try is made again. */
  public dispose(): void {
    this.subscription.dispose();
    this.machines.forEach((tracked) => { tracked.machine.dispose(); });
    this.machines.clear();
  }

  private trackedFor(key: string, session: string, terminal: string): Tracked {
    const known = this.machines.get(key);
    if (known !== undefined) {
      return known;
    }
    const tracked: Tracked = {
      key, host: this.deps.hostOf(key), label: session, terminal, started: false, stoppedBecause: '', handAttaches: 0,
      machine: new SessionReconnect({
        clock: this.deps.clock, label: session, attach: () => this.attemptOf(tracked), onGiveUp: (message) => { this.deps.say(message, 'gave-up', tracked.key); },
        onStopped: () => { this.deps.say(stoppedMessage(session, tracked.stoppedBecause), 'stopped', tracked.key); },
        ...(this.deps.aliveMs === undefined ? {} : { aliveMs: this.deps.aliveMs }),
      }),
    };
    this.machines.set(key, tracked);

    return tracked;
  }

  /** The attach of a machine: its terminal's name is kept from the answer, so the next close is found under the name creds gave this time. */
  private async attemptOf(owner: Tracked): Promise<AttachResult> {
    const begun = owner.handAttaches;
    const answer = await this.deps.attach(owner.key);
    // The answer belongs to the tracking that asked: a session that was forgotten and made again has another object under the same key, and its counter may be at the same number.
    if (this.machines.get(owner.key) !== owner || answer.kind === 'failed' || this.handAttachedSince(owner, begun)) {
      return 'failed';
    }

    return this.recordAnswer(owner, answer);
  }

  private recordAnswer(tracked: Tracked, answer: Exclude<AttachAnswer, { kind: 'failed' }>): AttachResult {
    if (answer.kind === 'stopped') {
      tracked.stoppedBecause = answer.sentence;
      if (answer.refused === true) {
        this.keep(tracked, 'forget');
      }

      return 'stopped';
    }
    tracked.terminal = answer.terminal;
    tracked.started = false;

    return 'opened';
  }

  /** A person's attach since this try began owns the tracking now; the machine drops the answer of this try (its epoch moved), and so does the terminal name here. */
  private handAttachedSince(tracked: Tracked, begun: number): boolean {
    return tracked.handAttaches !== begun;
  }

  private forget(key: string, tracked: Tracked): void {
    tracked.machine.dispose();
    this.machines.delete(key);
  }

  /**
   * The session whose terminal this is. Of the names that fit, the longest wins (an entry named like the end of another's); two host entries that share a name and a session name have the same terminal text, and
   * their folders in the title tell them apart; what a title cannot decide is no session (`uniqueTitleMatch`), so a close is never taken for the wrong session's. Two rows of ONE session (one host entry, one
   * name) are one candidate.
   */
  private find(name: string): [string, Tracked] | undefined {
    const found = uniqueTitleMatch(name, this.candidates(), this.deps.hosts());

    return found === undefined ? undefined : [found.key, found.tracked];
  }

  /** The tracked sessions as a title can tell them apart: one candidate for each session (host entry and name); a session with no host entry id stands for its row. */
  private candidates(): readonly Candidate[] {
    const bySession = new Map<string, Candidate>();
    for (const [key, tracked] of this.machines) {
      const identity = identityOf(key, tracked);
      bySession.set(identity, bySession.get(identity) ?? candidateOf(key, tracked));
    }

    return [...bySession.values()];
  }

  private kindOf(key: string, tracked: Tracked, terminal: TerminalLike): CloseKind {
    const { code, reason } = terminal.exitStatus ?? { code: undefined };

    return classifyClose({ code, byShutdown: reason === EXIT_REASON_SHUTDOWN, byPerson: reason === EXIT_REASON_USER || this.endingKeys.has(key), removed: !this.isSaved(key, tracked) });
  }

  /** A close of a terminal, as the window's own event gives it; also what the confirmation of a record hands over when the close came before the session was armed. */
  public terminalClosed(terminal: TerminalLike): void {
    this.closed(terminal);
  }

  private closed(terminal: TerminalLike): void {
    const found = this.find(terminal.name);
    if (found === undefined) {
      return;
    }
    if (this.endingKeys.has(found[0])) {
      // While the person's end runs, the close waits for its answer: a drop during an end that creds declined is still followed.
      this.heldCloses.set(found[0], { tracked: found[1], terminal, attaches: found[1].handAttaches });

      return;
    }
    this.closedSession(found[0], found[1], terminal);
  }

  private closedSession(key: string, tracked: Tracked, terminal: TerminalLike): void {
    const kind = this.kindOf(key, tracked, terminal);
    tracked.machine.closed(kind);
    if (kind === 'failed') {
      this.deps.say(endedMessage(tracked.label, codeOf(terminal), tracked.started), 'ended', key);
    }
    if (kind !== 'drop') {
      this.over(tracked, kind, codeOf(terminal));
      this.forget(key, tracked);
    }
  }

  /** A session whose tab is over, told to the keeper of the tabs: not when the window itself goes away, and later when its process ended by an odd code (`openTabs.ts`); 1 is the server's "no such session". */
  private over(tracked: Tracked, kind: Exclude<CloseKind, 'drop'>, code: number): void {
    if (kind !== 'shutdown') {
      this.keep(tracked, isOdd(kind, code) ? 'forgetSoon' : 'forget');
    }
  }
}
