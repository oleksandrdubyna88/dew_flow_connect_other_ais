import { backupFolderRefusal } from './backupFolderRule';
import type { BackupOffer } from './dataMove';
import { parseBackupStatus, parseModeAnswer, restorePointsOf, type AnswerRead, type ModeAnswer, type RestorePoint } from './backupStatus';
import { bytesText, filesText, whenText, type BackupActionShown } from './backupView';

/**
 * The presses of the Backup block as flows over ports — E4.S3 and E4.S4 of `research/PLAN_data_folder_backup.md`. Free of `vscode`, so every branch is a test with a fake server and fake pickers;
 * `backupPanel.ts` wires the real ones.
 *
 * <p>Every spawn is `coai-mcp` as a program with an argument list (never a shell string), under a cap, through the same door as every other server mode (`serverRun`, which carries this window's data
 * directory). A flow returns the {@link BackupActionShown} the page draws under the block, and says nothing in a modal that the page does not also keep: a toast leaves, a line stays.</p>
 */

export interface RunResult {
  readonly code: number;
  readonly output: string;
}

export interface BackupPorts {
  /** The server binary on this side, or empty. */
  readonly executable: () => string;
  readonly run: (args: readonly string[], capMs: number) => Promise<RunResult>;
  /** This window's data folder — what the backup folder must not overlap. */
  readonly dataDirectory: () => string;
  readonly within: (outer: string, inner: string) => boolean;
  /** The folder picker; `undefined` when it was cancelled. */
  readonly pickFolder: (title: string, start: string) => Promise<string | undefined>;
  /** The file a detached restore writes how it goes into: the one place a window that was closed and reopened reads it back. */
  readonly restoreStatusFile: () => string;
  /** Saves `coai.backupDirectory` for this side. */
  readonly saveFolder: (folder: string) => Promise<void>;
  readonly pickPoint: (points: readonly RestorePoint[]) => Promise<RestorePoint | undefined>;
  /** Waits (bounded) between two reads of the status while the settings file catches up. */
  readonly pause: (ms: number) => Promise<void>;
  /** The page's repaint, after a state moved. */
  readonly changed: () => void;
}

/** The cap of the series modes: the server's own check of the folder has 15 s, and the first press may wait on a share. */
export const SERIES_CAP_MS = 60_000;

/** `--backup --detach` waits up to 5 s for the lease; the cap leaves room. */
export const DETACH_CAP_MS = 20_000;

/** `--backup-status` reads local files only. */
export const STATUS_CAP_MS = 15_000;

const SETTLE_TRIES = 12;

const SETTLE_MS = 500;

const OLD = 'This coai-mcp does not know the data backup. Update the MCP server.';

function problem(text: string): BackupActionShown {
  return { tone: 'problem', text };
}

function sentenceOf(answer: ModeAnswer, fallback: string): string {
  return answer.sentence === '' ? fallback : answer.sentence;
}

interface Spawned {
  readonly answer?: ModeAnswer;
  readonly shown?: BackupActionShown;
}

/** What a read of the server's answer comes to: its answer, or the line that says why there is none. */
function fromRead(read: AnswerRead): Spawned {
  if (read.kind === 'answered') {
    return { answer: read.answer };
  }

  return { shown: problem(read.kind === 'old' ? OLD : `${read.why}.`) };
}

async function spawned(ports: BackupPorts, args: readonly string[], capMs: number): Promise<Spawned> {
  if (ports.executable() === '') {
    return { shown: problem('The MCP server is not installed on this side.') };
  }
  try {
    return fromRead(parseModeAnswer(...await asPair(ports.run(args, capMs))));
  } catch (error: unknown) {
    return { shown: problem(`The server could not be started: ${String(error)}`) };
  }
}

async function asPair(run: Promise<RunResult>): Promise<readonly [number, string]> {
  const result = await run;

  return [result.code, result.output];
}

function failedToStart(answer: ModeAnswer): BackupActionShown {
  return problem(sentenceOf(answer, `The backup did not start (${answer.reason || answer.result}).`));
}

/** How each word of `--backup --detach` is said; any other word is a failure to start, with the server's own sentence. */
const DETACH_SHOWN: ReadonlyMap<string, (answer: ModeAnswer) => BackupActionShown> = new Map<string, (answer: ModeAnswer) => BackupActionShown>([
  ['started', (answer) => ({ tone: 'ok', text: `A backup has started${answer.runId === '' ? '' : ` (${answer.runId})`}. This block shows its progress.` })],
  ['nothingDue', () => ({ tone: 'ok', text: 'Nothing is due.' })],
  ['held', (answer) => problem(sentenceOf(answer, 'A backup is already running; this one did not start.'))],
]);

/** What `--backup --detach` answered, as a line: started, a run already live, or the failure the server said in the first seconds. */
export function detachShown(answer: ModeAnswer): BackupActionShown {
  return (DETACH_SHOWN.get(answer.result) ?? failedToStart)(answer);
}

/** Back up now (E4.S3.T3): the answer of `--backup --detach`, a failure in the first seconds included. */
export async function backupNow(ports: BackupPorts): Promise<BackupActionShown> {
  const { answer, shown } = await spawned(ports, ['--backup', '--detach'], DETACH_CAP_MS);

  return shown ?? detachShown(answer!);
}

/** The start of the first backup after a series was made: the same press as Back up now, said as the next step. */
async function firstBackup(ports: BackupPorts, made: string): Promise<BackupActionShown> {
  const next = await backupNow(ports);

  return { ...next, text: next.tone === 'ok' ? `${made} ${next.text}` : `${made} The first backup did not start: ${next.text}` };
}

/** What a series mode that did not make a series answered: the same disk (offered, never taken for the person), another installation's home (continue offered, never a second start), or a failure. */
function declined(answer: ModeAnswer): BackupActionShown {
  if (answer.result === 'sameVolume') {
    return { tone: 'offer', offer: 'sameVolume', text: `${sentenceOf(answer, 'This folder is on the same disk as your data.')} A backup there is lost with the disk. Use it anyway only for a test.` };
  }
  if (answer.reason === 'other-installation') {
    return { tone: 'offer', offer: 'otherInstallation', text: `${sentenceOf(answer, 'This folder already holds a backup series.')} Nothing was changed. Continue that series here, or choose another folder.` };
  }

  return problem(sentenceOf(answer, `The series was not made (${answer.reason || answer.result}).`));
}

/** A series mode's answer: made (then the first backup), or declined. */
async function afterSeries(ports: BackupPorts, answer: ModeAnswer, done: string): Promise<BackupActionShown> {
  return answer.result === 'series' || answer.result === 'done' ? firstBackup(ports, sentenceOf(answer, done)) : declined(answer);
}

/** Start a new series in the saved folder (`--backup --start-new-series`), then the first backup. */
export async function startSeries(ports: BackupPorts, allowSameVolume: boolean): Promise<BackupActionShown> {
  const args = ['--backup', '--start-new-series', ...(allowSameVolume ? ['--allow-same-volume'] : [])];
  const { answer, shown } = await spawned(ports, args, SERIES_CAP_MS);

  return shown ?? afterSeries(ports, answer!, 'A new backup series was made here.');
}

/** Continue the series the folder already holds (`--backup --adopt-series`), then a backup. */
export async function adoptSeries(ports: BackupPorts): Promise<BackupActionShown> {
  const { answer, shown } = await spawned(ports, ['--backup', '--adopt-series'], SERIES_CAP_MS);

  return shown ?? afterSeries(ports, answer!, 'This series is continued here.');
}

/** Whether the server's own status already carries `folder`: the settings file is written a moment after the setting is saved. */
async function carries(ports: BackupPorts, folder: string): Promise<boolean> {
  try {
    const answer = parseBackupStatus(...await asPair(ports.run(['--backup-status'], STATUS_CAP_MS)));

    return answer.kind === 'status' && answer.status.folder === folder;
  } catch {
    return false;
  }
}

async function folderReachedTheServer(ports: BackupPorts, folder: string): Promise<boolean> {
  for (let attempt = 0; attempt < SETTLE_TRIES; attempt += 1) {
    if (await carries(ports, folder)) {
      return true;
    }
    await ports.pause(SETTLE_MS);
  }

  return false;
}

/** Where the picker starts: the folder the move named, or the one this side has saved. */
function pickerStart(offer: BackupOffer | undefined, current: string): string {
  return offer?.kind === 'pick' ? offer.start : current;
}

/** The folder a press works on: the one a move's offer names, else the person's pick (`undefined` when it was cancelled). */
function folderToUse(ports: BackupPorts, current: string, offer: BackupOffer | undefined): Promise<string | undefined> {
  return offer?.kind === 'folder' ? Promise.resolve(offer.folder) : ports.pickFolder('Choose the folder the backup goes to', pickerStart(offer, current));
}

/** Save the folder for this side, wait until the server reads it, then start the series. */
async function saveAndStart(ports: BackupPorts, folder: string): Promise<BackupActionShown> {
  await ports.saveFolder(folder);

  return await folderReachedTheServer(ports, folder)
    ? startSeries(ports, false)
    : problem(`The folder ${folder} is saved, but the server has not read it yet. Press Start a new series here in a moment.`);
}

/**
 * Choose… (E4.S3.T2): pick a folder (or take the one the move's **Back up to the old drive** names, `offer`, which still goes through the overlap rule), refuse an overlap before anything is saved, save it for this
 * side, wait until the server reads it, then start the series (never over an existing marker — the server answers `other-installation` and the page offers Continue) and the first backup.
 */
export async function chooseFolder(ports: BackupPorts, current: string, offer?: BackupOffer): Promise<BackupActionShown | undefined> {
  const folder = await folderToUse(ports, current, offer);
  if (folder === undefined) {
    return undefined;
  }
  const refusal = backupFolderRefusal(folder, ports.dataDirectory(), ports.within);

  return refusal === '' ? saveAndStart(ports, folder) : problem(refusal);
}

/** The words a restore says when it starts or ends: it goes on without this window, or what came back, where, and the way on. */
function restoredShown(answer: ModeAnswer, target: string): BackupActionShown {
  if (answer.result === 'started') {
    return { tone: 'ok', text: `The restore into ${target} has started. It goes on if this window is closed; this block and a notification show how far it is.` };
  }
  if (answer.result === 'restored') {
    return { tone: 'ok', text: `Restored ${filesText(answer.files)} files, ${bytesText(answer.bytes)} into ${target}. Nothing was written to your live data folder. Use Change where your data lives… to point this window at it.` };
  }

  return problem(sentenceOf(answer, `The restore did not finish (${answer.reason || answer.result}). The target folder is empty and can be used again.`));
}

async function restorePointsIn(ports: BackupPorts, home: string): Promise<{ readonly points?: readonly RestorePoint[]; readonly shown?: BackupActionShown }> {
  const { answer, shown } = await spawned(ports, ['--backup-restore', '--from', home, '--list'], STATUS_CAP_MS * 4);
  if (answer === undefined) {
    return { shown: shown ?? problem('The restore points could not be listed.') };
  }
  const points = restorePointsOf(answer);

  return points.length === 0 ? { shown: problem(sentenceOf(answer, `${home} holds no restore point.`)) } : { points };
}

/** Whether the target is the live data folder, inside it or above it — a restore goes into an empty folder of its own. */
function overlapsTheLiveData(ports: BackupPorts, target: string): boolean {
  return ports.within(ports.dataDirectory(), target) || ports.within(target, ports.dataDirectory());
}

async function restoreInto(ports: BackupPorts, from: string, point: RestorePoint, target: string): Promise<BackupActionShown> {
  if (overlapsTheLiveData(ports, target)) {
    return problem(`${target} is your live data folder, inside it or above it. A restore goes into an empty folder of its own.`);
  }
  // Detached: the server runs the restore as background work and answers once its status file shows the run (or at once, when the target is refused), so no cap here can kill a long restore.
  const run = await spawned(ports, ['--backup-restore', '--from', from, '--id', point.id, '--to', target, '--detach', '--status-file', ports.restoreStatusFile()], DETACH_CAP_MS);

  return run.shown ?? restoredShown(run.answer!, target);
}

/** The restore point and the empty folder a person picks; cancelling at either does nothing. */
async function restoreChosen(ports: BackupPorts, from: string, points: readonly RestorePoint[]): Promise<BackupActionShown | undefined> {
  const point = await ports.pickPoint(points);
  const target = point === undefined ? undefined : await ports.pickFolder(`Choose an EMPTY folder to restore ${whenText(point.startedUtc)} into`, '');

  return point === undefined || target === undefined ? undefined : restoreInto(ports, from, point, target);
}

/**
 * Restore a backup… (D16): the home (the status's, or one picked), a restore point from `--list`, an empty folder, then `--backup-restore`. Never into a live data folder: the server refuses a target that
 * is not empty, and this asks for a folder that is not this window's data folder first.
 */
export async function restoreBackup(ports: BackupPorts, home: string): Promise<BackupActionShown | undefined> {
  const from = await homeToRestore(ports, home);
  if (from === undefined) {
    return undefined;
  }
  const listed = await restorePointsIn(ports, from);

  return listed.points === undefined ? listed.shown : restoreChosen(ports, from, listed.points);
}

/** The home a restore reads: the one the status names, or — with none — a folder the person picks. */
function homeToRestore(ports: BackupPorts, home: string): Promise<string | undefined> {
  return home === '' ? ports.pickFolder('Choose the backup home to restore from', '') : Promise.resolve(home);
}
