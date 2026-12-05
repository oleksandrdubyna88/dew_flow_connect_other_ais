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
 *
 * <p><b>The second look.</b> When the copy takes longer than that wait, the first look is still inside the lag. So after the first look of a burst ONE
 * more runs {@link LOOK_AGAIN_MS} later. It starts no third: a chain would be a timer that never ends. A nudge while it waits starts the normal
 * look instead, and that look has its own second one.</p>
 */

/** How long after the first nudge the look runs. */
export const LOOK_AFTER_MS = 1000;

/** How long after the first look of a burst the one more look runs. */
export const LOOK_AGAIN_MS = 5000;

/** What the look needs: the look itself and a timer. Nothing here asks a person or calls ssh. */
export interface LookSeams {
  /** The change signal: the window reads the folder and `globalState` and draws again. */
  readonly look: () => void;
  readonly setTimer: (ms: number, run: () => void) => unknown;
  readonly clearTimer: (handle: unknown) => void;
}

/** The look of one window. */
export interface LookSoon {
  /** Something may have changed: arms the one timer when no first look waits; more nudges while it is armed do nothing. */
  readonly nudge: () => void;
  /** Clears the timer and what waits; a later nudge starts a burst again (the watch of a scenario is turned off and on). */
  readonly cancel: () => void;
  /** Clears the timer; a later nudge does nothing. */
  readonly dispose: () => void;
}

/** The names of the files of the hosts folder that carry a decision (the host half is the one place that names them). */
export interface RefusalsNames {
  /** The file of refusals, the grant and the Stop: one file. */
  readonly file: string;
  /** The prefix of a marker's name. */
  readonly markerPrefix: string;
  /** The prefix of a withdrawal file's name. */
  readonly withdrawnPrefix: string;
}

/**
 * Whether a change of the file `name` (a name, not a path) can be news for another window: the refusals file, a marker or a withdrawal file, and
 * nothing else. The lock is made and removed by every read that has a change waiting, and the beside-files of an atomic write
 * come and go with every write: both would wake every window again each second. An allow-list, so a new kind of
 * file in the folder is quiet until it is named here.
 */
export function touchesRefusals(name: string, names: RefusalsNames): boolean {
  return name === names.file || ((name.startsWith(names.markerPrefix) || name.startsWith(names.withdrawnPrefix)) && name.endsWith('.json'));
}

/**
 * The watch starts after the folder is made (F1, 3.6): the parent of the hosts folder, the extension's own storage folder, is made by nothing at activation, so a
 * watch of a folder that is not there may report nothing. A folder that cannot be made (a named root that is gone, a read-only disk) does not stop the watch:
 * it starts anyway, and the glob still covers a folder made later. What the maker threw is said through `said`, the host's own way of telling a person (this module has no `vscode`).
 */
export async function startAfterFolder(make: () => Promise<boolean>, start: () => void, said: (reason: unknown) => void): Promise<void> {
  try {
    await make();
  } catch (reason) {
    said(reason);
  }
  start();
}

/** One timer, one look, one more look: `nudge` arms the first, which arms the second when it fires; the next nudge starts a burst again. */
export function lookSoon(seams: LookSeams): LookSoon {
  let timer: unknown;
  let waiting: 'first' | 'again' | undefined;
  let disposed = false;
  const stop = (): void => {
    if (timer !== undefined) {
      seams.clearTimer(timer);
    }
    timer = undefined;
    waiting = undefined;
  };
  const arm = (kind: 'first' | 'again', ms: number, then: () => void): void => {
    waiting = kind;
    timer = seams.setTimer(ms, () => {
      timer = undefined;
      waiting = undefined;
      then();
    });
  };

  return {
    nudge: () => {
      if (waiting === 'first' || disposed) {
        return;
      }
      stop();
      arm('first', LOOK_AFTER_MS, () => {
        seams.look();
        if (!disposed) {
          arm('again', LOOK_AGAIN_MS, seams.look);
        }
      });
    },
    cancel: stop,
    dispose: () => {
      disposed = true;
      stop();
    },
  };
}
