import type { PanelFocus } from './focusSpot';
import { holdRemaining } from './panelView';
import { RepaintQuestion } from './repaintQuestion';
import { REAL_TIMERS, type Timers } from './unrefTimers';
import { TYPING_REPORT_MS } from './typingHold';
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
  readonly timers?: Timers;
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
  /** Set by the first paint into the document held, cleared by a new document; a forced repaint does not clear it. */
  private documentPainted = false;

  /** When focus was gained (0 = nobody is editing), which control, and where the caret was. */
  private since = 0;

  private editingId = '';

  private caret: readonly [number, number] = [0, 0];

  private place: CaretPlace = NO_PLACE;

  /** When the page last reported typing in this focus (0 = none): the second clock of the hold. */
  private lastKey = 0;

  /** The page said it may be painted, while nothing held, and nothing has been typed since. Spent by the paint it allows. */
  private cleared = false;

  /** A paint was refused and has still to come: what the ONE timer is for. */
  private wanted = false;

  /** The typed controls whose write was refused, by name: their text is kept until focus leaves or a write of theirs lands. */
  private refusedKeys: ReadonlySet<string> = new Set();

  private readonly question: RepaintQuestion;

  private readonly timers: Timers;

  /** The one timer: it looks again when the hold of a refused paint runs out. */
  private armed: unknown;

  private readonly onCleared: (() => void) | undefined;

  constructor(private readonly now: () => number = Date.now, options: SlotOptions = {}) {
    this.timers = options.timers ?? REAL_TIMERS;
    this.onCleared = options.onCleared;
    this.question = new RepaintQuestion(this.timers, {
      ask: (n) => { this.post({ type: 'mayRepaint', n }); },
      clear: () => {
        // Cleared only while nothing holds: a page that said so before a hold began, or while one lasts, is asked again when it ends.
        if (this.holdsNow()) {
          this.settle();

          return;
        }
        this.cleared = true;
        this.onCleared?.();
      },
      visible: () => this.handle.view?.visible !== false,
    });
  }

  get view(): V | undefined {
    return this.handle.view;
  }

  /** Whether the document held now was painted at least once: somebody may have typed in it. A new document has not been. */
  hasPainted(): boolean {
    return this.view !== undefined && this.documentPainted;
  }

  /** A new document: nothing in it is painted yet, and nothing in it is focused. */
  attach(view: V): void {
    this.handle.hold(view);
    this.painted = '';
    this.documentPainted = false;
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
      this.cleared = false;
    }
    this.editingId = id;
    this.caret = [start, end];
    this.place = place;

    return false;
  }

  /**
   * The page reported typing: the focus is refreshed as `edited` does, and the last key is now.
   *
   * <p>Whatever was asked of the page is taken back: a question in flight, a clearance already given, and the timer that was to look
   * again at the old end of the hold. Somebody pressed a key after the page said it was clear, which is exactly the case the answer
   * cannot cover (a key during the awaited flush) — and a late "clear" to the old question is ignored by its number. A paint that is
   * still wanted is looked at again at the NEW end of the hold.</p>
   */
  typed(id: string, start: number, end: number, place: CaretPlace = NO_PLACE): void {
    this.edited(true, id, start, end, place);
    this.lastKey = this.now();
    this.cleared = false;
    this.cancelAsking();
    this.settleIfWanted();
  }

  /** The page's answer to question `n` — whether it may be painted. A stale number changes nothing. */
  answered(n: number, busy: boolean): void {
    this.question.answered(n, busy);
  }

  /** A typed write of this control was refused: its text is the person's, so no paint lands over it until focus leaves or a write of it is stored. */
  refused(control: string): void {
    if (this.since > 0) {
      this.refusedKeys = new Set([...this.refusedKeys, control]);
      this.cleared = false;
      this.cancelAsking();
    }
  }

  /** A write of this control was stored: the refusal, if there was one, no longer holds — and a paint that waited for it comes. */
  stored(control: string): void {
    this.refusedKeys = new Set([...this.refusedKeys].filter((one) => one !== control));
    this.settleIfWanted();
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
    this.documentPainted = true;
    this.cleared = false;
    this.wanted = false;
    this.cancelAsking();

    return 'painted';
  }

  /** Is a paint of this page called for, and may it land now? Nothing changed: nothing is wanted. */
  private due(key: string): boolean {
    if (key === this.painted) {
      // The page is what is drawn: nothing is wanted, so no question, no timer and no clearance is left over for a later paint.
      this.wanted = false;
      this.cleared = false;
      this.cancelAsking();

      return false;
    }

    return this.mayPaint();
  }

  /**
   * A paint of a changed page is asked for: may it land now? If not it is WANTED, and the one rule of looking again is {@link settle}.
   *
   * <p>Held (by the focus, the typing, a refused write or a hidden document somebody typed in): refused, and nothing is asked. Not held, but somebody typed here and the
   * document is on screen: the page is asked, unless it has said clear. Otherwise: yes.</p>
   */
  private mayPaint(): boolean {
    this.wanted = true;
    if (this.holdsNow()) {
      this.settle();

      return false;
    }
    if (!this.asksFirst() || this.cleared) {
      return true;
    }
    this.question.start();

    return false;
  }

  /** What holds a paint now: a hold with no clock (the words of a refused write, a hidden document somebody typed in), or whichever clock runs longer. */
  private holdsNow(): boolean {
    return this.parked() || this.remaining() > 0;
  }

  /** A hold with no clock: nothing is asked and nothing is armed, and the end of it (blur, a stored write, the view shown again) renders. */
  private parked(): boolean {
    return this.refusedHold() || this.hiddenTyped();
  }

  /**
   * A hidden document with a focused control is not painted: the page's flush of its last keys, and even the report of the first one, may not
   * have reached the host yet, and a paint would replace the document under them. It stays as it is, the paint is wanted, and it comes when the view is shown again (a render, through
   * the normal question) or when the page leaves the box. A discarded document is a new one: `attach` forgot the typing.
   */
  private hiddenTyped(): boolean {
    return this.since > 0 && this.handle.view?.visible === false;
  }

  private typedHere(): boolean {
    return this.since > 0 && this.lastKey > 0;
  }

  /** The words of a refused write are held, with no clock. */
  private refusedHold(): boolean {
    return this.since > 0 && this.refusedKeys.size > 0;
  }

  /** How much longer the focus and the typing hold — one number for the timer and for the rule. */
  private remaining(): number {
    return holdRemaining(this.since, this.now(), this.lastKey);
  }

  /** A paint is wanted and something that held it ended or moved: look again. */
  private settleIfWanted(): void {
    if (this.wanted) {
      this.settle();
    }
  }

  /**
   * THE rule for a refused paint, whatever refused it. A refused write holds with nothing armed and nothing asked: its release renders. A clock
   * that still runs arms ONE timer for what is left (a little more when the typing is the longer clock, for the report that is still on its
   * way) and looks again when it fires. Nothing holds: a page somebody typed in is asked; any other is rendered at once.
   */
  private settle(): void {
    this.disarm();
    if (this.parked()) {
      return;
    }
    const left = this.remaining();
    if (left > 0) {
      this.armFor(left);
    } else {
      this.look();
    }
  }

  /** One timer, for what is left of the hold and — when the typing is what holds — for the report that may still be on its way. */
  private armFor(left: number): void {
    const slack = this.lastKey > 0 ? TYPING_REPORT_MS : 0;
    this.armed = this.timers.set(() => { this.armed = undefined; this.settleIfWanted(); }, left + slack);
  }

  /** Nothing holds: a page somebody typed in has the last word; any other is rendered at once. */
  private look(): void {
    if (this.asksFirst() && !this.cleared) {
      this.question.start();
    } else {
      this.onCleared?.();
    }
  }

  private disarm(): void {
    if (this.armed !== undefined) {
      this.timers.clear(this.armed);
      this.armed = undefined;
    }
  }

  /** Somebody typed in this focus and the document is on screen (a hidden one is not painted at all, {@link hiddenTyped}): the page has the last word. */
  private asksFirst(): boolean {
    return this.typedHere() && this.handle.view?.visible !== false;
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
    this.wanted = false;
    this.refusedKeys = new Set();
    this.cancelAsking();
  }

  /** Nothing is wanted of the page any more: the question, the wait for the next one and the timer that looks again. */
  private cancelAsking(): void {
    this.disarm();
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
