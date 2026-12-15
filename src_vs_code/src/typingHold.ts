/**
 * How long a page is left alone after somebody typed in it, and the clocks of the question the host asks before it paints.
 *
 * <p>Pure, no `vscode`, so the rule is run by a test (`research/PLAN_typing_keeps_the_text.md`). The page reads the same numbers: they
 * are written into its script (`typingScript.ts`), never typed a second time.</p>
 *
 * <p><b>Why a hold that follows the typing.</b> A repaint replaces every field in the document. It used to be withheld for
 * half a minute from the FIRST focus, so a person who had sat in a box for longer than that was no longer protected, and the
 * paint that came after each settled write put back the text as it was saved — behind what had been typed since. The hold
 * now lasts as long as the person is typing, whatever the age of the focus.</p>
 */

/** A page is left alone while its last keystroke is younger than this. */
export const TYPING_QUIET_MS = 2_000;

/** The page reports typing at once for the first key after a pause, then at most this often — a message per keystroke would be noise. */
export const TYPING_REPORT_MS = 500;

/** How long the host waits for the page's answer to "may I repaint?" before it treats the page as slow. */
export const ANSWER_WAIT_MS = 1_000;

/** When the page said it is busy typing: ask again after this, once the keys have had time to stop. */
export const BUSY_RETRY_MS = 1_000;

/** When a visible page does not answer: ask again after each of these in turn, then keep to the last. Bounded, and never a paint over a live page. */
export const UNANSWERED_RETRY_MS: readonly number[] = [1_000, 2_000, 4_000, 8_000];

/** Whether a key was pressed within the quiet time; `lastKeyAt` is 0 when none was. */
export function typedRecently(lastKeyAt: number, now: number): boolean {
  return lastKeyAt > 0 && now - lastKeyAt < TYPING_QUIET_MS;
}
