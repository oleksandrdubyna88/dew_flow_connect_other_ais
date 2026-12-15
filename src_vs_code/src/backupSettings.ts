import { spelledForTheOtherOs } from './pathFamily';

/**
 * The three words of `coai.backupSchedule` (D2 of `research/PLAN_data_folder_backup.md`), the one list the setting, the page's select and the server's own refusal agree on.
 *
 * <p>Pure and `vscode`-free, like `settingsShape.ts`, which reads the default from here. The server decides what an unknown word means: it refuses it, lists these three and writes
 * nothing, and `--backup-status` carries that sentence, so the extension carries an unknown word to it and never reads one as `daily`.</p>
 */

/** What the server does when the setting is absent: a backup at the first start of the backup day (after 05:00 local time). */
export const BACKUP_SCHEDULE_DEFAULT = 'daily';

/** One legal schedule: the word on the wire and what the select shows. */
export interface BackupScheduleChoice {
  readonly value: string;
  readonly label: string;
}

export const BACKUP_SCHEDULES: readonly BackupScheduleChoice[] = [
  { value: 'off', label: 'Off — no automatic backup' },
  { value: 'daily', label: 'Daily — at the first start after 5 a.m.' },
  { value: 'every12h', label: 'Every 12 hours' },
];

/** Whether the word is one the server accepts. */
export function isBackupSchedule(word: string): boolean {
  return BACKUP_SCHEDULES.some((one) => one.value === word);
}

/**
 * The folder THIS side may use out of what was saved: a value spelled for the other operating system is the other side's (a Windows `V:\backups` read in WSL would be a relative path under the host's
 * working directory), so it is not used here and nothing is backed up — the rule `chooseStorage` applies to the shared data folder. Empty stays empty.
 */
export function backupFolderHere(saved: string, windows: boolean): string {
  const folder = saved.trim();

  return spelledForTheOtherOs(folder, windows) ? '' : folder;
}
