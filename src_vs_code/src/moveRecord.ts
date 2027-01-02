import { isDeepStrictEqual } from 'node:util';
import type { MoveRecord, StorageFingerprint } from './dataMove';
import type { KeyValueStore } from './sideSettings';

/**
 * The last move of the data folder, kept for the SIDE that made it (issue #1293).
 *
 * <p>VS Code shares `globalState` between the local, the WSL and the SSH windows of a profile, so one value for all of them offered a Windows window the delete of a folder that another machine had moved away from.
 * The value without a side, `coai.lastDataMove`, that older versions wrote is not read: nothing in it says which machine it speaks of, and two machines can have the same paths.</p>
 *
 * <p>No import of `vscode`: a test runs all of it.</p>
 */
const keyOf = (side: string): string => `coai.lastDataMove@${side}`;

const isText = (value: unknown): value is string => typeof value === 'string' && value.trim().length > 0;

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

const allNumbers = (values: readonly unknown[]): boolean => values.every((one) => Number.isFinite(one));

const isFingerprint = (value: unknown): value is StorageFingerprint =>
  isObject(value) && typeof value['read'] === 'boolean' && allNumbers([value['rounds'], value['sessions'], value['usageLines']]) && areEntries(value['entries']);

const areEntries = (value: unknown): boolean => value === undefined || (isObject(value) && allNumbers(Object.values(value)));

const isRecord = (value: unknown): value is MoveRecord => isObject(value) && isText(value['from']) && isText(value['to']) && typeof value['verified'] === 'boolean';

/** This side's last move, or nothing. Counts of a wrong shape are left out, and the delete then refuses, because it has nothing to compare with. */
export function readMove(store: KeyValueStore, side: string): MoveRecord | undefined {
  const kept = store.get<unknown>(keyOf(side));
  if (!isRecord(kept)) {
    return undefined;
  }
  const { from, to, verified, held } = kept;

  return isFingerprint(held) ? { from, to, verified, held } : { from, to, verified };
}

export const writeMove = (store: KeyValueStore, side: string, record: MoveRecord | undefined): Thenable<void> => store.update(keyOf(side), record);

/** Whether the record is still the one that was read before: another window of this side may have moved the data again. */
export const isStill = (store: KeyValueStore, side: string, record: MoveRecord): boolean => isDeepStrictEqual(readMove(store, side), record);
