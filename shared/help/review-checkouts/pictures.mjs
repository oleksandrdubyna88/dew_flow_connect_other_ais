/** The list is VS Code's own; its lines come from the product's own words for each state. */
const CSS = `
  .pick { width: 600px; padding: 10px; border: 1px solid var(--vscode-panel-border); border-radius: 8px; background: var(--vscode-editorWidget-background); }
  .ask { padding: 5px 9px; margin-bottom: 8px; border: 1px solid var(--vscode-focusBorder); border-radius: 3px; background: var(--vscode-input-background); color: var(--vscode-descriptionForeground); }
  .line { padding: 6px 9px; border-radius: 4px; } .line.here { background: #04395e; } .line small { display: block; margin-top: 2px; color: var(--vscode-descriptionForeground); }`;

export async function pictures(kit) {
  const { treeLine } = kit.from('reviewTree.js');
  const home = '/home/alex/.local/share/coai-mcp/review-worktrees';
  const line = ([repo, sha, days, state, digest]) => ({ repository: `/home/alex/work/${repo}/.git`, repoPath: `/home/alex/work/${repo}`, sha, created: kit.data.ago(60 * 24 * days), state, path: `${home}/coai-review-${digest}-${sha}` });
  const trees = [['billing', 'c51e8f90ab41', 9, 'unreachable', '7d20b6e1'], ['shop', 'a07c3316f5d8', 3, 'ready', '19fa4c08'], ['shop', '4be19d2c07a6', 1, 'ready', '19fa4c08']].map(line);
  const rows = trees.map((tree, at) => `<div class="line${at === 1 ? ' here' : ''}">${kit.escaped(treeLine(tree))}<small>${kit.escaped(tree.path)}</small></div>`).join('');

  return { list: { html: kit.drawing(`<div class="pick"><div class="ask">${trees.length} review checkouts on this machine</div>${rows}</div>`, CSS), width: 660, height: 260 } };
}
