import { type RestoreStatus, isTerminal, parseRestoreStatus } from './backupRestoreStatus';

/**
 * Following a detached restore through its status file — E4.S3 of `research/PLAN_data_folder_backup.md`. A pure loop over ports, so every branch is a test with a fake file and a fake clock; `backupPanel.ts` gives it
 * the real ones and wraps it in a progress notification. It reads the durable file, never the process: a window that was closed and reopened follows the same restore the same way.
 */

/** How often the file is read while the restore lives. */
export const RESTORE_FOLLOW_MS = 2_000;

/** Reads in a row that find no file or an unreadable one, before the follow gives up and says so. */
export const RESTORE_UNREADABLE_LIMIT = 15;

export interface FollowPorts {
  /** The file's text, `undefined` when there is none. */
  readonly read: () => Promise<string | undefined>;
  readonly now: () => number;
  readonly sleep: (ms: number) => Promise<void>;
  /** Told every status that was read. */
  readonly seen: (status: RestoreStatus) => void;
  /** True once the window is closing. */
  readonly stopped: () => boolean;
}

/** Whether a read found nothing to follow: no file, or one that is not a status. */
function lost(status: RestoreStatus): boolean {
  return status.kind === 'none' || status.kind === 'unreadable';
}

/** Whether the follow is over: the restore ended or was found interrupted, or the file could not be read {@link RESTORE_UNREADABLE_LIMIT} times in a row. */
function ending(last: RestoreStatus, lostInARow: number): RestoreStatus | undefined {
  if (isTerminal(last)) {
    return last;
  }

  return lostInARow >= RESTORE_UNREADABLE_LIMIT ? { kind: 'unreadable', why: `the restore status file could not be read ${RESTORE_UNREADABLE_LIMIT} times in a row` } : undefined;
}

/** Reads until the restore ends, is found interrupted, or cannot be read; or until the window is closing. */
export async function followRestore(ports: FollowPorts): Promise<RestoreStatus> {
  let lostInARow = 0;
  let last: RestoreStatus = { kind: 'none' };
  while (!ports.stopped()) {
    last = await readOnce(ports);
    ports.seen(last);
    lostInARow = lost(last) ? lostInARow + 1 : 0;
    const over = ending(last, lostInARow);
    if (over !== undefined) {
      return over;
    }
    await ports.sleep(RESTORE_FOLLOW_MS);
  }

  return last;
}

async function readOnce(ports: FollowPorts): Promise<RestoreStatus> {
  try {
    return parseRestoreStatus(await ports.read(), ports.now());
  } catch (error: unknown) {
    return { kind: 'unreadable', why: String(error) };
  }
}
