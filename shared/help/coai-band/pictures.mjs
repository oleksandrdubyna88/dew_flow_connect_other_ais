import path from 'node:path';
import { fileURLToPath } from 'node:url';

/** Claude Code draws the band in a terminal, so this is a drawing. The words of every line come from the mod itself (`mods/coai-band/hooks/coai.ts`). */
const MOD = path.join(path.dirname(fileURLToPath(import.meta.url)), '../../../mods/coai-band/hooks/coai.ts');
const CSS = `
  .term { width: 800px; background: #181818; border: 1px solid #3c3c3c; font: 13.5px/1.65 var(--vscode-editor-font-family, monospace); padding: 14px 18px; box-sizing: border-box; color: #ccc; }
  .dim { color: #8a8a8a; } .red { color: #f48771; } .btn { background: #3a3d41; color: #fff; padding: 1px 9px; margin-right: 10px; } .btns { margin: 14px 0 4px; }
  .prompt { border-top: 1px solid #5a5a5a; border-bottom: 1px solid #5a5a5a; margin-top: 8px; padding: 5px 0; } .me { background: #2a2d2e; padding: 2px 8px; }`;

export async function pictures(kit) {
  const { phraseLabel, failureTitle, consultationLine } = await import(MOD);
  const { escaped } = kit;
  const phrases = ['Explain this in plain words', 'Run the tests', 'Make a pull request'];
  const asked = [
    { kind: 'cons', status: 'asking', repo: '/home/alex/work/shop', branch: 'fix/cart-total', vendor: 'codex', model: 'gpt-5.6' },
    { kind: 'consask', status: 'consulting', repo: '/home/alex/work/shop', branch: 'fix/cart-total', vendor: 'antigravity', model: 'gemini-3.8-flash' },
  ];
  const failures = [{ title: 'The reviewer gpt could not be started.', code: '' }];

  const body = `<div class="term"><div><span class="me">&gt; The total of the cart is wrong after a refresh. Find out why.</span></div><div>● I found two possible reasons. I ask two other models before I change the code.</div>
    <div class="btns">${phrases.map((one) => `<span class="btn">${escaped(phraseLabel(one))}</span>`).join('')}</div>
    ${failures.map((one) => `<div class="red">${escaped(failureTitle(one))}</div>`).join('')}${asked.map((one) => `<div>${escaped(consultationLine(one))}</div>`).join('')}
    <div class="prompt">&gt; <span class="dim">▏</span></div><div class="dim">? for shortcuts</div></div>`;

  return { band: { html: kit.drawing(body, CSS), width: 840, height: 400, cut: '.term' } };
}
