// One run of `coai-mcp --plan-tree` for the Plans page (v2 epoch 4 E5 s2 t1): the `run` port of `plansPageHost.ts`, kept apart from `vscode` so a test runs the REAL launcher with it.
import type { RunResult } from './plansPageHost';
import { capture } from './versionProbe';

/** The shared launcher's `capture`, as this run calls it; a test passes a spy to see the options. */
export type Capture = typeof capture;

/**
 * Starts the reader through the shared process launcher (`processLauncher.ts`, by way of `capture`): the executable and an argument list, never a shell line, and a time limit. At the limit the
 * launcher kills the child and answers `ended: 'timeout'` at once. The run asks for the TREE kill, so on Windows the kill is `taskkill /t` of the whole tree; off Windows it is the child itself,
 * and `coai-mcp --plan-tree` starts no child of its own. The tests of the host prove that a reader that hangs is gone well before the next poll.
 */
export function runPlanTree(executable: string, args: readonly string[], timeoutMs: number, env: Readonly<Record<string, string>> | undefined, launch: Capture = capture): Promise<RunResult> {
  return launch(executable, args, false, timeoutMs, undefined, env, '', { killTree: true });
}
