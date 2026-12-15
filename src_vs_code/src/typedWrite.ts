import type { SettingMessage } from './settingRoute';

/**
 * Whether a setting write is somebody's TYPED text, and what a refusal of it does — so a refused write leaves the text alone
 * (`research/PLAN_typing_keeps_the_text.md`, point 5).
 *
 * <p>A dropdown snaps back to what is stored when its write is refused, and so does a tick: neither holds anything the person
 * wrote. A text, number or password box does, and a repaint over it would take the words away from the person who is still
 * in the box. The refusal is said as ever; the paint waits until focus leaves or a later write of the same control is stored.</p>
 */

/** What a page remembers of a typed control whose write was refused (`SurfaceSlot`). */
export interface TypedPage {
  /** The control's typed write was refused: keep its text. */
  refused(control: string): void;
  /** A write of the control is being stored: an earlier refusal stops holding. */
  stored(control: string): void;
}

const nameOf = (part: string | number | undefined): string => String(part ?? '');

/**
 * The name a typed control goes by — its setting, vendor, role, caller and place — or nothing for a dropdown or a tick.
 */
export function typedControlOf(message: SettingMessage): string | undefined {
  if (message.control === 'select' || typeof message.value === 'boolean') {
    return undefined;
  }

  return [message.key, message.vendor, message.role, message.caller, message.position].map(nameOf).join('|');
}

/**
 * What a refused write does to its page (`PanelProvider.snapBack`): a dropdown or a tick is drawn again from what is stored, so it goes back to it;
 * somebody's typed words are said and left alone.
 */
export function snapBackAfter<P extends TypedPage & { forceRepaint(): void }>(writes: TypedWrites<P>, page: P, repaint: () => Promise<void>): Promise<void> {
  if (writes.refuse(page)) {
    return Promise.resolve();
  }
  page.forceRepaint();

  return repaint();
}

/**
 * The typed write being stored, so that a refusal reached from deep inside the write knows whose it is.
 *
 * <p>The writes run one at a time (the panel's queue), and a refusal is raised synchronously inside the turn of the write it
 * belongs to, so one record is enough: it is set when a typed write starts and cleared when it ends.</p>
 */
export class TypedWrites<P extends TypedPage> {
  private current: { readonly page: P; readonly control: string; refused: boolean } | undefined;

  /** Stores one write of `page`'s setting. A typed one is the one a {@link refuse} in `store` is about. */
  async run(message: SettingMessage, page: P, store: () => Promise<void>): Promise<void> {
    const control = typedControlOf(message);
    if (control === undefined) {
      await store();

      return;
    }
    const mine = { page, control, refused: false };
    this.current = mine;
    try {
      await store();
    } finally {
      this.current = undefined;
    }
    // An earlier refusal of this control stops holding only now that the value IS stored: not before the write, not when it was refused
    // (that refusal holds), and not when it threw (the line above never ran).
    if (!mine.refused) {
      page.stored(control);
    }
  }

  /**
   * A write of `page` was refused. When it was somebody's typed words they are kept: the page holds its paint and nothing
   * is repainted, and this answers true. A dropdown or a tick answers false, and the caller snaps it back.
   */
  refuse(page: P): boolean {
    const typed = this.current;
    if (typed?.page !== page) {
      return false;
    }
    typed.refused = true;
    page.refused(typed.control);

    return true;
  }
}
