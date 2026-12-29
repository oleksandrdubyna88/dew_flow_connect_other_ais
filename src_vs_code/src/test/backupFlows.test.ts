import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { type BackupPorts, DETACH_CAP_MS, chooseFolder, restoreBackup } from '../backupFlows';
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

test('Choose…: save, wait until the server reads the folder, start the series, then the first backup — in that order', async () => {
  const one = fake({ [START]: [0, { result: 'series', sentence: 'A new series was made.' }], [DETACH]: [0, { result: 'started', runId: 'r2' }] });

  const shown = await chooseFolder(one.ports, '');

  assert.deepEqual(one.saved, ['/mnt/v/backups']);
  assert.deepEqual(one.spawned.map((args) => args.join(' ')), ['--backup-status', START, DETACH]);
  assert.equal(shown?.tone, 'ok');
  assert.match(shown?.text ?? '', /A new series was made\. A backup has started \(r2\)/u);
});

const POINTS: readonly RestorePoint[] = [{ id: 'p2', startedUtc: '2026-12-12T05:00:00Z', files: 4, bytes: 2048 }];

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
