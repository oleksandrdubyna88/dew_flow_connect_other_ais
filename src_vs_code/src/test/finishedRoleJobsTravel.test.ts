import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { copyFileSync, existsSync, mkdirSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';

import { DATA_TO_MOVE, HISTORY_THAT_CLASHES } from '../dataDir';
import { LEFT_BEHIND, ROLE_JOBS, copyFinishedJobs, finishedJobs, type JobFiles } from '../roleJobsMove';
import { ownedTemp } from './ownedTemp';

/**
 * Moving the data folder takes the FINISHED role jobs with it, and never what only a live runner holds.
 *
 * <p><b>The finding</b> (the code gate of PR #1037, 2026-11-30): `roles/` was filed as "stays behind", so a person who
 * moved their data folder lost the folders of every completed job — the request, the result, the evidence of each
 * attempt and the manifest — and `role_status` and `--role-delta` then answered "no such job" for work that had
 * been done. The cost of taking them is small and the loss is silent, so they travel.</p>
 *
 * <p><b>What does not travel</b> is what a job holds only while its runner is alive: the `lease` and the `heartbeat`
 * (a copy would hand the destination a claim on a runner that is not there), `job.lock`, and `env.json` (the
 * environment the launcher left for the runner, which may hold a key). And a job that is not over is not copied
 * at all: its runner is on this machine, and a half-job at the destination would be a job nobody runs.</p>
 *
 * <p>The copy runs here on a real folder tree, through the same module the move flow calls; only the file
 * operations are Node's instead of VS Code's. The rule is read from `shared/data-inventory.json`, so the two cannot
 * drift apart.</p>
 */

const REPO = resolve(__dirname, '..', '..', '..');

const FINISHED = 'r20261130101500-aaaaaaaa';
const LIVE = 'r20261130101600-bbbbbbbb';
const TORN = 'r20261130101700-cccccccc';

/** Node's file operations behind the module's interface — the move flow gives it VS Code's. */
const nodeFiles: JobFiles = {
  list: (directory) => Promise.resolve(existsSync(directory)
    ? readdirSync(directory).map((name) => ({ name, directory: statSync(join(directory, name)).isDirectory() }))
    : []),
  text: (file) => Promise.resolve(existsSync(file) ? readFileSync(file, 'utf8') : ''),
  makeFolder: (folder) => { mkdirSync(folder, { recursive: true }); return Promise.resolve(); },
  copy: (from, to) => { mkdirSync(dirname(to), { recursive: true }); copyFileSync(from, to); return Promise.resolve(); },
};

function put(root: string, path: string, text: string): void {
  const file = join(root, ...path.split('/'));
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, text);
}

function aDataFolder(): string {
  const root = ownedTemp('coai-finished-jobs');
  const jobs = 'roles/jobs';
  for (const name of ['request.json', 'result.json', 'ba-manifest.json', 'attempts/1/answer.txt', 'attempts/2/answer.txt']) {
    put(root, `${jobs}/${FINISHED}/${name}`, `the ${name} of the finished job`);
  }

  put(root, `${jobs}/${FINISHED}/job.json`, '{"jobId":"' + FINISHED + '","state":"succeeded"}');
  for (const name of LEFT_BEHIND) {
    put(root, `${jobs}/${FINISHED}/${name}`, 'what only a runner holds');
  }

  put(root, `${jobs}/${LIVE}/request.json`, 'the request of the live job');
  put(root, `${jobs}/${LIVE}/job.json`, '{"jobId":"' + LIVE + '","state":"running"}');
  put(root, `${jobs}/${LIVE}/lease`, 'held');
  put(root, `${jobs}/${LIVE}/heartbeat`, '{}');
  put(root, `${jobs}/${TORN}/request.json`, 'a job being made: no job.json yet');
  put(root, `${jobs}/not-a-job/job.json`, '{"state":"succeeded"}');
  put(root, 'roles/cap.lock', 'the cap lock');

  return root;
}

test('the finished jobs are the ones whose record says the job is over, by a real job id', async () => {
  const from = aDataFolder();

  assert.deepEqual(await finishedJobs(nodeFiles, from), [FINISHED]);
});

test('the move takes a finished job whole, and leaves what only a runner holds', async () => {
  const from = aDataFolder();
  const to = ownedTemp('coai-finished-jobs-to');

  assert.equal(await copyFinishedJobs(nodeFiles, from, to), '');

  const arrived = join(to, 'roles', 'jobs', FINISHED);
  for (const name of ['request.json', 'job.json', 'result.json', 'ba-manifest.json', 'attempts/1/answer.txt', 'attempts/2/answer.txt']) {
    assert.ok(existsSync(join(arrived, ...name.split('/'))), `${name} did not arrive`);
  }

  assert.equal(readFileSync(join(arrived, 'attempts', '1', 'answer.txt'), 'utf8'), 'the attempts/1/answer.txt of the finished job');
  for (const name of LEFT_BEHIND) {
    assert.equal(existsSync(join(arrived, name)), false, `${name} was copied: it means nothing without its runner`);
  }
});

test('a job that is not over is not copied at all, so no live lease reaches the destination', async () => {
  const from = aDataFolder();
  const to = ownedTemp('coai-finished-jobs-to');

  await copyFinishedJobs(nodeFiles, from, to);

  assert.deepEqual(readdirSync(join(to, 'roles', 'jobs')), [FINISHED], 'only the finished job travels');
  assert.equal(existsSync(join(to, 'roles', 'cap.lock')), false, 'the cap lock is the source machine\'s');
});

test('a copy that fails says which file, and nothing after it is attempted', async () => {
  const from = aDataFolder();
  const to = ownedTemp('coai-finished-jobs-to');
  const seen: string[] = [];
  const failing: JobFiles = {
    ...nodeFiles,
    copy: (source, target) => {
      seen.push(source);
      return seen.length === 2 ? Promise.reject(new Error('the disk is full')) : nodeFiles.copy(source, target);
    },
  };

  const failure = await copyFinishedJobs(failing, from, to);

  assert.match(failure, /roles\/jobs\/.*could not be copied: the disk is full/u);
  assert.equal(seen.length, 2, 'a copy that cannot be trusted goes on writing');
});

test('the inventory says the same: finished jobs move, never clash, and name what is left behind', () => {
  const entries = (JSON.parse(readFileSync(join(REPO, 'shared', 'data-inventory.json'), 'utf8')) as {
    entries: { path: string; move: boolean; clash?: boolean; only?: string; leave?: string[] }[];
  }).entries;
  const entry = entries.find((one) => one.path === ROLE_JOBS);

  assert.ok(entry, 'roles/jobs/ has no row');
  assert.equal(entry.move, true);
  assert.equal(entry.clash, false);
  assert.equal(entry.only, 'finished');
  assert.deepEqual([...(entry.leave ?? [])].sort(), [...LEFT_BEHIND].sort());
  assert.ok(DATA_TO_MOVE.includes(ROLE_JOBS));
  assert.equal(HISTORY_THAT_CLASHES.includes(ROLE_JOBS), false, 'a destination that has jobs of its own is not a destination with a history to protect');
  assert.equal(entries.find((one) => one.path === 'roles/')?.move, false, 'the parent keeps its own fate: cap.lock stays behind');
});
