import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { BACKUP_LIVE_EVERY_MS, BACKUP_RETRY_LIMIT, BackupProbe, type BackupProbeHost } from '../backupProbe';

/**
 * E4.S2.T2 of `research/PLAN_data_folder_backup.md` (D15): the probe reads the state when the block is drawn and, while a run is live, again on a timer. A read that FAILS while the last known status was live is tried
 * again a bounded number of times; a terminal status or a hidden block ends the timer.
 */

const answer = (run: string): string => JSON.stringify({ schedule: 'daily', folder: 'V:\\b', run, problem: null, hasSeries: true });

interface Bed {
  readonly probe: BackupProbe;
  readonly host: BackupProbeHost;
  /** Replies to give in order; the last one repeats. */
  readonly replies: Array<{ code: number; output: string } | 'throws'>;
  /** The timers that are running. */
  readonly timers: Map<number, () => void>;
  readonly renders: number[];
  /** One beat of every running timer, then everything that was asked settles. */
  beat: () => Promise<void>;
  /** A render of the block: reads the state and settles. */
  draw: () => Promise<void>;
}

function bed(): Bed {
  const replies: Bed['replies'] = [];
  const timers = new Map<number, () => void>();
  const renders: number[] = [];
  let asked = 0;
  let next = 0;
  const host: BackupProbeHost = {
    executable: () => '/bin/coai-mcp',
    run: async () => {
      const reply = replies[Math.min(asked, replies.length - 1)]!;
      asked += 1;
      if (reply === 'throws') {
        throw new Error('spawn failed');
      }

      return reply;
    },
    now: () => asked * 1_000_000,
    render: () => { renders.push(asked); },
    log: () => undefined,
    every: (_ms, tick) => {
      next += 1;
      const id = next;
      timers.set(id, tick);

      return () => { timers.delete(id); };
    },
  };
  const probe = new BackupProbe(host);
  const settle = async (): Promise<void> => { await new Promise((done) => setImmediate(done)); };

  return {
    probe, host, replies, timers, renders,
    beat: async () => { for (const tick of [...timers.values()]) { tick(); } probe.shown(); await settle(); },
    draw: async () => { probe.shown(); await settle(); },
  };
}

const live = { code: 0, output: answer('live') };
const none = { code: 0, output: answer('none') };
const broken = { code: 70, output: '' };

test('a live run is read again on a timer, and a terminal status ends the timer', async () => {
  const b = bed();
  b.replies.push(live, live, none);

  await b.draw();
  assert.equal(b.timers.size, 1, 'a live read starts the timer');
  await b.beat();
  assert.equal(b.timers.size, 1);
  await b.beat();
  assert.equal(b.timers.size, 0, 'a terminal status ends it');
  assert.ok(BACKUP_LIVE_EVERY_MS > 0);
});

test('a read that fails while the last known status was live is tried again, on the same beat', async () => {
  const b = bed();
  b.replies.push(live, broken, broken, live, none);

  await b.draw();
  await b.beat();
  assert.equal(b.timers.size, 1, 'one failed read does not lose a run that is still going');
  await b.beat();
  assert.equal(b.timers.size, 1);
  await b.beat();
  assert.equal(b.timers.size, 1, 'the run answered again');
  await b.beat();
  assert.equal(b.timers.size, 0, 'and its end was read');
});

test('the retries are bounded: after BACKUP_RETRY_LIMIT failed reads in a row the timer stops, and a throwing spawn counts the same', async () => {
  const b = bed();
  b.replies.push(live, 'throws');

  await b.draw();
  for (let i = 0; i < BACKUP_RETRY_LIMIT; i += 1) {
    await b.beat();
    assert.equal(b.timers.size, 1, `failure ${i + 1} of ${BACKUP_RETRY_LIMIT} is still tried again`);
  }
  await b.beat();
  assert.equal(b.timers.size, 0, 'the one after the limit stops it');
});

test('a success between failures resets the count, so the limit is of failures in a row', async () => {
  const b = bed();
  b.replies.push(live);
  await b.draw();
  for (let round = 0; round < 3; round += 1) {
    b.replies.push(...Array.from({ length: BACKUP_RETRY_LIMIT }, () => broken), live);
  }
  b.replies.push(none);
  for (let i = 0; i < 3 * (BACKUP_RETRY_LIMIT + 1); i += 1) {
    await b.beat();
    assert.equal(b.timers.size, 1, `beat ${i + 1}`);
  }
});

test('a failed read when nothing live was known starts no timer, and a hidden block ends one that runs', async () => {
  const idle = bed();
  idle.replies.push(none, broken);
  await idle.draw();
  idle.probe.forget();
  await idle.draw();
  assert.equal(idle.timers.size, 0, 'no live status behind the failure, so nothing is retried');

  const hidden = bed();
  hidden.replies.push(live, broken);
  await hidden.draw();
  await hidden.beat();
  assert.equal(hidden.timers.size, 1);
  hidden.probe.pause();
  assert.equal(hidden.timers.size, 0, 'the block is hidden');
});
