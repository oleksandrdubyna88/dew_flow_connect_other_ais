import type { SpawnServer } from './setupClients';

/**
 * The window's one backup check at start — E4.S5.T1 of `research/PLAN_data_folder_backup.md` (D6, D13).
 *
 * <p>Run by the install module after its own work (`installWork.ts`), never by `activate`: the budget of the cold start stays what it was. The server decides everything: with `--if-due` it evaluates the
 * schedule first and exits 0 at once when nothing is due (no supervisor is started, nothing waits); when a backup is due it starts the supervisor detached, which outlives this window. A backup that fails
 * writes its own notice (`backup-failed`, D14), so this spawn tells a person nothing — only the console, for an exit nobody expects.</p>
 */

/** The argument list: exe + argv, never a shell string. */
export const IF_DUE_ARGS: readonly string[] = ['--backup', '--detach', '--if-due'];

/** The mode waits up to five seconds for the lease; the cap leaves room, and a hung binary is killed by the spawn's own timeout. */
export const IF_DUE_CAP_MS = 20_000;

/** The server's exits that mean nothing for the console: done or nothing due (0), a binary from before the mode (64), a lease held (75) and a setting that stops a backup (78, which the page says). */
const QUIET_CODES: ReadonlySet<number> = new Set([0, 64, 75, 78]);

export type StartCheck =
  | { readonly kind: 'quiet' }
  /** An exit nobody expects, or a spawn that failed: for the console, with the reason. */
  | { readonly kind: 'unread'; readonly why: string };

/** One spawn of `--backup --detach --if-due`, read. Never throws: a spawn that failed is an answer. */
export async function backupIfDue(spawn: SpawnServer): Promise<StartCheck> {
  try {
    const { code } = await spawn(IF_DUE_ARGS, IF_DUE_CAP_MS);

    return QUIET_CODES.has(code) ? { kind: 'quiet' } : { kind: 'unread', why: `coai-mcp exited ${code} on ${IF_DUE_ARGS.join(' ')}` };
  } catch (error: unknown) {
    return { kind: 'unread', why: `the backup check could not be started: ${error instanceof Error ? error.message : String(error)}` };
  }
}
