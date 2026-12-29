import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import type { FileRead } from '../consultantHealthRead';
import { ConsultantHealthWatcher, type HealthWatchPorts } from '../consultantHealthWatcher';
import type { HealthSide } from '../consultantSides';

/**
 * The health files of every side, kept fresh — this side by a file watcher AND a poll, every other side by the poll
 * (E5.4). A watcher on a path outside the workspace is not guaranteed to fire, and on a `\\wsl.localhost` share it
 * cannot be had at all, so the five-second poll is what makes "you will see it" true — the reason
 * `consultationWatcher.ts` and `escalationWatcher.ts` both poll.
 */

const OWN = 'C:/coai';
const WSL = '\\\\wsl.localhost\\Ubuntu\\home\\u\\.local\\share\\coai-mcp';
const SIDES: readonly HealthSide[] = [{ kind: 'this', label: 'Windows', dir: OWN }, { kind: 'other', label: 'WSL: Ubuntu', dir: WSL }];

function bytes(text: string): FileRead {
  return { kind: 'bytes', bytes: new TextEncoder().encode(text) };
}

/** What the fake ports record, and the knobs a test turns. */
interface Box {
  readonly files: Map<string, FileRead>;
  readonly watched: string[];
  readonly polls: number[];
  changed: number;
  ownChanged: number;
  stopped: number;
  now: number;
}

interface Kit extends Box {
  readonly watcher: ConsultantHealthWatcher;
  readonly files: Map<string, FileRead>;
  readonly watched: string[];
  readonly polls: number[];
  changed: number;
  ownChanged: number;
  stopped: number;
  now: number;
}

function kit(): Kit {
  const box: Box = { files: new Map<string, FileRead>(), watched: [], polls: [], changed: 0, ownChanged: 0, stopped: 0, now: Date.parse('2026-10-03T10:00:30Z') };
  const ports: HealthWatchPorts = {
    sides: () => SIDES,
    read: (path) => Promise.resolve(box.files.get(path) ?? { kind: 'absent' }),
    now: () => box.now,
    watch: (dir) => { box.watched.push(dir); return () => { box.stopped += 1; }; },
    every: (ms) => { box.polls.push(ms); return () => { box.stopped += 1; }; },
  };
  const watcher = new ConsultantHealthWatcher(ports);
  watcher.onChanged = () => { box.changed += 1; };
  watcher.onOwnChecksChanged = () => { box.ownChanged += 1; };

  return Object.assign(box, { watcher });
}

test('a new consultants.json on THIS side does not re-ask the server — every --consultants rewrites it, so that would loop', async () => {
  const one = kit();
  const report = (utc: string): FileRead => bytes(JSON.stringify({ utc, side: 'windows', consultants: [] }));
  one.files.set(`${OWN}/consultations/health/consultants.json`, report('2026-10-03T10:00:00Z'));
  await one.watcher.refresh();
  const before = one.ownChanged;
  one.files.set(`${OWN}/consultations/health/consultants.json`, report('2026-10-03T10:01:00Z'));
  await one.watcher.refresh();

  assert.equal(one.ownChanged, before, 'the answer the probe just wrote asked the probe again — an endless loop of --consultants');
});
