import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { renderAnswer } from '../renderAnswer';

/**
 * The renderer, and the file that is its safety.
 *
 * <p>Every other test here asks whether a document reads well. The HOSTILE section asks the only
 * question that matters more: this text arrives from another vendor's model, through a CLI, and is
 * exactly as trustworthy as anything else somebody else wrote. This repository has already shipped
 * one defect of that family — a URL inside a user's name that GitHub autolinked — so the rule is not
 * a theory here.</p>
 *
 * <p>The section is meant to GROW. A construct that turns out to be renderable into markup belongs
 * in it before it belongs in the renderer.</p>
 */

/**
 * Every tag name the output contains.
 *
 * <p>The first version of the hostile tests matched on words — `onerror`, `javascript:` — and that
 * is the wrong question twice over: escaped text that merely MENTIONS `onerror` is exactly what
 * should be shown, and a hostile tag this list has not thought of would pass. The question is which
 * ELEMENTS came out, and the answer must always be a subset of what the renderer is allowed to
 * emit.</p>
 */
const ALLOWED = new Set([
  'p', 'h1', 'h2', 'h3', 'h4', 'h5', 'h6', 'ul', 'ol', 'li', 'pre', 'code', 'blockquote', 'hr',
  'strong', 'em', 'del', 'br', 'a', 'table', 'thead', 'tbody', 'tr', 'th', 'td',
  // The twenty-sixth, and the only one the renderer emits on its OWN behalf rather than because a
  // model wrote something. Model text cannot become one — a raw html token is escaped and shown, so
  // it has no `<` left — and the shape of every emitted button is pinned by its own test below.
  'button',
]);

function tagsIn(html: string): string[] {
  return [...html.matchAll(/<\/?([a-zA-Z][a-zA-Z0-9]*)/g)].map((match) => (match[1] ?? '').toLowerCase());
}

function assertOnlyAllowedTags(html: string, what: string): void {
  for (const tag of tagsIn(html)) {
    assert.ok(ALLOWED.has(tag), `<${tag}> reached the page from: ${what}`);
  }
  // Only inside REAL tags. Scanning the whole string flags escaped text that merely mentions
  // `onerror` — which is precisely the text that should be shown, and the first version of this
  // helper failed on exactly that. Escaped markup has no `<`, so this cannot reach it.
  for (const tag of html.match(/<[a-zA-Z][^>]*>/g) ?? []) {
    assert.doesNotMatch(tag, / on[a-z]+=/i, `an event attribute reached the page from: ${what}`);
    assert.doesNotMatch(tag, /\ssrc=|\shref=/i, `a loading or navigating attribute reached the page from: ${what}`);
  }
}

/* ------------------------------------------------------------------------------------------------
 * HOSTILE. Everything below is text a model can write, and none of it may become markup.
 * ---------------------------------------------------------------------------------------------- */

test('raw HTML in an answer is shown, not run', () => {
  for (const attack of [
    '<script>alert(1)</script>',
    '<img src=x onerror=alert(1)>',
    '<iframe src="https://example.com"></iframe>',
    '<svg onload=alert(1)>',
    '<a href="javascript:alert(1)">x</a>',
    '<style>body{display:none}</style>',
    '<div onclick="alert(1)">click</div>',
  ]) {
    const html = renderAnswer(`${attack}\n`);

    assertOnlyAllowedTags(html, attack);
    assert.match(html, /&lt;/, `this was silently dropped instead of shown: ${attack}`);
  }
});

test('a link href with a quote cannot break out of the attribute', () => {
  const html = renderAnswer('[x](https://example.com/"onmouseover="alert(1))\n');

  assert.doesNotMatch(html, /onmouseover="alert/, 'the href escaped its attribute');
});
