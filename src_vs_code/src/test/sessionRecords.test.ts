import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { recordsIn, SAVED_RECORDS_KEY, SavedRecords, type RecordMemento, type SavedRecord } from '../sessionRecords';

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
