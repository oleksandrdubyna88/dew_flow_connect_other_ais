/**
 * The ids of the LOCAL targets of the saved sessions (issue #1167): a WSL distro of this PC, or this machine itself. A saved record keeps one of them where a creds session keeps its host entry id, so
 * the record, the tree, the lane and the commands stay one shape for both. No imports, so the record, the tree and the local port may all read it.
 *
 * <ul>
 *   <li><code>wsl:&lt;machine&gt;:&lt;distro&gt;</code>: the distro of the PC `machine`. A Windows window opens it through `wsl.exe -d`; a WSL window of that distro opens it as its own machine.</li>
 *   <li><code>this:&lt;machine&gt;:&lt;host&gt;</code>: a Linux or macOS machine that is not WSL, as a window that runs on it sees it.</li>
 * </ul>
 *
 * <p>`machine` is 8 hex digits of a hash of the editor's machine id (the same in a Windows window and in a WSL window of that PC), and `host` 8 hex digits of a hash of the full host name; neither
 * is shown. A `:` is never in a creds entry id (`ENTRY_ID` of `sessionRecords.ts`), so a local id is never taken for a creds entry, never reaches creds, and an older coai skips such a record without
 * deleting it.</p>
 */

/** A distro's name as `wsl.exe --list` prints it, by its class (the class of `remotePlaces.ts`). */
export const LOCAL_DISTRO_CLASS = /^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$/u;

/** 8 hex digits of a hash. */
const DIGEST = '[0-9a-f]{8}';

const WSL_ID = new RegExp(`^wsl:(${DIGEST}):([A-Za-z0-9][A-Za-z0-9._-]{0,63})$`, 'u');
const THIS_ID = new RegExp(`^this:(${DIGEST}):(${DIGEST})$`, 'u');

/** A local target, as its id says it. */
export type LocalTarget =
  | { readonly kind: 'wsl'; readonly machine: string; readonly distro: string }
  | { readonly kind: 'this'; readonly machine: string; readonly host: string };

/** The target of a local id, or `undefined` for any other text (a creds entry id included). */
export function parseLocalId(id: string): LocalTarget | undefined {
  const wsl = WSL_ID.exec(id);
  if (wsl !== null) {
    return { kind: 'wsl', machine: wsl[1], distro: wsl[2] };
  }
  const own = THIS_ID.exec(id);

  return own === null ? undefined : { kind: 'this', machine: own[1], host: own[2] };
}

export const isLocalId = (id: string): boolean => parseLocalId(id) !== undefined;

/** The id of a local target. Nothing is checked here: a caller reads it back with {@link parseLocalId}. */
export const localIdOf = (target: LocalTarget): string => (target.kind === 'wsl' ? `wsl:${target.machine}:${target.distro}` : `this:${target.machine}:${target.host}`);
