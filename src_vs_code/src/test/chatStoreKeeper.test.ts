import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readdirSync, rmSync, utimesSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { ChatStoreFile, QUARANTINE_DIR } from '../chatStoreFile';
import { ChatStoreKeeper, SweepDeps, runSweep } from '../chatStoreKeeper';
import { lockName } from '../chatStoreLock';
import {
  DEBRIS_AGE_MS,
  HEARTBEAT_STALE_MS,
  HOUSEKEEPING_DIR,
  ORPHAN_GRACE_MS,
  SweepReport,
  heartbeatName,
} from '../chatStoreSweep';
import { CONVERSATION_VERSION, ConversationRecord, KEEP_FOR_MS, besideMeta, recordName, sourceOfSession } from '../chatStore';
import { ChatMessage } from '../chatPage';
import { ownedTemp } from './ownedTemp';

/**
 * The store's housekeeping half against a REAL directory: the survey, the heartbeat file, the marker,
 * every removal of debris under the conversation's lock, and the sweep end to end.
 *
 * <p>The rules are values in `chatStoreSweep.test.ts`; what is tested here is that the I/O carries them
 * out and no further — that a removal re-checks under the lock, that a lock is collected only by
 * claiming through the store's own module, that an orphaned transcript is MOVED with its bytes intact,
 * that a store which cannot be read is swept by nothing, and that a second window finds the marker and
 * stands down. Ages are measured from a real `now`, with the files that must read as old aged by
 * `utimes`, because a filesystem stamps what it writes with its own clock.</p>
 */

const said = (role: 'you' | 'model', text: string): ChatMessage => ({ role, text });

function home(): string {
  return ownedTemp('coai-chat-keeper');
}

function record(over: Partial<ConversationRecord> & { readonly id: string }): ConversationRecord {
  return {
    version: CONVERSATION_VERSION,
    rev: 1,
    title: 'main',
    passage: 'the passage',
    modelId: 'gpt-5.4',
    messages: [said('you', 'why'), said('model', 'because')],
    fromSession: true,
    carryFrom: 0,
    source: sourceOfSession(`session-${over.id}`),
    workspace: 'D:\\rsd\\coai',
    createdAt: Date.now() - 2_000,
    updatedAt: Date.now() - 1_000,
    ...over,
  };
}

/** Set a file's times to `ms` before now. */
function age(path: string, ms: number, now = Date.now()): void {
  const then = new Date(now - ms);
  utimesSync(path, then, then);
}

/** A lock as another window would leave it, dated `agoMs` before `now`. Aged on disk too, for the survey. */
function rivalLock(dir: string, id: string, agoMs: number, now = Date.now()): string {
  const path = join(dir, lockName(id));
  writeFileSync(path, JSON.stringify({ pid: 1, at: new Date(now - agoMs).toISOString(), token: 'rival:1', doing: 'save 2' }), 'utf8');
  age(path, agoMs, now);

  return path;
}

async function capturing<T>(run: () => Promise<T>, channel: 'error' | 'info' = 'error'): Promise<{ readonly value: T; readonly lines: readonly string[] }> {
  const lines: string[] = [];
  const before = console[channel];
  console[channel] = (...parts: unknown[]) => { lines.push(parts.map(String).join(' ')); };
  try {
    return { value: await run(), lines };
  } finally {
    console[channel] = before;
  }
}

const swept = (report: SweepReport): Extract<SweepReport, { kind: 'swept' }> => {
  if (report.kind !== 'swept') {
    assert.fail(`expected a sweep, it was skipped: ${report.why} ${report.reason}`);
  }

  return report;
};

test('a survey that cannot read the heartbeats is unavailable as a whole — a sweep must not believe nothing is protected', async () => {
  const dir = home();
  try {
    await new ChatStoreFile(dir).save(record({ id: 'a1' }), 0);
    writeFileSync(join(dir, HOUSEKEEPING_DIR), 'a file where the heartbeats should be', 'utf8');

    const { value: out } = await capturing(() => new ChatStoreKeeper(dir).survey());

    assert.equal(out.kind, 'unavailable', 'the survey answered with the records and no heartbeats');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

// ---------------------------------------------------------------------------------------------
// The sweep, end to end.
// ---------------------------------------------------------------------------------------------

interface World {
  readonly dir: string;
  readonly store: ChatStoreFile;
  readonly keeper: ChatStoreKeeper;
  readonly now: number;
}

/** A store with one of everything the sweep retires, and one of everything it must leave alone. */
async function world(): Promise<World> {
  const dir = home();
  const store = new ChatStoreFile(dir);
  const keeper = new ChatStoreKeeper(dir);
  const now = Date.now();
  const expired = now - KEEP_FOR_MS - 60_000;
  await store.save(record({ id: 'a1', updatedAt: expired }), 0); // expired, nobody holds it
  await store.save(record({ id: 'b2', updatedAt: expired }), 0); // expired, THIS window holds it
  await store.save(record({ id: 'c3', updatedAt: expired }), 0); // expired, ANOTHER window holds it
  await store.save(record({ id: 'd4' }), 0); // fresh
  await store.save(record({ id: 'e5' }), 0); // will be an orphaned index entry
  rmSync(join(dir, recordName('e5')));
  await store.save(record({ id: 'f6' }), 0); // will be an orphaned transcript, past the grace period
  rmSync(join(dir, besideMeta('f6')));
  age(join(dir, recordName('f6')), ORPHAN_GRACE_MS + 60_000, now);
  await store.save(record({ id: 'g7' }), 0); // an orphaned transcript inside the grace period
  rmSync(join(dir, besideMeta('g7')));
  writeFileSync(join(dir, 'x.json.1.1.tmp'), '{', 'utf8');
  age(join(dir, 'x.json.1.1.tmp'), DEBRIS_AGE_MS + 60_000, now);
  writeFileSync(join(dir, 'y.json.1.2.tmp'), '{', 'utf8'); // young
  rivalLock(dir, 'h8', DEBRIS_AGE_MS + 60_000, now); // abandoned
  rivalLock(dir, 'i9', 0, now); // live
  await store.quarantine({ old: true }, 'old', now - KEEP_FOR_MS - 1);
  await store.quarantine({ young: true }, 'young', now - 1);
  await keeper.beat(7, ['c3'], now - 60_000); // another window, alive
  await keeper.beat(8, ['a1'], now - HEARTBEAT_STALE_MS - 60_000); // a window that died holding a1

  return { dir, store, keeper, now };
}

const deps = (w: World, over: Partial<SweepDeps> = {}): SweepDeps => ({
  store: w.store,
  keeper: w.keeper,
  held: () => new Set(['b2']),
  pid: 4242,
  now: w.now,
  ...over,
});

test('the sweep retires what is expired and unheld, sets aside what is orphaned past the grace, collects the debris, and leaves everything else', async () => {
  const w = await world();
  try {
    const { value: report } = await capturing(() => runSweep(deps(w)), 'info');
    const done = swept(report);

    assert.equal(existsSync(join(w.dir, recordName('a1'))), false, 'the expired conversation nobody holds was kept');
    assert.equal(existsSync(join(w.dir, besideMeta('a1'))), false);
    assert.equal(existsSync(join(w.dir, recordName('b2'))), true, 'the expired conversation THIS window holds was retired');
    assert.equal(existsSync(join(w.dir, recordName('c3'))), true, 'the expired conversation ANOTHER window holds was retired');
    assert.equal(existsSync(join(w.dir, recordName('d4'))), true, 'a fresh conversation was retired');
    assert.equal(existsSync(join(w.dir, besideMeta('e5'))), false, 'the orphaned index entry was kept');
    assert.equal(existsSync(join(w.dir, recordName('f6'))), false, 'the orphaned transcript past the grace was kept in the root');
    assert.ok(readdirSync(join(w.dir, QUARANTINE_DIR)).some((name) => name.startsWith('f6-orphan-')), 'the orphaned transcript was not set aside');
    assert.equal(existsSync(join(w.dir, recordName('g7'))), true, 'an orphaned transcript inside the grace period was taken');
    assert.equal(existsSync(join(w.dir, 'x.json.1.1.tmp')), false, 'the stale temporary was kept');
    assert.equal(existsSync(join(w.dir, 'y.json.1.2.tmp')), true, 'a young temporary was removed');
    assert.equal(existsSync(join(w.dir, lockName('h8'))), false, 'the abandoned lock was kept');
    assert.equal(existsSync(join(w.dir, lockName('i9'))), true, 'a live lock was collected');
    assert.equal(readdirSync(join(w.dir, QUARANTINE_DIR)).some((name) => name.startsWith('old-')), false, 'the old quarantined value was kept');
    assert.equal(readdirSync(join(w.dir, QUARANTINE_DIR)).some((name) => name.startsWith('young-')), true, 'a young quarantined value was removed');
    assert.equal(existsSync(join(w.dir, HOUSEKEEPING_DIR, heartbeatName(8))), false, 'the stale heartbeat was kept');
    assert.equal(existsSync(join(w.dir, HOUSEKEEPING_DIR, heartbeatName(7))), true, 'a live heartbeat was removed');
    const marker = await w.keeper.marker();
    assert.equal(marker?.kind, 'finished', `a sweep that walked its whole plan left no finished marker for the other windows: ${JSON.stringify(marker)}`);
    assert.equal(marker?.pid, 4242);
    assert.equal(marker?.began, w.now);
    assert.deepEqual(readdirSync(w.dir).filter((name) => name.endsWith('.lock')), [lockName('i9')], 'a lock of the sweep\'s own was left');

    assert.deepEqual(done, {
      kind: 'swept',
      retired: 1,
      keptUnderLock: 0,
      orphanMetasRemoved: 1,
      recordsQuarantined: 1,
      tempsRemoved: 1,
      locksCollected: 1,
      quarantineRemoved: 1,
      heartbeatsRemoved: 1,
      failed: 0,
      unfinished: false,
    });
  } finally {
    rmSync(w.dir, { recursive: true, force: true });
  }
});

test('what this window opens AFTER the plan was made is still spared — `held` is read at the moment of each decision', async () => {
  // A tab restored a moment ago: the plan nominated the id, and by the time the sweep reaches it the
  // window holds it. The heartbeat is a minute behind; the registry is not.
  const w = await world();
  try {
    let asked = 0;
    const { value: report } = await capturing(() => runSweep(deps(w, {
      held: () => {
        asked += 1;

        // The first ask is the plan's; every later one — the decisions — finds a1 open too.
        return asked === 1 ? new Set(['b2']) : new Set(['a1', 'b2']);
      },
    })), 'info');

    assert.equal(existsSync(join(w.dir, recordName('a1'))), true, 'a conversation opened after the plan was made was retired');
    assert.equal(swept(report).retired, 0);
  } finally {
    rmSync(w.dir, { recursive: true, force: true });
  }
});
