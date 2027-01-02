/** Two things that VS Code draws itself: the menu of the sidebar, and the question before an import (its words are the product's own). */
const CSS = `
  .bar { display: flex; align-items: center; gap: 12px; width: 300px; padding: 8px 12px; background: var(--vscode-editorWidget-background); font-size: 11px; letter-spacing: .04em; }
  .bar b { flex: 1; font-weight: 600; } .help { color: #e2c04a; font-weight: 700; } .open { padding: 1px 5px; border-radius: 4px; background: #ffffff22; }
  .menu { width: 250px; margin: 2px 0 0 118px; padding: 5px 0; border: 1px solid var(--vscode-panel-border); border-radius: 6px; background: var(--vscode-editorWidget-background); }
  .menu div { padding: 5px 22px; } .menu .here { background: var(--vscode-button-background); color: #fff; } .menu hr { border: 0; border-top: 1px solid var(--vscode-panel-border); }
  .ask { width: 600px; padding: 20px; border: 1px solid var(--vscode-panel-border); border-radius: 8px; background: var(--vscode-editorWidget-background); line-height: 1.5; }
  .ask .text { display: flex; gap: 14px; } .ask .sign { font-size: 26px; line-height: 1; color: #cca700; }
  .ask .buttons { display: flex; justify-content: flex-end; gap: 8px; margin-top: 18px; } .ask .buttons span { padding: 5px 16px; border-radius: 3px; background: var(--vscode-button-background); color: #fff; }
  .ask .buttons .second { background: #3a3d41; }`;

export async function pictures(kit) {
  const { importQuestion } = kit.from('configTransfer.js');
  const settings = Object.fromEntries(['roleEnabled', 'rounds', 'thresholds', 'maxConcurrency', 'gateLanguage'].map((key) => [key, 1]));
  const said = importQuestion({ ok: true, settings, prompts: { architecture: '', consult: '' }, refused: [{ name: 'dataDirectory', why: 'never transferred: a path on this machine' }] }, 'coai-config.json', ['architecture']);
  const menu = '<div class="bar"><b>CONNECTOTHERAIS</b><span class="help">?</span><span>⚙</span><span>☰</span><span><svg width="14" height="14" viewBox="0 0 16 16" fill="none" stroke="#ccc"><path d="M6 1.5h4v4H6zM1.5 10.5h4v4h-4zM10.5 10.5h4v4h-4zM8 5.5V8M3.5 10.5V8h9v2.5"/></svg></span><span class="open">⋯</span></div>'
    + '<div class="menu"><div>Export config</div><div class="here">Import config</div><hr><div>CoAI: hosts read over ssh</div><hr><div>Install the MCP server…</div><div>Copy the MCP config block</div><div>Copy the coai snippet (v24)</div></div>';

  return {
    menu: { html: kit.drawing(menu, CSS), width: 420, height: 260 },
    question: { html: kit.drawing(`<div class="ask"><div class="text"><span class="sign">⚠</span><div>${kit.escaped(said)}</div></div><div class="buttons"><span>Import</span><span class="second">Cancel</span></div></div>`, CSS), width: 680, height: 230 },
  };
}
