import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { ChatStoreFile } from '../chatStoreFile';
import {
  FORK_SUFFIX,
  Fate,
  IMPORT_WIDTH,
  ImportDeps,
  ImportReport,
  importLegacyTabs,
} from '../chatStoreImport';
import { ConversationRecord, fromLegacy, recordName } from '../chatStore';
import { lockName } from '../chatStoreLock';
import { SavedTab, TAB_STORE_KEY, TAB_VERSION, TabStore } from '../chatTabs';
import { ChatMessage } from '../chatPage';
import { ownedTemp } from './ownedTemp';

/**
 * The migration of the memento into the store — the one step of this feature that can destroy a
 * person's history — against a REAL temporary directory and a memento fake.
 *
 * <p>Every rule in `chatStoreImport.ts` exists because a reviewer found a way to lose a
 * conversation silently with all tests green, and each has a test here that would have gone red:
 * the store holding an id is not proof its copy is newer (a memento of four turns against a store
 * of two); a `partial` save is not "present"; a damaged record neither vanishes nor wedges the key
 * open; the memento is sealed and re-read before it is emptied; the store is asked once more before
 * the clear; a store that cannot be read migrates nothing; a memento that throws is an outcome, not
 * an exception. The interrupted case — half the records written, the key still populated, the next
 * activation writing only what is missing and emptying the key exactly once — is the plan's own
 * test.</p>
 *
 * <p>Every store copy is written through the store's own writer and read back through its reader,
 * never typed as JSON and cast, so the real validator runs both ways. The memento fake is two
 * methods and a log of what was written to it, because what it is written is the whole question.</p>
 */

const AT = Date.UTC(2026, 8, 13, 12, 0, 0);
const WORKSPACE = 'D:\\rsd\\coai';

function home(): string {
  return ownedTemp('coai-chat-import');
}

const said = (role: 'you' | 'model', text: string): ChatMessage => ({ role, text });

/** Two turns, the fixture every comparison starts from. */
const TWO = [said('you', 'why'), said('model', 'because')];
const FOUR = [...TWO, said('you', 'and then'), said('model', 'this')];

function tab(over: Partial<SavedTab> = {}): SavedTab {
  return {
    id: 'a1',
    savedAt: AT,
    title: 'main',
    passage: 'the passage',
    modelId: 'gpt-5.4',
    messages: FOUR,
    fromSession: true,
    carryFrom: 0,
    ...over,
  };
}

/** The memento's value, in the shape every build before this one wrote. */
const memento = (tabs: readonly unknown[]): unknown => ({ version: TAB_VERSION, tabs });

interface FakeMemento {
  readonly store: TabStore;
  /** Every `update` that was accepted, in order. */
  readonly updates: () => readonly (readonly [string, unknown])[];
  readonly held: () => unknown;
  readonly gets: () => number;
}

/**
 * A memento as the host has one: `get` and `update` of a key. `failUpdates` makes the first N writes
 * reject, which is how a host whose storage would not take the clear is simulated; `onGet` lets a
 * test hand back a different value on each read — or do something to the world on a given read —
 * which is how another window writing between the pass and the clear, or a disk going away, is
 * simulated.
 */
function fakeMemento(initial: unknown, options: { failUpdates?: number; onGet?: (call: number, held: unknown) => unknown } = {}): FakeMemento {
  let held = initial;
  let gets = 0;
  let failures = options.failUpdates ?? 0;
  const updates: (readonly [string, unknown])[] = [];

  return {
    store: {
      get: (key: string) => {
        gets += 1;
        if (key !== TAB_STORE_KEY) {
          return undefined;
        }

        return options.onGet === undefined ? held : options.onGet(gets, held);
      },
      update: async (key: string, value: unknown) => {
        await Promise.resolve();
        if (failures > 0) {
          failures -= 1;
          throw new Error('workspaceState is not writable');
        }
        updates.push([key, value]);
        if (key === TAB_STORE_KEY) {
          held = value;
        }
      },
    },
    updates: () => updates,
    held: () => held,
    gets: () => gets,
  };
}

/** A store copy, written through the real writer so the validator runs. Returns the rev it landed at. */
async function onDisk(store: ChatStoreFile, record: ConversationRecord): Promise<number> {
  const outcome = await store.save(record, 0, AT);
  assert.equal(outcome.kind, 'ok', `the fixture could not be written: ${JSON.stringify(outcome)}`);

  return (outcome as { rev: number }).rev;
}

/** The record a read came back with — and a named failure, not a cast, otherwise. */
async function readRecord(store: ChatStoreFile, id: string): Promise<ConversationRecord> {
  const out = await store.read(id, AT);
  if (out.kind !== 'record') {
    assert.fail(`expected a record at ${id}, the read said ${out.kind}`);
  }

  return out.record;
}

/** The ids the store's own listing carries — what the picker would show. */
async function listed(store: ChatStoreFile): Promise<readonly string[]> {
  const listing = await store.listMeta();
  assert.equal(listing.kind, 'listed');

  return (listing as { metas: readonly { id: string }[] }).metas.map((meta) => meta.id).sort();
}

/** The seal and unseal hooks, counted — what the host does with them is `extension.ts`'s, and read there. */
function hooks(): { readonly seals: () => number; readonly unseals: () => number; readonly deps: Pick<ImportDeps, 'seal' | 'unseal'> } {
  let seals = 0;
  let unseals = 0;

  return {
    seals: () => seals,
    unseals: () => unseals,
    deps: {
      seal: async () => { seals += 1; await Promise.resolve(); },
      unseal: () => { unseals += 1; },
    },
  };
}

async function run(store: ChatStoreFile, fake: FakeMemento, extra: Partial<ImportDeps> = {}): Promise<ImportReport> {
  return importLegacyTabs({ memento: fake.store, store, workspace: WORKSPACE, at: AT, ...extra });
}

/** The console, kept quiet where the store is EXPECTED to speak, and its lines for assertion. */
async function capturing<T>(work: () => Promise<T>): Promise<{ readonly value: T; readonly lines: readonly string[] }> {
  const lines: string[] = [];
  const before = { error: console.error, warn: console.warn, info: console.info };
  const capture = (...parts: unknown[]): void => { lines.push(parts.map(String).join(' ')); };
  console.error = capture;
  console.warn = capture;
  console.info = capture;
  try {
    return { value: await work(), lines };
  } finally {
    console.error = before.error;
    console.warn = before.warn;
    console.info = before.info;
  }
}

/**
 * A lock as another window left it `agoMs` ago — by the REAL clock, because that is the clock the
 * store ages a lock against: the migration's pinned `at` names quarantine files and dates nothing.
 * Zero is a live window mid-save; past the lock's window is one that died holding it.
 */
const rivalLock = (dir: string, id: string, agoMs = 0): void => {
  writeFileSync(join(dir, lockName(id)), JSON.stringify({ pid: 1, at: new Date(Date.now() - agoMs).toISOString(), token: 'rival:1', doing: 'save 2' }), 'utf8');
};

const fatesOf = (report: ImportReport): readonly Fate[] => (report.kind === 'migrated' || report.kind === 'incomplete' ? report.fates : []);

// ---------------------------------------------------------------------------------------------
// The migration, against a real directory.
// ---------------------------------------------------------------------------------------------

test('every memento record moves into the store, is indexed there, and the key is emptied exactly once', async () => {
  // More records than the pool is wide, so the pool is exercised and the fates still come back in
  // the memento's order.
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    const tabs = Array.from({ length: IMPORT_WIDTH * 2 + 1 }, (_, at) => tab({
      id: `t${at}`,
      messages: at % 3 === 0 ? [] : at % 3 === 1 ? TWO : FOUR,
      savedAt: AT - at * 1_000,
      fromSession: at % 2 === 0,
      carryFrom: at % 2,
    }));
    const fake = fakeMemento(memento(tabs));
    const sealing = hooks();

    const report = await run(store, fake, sealing.deps);

    assert.equal(report.kind, 'migrated', JSON.stringify(report));
    assert.deepEqual(fatesOf(report).map((fate) => [fate.kind, (fate as { id: string }).id]), tabs.map((one) => ['written', one.id]),
      'the fates are not in the memento\'s order, or not all written');
    for (const one of tabs) {
      const record = await readRecord(store, one.id);
      assert.deepEqual(record.messages, one.messages);
      assert.equal(record.rev, 1);
      assert.deepEqual(record.source, { kind: 'none' }, 'a migrated record invented a source');
      assert.equal(record.workspace, WORKSPACE);
      assert.equal(record.createdAt, one.savedAt, 'a migrated record ages from the migration rather than from its last use');
      assert.equal(record.updatedAt, one.savedAt);
      assert.equal(record.fromSession, one.fromSession);
      assert.equal(record.carryFrom, one.carryFrom);
      assert.equal(record.title, one.title);
      assert.equal(record.passage, one.passage);
    }
    assert.deepEqual(await listed(store), tabs.map((one) => one.id).sort(), 'a migrated conversation is not in the list that finds it');
    assert.deepEqual(fake.updates(), [[TAB_STORE_KEY, undefined]], 'the key was written more than once, or with something other than nothing');
    assert.equal(fake.held(), undefined);
    assert.equal(sealing.seals(), 1, 'the memento was not sealed before the key was emptied');
    assert.equal(sealing.unseals(), 0, 'the memento\'s writer was resumed although the key went');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a store copy that is a PREFIX of the memento\'s is replaced by it — two turns are not deleted', async () => {
  // THE FIRST FATAL FINDING of A4's plan round, as a test. The dual write was best-effort: a store
  // save could come back busy, failed or refused while the memento carried on being written. So the
  // memento can hold four turns where the store holds two under the same id, and a migration that
  // skipped on "the id exists" and then emptied the key would delete two turns with every test green.
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    const began = AT - 100_000;
    await onDisk(store, { ...fromLegacy(tab({ messages: TWO, savedAt: AT - 9_000 }), WORKSPACE), createdAt: began });
    const fake = fakeMemento(memento([tab({ messages: FOUR, savedAt: AT })]));

    const report = await run(store, fake);

    assert.equal(report.kind, 'migrated', JSON.stringify(report));
    assert.deepEqual(fatesOf(report), [{ kind: 'written', id: 'a1', indexed: true }]);
    const record = await readRecord(store, 'a1');
    assert.deepEqual(record.messages, FOUR, 'the store\'s two-turn copy stood and the memento\'s two extra turns were lost');
    assert.equal(record.rev, 2, 'the write was not a swap against the disk\'s revision');
    assert.equal(record.createdAt, began, 'the conversation\'s real beginning was replaced by the memento\'s last write');
    assert.equal(record.updatedAt, AT);
    assert.deepEqual(fake.updates(), [[TAB_STORE_KEY, undefined]]);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('diverged copies: the store\'s stands, the memento\'s is filed under a fork of its id, and a re-run does not fork again', async () => {
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    const theirs = [...TWO, said('you', 'X')];
    const ours = [...TWO, said('you', 'Y')];
    await onDisk(store, fromLegacy(tab({ messages: theirs }), WORKSPACE));
    // The clear fails the first time, which is how the second run is made to see the same memento.
    const fake = fakeMemento(memento([tab({ messages: ours })]), { failUpdates: 1 });
    const sealing = hooks();

    const first = await capturing(() => run(store, fake, sealing.deps));

    assert.equal(first.value.kind, 'incomplete', 'the clear that was made to fail was reported as a success');
    assert.match((first.value as { reason: string }).reason, /could not be emptied/u);
    assert.deepEqual(fatesOf(first.value), [{ kind: 'written', id: `a1${FORK_SUFFIX}`, indexed: true, forkedFrom: 'a1' }]);
    assert.deepEqual((await readRecord(store, 'a1')).messages, theirs, 'the store\'s copy was replaced');
    assert.deepEqual((await readRecord(store, `a1${FORK_SUFFIX}`)).messages, ours, 'the memento\'s words are nowhere');
    assert.deepEqual(await listed(store), ['a1', `a1${FORK_SUFFIX}`]);
    assert.equal(sealing.seals(), 1);
    assert.equal(sealing.unseals(), 1, 'the key stayed and the memento\'s writer was not resumed — the next words go to one store only');

    const second = await run(store, fake, sealing.deps);

    assert.equal(second.kind, 'migrated', JSON.stringify(second));
    assert.deepEqual(fatesOf(second), [{ kind: 'kept', id: `a1${FORK_SUFFIX}`, forkedFrom: 'a1' }],
      'a re-run over the same memento filed a second copy');
    assert.deepEqual(await listed(store), ['a1', `a1${FORK_SUFFIX}`]);
    assert.deepEqual(fake.updates(), [[TAB_STORE_KEY, undefined]]);
    assert.equal(sealing.seals(), 2);
    assert.equal(sealing.unseals(), 1, 'the writer was resumed after a clear that succeeded');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('the memento is re-read before it is emptied: a record another window added meanwhile is carried too', async () => {
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    const first = memento([tab()]);
    const second = memento([tab(), tab({ id: 'b2', messages: TWO })]);
    // Read 1 is the pass; read 2 is the check before the clear, and finds a record added meanwhile;
    // read 3 must match read 2 for the clear to go ahead.
    const fake = fakeMemento(first, { onGet: (call) => (call === 1 ? first : second) });

    const report = await run(store, fake);

    assert.equal(report.kind, 'migrated', JSON.stringify(report));
    assert.equal(fake.gets(), 3);
    assert.deepEqual(await listed(store), ['a1', 'b2'], 'the record added between the pass and the clear was erased with the key');
    assert.deepEqual((await readRecord(store, 'b2')).messages, TWO);
    assert.deepEqual(fake.updates(), [[TAB_STORE_KEY, undefined]]);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('a record another window is writing right now is not confirmed; the others are, and the key stays', async () => {
  const dir = home();
  try {
    const store = new ChatStoreFile(dir);
    rivalLock(dir, 'b2');
    const fake = fakeMemento(memento([tab(), tab({ id: 'b2' }), tab({ id: 'c3' })]));
    const sealing = hooks();

    const { value: report } = await capturing(() => run(store, fake, sealing.deps));

    assert.equal(report.kind, 'incomplete', JSON.stringify(report));
    assert.deepEqual(fatesOf(report).map((fate) => fate.kind), ['written', 'unconfirmed', 'written']);
    assert.match((fatesOf(report)[1] as { reason: string }).reason, /another window is writing/u);
    assert.deepEqual(await listed(store), ['a1', 'c3']);
    assert.equal(existsSync(join(dir, recordName('b2'))), false, 'a save went through a lock somebody else holds');
    assert.deepEqual(fake.updates(), [], 'the key was emptied with a record unconfirmed');
    assert.equal(sealing.seals(), 0, 'the memento was sealed before every record was confirmed');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});
