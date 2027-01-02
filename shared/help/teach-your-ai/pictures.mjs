/** The snippet as it stands in a repository, and the line of Setup › MCP server about one that is old. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const { renderSnippet, SNIPPET_VERSION } = kit.from('claudeSnippet.js');
  const over = {
    settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS },
    server: { kind: 'known', version: '3.6.0', remembered: false, updateOffered: false },
    latestServerVersion: '3.6.0',
    snippetStatus: { kind: 'older', behind: ['AGENTS.md'], current: SNIPPET_VERSION, notes: { updatable: ['AGENTS.md'], sourceChanged: [], claudeNeedsImport: false } },
  };
  const lines = renderSnippet(kit.data.CONVENTIONS).trimEnd().split('\n').slice(0, 15);
  const rows = ['# demo-shop', '', ...lines, '…'].map((line, i) => `<div><i>${i + 1}</i><span class="${line.startsWith('#') ? 'h' : line.startsWith('<!--') ? 'c' : ''}">${kit.escaped(line) || ' '}</span></div>`).join('');

  return {
    snippet: {
      html: kit.drawing(`<div class="tab">AGENTS.md</div><div class="code">${rows}</div>`,
        `body { padding: 0; } .tab { display: inline-block; padding: 8px 16px; border-top: 2px solid #0078d4; } .code { font: 13px/19px Consolas, monospace; padding: 6px 0 10px; border-top: 1px solid #2b2b2b; white-space: pre-wrap; } .code div { padding-left: 40px; text-indent: -40px; } .code i { display: inline-block; width: 40px; padding-right: 16px; text-align: right; color: #6e7681; font-style: normal; box-sizing: border-box; } .h { color: #569cd6; font-weight: 700; } .c { color: #6a9955; }`),
      width: 880, height: 440,
    },
    stale: {
      html: kit.settings('setup/mcp', over, { then: "document.documentElement.style.colorScheme = 'dark'; document.querySelector('#cpane-setup .tabs')?.remove(); document.querySelector('#cpane-setup-mcp .link[data-command=checkForUpdate]').previousElementSibling.remove();" }),
      width: 700, height: 500, cut: '#cpane-setup-mcp',
    },
  };
}
