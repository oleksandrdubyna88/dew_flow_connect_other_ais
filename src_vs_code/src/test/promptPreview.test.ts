import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { DEFAULT_CHAT_PROMPT } from '../chatPrompt';
import { PROMPT_PREVIEW_LIMIT, promptPreview } from '../promptPreview';

/** The one line shown under the prompt picker: the first line with words, cut only when something is left out. */

test('a short one-line prompt is shown as it is, with no ellipsis', () => {
  assert.strictEqual(promptPreview('Explain'), 'Explain');
  assert.strictEqual(promptPreview('  Explain it simply.  '), 'Explain it simply.');
});

test('leading blank lines are skipped, and the first line with words is shown', () => {
  assert.strictEqual(promptPreview('\n  \n\t\nSay what worries the author.'), 'Say what worries the author.');
});

test('more text with words after the first line adds an ellipsis; blank lines after it do not', () => {
  assert.strictEqual(promptPreview('Explain.\nThen say why.'), 'Explain.…');
  assert.strictEqual(promptPreview('Explain.\r\n\r\nThen say why.'), 'Explain.…');
  assert.strictEqual(promptPreview('Explain.\n\n   \n'), 'Explain.');
});

test('a line of exactly the limit is whole; one more character is cut with an ellipsis', () => {
  const exact = 'a'.repeat(PROMPT_PREVIEW_LIMIT);

  assert.strictEqual(promptPreview(exact), exact);
  assert.strictEqual(promptPreview(`${exact}b`), `${exact}…`);
});

test('a long line is cut at the limit, and trailing spaces before the ellipsis are dropped', () => {
  const long = `${'word '.repeat(60)}end`;
  const shown = promptPreview(long);

  assert.ok(shown.endsWith('…'));
  assert.ok(Array.from(shown).length <= PROMPT_PREVIEW_LIMIT + 1, 'longer than the column');
  assert.ok(!shown.endsWith(' …'), 'a space was left before the ellipsis');
  assert.ok(long.startsWith(shown.slice(0, -1)), 'the shown part is not the start of the line');
});

test('the cut never splits a character outside the basic plane', () => {
  const line = '😀'.repeat(PROMPT_PREVIEW_LIMIT + 5);
  const shown = promptPreview(line);

  assert.strictEqual(shown, `${'😀'.repeat(PROMPT_PREVIEW_LIMIT)}…`);
  assert.ok(!/[\ud800-\udbff](?![\udc00-\udfff])/.test(shown), 'a lone surrogate was left behind');
});

test('several paragraphs show the first, with an ellipsis', () => {
  assert.strictEqual(promptPreview('First paragraph.\n\nSecond paragraph.\n\nThird.'), 'First paragraph.…');
});

test('nothing with words in it shows nothing', () => {
  assert.strictEqual(promptPreview(''), '');
  assert.strictEqual(promptPreview(' \n\t\n '), '');
});

test('the exact default text shows its first paragraph, cut at the limit, and says there is more', () => {
  const shown = promptPreview(DEFAULT_CHAT_PROMPT);
  const first = DEFAULT_CHAT_PROMPT.split('\n')[0] ?? '';

  assert.ok(first.length > PROMPT_PREVIEW_LIMIT, 'the default first paragraph fits whole, so this test proves nothing about a cut');
  assert.ok(shown.startsWith('You are a grizzled veteran of software engineering'), shown);
  assert.ok(shown.endsWith('…'));
  assert.ok(Array.from(shown).length <= PROMPT_PREVIEW_LIMIT + 1);
  assert.ok(!shown.includes('\n'), 'the preview is more than one line');
  assert.ok(!shown.includes('```'), 'the fence of the default reached the preview');
});
