import { realpath, stat } from 'node:fs/promises';
import { dirname } from 'node:path';
import { isDeepStrictEqual } from 'node:util';
import { asText } from './asText';
import type { MoveRecord, RealPathOf, StorageFingerprint } from './dataMove';
import type { KeyValueStore } from './sideSettings';

/**
 * The last move of the data folder, kept for the SIDE that made it (issue #1293), and why an old folder may not be deleted.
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

/** The platform's answer to "is `inner` the folder `outer`, or inside it". */
export type Within = (outer: string, inner: string) => boolean;

/** A folder that coai uses, and what the person is told when the old folder is, or holds, that one. */
export interface FolderInUse {
  readonly folder: string;
  readonly cure: string;
}

const inUse = (old: string, { folder, cure }: FolderInUse): string => `${old} is not deleted: ${folder === old ? 'it' : `${folder}, which is in it,`} is still in use. ${cure}`;

/** The folder itself and every folder above it. */
const wayTo = (folder: string): readonly string[] => (dirname(folder) === folder ? [folder] : [folder, ...wayTo(dirname(folder))]);

/**
 * Why the old folder must stay because coai uses it, or empty. Asked as the paths are spelled and then as they are on the disk; every folder ABOVE one in use is resolved as well, because a link inside the old folder can lead out of it
 * again, and the way there would go with it. A part that is not there (a default folder nobody has made) holds nothing; a way of which nothing is there, or that cannot be looked at, refuses.
 */
export async function useRefusal(old: string, used: readonly FolderInUse[], within: Within, resolveReal: RealPathOf = realpath): Promise<string> {
  const spelled = used.find(({ folder }) => within(old, folder));
  if (spelled !== undefined) {
    return inUse(old, spelled);
  }
  try {
    return await realUse(old, used, within, resolveReal);
  } catch (error: unknown) {
    return `${old} is not deleted: it cannot be told whether coai still uses it (${asText(error)}). Reconnect the drive, then try again.`;
  }
}

async function realUse(old: string, used: readonly FolderInUse[], within: Within, resolveReal: RealPathOf): Promise<string> {
  const oldReal = await resolveReal(old);
  for (const one of used) {
    if ((await realWay(one.folder, resolveReal)).some((step) => within(oldReal, step))) {
      return inUse(old, one);
    }
  }

  return '';
}

async function realWay(folder: string, resolveReal: RealPathOf): Promise<readonly string[]> {
  const steps = await Promise.all(wayTo(folder).map((step) => resolveReal(step).catch(whenNotThere)));
  const there = steps.filter((step) => step.length > 0);
  if (there.length === 0) {
    throw new Error(`${folder} is not there`);
  }

  return there;
}

const whenNotThere = (error: unknown): string => {
  if ((error as { readonly code?: unknown }).code === 'ENOENT') {
    return '';
  }
  throw error;
};

/** Whether the old folder was removed by hand: it is not there, and the folder above it is. A drive that is not connected is no such answer. */
export const isGone = async (old: string): Promise<boolean> => await missing(old) && !await missing(dirname(old));

const missing = (path: string): Promise<boolean> => stat(path).then(() => false, (error: unknown) => (error as { readonly code?: unknown }).code === 'ENOENT');
