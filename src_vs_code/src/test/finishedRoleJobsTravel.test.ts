import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { copyFileSync, existsSync, mkdirSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';

import { LEFT_BEHIND, copyFinishedJobs, type JobFiles } from '../roleJobsMove';
import { ownedTemp } from './ownedTemp';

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
