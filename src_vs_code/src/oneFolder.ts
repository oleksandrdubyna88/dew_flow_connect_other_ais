/**
 * "Use one folder" (issue #1256): what this WINDOW wrote into its own data folder is copied into the folder that Claude Code's server uses, so that the window can use that one from then on.
 *
 * <p><b>Nothing is overwritten, and nothing is deleted but what this run itself put there.</b> Each file goes to a temporary name, is read back and compared with its source by SHA-256, and only then gets its name — in a way
 * that fails when the name is taken. A file that is there already stays, and is named. At the end every source is looked at again: a folder that changed meanwhile is not a folder that was copied, so the run is undone.</p>
 *
 * <p><b>Only the window's own files</b> (`window: true` in `shared/data-inventory.json`): the chats, what they cost and the setups saved before an import. The rounds of the old folder stay there — two databases are never
 * merged — and the old folder stays readable on the Review rounds page.</p>
 *
 * <p>No import of `vscode`: a test runs the whole of it on folders of its own.</p>
 */
import { createHash } from 'node:crypto';
import { constants, createReadStream } from 'node:fs';
import { copyFile, link, lstat, mkdir, readdir, realpath, rm, rmdir } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { basename, dirname, join } from 'node:path';
import { conversationsDir } from './chatStoreFile';
import { ChatStoreKeeper } from './chatStoreKeeper';
import { type Claim, claimFile, LOCK_SUFFIX, ownerGone, thisMachine } from './chatStoreLock';
import { HEARTBEAT_EVERY_MS, HOUSEKEEPING_DIR } from './chatStoreSweep';
import { BESIDE_SUFFIX, besideName } from './atomicFile';

/** What a window writes and its next folder should have. `theInventoryIsComplete.test.ts` holds it level with the inventory. */
export const WINDOW_DATA: readonly string[] = ['chat-conversations/', 'chat-usage.jsonl', 'chat-doors.jsonl', 'pictures/', 'probe-usage.jsonl', 'config-backups/'];

export type CopyOutcome =
  /** `already`: files that were there with other content; they stayed as they were. */
  /** `read`: the SHA-256 of every file of the old folder, as it was copied. */
  | { readonly kind: 'copied'; readonly files: number; readonly already: readonly string[]; readonly read: ReadonlyMap<string, string> }
  | { readonly kind: 'stopped'; readonly why: string };

/** A file that this run gave its name, as it was then. */
interface PlacedFile {
  readonly path: string;
  readonly size: number;
  readonly mtimeMs: number;
  readonly hash: string;
}

/** What this run put into the other folder, for the way back. */
interface Placed {
  readonly files: PlacedFile[];
  readonly folders: string[];
}

/** An open window says so once a minute; three silent minutes are a window that is gone. */
const SILENT_MS = 3 * HEARTBEAT_EVERY_MS;

/** Why the chats of a folder may not be touched now, or nothing. */
export async function openChatIn(folder: string, pid: number, now: number): Promise<string | undefined> {
  const beats = await new ChatStoreKeeper(conversationsDir(folder)).heartbeats();
  if (beats.kind === 'unavailable') {
    return `the chats in ${folder} could not be looked at`;
  }
  const open = beats.files.flatMap(({ beat }) => (beat !== undefined && beat.ids.length > 0 && now - beat.at < SILENT_MS ? [beat.pid] : []));

  return open.length === 0 ? undefined : whoHolds(open, pid);
}

const whoHolds = (open: readonly number[], pid: number): string =>
  (open.every((one) => one === pid)
    ? 'a chat is open in this window. Close it and press again'
    : 'a chat is open in another window. Close it and press again; a window that was closed with an open chat counts for three more minutes');

export interface CopyPorts {
  readonly pid: number;
  readonly now: () => number;
  /** Before each file, for the progress. */
  readonly step?: (path: string) => void;
  /** Gives a checked file its name, and fails when the name is taken. */
  readonly place?: (from: string, to: string) => Promise<void>;
}

/** Copies what the window wrote from one folder into another, whole or not at all. Never rejects. */
export async function copyWindowData(from: string, to: string, ports: CopyPorts): Promise<CopyOutcome> {
  const placed: Placed = { files: [], folders: [] };
  try {
    return await copyAll(from, to, ports, placed);
  } catch (error) {
    return { kind: 'stopped', why: whyStopped(error) + whatStays(await takeBack(placed)) };
  }
}

const whyStopped = (error: unknown): string =>
  (error instanceof Stop ? error.message : `a file could not be copied (${error instanceof Error ? error.message : String(error)})`);

const whatStays = (files: readonly string[]): string =>
  (files.length === 0 ? '' : `. Another window changed what was copied already, so it stays there: ${files.join(', ')}`);

class Stop extends Error {}

async function copyAll(from: string, to: string, ports: CopyPorts, placed: Placed): Promise<CopyOutcome> {
  await nobodyWrites([from, to], ports);
  const { read, already } = await copyEach(from, to, ports, placed);
  await nobodyWrites([from, to], ports);
  await sameAsRead(from, read, ports);
  await nobodyWrites([from, to], ports); // a chat that was opened while the files were compared

  return { kind: 'copied', files: placed.files.length, already, read };
}

async function copyEach(from: string, to: string, ports: CopyPorts, placed: Placed): Promise<{ readonly read: ReadonlyMap<string, string>; readonly already: readonly string[] }> {
  const read = new Map<string, string>();
  const already: string[] = [];
  for (const path of await windowFiles(from)) {
    ports.step?.(path);
    const hash = await hashOf(join(from, path));
    read.set(path, hash);
    if (!await copyOne({ path: join(from, path), hash }, join(to, path), ports, placed)) {
      already.push(path);
    }
  }

  return { read, already };
}

async function sameAsRead(from: string, read: ReadonlyMap<string, string>, ports: CopyPorts): Promise<void> {
  for await (const { path } of differences(from, read, ports.step)) {
    throw new Stop(`${path} was changed while it was copied. Press again`); // the first one is enough
  }
}

async function nobodyWrites(folders: readonly string[], { pid, now }: CopyPorts): Promise<void> {
  for (const folder of folders) {
    const why = await openChatIn(folder, pid, now());
    if (why !== undefined) {
      throw new Stop(why);
    }
  }
}

const windowFiles = async (root: string): Promise<readonly string[]> => (await Promise.all(WINDOW_DATA.map((entry) => filesIn(root, entry.replace(/\/$/, ''))))).flat();

/** A file of the old folder that is not as it was copied. */
export interface Difference {
  readonly path: string;
  readonly what: 'new' | 'gone' | 'changed';
}

/** The folder is listed and read a second time. By content, because a size and a time may stay the same. */
async function* differences(from: string, read: ReadonlyMap<string, string>, step: CopyPorts['step']): AsyncGenerator<Difference> {
  const now = new Set(await windowFiles(from));
  // The two lists first: a file that became a link is not in the second one, and is never read through.
  yield* [...now].filter((path) => !read.has(path)).map((path) => ({ path, what: 'new' as const }));
  yield* [...read.keys()].filter((path) => !now.has(path)).map((path) => ({ path, what: 'gone' as const }));
  for (const [path, hash] of [...read].filter(([one]) => now.has(one))) {
    step?.(`${path} (checking)`);
    yield* await otherThan(hash, from, path);
  }
}

async function otherThan(hash: string, from: string, path: string): Promise<readonly Difference[]> {
  const again = await hashOf(join(from, path)).catch(absent);

  return again === hash ? [] : [{ path, what: again === undefined ? 'gone' : 'changed' }];
}

/** Every file of the old folder that is not as it was copied; nothing when the folder, or a file in it, cannot be read now. */
export async function changesSince(from: string, read: ReadonlyMap<string, string>, step?: CopyPorts['step']): Promise<readonly Difference[] | undefined> {
  const all: Difference[] = [];
  try {
    for await (const one of differences(from, read, step)) {
      all.push(one);
    }

    return all;
  } catch {
    return undefined;
  }
}

/**
 * One copy into a folder at a time, from any window of this PC, until the setting is saved too: a second one would take the files of the first for files that were there already, and lose them when the first is undone. The lock is not
 * in the folder itself, which must stay as it was when nothing was copied. A window that ended without giving it back does not hold it.
 */
export async function oneCopyInto<T>(to: string, copy: () => Promise<T>, locks = join(tmpdir(), 'coai-one-folder')): Promise<T | { readonly held: string }> {
  const claim = await claimPlace(to, locks);
  if (claim.kind !== 'claimed') {
    return { held: claim.kind === 'held' ? 'another window is copying into that folder. Press again when it is done' : claim.reason };
  }
  try {
    return await copy();
  } finally {
    await claim.release();
  }
}

async function claimPlace(to: string, locks: string): Promise<Claim> {
  try {
    return await claimFile(locks, createHash('sha256').update(await realPlace(to)).digest('hex').slice(0, 32), 'use one folder', Date.now(), 'folder', ownerGone(thisMachine));
  } catch (error) {
    return { kind: 'failed', reason: `${to} cannot be reached (${String(codeOf(error))})` };
  }
}

/** Where a folder is, or will be: the part of its path that is there already without its links, so that two names of one folder are one place before it is made, too. */
async function realPlace(path: string): Promise<string> {
  try {
    return await realpath(path);
  } catch (error) {
    if (codeOf(error) !== 'ENOENT' || await lstat(path).catch(absent) !== undefined) {
      throw error; // also a link to a folder that is not there: nobody knows yet which place that will be
    }

    return join(await realPlace(dirname(path)), basename(path));
  }
}

/** Belongs to the moment or to a window, not to the chats: locks, temporary files, and the announcements of the windows. */
const isPassing = (name: string): boolean => name.endsWith(LOCK_SUFFIX) || name.endsWith(BESIDE_SUFFIX) || name === HOUSEKEEPING_DIR;

/** The files under one entry of the inventory, each by its path in the data folder. No link is followed. */
async function filesIn(root: string, path: string): Promise<readonly string[]> {
  const found = await lstat(join(root, path)).catch(absent);
  if (found === undefined) {
    return [];
  }
  if (found.isDirectory()) {
    const names = (await readdir(join(root, path))).filter((name) => !isPassing(name));

    return (await Promise.all(names.map((name) => filesIn(root, join(path, name))))).flat();
  }

  return found.isFile() ? [path] : [];
}

const codeOf = (error: unknown): unknown => (error as { code?: unknown } | undefined)?.code;
const absent = (error: unknown): undefined => {
  if (codeOf(error) === 'ENOENT') {
    return undefined;
  }
  throw error;
};

/** Whether the file of that name is the source's now: copied, or the same already. */
async function copyOne({ path, hash: wanted }: Pick<PlacedFile, 'path' | 'hash'>, target: string, ports: CopyPorts, placed: Placed): Promise<boolean> {
  if (await lstat(target).catch(absent) !== undefined) {
    return await hashOf(target) === wanted;
  }
  await folderFor(target, placed);
  const beside = besideName(target, ports.pid);
  await copyFile(path, beside, constants.COPYFILE_EXCL); // a name that is taken, by a link too, is not written through
  try {
    if (await hashOf(beside) !== wanted) {
      throw new Stop(`${target} did not hold what was written to it`);
    }
    await (ports.place ?? placeNew)(beside, target);
    const { size, mtimeMs } = await lstat(target);
    placed.files.push({ path: target, size, mtimeMs, hash: wanted });
  } finally {
    await rm(beside, { force: true });
  }

  return true;
}

/** A second name for the checked file, which fails when the name is taken. A disk without such links gets a copy that fails the same way. */
async function placeNew(beside: string, target: string): Promise<void> {
  await link(beside, target).catch((error: unknown) => {
    if (codeOf(error) === 'EEXIST') {
      throw error;
    }

    return copyFile(beside, target, constants.COPYFILE_EXCL);
  });
}

async function folderFor(target: string, placed: Placed): Promise<void> {
  const first = await mkdir(dirname(target), { recursive: true });
  for (let made: string = dirname(target); first !== undefined && made.length >= first.length; made = dirname(made)) {
    placed.folders.push(made);
  }
}

function hashOf(path: string): Promise<string> {
  return new Promise((resolve, reject) => {
    const hash = createHash('sha256');
    createReadStream(path).on('error', reject).on('data', (part) => hash.update(part)).on('end', () => { resolve(hash.digest('hex')); });
  });
}

/** Only what this run made: its files while nobody else wrote to them, and its folders when nothing else came into them. What stays is the answer. */
async function takeBack({ files, folders }: Placed): Promise<readonly string[]> {
  const stay: string[] = [];
  for (const file of files) {
    stay.push(...await removed(file) ? [] : [file.path]);
  }
  for (const folder of [...folders].sort((a, b) => b.length - a.length)) {
    await rmdir(folder).catch(() => undefined);
  }

  return stay;
}

const removed = async (file: PlacedFile): Promise<boolean> => await isStill(file) && await rm(file.path, { force: true }).then(() => true, () => false);

/** Read first and looked at last, so that a write during the reading is seen. */
const isStill = async (file: PlacedFile): Promise<boolean> => await hashOf(file.path).catch(() => '') === file.hash && lookOf(file) === lookOf(await lstat(file.path).catch(() => undefined));
const lookOf = (one: Pick<PlacedFile, 'size' | 'mtimeMs'> | undefined): string => (one === undefined ? 'not there' : `${one.size} ${one.mtimeMs}`);

const filesWere = (count: number): string => (count === 1 ? '1 file was' : `${count} files were`);

/** The sentences under the table; the files that were there already have a list of their own. */
export function copiedLines({ files, already }: Extract<CopyOutcome, { readonly kind: 'copied' }>): readonly string[] {
  return [
    `Done: ${filesWere(files)} copied and checked. Nothing was deleted.`,
    ...(already.length === 0 ? [] : [`${filesWere(already.length)} there already with other content and not replaced. The window uses those; the other ones are still in the old folder.`]),
    'Reload the open VS Code windows of this side, so that their chats use the folder too.',
  ];
}

const SAID = { new: 'is new', gone: 'was deleted', changed: 'was changed' } as const;

/** What is different in the old folder after the switch, or that it could not be looked at again. */
export function lateLines(late: readonly Difference[] | undefined, from: string): readonly string[] {
  if (late === undefined) {
    return [`The old folder could not be read again. A chat that was written there at the last moment is only in ${from}.`];
  }

  return late.length === 0 ? [] : [`In the old folder something changed at the last moment: ${late.map(({ path, what }) => `${path} ${SAID[what]}`).join(', ')}. This window keeps the files as they were copied before that. The old folder is ${from}.`];
}

/** The copy is done and the setting is not: the copies stay, for they overwrote nothing and a second press finds them equal. */
export const notSwitchedLine = (to: string, now: string, why: string): string => `The chats are copied to ${to}, but ${why}. The copies stay. The window uses ${now}. Press again to try once more.`;

export const stoppedLine = (why: string, folder: string): string => `Not changed: ${why.replace(/\.$/, '')}. The window still uses ${folder}.`;
