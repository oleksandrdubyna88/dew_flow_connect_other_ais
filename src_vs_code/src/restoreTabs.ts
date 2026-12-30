import type { Clock } from './credsMcpSession';
import { tabKey, type OpenTab, type OpenTabs } from './openTabs';
import type { CommandResult } from './sessionCommands';
import type { SayWhy } from './sessionsReconnector';

/**
 * Attaches the SSH sessions again that were open in this window before it was reloaded or restarted (issue #1221): one pass for each start of the window. No import of `vscode`: everything it needs is a port.
 *
 * <p><b>Why it can make no storm of dialogs and none of retries.</b></p>
 * <ul>
 *   <li>Every attach goes through the window's one lane (`sessionsLane.ts`), so at most ONE call, and so one creds dialog, stands at any time.</li>
 *   <li>Each host is a chain of its own: its next session is asked only when the one before has opened and held for {@link HOLD_S} seconds. A 12-hour answer for the host covers the rest of the chain; a host that
 *       cannot be reached has ONE tab that tries (its own reconnect, with its own limit), not all of them.</li>
 *   <li>A decline ends the chain of that host; an unanswered dialog ends the whole pass, because creds keeps the dialog. Nothing that ended is asked again in this window, and there is no second pass.</li>
 *   <li>creds is looked at seven times at most, with the waits of {@link READY_WAITS_MS} between, and a look never asks the person.</li>
 * </ul>
 *
 * <p>What was declined or not answered is forgotten; what was never asked stays remembered for the next start. All of it is named in ONE notice at the end; a success says nothing.</p>
 */

/** The waits before creds is looked at again while it is not ready: seven looks, with two minutes of waits (the start of creds and the read of its list come on top). */
export const READY_WAITS_MS: readonly number[] = [2_000, 4_000, 8_000, 16_000, 30_000, 60_000];

/** How long (in seconds) a tab must stay connected before the next session of its host is asked. */
export const HOLD_S = 3;

/** The wait before the one more round for a session that creds refused as busy, after the lane's own tries: creds counts five dialogs in 60 seconds. */
export const BUSY_AGAIN_MS = 30_000;

const SECOND_MS = 1_000;

/** What the window shows of a remembered session now. */
export type Look =
  /** Its tab is open here already. */
  | 'open'
  /** It has a row and a host entry: it can be attached. */
  | 'attach'
  /** It has a row, and creds lists no host entry for it. */
  | 'no-host'
  /** It has no row any more: the person removed it. */
  | 'gone';

/** Where the terminal of an answered open is: in this window, ended already, or in another window. */
export type Where = 'here' | 'ended' | 'elsewhere';

export interface RestorePorts {
  readonly tabs: Pick<OpenTabs, 'list' | 'has' | 'forget'>;
  readonly clock: Pick<Clock, 'setTimeout'>;
  /** One look at creds: `undefined` when this window's creds answers and lists a host entry, else the sentence that says why not. */
  readonly notReady: () => Promise<string | undefined>;
  readonly look: (tab: OpenTab) => Look;
  /**
   * The attach-only call of the session, in the lane. `turn` is asked each time the call is about to be sent, a busy retry included: `false` sends nothing. `answered` is told each answer BEFORE the lane is free for the
   * next call: an answer that ends the pass must reach it before the call of another host, which waits in the lane already, is sent. `undefined`: nothing was sent (that, or the person's own call of the session runs).
   */
  readonly attach: (tab: OpenTab, turn: () => boolean, answered: (result: CommandResult) => void) => Promise<CommandResult | undefined>;
  /** Tracks the open tab as after a click; a tab that was open already has no result. */
  readonly track: (tab: OpenTab, result?: CommandResult) => Where;
  /** The session as the notice names it. */
  readonly label: (tab: OpenTab) => string;
  /** The phase of the session's reconnect; `undefined` when it has none (its tab was closed, or it ended). */
  readonly phase: (tab: OpenTab) => string | undefined;
  /** The one notice at the end. */
  readonly say: (message: string) => void;
  /** Whether the window that began the pass is still the window. */
  readonly live: () => boolean;
}

/** How the chain of a host goes on after a session: the next one, or no more of this host. */
type Next = 'next' | 'end-host';

const ELSEWHERE = 'creds opened it in another window of the editor';
const NO_HOST = 'creds does not list its host entry any more';
const ENDED = 'it ended at once: the server may not have this session any more';
const LOST = 'its server could not be reached';
const STOPPED = 'creds did not open it again after its connection was lost';
const NOT_ASKED = 'not asked for this time, and tried again at the next start of this window';

/** The one notice: the sessions that did not come back, by the reason. */
function messageOf(missed: ReadonlyMap<string, { readonly label: string; readonly why: string }>): string {
  const all = [...missed.values()];
  const parts = [...new Set(all.map((one) => one.why))].map((why) => `${all.filter((one) => one.why === why).map((one) => one.label).join(', ')}: ${why.replace(/\.$/u, '')}.`);

  return `${parts.join(' ')} “Attach” on its row opens a session by hand.`;
}

export class RestoreTabs {
  private started = false;
  /** The whole pass is over: what waits in the lane is not sent. */
  private over = false;
  /** The sessions that did not come back, by their key: each is named once, with the first reason. */
  private readonly missed = new Map<string, { readonly label: string; readonly why: string }>();
  /** The sessions whose tab must hold now, with what its reconnect said meanwhile (`''`: nothing yet). */
  private readonly holding = new Map<string, SayWhy | ''>();

  public constructor(private readonly ports: RestorePorts) {}

  /** The one pass of this window; a later call does nothing. */
  public async run(): Promise<void> {
    if (!this.started && this.ports.tabs.list().length > 0) {
      this.started = true;
      await this.pass();
    }
  }

  private async pass(): Promise<void> {
    const problem = await this.waitForCreds();
    if (problem === undefined) {
      await this.all();
    }
    if (this.ports.live()) {
      this.sayMissed(problem ?? NOT_ASKED);
    }
  }

  /** The one notice: what was missed on the way, and `why` for every other remembered session that has no tab. */
  private sayMissed(why: string): void {
    this.miss(this.ports.tabs.list().filter((tab) => this.hasNoTab(tab)), why);
    if (this.missed.size > 0) {
      this.ports.say(messageOf(this.missed));
    }
  }

  /** Whether a message of the reconnect is about a tab that this pass is bringing back: then it is said in the one notice, not by itself. */
  public took(tab: OpenTab | undefined, why: SayWhy): boolean {
    const mine = tab !== undefined && this.holding.has(tabKey(tab));
    if (mine) {
      this.holding.set(tabKey(tab), why);
    }

    return mine;
  }

  private async waitForCreds(): Promise<string | undefined> {
    let problem = await this.ports.notReady();
    for (const wait of READY_WAITS_MS) {
      if (problem === undefined || !this.ports.live()) {
        return problem;
      }
      await this.sleep(wait);
      problem = await this.ports.notReady();
    }

    return problem;
  }

  /** Every host at once, each its own chain: the lane keeps their calls one after another. */
  private async all(): Promise<void> {
    const tabs = this.ports.tabs.list();
    const hosts = [...new Set(tabs.map((tab) => tab.hostEntryId))];
    await Promise.all(hosts.map((id) => this.host(tabs.filter((tab) => tab.hostEntryId === id))));
  }

  private async host(tabs: readonly OpenTab[]): Promise<void> {
    for (const tab of tabs) {
      if (await this.one(tab) !== 'next') {
        return;
      }
    }
  }

  private async one(tab: OpenTab): Promise<Next> {
    if (!this.goesOn() || !this.ports.tabs.has(tab)) {
      return 'next';
    }
    const look = this.ports.look(tab);

    return look === 'attach' ? this.attach(tab) : this.without(tab, look);
  }

  private goesOn(): boolean {
    return !this.over && this.ports.live();
  }

  /** A session that needs no call: open already, removed by the person, or with no host entry. */
  private without(tab: OpenTab, look: Exclude<Look, 'attach'>): Next {
    if (look === 'open') {
      this.ports.track(tab);

      return 'next';
    }
    if (look === 'no-host') {
      this.miss([tab], NO_HOST);
    }
    this.ports.tabs.forget(tab);

    return 'next';
  }

  private async attach(tab: OpenTab): Promise<Next> {
    const result = await this.asked(tab);
    if (result === undefined) {
      return 'next';
    }

    return result.opened === true ? this.opened(tab, result) : this.failed(tab, result);
  }

  /** The call, with one more round for a busy answer. */
  private async asked(tab: OpenTab): Promise<CommandResult | undefined> {
    const turn = (): boolean => this.goesOn() && this.canAsk(tab);
    const first = await this.ports.attach(tab, turn, this.endsPass);
    if (first?.busy !== true) {
      return first;
    }
    await this.sleep(BUSY_AGAIN_MS);

    return this.ports.attach(tab, turn, this.endsPass);
  }

  /** An answer after which nobody else is asked: creds keeps an unanswered dialog on the screen, and one that is not there, is too old or stopped does not answer the next call either. */
  private readonly endsPass = (result: CommandResult): void => {
    const goesOn = result.opened === true || result.busy === true || result.refused === 'refused';
    this.over = this.over || !goesOn;
  };

  /** Still remembered, still without a tab, and nothing else is attaching it. */
  private canAsk(tab: OpenTab): boolean {
    return this.ports.tabs.has(tab) && this.ports.look(tab) === 'attach' && this.ports.phase(tab) === undefined;
  }

  private async opened(tab: OpenTab, result: CommandResult): Promise<Next> {
    this.holding.set(tabKey(tab), '');
    const where = this.ports.track(tab, result);
    const next = where === 'here' ? await this.held(tab) : this.notHere(tab, where);
    this.holding.delete(tabKey(tab));

    return next;
  }

  private notHere(tab: OpenTab, where: Exclude<Where, 'here'>): Next {
    if (where === 'elsewhere') {
      return this.endPass(tab, ELSEWHERE);
    }
    this.miss([tab], ENDED);
    this.ports.tabs.forget(tab);

    return 'next';
  }

  /** Waits until the tab has stayed connected for {@link HOLD_S} seconds, or is over. A tab that lost its connection is waited for as long as its own reconnect tries. */
  private async held(tab: OpenTab): Promise<Next> {
    let alive = 0;
    while (alive < HOLD_S && this.trying(tab)) {
      await this.sleep(SECOND_MS);
      alive = this.ports.phase(tab) === 'alive' ? alive + 1 : 0;
    }

    return this.afterHold(tab, this.holding.get(tabKey(tab)));
  }

  private trying(tab: OpenTab): boolean {
    return this.ports.live() && this.ports.phase(tab) !== undefined && this.holding.get(tabKey(tab)) === '';
  }

  /** What the reconnect said while the tab was held decides: nothing (it holds, or the person closed it), an end by the server, or a lost connection that no try mended. */
  private afterHold(tab: OpenTab, said: SayWhy | '' | undefined): Next {
    if (said === 'ended') {
      this.miss([tab], ENDED);

      return 'next';
    }

    return said === 'gave-up' || said === 'stopped' ? this.lost(tab, said) : 'next';
  }

  /** The connection of a tab was lost and its reconnect ended: the host is left alone. When creds refused the reconnect, the tab is forgotten already, and so is the rest of its host. */
  private lost(tab: OpenTab, said: 'gave-up' | 'stopped'): Next {
    this.miss([tab], said === 'stopped' ? STOPPED : LOST);
    if (!this.ports.tabs.has(tab)) {
      this.forgetHost(tab, STOPPED);
    }

    return 'end-host';
  }

  private failed(tab: OpenTab, result: CommandResult): Next {
    if (result.refused === undefined) {
      return this.endPass(tab, result.sentence);
    }
    this.forgetHost(tab, result.sentence);

    return 'end-host';
  }

  /** The pass is over; what is still remembered stays for the next start. */
  private endPass(tab: OpenTab, why: string): Next {
    this.over = true;
    this.miss([tab], why);

    return 'end-host';
  }

  /** The person (or creds) said no: the remembered sessions of this host that have no tab are not brought back, by a later start either. */
  private forgetHost(tab: OpenTab, why: string): void {
    const rest = this.ports.tabs.list().filter((one) => one.hostEntryId === tab.hostEntryId && this.hasNoTab(one));
    this.miss(rest, why);
    rest.forEach((one) => { this.ports.tabs.forget(one); });
  }

  /** Whether a session has no tab here and no reconnect that may bring one. */
  private hasNoTab(tab: OpenTab): boolean {
    return this.ports.look(tab) !== 'open' && this.ports.phase(tab) === undefined;
  }

  private miss(tabs: readonly OpenTab[], why: string): void {
    for (const tab of tabs.filter((one) => !this.missed.has(tabKey(one)))) {
      this.missed.set(tabKey(tab), { label: this.ports.label(tab), why });
    }
  }

  private sleep(ms: number): Promise<void> {
    return new Promise((resolve) => { this.ports.clock.setTimeout(resolve, ms); });
  }
}
