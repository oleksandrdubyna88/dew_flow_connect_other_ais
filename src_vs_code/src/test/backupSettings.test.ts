import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { DEFAULTS, envBlock } from '../settingsShape';
import { DEFAULT_VENDORS } from '../vendors';

test('a schedule other than the default, and a folder, each reach the server under their own key', () => {
  assert.deepEqual(envBlock({ ...DEFAULTS, backupSchedule: 'every12h' }, DEFAULT_VENDORS), { COAI_BACKUP_SCHEDULE: 'every12h' });
  assert.deepEqual(envBlock({ ...DEFAULTS, backupSchedule: 'off' }, DEFAULT_VENDORS), { COAI_BACKUP_SCHEDULE: 'off' });
  assert.deepEqual(envBlock({ ...DEFAULTS, backupDirectory: '/mnt/v/backups' }, DEFAULT_VENDORS), { COAI_BACKUP_DIR: '/mnt/v/backups' });
});
