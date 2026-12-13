import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { backupFolderRefusal } from '../backupFolderRule';
import { type BackupPorts, DETACH_CAP_MS, adoptSeries, backupNow, chooseFolder, restoreBackup, startSeries } from '../backupFlows';
import type { RestorePoint } from '../backupStatus';

/**
 * E4.S3 of `research/PLAN_data_folder_backup.md`: every press as a flow over fake ports — the server answers what a table says, the pickers answer what a test says, and what each press SPAWNED is the
 * assertion. Each test says what it would see if the behaviour were deleted.
 */

const within = (outer: string, inner: string): boolean => inner === outer || inner.startsWith(`${outer}/`);

interface Fake {
  readonly ports: BackupPorts;
  readonly spawned: string[][];
  readonly saved: string[];
}

/** A server that answers each spawn by its first two arguments; a status answers with the folder that was saved. */
function fake(answers: Readonly<Record<string, readonly [number, object]>>, over: Partial<BackupPorts> = {}): Fake {
  const spawned: string[][] = [];
  const saved: string[] = [];
  const ports: BackupPorts = {
    executable: () => '/usr/bin/coai-mcp',
    run: (args) => {
      spawned.push([...args]);
      if (args[0] === '--backup-status') {
        return Promise.resolve({ code: 0, output: JSON.stringify({ schedule: 'daily', folder: saved.at(-1) ?? '', run: 'none' }) });
      }
      const [code, body] = answers[args.slice(0, 2).join(' ')] ?? [0, { result: 'done' }];

      return Promise.resolve({ code, output: JSON.stringify(body) });
    },
    dataDirectory: () => '/srv/coai',
    within,
    pickFolder: () => Promise.resolve('/mnt/v/backups'),
    saveFolder: (folder) => { saved.push(folder); return Promise.resolve(); },
    pickPoint: (points) => Promise.resolve(points[0]),
    pause: () => Promise.resolve(),
    changed: () => undefined,
    restoreStatusFile: () => '/store/backup-restore-status.json',
    ...over,
  };

  return { ports, spawned, saved };
}

const DETACH = '--backup --detach';
const START = '--backup --start-new-series';

test('the overlap rule: the data folder, inside it and above it are refused; a sibling is not; nothing chosen is refused', () => {
  assert.match(backupFolderRefusal('/srv/coai', '/srv/coai', within), /is your data folder or inside it/u);
  assert.match(backupFolderRefusal('/srv/coai/backups', '/srv/coai', within), /is your data folder or inside it/u);
  assert.match(backupFolderRefusal('/srv', '/srv/coai', within), /contains your data folder/u);
  assert.equal(backupFolderRefusal('/srv/coai2', '/srv/coai', within), '', 'a name that only starts the same is not inside');
  assert.equal(backupFolderRefusal('/mnt/v/backups', '/srv/coai', within), '');
  assert.match(backupFolderRefusal('  ', '/srv/coai', within), /No folder was chosen/u);
});

test('Back up now answers what --backup --detach answered: started, a run already live, a failure', async () => {
  const started = fake({ [DETACH]: [0, { result: 'started', runId: 'r1' }] });
  assert.deepEqual(await backupNow(started.ports), { tone: 'ok', text: 'A backup has started (r1). This block shows its progress.' });
  assert.deepEqual(started.spawned, [['--backup', '--detach']]);

  const held = await backupNow(fake({ [DETACH]: [75, { result: 'held', sentence: 'A backup is already running.' }] }).ports);
  assert.deepEqual(held, { tone: 'problem', text: 'A backup is already running.' });

  const failedAtOnce = await backupNow(fake({ [DETACH]: [78, { result: 'refused', reason: 'folder-missing', sentence: 'The folder is not there.' }] }).ports);
  assert.deepEqual(failedAtOnce, { tone: 'problem', text: 'The folder is not there.' });
});

test('an older binary and a server that is not installed are said, never swallowed', async () => {
  assert.match((await backupNow(fake({ [DETACH]: [64, {}] }).ports)).text, /does not know the data backup/u);
  assert.match((await backupNow(fake({}, { executable: () => '' }).ports)).text, /not installed/u);
  const thrown = await backupNow(fake({}, { run: () => Promise.reject(new Error('spawn ENOENT')) }).ports);

  assert.equal(thrown.tone, 'problem');
  assert.match(thrown.text, /spawn ENOENT/u);
});

test('Choose… refuses an overlap before anything is saved or spawned', async () => {
  const one = fake({}, { pickFolder: () => Promise.resolve('/srv/coai/backups') });

  const shown = await chooseFolder(one.ports, '');

  assert.equal(shown?.tone, 'problem');
  assert.deepEqual(one.saved, [], 'nothing is saved for a folder that overlaps the data');
  assert.deepEqual(one.spawned, []);
});

test('Choose… cancelled does nothing at all', async () => {
  const one = fake({}, { pickFolder: () => Promise.resolve(undefined) });

  assert.equal(await chooseFolder(one.ports, ''), undefined);
  assert.deepEqual(one.saved, []);
  assert.deepEqual(one.spawned, []);
});

test('Choose…: save, wait until the server reads the folder, start the series, then the first backup — in that order', async () => {
  const one = fake({ [START]: [0, { result: 'series', sentence: 'A new series was made.' }], [DETACH]: [0, { result: 'started', runId: 'r2' }] });

  const shown = await chooseFolder(one.ports, '');

  assert.deepEqual(one.saved, ['/mnt/v/backups']);
  assert.deepEqual(one.spawned.map((args) => args.join(' ')), ['--backup-status', START, DETACH]);
  assert.equal(shown?.tone, 'ok');
  assert.match(shown?.text ?? '', /A new series was made\. A backup has started \(r2\)/u);
});

test('Choose… on a folder the server has not read yet says so and starts nothing', async () => {
  const one = fake({}, { run: (args) => Promise.resolve({ code: 0, output: JSON.stringify(args[0] === '--backup-status' ? { schedule: 'daily', folder: '', run: 'none' } : { result: 'series' }) }) });

  const shown = await chooseFolder(one.ports, '');

  assert.equal(shown?.tone, 'problem');
  assert.match(shown?.text ?? '', /saved, but the server has not read it yet/u);
});

test('the same disk is offered, never taken: sameVolume answers an offer and spawns no backup', async () => {
  const one = fake({ [START]: [0, { result: 'sameVolume', sentence: 'This folder is on the same disk as your data.' }] });

  const shown = await startSeries(one.ports, false);

  assert.equal(shown.tone, 'offer');
  assert.equal(shown.offer, 'sameVolume');
  assert.deepEqual(one.spawned, [['--backup', '--start-new-series']]);
});

test('Use it anyway runs the same start with --allow-same-volume, then the first backup', async () => {
  const one = fake({ [START]: [0, { result: 'series' }], [DETACH]: [0, { result: 'started' }] });

  const shown = await startSeries(one.ports, true);

  assert.deepEqual(one.spawned[0], ['--backup', '--start-new-series', '--allow-same-volume']);
  assert.equal(shown.tone, 'ok');
});

test('a folder that already holds a series offers Continue, and the start is never repeated over it', async () => {
  const one = fake({ [START]: [78, { result: 'refused', reason: 'other-installation', sentence: 'The home already holds a series.' }] });

  const shown = await startSeries(one.ports, false);

  assert.equal(shown.tone, 'offer');
  assert.equal(shown.offer, 'otherInstallation');
  assert.deepEqual(one.spawned.filter((args) => args.includes('--start-new-series')).length, 1, 'one start, never a second over the marker');
});

test('Continue this series here runs --adopt-series and then a backup', async () => {
  const one = fake({ '--backup --adopt-series': [0, { result: 'series', sentence: 'The series is continued.' }], [DETACH]: [0, { result: 'started' }] });

  const shown = await adoptSeries(one.ports);

  assert.deepEqual(one.spawned.map((args) => args.join(' ')), ['--backup --adopt-series', DETACH]);
  assert.match(shown.text, /The series is continued\. A backup has started/u);
});

test('a series that could not be made says why and starts no backup', async () => {
  const one = fake({ [START]: [78, { result: 'refused', reason: 'folder-missing', sentence: 'The folder is not there.' }] });

  const shown = await startSeries(one.ports, false);

  assert.deepEqual(shown, { tone: 'problem', text: 'The folder is not there.' });
  assert.equal(one.spawned.length, 1);
});

const POINTS: readonly RestorePoint[] = [{ id: 'p2', startedUtc: '2026-12-12T05:00:00Z', files: 4, bytes: 2048 }];

test('Restore: list the points, pick one, pick an empty folder, restore into it and say where', async () => {
  const picks: string[] = [];
  const spawned: string[][] = [];
  const ports = fake({}, {
    run: (args) => {
      spawned.push([...args]);

      return Promise.resolve({ code: 0, output: JSON.stringify(args.includes('--list') ? { result: 'list', points: POINTS } : { result: 'restored', files: 4, bytes: 2048 }) });
    },
    pickFolder: (title) => { picks.push(title); return Promise.resolve('/home/me/restored'); },
  }).ports;

  const shown = await restoreBackup(ports, '/mnt/v/backups/coai-backups/default');

  assert.deepEqual(spawned[0], ['--backup-restore', '--from', '/mnt/v/backups/coai-backups/default', '--list']);
  assert.deepEqual(spawned[1], ['--backup-restore', '--from', '/mnt/v/backups/coai-backups/default', '--id', 'p2', '--to', '/home/me/restored', '--detach', '--status-file', '/store/backup-restore-status.json']);
  assert.equal(shown?.tone, 'ok');
  assert.match(shown?.text ?? '', /Restored 4 files, 2\.0 KB into \/home\/me\/restored\. Nothing was written to your live data folder\./u);
  assert.equal(picks.length, 1, 'the home is the status\'s, so only the target is asked');
});

test('a restore is durable background work: spawned detached under the short start cap, never under a cap that would kill a long copy, and answered as started', async () => {
  const caps: number[] = [];
  const ports = fake({}, {
    run: (args, capMs) => {
      caps.push(capMs);

      return Promise.resolve({ code: 0, output: JSON.stringify(args.includes('--list') ? { result: 'list', points: POINTS } : { result: 'started', runId: 'r7' }) });
    },
    pickFolder: () => Promise.resolve('/home/me/restored'),
  }).ports;

  const shown = await restoreBackup(ports, '/home');

  assert.equal(caps.at(-1), DETACH_CAP_MS, 'the start waits seconds, not the restore');
  assert.ok(caps.every((cap) => cap <= 60_000), 'no spawn of the restore holds a ten-minute clock');
  assert.equal(shown?.tone, 'ok');
  assert.match(shown?.text ?? '', /The restore into \/home\/me\/restored has started\. It goes on if this window is closed/u);
});

test('a refusal of the target at the start is the restore\'s answer at once, in the server\'s words', async () => {
  const ports = fake({}, {
    run: (args) => Promise.resolve({ code: args.includes('--list') ? 0 : 74, output: JSON.stringify(args.includes('--list') ? { result: 'list', points: POINTS } : { result: 'failed', reason: 'target-not-empty', sentence: 'The target folder is not empty.' }) }),
    pickFolder: () => Promise.resolve('/home/me/restored'),
  }).ports;

  assert.deepEqual(await restoreBackup(ports, '/home'), { tone: 'problem', text: 'The target folder is not empty.' });
});

test('Restore never targets the live data folder, inside it or above it', async () => {
  for (const target of ['/srv/coai', '/srv/coai/restored', '/srv']) {
    const spawned: string[][] = [];
    const ports = fake({}, {
      run: (args) => { spawned.push([...args]); return Promise.resolve({ code: 0, output: JSON.stringify({ result: 'list', points: POINTS }) }); },
      pickFolder: () => Promise.resolve(target),
    }).ports;

    const shown = await restoreBackup(ports, '/home');

    assert.equal(shown?.tone, 'problem', target);
    assert.equal(spawned.length, 1, `${target}: only the list was spawned, never the restore`);
  }
});

test('Restore with no home asks for one; a home with no restore points says so; cancelling anywhere does nothing', async () => {
  const none = fake({ '--backup-restore --from': [0, { result: 'list', points: [] }] });
  assert.match((await restoreBackup(none.ports, ''))?.text ?? '', /holds no restore point/u);

  assert.equal(await restoreBackup(fake({}, { pickFolder: () => Promise.resolve(undefined) }).ports, ''), undefined);
  const noPoint = fake({ '--backup-restore --from': [0, { result: 'list', points: POINTS }] }, { pickPoint: () => Promise.resolve(undefined) });
  assert.equal(await restoreBackup(noPoint.ports, '/home'), undefined);
  assert.equal(noPoint.spawned.length, 1, 'cancelled at the point: no restore was spawned');
});

test('a restore that fails says what the server said and that the target is still empty', async () => {
  const ports = fake({}, {
    run: (args) => Promise.resolve({ code: args.includes('--list') ? 0 : 74, output: JSON.stringify(args.includes('--list') ? { result: 'list', points: POINTS } : { result: 'failed', reason: 'verify-failed', sentence: 'A file failed its hash.' }) }),
    pickFolder: () => Promise.resolve('/home/me/restored'),
  }).ports;

  assert.deepEqual(await restoreBackup(ports, '/home'), { tone: 'problem', text: 'A file failed its hash.' });
});

test('the move\'s offer of the old root is taken without a picker, saved, and a series and a backup follow (E4.S4 dod)', async () => {
  let asked = false;
  const one = fake({ [START]: [0, { result: 'series' }], [DETACH]: [0, { result: 'started', runId: 'r9' }] }, { pickFolder: () => { asked = true; return Promise.resolve('/never'); } });

  const shown = await chooseFolder(one.ports, '', { kind: 'folder', folder: '/mnt/v/connectOtherAis' });

  assert.equal(asked, false, 'a folder the move named is not asked for again');
  assert.deepEqual(one.saved, ['/mnt/v/connectOtherAis']);
  assert.deepEqual(one.spawned.map((args) => args.join(' ')), ['--backup-status', START, DETACH]);
  assert.match(shown?.text ?? '', /A backup has started \(r9\)/u);
});

test('the move\'s offer still meets the overlap rule: an old root that holds the live data is refused, nothing saved', async () => {
  const one = fake({});

  const shown = await chooseFolder(one.ports, '', { kind: 'folder', folder: '/srv' });

  assert.equal(shown?.tone, 'problem');
  assert.deepEqual(one.saved, []);
  assert.deepEqual(one.spawned, []);
});

test('the move\'s offer of a pick opens the picker where the old folder was, not where the saved folder is', async () => {
  const starts: string[] = [];
  const one = fake({ [START]: [0, { result: 'series' }], [DETACH]: [0, { result: 'started' }] }, { pickFolder: (_title, start) => { starts.push(start); return Promise.resolve('/mnt/v/beside'); } });

  await chooseFolder(one.ports, '/saved/folder', { kind: 'pick', start: '/mnt/v' });
  await chooseFolder(one.ports, '/saved/folder');

  assert.deepEqual(starts, ['/mnt/v', '/saved/folder']);
});
