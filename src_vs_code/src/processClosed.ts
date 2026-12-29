import { CLEAN, type Termination, type TreeOps, signalGroup } from './processTermination';

/**
 * What the launcher does when a child's leader has CLOSED (`processLauncher.ts` holds the spawn; this module holds no process and imports no
 * `child_process`): whether the tree is gone, and what an answer may claim about a tree that cannot be looked at.
 */

/** The part of a child this module needs: its pid, and its `close`. */
export interface Closing {
  readonly pid?: number | undefined;
  once(event: 'close', listener: () => void): unknown;
}

/** What a close needs from the outside: the platform, and the signal sender for the group probe. */
export interface CloseOps {
  readonly platform: () => NodeJS.Platform;
  readonly tree: TreeOps;
}

/** How long after `taskkill` found no root process the leader's output pipes get to close, before the answer says a descendant may still run. */
export const ROOT_GONE_WAIT_MS = 1000;

/**
 * `taskkill /pid N /t /f` found no process N (exit code 128): the root had exited already. That is NOT proof that its tree is gone — `taskkill` walks the tree from
 * the root, and a descendant of a root that has gone is out of its reach. What can be seen from here is the root's output pipes: when they close within
 * {@link ROOT_GONE_WAIT_MS} nothing that holds them is left (a descendant that redirected its output is still invisible — the limit of this platform, stated in
 * the extension module notes); when they stay open a descendant holds them, and the answer says so instead of claiming a tree that was not looked at.
 */
export async function rootGone(child: Closing, closed: { readonly done: boolean }): Promise<Termination> {
  return await closedWithin(child, closed, ROOT_GONE_WAIT_MS)
    ? CLEAN
    : { clean: false, failed: `taskkill: process ${String(child.pid)} was not found (exit code 128) but its output pipes are still open, so a descendant of it may still run and cannot be found from here` };
}

/** Whether the child's `close` has happened, or does within `ms`. */
function closedWithin(child: Closing, closed: { readonly done: boolean }, ms: number): Promise<boolean> {
  if (closed.done) {
    return Promise.resolve(true);
  }

  return new Promise((resolve) => {
    const timer = setTimeout(() => resolve(false), ms);
    timer.unref();
    child.once('close', () => {
      clearTimeout(timer);
      resolve(true);
    });
  });
}

/** How often a group that outlived its leader is looked at, to learn that it is gone. */
export const GROUP_WATCH_MS = 1000;

/**
 * The leader has closed. Whether its tree is gone decides whether it is written off — and not `close` alone.
 *
 * <p>`close` fires when the leader has exited and its stdio pipes have closed. A descendant that redirected its own stdio (`sleep 30 >/dev/null 2>&1 &`) outlives
 * it, still in the group, and a registry that forgot the child at `close` would leave that descendant to `deactivate`, the exit hook and a late `terminate()`
 * alike. So off win32 the group is probed with signal 0: **empty — the child is written off** (`closed.done`, `forget` strikes it out of the registry, never signalled
 * again, because its pid is free for a stranger); **not empty — the child stays registered and signalling it stays right**: the kernel keeps the group id, so the
 * pid cannot be given to another process while a member is left. The group is then looked at every {@link GROUP_WATCH_MS} (an unreferenced timer) and written off
 * when it empties, which bounds the instant in which an emptied group's id could be reused and still be aimed at. On win32 `taskkill /t` is the tree and the leader's
 * `close` is all there is to see.</p>
 */
export function settleAfterClose(child: Closing, ops: CloseOps, closed: { done: boolean }, forget: () => void): void {
  const pid = child.pid;
  if (pid === undefined || ops.platform() === 'win32' || signalGroup(pid, 0, ops.tree.send) === 'gone') {
    closed.done = true;
    forget();

    return;
  }
  const watcher = setInterval(() => {
    if (signalGroup(pid, 0, ops.tree.send) === 'gone') {
      clearInterval(watcher);
      closed.done = true;
      forget();
    }
  }, GROUP_WATCH_MS);
  watcher.unref();
}
