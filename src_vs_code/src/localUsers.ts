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
  /** Whether the window still lives: after its end no run, write or drawing is begun (a write under way may finish). */
  readonly live: () => boolean;
  /** A record got a name: the view is built again from what was read already. */
  readonly changed: () => void;
}

/**
 * The OS user of the local sessions, read by itself (issue #1211): the editor revives the terminals of a distro after a restart, so nobody attaches, and the read after an attach (`keepLocalUser`) never happens.
 *
 * <p>Each local target with a saved record that has no user is asked ONCE in a window. A WSL, Linux or macOS window knows its own user, with no run. A Windows window runs `id -un` in the distro, only when WSL lists it as running. The list starts nothing; `id` would start a distro that is stopped in the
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

  /** Whether the window lives and a record of the target still lacks a user: it may have been removed, or an attach may have filled it. */
  private isWanted(id: string): boolean {
    return this.deps.live() && this.deps.records.list().some((one) => one.hostEntryId === id && this.isAsked(one));
  }

  private lookAgain(id: string, count: number): void {
    if (this.isWanted(id)) {
      void this.look(id, count).catch(() => undefined);
    }
  }

  private async ask(id: string): Promise<void> {
    if (!this.isWanted(id)) {
      return;
    }
    const user = await localUserOf(id, this.deps.here, this.deps.exec);
    if (user !== undefined && this.deps.live()) {
      await this.keep(id, user);
    }
  }

  /** An attach may have written a name meanwhile: only records without one get it. */
  private async keep(id: string, user: string): Promise<void> {
    if (await this.deps.records.learnMissingUser(id, user) && this.deps.live()) {
      this.deps.changed();
    }
  }
}
