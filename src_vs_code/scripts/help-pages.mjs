/**
 * The child of `help-pictures.mjs`: makes the pages of one article as HTML and writes them to a file. It is started with
 * an empty home, and `help-identity.mjs` is loaded before it, so nothing it reads is of this PC.
 */
import fs from 'node:fs';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

import * as data from './help-data.mjs';
import { DARK } from './help-theme.mjs';

const OUT = path.join(path.dirname(fileURLToPath(import.meta.url)), '../out');
const require = createRequire(import.meta.url);

const escaped = (text) => String(text).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
const tokens = Object.entries(DARK).map(([name, value]) => `--vscode-${name}: ${value};`).join(' ');
const head = `<meta charset="utf-8"><style>:root { ${tokens} background: var(--vscode-editor-background); color-scheme: dark; } * { animation: none !important; transition: none !important; caret-color: transparent !important; }</style>`;

/** What the page's own script finds instead of the editor; `state` is what the page saved before. */
const editor = (state) => `<script nonce="render">window.acquireVsCodeApi = () => ({ postMessage() {}, getState() { return ${JSON.stringify(state ?? null).replaceAll('<', '\\u003c')}; }, setState() {} });</script>`;

/** What an article's `pictures.mjs` gets. */
const kit = {
  data, escaped,
  /** A module of the product, compiled: `from('panelView.js')`. */
  from: (module) => require(path.join(OUT, module)),
  /** A page of the product, as the editor would show it. `then` is script that runs after the page's own, such as a press. */
  page: (html, { state, then = '' } = {}) => html.replace('<head>', `<head>${head}${editor(state)}`).replace(/<body(\s|>)/, '<body class="vscode-dark"$1')
    .replace('</body>', then === '' ? '</body>' : `<script nonce="render">${then}</script></body>`),
  /** A drawing of what only VS Code itself shows: its caption must call it a drawing. */
  drawing: (body, css = '') => `<!DOCTYPE html><html><head>${head}<style>body { margin: 0; padding: 16px; font: 13px var(--vscode-font-family); color: var(--vscode-foreground); } ${css}</style></head><body>${body}</body></html>`,
};

/** The sidebar with `sections` open; `over` is laid over an empty state, `width` is what a person gives a sidebar. */
kit.sidebar = (sections, over = {}, opts) => {
  const { panelState } = kit.from('test/panelPageHarness.js');

  return kit.page(kit.from('panelView.js').panelHtml({ ...panelState(sections[0]), hostKind: 'wsl', ...over, openSections: sections }, 'render', data.NOW), opts);
};

/** The Settings page at a place such as `reviews/limits` (`src/catalogPlaces.ts`). */
kit.settings = (place, over = {}, opts) => {
  const { panelState } = kit.from('test/panelPageHarness.js');

  return kit.page(kit.from('catalogPage.js').catalogHtml({ ...panelState('reviewers'), hostKind: 'wsl', ...over }, 'render', place), opts);
};

/** The rounds log with its rows, and `messages` as the extension would post them afterwards. */
kit.log = (rows, { messages = [], tab = 'rounds', then = '' } = {}) => kit.page(kit.from('roundsLog.js').roundsLogHtml(rows, 'render'), {
  then: `for (const data of ${JSON.stringify(messages).replaceAll('<', '\\u003c')}) { window.dispatchEvent(new MessageEvent('message', { data })); } document.querySelector('[data-tab="${tab}"]').click(); ${then}`,
});

const [source, target] = process.argv.slice(2);
const { pictures } = await import(pathToFileURL(source).href);
fs.writeFileSync(target, JSON.stringify(await pictures(kit)));
