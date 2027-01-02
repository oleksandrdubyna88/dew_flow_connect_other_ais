/**
 * What the Settings page does for the model lists on a Team server's card (`teamManageView.ts`): a typed name is added, and it stays in its box, with the focus
 * where it was, while the card around it is drawn anew. The ticks themselves are ordinary commands, kept by the host (`teamServerManage.ts`).
 */
export function teamManageScript(): string {
  return `
  const teamNames = Object.assign({}, (vscode.getState() || {}).teamNames || {});
  function keepTeamName(box, text) {
    teamNames[box.dataset.teamName] = text;
    vscode.setState(Object.assign({}, vscode.getState() || {}, { teamNames: teamNames }));
  }
  function fillTeamNames(within) {
    for (const box of Array.prototype.slice.call(within.querySelectorAll('[data-team-name]'))) { box.value = teamNames[box.dataset.teamName] || ''; }
  }
  function addTeamName(box) {
    const name = box ? String(box.value || '').trim() : '';
    if (!name) { return; }
    box.value = '';
    keepTeamName(box, '');
    send({ type: 'command', command: 'addTeamModel', id: JSON.stringify(JSON.parse(box.dataset.teamName).concat(name)) }, box);
  }
  document.addEventListener('input', (event) => {
    const box = event.target;
    if (box && box.dataset && box.dataset.teamName !== undefined) { keepTeamName(box, box.value || ''); }
  });
  document.addEventListener('keydown', (event) => {
    const box = event.target;
    if (event.key === 'Enter' && !event.isComposing && box && box.dataset && box.dataset.teamName !== undefined) { addTeamName(box); }
  });
  document.addEventListener('click', (event) => {
    const pressed = event.target;
    const add = pressed && typeof pressed.closest === 'function' ? pressed.closest('[data-team-add]') : null;
    if (add) { addTeamName(document.getElementById(add.dataset.teamAdd)); }
  });
  const sameSpot = (el) => [el.dataset.command, el.dataset.id, el.id].join('|');
  // Called by the shared script just before it replaces a region; what it returns is called just after.
  function keepIn(region) {
    const held = document.activeElement;
    const inside = !!held && typeof region.contains === 'function' && region.contains(held);
    const spot = inside ? sameSpot(held) : '';
    const caret = inside && isTyped(held) ? [held.selectionStart, held.selectionEnd] : null;
    return () => {
      fillTeamNames(region);
      const again = inside ? Array.prototype.slice.call(region.querySelectorAll('button, input')).find((el) => sameSpot(el) === spot) : undefined;
      if (!again) { return; }
      again.focus();
      if (caret) { again.setSelectionRange(caret[0], caret[1]); }
    };
  }
  fillTeamNames(document);`;
}
