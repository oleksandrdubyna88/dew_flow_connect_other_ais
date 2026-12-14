import { type BackupStatus, parseBackupStatus } from './backupStatus';
import type { BackupProbeShown } from './backupView';

/**
 * `coai-mcp --backup-status`, asked by a render and NEVER awaited by one — E4.S2.T2 of `research/PLAN_data_folder_backup.md` (D15).
 *
 * <p>The `consultantsProbe.ts` shape, for its reason: {@link BackupProbe.shown} answers from what is already known and starts a spawn for what is stale; the spawn asks for a repaint only when what is drawn
 * CHANGED, so a repaint cannot start the next read for ever. The state is read when the block is drawn, and — the one thing the consultant probe does not do — again every 5 seconds while a run is live and
 * the block is visible, so the page shows progress; the timer exists only while a read says `live` and {@link BackupProbe.pause} (the block hidden, the window closing) ends it. The mode reads local files
 * only and answers at once, so there is nothing slow to wait for; the cap is for a binary that hangs.</p>
 */

/** How long an answer is fresh when nothing is running. */
export const BACKUP_TTL_MS = 30_000;

/** How often a live run is read again. */
export const BACKUP_LIVE_EVERY_MS = 5_000;

/** How many reads in a row may fail while the last known status was live before the run is no longer watched (about a minute): a run that is still going is not lost to one bad read, and a dead binary is not asked for ever. */
export const BACKUP_RETRY_LIMIT = 12;

/** The cap of one read. */
export const BACKUP_READ_CAP_MS = 15_000;

export interface BackupProbeHost {
  readonly executable: () => string;
  readonly run: (executable: string, args: readonly string[]) => Promise<{ code: number; output: string }>;
  readonly now: () => number;
  /** Asked to repaint when what is drawn changed. */
  readonly render: () => void;
  readonly log: (message: string) => void;
  /** A repeating timer; the returned function stops it. */
  readonly every: (ms: number, tick: () => void) => () => void;
}

interface Known {
  readonly shown: BackupProbeShown;
  readonly at: number;
  readonly executable: string;
}

export class BackupProbe {
  private known: Known | undefined;

  private inFlight = false;

  private generation = 0;

  private stopTimer: (() => void) | undefined;

  private failures = 0;

  private readonly logged = new Set<string>();

  constructor(private readonly host: BackupProbeHost) {}

  /** What to draw now, and a spawn started when what is known is stale or about another binary. */
  shown(): BackupProbeShown {
    const executable = this.host.executable();
    if (executable.length === 0) {
      return { kind: 'not-installed' };
    }
    this.startIfStale(executable);

    return this.knownFor(executable);
  }

  private startIfStale(executable: string): void {
    if (this.stale(executable) && !this.inFlight) {
      // The detached edge: nothing awaits this promise, and a read that threw is said, never unhandled.
      this.read(executable).then(undefined, (error: unknown) => this.host.log(`ConnectOtherAIs: the backup state could not be read: ${String(error)}`));
    }
  }

  private knownFor(executable: string): BackupProbeShown {
    return this.known?.executable === executable ? this.known.shown : { kind: 'asking' };
  }

  private lastShown(): BackupProbeShown | undefined {
    return this.known?.shown;
  }

  /** A press landed, or a setting changed: the next render asks again, and what is drawn stays up until it lands. */
  forget(): void {
    this.generation += 1;
    this.known = this.known === undefined ? undefined : { ...this.known, at: Number.NEGATIVE_INFINITY };
  }

  /** The block is hidden or the window ends: no timer, no spawn until the next render that shows it. */
  pause(): void {
    this.stopTimer?.();
    this.stopTimer = undefined;
    this.failures = 0;
  }

  private stale(executable: string): boolean {
    return this.known === undefined || this.known.executable !== executable || this.host.now() - this.known.at >= BACKUP_TTL_MS;
  }

  private async read(executable: string): Promise<void> {
    this.inFlight = true;
    const started = this.generation;
    try {
      this.store(await this.asked(executable), executable, started);
    } finally {
      this.inFlight = false;
    }
  }

  private async asked(executable: string): Promise<BackupProbeShown> {
    try {
      const { code, output } = await this.host.run(executable, ['--backup-status']);
      const answer = parseBackupStatus(code, output);

      return answer.kind === 'unanswered' ? this.unanswered(answer.why) : answer.kind === 'old' ? { kind: 'old' } : { kind: 'status', status: answer.status };
    } catch (error: unknown) {
      return this.unanswered(`the server could not be started: ${String(error)}`);
    }
  }

  private unanswered(why: string): BackupProbeShown {
    if (!this.logged.has(why)) {
      this.logged.add(why);
      this.host.log(`ConnectOtherAIs: the backup state could not be read (${why}); the last answer stays up`);
    }

    return { kind: 'unanswered', why, last: statusBehind(this.lastShown()) };
  }

  private store(shown: BackupProbeShown, executable: string, started: number): void {
    const overtaken = started !== this.generation;
    const changed = JSON.stringify(shown) !== JSON.stringify(this.lastShown());
    this.known = { shown, executable, at: overtaken ? Number.NEGATIVE_INFINITY : this.host.now() };
    this.keepWatching(shown);
    this.renderIf(changed || overtaken);
  }

  private renderIf(wanted: boolean): void {
    if (wanted) {
      this.host.render();
    }
  }

  /**
   * A live run is read again every 5 s; a read that FAILED while the last known status was live is tried again on the same beat, up to {@link BACKUP_RETRY_LIMIT} times in a row; any terminal status ends the timer,
   * and so does the block being hidden ({@link BackupProbe.pause}), so an idle window polls nobody.
   */
  private keepWatching(shown: BackupProbeShown): void {
    if (!this.worthWatching(shown)) {
      this.pause();

      return;
    }
    this.stopTimer ??= this.host.every(BACKUP_LIVE_EVERY_MS, () => this.forgetAndRender());
  }

  private worthWatching(shown: BackupProbeShown): boolean {
    this.failures = isLive(shown) ? 0 : this.failures + 1;

    return isLive(shown) || this.retrying(shown);
  }

  /** A read that failed after a live status, still within the bound. */
  private retrying(shown: BackupProbeShown): boolean {
    return shown.kind === 'unanswered' && statusBehind(shown)?.run === 'live' && this.failures <= BACKUP_RETRY_LIMIT;
  }

  private forgetAndRender(): void {
    this.forget();
    this.host.render();
  }
}

function isLive(shown: BackupProbeShown): boolean {
  return shown.kind === 'status' && shown.status.run === 'live';
}

/** The last status an answer carries: its own, or the one an unanswered read kept up. */
function statusBehind(shown: BackupProbeShown | undefined): BackupStatus | undefined {
  if (shown === undefined) {
    return undefined;
  }
  if (shown.kind === 'status') {
    return shown.status;
  }

  return shown.kind === 'unanswered' ? shown.last : undefined;
}

/**
 * Whether the Backup block is SHOWING — the Settings tab is open and visible, and the tab it holds is Setup › MCP server — which is the only time its state is read and a live run is polled (D15: "read
 * when the block is drawn, and every 5 s while a run is live and the page is visible"). A hidden tab, or one showing another place, spawns nothing.
 */
export function backupBlockShowing(settingsVisible: boolean, heldTab: string): boolean {
  return settingsVisible && heldTab === BACKUP_PLACE;
}

/** The place of the block: the MCP server tab of Setup. */
export const BACKUP_PLACE = 'setup/mcp';
