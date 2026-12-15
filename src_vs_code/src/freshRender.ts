import { RENDER_RETRIES, quietTogether, type PaintDecision, type WriteCount } from './writeCount';

/**
 * The loop of a render that never paints settings older than a write (`research/PLAN_typing_keeps_the_text.md`, point 4).
 *
 * <p>Each attempt waits for the queues, notes the count, reads, and decides (`paintDecision`): paint, or read again (the same render, at most
 * {@link RENDER_RETRIES} more times), or — when the retries are spent and a page that was painted before would be painted from old text — LATER:
 * nothing is painted and ONE timer asks for another render, so steady writes cost one deferred render at a time and the page never shows older
 * text than a queued write.</p>
 */

/** How long a deferred render waits: long enough for a burst of writes to end, short enough that the page is not stale for long. */
export const RENDER_LATER_MS = 1000;

export interface FreshSteps {
  /** What waits for each queue; the render goes on when a whole pass over them found nothing queued (`quietTogether`). */
  readonly waits: readonly (() => Promise<unknown>)[];
  /** One attempt: read, and paint what may be painted. Answers the decision it took. */
  readonly attempt: (noted: number, retriesLeft: number) => Promise<PaintDecision>;
}

/** The timers, so a test moves its own clock. */
export interface LaterTimers {
  readonly set: (run: () => void, ms: number) => unknown;
  readonly clear: (timer: unknown) => void;
}

const REAL_TIMERS: LaterTimers = {
  set: (run, ms) => {
    const timer = setTimeout(run, ms);
    timer.unref();

    return timer;
  },
  clear: (timer) => { clearTimeout(timer as NodeJS.Timeout); },
};

/** ONE shared timer that calls `run` once: asked again while one is pending, it is kept, not doubled. */
export class DeferredRender {
  private pending: unknown;
  private armed = false;

  constructor(
    private readonly run: () => void,
    private readonly ms = RENDER_LATER_MS,
    private readonly timers: LaterTimers = REAL_TIMERS,
  ) {}

  ask(): void {
    if (this.armed) {
      return;
    }
    this.armed = true;
    this.pending = this.timers.set(() => {
      this.armed = false;
      this.run();
    }, this.ms);
  }

  dispose(): void {
    if (this.armed) {
      this.timers.clear(this.pending);
      this.armed = false;
    }
  }
}

/** Attempts until one paints, or the retries are spent; a render that must wait asks the deferred render and answers `later`. */
export async function renderFresh(count: WriteCount, steps: FreshSteps, later: Pick<DeferredRender, 'ask'>, retries = RENDER_RETRIES): Promise<PaintDecision> {
  let outcome: PaintDecision = 'again';
  for (let left = retries; outcome === 'again'; left -= 1) {
    outcome = await steps.attempt(await quietTogether(count, steps.waits), left);
  }
  if (outcome === 'later') {
    later.ask();
  }

  return outcome;
}
