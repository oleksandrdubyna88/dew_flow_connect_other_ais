/** Setup › MCP server with an update on offer, its table of clients, and the ⋯ menu of the sidebar, which VS Code draws. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const then = "document.documentElement.style.colorScheme = 'dark'; document.querySelector('#cpane-setup .tabs')?.remove();";
  const over = {
    settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS },
    server: { kind: 'known', version: '3.5.0', remembered: false, updateOffered: true },
    latestServerVersion: '3.6.0',
    mcpClients: [
      { label: 'Claude Code (this machine)', path: '~/.claude.json', state: 'registered', note: 'A project entry for this folder registers coai too, and it takes precedence over this one.' },
      { label: 'Claude Code (this project)', path: '.mcp.json', state: 'not registered', note: '' },
      { label: 'VS Code (this project)', path: '.vscode/mcp.json', state: 'no file', note: '' },
    ],
  };
  const page = (more = '') => kit.settings('setup/mcp', over, { then: then + more });
  const items = ['Install the MCP server…', 'Copy the MCP config block', 'Copy the coai snippet (v24)', '', 'Export config', 'Import config', '', 'CoAI: hosts read over ssh'];
  const menu = items.map((one) => (one === '' ? '<hr>' : `<div>${kit.escaped(one)}</div>`)).join('');

  return {
    menu: {
      html: kit.drawing(`<div class="bar"><b>CONNECTOTHERAIS</b><span>?</span><span>⚙</span><span>☰</span><span><svg width="14" height="14" viewBox="0 0 16 16" fill="none" stroke="#ccc"><path d="M6 1.5h4v4H6zM1.5 10.5h4v4h-4zM10.5 10.5h4v4h-4zM8 5.5V8M3.5 10.5V8h9v2.5"/></svg></span><span class="on">⋯</span></div><div class="menu">${menu}</div>`,
        `.bar { display: flex; gap: 12px; align-items: center; width: 330px; font-size: 11px; } .bar b { flex: 1; font-weight: 400; } .bar span { font-size: 15px; } .bar .on { background: #37373d; border-radius: 4px; padding: 0 5px; }
         .menu { margin: 6px 0 0 70px; width: 270px; background: #1f1f1f; border: 1px solid #454545; border-radius: 6px; padding: 4px 0; } .menu div { padding: 4px 22px; } .menu hr { border: 0; border-top: 1px solid #454545; margin: 4px 0; }`),
      width: 370, height: 320,
    },
    server: {
      html: kit.settings('setup/mcp', { ...over, mcpClients: [] }, { then: `${then} document.querySelector('#cpane-setup-mcp .add').nextElementSibling.remove();` }),
      width: 620, height: 500, cut: '#cpane-setup-mcp',
    },
    clients: { html: page("document.querySelector('#cpane-setup-mcp .map').style.marginTop = '24px';"), width: 760, height: 900, cut: '#cpane-setup-mcp .map' },
  };
}
