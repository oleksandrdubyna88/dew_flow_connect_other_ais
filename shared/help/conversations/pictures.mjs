/**
 * The list is VS Code's own quick pick and the two tabs are VS Code's own editors, so both pictures are drawings. The rows of the list
 * and their words come from the product (`conversationPicker.ts`).
 */
const CSS = `
  .win { border: 1px solid #3c3c3c; background: var(--vscode-editor-background); width: 700px; }
  .strip { display: flex; background: #181818; border-bottom: 1px solid #2b2b2b; } .strip span { padding: 9px 18px; color: #9d9d9d; border-right: 1px solid #2b2b2b; } .strip .on { background: #1f1f1f; color: #fff; border-top: 2px solid #0078d4; padding-top: 7px; }
  .body { height: 172px; padding: 16px 20px; line-height: 1.6; box-sizing: border-box; } .me { background: #2a2d2e; border-radius: 6px; padding: 7px 12px; display: inline-block; margin-bottom: 10px; } .right { text-align: right; } .name { color: #89b4fa; font-size: 12px; }
  .keys { display: flex; align-items: center; gap: 8px; padding: 10px 20px; border-top: 1px solid #2b2b2b; color: #9d9d9d; height: 26px; } kbd { font: 12px var(--vscode-font-family); border: 1px solid #5a5a5a; border-bottom-width: 2px; border-radius: 4px; padding: 2px 7px; color: #ddd; } .hit kbd { background: #0078d4; color: #fff; border-color: #0078d4; }
  .pick { width: 620px; border: 1px solid #454545; border-radius: 6px; background: #222; } .pick h4 { display: flex; margin: 0; padding: 8px 12px; font-weight: 400; } .pick i { flex: 1; } .box { margin: 0 10px 8px; padding: 6px 9px; border: 1px solid #0078d4; background: #313131; color: #9d9d9d; }
  .line { display: flex; gap: 8px; padding: 5px 14px; align-items: baseline; } .line.on { background: #04395e; } .line small { color: #a8a8a8; flex: 1; white-space: nowrap; } .sec { color: #9d9d9d; font-size: 11px; text-align: right; border-top: 1px solid #3a3a3a; padding: 3px 12px 0; } .more { color: #a8a8a8; font-size: 12px; margin-top: -3px; padding: 0 14px 6px; } .more.on { background: #04395e; }`;
const svg = (path) => `<svg width="16" height="16" viewBox="0 0 16 16" fill="none" stroke="#ccc" stroke-width="1.2">${path}</svg>`;
const GLOBE = svg('<circle cx="8" cy="8" r="6"/><path d="M2 8h12M8 2c-5 4-5 8 0 12 5-4 5-8 0-12"/>');
const TRASH = svg('<path d="M3 4.5h10M6 4V2.500h4V4M4.500 4.500l.5 9h6l.5-9"/>');

export async function pictures(kit) {
  const { pickerRows } = kit.from('conversationPicker.js');
  const { NOW, REPOS } = kit.data;
  const ago = (minutes) => NOW - minutes * 60_000;
  const old = (id, title, modelId, turns, lastLine, minutes) => ({ version: 1, id, rev: 1, title, modelId, turns, lastLine, source: { kind: 'none' }, workspace: REPOS.shop, updatedAt: ago(minutes) });
  const rows = pickerRows({
    now: NOW, query: '', everywhere: false, narrowed: false, workspace: REPOS.shop, elsewhere: new Set(['d']), index: { kind: 'ready' }, folders: new Map(),
    open: [{ id: 'a', title: 'Cart total', modelId: 'Gemini 3.8 Flash', turns: 2, lastLine: 'Ask for the price to be part of the key too.', updatedAt: ago(4) }],
    stored: [old('b', 'Login again', 'GPT-5.6', 5, 'The cookie ends too early; renew it on every request.', 95), old('c', 'checkout.ts', 'Gemini 3.8 Flash', 1, 'This function checks the address before it asks for the card.', 1500), old('d', 'Order list', 'GPT-5.6', 3, 'Sort by the date of the order, not of the payment.', 3100)],
  });
  const { escaped } = kit;
  let first = true;
  const line = (row) => {
    if (row.kind === 'section') { return `<div class="sec">${escaped(row.label)}</div>`; }
    const on = first ? ' on' : ''; first = false;

    return `<div class="line${on}"><span>${escaped(row.label)}</span><small>${escaped(row.description ?? '')}</small>${row.where === 'closed' ? TRASH : ''}</div><div class="more${on}">${escaped(row.detail ?? '')}</div>`;
  };
  const list = `<div class="pick"><h4><i></i>Conversations in this folder<i></i>${GLOBE}</h4><div class="box">Type to find a conversation by its title, its model, or the last thing said in it</div>${rows.map(line).join('')}</div>`;

  const CLAUDE = '<span class="me">Show the total above the button.</span><br>Done. The total is now computed once, behind a memo that is keyed by the cart revision. The three tests of the cart pass.';
  const CHAT = '<div class="right"><span class="me">Explain this in plain words.</span></div><div class="name">Gemini 3.8 Flash</div>The page remembers the total of the cart. It adds the prices up again only when the cart changes.';
  const win = (chat, hit, words) => kit.drawing(`<div class="win"><div class="strip"><span${chat ? '' : ' class="on"'}>✳ Cart total</span><span${chat ? ' class="on"' : ''}>Cart total</span></div><div class="body">${chat ? CHAT : CLAUDE}</div><div class="keys${hit ? ' hit' : ''}"><kbd>Ctrl</kbd><kbd>Alt</kbd><kbd>G</kbd> ${words}</div></div>`, CSS);

  return {
    'there-and-back': {
      width: 760, height: 360, cut: '.win',
      frames: [
        { html: win(false, false, 'The tab of Claude Code'), ms: 2400 }, { html: win(false, true, 'goes to its chat'), ms: 1300 },
        { html: win(true, false, 'The chat of that tab'), ms: 2800 }, { html: win(true, true, 'goes back'), ms: 1300 },
      ],
    },
    list: { html: kit.drawing(list, CSS), width: 680, height: 460, cut: '.pick' },
  };
}
