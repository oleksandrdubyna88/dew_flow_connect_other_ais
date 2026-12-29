import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { highlight } from '../codeHighlight';
import { textOutsideTags, unescaped } from './readableHtml';

/**
 * The highlighter, with the security property first and the colours second.
 *
 * <p>The corpus is source code out of somebody's repository, and this page decides what a person
 * believes about which row is which. A skeleton containing `</script>` or a `<style>` block that
 * reached the document as MARKUP could end the page's own script, or hide and re-label rows —
 * and the person would then keep or drop the wrong method. So the escaping tests come before the
 * token tests, and they are written as properties of the OUTPUT rather than as the presence of a
 * particular escape.</p>
 *
 * <p><b>Why that distinction is not pedantry.</b> Shiki escapes `<` as `&#x3C;`, a numeric
 * reference — not `&lt;`. A test asserting `&lt;` would have gone red on entirely correct
 * behaviour, and a test asserting "no raw `<`" would go red on Shiki's own markup. What actually
 * matters is that the dangerous SEQUENCES cannot appear, whatever spelling the escape uses.</p>
 */

/** Everything a skeleton could carry that must never become markup. */
const HOSTILE = [
  '</script>',
  '<style>*{display:none}</style>',
  '<img src=x onerror=alert(1)>',
  '<!-- ${bad} -->',
].join('\n');

/** The part of the output that is the CODE, with Shiki's own wrapper taken off. */
function inside(html: string): string {
  const opens = html.indexOf('<code>');
  const shuts = html.lastIndexOf('</code>');
  assert.ok(opens >= 0 && shuts > opens, 'the highlighter emitted no code element at all');

  return html.slice(opens + '<code>'.length, shuts);
}

/**
 * The text a reader sees inside the code element, with Shiki's wrapper taken off.
 *
 * <p>The tag scanner and the entity decoder are `readableHtml.ts`'s — they lived here until the
 * review page began rendering reviewer prose (story 2.1) and its test needed the same reading of
 * the same escaping property. What they let this file assert is a PROPERTY of the output rather
 * than the presence of a particular escape; the header says why that distinction matters.</p>
 */
function readable(html: string): string {
  return unescaped(textOutsideTags(inside(html)));
}

for (const language of ['CSharp', 'TypeScript', 'JavaScript', 'Unsupported', '']) {
  test(`hostile markup in a ${language || 'blank'} skeleton renders as text, never as markup`, () => {
    const html = highlight(HOSTILE, language);
    const code = inside(html);

    // The script element the page ships inside. One of these in the output ends it early and
    // everything after becomes markup.
    assert.ok(!code.includes('</script>'), 'a skeleton could close the page\'s own script');
    // A style block can hide rows and re-label them, which this CSP permits — `style-src
    // 'unsafe-inline'` is there for the page's own stylesheet and does not tell one from the other.
    assert.ok(!/<style[\s>]/iu.test(code), 'a skeleton could restyle the page');
    assert.ok(!/<img[\s>]/iu.test(code), 'a skeleton could add an element');
    assert.ok(!/<!--/u.test(code), 'a skeleton could comment out the rest of the row');

    // And the text is all still THERE — an escaper that dropped it would pass every line above.
    assert.ok(readable(html).includes('</script>'), 'the code itself must survive being escaped');
    assert.ok(readable(html).includes('onerror=alert(1)'), 'the code itself must survive being escaped');
  });
}

// --------------------------------------------------------------------------------------------
// It colours the three languages the corpus actually has.
// --------------------------------------------------------------------------------------------
