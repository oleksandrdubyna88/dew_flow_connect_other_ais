import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { catalogHtml } from '../catalogPage';
import type { BackupAttempt, BackupStatus } from '../backupStatus';
import { DATA_BACKUP_FEATURE, type BackupViewInput } from '../backupView';
import type { DataLocation } from '../dataDir';
import type { PanelState } from '../panelView';
import { lastWrite, panelState, pressCommand, runPanel, work } from './panelPageHarness';

/**
 * The Backup block of Setup › MCP server, RUN — not read (`.agents/PROJECT.md`: a webview page is tested by running it).
 *
 * <p>The page is the Settings page painted for the place that holds the block; its script is executed against the harness's DOM and what is asserted is what a person SEES (the controls the
 * page drew) and what a press POSTS. Each test says what it would see if the behaviour were deleted.</p>
 */

const WHERE: DataLocation = {
  directory: '/srv/coai/windows', side: 'windows', ignoredSide: '', alsoWatched: [], refusal: '', notes: [],
  env: { COAI_DATA_DIR: '/srv/coai', COAI_DATA_SIDE: 'windows' }, source: 'this side',
};

function status(over: Partial<BackupStatus> = {}): BackupStatus {
  return {
    schedule: 'daily', problem: '', folder: 'V:\\backups', home: 'V:\\backups\\coai-backups\\default', hasSeries: true, due: false, dueReason: '',
    lastSuccess: undefined, lastAttempt: undefined, run: 'none', running: undefined, ...over,
  };
}

function failed(reason: string, sentence: string): BackupAttempt {
  return { result: 'failed', reason, sentence, endedUtc: '2026-12-12T05:00:09Z', failuresInARow: 1 };
}

function pageWith(backup: BackupViewInput | undefined): ReturnType<typeof runPanel> {
  const state: PanelState = {
    ...panelState('setup/mcp', { storage: WHERE, server: { kind: 'known', version: '0.61.0', remembered: false, updateOffered: false } }),
    ...(backup === undefined ? {} : { backup }),
  };

  return runPanel(state, { html: catalogHtml(state, 'test-nonce', 'setup/mcp') });
}

const answered = (s: BackupStatus, over: Partial<BackupViewInput> = {}): BackupViewInput => ({
  probe: { kind: 'status', status: s }, features: [DATA_BACKUP_FEATURE], scheduleSetting: 'daily', folderSetting: s.folder, action: undefined, ...over,
});

const commandsOf = (page: ReturnType<typeof runPanel>): string[] => page.commands.map((one) => one.dataset['command'] ?? '');

test('the block is drawn on Setup › MCP server, with its schedule select and its three fixed buttons', () => {
  const page = pageWith(answered(status()));
  const schedule = page.controls.find((one) => one.dataset['setting'] === 'backupSchedule');

  assert.ok(schedule !== undefined, 'without the block, the page has no schedule select');
  assert.deepEqual(schedule.options.map((one) => one.value), ['off', 'daily', 'every12h']);
  assert.equal(schedule.value, 'daily');
  for (const command of ['backupNow', 'chooseBackupFolder', 'restoreBackup']) {
    assert.ok(commandsOf(page).includes(command), `the page draws no ${command} button`);
  }
});

test('choosing a schedule posts the setting, so deleting the select leaves the person with no way to change it', () => {
  const page = pageWith(answered(status()));
  const schedule = page.controls.find((one) => one.dataset['setting'] === 'backupSchedule');
  assert.ok(schedule !== undefined);

  schedule.value = 'every12h';
  schedule.fire('change');

  const write = lastWrite(page);
  assert.deepEqual({ type: write['type'], key: write['key'], value: write['value'] }, { type: 'setting', key: 'backupSchedule', value: 'every12h' });
});

test('Back up now, Choose… and Restore a backup… post their commands, and nothing else', () => {
  for (const command of ['backupNow', 'chooseBackupFolder', 'restoreBackup']) {
    const page = pageWith(answered(status()));

    pressCommand(page, command);

    assert.deepEqual(work(page), [{ type: 'command', command, id: undefined }]);
  }
});

test('a failed state draws its cure beside the server sentence, in the page itself', () => {
  const page = pageWith(answered(status({ lastAttempt: failed('folder-missing', 'The folder V:\\backups is not there.') })));

  assert.match(page.html, /The folder V:\\backups is not there\./u);
  assert.match(page.html, /Reconnect the drive or choose another folder\./u);
  assert.match(page.html, /class="stale backup-error"/u);
});

test('a binary without the backup draws every button disabled, and a press does nothing', () => {
  const page = pageWith(answered(status(), { features: ['bugzRuntime'] }));
  const buttons = page.commands.filter((one) => ['backupNow', 'chooseBackupFolder', 'restoreBackup'].includes(one.dataset['command'] ?? ''));

  assert.equal(buttons.length, 3, 'the buttons are still drawn, so the person sees what is missing');
  assert.ok(buttons.every((one) => one.disabled), 'a button the binary cannot serve must be disabled');
  assert.match(page.html, /does not know the data backup/u);
  const schedule = page.controls.find((one) => one.dataset['setting'] === 'backupSchedule');
  assert.equal(schedule?.disabled, false, 'the settings are still saved');
});

test('a live run is drawn with its progress, and Back up now is disabled while it runs', () => {
  const page = pageWith(answered(status({ run: 'live', running: { phase: 'copying', files: 31, bytes: 32_505_856, startedUtc: '2026-12-12T05:00:00Z' } })));
  const now = page.commands.find((one) => one.dataset['command'] === 'backupNow');

  assert.match(page.html, /A backup is running — copying: 31 files, 31 MB so far/u);
  assert.equal(now?.disabled, true);
});

test('another installation offers Continue this series here, which posts its command and offers no second start', () => {
  const page = pageWith(answered(status({ hasSeries: false, lastAttempt: failed('other-installation', 'That folder holds another installation.') })));

  assert.ok(commandsOf(page).includes('adoptBackupSeries'));
  assert.equal(commandsOf(page).includes('startBackupSeries'), false, 'a second start over a marker is never offered');
  pressCommand(page, 'adoptBackupSeries');
  assert.deepEqual(work(page), [{ type: 'command', command: 'adoptBackupSeries', id: undefined }]);
});

test('a folder on the data disk offers Use it anyway', () => {
  const page = pageWith(answered(status({ hasSeries: false }), { action: { tone: 'offer', text: 'This folder is on the same disk as your data.', offer: 'sameVolume' } }));

  pressCommand(page, 'startBackupSeriesAnyway');
  assert.deepEqual(work(page), [{ type: 'command', command: 'startBackupSeriesAnyway', id: undefined }]);
});

test('a window that is not showing the block draws none of it', () => {
  const page = pageWith(undefined);

  assert.equal(commandsOf(page).includes('backupNow'), false);
  assert.equal(page.controls.some((one) => one.dataset['setting'] === 'backupSchedule'), false);
});
