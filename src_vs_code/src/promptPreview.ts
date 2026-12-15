/**
 * The one line the Chat settings show under the prompt picker.
 *
 * <p>A prompt can be several paragraphs (the default one is), and the hint under the picker is a single line in
 * a narrow column: it names the words that will be sent without taking over the page. The full text is edited in
 * *Prompt presets* below it, so nothing is lost by showing the start.</p>
 *
 * <p>Pure, and its own module, so the rule is a unit test and the page keeps one call.</p>
 */

/** How many characters of the first line fit the column; a longer line is cut here and ends in an ellipsis. */
export const PROMPT_PREVIEW_LIMIT = 120;

const ELLIPSIS = '…';

/**
 * The first line with words in it, trimmed — and an ellipsis only when something was left out: the line was cut at
 * {@link PROMPT_PREVIEW_LIMIT} characters, or more text with words follows it. A short one-line prompt comes back as
 * it is. The cut is made at a code point, so a character outside the basic plane is never split in half.
 */
export function promptPreview(text: string, limit: number = PROMPT_PREVIEW_LIMIT): string {
  const lines = text.split(/\r\n|\r|\n/).map((line) => line.trim()).filter((line) => line.length > 0);
  const shown = cutAt(lines[0], limit);

  return shown.cut || lines.length > 1 ? `${shown.text}${ELLIPSIS}` : shown.text;
}

/** The line itself, or its first `limit` code points with the space before the cut dropped — and whether it was cut. */
function cutAt(first: string | undefined, limit: number): { readonly text: string; readonly cut: boolean } {
  const line = first ?? '';
  const points = Array.from(line);
  const cut = points.length > limit;

  return { text: cut ? points.slice(0, limit).join('').trimEnd() : line, cut };
}
