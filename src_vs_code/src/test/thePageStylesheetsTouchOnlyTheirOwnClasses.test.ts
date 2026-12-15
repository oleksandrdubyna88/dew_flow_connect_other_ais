import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join } from 'node:path';
import { test } from 'node:test';

/**
 * The two stylesheets the Settings page links for its Prompts & Commands and Plans tabs (`kit.css` and `pages.css`, research/PLAN_settings_tabs.md, D2 and risk "styles collide") are loaded into the document
 * of the Settings page, which has rules of its own. Nothing in them may therefore style an element it does not own: every selector must name a class or an attribute of its own family (`.coai-*`, `.kit-*`,
 * `[data-coai-*]`, `[data-kit-*]`), and none may name `body`, `html`, `:root` or `*`. The stylesheets are read as the build copies them (`scripts/bundle.mjs`), not as a copy of their text here.
 */

const OWN = /(\.coai-|\.kit-|\[data-coai-|\[data-kit-)/;
const WHOLE_PAGE = /(^|[\s>+~])(body|html|:root|\*)([\s>+~.:[]|$)/;

/** Every selector of a stylesheet (the comma-separated parts of each rule's prelude); at-rule preludes and keyframe steps are not selectors. */
function selectorsOf(css: string): string[] {
  const bare = css.replace(/\/\*[\s\S]*?\*\//g, '');

  return [...bare.matchAll(/([^{}]+)\{/g)]
    .map((one) => (one[1] ?? '').trim())
    .filter((prelude) => prelude !== '' && !prelude.startsWith('@') && !/^(from|to|\d+(\.\d+)?%)(\s*,\s*(from|to|\d+(\.\d+)?%))*$/.test(prelude))
    .flatMap((prelude) => prelude.split(',').map((one) => one.trim()));
}

const sheets: readonly (readonly [string, () => string])[] = [
  ['pages/pages.css', () => readFileSync(join(process.cwd(), 'pages', 'pages.css'), 'utf8')],
  ['the kit stylesheet', () => readFileSync(createRequire(__filename).resolve('@oleksandrdubyna88/vscode-webview-kit/components.css'), 'utf8')],
];

for (const [name, read] of sheets) {
  test(`${name} styles only its own classes and attributes, and never the whole page`, () => {
    const selectors = selectorsOf(read());

    assert.ok(selectors.length > 20, `${name} gave ${selectors.length} selectors: the scan read almost nothing`);
    for (const selector of selectors) {
      assert.ok(OWN.test(selector), `${name} has a selector that names nothing of its own: ${selector}`);
      assert.ok(!WHOLE_PAGE.test(selector), `${name} styles the whole page: ${selector}`);
    }
  });
}

test('the scan itself catches what it is for: a bare element, body, :root and a universal selector are refused, a family selector is not', () => {
  const css = 'body { margin: 0 } .coai-a, h1 { x: y } :root { --a: 1 } .kit-b * { x: y } .kit-c:hover { x: y } @media (a) { .coai-d { x: y } }';
  const refused = selectorsOf(css).filter((selector) => !OWN.test(selector) || WHOLE_PAGE.test(selector));

  assert.deepEqual(refused, ['body', 'h1', ':root', '.kit-b *']);
});
