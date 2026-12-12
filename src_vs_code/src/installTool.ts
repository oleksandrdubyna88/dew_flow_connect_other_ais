import { type Captured, capture } from './versionProbe';

/** How long `tar` or `chmod` may take: the archive is a few megabytes and `chmod` is instant; a tool that is still running then is wedged. */
export const TOOL_CAP_MS = 120_000;

/**
 * One helper program of the install, through the shared launcher (`processLauncher.ts` via `capture`): exe + argv, no shell, a ceiling, and on
 * a timeout the whole tree ended before the answer (`common/security.md`). It was an `execFile` with no timeout at all.
 *
 * <p>Its own module, without the editor API, so that what the installer sees of a tool — a success, a non-zero exit, a program that never started, a ceiling —
 * is a test (`installTool.test.ts`). It throws an `Error` that names the step and why; it never returns a failure as a value.</p>
 */
export async function runTool(program: string, args: readonly string[], what: string, capMs: number = TOOL_CAP_MS): Promise<void> {
  const done = await capture(program, args, false, capMs, undefined, undefined, '', {});
  if (done.code !== 0) {
    throw new Error(`${what} failed: ${whyNot(done)}`);
  }
}

/** How a tool did not finish: its end (`timeout`, `not-started`) or its exit code, then what it said. */
export function whyNot(done: Captured): string {
  return [done.ended ?? `exit ${done.code}`, (done.stderrTail ?? '').trim()].filter((part) => part !== '').join(': ');
}
