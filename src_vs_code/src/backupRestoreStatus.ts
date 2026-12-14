/**
 * The durable record of a restore that runs detached — what `coai-mcp --backup-restore … --detach --status-file <file>` writes (E4.S3 of `research/PLAN_data_folder_backup.md`, the backup code gate's findings on the
 * restore). The server writes it whole (a file beside it, renamed over), every few seconds while the restore lives and once more when it ends; this module only READS it. Free of `vscode`.
 *
 * <p>Read exactly: a state word that is none of `running`, `done`, `failed` is unreadable and says the legal ones; a count that is missing is unknown (absent is not zero). A `running` file whose last write is
 * older than {@link RESTORE_STALE_MS} is a restore that was KILLED (a closed host, a power cut) — `interrupted`: the server's next restore into that folder removes what it left, and the target was never
 * touched before the move-up.</p>
 */

/** The state words the server writes. */
export const RESTORE_STATES: readonly string[] = ['running', 'done', 'failed'];

/** A live restore writes every 5 s; one that has said nothing for this long is gone. */
export const RESTORE_STALE_MS = 60_000;

export interface RestoreRun {
  readonly runId: string;
  readonly id: string;
  readonly target: string;
  readonly startedUtc: string;
  readonly updatedUtc: string;
  /** Files placed so far; `undefined` when the file did not say. */
  readonly filesPlaced: number | undefined;
}

export type RestoreStatus =
  /** No file: nothing was started, or it was removed. */
  | { readonly kind: 'none' }
  | { readonly kind: 'unreadable'; readonly why: string }
  | ({ readonly kind: 'running' } & RestoreRun)
  | ({ readonly kind: 'interrupted' } & RestoreRun)
  | ({ readonly kind: 'done'; readonly files: number | undefined; readonly bytes: number | undefined; readonly sentence: string; readonly endedUtc: string } & RestoreRun)
  | ({ readonly kind: 'failed'; readonly reason: string; readonly sentence: string; readonly endedUtc: string } & RestoreRun);

type Obj = Readonly<Record<string, unknown>>;

const text = (value: unknown): string => (typeof value === 'string' ? value : '');
const known = (value: unknown): number | undefined => (typeof value === 'number' && Number.isFinite(value) && value >= 0 ? value : undefined);

/** A restore that ended, or is found interrupted: nothing more will change. */
export type EndedStatus = Extract<RestoreStatus, { readonly kind: 'done' | 'failed' | 'interrupted' }>;

/** Whether the restore has ended (or is gone), so nothing more will change. */
export function isTerminal(status: RestoreStatus): status is EndedStatus {
  return status.kind === 'done' || status.kind === 'failed' || status.kind === 'interrupted';
}

function parsed(content: string): unknown {
  try {
    return JSON.parse(content);
  } catch {
    return undefined;
  }
}

function isObject(value: unknown): value is Obj {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function objectOf(content: string): Obj | undefined {
  const value = parsed(content);

  return isObject(value) ? value : undefined;
}

function runOf(one: Obj): RestoreRun {
  return { runId: text(one['runId']), id: text(one['id']), target: text(one['target']), startedUtc: text(one['startedUtc']), updatedUtc: text(one['updatedUtc']), filesPlaced: known(one['filesPlaced']) };
}

function ageMs(updatedUtc: string, nowMs: number): number {
  const at = Date.parse(updatedUtc);

  return Number.isNaN(at) ? Number.POSITIVE_INFINITY : nowMs - at;
}

function unreadable(why: string): RestoreStatus {
  return { kind: 'unreadable', why };
}

function endedOf(state: string, one: Obj, run: RestoreRun): RestoreStatus {
  const ended = { sentence: text(one['sentence']), endedUtc: text(one['endedUtc']) };

  return state === 'done'
    ? { kind: 'done', ...run, ...ended, files: known(one['files']), bytes: known(one['bytes']) }
    : { kind: 'failed', ...run, ...ended, reason: text(one['reason']) };
}

function notAStatus(one: Obj | undefined): string {
  return `the restore status file is not a status: its state is ${JSON.stringify(one?.['state'])}, which is none of ${RESTORE_STATES.join(', ')}`;
}

function statusOf(state: string, one: Obj, nowMs: number): RestoreStatus {
  const run = runOf(one);
  if (state !== 'running') {
    return endedOf(state, one, run);
  }

  return { kind: ageMs(run.updatedUtc, nowMs) > RESTORE_STALE_MS ? 'interrupted' : 'running', ...run };
}

function readStatus(content: string, nowMs: number): RestoreStatus {
  const one = objectOf(content);
  const state = text(one?.['state']);

  return one === undefined || !RESTORE_STATES.includes(state) ? unreadable(notAStatus(one)) : statusOf(state, one, nowMs);
}

/** What the status file says now (`content` undefined when there is no file), `nowMs` deciding whether a `running` one is still alive. */
export function parseRestoreStatus(content: string | undefined, nowMs: number): RestoreStatus {
  return content === undefined ? { kind: 'none' } : readStatus(content, nowMs);
}

/** The answer's own words for how far a live restore is. */
export function restoreProgressText(status: RestoreStatus): string {
  if (status.kind !== 'running') {
    return '';
  }

  return status.filesPlaced === undefined ? `Restoring into ${status.target}…` : `${status.filesPlaced} files placed into ${status.target}…`;
}

/** What ends a restore, as a title and a detail for the notice, or `undefined` for a status that has not ended. */
export function restoreEndText(status: RestoreStatus, counts: (files: number | undefined, bytes: number | undefined) => string): { readonly title: string; readonly detail: string } | undefined {
  return isTerminal(status) ? endWords(status, counts) : undefined;
}

function endWords(status: EndedStatus, counts: (files: number | undefined, bytes: number | undefined) => string): { readonly title: string; readonly detail: string } {
  if (status.kind === 'done') {
    return { title: `Restored into ${status.target}.`, detail: `${counts(status.files, status.bytes)} Nothing was written to your live data folder. Use Change where your data lives… to point this window at it.` };
  }
  if (status.kind === 'failed') {
    return { title: `The restore into ${status.target} did not finish.`, detail: `${status.sentence || status.reason} The target folder is as it was and can be used again.` };
  }

  return { title: `The restore into ${status.target} was interrupted.`, detail: 'It stopped before it ended (the window or the machine closed). The target was not touched; restore again, and what it left is removed.' };
}

/** The mark a window keeps once it has told the person how a restore ended, so a reload does not tell them again. */
export function endedMark(status: RestoreStatus): string {
  return isTerminal(status) && 'runId' in status ? `${status.runId}:${status.kind}` : '';
}

/** Whether the person has still to be told how `status` ended: it ended, and the mark kept of the last end told is not its own. */
export function yetToTell(status: RestoreStatus, told: string | undefined): boolean {
  const mark = endedMark(status);

  return mark !== '' && mark !== told;
}
