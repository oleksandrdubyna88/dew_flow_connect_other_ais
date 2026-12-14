import * as assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import * as vscode from 'vscode';

import { activated, until } from './missingDataRootScenario';

/**
 * The two backup settings in a real editor (E4.S3 of `research/PLAN_data_folder_backup.md`): a person sets `coai.backupSchedule` and
 * `coai.backupDirectory`, and the settings file the shipped extension writes for ITS server — the one `--backup` reads — carries
 * `COAI_BACKUP_SCHEDULE` and `COAI_BACKUP_DIR`; put back to the defaults, the file carries neither (the server's own defaults hold).
 *
 * <p><b>What it drives for real.</b> The shipped extension, activated by the editor; the real configuration store; the real mirror
 * writing `settings.json` into this launch's data directory. <b>What it does NOT drive.</b> A host cannot press a webview button or
 * answer a folder dialog, so the Backup block's buttons are page tests that RUN the page (`backupBlockPage.test.ts`); that the three
 * commands are registered is the scenario "every command its manifest declares is really registered".</p>
 */

/** What the settings file carries for the two backup names, or undefined while it is not there. */
function wired(file: string): Readonly<Record<string, unknown>> | undefined {
  try {
    return JSON.parse(fs.readFileSync(file, 'utf8')) as Record<string, unknown>;
  } catch {
    return undefined;
  }
}

export async function theBackupSettingsReachTheServerInARealEditor(): Promise<void> {
  const home = process.env['COAI_DATA_DIR'] ?? '';
  assert.ok(home.length > 0, 'the launcher did not give this host a data directory of its own');
  await activated();
  const folder = fs.mkdtempSync(path.join(path.dirname(home), 'backup-folder-'));
  const config = (): vscode.WorkspaceConfiguration => vscode.workspace.getConfiguration('coai');
  const file = path.join(home, 'settings.json');
  try {
    await config().update('backupSchedule', 'every12h', vscode.ConfigurationTarget.Global);
    await config().update('backupDirectory', folder, vscode.ConfigurationTarget.Global);
    await until(() => wired(file)?.['COAI_BACKUP_DIR'] === folder, 'the backup folder never reached the file this side\'s server reads');
    assert.equal(wired(file)?.['COAI_BACKUP_SCHEDULE'], 'every12h', 'the schedule did not reach the server\'s file with the folder');

    await config().update('backupSchedule', undefined, vscode.ConfigurationTarget.Global);
    await config().update('backupDirectory', undefined, vscode.ConfigurationTarget.Global);
    await until(() => wired(file) !== undefined && wired(file)?.['COAI_BACKUP_DIR'] === undefined, 'putting the folder back to none did not take it out of the server\'s file');
    assert.equal(wired(file)?.['COAI_BACKUP_SCHEDULE'], undefined, 'the default schedule is written nowhere: the server\'s own default holds');
  } finally {
    await config().update('backupSchedule', undefined, vscode.ConfigurationTarget.Global);
    await config().update('backupDirectory', undefined, vscode.ConfigurationTarget.Global);
    fs.rmSync(folder, { recursive: true, force: true });
  }
}
