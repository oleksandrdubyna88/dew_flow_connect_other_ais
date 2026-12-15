/** The timers a hold, a question or a deferred render lives on — the real ones in the host, a clock the test moves in a test. */
export interface Timers {
  set(run: () => void, ms: number): unknown;
  clear(timer: unknown): void;
}

/** The host's own timers. Unref'd: the host never ends because of a timer, and a process that only tests a slot must not be held for the length of a hold. */
export const REAL_TIMERS: Timers = {
  set: (run, ms) => setTimeout(run, ms).unref(),
  clear: (timer) => { clearTimeout(timer as NodeJS.Timeout); },
};
