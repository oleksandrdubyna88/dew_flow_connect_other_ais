/** The page's own half of the counted Consultations tab (`consultStatsHtml.ts`): its style and its script, in a leaf that the page module can import. */
export const CONSULT_STATS_CSS = `
  #consult-stats h3 { margin: 16px 0 6px; font-size: 1.05em; }
  #consult-stats h3.chosen { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; }
  .consult-box { max-height: 420px; overflow: auto; }
  .consult-box th { cursor: default; white-space: nowrap; z-index: 1; }
  .consult-box td { white-space: normal; }
  .consult-works td:first-child { min-width: 150px; overflow-wrap: anywhere; }
  .consult-works th:first-child, .consult-works td:first-child { position: sticky; left: 0; background: var(--vscode-editor-background); }
  .consult-works th:first-child { z-index: 2; }
  .consult-works td > span, .consult-works .pick > span { display: block; white-space: nowrap; }
  .consult-works .sum td { font-weight: 600; }
  .consult-works .sum .dim, .consult-works .sum .bad { font-weight: 400; }
  .consult-calls td:nth-child(1), .consult-calls td:nth-child(2) { min-width: 90px; }
  .consult-calls td.what { min-width: 200px; }
  .consult-calls td:nth-child(5) { overflow-wrap: anywhere; min-width: 110px; }
  .consult-calls td:nth-child(7) { min-width: 130px; }
  .consult-calls .num, .consult-calls td:nth-child(4) div, .consult-calls button.decided { white-space: nowrap; }
  .consult-who { width: auto; }
  .consult-who th, .consult-who td { padding-right: 18px; }
  #consult-stats .dim { color: var(--vscode-descriptionForeground); }
  #consult-stats .bad { color: var(--vscode-errorForeground); }
  #consult-stats .good { color: color-mix(in srgb, var(--vscode-charts-green) 75%, var(--vscode-foreground)); }
  #consult-stats .pick { background: none; border: none; border-radius: 2px; padding: 0 2px; margin: 0 -2px; color: inherit; font: inherit; text-align: left; }
  #consult-stats td:first-child > .pick, .consult-aside .pick { color: var(--vscode-textLink-foreground); text-decoration: underline; }
  #consult-stats .pick:hover:not(:disabled) { background: var(--vscode-list-hoverBackground); text-decoration: underline; }
  #consult-stats .pick.on { background: var(--vscode-list-inactiveSelectionBackground); outline: 1px solid var(--vscode-focusBorder); }
  .consult-aside { margin: 8px 0 0; color: var(--vscode-descriptionForeground); }
`;

/**
 * The boxes keep where they were scrolled to, and the keyboard keeps its place, when a push replaces them. `consultCounted` says whether the server counted over the period: then nothing is hidden here, and the
 * page marks the period that the numbers are of.
 */
export const CONSULT_STATS_SCRIPT = `
  function consultCounted() {
    var view = document.getElementById('consult-stats');
    var period = view && view.getAttribute('data-of-period');
    if (!period) { return false; }
    consultationsPeriod = period;
    markPeriod('consultations', consultationsPeriod);
    document.getElementById('consultations-none').hidden = true;
    return true;
  }
  function keepingPlace(body, draw) {
    var at = Array.prototype.map.call(body.querySelectorAll('.consult-box'), function (one) { return [one.scrollLeft, one.scrollTop]; });
    var pressed = document.activeElement && document.activeElement.closest('#consult-stats .pick');
    var id = pressed ? pressed.getAttribute('data-place') : null;
    draw();
    var boxes = body.querySelectorAll('.consult-box');
    if (boxes.length === at.length) { Array.prototype.forEach.call(boxes, function (one, i) { one.scrollLeft = at[i][0]; one.scrollTop = at[i][1]; }); }
    if (id === null) { return; }
    Array.prototype.forEach.call(body.querySelectorAll('[data-place]'), function (one) {
      if (one.getAttribute('data-place') === id) { one.focus(); }
    });
  }
`;
