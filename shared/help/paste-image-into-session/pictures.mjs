/** The title bar of the terminal panel and the terminal are VS Code's own, so this is a drawing; the picture in it is made of a few boxes. */
import { CSS } from '../saved-sessions/pictures.mjs';

const svg = (path) => `<svg width="17" height="17" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.2">${path}</svg>`;
const ASK = svg('<path d="M2 3h9v6H6l-2 2V9H2zM13 6h1.5v6H13v2l-2-2H8"/>');
const ACCOUNT = svg('<circle cx="8" cy="8" r="6"/><circle cx="8" cy="6.5" r="2"/><path d="M4.5 12c.5-3 6.500-3 7 0"/>');
const IMAGE = svg('<path d="M2 4h4l1.500 1.500H14V13H2z"/><path d="M4 11l2.500-3 2 2 1.500-1.500 2 2.500"/>');

export async function pictures(kit) {
  return {
    paste: {
      html: kit.drawing(`<div class="only box">
        <div class="tabs"><span>Problems</span><span>Output</span><b>Terminal</b><i></i><span class="ic">${ASK}</span><span class="ic">${ACCOUNT}</span><span class="ic now">${IMAGE}</span></div>
        <div class="tip">Paste image into Claude session<br><span class="dim">Ctrl+Shift+Alt+V</span></div>
        <div class="term"><span class="dim">coai local: WSL: demo [shop-cart]</span>

<span class="ok">●</span> The cart page is ready. Look at it and tell me what to change.

<div class="ask">&gt; <span class="blue">[Image #1]</span> The total stands under the button. Move it above.▏</div></div></div>`,
      `${CSS} .only { width: 660px; background: var(--vscode-editor-background); position: relative; } .tabs i { flex: 1; } .ic { display: inline-flex; padding: 3px; } .now { color: #fff; background: #0078d4; border-radius: 4px; }
        .tip { position: absolute; right: 10px; top: 44px; background: #252526; border: 1px solid #454545; padding: 6px 10px; line-height: 1.5; } .term { padding: 14px 16px 18px; } .ask { border: 1px solid #4a4a4a; border-radius: 4px; padding: 8px 10px; }`),
      width: 720, height: 340, cut: '.only',
    },
  };
}
