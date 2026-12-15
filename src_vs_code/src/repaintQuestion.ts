import { ANSWER_WAIT_MS, BUSY_RETRY_MS, UNANSWERED_RETRY_MS } from './typingHold';

/**
 * The question the host asks a page before it paints under a text control somebody has typed in: "may I repaint?" — and the
 * waiting, asking again and giving up that go with it (`research/PLAN_typing_keeps_the_text.md`, point 3).
 *
 * <p>Pure, no `vscode`: the timers are handed in, so a test moves them. The page has the last word because only the page
 * knows whether a key is down right now — the host hears of typing at most twice a second.</p>
 *
 * <ul>
 *   <li><b>Busy</b> — a key is younger than the quiet time, or an input method's composition is open: ask again soon.</li>
 *   <li><b>Clear</b> — nothing is being typed and the page has saved what it had: the host may paint.</li>
 *   <li><b>No answer within a second</b> — and the view is visible: the page is only slow, and a slow page is not a page that
 *       may be painted over. Keep the document and ask again, after longer each time up to a bound.</li>
 *   <li><b>No answer</b> and the view is hidden: its document is not running, so there is nothing to ask. The host paints.</li>
 * </ul>
 *
 * <p>Every question has a number, and only the answer to the one asked last counts: a late answer to an older question says
 * nothing about the page now.</p>
 */

/** The timers a question lives on — the real ones in the host, a clock the test moves in a test. */
export interface QuestionTimers {
  set(run: () => void, ms: number): unknown;
  clear(timer: unknown): void;
}

/** What a question needs from the view it is about. */
export interface QuestionHost {
  /** Puts question number `n` to the page. */
  ask(n: number): void;
  /** The page may be painted. */
  clear(): void;
  /** Whether the document is on screen. A hidden one is not running its script and cannot answer. */
  visible(): boolean;
}

/** The host's own timers. */
export const REAL_TIMERS: QuestionTimers = {
  // Unref'd: the host never ends because of a timer, and a process that only tests a slot must not be held for the length of a hold.
  set: (run, ms) => setTimeout(run, ms).unref(),
  clear: (timer) => { clearTimeout(timer as NodeJS.Timeout); },
};

export class RepaintQuestion {
  private number = 0;

  /** The question in flight: its number, and the timer that gives up waiting for its answer. */
  private pending: { readonly n: number; readonly timer: unknown } | undefined;

  /** The timer of the wait before the next question. */
  private retry: unknown;

  /** How many questions in a row went unanswered — where on the back-off ladder the next wait is. */
  private misses = 0;

  constructor(private readonly timers: QuestionTimers, private readonly host: QuestionHost) {}

  /** Asks, unless a question is already in flight or the next one is being waited for. */
  start(): void {
    if (this.pending === undefined && this.retry === undefined) {
      this.ask();
    }
  }

  /** The page's answer to question `n`. One that is not the question in flight is ignored. */
  answered(n: number, busy: boolean): void {
    const asked = this.pending;
    if (asked?.n !== n) {
      return;
    }
    this.timers.clear(asked.timer);
    this.pending = undefined;
    if (busy) {
      this.later(BUSY_RETRY_MS);

      return;
    }
    this.misses = 0;
    this.host.clear();
  }

  /** Nothing is wanted any more — the page was painted, replaced or left. */
  cancel(): void {
    if (this.pending !== undefined) {
      this.timers.clear(this.pending.timer);
    }
    if (this.retry !== undefined) {
      this.timers.clear(this.retry);
    }
    this.pending = undefined;
    this.retry = undefined;
    this.misses = 0;
  }

  private ask(): void {
    this.number += 1;
    const n = this.number;
    this.pending = { n, timer: this.timers.set(() => { this.unanswered(n); }, ANSWER_WAIT_MS) };
    this.host.ask(n);
  }

  private unanswered(n: number): void {
    if (this.pending?.n !== n) {
      return;
    }
    this.pending = undefined;
    if (!this.host.visible()) {
      this.host.clear();

      return;
    }
    this.later(this.backOff());
    this.misses += 1;
  }

  /** How long to wait before asking a page that did not answer again: longer each time, up to the end of the ladder. */
  private backOff(): number {
    return UNANSWERED_RETRY_MS[Math.min(this.misses, UNANSWERED_RETRY_MS.length - 1)] ?? ANSWER_WAIT_MS;
  }

  private later(ms: number): void {
    this.retry = this.timers.set(() => {
      this.retry = undefined;
      this.ask();
    }, ms);
  }
}
