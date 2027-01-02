/**
 * The view Saved sessions is VS Code's own tree, so both pictures are drawings. Its rows and their words come from the product
 * (`sessionsTree.ts`, `sessionsView.ts`, `startWorkspace.ts`), read from a made-up answer of creds and made-up records.
 */
const LINES = {
  rocket: '<path d="M6 10.5c0-4 2-7 7.5-8 0 5.5-3 7.5-7 8zM6 8H3.5L5 5.5h2.5M8 10.5V13l2.5-1.5V9M5.5 11l-2.5 2.5"/><circle cx="10" cy="6" r="1"/>', info: '<circle cx="8" cy="8" r="6"/><path d="M8 7v4M8 5v.5"/>',
  server: '<rect x="2.5" y="3" width="11" height="4"/><rect x="2.5" y="9" width="11" height="4"/>', account: '<circle cx="8" cy="5.5" r="2.5"/><path d="M3 14c0-6 10-6 10 0"/>',
  terminal: '<rect x="2" y="3" width="12" height="10"/><path d="M4.5 6l2 2-2 2M8 10h3"/>', 'circle-outline': '<circle cx="8" cy="8" r="5"/>',
  'circle-slash': '<circle cx="8" cy="8" r="5"/><path d="M4.5 11.5l7-7"/>', watch: '<circle cx="8" cy="8" r="5"/><path d="M8 5v3l2 1.5"/>',
  attach: '<path d="M4 3l9 5-9 5z"/>', resume: '<path d="M4 3v10M7 3l7 5-7 5z"/>', exclude: '<path d="M3 8h10"/>', add: '<path d="M8 3v10M3 8h10"/>',
  refresh: '<path d="M13 8a5 5 0 1 1-1.6-3.7M13 2.5v3h-3"/>', all: '<path d="M2.5 3.5l5 4.5-5 4.5zM8.5 3.5l5 4.5-5 4.5z"/>',
};
/** A plain line drawing of an icon; the real ones are in a font of VS Code. */
export const icon = (name, colour = 'currentColor') => `<svg width="16" height="16" viewBox="0 0 16 16" fill="none" stroke="${colour}" stroke-width="1.3">${LINES[name] ?? ''}</svg>`;

export const CSS = `
  .box { border: 1px solid #3c3c3c; background: var(--vscode-sideBar-background); }
  .head { display: flex; align-items: center; gap: 10px; padding: 8px 10px; font-size: 11px; font-weight: 600; text-transform: uppercase; letter-spacing: .04em; }
  .head i { flex: 1; }
  .row { display: flex; align-items: center; gap: 6px; height: 24px; padding-right: 8px; white-space: nowrap; overflow: hidden; }
  .row small { color: var(--vscode-descriptionForeground); font-size: 12px; overflow: hidden; text-overflow: ellipsis; flex: 1; }
  .row.on { background: #2a2d2e; } .row.grey svg:nth-of-type(1) { color: #8c8c8c; }
  .twist { width: 10px; color: #9d9d9d; } .press { display: inline-flex; padding: 2px; border-radius: 4px; } .press.now { background: #0078d4; }
  .term { font: 12.5px/1.55 var(--vscode-editor-font-family); white-space: pre-wrap; } .dim { color: #8c8c8c; } .ok { color: #89d185; } .blue { color: #4daafc; }
  .tabs { display: flex; align-items: center; gap: 14px; border-bottom: 1px solid #2b2b2b; padding: 7px 12px; color: #9d9d9d; }
  .tabs b { color: #fff; font-weight: 400; border-bottom: 1px solid #0078d4; padding-bottom: 4px; }`;

/** The rows of the view as HTML; `on` is the row under the mouse, `pressed` its pressed button. */
export function tree(kit, { open, on = '', pressed = '', title = true }) {
  const { buildSessionsTree } = kit.from('sessionsTree.js');
  const { viewItems } = kit.from('sessionsView.js');
  const { startRowWords } = kit.from('startWorkspace.js');
  const wsl = 'wsl:aaaaaaaa:demo';
  const made = buildSessionsTree({
    entries: [{ id: 'host1', name: 'build-server', kind: 'ssh', folder: '', host: kit.data.HOSTS.build, user: 'alex' }], folders: [], openTerminals: open, localHere: () => true,
    records: [
      { hostEntryId: wsl, sessionName: 'shop-cart', hostName: 'WSL: demo', user: 'alex' }, { hostEntryId: wsl, sessionName: 'shop-login', hostName: 'WSL: demo', user: 'alex' },
      { hostEntryId: 'host1', sessionName: 'api-orders', hostName: 'build-server', user: 'alex' }, { hostEntryId: 'host1', sessionName: 'old-tests', hostName: 'build-server', user: 'alex', excluded: true },
    ],
  });
  const first = { ...startRowWords({ uri: 'file:///c%3A/work', label: 'demo-shop', path: 'C:\\work\\demo-shop', distro: '' }, false), id: 'start', description: '', icon: 'rocket', collapsible: 'none', children: [] };
  const buttons = (row) => (row.label === on ? ['attach', 'resume', 'exclude'].map((name) => `<span class="press${name === pressed ? ' now' : ''}">${icon(name)}</span>`).join('') : '');
  const line = (row, depth) => `<div class="row${row.label === on ? ' on' : ''}${row.icon === 'circle-slash' ? ' grey' : ''}" style="padding-left:${8 + depth * 14}px"><span class="twist">${row.collapsible === 'none' ? '' : '⌄'}</span>${icon(row.icon)}<span>${kit.escaped(row.label)}</span><small>${kit.escaped(row.description)}</small>${buttons(row)}</div>${row.children.map((one) => line(one, depth + 1)).join('')}`;
  const head = title ? `<div class="head">Saved sessions<i></i>${icon('refresh')}${icon('add')}</div>` : '';

  return `<div class="box">${head}${[first, ...viewItems([], { kind: 'ready', tree: made, foldersNote: '' })].map((row) => line(row, 0)).join('')}</div>`;
}

export async function pictures(kit) {
  const TITLE = 'Creds SSH: build-server [api-orders]';
  const state = (left, right, tab) => kit.drawing(`<div class="two"><div>${left}</div><div class="box side"><div class="tabs"><b>Terminal</b><span>${tab}</span></div><div class="term">${right}</div></div></div>`,
    `${CSS} .two { display: grid; grid-template-columns: 400px 1fr; gap: 12px; } .side { background: var(--vscode-editor-background); min-height: 268px; } .term { padding: 12px 14px; }`);
  const talk = '<span class="dim">Claude Code · the conversation goes on</span>\n\n&gt; Add a page with the open orders.\n\n<span class="ok">●</span> The page is there, and its three tests pass.\n  Next: the button that closes an order.\n\n&gt; <span class="dim">▏</span>';

  return {
    tree: { html: kit.drawing(`<div class="only">${tree(kit, { open: ['coai local: WSL: demo [shop-cart]'] })}</div>`, `${CSS} .only { width: 560px; }`), width: 620, height: 400, cut: '.only' },
    resume: {
      width: 900, height: 320, cut: '.two',
      frames: [
        { html: state(tree(kit, { open: [], on: 'api-orders', pressed: 'resume' }), '<span class="dim">No terminal is open.</span>', ''), ms: 2200 },
        { html: state(tree(kit, { open: [TITLE], on: 'api-orders' }), '<span class="dim">Connecting to build-server…</span>', TITLE), ms: 1800 },
        { html: state(tree(kit, { open: [TITLE] }), talk, TITLE), ms: 3500 },
      ],
    },
  };
}
