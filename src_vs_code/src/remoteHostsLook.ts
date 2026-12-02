/**
 * The look of a window at the hosts folder (F1 of `todo/PLAN_accounts_tab_follow_ups_after_r12.md`). Pure over its seams: no `vscode` import, so a
 * unit test drives it with a fake timer.
 *
 * <p>Another window's write to the folder (a Stop, a Start, a withdrawal, an Allow, a refusal) fires no event in this window, and nothing watched the
 * folder: the tab of this window drew its page only on its own events. `nudge` is what a watch of the folder and the focus of the window call; after
 * {@link LOOK_AFTER_MS} the one `look` runs — the same change signal that a write of THIS window gives.</p>
 *
 * <p><b>Why a wait, and why one timer.</b> A Stop, a Start and an Allow write the file first and the copy in `globalState` after it, and another window
 * gets a new `globalState` value a little later. A look inside that lag reads a new file with an old copy: it can show "stopped" after a Start, or carry
 * a lifted refusal back into the file. So the look waits twice the quiet time of the real-editor scenarios; the nudges of that time (a burst of file
 * events, a focus) are one look. A read that finds nothing to save writes nothing, so two windows cannot wake each other for ever.</p>
 */

/** How long after the first nudge the look runs. */
export const LOOK_AFTER_MS = 1000;

/** What the look needs: the look itself and a timer. Nothing here asks a person or calls ssh. */
export interface LookSeams {
  /** The change signal: the window reads the folder and `globalState` and draws again. */
  readonly look: () => void;
  readonly setTimer: (ms: number, run: () => void) => unknown;
  readonly clearTimer: (handle: unknown) => void;
}

/** The look of one window. */
export interface LookSoon {
  /** Something may have changed: arms the one timer when none is armed; more nudges while it is armed do nothing. */
  readonly nudge: () => void;
  /** Clears the timer; a later nudge does nothing. */
  readonly dispose: () => void;
}

/** One timer, one look: `nudge` arms it, the look runs once when it fires, and the next nudge arms it again. */
export function lookSoon(seams: LookSeams): LookSoon {
  let timer: unknown;
  let armed = false;
  let disposed = false;

  return {
    nudge: () => {
      if (armed || disposed) {
        return;
      }
      armed = true;
      timer = seams.setTimer(LOOK_AFTER_MS, () => {
        armed = false;
        timer = undefined;
        seams.look();
      });
    },
    dispose: () => {
      disposed = true;
      if (timer !== undefined) {
        seams.clearTimer(timer);
      }
      timer = undefined;
      armed = false;
    },
  };
}
