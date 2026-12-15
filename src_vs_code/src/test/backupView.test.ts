import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import type { BackupAttempt, BackupStatus } from '../backupStatus';
import { type BackupViewInput, DATA_BACKUP_FEATURE, backupBlockHtml, backupModel, bytesText, whenText } from '../backupView';

/**
 * E4.S2.T1 of `research/PLAN_data_folder_backup.md`: every state of D15 as a table. The question each row answers: what would the person see, and what could they press, if the state were drawn wrongly.
 */

function status(over: Partial<BackupStatus> = {}): BackupStatus {
  return {
    schedule: 'daily', problem: '', folder: 'V:\\backups', home: 'V:\\backups\\coai-backups\\default', hasSeries: true, due: false, dueReason: '',
    lastSuccess: undefined, lastAttempt: undefined, run: 'none', running: undefined, ...over,
  };
}

const SUCCESS = { id: 'a', startedUtc: '2026-12-12T05:00:00Z', endedUtc: '2026-12-12T05:02:10Z', files: 118, bytes: 130_023_424, copiedFiles: 3, copiedBytes: 2_097_152 };

function failed(reason: string, sentence = 'It did not work.', failuresInARow = 1): BackupAttempt {
  return { result: 'failed', reason, sentence, endedUtc: '2026-12-12T05:00:09Z', failuresInARow };
}

function input(probe: BackupViewInput['probe'], over: Partial<BackupViewInput> = {}): BackupViewInput {
  return { probe, features: [DATA_BACKUP_FEATURE], scheduleSetting: 'daily', folderSetting: '', action: undefined, ...over };
}

const text = (model: ReturnType<typeof backupModel>): string => model.lines.map((line) => line.text).join('\n');
const pressable = (model: ReturnType<typeof backupModel>): string[] => model.buttons.filter((one) => one.enabled).map((one) => one.command);

test('a server without the backup: the settings are saved, every button is disabled, one line says so', () => {
  for (const probe of [{ kind: 'old' as const }, { kind: 'status' as const, status: status() }]) {
    const model = backupModel(input(probe, { features: ['bugzRuntime'] }));

    assert.deepEqual(pressable(model), []);
    assert.equal(model.lines.length, 1);
    assert.match(text(model), /does not know the data backup/u);
    assert.ok(model.buttons.every((one) => one.why !== ''), 'a disabled button says why');
  }
});

test('features not settled yet are not an older binary: the probe decides', () => {
  const model = backupModel(input({ kind: 'status', status: status() }, { features: undefined }));

  assert.deepEqual(pressable(model), ['backupNow', 'chooseBackupFolder', 'restoreBackup']);
});

test('not installed, asking and unanswered each say so and press nothing', () => {
  assert.match(text(backupModel(input({ kind: 'not-installed' }))), /not installed/u);
  assert.match(text(backupModel(input({ kind: 'asking' }))), /Reading the backup state/u);
  const unanswered = backupModel(input({ kind: 'unanswered', why: 'coai-mcp exited 70', last: undefined }));

  assert.match(text(unanswered), /could not be read: coai-mcp exited 70/u);
  for (const probe of [{ kind: 'not-installed' as const }, { kind: 'asking' as const }]) {
    assert.deepEqual(pressable(backupModel(input(probe))), []);
  }
  assert.deepEqual(pressable(unanswered), []);
});

test('no folder: nothing is backed up, only Choose and Restore can be pressed, and Back up now says why not', () => {
  const model = backupModel(input({ kind: 'status', status: status({ folder: '', home: '', hasSeries: false }) }));

  assert.match(text(model), /No backup folder is chosen, so nothing is backed up/u);
  assert.deepEqual(pressable(model), ['chooseBackupFolder', 'restoreBackup']);
  assert.equal(model.buttons.find((one) => one.command === 'backupNow')?.why, 'Choose a folder first');
});

test('a folder with no series offers Start a new series here, and Back up now waits for it', () => {
  const model = backupModel(input({ kind: 'status', status: status({ hasSeries: false, home: '' }) }));

  assert.deepEqual(pressable(model), ['chooseBackupFolder', 'startBackupSeries', 'restoreBackup']);
  assert.equal(model.buttons.find((one) => one.command === 'backupNow')?.why, 'Start a series in this folder first');
});

test('a complete backup: time, "complete", files, size, what was copied, how long; Back up now is open', () => {
  const model = backupModel(input({ kind: 'status', status: status({ lastSuccess: SUCCESS }) }));

  assert.match(text(model), /Last backup: 2026-12-12 05:02 UTC — complete\. 118 files, 124 MB; 3 files, 2\.0 MB copied; took 2 min\./u);
  assert.deepEqual(pressable(model), ['backupNow', 'chooseBackupFolder', 'restoreBackup']);
  assert.match(text(model), /Backing up to V:\\backups\. The backup home is V:\\backups\\coai-backups\\default\./u);
});

test('a backup that copied nothing new says so', () => {
  const model = backupModel(input({ kind: 'status', status: status({ lastSuccess: { ...SUCCESS, copiedFiles: 0, copiedBytes: 0 } }) }));

  assert.match(text(model), /nothing new was copied/u);
});

test('a failed attempt: the server sentence in the error tone, then the cure of its reason; runs in a row are counted', () => {
  const model = backupModel(input({ kind: 'status', status: status({ lastAttempt: failed('folder-missing', 'The folder V:\\backups is not there.', 3) }) }));

  const error = model.lines.find((line) => line.tone === 'error');
  assert.match(error?.text ?? '', /failed \(3 runs in a row\).*The folder V:\\backups is not there\./u);
  assert.match(text(model), /Reconnect the drive or choose another folder\./u);
});

test('every reason of D14 has a cure the page prints', () => {
  const reasons = ['folder-missing', 'folder-not-writable', 'folder-overlaps-data', 'home-vanished', 'other-installation', 'write-failed', 'stalled', 'too-long', 'verify-failed', 'snapshot-failed', 'bad-manifest', 'source-unreadable'];
  for (const reason of reasons) {
    const model = backupModel(input({ kind: 'status', status: status({ lastAttempt: failed(reason) }) }));

    assert.ok(model.lines.some((line) => line.tone === 'hint' && line.text.length > 20 && !line.text.startsWith('Backing')), `${reason} has a cure line`);
  }
});

test('a reason the page does not know still shows the server sentence, without a made-up cure', () => {
  const model = backupModel(input({ kind: 'status', status: status({ lastAttempt: failed('brand-new-reason', 'Something new.') }) }));

  assert.match(text(model), /Something new\./u);
  assert.equal(model.lines.filter((line) => line.tone === 'hint').length, 2, 'the folder line and the empty-success line only');
});

test('a live run shows its progress and Back up now is closed while it runs', () => {
  const model = backupModel(input({ kind: 'status', status: status({
    run: 'live', lastSuccess: SUCCESS, running: { phase: 'copying', files: 31, bytes: 32_505_856, startedUtc: '2026-12-12T05:00:00Z' },
  }) }));

  assert.match(text(model), /A backup is running — copying: 31 files, 31 MB so far \(the last backup was 124 MB\)\./u);
  assert.equal(model.buttons.find((one) => one.command === 'backupNow')?.enabled, false);
  assert.equal(model.buttons.find((one) => one.command === 'backupNow')?.why, 'A backup is running');
});

test('an interrupted run says so, and Back up now stays open', () => {
  const model = backupModel(input({ kind: 'status', status: status({ run: 'interrupted' }) }));

  assert.match(text(model), /was interrupted/u);
  assert.ok(pressable(model).includes('backupNow'));
});

test('an unknown schedule word is shown as it is stored, with the server sentence, and Back up now is closed', () => {
  const model = backupModel(input({ kind: 'status', status: status({ schedule: 'weekly', problem: 'The schedule weekly is not one of off, daily, every12h.' }) }));

  assert.equal(model.unknownSchedule, 'weekly');
  assert.equal(model.schedule, 'weekly');
  assert.match(text(model), /not one of off, daily, every12h/u);
  assert.equal(model.buttons.find((one) => one.command === 'backupNow')?.enabled, false);
  assert.match(backupBlockHtml(model, 'help'), /<option value="weekly" selected>weekly — not a schedule<\/option>/u);
});

test('the two series states: another installation offers Continue, a same-disk answer offers Use it anyway, and neither offers a second start', () => {
  const other = backupModel(input({ kind: 'status', status: status({ hasSeries: false, lastAttempt: failed('other-installation') }) }));
  assert.deepEqual(pressable(other), ['chooseBackupFolder', 'adoptBackupSeries', 'restoreBackup']);

  const same = backupModel(input({ kind: 'status', status: status({ hasSeries: false }) }, { action: { tone: 'offer', text: 'This folder is on the same disk as your data.', offer: 'sameVolume' } }));
  assert.deepEqual(pressable(same), ['chooseBackupFolder', 'startBackupSeriesAnyway', 'restoreBackup']);
  assert.match(text(same), /same disk as your data/u);

  const answered = backupModel(input({ kind: 'status', status: status({ hasSeries: false }) }, { action: { tone: 'offer', text: 'Another installation owns it.', offer: 'otherInstallation' } }));
  assert.deepEqual(pressable(answered), ['chooseBackupFolder', 'adoptBackupSeries', 'restoreBackup']);
});

test('what the last press answered is drawn in its own tone', () => {
  const ok = backupModel(input({ kind: 'status', status: status() }, { action: { tone: 'ok', text: 'A backup has started.' } }));
  const bad = backupModel(input({ kind: 'status', status: status() }, { action: { tone: 'problem', text: 'The folder is not there.' } }));

  assert.equal(ok.lines.at(-1)?.tone, 'ok');
  assert.equal(bad.lines.at(-1)?.tone, 'error');
});

test('a setting that stops the backup is the first line in the error tone, and closes Back up now', () => {
  const model = backupModel(input({ kind: 'status', status: status({ problem: 'The folder is inside your data folder.' }) }));

  assert.equal(model.lines[0]?.tone, 'error');
  assert.equal(model.buttons.find((one) => one.command === 'backupNow')?.enabled, false);
});

test('the markup escapes what the server says and draws a disabled button with its reason', () => {
  const html = backupBlockHtml(backupModel(input({ kind: 'status', status: status({ problem: '<img src=x onerror=1>' }) })), 'Help & more');

  assert.doesNotMatch(html, /<img/u);
  assert.match(html, /&lt;img src=x onerror=1&gt;/u);
  assert.match(html, /Help &amp; more/u);
  assert.match(html, /<button class="link" type="button" data-command="backupNow" title="[^"]+" disabled>Back up now<\/button> <span class="hint">/u);
  assert.match(html, /<select id="backupSchedule" data-setting="backupSchedule">/u);
});

test('sizes and instants read the same everywhere', () => {
  assert.equal(bytesText(512), '512 B');
  assert.equal(bytesText(2048), '2.0 KB');
  assert.equal(bytesText(1_500_000), '1.4 MB');
  assert.equal(bytesText(5 * 1024 ** 3), '5.0 GB');
  assert.equal(whenText('2026-12-12T05:02:10Z'), '2026-12-12 05:02 UTC');
  assert.equal(whenText('nonsense'), 'at an unknown time');
});

test('a press in progress says what is being done and presses nothing', () => {
  const model = backupModel({ ...input({ kind: 'status', status: status({ lastSuccess: SUCCESS }) }), working: 'Starting a backup…' });

  assert.equal(model.lines.at(-1)?.text, 'Starting a backup…');
  assert.deepEqual(pressable(model), []);
  assert.ok(model.buttons.every((one) => one.why === 'A press is being handled'));
});

test('a run under a minute and a half is said in seconds', () => {
  const quick = { ...SUCCESS, endedUtc: '2026-12-12T05:00:40Z' };

  assert.match(text(backupModel(input({ kind: 'status', status: status({ lastSuccess: quick }) }))), /took 40 s\./u);
});

test('a count the server did not give is drawn as — and carries no number, in the last backup and in a running one; a real 0 is drawn as 0', () => {
  const unknown = backupModel(input({ kind: 'status', status: status({ lastSuccess: { ...SUCCESS, files: undefined, bytes: undefined, copiedFiles: undefined, copiedBytes: undefined } }) }));
  const zero = backupModel(input({ kind: 'status', status: status({ lastSuccess: { ...SUCCESS, files: 0, bytes: 0 } }) }));
  const live = backupModel(input({ kind: 'status', status: status({ run: 'live', running: { phase: 'copying', files: undefined, bytes: undefined, startedUtc: '2026-12-12T05:00:00Z' } }) }));

  assert.match(text(unknown), /— files, —/u);
  assert.doesNotMatch(text(unknown), /\b0 files\b/u, 'absent is not zero');
  assert.match(text(zero), /0 files, 0 B/u);
  assert.match(text(live), /— files, — so far/u);
  assert.equal(bytesText(undefined), '—');
});

test('a restore that runs says how far it is and waits the restore button, the others stay; its end stays in the block', () => {
  const run = { runId: 'r1', id: 'p', target: '/home/me/restored', startedUtc: 's', updatedUtc: 'u', filesPlaced: 12 };
  const probe = { kind: 'status' as const, status: status() };

  const running = backupModel(input(probe, { restore: { kind: 'running', ...run } }));
  const unknownCount = backupModel(input(probe, { restore: { kind: 'running', ...run, filesPlaced: undefined } }));
  const done = backupModel(input(probe, { restore: { kind: 'done', ...run, files: 4, bytes: 2048, sentence: '', endedUtc: '2026-12-13T12:00:00Z' } }));
  const failed = backupModel(input(probe, { restore: { kind: 'failed', ...run, reason: 'verify-failed', sentence: 'A file failed its hash.', endedUtc: '2026-12-13T12:00:00Z' } }));
  const interrupted = backupModel(input(probe, { restore: { kind: 'interrupted', ...run } }));

  assert.match(text(running), /A restore is running into \/home\/me\/restored — 12 files placed\. It goes on if this window is closed\./u);
  assert.match(text(unknownCount), /— files placed/u);
  assert.deepEqual(pressable(running), ['backupNow', 'chooseBackupFolder']);
  assert.match(running.buttons.find((one) => one.command === 'restoreBackup')?.why ?? '', /already running/u);
  assert.match(text(done), /Restored 4 files, 2\.0 KB into \/home\/me\/restored/u);
  assert.match(text(failed), /did not finish.*A file failed its hash\. The target is as it was/u);
  assert.match(text(interrupted), /was interrupted .*restore again/u);
  for (const ended of [done, failed, interrupted]) {
    assert.ok(pressable(ended).includes('restoreBackup'), 'an ended restore does not hold the button');
  }
  assert.doesNotMatch(text(backupModel(input(probe, { restore: { kind: 'none' } }))), /restore/iu);
});
