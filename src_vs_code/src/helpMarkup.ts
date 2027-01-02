import { escapeHtml } from './webviewHtml';

/**
 * One section's text, as paragraphs, lists, bold, code and pictures: what `scripts/prepare-help.mjs` lets through.
 *
 * <p><b>Escaped first, marked up second, and the order is the whole safety of it.</b> Every character that could open a
 * tag is gone before any tag of ours is added, so the markup below can only make the elements it names.</p>
 */
export function bodyHtml(text: string, picture: (id: string, caption: string) => string = () => ''): string {
  return blocks(text).map((block) => blockHtml(block, picture)).join('\n');
}

const PICTURE = /^!\[([a-z][a-z0-9-]*)\] (\S.*)$/;

function blockHtml(lines: readonly string[], picture: (id: string, caption: string) => string): string {
  const [, id, caption] = PICTURE.exec(lines.join(' ')) ?? [];
  if (id !== undefined) { return picture(id, String(caption)); }

  return lines.every((line) => line.startsWith('- ')) ? `<ul>${lines.map((line) => `<li>${inline(line.slice(2))}</li>`).join('')}</ul>` : `<p>${inline(lines.join(' '))}</p>`;
}

/** Blank lines separate blocks; a block of "- " lines is a list, a picture line is a block of its own, anything else a paragraph. */
function blocks(text: string): string[][] {
  return text.replace(/^(!\[.*)$/gm, '\n$1\n').split(/\n\s*\n/).map((raw) => raw.split('\n').map((line) => line.trim()).filter((line) => line.length > 0)).filter((lines) => lines.length > 0);
}

/** The text without its marks, for a place that shows none, such as an image's `alt`. */
export const plainText = (text: string): string => text.replace(/\*\*|`/g, '');

/** Code is taken out first, so an asterisk inside it stays an asterisk, and bold may hold code. */
export function inline(text: string): string {
  const parts = escapeHtml(text).split('`');
  const bold = parts.filter((_, i) => i % 2 === 0).join('`').replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');

  return bold.split('`').map((part, i) => (i === 0 ? part : `<code>${parts[i * 2 - 1]}</code>${part}`)).join('');
}
