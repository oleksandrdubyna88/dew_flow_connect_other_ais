import type { PanelFocus } from './focusSpot';
import { withholdsRepaint } from './panelView';
import { RepaintQuestion, REAL_TIMERS, type QuestionTimers } from './repaintQuestion';
import { TYPING_QUIET_MS } from './typingHold';
import { isDisposedRejection, ViewHandle } from './viewHandle';

/**
 * One webview the panel paints — the sidebar today, the Settings tab beside it — and the three things
 * that belong to IT rather than to the panel: which view is held, what was last painted into it, and
 * whether somebody is typing in it.
 *
 * <p>These were single fields on `PanelProvider` while there was one webview, and two defects lived in
 * them (`research/PLAN_settings_page.md`):</p>
 * <ul>
 *   <li><b>F2</b> — the painted key survived a new view. VS Code re-creates a view it disposed on hide,
 *       and a view resolved again with an unchanged state matched the old key, skipped the html write
 *       and was posted live regions into an empty document. {@link attach} forgets what was painted.</li>
 *   <li><b>F3</b> — a late disposal of a REPLACED view cleared the LIVE view's edit hold, because only
 *       the handle release was ownership-checked. {@link detach} forgets the hold only for the view it
 *       actually holds.</li>
 * </ul>
 *
 * <p>And a third, added with the typing hold (`research/PLAN_typing_keeps_the_text.md`): the hold follows the TYPING and not only the focus, and
 * before a paint lands under a text control somebody has typed in, the page is asked whether it may (`repaintQuestion.ts`). A
 * repaint replaces every field of the document, so the one thing that can still be lost is what is pressed during the few
 * milliseconds of the swap itself, after two quiet seconds and a page that answered clear — a residual, not a guarantee.</p>
 *
 * <p>No `vscode` import, like `viewHandle.ts`, so every rule here is run by a test.</p>
 */

export interface SurfaceWebview {
  html: string;
  postMessage(message: unknown): Thenable<boolean>;
}

export interface SurfaceView {
  readonly webview: SurfaceWebview;
  /** Whether the document is on screen; a view that does not say is taken to be. */
  readonly visible?: boolean;
}

/** What a slot may be given beyond its clock: the timers its question runs on, and what to do when the page says it may be painted. */
export interface SlotOptions {
  readonly timers?: QuestionTimers;
  /** The page may be painted: render again, which flushes what is settling, reads the settings afresh and paints. */
  readonly onCleared?: () => void;
}

/** Where the caret was beyond its place in the text: a selection's direction and a text area's scroll. */
interface CaretPlace {
  readonly direction?: string | undefined;
  readonly scroll?: number | undefined;
}

const NO_PLACE: CaretPlace = {};

/** What a paint did — so the caller knows whether the live regions still have to be posted. */
export type PaintStep = 'painted' | 'patch' | 'gone';

export class SurfaceSlot<V extends SurfaceView = SurfaceView> {
  private readonly handle = new ViewHandle<V>();

  private painted = '';

  /** When focus was gained (0 = nobody is editing), which control, and where the caret was. */
  private since = 0;

  private editingId = '';

  private caret: readonly [number, number] = [0, 0];

  private place: CaretPlace = NO_PLACE;

  /** When the page last reported typing in this focus (0 = none): the second clock of the hold. */
  private lastKey = 0;

  /** The page said it may be painted, and nothing has been typed since. Spent by the paint it allows. */
  private cleared = false;

  /** The typed controls whose write was refused, by name: their text is kept until focus leaves or a write of theirs lands. */
  private refusedKeys: ReadonlySet<string> = new Set();

  private readonly question: RepaintQuestion;

  private readonly timers: QuestionTimers;

  /** The timer that asks the page once the typing that held a paint back has been quiet long enough. */
  private quiet: unknown;

  constructor(private readonly now: () => number = Date.now, options: SlotOptions = {}) {
    this.timers = options.timers ?? REAL_TIMERS;
    this.question = new RepaintQuestion(this.timers, {
      ask: (n) => { this.post({ type: 'mayRepaint', n }); },
      clear: () => {
        this.cleared = true;
        options.onCleared?.();
      },
      visible: () => this.handle.view?.visible !== false,
    });
  }

  get view(): V | undefined {
    return this.handle.view;
  }

  /** A new document: nothing in it is painted yet, and nothing in it is focused. */
  attach(view: V): void {
    this.handle.hold(view);
    this.painted = '';
    this.forgetEditing();
  }

  /** Only the view this slot holds is let go of; a late callback from a replaced one changes nothing. */
  detach(view: V): void {
    if (this.handle.view !== view) {
      return;
    }
    this.handle.release(view);
    this.forgetEditing();
  }

  /**
   * The page reported focus in or out of a control.
   *
   * <p>Only the FIRST focus starts the hold's clock: tabbing from one control to the next must not renew
   * it, because a cap a focus change renews is a cap with no bound. The id and the caret are refreshed
   * every time — the paint that eventually lands must find the control the person is in NOW.</p>
   *
   * @returns true when editing ENDED, which is when the withheld paint may land
   */
  edited(editing: boolean, id: string, start: number, end: number, place: CaretPlace = NO_PLACE): boolean {
    if (!editing) {
      this.forgetEditing();

      return true;
    }
    if (this.since === 0) {
      this.since = this.now();
    }
    this.editingId = id;
    this.caret = [start, end];
    this.place = place;

    return false;
  }

  /**
   * The page reported typing: the focus is refreshed as `edited` does, and the last key is now.
   *
   * <p>A paint the page had cleared is no longer cleared: somebody pressed a key after it said so, which is exactly the case
   * the answer cannot cover (a key during the awaited flush).</p>
   */
  typed(id: string, start: number, end: number, place: CaretPlace = NO_PLACE): void {
    this.edited(true, id, start, end, place);
    this.lastKey = this.now();
    this.cleared = false;
  }

  /** The page's answer to question `n` — whether it may be painted. A stale number changes nothing. */
  answered(n: number, busy: boolean): void {
    this.question.answered(n, busy);
  }

  /** A typed write of this control was refused: its text is the person's, so no paint lands over it until focus leaves or a write of it is stored. */
  refused(control: string): void {
    if (this.since > 0) {
      this.refusedKeys = new Set([...this.refusedKeys, control]);
    }
  }

  /** A write of this control was stored: the refusal, if there was one, no longer holds. */
  stored(control: string): void {
    this.refusedKeys = new Set([...this.refusedKeys].filter((one) => one !== control));
  }

  /** Where to put the caret back after a paint, or nothing when nobody is editing here. */
  focus(): PanelFocus | undefined {
    return this.since > 0 ? { id: this.editingId, start: this.caret[0], end: this.caret[1], ...this.place } : undefined;
  }

  /** The next paint writes html even if nothing drawn changed — a refused write snapping back. */
  forceRepaint(): void {
    this.painted = '';
  }

  /**
   * Paints when what is drawn changed and nobody is typing here; otherwise says to patch.
   *
   * <p>The key is recorded only AFTER the write succeeded. Recorded first, a disposal between the two
   * left this slot claiming a paint it never made, and the view VS Code creates next would match the key
   * and receive live regions into an empty document. Only the disposal is swallowed.</p>
   *
   * @param html built only when a paint is due — the key is cheap, the page is not
   */
  paint(key: string, html: () => string): PaintStep {
    const view = this.handle.view;
    if (view === undefined) {
      return 'gone';
    }
    if (!this.due(key)) {
      return 'patch';
    }
    if (!written(view, html)) {
      return 'gone';
    }
    this.painted = key;
    this.cleared = false;
    this.cancelAsking();

    return 'painted';
  }

  /** What is drawn changed, nobody is typing here and the page may be painted over. */
  private due(key: string): boolean {
    return key !== this.painted && this.mayPaint();
  }

  /** Nobody is typing on this page (the hold ran out), and the page — asked when somebody has — says it may be painted. */
  private mayPaint(): boolean {
    if (this.holds()) {
      this.askWhenQuiet();

      return false;
    }
    if (!this.asksFirst() || this.cleared) {
      return true;
    }
    this.question.start();

    return false;
  }

  /**
   * A paint was held back by typing: ask the page when the typing has been quiet, so that what was drawn differently in the meantime
   * (an edit from another window, say) appears at the latest after the person stops — without waiting for some other render to come.
   */
  private askWhenQuiet(): void {
    const left = TYPING_QUIET_MS - (this.now() - this.lastKey);
    if (this.quiet !== undefined || this.lastKey === 0 || left <= 0) {
      return;
    }
    this.quiet = this.timers.set(() => {
      this.quiet = undefined;
      this.question.start();
    }, left);
  }

  /** The focus clock, the typing clock, or a refused write's kept text holds the paint. */
  private holds(): boolean {
    return (this.since > 0 && this.refusedKeys.size > 0) || withholdsRepaint(this.since, this.now(), this.lastKey);
  }

  /** Somebody typed in this focus and the document is on screen: the page has the last word. */
  private asksFirst(): boolean {
    return this.since > 0 && this.lastKey > 0 && this.handle.view?.visible !== false;
  }

  /** A message to the held view, if any — a disposal is expected and dropped, anything else is said. */
  post(message: unknown, failure = 'the panel could not be updated'): void {
    this.handle.view?.webview.postMessage(message).then(undefined, (error: unknown) => {
      if (!isDisposedRejection(error)) {
        console.error(`ConnectOtherAIs: ${failure}`, error);
      }
    });
  }

  private forgetEditing(): void {
    this.since = 0;
    this.editingId = '';
    this.caret = [0, 0];
    this.place = NO_PLACE;
    this.lastKey = 0;
    this.cleared = false;
    this.refusedKeys = new Set();
    this.cancelAsking();
  }

  /** Nothing is wanted of the page any more: the question, the wait for the next one and the wait for the quiet. */
  private cancelAsking(): void {
    if (this.quiet !== undefined) {
      this.timers.clear(this.quiet);
      this.quiet = undefined;
    }
    this.question.cancel();
  }
}

/** The html written, or false when the view was disposed under the write — anything else is thrown. */
function written(view: SurfaceView, html: () => string): boolean {
  try {
    view.webview.html = html();

    return true;
  } catch (error) {
    if (!isDisposedRejection(error)) {
      throw error;
    }

    return false;
  }
}

/** Whether ANY of the slots holds a view — what a probe asks before spending anything on a page. */
export function anyHeld(slots: readonly SurfaceSlot[]): boolean {
  return slots.some((slot) => slot.view !== undefined);
}

/**
 * Paints every slot that holds a view, and posts the live regions to the ones that only need a patch.
 *
 * <p>A slot with no view is skipped BEFORE its page is asked for: the paint key is the page's markup, and
 * building it for a Settings tab nobody opened — on every five-second tick, in every window — was cost with
 * nothing to show for it (code round, codex, and our own bug review).</p>
 */
export function paintEach(
  slots: readonly SurfaceSlot[],
  pageFor: (slot: SurfaceSlot) => { key: string; html: () => string },
  live: unknown,
): void {
  for (const slot of slots) {
    if (slot.view === undefined) {
      continue;
    }
    const page = pageFor(slot);
    if (slot.paint(page.key, page.html) === 'patch') {
      slot.post(live);
    }
  }
}
