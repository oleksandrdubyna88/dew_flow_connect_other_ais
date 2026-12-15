/**
 * The typed fields still settling in one queue (`settledWrites.ts`): each field's newest command, its timer, and everyone waiting on it.
 *
 * <p>Every keystroke a field's newest command replaced is waited on too, because every one of them is carried by the write that finally lands.</p>
 */

interface Settling<C> {
  readonly command: C;
  readonly timer: unknown;
  readonly waiting: readonly (() => void)[];
}

/** The timers, so a test can drive the ones it created. */
export interface SettleTimers {
  readonly settleMs: number;
  readonly setTimer: (run: () => void, ms: number) => unknown;
  readonly clearTimer: (timer: unknown) => void;
}

export class SettlingFields<C> {
  private readonly fields = new Map<string, Settling<C>>();

  /**
   * @param land stores a settled field's command and tells everyone who waited on it
   */
  constructor(
    private readonly timers: SettleTimers,
    private readonly land: (command: C, waiting: readonly (() => void)[]) => void,
  ) {}

  /** A keystroke of `field`: the timer starts again, and the answer comes when the write that carries it has landed. */
  settle(field: string, command: C): Promise<void> {
    const before = this.fields.get(field);
    this.timers.clearTimer(before?.timer);

    return new Promise<void>((told) => {
      const waiting = [...(before?.waiting ?? []), told];
      this.fields.set(field, {
        command,
        waiting,
        timer: this.timers.setTimer(() => {
          this.fields.delete(field);
          this.land(command, waiting);
        }, this.timers.settleMs),
      });
    });
  }

  /** Everything still settling, stored now rather than when its timer would have fired. */
  drain(): void {
    const pending = [...this.fields.values()];
    this.fields.clear();
    for (const { command, timer, waiting } of pending) {
      this.timers.clearTimer(timer);
      this.land(command, waiting);
    }
  }
}
