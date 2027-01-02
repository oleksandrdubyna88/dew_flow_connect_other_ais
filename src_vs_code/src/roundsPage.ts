import * as vscode from 'vscode';
import { gateLogHtml } from './gateLog';
import { notReadRegion, regionNow, regionOr } from './logRegions';
import type { PanelProvider } from './panelProvider';
import { qconsultLogHtml } from './qconsultLog';
import type { ShownStore } from './roundStores';
import { storesHtml } from './roundStoresHtml';
import { standIns } from './roundStoreRead';
import { parseSession, type SessionFile } from './rounds';
import type { DbLog } from './roundsDb';
import { blindSpotsHtml, chatRows, type LogRow, mergedRows, rowsFrom } from './roundsLog';
import type { LogRegions, RoundsLogPanel, StoresPush } from './roundsLogPanel';
import { type FileStamp, type Filling, SessionFiles } from './sessionFiles';
import { type Known, type SlowRead, SlowReads } from './slowReads';
import { NO_TEAM_PUSH, type TeamPush } from './teamServerTab';

/**
 * What the Review rounds page is filled from (issue #1291).
 *
 * <p>The page used to be made after every session file, the ledger, the price lists and two processes had answered, one after another. Now
 * {@link RoundsPage.draw} builds it from what is known, waits for nothing, and each read lands in its own place. The session files are kept by
 * {@link SessionFiles}; the other reads are {@link SlowReads}, like those of the panel.</p>
 */

/** A file, a process that reads the database, the counts of the rounds: the longest of them has a limit of 20 s of its own. */
const LIMIT_MS = 25_000;

/** How often the session files are looked at while Team servers answer. */
const FILES_EVERY_MS = 60_000;
/** The same when somebody comes back to the page. */
const SEEN_EVERY_MS = 30_000;

/** The time of a round that runs goes on in steps of this, so that two landings close together do not send every row twice. */
const RUNS_MS = 5_000;

/** What a press changes. */
export type Pressed = 'log' | 'usage' | 'consults';

export class RoundsPage {
  private readonly reads: SlowReads;
  private readonly files: SessionFiles;
  /** How often the window's own log was read, and how often a price list was fetched: what hangs on them is asked again then. */
  private logs = 0;
  private priceLists = 0;
  /** The number of the page: a new one begins with its own period and choice of consultations, and shows none of the last one's. */
  private pages = 0;
  /** How often a round of it ended since. A log that was asked for before that does not have the round. */
  private ended = 0;
  /** The newest round of the window's own database, when it was last looked at. */
  private newest: string | undefined;

  /** `own` is the data folder of this window. */
  constructor(private readonly log: RoundsLogPanel, private readonly panel: PanelProvider, private readonly own: () => string) {
    this.reads = new SlowReads({ repaint: () => { this.draw(); } });
    this.files = new SessionFiles({ ...sessionDisk, folder: own, changed: () => { this.reads.repaintSoon(); } });
  }

  /** The page, opened or brought forward, with what is known. */
  show(): void {
    this.newest = undefined;
    if (!this.log.isOpen) {
      this.pages += 1;
      this.panel.consults.reset();
    }
    void this.files.look();
    this.log.show(this.regions(true));
  }

  /** An open page again, from what is known. Waits for nothing. */
  draw(afresh = false): void {
    if (this.log.isOpen) {
      this.log.update(this.regions(afresh));
    }
  }

  /** A Team server answered: the spending has its figures, and a round that runs may have gone on. */
  teamAnswered(): void {
    if (this.log.isOpen) {
      this.draw(true);
      this.files.lookIfDue(FILES_EVERY_MS);
    }
  }

  /** The page is in front again. */
  seen(): void {
    this.files.lookIfDue(SEEN_EVERY_MS);
  }

  /** A press changed what these say: they are read again. Ends when they answered or ran out of time, so the press is busy for as long as that. */
  async refresh(...pressed: readonly Pressed[]): Promise<void> {
    if (this.log.isOpen) {
      this.draw(); // a tab that nobody has asked for yet is asked now
      await this.reads.refresh(...pressed);
      this.draw();
      await this.rebuilt(pressed);
    }
  }

  /** The Consultations tab is built from the log, so another log asks for it again. */
  private async rebuilt(pressed: readonly Pressed[]): Promise<void> {
    if (pressed.includes('log')) {
      await this.reads.settled('consults');
      this.draw();
    }
  }

  /** An answer about the databases: the cards alone, unless the rows are other ones now. */
  storesLanded(): void {
    if (this.log.isOpen) {
      const shown = this.panel.roundStores.shown();
      const now = this.cards(shown);
      (this.log.holds(now) ? () => { this.log.showStores(now); } : () => { this.draw(true); })();
      this.followNewest(shown);
    }
  }

  /** The Gates tab alone, from the listings that the provider holds. */
  showGates(): void {
    if (this.log.isOpen) {
      this.log.showGates(this.gates());
    }
  }

  dispose(): void {
    this.reads.dispose();
  }

  /** A round of the window's own database ended since the last look: its row is read. Nobody else says so, and the log of a moment ago does not have it. */
  private followNewest({ read, store }: ShownStore): void {
    const before = this.newest;
    if (read !== undefined || before === store.newest) {
      return;
    }
    this.newest = store.newest;
    if (before !== undefined) {
      this.ended += 1;
      this.panel.forgetRoundsLog();
      this.draw(true);
      void this.files.look();
    }
  }

  // ---- what is known, region by region

  private regions(afresh: boolean): LogRegions {
    const shown = this.panel.roundStores.shown();
    const log = this.logOf(shown, afresh);
    const { rows, filling } = this.rounds(shown, log.value, afresh);

    return {
      rows,
      filling,
      usage: this.usage(afresh),
      spots: ofLog(log, 'blind-spot', (known) => blindSpotsHtml(known, this.panel.spotsPeriod())),
      totals: log.value?.totals,
      consultations: this.consultations(shown, log, afresh),
      // What `--log` carried of question_consults: none from an older server, which is an empty tab.
      qconsults: ofLog(log, 'questions', (known) => qconsultLogHtml(known.questions ?? [])),
      gates: this.gates(),
      team: teamRegion(this.panel),
      stores: this.cards(shown),
    };
  }

  /** Every row the page has: the review rounds and the conversations, priced by one rule, in one table, newest first. */
  private rounds(shown: ShownStore, log: DbLog | undefined, afresh: boolean): { readonly rows: readonly LogRow[]; readonly filling: Filling } {
    const { sessions, ledger, filling } = this.sessions(shown, log, afresh);
    this.reads.look(this.pricesRead(), afresh);
    const priceOf = this.panel.priceOfModel();
    const chat = this.reads.look({ name: 'chat', key: this.own(), limitMs: LIMIT_MS, ttlMs: 0, read: () => this.panel.chatLines() }, afresh).value ?? [];

    return { rows: mergedRows(rowsFrom(sessions, Math.floor(Date.now() / RUNS_MS) * RUNS_MS, priceOf, ledger, log, this.panel.vendorIds()), chatRows(chat, priceOf)), filling };
  }

  /** The rounds of the shown database. Another folder's answer brings them with it, and the ledger here knows nothing of them. */
  private sessions({ read }: ShownStore, log: DbLog | undefined, afresh: boolean): { readonly sessions: readonly SessionFile[]; readonly ledger: Awaited<ReturnType<PanelProvider['usageLines']>>; readonly filling: Filling } {
    if (read !== undefined) {
      return { sessions: read.sessions, ledger: [], filling: '' };
    }
    this.files.lookOnce();
    const { sessions, filling } = this.files.state();
    const ledger = this.reads.look({ name: 'ledger', key: this.own(), limitMs: LIMIT_MS, ttlMs: 0, read: () => this.panel.usageLines() }, afresh);

    return { sessions: filling === '' ? sessions : [...sessions, ...standIns(log, sessions)], ledger: ledger.value ?? [], filling };
  }

  private logOf({ read, token }: ShownStore, afresh: boolean): Known<DbLog> {
    return read === undefined
      ? this.reads.look({ name: 'log', key: token, also: String(this.ended), limitMs: LIMIT_MS, ttlMs: 0, read: () => this.ownLog() }, afresh)
      : { value: read.log, reading: false };
  }

  /** The window's own log; with the whole rows of its rounds only while they stand in for files. */
  private async ownLog(): Promise<DbLog> {
    const log = await this.panel.roundsLog(this.files.state().filling !== '');
    this.logs += 1;

    return log;
  }

  private usage(afresh: boolean): string | undefined {
    return regionOf('spending', this.reads.look({ name: 'usage', key: this.own(), also: String(this.priceLists), limitMs: LIMIT_MS, ttlMs: 0, read: () => regionOr('spending', () => this.panel.usageTab()) }, afresh));
  }

  /** The Consultations tab, built from a log: asked again when that is another one. */
  private consultations({ token, version }: ShownStore, log: Known<DbLog>, afresh: boolean): string | undefined {
    const known = log.value;
    if (known === undefined) {
      return regionOf('consultations', { value: undefined, reading: log.reading });
    }
    const read: SlowRead<string> = {
      name: 'consults', key: `${this.pages}:${token}`, also: `${version}:${this.logs}:${this.priceLists}`, limitMs: LIMIT_MS, ttlMs: 0,
      read: () => regionOr('consultations', () => this.panel.consultationsTab(known, token)),
    };

    return regionOf('consultations', this.reads.look(read, afresh));
  }

  private gates(): string {
    return regionNow('gates', () => gateLogHtml(...this.panel.gateListings()));
  }

  private cards({ token, version, store }: ShownStore): StoresPush {
    const { roundStores } = this.panel;

    return { token, version, html: storesHtml({ stores: roundStores.cards(), shown: store, offer: roundStores.offer(), problem: roundStores.problem() }) };
  }

  /** The prices are in the shared book; the answer is how often a list came, so a new one is news. */
  private pricesRead(): SlowRead<number> {
    return { name: 'prices', key: '', limitMs: LIMIT_MS, ttlMs: 0, read: async () => { this.priceLists += Number(await this.panel.freshPrices()); return this.priceLists; } };
  }
}

/** A region as the page gets it: nothing while it is being read, and a sentence when it could not be. */
const regionOf = (name: string, known: Known<string>): string | undefined => known.value ?? (known.reading ? undefined : notReadRegion(name));

const ofLog = (log: Known<DbLog>, name: string, build: (log: DbLog) => string): string | undefined =>
  regionOf(name, log.value === undefined ? { value: undefined, reading: log.reading } : { value: regionNow(name, () => build(log.value!)), reading: false });

/** The Team server tab's push, or, when it cannot be built, no tab at all, said where errors are found. */
function teamRegion(panel: PanelProvider): TeamPush {
  try {
    return panel.teamTabPush();
  } catch (reason: unknown) {
    console.error('ConnectOtherAIs: the rounds log could not build its Team server tab', reason);

    return NO_TEAM_PUSH;
  }
}

// ---- the disk of the session files

const inSessions = (folder: string, ...name: readonly string[]): vscode.Uri => vscode.Uri.joinPath(vscode.Uri.file(folder), 'sessions', ...name);

const isGone = (reason: unknown): boolean => ['FileNotFound', 'ENOENT'].includes((reason as { readonly code?: string } | undefined)?.code ?? '');

/** What a question is answered with when the thing is simply not there; any other failure is one. */
const orWhenGone = <T>(otherwise: T) => (reason: unknown): T => {
  if (isGone(reason)) {
    return otherwise;
  }
  throw reason;
};

const sessionDisk = {
  list: async (folder: string): Promise<readonly string[]> => {
    const found = await Promise.resolve(vscode.workspace.fs.readDirectory(inSessions(folder))).catch(orWhenGone<[string, vscode.FileType][]>([]));

    return found.filter(([name, kind]) => kind === vscode.FileType.File && name.endsWith('.json')).map(([name]) => name);
  },
  stat: (folder: string, name: string): Promise<FileStamp | undefined> =>
    Promise.resolve(vscode.workspace.fs.stat(inSessions(folder, name))).catch(orWhenGone(undefined)),
  read: async (folder: string, name: string): Promise<SessionFile | undefined> =>
    sessionIn(new TextDecoder().decode(await vscode.workspace.fs.readFile(inSessions(folder, name)))),
};

/** Half a text throws; a whole one that is no session is none. */
function sessionIn(text: string): SessionFile | undefined {
  const session = parseSession(text);
  if (session === undefined) {
    JSON.parse(text);
  }

  return forRows(session);
}

/** What the rows are made of. The plan texts and the open findings of a session are the most of its file, and stay there. */
const forRows = (session: SessionFile | undefined): SessionFile | undefined => session && {
  state: session.state, rounds: session.rounds, ...(session.caller === undefined ? {} : { caller: session.caller }),
};
