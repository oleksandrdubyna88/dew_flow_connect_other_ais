/**
 * What `coai-mcp --backup-status` and the other `--backup` modes answer, read for the extension (E4 of `research/PLAN_data_folder_backup.md`, D13).
 *
 * <p>Pure and `vscode`-free. One JSON object on stdout, camelCase. A field that is not there is not guessed: a status that does not carry its `schedule` and `folder` is no status, and
 * what is drawn from it says the server answered something this extension cannot read. Exit codes: `--backup-status` answers 0 for every request it understands and never 64 when the
 * binary knows the mode; a binary from before the mode answers 64 (an unknown argument), which is the one thing here that means "older server", not "broken".</p>
 */

/** The unknown-argument exit: a binary from before the backup modes. */
export const EX_UNKNOWN_ARGUMENT = 64;

/** One restore point a run made, as the status's `lastSuccess` says it. */
export interface BackupSuccess {
  readonly id: string;
  readonly startedUtc: string;
  readonly endedUtc: string;
  /** A count the server did not give, or gave as something that is not a count, is `undefined` (shown as `—`), never 0: absent is not zero. */
  readonly files: number | undefined;
  readonly bytes: number | undefined;
  readonly copiedFiles: number | undefined;
  readonly copiedBytes: number | undefined;
}

/** The last attempt, successful or not: `failed` and `interrupted` carry the reason word and the server's own sentence. */
export interface BackupAttempt {
  readonly result: string;
  readonly reason: string;
  readonly sentence: string;
  readonly endedUtc: string;
  readonly failuresInARow: number;
}

/** A run the lease says is alive, with what it has done so far. */
export interface BackupRunning {
  readonly phase: string;
  readonly files: number | undefined;
  readonly bytes: number | undefined;
  readonly startedUtc: string;
}

export type BackupRun = 'none' | 'live' | 'interrupted';

/** The status as drawn from: everything a block of the page says. */
export interface BackupStatus {
  readonly schedule: string;
  /** A sentence when a setting stops a backup (an unknown schedule word, a folder that overlaps the data); empty when nothing does. */
  readonly problem: string;
  readonly folder: string;
  readonly home: string;
  readonly hasSeries: boolean;
  readonly due: boolean;
  readonly dueReason: string;
  readonly lastSuccess: BackupSuccess | undefined;
  readonly lastAttempt: BackupAttempt | undefined;
  readonly run: BackupRun;
  readonly running: BackupRunning | undefined;
}

export type StatusAnswer =
  | { readonly kind: 'status'; readonly status: BackupStatus }
  /** A binary from before `--backup-status`. */
  | { readonly kind: 'old' }
  /** Anything else: a spawn that failed, an exit that is not 0, an object that is not a status. `why` is for the page and the log. */
  | { readonly kind: 'unanswered'; readonly why: string };

/** What a `--backup …`, `--backup-restore …` mode answered: its `result` word and what goes with it. */
export interface ModeAnswer {
  readonly code: number;
  readonly result: string;
  readonly reason: string;
  readonly sentence: string;
  readonly runId: string;
  readonly home: string;
  readonly files: number | undefined;
  readonly bytes: number | undefined;
  readonly fields: Readonly<Record<string, unknown>>;
}

export type AnswerRead =
  | { readonly kind: 'answered'; readonly answer: ModeAnswer }
  | { readonly kind: 'old' }
  | { readonly kind: 'unanswered'; readonly why: string };

type Obj = Readonly<Record<string, unknown>>;

function parsed(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
}

function isObject(value: unknown): value is Obj {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function objectOf(text: string): Obj | undefined {
  const value = parsed(text);

  return isObject(value) ? value : undefined;
}

const text = (value: unknown): string => (typeof value === 'string' ? value : '');
/** A count the server gave: a finite number of at least 0; anything else is not known (`undefined`), and a total or a line skips it instead of counting it as nothing. */
const known = (value: unknown): number | undefined => (typeof value === 'number' && Number.isFinite(value) && value >= 0 ? value : undefined);
const count = (value: unknown): number => known(value) ?? 0;
const sub = (value: unknown): Obj | undefined => (isObject(value) ? value : undefined);

function successOf(value: unknown): BackupSuccess | undefined {
  const one = sub(value);

  return one === undefined ? undefined : {
    id: text(one['id']), startedUtc: text(one['startedUtc']), endedUtc: text(one['endedUtc']), files: known(one['files']), bytes: known(one['bytes']),
    copiedFiles: known(one['copiedFiles']), copiedBytes: known(one['copiedBytes']),
  };
}

function attemptOf(value: unknown): BackupAttempt | undefined {
  const one = sub(value);

  return one === undefined ? undefined : {
    result: text(one['result']), reason: text(one['reason']), sentence: text(one['sentence']), endedUtc: text(one['endedUtc']), failuresInARow: count(one['failuresInARow']),
  };
}

function runningOf(value: unknown): BackupRunning | undefined {
  const one = sub(value);

  return one === undefined ? undefined : { phase: text(one['phase']), files: known(one['files']), bytes: known(one['bytes']), startedUtc: text(one['startedUtc']) };
}

/** The run words the server says. */
export const BACKUP_RUNS: readonly BackupRun[] = ['none', 'live', 'interrupted'];

/** The run word, or undefined when it is none of the legal ones: a word nobody knows is not read as no run, and not as a live one either. */
function runOf(value: unknown): BackupRun | undefined {
  return BACKUP_RUNS.find((word) => word === value);
}

/** An exit that is no status: a binary from before the mode (64), or any other non-zero exit; undefined when the exit is 0 and the body decides. */
function refusedExit(code: number): StatusAnswer | undefined {
  if (code === EX_UNKNOWN_ARGUMENT) {
    return { kind: 'old' };
  }

  return code === 0 ? undefined : { kind: 'unanswered', why: `coai-mcp exited ${code} on --backup-status` };
}

/** The two words every status carries: without them it is no status. */
function isStatus(one: Obj): one is Obj & { readonly schedule: string; readonly folder: string } {
  return typeof one['schedule'] === 'string' && typeof one['folder'] === 'string';
}

function statusOf(one: Obj & { readonly schedule: string; readonly folder: string }, run: BackupRun): BackupStatus {
  return {
    schedule: one.schedule, problem: text(one['problem']), folder: one.folder, home: text(one['home']), hasSeries: one['hasSeries'] === true,
    due: one['due'] === true, dueReason: text(one['dueReason']), lastSuccess: successOf(one['lastSuccess']), lastAttempt: attemptOf(one['lastAttempt']),
    run, running: runningOf(one['running']),
  };
}

/** The answer of `--backup-status`, read — refused whole when it is not a status. */
export function parseBackupStatus(code: number, output: string): StatusAnswer {
  return refusedExit(code) ?? statusAnswer(objectOf(output));
}

function statusAnswer(one: Obj | undefined): StatusAnswer {
  if (one === undefined || !isStatus(one)) {
    return { kind: 'unanswered', why: 'coai-mcp answered --backup-status with something that is not a status' };
  }
  const run = runOf(one['run']);

  return run === undefined ? unknownRun(one['run']) : { kind: 'status', status: statusOf(one, run) };
}

/** A run word that is none of the legal ones fails and lists them: no fallback. */
function unknownRun(word: unknown): StatusAnswer {
  return { kind: 'unanswered', why: `coai-mcp answered --backup-status with the run word ${JSON.stringify(word ?? null)}, which is none of ${BACKUP_RUNS.join(', ')}` };
}

/** The answer of a `--backup …` or `--backup-restore …` mode: its exit code and its one object. */
export function parseModeAnswer(code: number, output: string): AnswerRead {
  if (code === EX_UNKNOWN_ARGUMENT) {
    return { kind: 'old' };
  }
  const one = objectOf(output);
  if (one === undefined || typeof one['result'] !== 'string') {
    return { kind: 'unanswered', why: `coai-mcp exited ${code} and did not answer with a result` };
  }

  return {
    kind: 'answered',
    answer: {
      code, result: one['result'], reason: text(one['reason']), sentence: text(one['sentence']), runId: text(one['runId']), home: text(one['home']),
      files: known(one['files']), bytes: known(one['bytes']), fields: one,
    },
  };
}

/** One restore point of `--backup-restore --list`. */
export interface RestorePoint {
  readonly id: string;
  readonly startedUtc: string;
  readonly files: number | undefined;
  readonly bytes: number | undefined;
}

/** The restore points a `--list` answer carries, newest first as the server gave them; points of another shape are left out. */
export function restorePointsOf(answer: ModeAnswer): readonly RestorePoint[] {
  const list = answer.fields['points'];
  if (!Array.isArray(list)) {
    return [];
  }

  return list.flatMap((one: unknown) => {
    const point = sub(one);

    return point === undefined || text(point['id']) === '' ? [] : [{ id: text(point['id']), startedUtc: text(point['startedUtc']), files: known(point['files']), bytes: known(point['bytes']) }];
  });
}
