/** The settings file as an editor shows it: the lines are made by the product itself from two changed numbers. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const { serverSettingsJson } = kit.from('serverSettingsFile.js');
  const { DEFAULT_VENDORS } = kit.from('vendors.js');
  const block = serverSettingsJson({ ...DEFAULTS, maxConcurrency: 4, reviewerTimeoutMinutes: 15 }, DEFAULT_VENDORS, '3.6.0');
  const line = (text, at) => `<div><span>${at + 1}</span>${kit.escaped(text).replace(/(&quot;|")(COAI_\w+)(&quot;|")/, '<b>"$2"</b>').replace(/: (&quot;|")([\d.]+)(&quot;|")/, ': <i>"$2"</i>')}</div>`;

  return {
    file: {
      html: kit.drawing(`<div class="tab">settings.json</div><div class="code">${block.split('\n').map(line).join('')}</div>`,
        `.tab { display: inline-block; padding: 6px 14px; border-top: 2px solid #0078d4; background: #1f1f1f; } .code { font-family: var(--vscode-editor-font-family, monospace); white-space: pre; line-height: 1.6; padding: 8px 0; }
         .code span { display: inline-block; width: 30px; color: #6e7681; text-align: right; margin-right: 16px; } .code b { color: #9cdcfe; font-weight: 400; } .code i { color: #ce9178; font-style: normal; }`),
      width: 520, height: 192,
    },
  };
}
