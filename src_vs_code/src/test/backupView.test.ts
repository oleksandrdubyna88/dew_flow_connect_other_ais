import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import type { BackupAttempt, BackupStatus } from '../backupStatus';
import { type BackupViewInput, DATA_BACKUP_FEATURE, backupModel } from '../backupView';

/**
 * E4.S2.T1 of `research/PLAN_data_folder_backup.md`: every state of D15 as a table. The question each row answers: what would the person see, and what could they press, if the state were drawn wrongly.
 */

function status(over: Partial<BackupStatus> = {}): BackupStatus {
  return {
    schedule: 'daily', problem: '', folder: 'V:\\backups', home: 'V:\\backups\\coai-backups\\default', hasSeries: true, due: false, dueReason: '',
    lastSuccess: undefined, lastAttempt: undefined, run: 'none', running: undefined, ...over,
  };
}

function failed(reason: string, sentence = 'It did not work.', failuresInARow = 1): BackupAttempt {
  return { result: 'failed', reason, sentence, endedUtc: '2026-12-12T05:00:09Z', failuresInARow };
}

function input(probe: BackupViewInput['probe'], over: Partial<BackupViewInput> = {}): BackupViewInput {
  return { probe, features: [DATA_BACKUP_FEATURE], scheduleSetting: 'daily', folderSetting: '', action: undefined, ...over };
}

const text = (model: ReturnType<typeof backupModel>): string => model.lines.map((line) => line.text).join('\n');

test('a failed attempt: the server sentence in the error tone, then the cure of its reason; runs in a row are counted', () => {
  const model = backupModel(input({ kind: 'status', status: status({ lastAttempt: failed('folder-missing', 'The folder V:\\backups is not there.', 3) }) }));

  const error = model.lines.find((line) => line.tone === 'error');
  assert.match(error?.text ?? '', /failed \(3 runs in a row\).*The folder V:\\backups is not there\./u);
  assert.match(text(model), /Reconnect the drive or choose another folder\./u);
});
