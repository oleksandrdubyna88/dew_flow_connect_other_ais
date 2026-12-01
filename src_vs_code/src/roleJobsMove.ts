import { join } from 'node:path';

/**
 * What of the role jobs travels when the data folder is moved (the code gate of PR #1037, 2026-11-30).
 *
 * <p><b>The finished jobs, and only the finished ones.</b> A job's folder under `roles/jobs/` is its evidence:
 * the request, the result, the evidence of each attempt and the manifest `--role-delta` measures against. The
 * move used to leave `roles/` behind, so `role_status` answered "no such job" for work that had been done. A job
 * that is over is read-only history and travels; a job that is not over has a runner on THIS machine, and a copy
 * would hand the destination a half-job nobody runs, so it is not copied at all.</p>
 *
 * <p><b>Inside a finished job, what only a runner holds stays.</b> `lease` and `heartbeat` (a copy is a claim on a
 * runner that is not there), `job.lock`, and `env.json` (what the launcher left for the runner, which may hold a
 * key). The list is the `leave` of the `roles/jobs/` row of `shared/data-inventory.json`, which a test compares
 * with {@link LEFT_BEHIND} and the C# suite reads.</p>
 *
 * <p>Free of `vscode`: the file operations are handed in ({@link JobFiles}), so the whole of this is a test on a
 * real folder tree and the move flow supplies VS Code's. The copy refuses to write over a file
 * (`overwrite: false` on the flow's side), as every other entry of the move does.</p>
 */

/** The inventory's path for the jobs folder, as {@link DATA_TO_MOVE} names it. */
export const ROLE_JOBS = 'roles/jobs/';

/** Files of a job's folder that mean something only while its runner lives. Top level of the job folder only. */
export const LEFT_BEHIND: readonly string[] = ['lease', 'heartbeat', 'job.lock', 'env.json'];

/** The terminal states of a job (`RoleJobStates.IsTerminal`): nothing writes a job in one again. */
const OVER: readonly string[] = ['succeeded', 'failed', 'cancelled', 'lost'];

/** The exact shape of a job id (`RoleJobIds`): a folder with any other name is not a job and is never copied. */
const JOB_ID = /^r\d{14}-[0-9a-f]{8}$/u;

/** What a directory holds. */
export interface JobEntry {
  readonly name: string;
  readonly directory: boolean;
}

/** What finding the finished jobs needs: two reads. */
export interface JobReader {
  /** The entries of a directory, or none when it is not there. */
  list(directory: string): Promise<readonly JobEntry[]>;
  /** The text of a file, or empty when it cannot be read. */
  text(file: string): Promise<string>;
}

/** The file operations the copy needs; VS Code's in the move flow, Node's in the test. */
export interface JobFiles extends JobReader {
  /** Makes a folder and its parents. */
  makeFolder(folder: string): Promise<void>;
  /** Copies one file, never over an existing one. */
  copy(from: string, to: string): Promise<void>;
}

/** The ids of the jobs under `<dataDirectory>/roles/jobs/` whose record says they are over, oldest first. */
export async function finishedJobs(files: JobReader, dataDirectory: string): Promise<string[]> {
  const root = join(dataDirectory, 'roles', 'jobs');
  const finished: string[] = [];
  for (const entry of await files.list(root)) {
    if (await isFinishedJob(files, root, entry)) {
      finished.push(entry.name);
    }
  }

  return finished.sort((a, b) => a.localeCompare(b));
}

/** A folder with the exact name of a job id, holding a record that says the job is over. */
async function isFinishedJob(files: JobReader, root: string, entry: JobEntry): Promise<boolean> {
  return entry.directory && JOB_ID.test(entry.name) && isOver(await files.text(join(root, entry.name, 'job.json')));
}

/** Whether a `job.json` says the job is over. A record that cannot be read is "not over": nothing is taken on a guess. */
function isOver(record: string): boolean {
  try {
    const state = (JSON.parse(record) as { state?: unknown }).state;

    return typeof state === 'string' && OVER.includes(state);
  } catch {
    return false;
  }
}

/** Every file of a job folder, as a path relative to it, minus what stays behind at its top level. */
async function filesOf(files: JobReader, folder: string, relative: string): Promise<string[]> {
  const found: string[] = [];
  for (const entry of await files.list(join(folder, relative))) {
    const path = below(relative, entry.name);
    if (entry.directory) {
      found.push(...await filesOf(files, folder, path));
    } else if (!staysBehind(relative, entry.name)) {
      found.push(path);
    }
  }

  return found;
}

/** A name under a path relative to the job folder; the top level is the empty path. */
function below(relative: string, name: string): string {
  return relative.length === 0 ? name : `${relative}/${name}`;
}

/** What a runner holds sits at the top level of the job folder; a file of the same name deeper down is evidence. */
function staysBehind(relative: string, name: string): boolean {
  return relative.length === 0 && LEFT_BEHIND.includes(name);
}

/** The pieces of a path relative to a job folder, which is written with `/` whatever the platform. */
function partsOf(relative: string): string[] {
  return relative.split('/');
}

/** Makes one job's folder at the destination and copies its files into it. */
async function copyJob(files: JobFiles, source: string, target: string): Promise<void> {
  await files.makeFolder(target);
  for (const file of await filesOf(files, source, '')) {
    await files.makeFolder(join(target, ...partsOf(file).slice(0, -1)));
    await files.copy(join(source, ...partsOf(file)), join(target, ...partsOf(file)));
  }
}

/** What an error says, as a sentence a person can read. */
function reasonOf(error: unknown): string {
  return error instanceof Error ? error.message : String(error);
}

/**
 * Copies every finished job of `from` into `to`, and says what stopped it if anything did (empty when nothing did).
 *
 * <p>The first failure ends it: a destination that is already partly written must not be written further by a
 * copy that cannot be trusted. The sentence names the job, as `copyInventory`'s own does for an entry.</p>
 */
export async function copyFinishedJobs(files: JobFiles, from: string, to: string): Promise<string> {
  for (const id of await finishedJobs(files, from)) {
    try {
      await copyJob(files, join(from, 'roles', 'jobs', id), join(to, 'roles', 'jobs', id));
    } catch (error) {
      return `${ROLE_JOBS}${id} could not be copied: ${reasonOf(error)}.\n\n`
        + `Nothing has been deleted and ${from} is unchanged — it is still your data. ${to} now holds a PARTIAL `
        + 'copy, which is not a history: empty it before trying again, or choose another folder.';
    }
  }

  return '';
}
