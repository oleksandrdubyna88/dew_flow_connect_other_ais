import fs from 'node:fs';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

/** The tab Prompts & Commands of the Settings page with a few of the product's own prompts; one of them has a made-up text of a person. */
const SRC = path.join(path.dirname(fileURLToPath(import.meta.url)), '../../../src_vs_code');
const require = createRequire(path.join(SRC, 'package.json'));
const inScript = (value) => JSON.stringify(value).replaceAll('<', '\\u003c');

const ROWS = [
  ['plan-critique', 'gates', 'PlanCritique: Universal'],
  ['security-reliability', 'gates', 'SecurityReliability: Universal'],
  ['architecture', 'gates', 'Architecture: Universal'],
  ['document-review', 'documents', 'DocumentReview: Universal'],
  ['conventions', 'gates', 'Conventions: Conventions'],
];
const OWN = 'This is a shop that takes money. Look first for a way to pay twice, and for an order that is lost.\n\n';

export async function pictures(kit) {
  const { PROMPT_TEXTS } = kit.from('helpPrompts.js');
  const { DEFAULTS } = kit.from('settingsShape.js');
  // Without white space it has no comments either: those name the folders of this checkout, and the page's mark would be another one in each.
  const bundle = require('esbuild').buildSync({ absWorkingDir: SRC, entryPoints: ['pages/prompts.ts'], bundle: true, write: false, platform: 'browser', format: 'iife', logLevel: 'silent', minifyWhitespace: true }).outputFiles[0].text;
  const css = [path.join(path.dirname(require.resolve('@oleksandrdubyna88/vscode-webview-kit/components')), 'components.css'), path.join(SRC, 'pages/pages.css')].map((file) => fs.readFileSync(file, 'utf8')).join('\n');
  const row = ([id, facet, title]) => {
    const shipped = PROMPT_TEXTS[id];
    const own = id === 'security-reliability';
    const effective = own ? OWN + shipped : shipped;
    const bytes = Buffer.byteLength(effective);

    return { id, facet, title, source: own ? 'override' : 'shipped', editable: true, reason: '', shipped, effective, effectiveBytes: bytes, tokensEstimate: Math.ceil(bytes / 4), long: bytes > 3000 };
  };
  const data = { type: 'data', prompts: { overrideCapBytes: 64 * 1024, prompts: ROWS.map(row) }, commands: { commands: [] }, chat: [], problems: { prompts: '', commands: '' } };
  const then = `${bundle.replaceAll('</script', '<\\/script')}
    const style = document.createElement('style'); style.textContent = ${inScript(css)}; document.head.append(style);
    const before = document.querySelector('[data-module="prompts"]'); const root = document.createElement('div'); root.className = 'embedded'; before.replaceWith(root);
    let tell; window.coaiEmbedded.prompts.mount(root, { post() {}, save() {}, onMessage(listener) { tell = listener; } }, undefined);
    tell(${inScript(data)});
    [...root.querySelectorAll('tr[data-kit-row]')].find((one) => one.textContent.includes('SecurityReliability')).click();`;

  return {
    page: { html: kit.settings('promptsCommands', { settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS } }, { then }), width: 900, height: 800 },
  };
}
