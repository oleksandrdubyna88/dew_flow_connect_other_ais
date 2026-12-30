/**
 * The buttons of a page, in the theme's colours: the bare button is the primary one, `secondary` the quiet one, and a disabled one does not look
 * pressable and does not answer the pointer. It was the Review rounds page's own; a gate file's page (issue #1228) needs the same.
 */
export const BUTTONS_CSS = `  button { background: var(--vscode-button-background); color: var(--vscode-button-foreground); border: none; border-radius: 2px; padding: 4px 10px; font: inherit; cursor: pointer; }
  button.secondary { background: var(--vscode-button-secondaryBackground); color: var(--vscode-button-secondaryForeground); }
  button:disabled, button.secondary:disabled { opacity: .5; cursor: default; }
  button:hover:not(:disabled) { background: var(--vscode-button-hoverBackground); }
  button.secondary:hover:not(:disabled) { background: var(--vscode-button-secondaryHoverBackground); }`;
