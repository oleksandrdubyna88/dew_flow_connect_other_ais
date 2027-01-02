import { TONE_CSS } from './textTone';
import { ZOOM_CSS } from './zoomControl';

/** The look of the help page. A picture is dark in every theme, so it stands in a border of the theme. */
export const HELP_CSS = `
  body { font-family: var(--vscode-font-family); color: var(--vscode-foreground);
         background: var(--vscode-editor-background); padding: 16px 24px; max-width: 900px;
         margin: 0 auto; }
  .topBar { display: flex; align-items: center; gap: 12px; margin-bottom: 14px; }
  .topBar .crumbs { flex: 1; min-width: 0; opacity: .8; }
  .crumbs a { cursor: pointer; text-decoration: underline; }
  .searchRow { display: flex; justify-content: center; margin: 4px 0 18px; }
  #search { width: min(520px, 100%); padding: 8px 12px; font-size: 1.05em;
            background: var(--vscode-input-background); color: var(--vscode-input-foreground);
            border: 1px solid var(--vscode-input-border, transparent); border-radius: 4px; }
  select { background: var(--vscode-dropdown-background); color: var(--vscode-dropdown-foreground);
           border: 1px solid var(--vscode-dropdown-border, transparent); padding: 4px 6px; }
  button { padding: 6px 14px; border: none; border-radius: 3px; cursor: pointer;
           background: var(--vscode-button-background); color: var(--vscode-button-foreground); }
  button.secondary { background: var(--vscode-button-secondaryBackground);
                     color: var(--vscode-button-secondaryForeground);
                     border: 1px solid var(--vscode-button-border, var(--vscode-widget-border, #666)); }
  ul.index { list-style: none; padding: 0; margin: 0; }
  ul.index li { padding: 10px 12px; border: 1px solid var(--vscode-widget-border, #3c3c3c);
                border-radius: 4px; margin-bottom: 8px; cursor: pointer; }
  ul.index li:hover { background: var(--vscode-list-hoverBackground); }
  ul.index li .lead { opacity: .75; font-size: .92em; margin-top: 3px; }
  article h2 { margin: 0 0 6px; }
  article h3 { margin: 18px 0 4px; font-size: 1em; opacity: .85; text-transform: uppercase;
               letter-spacing: .06em; }
  article p { margin: 0; line-height: 1.5; }
  .fallback { color: var(--vscode-editorWarning-foreground, #cca700); font-style: italic; }
  .hidden { display: none; }
  .empty { opacity: .7; font-style: italic; }
  .promptBlock { margin: 10px 0 18px; }
  .promptId { font-family: var(--vscode-editor-font-family); opacity: .7; margin-bottom: 4px; }
  pre.prompt { white-space: pre-wrap; overflow-x: auto; padding: 10px 12px; margin: 0;
               background: var(--vscode-textCodeBlock-background, rgba(127,127,127,.12));
               border: 1px solid var(--vscode-widget-border, #3c3c3c); border-radius: 4px;
               font-family: var(--vscode-editor-font-family); font-size: .92em; }
  h2.group { font-size: 1.05em; margin: 20px 0 8px; opacity: .85; }
  article code { font-family: var(--vscode-editor-font-family); font-size: .95em; background: var(--vscode-textCodeBlock-background, rgba(127,127,127,.15)); border-radius: 3px; padding: 0 4px; }
  article p + p, article ul + p, article p + ul { margin-top: 8px; }
  figure { margin: 14px 0 18px; }
  figure img { display: block; max-width: 100%; height: auto; }
  figcaption { margin-top: 6px; opacity: .8; font-size: .95em; line-height: 1.45; }
  button.picture { display: block; max-width: 100%; padding: 0; background: none; cursor: zoom-in; border-radius: 4px; overflow: hidden;
                   border: 1px solid var(--vscode-contrastBorder, var(--vscode-widget-border, #666)); }
  button.picture:focus-visible, ul.index li:focus-visible { outline: 2px solid var(--vscode-focusBorder); outline-offset: 2px; }
  .large { position: fixed; inset: 0; overflow: auto; padding: 24px; cursor: zoom-out; background: var(--vscode-editor-background); z-index: 10; }
  .large img { display: block; margin: auto; max-width: none; }
  section.error { border: 1px solid var(--vscode-widget-border, #3c3c3c); border-radius: 4px; padding: 10px 14px; margin: 12px 0; }
  section.error h4 { margin: 0 0 8px; font-size: 1em; }
  section.error dt { font-weight: 600; margin-top: 6px; }
  section.error dd { margin: 2px 0 0; }
  button.link { display: inline-block; margin: 8px 0 0; padding: 0; border: 0; background: none; font: inherit; cursor: pointer; text-decoration: underline; color: var(--vscode-textLink-foreground); }
  .problem { border-left: 3px solid var(--vscode-errorForeground); padding: 8px 12px; }
  ${ZOOM_CSS}
  ${TONE_CSS}
`;
