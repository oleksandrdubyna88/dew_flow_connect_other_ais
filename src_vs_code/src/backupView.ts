import { type EndedStatus, type RestoreStatus, isTerminal } from './backupRestoreStatus';
import { FEATURES } from './binaryFeatures';
import { BACKUP_SCHEDULES, isBackupSchedule } from './backupSettings';
import type { BackupAttempt, BackupStatus } from './backupStatus';
import { escapeHtml } from './escapeHtml';

/**
 * The Backup block of Setup › MCP server — E4.S2 of `research/PLAN_data_folder_backup.md` (D15), built from what `coai-mcp --backup-status` last said.
 *
 * <p>Pure and `vscode`-free. {@link backupModel} decides what is SAID and which buttons may be pressed, one value per state of D15, so each state is a row of a table test; {@link backupBlockHtml}
 * draws that value and nothing else. A button that cannot be pressed is drawn disabled with the reason beside it (`studio-disabled-with-reason`'s rule: never a dead control that says nothing).</p>
 *
 * <p>Reported is not configured: the schedule, the folder and the home are the server's own answer when there is one; the settings in this window are drawn only while the server has not answered, and
 * are labelled as the setting.</p>
 */

/** What the probe has learned about the server's backup state. */
export type BackupProbeShown =
  | { readonly kind: 'not-installed' }
  | { readonly kind: 'asking' }
  /** A binary from before `--backup-status`. */
  | { readonly kind: 'old' }
  | { readonly kind: 'unanswered'; readonly why: string; readonly last: BackupStatus | undefined }
  | { readonly kind: 'status'; readonly status: BackupStatus };

/** What the last press answered, kept on the page until the next press or the next state that supersedes it. */
export interface BackupActionShown {
  /** `ok` is a start or a completed restore; `problem` a refusal or a failure; `offer` an answer that asks the person one more question. */
  readonly tone: 'ok' | 'problem' | 'offer';
  readonly text: string;
  /** The follow-up the answer offers: the same series start allowed on the same disk, or the existing series continued here. */
  readonly offer?: 'sameVolume' | 'otherInstallation';
}

export interface BackupViewInput {
  readonly probe: BackupProbeShown;
  /** What the binary lists (`--features`), once settled; `undefined` before that — a cold start is not an older binary. */
  readonly features: readonly string[] | undefined;
  /** This window's own settings, drawn while the server has not answered. */
  readonly scheduleSetting: string;
  readonly folderSetting: string;
  readonly action: BackupActionShown | undefined;
  /** What a press in progress is doing, or empty: the buttons wait for it. */
  readonly working?: string;
  /** The durable status of the last restore (it runs detached): a line while it lives, its end afterwards; none when no restore was started from this machine. */
  readonly restore?: RestoreStatus;
}

export type BackupCommand = 'backupNow' | 'chooseBackupFolder' | 'restoreBackup' | 'startBackupSeries' | 'startBackupSeriesAnyway' | 'adoptBackupSeries';

export interface BackupButton {
  readonly command: BackupCommand;
  readonly label: string;
  readonly enabled: boolean;
  /** Why it cannot be pressed — empty when it can. */
  readonly why: string;
}

export type LineTone = 'hint' | 'warn' | 'error' | 'ok';

export interface BackupLine {
  readonly tone: LineTone;
  readonly text: string;
}

export interface BackupModel {
  /** The schedule the select shows: the server's word when it answered, else the setting. */
  readonly schedule: string;
  /** The extra option for a word that is none of the three, so the select shows what is stored rather than snapping to a legal word. */
  readonly unknownSchedule: string;
  readonly lines: readonly BackupLine[];
  readonly buttons: readonly BackupButton[];
}

/** The feature of `--features` that says the binary has the backup. */
export const DATA_BACKUP_FEATURE: string = FEATURES.dataBackup;

const MIB = 1024 * 1024;

/** What stands for a count the server did not give: absent is not zero. */
export const UNKNOWN_COUNT = '—';

/** A count of files as the page says it; `—` when the server did not give one. */
export function filesText(files: number | undefined): string {
  return files === undefined ? UNKNOWN_COUNT : String(files);
}

/** Bytes as the page says them: a figure and a unit, one decimal under 10; `—` when the server did not give a count. */
export function bytesText(bytes: number | undefined): string {
  if (bytes === undefined) {
    return UNKNOWN_COUNT;
  }
  const units: readonly (readonly [number, string])[] = [[1024 ** 3, 'GB'], [MIB, 'MB'], [1024, 'KB']];
  const unit = units.find(([size]) => bytes >= size);
  if (unit === undefined) {
    return `${bytes} B`;
  }
  const value = bytes / unit[0];

  return `${value < 10 ? value.toFixed(1) : Math.round(value)} ${unit[1]}`;
}

/** An instant as the page says it: UTC, to the minute, so the sentence is the same on every machine. */
export function whenText(utc: string): string {
  const at = Date.parse(utc);

  return Number.isNaN(at) ? 'at an unknown time' : `${new Date(at).toISOString().slice(0, 16).replace('T', ' ')} UTC`;
}

function durationText(startedUtc: string, endedUtc: string): string {
  const seconds = Math.round((Date.parse(endedUtc) - Date.parse(startedUtc)) / 1000);
  if (!Number.isFinite(seconds) || seconds < 0) {
    return '';
  }

  return seconds < 90 ? `${seconds} s` : `${Math.round(seconds / 60)} min`;
}

/** What to do about each reason a backup can fail (D14) — the server's own sentence says what happened, this says what to press. */
export const CURES: Readonly<Record<string, string>> = {
  'folder-missing': 'Reconnect the drive or choose another folder.',
  'folder-not-writable': 'Make the folder writable for this user, or choose another folder.',
  'folder-overlaps-data': 'Choose a folder that is not your data folder, not inside it and not above it.',
  'home-vanished': 'Reconnect the drive the backup lives on. If it is gone for good, choose a folder and start a new series.',
  'other-installation': 'That folder holds the series of another installation. Press Continue this series here to take it over, or choose another folder.',
  'write-failed': 'Check the free space and the drive, then press Back up now.',
  stalled: 'The drive stopped taking data. Check the drive or the network share, then press Back up now.',
  'too-long': 'The run took longer than six hours and was stopped. Check the drive, then press Back up now.',
  'verify-failed': 'What was written did not read back the same. Check the drive, then press Back up now.',
  'snapshot-failed': 'The database could not be copied. Close what holds it, then press Back up now.',
  'bad-manifest': 'A restore point of this series cannot be read. Choose another folder and start a new series.',
  'source-unreadable': 'A folder of your data could not be read. Check its permissions, then press Back up now.',
};

const NOT_BACKUP_BINARY = 'This coai-mcp does not know the data backup. Your choices are saved; update the MCP server to use them.';

function disabled(command: BackupCommand, label: string, why: string): BackupButton {
  return { command, label, enabled: false, why };
}

function enabled(command: BackupCommand, label: string): BackupButton {
  return { command, label, enabled: true, why: '' };
}

const NOTHING_TO_PRESS: readonly BackupCommand[] = ['backupNow', 'chooseBackupFolder', 'restoreBackup'];

const LABELS: Readonly<Record<BackupCommand, string>> = {
  backupNow: 'Back up now',
  chooseBackupFolder: 'Choose…',
  restoreBackup: 'Restore a backup…',
  startBackupSeries: 'Start a new series here',
  startBackupSeriesAnyway: 'Use it anyway',
  adoptBackupSeries: 'Continue this series here',
};

/** The three fixed buttons, all disabled for one reason. */
function allDisabled(why: string): readonly BackupButton[] {
  return NOTHING_TO_PRESS.map((command) => disabled(command, LABELS[command], why));
}

function silent(input: BackupViewInput, line: BackupLine, why: string): BackupModel {
  return { schedule: input.scheduleSetting, unknownSchedule: unknownWord(input.scheduleSetting), lines: [line], buttons: allDisabled(why) };
}

function unknownWord(word: string): string {
  return isBackupSchedule(word) ? '' : word;
}

/** What the page says and offers in every state; while a press is in progress it says what is being done and presses nothing. */
export function backupModel(input: BackupViewInput): BackupModel {
  const model = withRestore(modelOf(input), input.restore);
  if (input.working === undefined || input.working === '') {
    return model;
  }

  return {
    ...model,
    lines: [...model.lines, { tone: 'hint', text: input.working }],
    buttons: model.buttons.map((one) => ({ ...one, enabled: false, why: 'A press is being handled' })),
  };
}

/** The lines a restore adds: its progress while it lives (and the restore button waits for it), what it came to afterwards. */
function restoreLines(restore: RestoreStatus): readonly BackupLine[] {
  if (restore.kind === 'running') {
    return [{ tone: 'hint', text: `A restore is running into ${restore.target} — ${filesText(restore.filesPlaced)} files placed. It goes on if this window is closed.` }];
  }

  return isTerminal(restore) ? [endedLine(restore)] : [];
}

function endedLine(restore: EndedStatus): BackupLine {
  if (restore.kind === 'done') {
    return { tone: 'ok', text: `Restored ${filesText(restore.files)} files, ${bytesText(restore.bytes)} into ${restore.target} — ${whenText(restore.endedUtc)}. Nothing was written to your live data folder.` };
  }
  if (restore.kind === 'failed') {
    return { tone: 'error', text: `The restore into ${restore.target} did not finish — ${whenText(restore.endedUtc)}: ${restore.sentence || restore.reason} The target is as it was.` };
  }

  return { tone: 'error', text: `The restore into ${restore.target} was interrupted (it stopped before it ended). The target was not touched; restore again, and what it left is removed.` };
}

function withRestore(model: BackupModel, restore: RestoreStatus | undefined): BackupModel {
  const lines = restore === undefined ? [] : restoreLines(restore);
  if (lines.length === 0) {
    return model;
  }
  const running = restore?.kind === 'running';

  return {
    ...model,
    lines: [...model.lines, ...lines],
    buttons: model.buttons.map((one) => (running && one.command === 'restoreBackup' ? { ...one, enabled: false, why: 'A restore is already running' } : one)),
  };
}

interface Silent {
  readonly line: BackupLine;
  readonly why: string;
}

const OLD_BINARY: Silent = { line: { tone: 'warn', text: NOT_BACKUP_BINARY }, why: 'The installed coai-mcp has no backup' };

/** What a block that shows no state says, by the probe's kind; a read that failed says why. */
const SILENT_WORDS: Readonly<Record<'not-installed' | 'old' | 'asking', Silent>> = {
  'not-installed': { line: { tone: 'warn', text: 'The MCP server is not installed on this side, so nothing is backed up. Install it first.' }, why: 'The MCP server is not installed' },
  old: OLD_BINARY,
  asking: { line: { tone: 'hint', text: 'Reading the backup state…' }, why: 'The state is being read' },
};

/** The words and the reason of a block that shows no state: the server is old or absent, the read is pending or failed. */
function silentWords(probe: BackupProbeShown): Silent | undefined {
  if (probe.kind === 'status') {
    return undefined;
  }

  return probe.kind === 'unanswered'
    ? { line: { tone: 'warn', text: `The backup state could not be read: ${probe.why}. The next read tries again.` }, why: 'The state could not be read' }
    : SILENT_WORDS[probe.kind];
}

function hasNoBackup(features: readonly string[] | undefined): boolean {
  return features !== undefined && !features.includes(DATA_BACKUP_FEATURE);
}

function modelOf(input: BackupViewInput): BackupModel {
  const { probe } = input;
  const words = hasNoBackup(input.features) ? OLD_BINARY : silentWords(probe);

  return words !== undefined || probe.kind !== 'status' ? silent(input, words!.line, words!.why) : statusModel(probe.status, input.action);
}

/** The failure line: the server's sentence in the error colour, then the cure of its reason. */
function failureLines(attempt: BackupAttempt): readonly BackupLine[] {
  const again = attempt.failuresInARow > 1 ? ` (${attempt.failuresInARow} runs in a row)` : '';
  const cure = CURES[attempt.reason];

  return [
    { tone: 'error', text: `The last attempt failed${again} — ${whenText(attempt.endedUtc)}: ${attempt.sentence || attempt.reason}` },
    ...(cure === undefined ? [] : [{ tone: 'hint' as const, text: cure }]),
  ];
}

function successLine(status: BackupStatus): BackupLine {
  const one = status.lastSuccess;
  if (one === undefined) {
    return { tone: 'hint', text: 'No backup has finished yet.' };
  }
  const took = durationText(one.startedUtc, one.endedUtc);
  const copied = one.copiedFiles === 0 ? 'nothing new was copied' : `${filesText(one.copiedFiles)} files, ${bytesText(one.copiedBytes)} copied`;

  return {
    tone: 'ok',
    text: `Last backup: ${whenText(one.endedUtc)} — complete. ${filesText(one.files)} files, ${bytesText(one.bytes)}; ${copied}${took === '' ? '' : `; took ${took}`}.`,
  };
}

function progressText(status: BackupStatus): string {
  const so = status.running;
  const last = status.lastSuccess;
  const progress = so === undefined ? '' : `${so.phase === '' ? 'copying' : so.phase}: ${filesText(so.files)} files, ${bytesText(so.bytes)} so far`;
  const of = last === undefined ? '' : ` (the last backup was ${bytesText(last.bytes)})`;

  return `A backup is running — ${progress}${of}.`;
}

const INTERRUPTED: BackupLine = { tone: 'warn', text: 'A backup was interrupted — its program ended before it finished. The next scheduled start tries again, or press Back up now.' };

function runLines(status: BackupStatus): readonly BackupLine[] {
  switch (status.run) {
    case 'live':
      return [{ tone: 'hint', text: progressText(status) }];
    case 'interrupted':
      return [INTERRUPTED];
    default:
      return [];
  }
}

function folderLines(status: BackupStatus): readonly BackupLine[] {
  if (status.folder === '') {
    return [{ tone: 'hint', text: 'No backup folder is chosen, so nothing is backed up. Choose one — a drive other than the one holding your data.' }];
  }
  const home = status.home === '' ? '' : ` The backup home is ${status.home}.`;

  return [{ tone: 'hint', text: `Backing up to ${status.folder}.${home}` }];
}

/** The series button an answer asks for, if any. */
function offeredCommand(action: BackupActionShown | undefined): BackupCommand | undefined {
  switch (action?.offer) {
    case 'sameVolume':
      return 'startBackupSeriesAnyway';
    case 'otherInstallation':
      return 'adoptBackupSeries';
    default:
      return undefined;
  }
}

/** The last attempt was refused for another installation's series: the way on is to continue it. */
function adoptAfterAttempt(status: BackupStatus): BackupCommand | undefined {
  return status.lastAttempt?.reason === 'other-installation' ? 'adoptBackupSeries' : undefined;
}

/** Which series button an answer or an attempt asks for, if any; `undefined` when the folder already holds this installation's series (or none is needed). */
function seriesCommand(status: BackupStatus, action: BackupActionShown | undefined): BackupCommand | undefined {
  return offeredCommand(action) ?? adoptAfterAttempt(status) ?? (status.hasSeries ? undefined : 'startBackupSeries');
}

/** The series buttons the state asks for: a start when the folder has no series, a continue when the folder holds another installation's, a pair from an answer that asked. */
function seriesButtons(status: BackupStatus, action: BackupActionShown | undefined): readonly BackupButton[] {
  const command = status.folder === '' ? undefined : seriesCommand(status, action);

  return command === undefined ? [] : [enabled(command, LABELS[command])];
}

function actionLines(action: BackupActionShown | undefined): readonly BackupLine[] {
  if (action === undefined) {
    return [];
  }

  return [{ tone: action.tone === 'ok' ? 'ok' : action.tone === 'problem' ? 'error' : 'warn', text: action.text }];
}

/** Why Back up now cannot be pressed, or empty when it can. */
function backupNowWhy(status: BackupStatus): string {
  if (status.folder === '') {
    return 'Choose a folder first';
  }
  if (status.problem !== '') {
    return 'A setting stops the backup; see the sentence above';
  }

  return seriesWhy(status);
}

function seriesWhy(status: BackupStatus): string {
  if (!status.hasSeries) {
    return 'Start a series in this folder first';
  }

  return status.run === 'live' ? 'A backup is running' : '';
}

function backupNowButton(status: BackupStatus): BackupButton {
  const why = backupNowWhy(status);

  return why === '' ? enabled('backupNow', LABELS.backupNow) : disabled('backupNow', LABELS.backupNow, why);
}

function failedLines(status: BackupStatus): readonly BackupLine[] {
  return status.lastAttempt?.result === 'failed' ? failureLines(status.lastAttempt) : [];
}

function stateLines(status: BackupStatus): readonly BackupLine[] {
  const problem: readonly BackupLine[] = status.problem === '' ? [] : [{ tone: 'error', text: status.problem }];
  const success: readonly BackupLine[] = status.folder === '' ? [] : [successLine(status)];

  return [...problem, ...folderLines(status), ...success];
}

function statusLines(status: BackupStatus, action: BackupActionShown | undefined): readonly BackupLine[] {
  return [...stateLines(status), ...runLines(status), ...failedLines(status), ...actionLines(action)];
}

function statusModel(status: BackupStatus, action: BackupActionShown | undefined): BackupModel {
  return {
    schedule: status.schedule,
    unknownSchedule: unknownWord(status.schedule),
    lines: statusLines(status, action),
    buttons: [
      backupNowButton(status),
      enabled('chooseBackupFolder', LABELS.chooseBackupFolder),
      ...seriesButtons(status, action),
      enabled('restoreBackup', LABELS.restoreBackup),
    ],
  };
}

const TONE_CLASS: Readonly<Record<LineTone, string>> = { hint: 'hint', warn: 'stale', error: 'stale backup-error', ok: 'hint backup-ok' };

function lineHtml(line: BackupLine): string {
  return `<div class="${TONE_CLASS[line.tone]}">${escapeHtml(line.text)}</div>`;
}

function buttonHtml(button: BackupButton): string {
  const why = button.enabled ? '' : ` title="${escapeHtml(button.why)}" disabled`;
  const reason = button.enabled ? '' : ` <span class="hint">${escapeHtml(button.why)}</span>`;

  return `<button class="link" type="button" data-command="${button.command}"${why}>${escapeHtml(button.label)}</button>${reason}`;
}

function scheduleOptions(model: BackupModel): string {
  const known = BACKUP_SCHEDULES.map((one) => `    <option value="${escapeHtml(one.value)}"${one.value === model.schedule ? ' selected' : ''}>${escapeHtml(one.label)}</option>`);
  const unknown = model.unknownSchedule === ''
    ? []
    : [`    <option value="${escapeHtml(model.unknownSchedule)}" selected>${escapeHtml(`${model.unknownSchedule} — not a schedule`)}</option>`];

  return [...known, ...unknown].join('\n');
}

/** The block, as markup. `help` is the one sentence under the title: what a backup is and is not (the page's own help word, from `help.ts`). */
export function backupBlockHtml(model: BackupModel, help: string): string {
  return `<h3>Backup</h3>
<div class="hint">${escapeHtml(help)}</div>
<div class="row backup-schedule"><label for="backupSchedule">Schedule</label>
  <select id="backupSchedule" data-setting="backupSchedule">
${scheduleOptions(model)}
  </select></div>
<div class="backup-state" aria-live="polite">
${model.lines.map(lineHtml).join('\n')}
</div>
<div class="backup-buttons">
${model.buttons.map(buttonHtml).join('\n')}
</div>`;
}
