/** The look of the manual tests page (issue #1264): a rail of steps at the left, one step open, its answer beside it or below it. */
import { BUTTONS_CSS } from './buttonsStyle';

const LINE = 'var(--vscode-panel-border, var(--vscode-contrastBorder))';
const GREEN = 'color-mix(in srgb, var(--vscode-charts-green) 75%, var(--vscode-foreground))';
const RED = 'color-mix(in srgb, var(--vscode-charts-red) 75%, var(--vscode-foreground))';
const box = (tone: string): string => `border: 1px solid ${tone}; border-radius: 4px; padding: 8px 10px; margin: 0 0 8px; background: color-mix(in srgb, ${tone} 10%, transparent);`;

export const MANUAL_STYLE = `  html, body { height: 100%; margin: 0; }
  *, *::before, *::after { box-sizing: border-box; }
  [hidden] { display: none !important; }
  body { display: grid; grid-template-rows: auto auto minmax(0, 1fr); padding: 0; font-family: var(--vscode-font-family); font-size: var(--vscode-font-size); line-height: 1.45;
    color: var(--vscode-foreground); background: var(--vscode-editor-background); }
  .bar { display: flex; flex-wrap: wrap; gap: 4px 7px; align-items: center; padding: 5px 12px; border-bottom: 1px solid ${LINE}; }
  h1 { flex: 0 1 auto; min-width: 90px; margin: 0; font-size: 1em; font-weight: 600; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .pill { flex: none; font-size: .85em; padding: 1px 8px; border-radius: 9px; color: var(--vscode-badge-foreground); background: var(--vscode-badge-background); }
  a { color: var(--vscode-textLink-foreground); }
  .pill.before { color: var(--vscode-foreground); background: color-mix(in srgb, var(--vscode-charts-yellow) 35%, transparent); }
  .pill.after { color: var(--vscode-foreground); background: color-mix(in srgb, var(--vscode-charts-purple) 45%, transparent); }
  .small { color: var(--vscode-descriptionForeground); font-size: .92em; }
  .gap { flex: 1; }
  .chip { display: inline-block; min-width: 20px; margin-right: 3px; padding: 1px 5px; text-align: center; font-size: .85em; border-radius: 9px; border: 1px solid ${LINE}; }
  .chip[data-is="passed"] { background: color-mix(in srgb, var(--vscode-charts-green) 55%, transparent); }
  .chip[data-is="failed"] { background: color-mix(in srgb, var(--vscode-charts-red) 55%, transparent); }
  .chip[data-is="skipped"], .chip[data-is="cannot_run"], .chip[data-is="automate"] { background: color-mix(in srgb, var(--vscode-foreground) 35%, transparent); }
  #number { font-family: var(--vscode-editor-font-family); white-space: nowrap; }
  #go { max-width: 220px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
${BUTTONS_CSS}
  button { border: 1px solid var(--vscode-button-border, var(--vscode-contrastBorder, transparent)); padding: 3px 10px; }
  button:hover:not(:disabled) { outline: 1px dashed var(--vscode-contrastActiveBorder, transparent); outline-offset: 1px; }
  button:focus-visible, textarea:focus-visible { outline: 1px solid var(--vscode-focusBorder); outline-offset: 1px; }
  button.tab, button.tab:hover:not(:disabled) { background: transparent; color: var(--vscode-descriptionForeground); border: 0; border-bottom: 2px solid transparent; border-radius: 0; }
  button.tab[aria-current="true"] { color: var(--vscode-foreground); border-bottom-color: var(--vscode-focusBorder); opacity: 1; }
  .pair { display: inline-flex; }
  .pair button { border-radius: 0; }
  .pair button[aria-pressed="true"] { color: var(--vscode-button-foreground); background: var(--vscode-button-background); }
  .guide { min-height: 0; display: grid; grid-template-columns: minmax(170px, 270px) minmax(0, 1fr); }
  .rail { overflow-y: auto; padding: 8px 0; border-right: 1px solid ${LINE}; }
  .rail button { display: block; width: 100%; padding: 8px 12px; text-align: left; white-space: normal; overflow-wrap: anywhere; color: var(--vscode-foreground); background: transparent;
    border: 0; border-left: 3px solid transparent; border-radius: 0; }
  .rail button:hover { background: var(--vscode-list-hoverBackground); }
  .rail button[aria-current="step"] { background: var(--vscode-list-inactiveSelectionBackground); border-left-color: var(--vscode-focusBorder); }
  .rail .small { display: block; }
  .rail details { margin: 10px 12px 0; padding-top: 8px; border-top: 1px solid ${LINE}; }
  .rail details div { margin-top: 4px; overflow-wrap: anywhere; }
  summary { cursor: pointer; }
  main { min-height: 0; display: flex; position: relative; }
  .step { flex: 1; min-width: 0; display: flex; flex-direction: column; }
  .inside { flex: 1; min-height: 0; overflow-y: auto; padding: 14px 20px; }
  h2 { margin: 0 0 10px; font-size: 1.35em; font-weight: 600; overflow-wrap: anywhere; }
  h3 { margin: 10px 0 2px; font-size: .85em; font-weight: 600; letter-spacing: .04em; text-transform: uppercase; color: var(--vscode-descriptionForeground); }
  h3:first-child { margin-top: 0; }
  .said { white-space: pre-wrap; overflow-wrap: anywhere; }
  .good { color: ${GREEN}; } .bad { color: ${RED}; }
  ol { margin: 0; padding-left: 22px; }
  code { display: block; margin: 2px 0 6px; padding: 5px 9px; white-space: pre-wrap; overflow-wrap: anywhere; font-family: var(--vscode-editor-font-family); background: var(--vscode-textCodeBlock-background); border-radius: 3px; }
  .build { ${box('var(--vscode-charts-blue)')} } .build.after, .whyafter { ${box('var(--vscode-charts-purple)')} }
  .was { ${box('var(--vscode-charts-yellow)')} } .fixed { ${box('var(--vscode-charts-green)')} }
  body.wide .two { display: grid; grid-template-columns: minmax(0, 1fr) minmax(260px, 430px); gap: 0 18px; }
  .answer { padding-top: 10px; margin-top: 12px; border-top: 1px solid ${LINE}; }
  body.wide .answer { padding: 0 0 0 16px; margin: 0; border-top: 0; border-left: 1px solid ${LINE}; }
  .choices { display: flex; flex-wrap: wrap; gap: 5px; margin: 4px 0; }
  .choices button[aria-pressed="true"] { opacity: 1; font-weight: 600; color: var(--vscode-foreground); border-color: currentColor; box-shadow: inset 0 0 0 1px currentColor; background: transparent; }
  .choices button[data-answer="passed"][aria-pressed="true"] { border-color: var(--vscode-charts-green); box-shadow: inset 0 0 0 1px var(--vscode-charts-green); }
  .choices button[data-answer="failed"][aria-pressed="true"] { border-color: var(--vscode-charts-red); box-shadow: inset 0 0 0 1px var(--vscode-charts-red); }
  textarea { display: block; width: 100%; margin: 6px 0; padding: 5px 7px; resize: vertical; font: inherit; color: var(--vscode-input-foreground); background: var(--vscode-input-background);
    border: 1px solid var(--vscode-input-border, var(--vscode-panel-border)); border-radius: 2px; }
  textarea::placeholder { color: var(--vscode-input-placeholderForeground); }
  textarea:disabled { opacity: .85; }
  .picture { display: flex; gap: 9px; align-items: flex-start; margin-top: 8px; }
  .picture textarea { flex: 1; margin: 0; }
  .picture .thumb { flex: none; width: 150px; min-height: 40px; padding: 0; background: transparent; cursor: zoom-in; }
  .picture .thumb img { display: block; max-width: 100%; max-height: 110px; margin: auto; }
  .foot { display: flex; gap: 8px; align-items: center; padding: 8px 20px; border-top: 1px solid ${LINE}; }
  .notice { padding: 6px 12px; border-bottom: 1px solid ${LINE}; background: color-mix(in srgb, var(--vscode-charts-yellow) 15%, transparent); }
  #big { position: absolute; inset: 0; z-index: 1; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 6px; padding: 10px; border: 0; cursor: zoom-out;
    color: var(--vscode-foreground); background: var(--vscode-editor-background); }
  #big img { max-width: 100%; max-height: calc(100% - 2em); min-height: 0; object-fit: contain; }
  @media (max-width: 760px) { .guide { grid-template-columns: 150px minmax(0, 1fr); } body.wide .two { display: block; } body.wide .answer { padding: 10px 0 0; margin-top: 12px; border-left: 0; border-top: 1px solid ${LINE}; } }
`;
