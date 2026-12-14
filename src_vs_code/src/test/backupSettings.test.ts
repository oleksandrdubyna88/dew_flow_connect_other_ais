import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { test } from 'node:test';

import { BACKUP_SCHEDULES, BACKUP_SCHEDULE_DEFAULT, backupFolderHere, isBackupSchedule } from '../backupSettings';
import { NEVER_TRANSFERRED, declaredSettings, exportedSettings } from '../configTransfer';
import { BACKUP_DIRECTORY, PATH_SETTINGS } from '../pathSettings';
import { ALWAYS_PER_SIDE, DEFAULTS, envBlock, keptPerSide, settingsFrom } from '../settingsShape';
import { DEFAULT_VENDORS } from '../vendors';

/**
 * E4.S1 of `research/PLAN_data_folder_backup.md`: the two settings, and how they travel. The wire is the settings file the server reads (`COAI_BACKUP_SCHEDULE`, `COAI_BACKUP_DIR`); a pristine configuration
 * still writes nothing, so a window that never chose a folder is byte for byte what it was.
 */

const shipped = () => declaredSettings(JSON.parse(fs.readFileSync(path.join(__dirname, '..', '..', 'package.json'), 'utf8')));
const reading = (values: Record<string, unknown>) => (key: string): unknown => values[key];

test('nothing set writes nothing: the default schedule and no folder are the server\'s own defaults', () => {
  assert.deepEqual(envBlock(DEFAULTS, DEFAULT_VENDORS), {});
  assert.equal(DEFAULTS.backupSchedule, BACKUP_SCHEDULE_DEFAULT);
  assert.equal(DEFAULTS.backupDirectory, '');
});

test('a schedule other than the default, and a folder, each reach the server under their own key', () => {
  assert.deepEqual(envBlock({ ...DEFAULTS, backupSchedule: 'every12h' }, DEFAULT_VENDORS), { COAI_BACKUP_SCHEDULE: 'every12h' });
  assert.deepEqual(envBlock({ ...DEFAULTS, backupSchedule: 'off' }, DEFAULT_VENDORS), { COAI_BACKUP_SCHEDULE: 'off' });
  assert.deepEqual(envBlock({ ...DEFAULTS, backupDirectory: '/mnt/v/backups' }, DEFAULT_VENDORS), { COAI_BACKUP_DIR: '/mnt/v/backups' });
});

test('an unknown schedule word is carried to the server, which refuses it, and never read as daily', () => {
  const read = settingsFrom(reading({ backupSchedule: 'weekly' }));

  assert.equal(read.backupSchedule, 'weekly');
  assert.deepEqual(envBlock(read, DEFAULT_VENDORS), { COAI_BACKUP_SCHEDULE: 'weekly' });
  assert.equal(isBackupSchedule('weekly'), false);
  assert.deepEqual(BACKUP_SCHEDULES.map((one) => one.value), ['off', 'daily', 'every12h']);
});

test('an empty or missing schedule is daily, and a folder is trimmed', () => {
  assert.equal(settingsFrom(reading({})).backupSchedule, 'daily');
  assert.equal(settingsFrom(reading({ backupSchedule: '  ' })).backupSchedule, 'daily');
  assert.equal(settingsFrom(reading({ backupDirectory: '  /srv/backups  ' })).backupDirectory, process.platform === 'win32' ? '' : '/srv/backups');
});

test('a folder spelled for the other operating system is not this side\'s: nothing is backed up there', () => {
  assert.equal(backupFolderHere('V:\\backups', false), '', 'a Windows path in a WSL window');
  assert.equal(backupFolderHere('/mnt/v/backups', true), '', 'a POSIX path in a Windows window');
  assert.equal(backupFolderHere('/mnt/v/backups', false), '/mnt/v/backups');
  assert.equal(backupFolderHere('V:\\backups', true), 'V:\\backups');
  assert.equal(backupFolderHere('  ', false), '');
});

test('the folder is kept per side whatever the switch says, the schedule is shared between sides, and neither is ever exported', () => {
  assert.ok(ALWAYS_PER_SIDE.includes('backupDirectory'));
  assert.equal(keptPerSide(false, 'backupDirectory'), true, 'a folder saved in a WSL window is not the Windows window\'s');
  assert.equal(keptPerSide(false, 'backupSchedule'), false);
  assert.ok(Object.hasOwn(NEVER_TRANSFERRED, 'backupDirectory'));
  assert.ok(Object.hasOwn(NEVER_TRANSFERRED, 'backupSchedule'), 'a schedule carried to a machine with another drive would start or stop its backups unasked');
});

test('a config file never carries the backup schedule or folder, and an import leaves this machine\'s own', () => {
  const out = exportedSettings(shipped(), reading({ backupSchedule: 'every12h', backupDirectory: 'V:/b', maxConcurrency: 7 }));

  assert.equal(Object.hasOwn(out, 'backupSchedule'), false);
  assert.equal(Object.hasOwn(out, 'backupDirectory'), false);
});

test('the folder is registered as a path setting the server judges, drawn on Setup', () => {
  assert.ok(PATH_SETTINGS.includes(BACKUP_DIRECTORY));
  assert.equal(BACKUP_DIRECTORY.saidBy, 'server');
  assert.equal(BACKUP_DIRECTORY.place, 'setup/mcp');
  assert.equal(BACKUP_DIRECTORY.wireKey, 'COAI_BACKUP_DIR');
  assert.equal(BACKUP_DIRECTORY.asksDisk, false, 'a folder on a NAS is never statted at a start: the last attempt is the finding');
});
