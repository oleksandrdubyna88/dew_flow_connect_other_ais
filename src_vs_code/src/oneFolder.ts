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
import { copyFile, link, lstat, mkdir, readdir, rm, rmdir } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { conversationsDir } from './chatStoreFile';
import { ChatStoreKeeper } from './chatStoreKeeper';
import { LOCK_SUFFIX } from './chatStoreLock';
import { HEARTBEAT_EVERY_MS, HOUSEKEEPING_DIR } from './chatStoreSweep';
import { BESIDE_SUFFIX } from './atomicFile';

/** What a window writes and its next folder should have. `theInventoryIsComplete.test.ts` holds it level with the inventory. */
export const WINDOW_DATA: readonly string[] = ['chat-conversations/', 'chat-usage.jsonl', 'chat-doors.jsonl', 'pictures/', 'probe-usage.jsonl', 'config-backups/'];

export type CopyOutcome =
  /** `already`: files that were there with other content; they stayed as they were. */
  | { readonly kind: 'copied'; readonly files: number; readonly already: readonly string[] }
  | { readonly kind: 'stopped'; readonly why: string };

/** A file to copy, as it was when it was listed. */
interface Source {
  readonly path: string;
  readonly size: number;
  readonly mtimeMs: number;
}

/** What this run put into the other folder, for the way back. */
interface Placed {
  readonly files: string[];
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
    await takeBack(placed);

    return { kind: 'stopped', why: error instanceof Stop ? error.message : `a file could not be copied (${error instanceof Error ? error.message : String(error)})` };
  }
}

class Stop extends Error {}

async function copyAll(from: string, to: string, ports: CopyPorts, placed: Placed): Promise<CopyOutcome> {
  await nobodyWrites([from, to], ports);
  const sources = (await Promise.all(WINDOW_DATA.map((entry) => filesIn(from, entry.replace(/\/$/, ''))))).flat();
  const already: string[] = [];
  for (const one of sources) {
    ports.step?.(one.path);
    if (!await copyOne(join(from, one.path), join(to, one.path), ports, placed)) {
      already.push(one.path);
    }
  }
  await nobodyWrites([from, to], ports);
  await sameAsListed(from, sources);

  return { kind: 'copied', files: placed.files.length, already };
}

async function nobodyWrites(folders: readonly string[], { pid, now }: CopyPorts): Promise<void> {
  for (const folder of folders) {
    const why = await openChatIn(folder, pid, now());
    if (why !== undefined) {
      throw new Stop(why);
    }
  }
}

async function sameAsListed(from: string, sources: readonly Source[]): Promise<void> {
  for (const one of sources) {
    const now = await lstat(join(from, one.path));
    if (now.size !== one.size || now.mtimeMs !== one.mtimeMs) {
      throw new Stop(`${one.path} was changed while it was copied. Press again`);
    }
  }
}

/** Belongs to the moment or to a window, not to the chats: locks, temporary files, and the announcements of the windows. */
const isPassing = (name: string): boolean => name.endsWith(LOCK_SUFFIX) || name.endsWith(BESIDE_SUFFIX) || name === HOUSEKEEPING_DIR;

/** The files under one entry of the inventory, each by its path in the data folder. No link is followed. */
async function filesIn(root: string, path: string): Promise<readonly Source[]> {
  const found = await lstat(join(root, path)).catch(absent);
  if (found === undefined) {
    return [];
  }
  if (found.isDirectory()) {
    const names = (await readdir(join(root, path))).filter((name) => !isPassing(name));

    return (await Promise.all(names.map((name) => filesIn(root, join(path, name))))).flat();
  }

  return found.isFile() ? [{ path, size: found.size, mtimeMs: found.mtimeMs }] : [];
}

const codeOf = (error: unknown): unknown => (error as { code?: unknown } | undefined)?.code;
const absent = (error: unknown): undefined => {
  if (codeOf(error) === 'ENOENT') {
    return undefined;
  }
  throw error;
};

/** Whether the file of that name is the source's now: copied, or the same already. */
async function copyOne(source: string, target: string, ports: CopyPorts, placed: Placed): Promise<boolean> {
  const wanted = await hashOf(source);
  if (await lstat(target).catch(absent) !== undefined) {
    return await hashOf(target) === wanted;
  }
  await folderFor(target, placed);
  const beside = `${target}.${ports.pid}${BESIDE_SUFFIX}`;
  try {
    await copyFile(source, beside);
    if (await hashOf(beside) !== wanted) {
      throw new Stop(`${target} did not hold what was written to it`);
    }
    await (ports.place ?? placeNew)(beside, target);
    placed.files.push(target);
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

/** Only what this run made: its files, and its folders when nothing else came into them. */
async function takeBack({ files, folders }: Placed): Promise<void> {
  for (const file of files) {
    await rm(file, { force: true }).catch(() => undefined);
  }
  for (const folder of [...folders].sort((a, b) => b.length - a.length)) {
    await rmdir(folder).catch(() => undefined);
  }
}

const filesWere = (count: number): string => (count === 1 ? '1 file was' : `${count} files were`);

/** The sentences under the table. */
export function copiedLines({ files, already }: Extract<CopyOutcome, { readonly kind: 'copied' }>): readonly string[] {
  const named = already.slice(0, 5).join(', ') + (already.length > 5 ? ` and ${already.length - 5} more` : '');

  return [
    `Done: ${filesWere(files)} copied and checked. Nothing was deleted.`,
    ...(already.length === 0 ? [] : [`${filesWere(already.length)} there already and not replaced: ${named}. The window uses those.`]),
    'Reload the open VS Code windows of this side, so that their chats use the folder too.',
  ];
}

export const stoppedLine = (why: string, folder: string): string => `Not changed: ${why.replace(/\.$/, '')}. The window still uses ${folder}.`;
