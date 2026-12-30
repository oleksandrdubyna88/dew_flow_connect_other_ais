import type { Clock } from './credsMcpSession';
import { isLocalId } from './sessionLocalId';
import type { SavedRecord, SavedRecords } from './sessionRecords';
import { isRunning, localUserOf, openableHere, type LocalExec, type LocalHere } from './sessionsLocal';

/** How often in one window coai looks whether a distro runs, and how long it waits between: at the start of a window the editor revives its terminals, which starts the distro, while the rows are drawn already. */
export const LOOKS = 4;
export const LOOK_AGAIN_MS = 20_000;

export interface LocalUsersDeps {
  readonly here: LocalHere;
  readonly exec: LocalExec;
  readonly records: SavedRecords;
  readonly clock: Clock;
  /** Whether the window still lives: after its end nothing is started, written or drawn. */
  readonly live: () => boolean;
  /** A record got a name: the view is built again from what was read already. */
  readonly changed: () => void;
}

/**
 * The OS user of the local sessions, read by itself (issue #1211): the editor revives the terminals of a distro after a restart, so nobody attaches, and the read after an attach (`keepLocalUser`) never happens.
 *
 * <p>Each local target with a saved record that has no user is asked ONCE in a window, and only when WSL lists its distro as running. The list starts nothing; `id` would start a distro that is stopped in the
 * moment between the two runs, and WSL has no way to forbid that. A failure changes nothing and says nothing: an attach, a resume or the next window reads the name.</p>
 */
export class LocalUsers {
  private readonly begun = new Set<string>();

  public constructor(private readonly deps: LocalUsersDeps) {}

  /** The rows were drawn: begins with each target that has no name and was not begun with. Never waits for an answer. */
  public learnMissing(): void {
    for (const { hostEntryId } of this.deps.records.list().filter((one) => this.isAsked(one))) {
      if (!this.begun.has(hostEntryId)) {
        this.begun.add(hostEntryId);
        void this.look(hostEntryId, 1).catch(() => undefined);
      }
    }
  }

  private isAsked(one: SavedRecord): boolean {
    return one.user === undefined && isLocalId(one.hostEntryId) && openableHere(one.hostEntryId, this.deps.here);
  }

  private async look(id: string, count: number): Promise<void> {
    if (await isRunning(id, this.deps)) {
      await this.ask(id);
    } else if (count < LOOKS && this.deps.live()) {
      this.deps.clock.setTimeout(() => { this.lookAgain(id, count + 1); }, LOOK_AGAIN_MS);
    }
  }

  private lookAgain(id: string, count: number): void {
    if (this.deps.live()) {
      void this.look(id, count).catch(() => undefined);
    }
  }

  private async ask(id: string): Promise<void> {
    if (!this.deps.live()) {
      return;
    }
    const user = await localUserOf(id, this.deps.here, this.deps.exec);
    if (user !== undefined && this.deps.live()) {
      await this.keep(id, user);
    }
  }

  /** Writes the name into every record of the target that has none NOW: an attach may have written one meanwhile. */
  private async keep(id: string, user: string): Promise<void> {
    let written = false;
    for (const { sessionName } of this.deps.records.list().filter((one) => one.hostEntryId === id && one.user === undefined)) {
      written = await this.deps.records.learnUser(id, sessionName, user) || written;
    }
    if (written) {
      this.deps.changed();
    }
  }
}
