/** A terminal with three calls of the program. */
const LINES = [
  ['$', 'coai-mcp --version'], ['', 'coai-mcp 3.5.0'], ['', ''],
  ['$', 'coai-mcp --features'], ['', '{"features":["bugzRuntime","onExhaustedAuto","systemPrompt", …'], ['', ''],
  ['$', 'coai-mcp --validate-work docs/plans/new-checkout > answer.json; echo $?'], ['', '65'],
];
const CSS = `.term { width: 640px; padding: 14px 16px; border: 1px solid var(--vscode-panel-border); border-radius: 6px; background: #181818; font: 13px/1.6 monospace; }
  .term div { min-height: 1.6em; white-space: pre; } .term b { color: #6cb36c; font-weight: 400; } .term .out { color: var(--vscode-descriptionForeground); }`;

export async function pictures(kit) {
  const line = ([sign, text]) => (sign === '' ? `<div class="out">${kit.escaped(text)}</div>` : `<div><b>${sign}</b> ${kit.escaped(text)}</div>`);

  return { terminal: { html: kit.drawing(`<div class="term">${LINES.map(line).join('')}</div>`, CSS), width: 710, height: 240 } };
}
