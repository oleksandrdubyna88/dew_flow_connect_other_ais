import { backupBlockShowing } from './backupProbe';
import { consultantTabShowing } from './consultantHealthWatcher';

/**
 * What the Settings page reads only while one of its places is showing: the consultants' health and the Backup block.
 * Each is started and paused by a RENDER, so a move that changes what is read has to ask for one — and a move that does
 * not must not, because a render runs CLI and network probes.
 *
 * <p>Both are asked here, and nowhere else, since the Backup block was once left out of the condition that knew only
 * the health: Setup › MCP server then showed no Backup block until something else repainted the page.</p>
 */
export function placeMoveNeedsRender(before: string, shown: string): boolean {
  return PROBES.some((showing) => showing(true, before) !== showing(true, shown));
}

const PROBES: readonly ((settingsVisible: boolean, heldTab: string) => boolean)[] = [consultantTabShowing, backupBlockShowing];
