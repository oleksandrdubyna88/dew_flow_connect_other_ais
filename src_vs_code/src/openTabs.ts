import type { Clock } from './credsMcpSession';
import { isEntryId, isSessionNameOfRecord, type RecordMemento } from './sessionRecords';

/**
 * The SSH sessions that are open in a tab of THIS window (issue #1221), kept in the editor's `workspaceState`, so that they can be attached again after a reload or a restart: creds opens a session terminal as a
 * transient one, on purpose, and the editor never revives it. Only the id of the host entry and the name of the session are kept: never a command, an environment or anything that creds holds.
 *
 * <p>The record is right WITHOUT a write at the end of the window: a session is added when its tab opens and removed when the person ends it, so a window that is killed leaves the tabs it had. A close that comes from
 * the window's shutdown is never told to this class (`sessionsReconnector.ts`). A process that ended by itself with an odd code is removed only after {@link GRACE_MS}: a restart of the PC may end ssh before the
 * editor says that it shuts down, and then the window does not live that long.</p>
 *
 * <p>A local session (this PC, a WSL distro) is never in it: the editor revives those terminals itself.</p>
 */

/** A session that is open in a tab of this window. */
export interface OpenTab {
  readonly hostEntryId: string;
  readonly sessionName: string;
}

/** How long the window must live after a process ended with an odd code for its session to be forgotten. */
export const GRACE_MS = 10_000;

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null;

const textOf = (value: unknown): string => (typeof value === 'string' ? value : '');

/** The tab of a raw stored value, or `undefined` when a class fails; a local id has a `:`, which no creds id has. */
function tabOf(value: unknown): OpenTab | undefined {
  const raw = isObject(value) ? value : {};
  const tab = { hostEntryId: textOf(raw.hostEntryId), sessionName: textOf(raw.sessionName) };

  return isEntryId(tab.hostEntryId) && isSessionNameOfRecord(tab.sessionName) ? tab : undefined;
}

/** One text for one session on one host. */
export const tabKey = (tab: OpenTab): string => `${tab.hostEntryId}/${tab.sessionName}`;

export class OpenTabs {
  private readonly leaving = new Map<string, unknown>();

  public constructor(private readonly store: RecordMemento, private readonly key: string, private readonly clock: Clock) {}

  public list(): readonly OpenTab[] {
    const raw = this.store.get<unknown>(this.key);

    return Array.isArray(raw) ? raw.flatMap((one) => tabOf(one) ?? []) : [];
  }

  public has(tab: OpenTab): boolean {
    return this.list().some((one) => tabKey(one) === tabKey(tab));
  }

  /** The tab opened (or opened again): it is kept, and a removal that waited is called off. */
  public opened(tab: OpenTab): void {
    this.stay(tab);
    if (tabOf(tab) !== undefined && !this.has(tab)) {
      this.write([...this.list(), { hostEntryId: tab.hostEntryId, sessionName: tab.sessionName }]);
    }
  }

  /** The person closed, detached, ended or declined it: it does not come back. */
  public forget(tab: OpenTab): void {
    this.stay(tab);
    if (this.has(tab)) {
      this.write(this.list().filter((one) => tabKey(one) !== tabKey(tab)));
    }
  }

  /** Its process ended by itself with an odd code: forgotten when the window still lives after {@link GRACE_MS}. */
  public forgetSoon(tab: OpenTab): void {
    this.stay(tab);
    this.leaving.set(tabKey(tab), this.clock.setTimeout(() => { this.forget(tab); }, GRACE_MS));
  }

  /** The window ends: what waits to be forgotten stays, which is the point of the wait. */
  public dispose(): void {
    this.leaving.forEach((timer) => { this.clock.clearTimeout(timer); });
    this.leaving.clear();
  }

  private stay(tab: OpenTab): void {
    this.clock.clearTimeout(this.leaving.get(tabKey(tab)));
    this.leaving.delete(tabKey(tab));
  }

  private write(tabs: readonly OpenTab[]): void {
    // The editor's memento holds the new value at once and writes it by itself; a write that fails leaves the list of before, and the worst of it is one tab too many or too few at the next start.
    void Promise.resolve(this.store.update(this.key, tabs)).catch(() => undefined);
  }
}
