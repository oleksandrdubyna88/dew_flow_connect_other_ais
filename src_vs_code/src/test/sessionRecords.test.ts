import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { keepRecordsInSync, recordsIn, SAVED_RECORDS_KEY, SavedRecords, withoutRecord, withRecord, type RecordMemento, type SavedRecord } from '../sessionRecords';

/**
 * The saved record of a session lives in coai's own storage (owner decision 2026-12-12, option b): `{ hostEntryId, sessionName }` and display text, nothing else.
 * The store is a Memento (the editor's `globalState`); every test uses a fake one that counts its writes.
 */

class Held implements RecordMemento {
  public readonly values = new Map<string, unknown>();
  public writes = 0;
  public syncKeys: readonly string[][] = [];

  public get<T>(key: string, fallback?: T): T | undefined {
    return (this.values.has(key) ? this.values.get(key) : fallback) as T | undefined;
  }

  public update(key: string, value: unknown): Thenable<void> {
    this.writes += 1;
    this.values.set(key, value);

    return Promise.resolve();
  }

  public setKeysForSync(keys: readonly string[]): void {
    this.syncKeys = [...this.syncKeys, [...keys]];
  }
}

const record = (over: Partial<SavedRecord> = {}): SavedRecord => ({ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', user: 'deploy', ...over });

test('a record holds the host entry id, the session name, display text and the optional Claude session id (a UUID), and nothing else: no command, no key, whatever the caller put in', async () => {
  const held = new Held();
  const dirty = { ...record({ claudeSessionId: '123E4567-E89B-12D3-A456-426614174000' }), command: 'tmux new-session -A -s work claude', secret: 'hunter2', resume: 'free text' };

  assert.equal(await new SavedRecords(held).add(dirty), true);

  assert.deepEqual(held.values.get(SAVED_RECORDS_KEY), [{ hostEntryId: 'h-1', sessionName: 'work', hostName: 'prod', user: 'deploy', claudeSessionId: '123e4567-e89b-12d3-a456-426614174000' }]);
});

test('the Claude session id is checked on write and on read: a value that is not a UUID is refused on write (nothing written) and is no id on read (the record stays)', async () => {
  const held = new Held();
  const store = new SavedRecords(held);

  for (const bad of ['', 'x', '123e4567-e89b-12d3-a456-426614174000; id', '$(id)', 'free text', '123e4567-e89b-12d3-a456-4266141740000']) {
    assert.equal(await store.add(record({ claudeSessionId: bad })), false, bad);
  }
  assert.equal(held.writes, 0);
  held.values.set(SAVED_RECORDS_KEY, [{ ...record(), claudeSessionId: 'not a uuid' }, { ...record({ sessionName: 'b' }), claudeSessionId: 7 }, { ...record({ sessionName: 'c' }), claudeSessionId: '123E4567-E89B-12D3-A456-426614174000' }]);

  assert.deepEqual(store.list().map((one) => [one.sessionName, one.claudeSessionId]), [['work', undefined], ['b', undefined], ['c', '123e4567-e89b-12d3-a456-426614174000']]);
});

test('re-review round 2, finding 2: the key is (host entry id, session name) and a save is an upsert: a blank Claude session id keeps the stored one, a new id replaces it, and the shown text follows the last save', async () => {
  const held = new Held();
  const store = new SavedRecords(held);
  await store.add(record({ claudeSessionId: '123e4567-e89b-12d3-a456-426614174000' }));

  await store.add(record({ hostName: 'prod (renamed)' }));
  assert.deepEqual(store.list().map((one) => [one.hostName, one.claudeSessionId]), [['prod (renamed)', '123e4567-e89b-12d3-a456-426614174000']], 'a blank id lost the stored one');
  await store.add(record({ claudeSessionId: '123e4567-e89b-12d3-a456-426614174001' }));
  assert.deepEqual(store.list().map((one) => one.claudeSessionId), ['123e4567-e89b-12d3-a456-426614174001']);
  await store.add(record({ hostEntryId: 'h-2' }));

  assert.deepEqual(store.list().map((one) => [one.hostEntryId, one.claudeSessionId]), [['h-1', '123e4567-e89b-12d3-a456-426614174001'], ['h-2', undefined]], 'another host entry is another record with its own id');
});

test('learn: a Claude session id that a later resume or attach read is written into the record of the same session; one that is not a UUID, a record that is not there and an id that is already held write nothing; what a newer coai wrote beside it stays', async () => {
  const held = new Held();
  held.values.set(SAVED_RECORDS_KEY, [{ ...record(), extra: 'from a newer coai' }, 'junk']);
  const store = new SavedRecords(held);

  assert.equal(await store.learn('h-1', 'work', '123E4567-E89B-12D3-A456-426614174000'), true);
  assert.deepEqual(held.values.get(SAVED_RECORDS_KEY), [{ ...record(), extra: 'from a newer coai', claudeSessionId: '123e4567-e89b-12d3-a456-426614174000' }, 'junk']);
  const writes = held.writes;
  assert.equal(await store.learn('h-1', 'work', '123e4567-e89b-12d3-a456-426614174000'), false, 'the same id is no write');
  assert.equal(await store.learn('h-1', 'work', 'not a uuid'), false);
  assert.equal(await store.learn('h-9', 'work', '123e4567-e89b-12d3-a456-426614174001'), false, 'no such record');
  assert.equal(held.writes, writes);
  assert.equal(await store.learn('h-1', 'work', '123e4567-e89b-12d3-a456-426614174001'), true, 'a newer id replaces the held one');
});

test('a record is one for each (host entry id, session name): a second save replaces the display text, and the same name on another host is another record', async () => {
  const store = new SavedRecords(new Held());

  await store.add(record());
  await store.add(record({ hostName: 'prod (renamed)' }));
  await store.add(record({ hostEntryId: 'h-2', hostName: 'stage' }));

  assert.deepEqual(store.list().map((one) => [one.hostEntryId, one.sessionName, one.hostName]), [['h-1', 'work', 'prod (renamed)'], ['h-2', 'work', 'stage']]);
});

test('a record that fails its classes is refused and nothing is written: a host id or a session name is checked here too, not only by the command', async () => {
  const held = new Held();
  const store = new SavedRecords(held);

  for (const bad of [record({ hostEntryId: 'h 1' }), record({ hostEntryId: '' }), record({ sessionName: 'a;b' }), record({ sessionName: '-x' }), record({ sessionName: 'a.b' }), record({ sessionName: '' }), record({ hostName: '' })]) {
    assert.equal(await store.add(bad), false, JSON.stringify(bad));
  }
  assert.equal(held.writes, 0);
});

test('display text is cleaned and cut: control and bidi characters go, and the text is at most 80 characters', async () => {
  const store = new SavedRecords(new Held());

  await store.add(record({ hostName: `pr\u0007od\u202e${'x'.repeat(100)}`, user: 'dep\nloy' }));

  const [one] = store.list();
  assert.equal(one?.hostName.startsWith('prod'), true);
  assert.equal([...`${one?.hostName ?? ''}${one?.user ?? ''}`].some((character) => (character.codePointAt(0) ?? 0) < 32 || character === '\u202e'), false);
  assert.ok((one?.hostName.length ?? 0) <= 80);
});

test('what the store holds that is not a record is never listed, never thrown at, and kept untouched by an add and by a remove', async () => {
  const held = new Held();
  held.values.set(SAVED_RECORDS_KEY, [{ hostEntryId: 'h-9', note: 'from a newer coai' }, 'text', 7, null, record()]);
  const store = new SavedRecords(held);

  assert.deepEqual(store.list().map((one) => one.sessionName), ['work']);
  await store.add(record({ sessionName: 'other' }));
  await store.remove('h-1', 'work');

  assert.deepEqual(held.values.get(SAVED_RECORDS_KEY), [{ hostEntryId: 'h-9', note: 'from a newer coai' }, 'text', 7, null, record({ sessionName: 'other' })]);
  assert.deepEqual(recordsIn('not an array'), []);
  assert.deepEqual(recordsIn(undefined), []);
});

test('remove answers whether it removed something and writes nothing when there was nothing; listing never writes', async () => {
  const held = new Held();
  const store = new SavedRecords(held);
  await store.add(record());
  const before = held.writes;

  assert.equal(await store.remove('h-1', 'nope'), false);
  assert.equal(await store.remove('h-2', 'work'), false);
  store.list();
  assert.equal(held.writes, before);
  assert.equal(await store.remove('h-1', 'work'), true);
  assert.deepEqual(store.list(), []);
});

test('the pure steps: withRecord and withoutRecord do not change what they are given', () => {
  const given: readonly unknown[] = Object.freeze([record()]);

  assert.equal(withRecord(given, record({ sessionName: 'b' })).length, 2);
  assert.equal(withoutRecord(given, 'h-1', 'work').length, 0);
  assert.equal(given.length, 1);
});

test('the key is registered for Settings Sync as the only key of this store; a host that has no such function is not an error', () => {
  const held = new Held();

  keepRecordsInSync(held);
  keepRecordsInSync({ get: held.get.bind(held), update: held.update.bind(held) });

  assert.deepEqual(held.syncKeys, [[SAVED_RECORDS_KEY]]);
});
