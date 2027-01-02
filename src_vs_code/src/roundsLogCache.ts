import * as vscode from 'vscode';
import { DbLog, EMPTY_LOG } from './roundsDb';
import {
  Found,
  FoundRound,
  keysFileIn,
  MAX_LIMIT,
  readFindings,
  readLog,
  readManyFindings,
  RoundKey,
  serverRun,
} from './roundsDbRead';
import { coaiDataDir } from './dataDir';
import { serverPath } from './installer';
import { readStore, type StoreRead } from './roundStoreRead';
import { DEFAULT_PERIOD, LogPeriod, sinceOf } from './logPeriod';

/**
 * What the rounds log page reads, and the few seconds it is allowed to remember.
 *
 * <p><b>The second extraction from `panelProvider.ts`</b>, per
 * the "panel provider is too big" plan. Two fields and four methods, and the seam is one
 * thing: `context.globalStorageUri`, which every one of them turns into a server path. Nothing else
 * in the class touches `roundsLogCache` or `roundsLogAt`.</p>
 *
 * <p><b>It differs from the first extraction in one way worth naming.</b> The Claude probe's methods
 * were private and had a single caller inside `render`; these four are PUBLIC and are called from
 * `extension.ts`. So the panel keeps four one-line delegations rather than losing the methods — the
 * plan's own rule for this case — and `extension.ts` is untouched. The comments came here with the
 * bodies, because they are the part that records why each decision is what it is.</p>
 *
 * <p>Names are unchanged, for the reason the first extraction measured: `scripts/prove-move.mjs`
 * matches whole lines, so a renamed field or collaborator turns a moved line into residue somebody
 * has to check by hand.</p>
 */
export class RoundsLogCache {
  private roundsLogCache: DbLog = EMPTY_LOG;

  private roundsLogAt = 0;

  /** What the cached log is of: the folder, and whether its rounds have their whole rows. */
  private cachedOf = '';

  /** The number of the newest read: an older one that ends later is not what is kept. */
  private newestRead = 0;

  /** The period *What it keeps missing* is counted over — Today by default, like the spending tab. */
  private spots: LogPeriod = DEFAULT_PERIOD;

  /** The period the cached log was COUNTED over — which a press can have moved on from since. */
  private cachedPeriod: LogPeriod = DEFAULT_PERIOD;

  constructor(private readonly context: vscode.ExtensionContext) {}

  /**
   * Forget the cached log, because something it describes has just moved.
   *
   * <p>The cache exists so a page refreshing every tick does not spawn a process every tick. That is
   * right for a page ticking on its own and wrong for a real change: a consultation ending is the
   * last watcher event there will be, so a cache entry written a second earlier would have kept the
   * old rows on screen until somebody clicked something. The watcher clears it and asks again.
   * (CodeRabbit, on the pull request.)</p>
   */
  forgetRoundsLog(): void {
    this.roundsLogAt = 0;
  }

  spotsPeriod(): LogPeriod {
    return this.spots;
  }

  /**
   * A new period for *What it keeps missing* — and a fresh read, because the cached log was counted
   * over the old one. A press is a person asking, not the unattended tick the cache is there for.
   */
  setSpotsPeriod(period: LogPeriod): void {
    this.spots = period;
    this.forgetRoundsLog();
  }

  /** The log; with `withRows` each round also as the session file it came from ({@link DbLog.sessions}), from a server that can say it. */
  async roundsLog(withRows = false): Promise<DbLog> {
    if (this.stillFresh(withRows)) {
      return this.roundsLogCache;
    }
    const [period, folder, number, begun]: readonly [LogPeriod, string, number, number] = [this.spots, coaiDataDir(), this.newestRead + 1, Date.now()];
    this.newestRead = number;
    const read = await this.readOver(period, withRows);
    // A press can land while a tick's read is still running. That read was counted over the OLD period,
    // and written into the cache it would be drawn under the new mark with a real echo — Today's counts
    // labelled Week, and nothing on screen to say so. It is dropped and the new period read instead.
    // (Our own code reviewer, the code round.)
    if (period !== this.spots) {
      return this.roundsLog(withRows);
    }
    this.keep(number, { cachedPeriod: period, cachedOf: cachedAs(folder, withRows), roundsLogCache: read, roundsLogAt: begun });

    return read;
  }

  /** Kept unless a newer read has begun meanwhile. */
  private keep(number: number, read: { readonly cachedPeriod: LogPeriod; readonly cachedOf: string; readonly roundsLogCache: DbLog; readonly roundsLogAt: number }): void {
    if (number === this.newestRead) {
      Object.assign(this, read);
    }
  }

  /**
   * Cached for a few seconds, because the log page refreshes every tick while a round runs and each
   * read is a process spawn plus a walk of the whole findings table. The gate called that out twice: a
   * hot path is not where a child process belongs. A few seconds is shorter than any round and longer
   * than any burst of ticks — and a log counted over ANOTHER period is never fresh.
   */
  private stillFresh(withRows: boolean): boolean {
    const AGE_MS = 10_000;

    return Date.now() - this.roundsLogAt < AGE_MS && this.cachedPeriod === this.spots && this.holds(withRows);
  }

  /** A log with the whole rows serves who did not ask for them, never the other way round. */
  private holds(withRows: boolean): boolean {
    const [folder, whole] = [coaiDataDir(), this.cachedOf];

    return whole === cachedAs(folder, true) || (!withRows && whole === cachedAs(folder, false));
  }

  /** One read of the log, its blind spots counted over `period`. */
  private async readOver(period: LogPeriod, withRows: boolean): Promise<DbLog> {
    // The whole window rather than one page: this list is what gives every row its decision
    // counts, and the page paginates the rows it already holds. See MAX_LIMIT for the arithmetic.
    // The instant is worked out HERE, at read time, so Today moves at midnight with nobody pressing.
    const since = sinceOf(period, new Date());

    return (withRows ? await this.withRows(since) : undefined) ?? this.readOnce(MAX_LIMIT, since);
  }

  /** The log with the rows, or nothing from a server that is too old to say them. One that did not answer is not started a second time. */
  private async withRows(since: string): Promise<DbLog | undefined> {
    const path = serverPath(this.context.globalStorageUri)?.fsPath;
    if (path === undefined) {
      return undefined;
    }
    const run = serverRun(path);
    const read = await readStore((args, { ms }) => run(args, ms), '--given-folder', MAX_LIMIT, since);

    return read.kind === 'old' ? undefined : logWith(read);
  }

  /** The consultations alone, counted over another period or for one work (issue #1266), or why not. */
  async consultations(since: string, words: readonly string[]): Promise<DbLog | string> {
    const log = await this.readOnce(1, since, words);

    return log.read ? log : 'coai-mcp did not answer';
  }

  private async readOnce(limit: number, since: string, words: readonly string[] = []): Promise<DbLog> {
    const server = serverPath(this.context.globalStorageUri);

    return server === undefined
      ? EMPTY_LOG
      : readLog(server.fsPath, { limit }, serverRun(server.fsPath), since, words);
  }

  /**
   * What ONE round found, read when somebody opens its row.
   *
   * <p>Not cached, and not on the tick: this is a read a person asked for by clicking, and it is
   * small — one round's findings against the 3.78 MB the list used to carry for every round whether
   * or not anybody looked. A machine with no server installed answers `failed`, which the row draws
   * as a retry rather than as "this round found nothing".</p>
   */
  async roundFindings(sessionId: string, stage: string, number: number): Promise<Found> {
    const server = serverPath(this.context.globalStorageUri);

    return server === undefined
      ? { state: 'failed', findings: [] }
      : readFindings(server.fsPath, { sessionId, stage, number });
  }

  /**
   * The findings of a whole SELECTION, in one spawn.
   *
   * <p>What a bulk export asks. The per-round call above is what a person opening one row asks, and
   * the two stay separate because they answer different questions: one row wants the answer now, a
   * selection wants five hundred answers without five hundred processes.</p>
   */
  async roundFindingsMany(keys: readonly RoundKey[], stop?: () => boolean): Promise<readonly FoundRound[]> {
    const server = serverPath(this.context.globalStorageUri);
    if (server === undefined) {
      return keys.map((key) => ({ key, found: { state: 'failed' as const, findings: [] } }));
    }

    // `stop` reaches the CHILD, which is the whole point: one process answers for the whole
    // selection, so a cancel that only stopped listening would leave it reading the database while
    // the person who cancelled watched nothing happen. It is handed to the per-round fallback too.
    return readManyFindings(
      server.fsPath,
      keys,
      keysFileIn(this.context.globalStorageUri.fsPath),
      // Through `serverRun`, not `capture` directly: that is the door that carries the data
      // directory this window chose, and a batch read that skipped it would export the rounds of a
      // different directory from the one the list beside it is showing.
      serverRun(server.fsPath, stop),
      readFindings,
      stop);
  }
}

const cachedAs = (folder: string, withRows: boolean): string => `${withRows ? 'rows' : 'log'}:${folder}`;

const logWith = (read: StoreRead): DbLog => (read.kind === 'read' ? { ...read.log, sessions: read.sessions } : EMPTY_LOG);
