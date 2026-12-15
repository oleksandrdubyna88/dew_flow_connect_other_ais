/**
 * The Settings host's side of the pages that live in its tabs (research/PLAN_settings_tabs.md, D3 and D4): what a tab posts goes to the lazy `pages` module, what the module answers goes back to the tab in
 * an envelope, and the Plans host is told whether its tab is the shown one. One of these belongs to one Settings panel and ends with it.
 *
 * <p>Pure: the editor's pieces arrive through {@link EmbeddedPorts}, so a test runs every branch — a panel that closes while the module loads, a module that fails to load — with a fake of each.</p>
 */

/** What the pages module gives the Settings host. `shell/lazy.ts` declares the same shape for the loader (the shell may import nothing of `src`, nor `src` anything of the shell), and the two are checked against each other where the module is loaded (`panelProvider.ts`). */
export interface EmbeddedDoor {
  /** Takes what a page posted: the page id and the raw message; the answer goes through `send`. A handler's own failure is answered to the page; this rejects only for a defect. */
  readonly hear: (page: unknown, raw: unknown, send: (message: Readonly<Record<string, unknown>>) => void) => Promise<void>;
  /** Which page is the shown tab of a visible Settings panel — its id — or `undefined` when none is. */
  readonly shown: (activePage: string | undefined) => void;
}

export interface EmbeddedPorts {
  /** Loads the pages module through the shell's loader, once; rejects when it cannot be loaded. */
  readonly load: () => Promise<EmbeddedDoor>;
  /** Posts to the Settings panel's webview. */
  readonly post: (message: Readonly<Record<string, unknown>>) => void;
  /** The id of the page whose tab is the shown tab of a visible Settings panel, or `undefined`. */
  readonly active: () => string | undefined;
  readonly log: (message: string, error: unknown) => void;
}

/** What a tab is told when the pages module could not be loaded for it; the detail is in the log. */
export const NOT_LOADED = 'the extension could not load the code that serves this tab';

export class EmbeddedPages {
  private door: EmbeddedDoor | undefined;
  private loading: Promise<EmbeddedDoor> | undefined;
  private disposed = false;

  constructor(private readonly ports: EmbeddedPorts) {}

  /**
   * The module loads once, on the first message of a tab. At the moment it loads the Plans host is told whether its tab is shown NOW — the visibility events that came before the load reached nobody — unless
   * the panel is gone by then. A load that fails is forgotten, so the next message (a Retry) tries again.
   */
  private loaded(): Promise<EmbeddedDoor> {
    this.loading ??= this.ports.load().then(
      (door) => {
        this.door = door;
        if (!this.disposed) {
          door.shown(this.ports.active());
        }

        return door;
      },
      (error: unknown) => {
        this.loading = undefined;
        throw error;
      },
    );

    return this.loading;
  }

  /** A tab's page posted `raw`. */
  async hear(page: unknown, raw: unknown): Promise<void> {
    if (this.disposed || typeof page !== 'string') {
      return;
    }
    const door = await this.doorFor(page);
    if (door !== undefined) {
      await door.hear(page, raw, (message) => { this.send({ type: 'embedded', page, message }); });
    }
  }

  /** The door once the module is loaded, or nothing: the panel closed while it loaded, or it could not be loaded (the tab is told, and the next message tries again). */
  private async doorFor(page: string): Promise<EmbeddedDoor | undefined> {
    try {
      const door = await this.loaded();

      return this.disposed ? undefined : door;
    } catch (error) {
      this.ports.log(`the pages module could not be loaded for the ${page.slice(0, 40)} tab`, error);
      this.send({ type: 'embedded', page, failed: true, text: NOT_LOADED });

      return undefined;
    }
  }

  /** Posts to the Settings panel unless it is gone. */
  private send(message: Readonly<Record<string, unknown>>): void {
    if (!this.disposed) {
      this.ports.post(message);
    }
  }

  /** Whether the Plans tab is shown may have changed (the panel's visibility, a tab pressed or told). Never loads the module. */
  changed(): void {
    if (this.door !== undefined && !this.disposed) {
      this.door.shown(this.ports.active());
    }
  }

  /** The Settings panel is gone: nothing is posted to it any more, and the Plans host is told its tab is not shown. */
  dispose(): void {
    this.disposed = true;
    this.door?.shown(undefined);
  }
}
