/** A few lines in the form of the server's log; the words of each line are the server's, everything else is made up. */
const LINES = [
  ['09:42:31', 'INF', 'round 2 CodeReview opening: 2 reviewer(s) — codex/Architecture[architecture, 48210 bytes], local/Conventions[conventions, 51877 bytes]; working dir /home/alex/work/shop, timeout 15 min'],
  ['09:42:31', 'INF', 'reviewer codex/Architecture started Stage=CodeReview Round=2'],
  ['09:42:31', 'INF', 'reviewer local/Conventions started Stage=CodeReview Round=2'],
  ['09:42:33', 'WRN', 'reviewer local/Conventions FAILED after 1.9s: exit 69: no answer at http://localhost:8080 Stage=CodeReview Round=2'],
  ['09:44:10', 'INF', 'reviewer codex/Architecture answered in 98.6s: 2 finding(s), 41230 in / 1874 out tokens Stage=CodeReview Round=2'],
  ['09:44:10', 'INF', 'round 2 CodeReview revise: 1 gating finding(s); 1 of 2 reviewers answered; 41230 in / 1874 out tokens (no cost reported) over 98.7s'],
];
const CSS = `.file { width: 820px; padding: 14px 16px; border: 1px solid var(--vscode-panel-border); border-radius: 6px; background: var(--vscode-editorWidget-background); font: 12px/1.7 monospace; }
  .file div { padding-left: 2em; text-indent: -2em; } .file .WRN { color: #e2c04a; }`;

export async function pictures(kit) {
  const lines = LINES.map(([at, level, text]) => `<div class="${level}">${kit.escaped(`[${at} ${level}] coai-mcp#4127 ${text}`)}</div>`).join('');

  return { file: { html: kit.drawing(`<div class="file">${lines}</div>`, CSS), width: 890, height: 330 } };
}
