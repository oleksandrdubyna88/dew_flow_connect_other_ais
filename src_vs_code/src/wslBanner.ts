import { readFile } from 'node:fs/promises';
import { isWsl } from './wslConfig';

/**
 * The kernel banner and the one question asked of it — read from `/proc/version`, no process started.
 *
 * <p>Split from `wslNetwork.ts` (2026-12-11) because `hostSide.ts` asks it, and `hostSide.ts` sits on the import path of page bundles: the
 * file that starts a Windows program through the launcher must not. A file read is not a launch (`pageBundlesStayOffTheLauncher.test.ts`).</p>
 */

/** Whether the process is running under WSL. False on anything that cannot answer. */
export async function runningUnderWsl(): Promise<boolean> {
  try {
    return isWsl(await readProcVersion());
  } catch {
    return false;
  }
}

/**
 * This kernel's banner. REJECTS when it cannot be read (a Windows host has no /proc/version): the caller decides what an
 * unreadable banner means — `runningUnderWsl` says "not WSL", `hostKind` says so out loud and treats the host as native Linux.
 */
export async function readProcVersion(): Promise<string> {
  return readFile('/proc/version', 'utf8');
}
