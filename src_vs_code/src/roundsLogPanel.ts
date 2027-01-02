import * as vscode from 'vscode';
import { LogRow, READING_HTML, roundsLogHtml } from './roundsLog';
import { DbTotals, EMPTY_TOTALS } from './roundsDb';
import { BusyHost } from './busyHost';
import { Push, PushLedger, Region } from './pushLedger';
import { LogCommand, logCommandOf, LogPageMessage, RoundsLogHooks, workFor } from './roundsLogMessages';
import { appliedTextControl, pushTextControlsTo } from './textControlsHost';
import { currentTextTone } from './textToneHost';
import { currentUiScale } from './uiScaleHost';
import { OWN } from './roundStores';
import type { LogPlace } from './logPlace';
import type { Filling } from './sessionFiles';
import { webviewNonce } from './webviewNonce';
import { NO_TEAM_PUSH, TeamPush } from './teamServerTab';

/** The databases above the table, and the one that the rows are of (issue #1256). */
export interface StoresPush {
  readonly token: string;
  /** Of the rows (`ShownStore.version`). */
  readonly version: number;
  readonly html: string;
}

const NO_STORES: StoresPush = { token: OWN, version: -1, html: '' };

/** Everything the page draws, region by region. One that is `undefined` is being read: its tab says so until it is there. */
export interface LogRegions {
  readonly rows: readonly LogRow[];
  /** Whether the session files that the rows come from are all read. */
  readonly filling: Filling;
  readonly usage: string | undefined;
  readonly spots: string | undefined;
  readonly totals: DbTotals | undefined;
  readonly consultations: string | undefined;
  readonly qconsults: string | undefined;
  readonly gates: string;
  readonly team: TeamPush;
  readonly stores: StoresPush;
}

const NOTHING: LogRegions = {
  rows: [], filling: 'reading', usage: undefined, spots: undefined, totals: undefined, consultations: undefined, qconsults: undefined, gates: '', team: NO_TEAM_PUSH, stores: NO_STORES,
};

/** What the page can ask the extension to do. Everything else is page state and never comes back. */

/**
 * How long the panel waits for the page to say it is listening before assuming it is.
 *
 * <p>Long enough that a slow machine is not mistaken for a broken page, short enough that a person
 * who opened the log does not sit in front of an empty tab wondering.</p>
 */
const ASSUME_READY_MS = 5_000;

/**
 * The rounds log page: one webview panel per window, reused while open.
 *
 * <p>The provider only ever PUSHES data. Sorting, filtering, searching, the date range and
 * expanding a row are the page's own state, and nothing about them comes back here — which is
 * deliberate, and the lesson of the sidebar's disclosures: a page state that round-trips through
 * the extension host is a page state that can be re-applied by a patch and fire its own event
 * again. The things that DO come back are commands: choose a spending
 * window, forget a vendor's spending, close a consultation — and one word, `ready`.</p>
 *
 * <p>A push happens only when the rows or a region actually changed.
 * The watcher ticks every five seconds whether or not anything did, and a page re-rendering its
 * table for nothing would drop the scroll position of somebody reading it.</p>
 */
export class RoundsLogPanel {
  private panel: vscode.WebviewPanel | undefined;

  /**
   * What the page has actually been TOLD, rather than what was sent at it.
   *
   * <p>It was three `last…` strings assigned BEFORE a `void postMessage(…)`, so a message the page
   * never received was recorded as delivered and every later tick found nothing changed and sent
   * nothing. That is what emptied the blind-spot tab and the accepted/rejected counts on
   * 2026-09-08: the first paint is database-free by design, and the push that fills it in was the
   * one that went missing.</p>
   */
  private readonly ledger = new PushLedger();

  /** The newest of everything, so a page that says `ready` can be answered from here. */
  private latest: LogRegions = NOTHING;

  /** Where the map of the gates wants the page to go: told once, after the rows, as soon as the page listens. */
  private place: LogPlace | undefined;

  /** What stops this page's own clock (`teamUsagePoll.ts`), while it runs. */
  private stopClock: (() => void) | undefined;

  /**
   * The belt to the handshake's braces.
   *
   * <p>A page whose script throws before attaching its listener never says `ready`, and gating every
   * push on that word would leave such a page empty for ever with nothing anywhere saying why. So
   * after this long the panel assumes it is listening and pushes anyway — which is exactly what it
   * did before this change, and therefore no worse. Raised as blocking by two reviewers.</p>
   */
  private assumeReadyIn: NodeJS.Timeout | undefined;

  /** Posts, in order. Two are in flight whenever a tick meets the forced answer to `ready`. */
  private inFlight: Promise<void> = Promise.resolve();

  constructor(private readonly hooks: RoundsLogHooks) {}

  /** Whether anybody is looking. When nobody is, the tick reads nothing for this page. */
  get isOpen(): boolean {
    return this.panel !== undefined;
  }

  show(regions: LogRegions): void {
    if (this.panel !== undefined) {
      this.panel.reveal();
      this.update(regions, true);
      return;
    }
    const panel = vscode.window.createWebviewPanel(
      'coaiRoundsLog',
      'ConnectOtherAIs — Review rounds',
      vscode.ViewColumn.Active,
      // Kept alive while hidden behind another tab: the sort, the filters and the search text are
      // page state, and a page that is torn down when it is not visible loses them every time.
      // `enableFindWidget` is the whole of Ctrl+F — a table built to be searched had no find bar.
      {
        enableScripts: true,
        retainContextWhenHidden: true,
        enableFindWidget: true,
        localResourceRoots: [],
      },
    );
    this.panel = panel;
    const { rows, filling, usage, spots, totals, consultations, qconsults, stores } = regions;
    panel.webview.html = roundsLogHtml(
      rows, webviewNonce(), usage, spots, totals,
      { consultations, qconsults, text: { size: currentUiScale(), tone: currentTextTone() }, store: stores.token, filling });
    this.latest = regions;
    this.rebuilt();

    const text = pushTextControlsTo(panel.webview);
    const busy = this.listen(panel);
    const seen = panel.onDidChangeViewState((event) => { this.hooks.onVisible(event.webviewPanel.visible); });
    panel.onDidDispose(() => {
      busy.dispose();
      text.dispose();
      seen.dispose();
      this.closed();
    });
  }

  /** The page went away: nothing it was told still holds, and what ran while it was open stops. */
  private closed(): void {
    this.panel = undefined;
    this.place = undefined;
    this.clearAssumption();
    this.ledger.rebuilt();
    this.stopClock?.();
    this.stopClock = undefined;
    // What the closed page was told about the company goes with it: a page opened later learns admin status from the
    // next push, never from the last one somebody saw (the own review of epic 1).
    this.latest = { ...this.latest, team: NO_TEAM_PUSH };
  }

  /**
   * Start something that runs for as long as this page is open — its own clock — once per page, stopped when it closes.
   * `start` returns the function that stops it. Nothing starts while no page is open.
   */
  whileOpen(start: () => () => void): void {
    if (this.panel !== undefined && this.stopClock === undefined) {
      this.stopClock = start();
    }
  }

  /**
   * Hears the page, and answers it with what is running: the page's busy mark
   * (E1). One `BusyHost` per open page, made with it and settled — by the
   * caller's dispose — when it closes.
   */
  private listen(panel: vscode.WebviewPanel): BusyHost {
    const busy = new BusyHost({ post: (message) => { void panel.webview.postMessage(message); } });
    panel.webview.onDidReceiveMessage((message: LogPageMessage) => {
      if (!appliedTextControl(message, 'review rounds page')) {
        // `ready` is answered with what is running AND goes on to the ledger, which needs it as much.
        busy.heard(message);
        this.received(logCommandOf(message), (work) => busy.track(message, work));
      }
    });

    return busy;
  }

  /** Pushes what changed — the rows, a tab, or all of it — and nothing when nothing did. */
  update(regions: LogRegions, force = false): void {
    if (this.panel === undefined) {
      return;
    }
    this.latest = regions;
    void this.pushAll(force);
  }

  /** Opens the page at a place (issue #1274). A page that does not listen yet goes there when it does. */
  goTo(place: LogPlace): void {
    this.place = place;
    void this.pushAll(false);
  }

  /** The *Gates* tab alone, from listings that landed. */
  showGates(html: string): void {
    this.latest = { ...this.latest, gates: html };
    void this.pushAll(false);
  }

  /** Whether the page draws (or is about to draw) exactly these rows, so that only the cards above them may have changed. */
  holds({ token, version }: StoresPush): boolean {
    return this.latest.stores.token === token && this.latest.stores.version === version;
  }

  /** The cards of the databases alone. */
  showStores(stores: StoresPush): void {
    this.latest = { ...this.latest, stores };
    void this.pushAll(false);
  }

  /**
   * What one opened row was told.
   *
   * <p>Sent OUTSIDE the ledger on purpose: the ledger exists so a region is not re-sent when nothing
   * about it changed, and this is not a region — it is the answer to a question the page asked a
   * moment ago, addressed to one row by its key.</p>
   */
  async tell(key: string, store: string, state: string, findings: readonly unknown[], orders?: unknown): Promise<void> {
    const panel = this.panel;
    if (panel === undefined) {
      return;
    }
    try {
      // `orders` only when the server sent them (issue #131) — an older server or a round recorded
      // before them sends none, and the page draws no block for that or for an empty list.
      await panel.webview.postMessage({ type: 'found', id: key, store, state, findings, ...(orders === undefined ? {} : { orders }) });
    } catch (reason: unknown) {
      // The row stays on "Reading…" until the person closes and opens it, which asks again. Silence
      // here would be the blank this whole change exists to end.
      console.error('ConnectOtherAIs: the rounds log did not take one round\'s findings', reason);
    }
  }

  /**
   * One decided message, acted on.
   *
   * <p>`ready` is the load-bearing one: the page's script is running and its listeners are attached,
   * so a push can now actually be RECEIVED. Until this word one is accepted by VS Code and delivered
   * to nobody — `postMessage` answers true for a webview that merely exists, and one exists from the
   * moment `webview.html` is assigned.</p>
   */
  private received(command: LogCommand, track: (work: () => Promise<void>) => Promise<void>): void {
    if (command.kind === 'ready') {
      this.ledger.ready();
      this.clearAssumption();
      void this.pushAll(true);

      return;
    }
    // Every other command is work the host does for the page — under its busy mark, which settles when the work ends
    // (`workFor` says which hook, E1).
    const work = workFor(command, this.hooks);
    if (work !== undefined) {
      void track(work);
    }
  }

  /** A page was built: it has been told nothing, and it has not yet said it is listening. */
  private rebuilt(): void {
    this.ledger.rebuilt();
    this.clearAssumption();
    this.assumeReadyIn = setTimeout(() => {
      // A catch-all at the outermost edge of a detached execution, per `reliability.md`: nothing is
      // above this frame, so a throw here would be an unhandled rejection in the extension host and
      // would leave the panel believing it had started pushing. (gemini and local, the code round.)
      try {
        console.warn('ConnectOtherAIs: the rounds log never said it was ready; pushing at it anyway');
        this.ledger.assumeListening();
        void this.pushAll(true);
      } catch (reason: unknown) {
        console.error('ConnectOtherAIs: the rounds log fallback push failed', reason);
      }
    }, ASSUME_READY_MS);
  }

  private clearAssumption(): void {
    if (this.assumeReadyIn !== undefined) {
      clearTimeout(this.assumeReadyIn);
      this.assumeReadyIn = undefined;
    }
  }

  /**
   * Send each region the page does not already hold, and record only what arrived.
   *
   * <p>SERIALISED, because two pushes are in flight whenever an ordinary tick meets the forced
   * answer to `ready` — and an older one resolving second would otherwise record content the page
   * does not have. The ledger refuses a stale generation; this keeps the posts themselves in
   * order.</p>
   */
  private async pushAll(force: boolean): Promise<void> {
    this.inFlight = this.inFlight
      .then(() => this.pushEach(force))
      // Never silently, per `coding-style.md`: a region that failed to build its message is left
      // unrecorded and retried on the next tick, but a page stuck stale with nothing anywhere saying
      // why is the shape of the defect this file exists for. (codex and gemini, the code round.)
      .catch((reason: unknown) => {
        console.error('ConnectOtherAIs: a rounds log push failed', reason);
      });

    return this.inFlight;
  }

  private async pushEach(force: boolean): Promise<void> {
    const { rows, filling, totals = EMPTY_TOTALS, gates, team, stores } = this.latest;
    // A tab that is being read is told so, and never sent empty: an empty push would wipe the words off it.
    const [usage, spots, consultations, qconsults] = [this.latest.usage, this.latest.spots, this.latest.consultations, this.latest.qconsults].map((html) => html ?? READING_HTML) as [string, string, string, string];
    // With the name of their database: the page empties a tab when another one is chosen, also when both say the same, and takes nothing of a database that it does not show.
    const ofStore = (type: Region, html: string): { readonly content: string; readonly message: () => unknown } => ({ content: `${stores.token}\n${html}`, message: () => ({ type, html, store: stores.token }) });
    // A RECORD over `Region` rather than a list: adding a region to the union without giving it a
    // push here is then a compile error rather than a region that silently never updates.
    // (gemini, the code round.)
    const regions: Record<Region, { readonly content: string; readonly message: () => unknown }> = {
      rows: {
        // The databases travel WITH the rows: the name above the table and the rows in it can never be of two databases.
        content: `${stores.token}\n${filling}\n${payloadOf(rows)}`,
        message: () => ({ type: 'rows', rows, filling, store: stores.token, stores: stores.html }),
      },
      cards: { content: `${stores.token}\n${stores.html}`, message: () => ({ type: 'cards', store: stores.token, stores: stores.html }) },
      usage: { content: usage, message: () => ({ type: 'usage', html: usage }) },
      spots: ofStore('spots', spots),
      consultations: ofStore('consultations', consultations),
      // The Questions tab (S4).
      qconsults: ofStore('qconsults', qconsults),
      // The Gates tab (issue #1228).
      gates: { content: gates, message: () => ({ type: 'gates', html: gates }) },
      // The Team server tab (1.3): its admin flag, its toolbar's state and its pieces.
      team: { content: JSON.stringify(team), message: () => ({ type: 'team', ...team }) },
      // The page is painted before the database is read, so the line under the table opens on
      // nothing. This is what fills it in. It used to be recorded in `latest` and pushed nowhere,
      // which left the whole SQL-totals line permanently empty. (Code round, CodeRabbit.)
      totals: {
        content: JSON.stringify(totals),
        message: () => ({ type: 'totals', totals }),
      },
    };

    for (const region of Object.keys(regions) as Region[]) {
      const push = this.ledger.next(region, regions[region].content, force);
      if (push !== undefined) {
        await this.send(push, regions[region].message());
      }
    }
    await this.sendPlace();
  }

  private async sendPlace(): Promise<void> {
    const { place, panel } = this;
    if (place !== undefined && panel !== undefined && this.ledger.isListening) {
      this.place = undefined;
      await panel.webview.postMessage({ type: 'goto', place });
    }
  }

  /**
   * One post, and the truth about whether it landed.
   *
   * <p>A rejection is a failure like any other — a webview disposed mid-push answers that way — and
   * it must leave the region UNRECORDED so the next tick sends it again, rather than becoming an
   * unhandled rejection that says nothing to anybody.</p>
   */
  private async send(push: Push, message: unknown): Promise<void> {
    const panel = this.panel;
    if (panel === undefined) {
      return;
    }

    try {
      this.ledger.settle(push, await panel.webview.postMessage(message));
    } catch (reason: unknown) {
      // Logged, not swallowed: a disposed webview is the ordinary case and says nothing new, but any
      // other reason for a region going stale has to be findable. (codex, the code round.)
      console.error(`ConnectOtherAIs: the rounds log did not take its ${push.region}`, reason);
      this.ledger.settle(push, false);
    }
  }
}

/**
 * What "changed" means for the table: the serialised rows.
 *
 * <p>A running round's `seconds` advances every tick by construction, so while something runs the
 * page is pushed every five seconds — which is right, that is the number somebody is watching.
 * When nothing runs, the payload is stable and nothing is sent.</p>
 */
function payloadOf(rows: readonly LogRow[]): string {
  return JSON.stringify(rows);
}
