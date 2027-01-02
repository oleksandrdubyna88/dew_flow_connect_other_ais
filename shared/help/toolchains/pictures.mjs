/** The toolchain file as it stands in the editor: VS Code draws that, so this is a drawing. The keys and their shape are those of `shared/toolchain.schema.json`. */
const FILE = [
  ['version', ' 1'], ['projects', ''], ['  - path', ' api'], ['    adapter', ' python'], ['    build', ''], ['      -', ' python'], ['      -', ' -m'], ['      -', ' compileall'], ['      -', ' api/src'],
  ['    test', ''], ['      -', ' python'], ['      -', ' -m'], ['      -', ' pytest'], ['      -', ' api/tests'],
];
const CSS = `
  .win { width: 560px; border: 1px solid #3c3c3c; background: var(--vscode-editor-background); } .tab { background: #181818; border-bottom: 1px solid #2b2b2b; } .tab span { display: inline-block; padding: 8px 16px; color: #fff; background: #1f1f1f; border-top: 2px solid #0078d4; }
  .path { color: #9d9d9d; padding: 5px 16px; font-size: 12px; } .code { font: 13.5px/1.55 var(--vscode-editor-font-family, monospace); padding: 2px 0 12px; } .code div { white-space: pre; } .no { display: inline-block; width: 40px; text-align: right; margin-right: 18px; color: #6e7681; } .key { color: #569cd6; } .value { color: #ce9178; }`;

export async function pictures(kit) {
  const line = ([key, value], at) => {
    const dash = key.trim() === '-';
    const [, lead, name] = /^(\s*(?:- )?)(.*)$/.exec(key);

    return `<div><span class="no">${at + 1}</span>${dash ? key : `${lead}<span class="key">${name}</span>:`}<span class="value">${kit.escaped(value)}</span></div>`;
  };

  return { file: { html: kit.drawing(`<div class="win"><div class="tab"><span>toolchain.yaml</span></div><div class="path">shop › .coai › toolchain.yaml</div><div class="code">${FILE.map(line).join('')}</div></div>`, CSS), width: 600, height: 490, cut: '.win' } };
}
