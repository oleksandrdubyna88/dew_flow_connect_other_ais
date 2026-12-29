/**
 * The page of one gate file's panel, `coai.gateView` (issue #1174, plan sections 6 and 7).
 *
 * <p>The server built the gate page, `gate.html`; this page only frames it and draws the choice OUTSIDE that frame, so
 * nothing in the file can press a button. The frame is a sandboxed `srcdoc` (scripts, no same origin, no forms, no
 * popups); a `srcdoc` frame inherits this page's CSP and can only narrow it, so the CSP allows exactly the two kit
 * scripts the server stored for this file, by hash, besides this page's own nonce. The design gate (layout A) gets a
 * choice bar under the frame; the architecture gate (layout B) gets a rail on the left with each variant's card, as the
 * file wrote it, as plain text. The page ignores every message from the frame.</p>
 */
import { escapeHtml } from './escapeHtml';
import { EX_UNKNOWN_MODE, type GateRow, gateStateText, variantName } from './gatesList';

export interface GatePanelInput {
  readonly nonce: string;
  readonly row: GateRow;
  /** The built page, `gate.html`, as the server wrote it. */
  readonly gateHtml: string;
}

/** What the host answers after a click: the sentence to show, and whether the choice is over (recorded or stale). */
export interface GateChooseResult {
  readonly type: 'result';
  readonly done: boolean;
  readonly sentence: string;
}

/** The CSP of the panel: its own nonce, the two kit hashes stored for this file, inline styles, data: images, nothing else. */
export function gatePanelCsp(nonce: string, row: GateRow): string {
  return `default-src 'none'; script-src 'nonce-${nonce}' '${row.pageScriptHash}' '${row.frameScriptHash}'; `
    + "style-src 'unsafe-inline'; img-src data:;";
}

/** The value of the frame's `sandbox` attribute: scripts, and nothing more. */
export const GATE_FRAME_SANDBOX = 'allow-scripts';

function card(row: GateRow, index: number): string {
  const one = row.cards[index]!;
  const list = (label: string, items: readonly string[]): string => items.length === 0
    ? ''
    : `<div class="label">${label}</div><ul>${items.map((item) => `<li>${escapeHtml(item)}</li>`).join('')}</ul>`;
  return `<section class="card" data-card="${escapeHtml(one.id)}">
  <h3>${escapeHtml(variantName(one.id))} · ${escapeHtml(one.name)}${one.id === row.recommended ? ' <span class="badge">Recommended</span>' : ''}</h3>
  <p>${escapeHtml(one.summary)}</p>
  ${list('Good', one.good)}${list('Bad', one.bad)}
  <div class="facts">Effort: ${escapeHtml(one.effort)} · Risk: ${escapeHtml(one.risk)}</div>
</section>`;
}

/** The choice: nothing preselected, one button per variant, "Neither", a note and Send — or, when there is nothing to choose, the state. */
function choice(row: GateRow): string {
  if (row.state !== 'waiting') {
    const more = row.state === 'picking' ? ' The person is asked only if they do not agree.' : '';
    return `<div class="choice"><div id="state" role="status">${escapeHtml(gateStateText(row))}.${more}</div></div>`;
  }
  const buttons = row.cards
    .map((one) => `<button type="button" data-choice="${escapeHtml(one.id)}" aria-pressed="false">${escapeHtml(variantName(one.id))} · ${escapeHtml(one.name)}</button>`)
    .join('\n    ');
  return `<div class="choice" id="choice">
  <div class="buttons">
    ${buttons}
    <button type="button" data-choice="neither" aria-pressed="false">Neither — draw new ones</button>
  </div>
  <label for="note">Note (needed for "Neither")</label>
  <textarea id="note" rows="2" placeholder="What the agent should keep in mind, or what new drawings must do differently"></textarea>
  <div class="send"><button type="button" id="send" disabled>Send</button> <span id="said" role="status"></span></div>
</div>`;
}

/** The panel's look: the choice bar under the frame (design), the rail beside it (architecture), and full screen. */
const PANEL_STYLE = `  html, body { height: 100%; margin: 0; }
  body { display: grid; grid-template-rows: auto 1fr auto; font-family: var(--vscode-font-family); font-size: var(--vscode-font-size);
    color: var(--vscode-foreground); background: var(--vscode-editor-background); }
  body.gate-architecture { grid-template-rows: auto 1fr; }
  header { display: flex; gap: 8px; align-items: center; padding: 6px 10px; border-bottom: 1px solid var(--vscode-panel-border); }
  header h1 { font-size: 1.05em; margin: 0; flex: 1; }
  .layout { display: contents; }
  body.gate-architecture .layout { display: grid; grid-template-columns: 300px 1fr; min-height: 0; }
  .stage { min-height: 0; display: flex; }
  .stage iframe { flex: 1; border: 0; width: 100%; height: 100%; background: #1e1e1e; }
  .rail { overflow-y: auto; padding: 8px 10px; border-right: 1px solid var(--vscode-panel-border); }
  .card { border: 1px solid var(--vscode-panel-border); border-radius: 4px; padding: 6px 8px; margin: 0 0 8px; }
  .card h3 { font-size: 1em; margin: 0 0 4px; }
  .card p { margin: 0 0 4px; } .card ul { margin: 0 0 4px; padding-left: 18px; }
  .label { font-weight: 600; } .facts { opacity: .85; }
  .badge { font-size: .85em; padding: 0 4px; border: 1px solid currentColor; border-radius: 3px; }
  .bar { border-top: 1px solid var(--vscode-panel-border); padding: 8px 10px; }
  .buttons { display: flex; flex-wrap: wrap; gap: 6px; margin-bottom: 6px; }
  .rail .buttons { flex-direction: column; }
  button[aria-pressed="true"] { outline: 2px solid var(--vscode-focusBorder); font-weight: 600; }
  textarea { width: 100%; box-sizing: border-box; }
  .send { margin-top: 6px; }
  body.full header .tools > :not(#full), body.full .bar, body.full .rail { display: none; }
  body.full .layout { grid-template-columns: 1fr; }
`;

/**
 * The panel's own script: the choice, Send, Save a copy and full screen. It posts only to VS Code, tells the frame once that
 * it is embedded, and ignores every message from the frame.
 */
const PANEL_SCRIPT = `(function () {
  'use strict';
  const vscode = acquireVsCodeApi();
  const frame = document.getElementById('gate');
  const send = document.getElementById('send');
  const note = document.getElementById('note');
  const said = document.getElementById('said');
  const choices = Array.from(document.querySelectorAll('[data-choice]'));
  let picked = '';

  // The page in the frame is told it is inside VS Code, so it hides its own rail and full-screen button: now, and again once
  // it loaded, because a srcdoc frame can finish loading before this listener exists (the page takes the word twice alike).
  // The target is '*' because a sandboxed srcdoc frame has an opaque origin no name can match; the message carries one word.
  function embed() {
    frame.contentWindow.postMessage({ coai: 'embedded' }, '*'); // NOSONAR: an opaque-origin frame has no origin to name
  }
  frame.addEventListener('load', embed);
  embed();

  choices.forEach(function (button) {
    button.addEventListener('click', function () {
      picked = button.getAttribute('data-choice');
      choices.forEach(function (other) { other.setAttribute('aria-pressed', String(other === button)); });
      send.disabled = false;
      said.textContent = '';
    });
  });

  if (send) {
    send.addEventListener('click', function () {
      const text = note.value.trim();
      if (picked === '') {
        return;
      }
      if (picked === 'neither' && text === '') {
        said.textContent = '"Neither" needs a note: say what the new drawings must do differently.';
        note.focus();
        return;
      }
      send.disabled = true;
      choices.forEach(function (button) { button.disabled = true; });
      said.textContent = 'Sending…';
      vscode.postMessage({ type: 'choose', fileId: document.body.getAttribute('data-file'), sha256: document.body.getAttribute('data-sha'), choice: picked, note: text });
    });
  }

  document.getElementById('save').addEventListener('click', function () { vscode.postMessage({ type: 'save' }); });

  const full = document.getElementById('full');
  function setFull(on) {
    document.body.classList.toggle('full', on);
    full.textContent = on ? 'Exit full screen' : 'Full screen';
  }
  full.addEventListener('click', function () { setFull(!document.body.classList.contains('full')); });
  document.addEventListener('keydown', function (event) {
    if (event.key === 'Escape' && document.body.classList.contains('full')) {
      setFull(false);
    }
  });

  // Only the host speaks to this page. A message from the frame (the agent's drawing lives there) changes nothing.
  window.addEventListener('message', function (event) {
    // A frame nested inside the drawing reaches this page from its own window, with the opaque origin "null": ignored too.
    if (event.source === frame.contentWindow || event.origin === 'null') {
      return;
    }
    const message = event.data;
    if (!said || !message || message.type !== 'result' || typeof message.sentence !== 'string') {
      return;
    }
    said.textContent = message.sentence;
    if (message.done) {
      choices.forEach(function (button) { button.disabled = true; });
      send.disabled = true;
      note.disabled = true;
    } else {
      choices.forEach(function (button) { button.disabled = false; });
      send.disabled = picked === '';
    }
  });
})();
`;

/** The whole panel page. */
export function gatePanelHtml(input: GatePanelInput): string {
  const { nonce, row, gateHtml } = input;
  const design = row.gate === 'design';
  const frame = `<iframe id="gate" sandbox="${GATE_FRAME_SANDBOX}" title="${escapeHtml(row.title)}" srcdoc="${escapeHtml(gateHtml)}"></iframe>`;
  const body = design
    ? `<main class="stage">${frame}</main>\n<footer class="bar">${choice(row)}</footer>`
    : `<aside class="rail">${row.cards.map((_one, index) => card(row, index)).join('\n')}\n${choice(row)}</aside>\n<main class="stage">${frame}</main>`;

  return `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="${escapeHtml(gatePanelCsp(nonce, row))}">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${escapeHtml((design ? 'Design gate · ' : 'Architecture gate · ') + row.title)}</title>
<style>
${PANEL_STYLE}</style>
</head>
<body class="gate-${design ? 'design' : 'architecture'}" data-file="${escapeHtml(row.fileId)}" data-sha="${escapeHtml(row.sha256)}">
<header><h1>${escapeHtml(row.title)}</h1>
  <span class="tools"><button type="button" id="save">Save a copy</button> <button type="button" id="full">Full screen</button></span>
</header>
<div class="layout">
${body}
</div>
<script nonce="${nonce}">
${PANEL_SCRIPT}</script>
</body>
</html>`;
}

/** The arguments of one click: the file, its hash, the choice, and the note through a file (never an argument). */
export function chooseArgs(row: GateRow, choice: string, noteFile: string): string[] {
  return ['--gate-choose', '--file', row.fileId, '--sha256', row.sha256, '--choice', choice, '--note-file', noteFile];
}

/** The server's own sentence, when it printed one. */
const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null;
const sentenceIn = (parsed: unknown): unknown => (isObject(parsed) ? parsed['sentence'] : undefined);

function serverSentence(output: string): string {
  try {
    const sentence = sentenceIn(JSON.parse(output));
    return typeof sentence === 'string' ? sentence : '';
  } catch {
    return '';
  }
}

/** Per known exit: whether the choice is over, and what to say when the server said nothing. */
const CHOOSE_EXITS: Readonly<Record<number, { readonly done: boolean; readonly otherwise: string; readonly own?: true }>> = {
  0: { done: true, otherwise: 'Recorded. The agent continues.' },
  75: { done: true, otherwise: 'This file is no longer current.' },
  65: { done: false, otherwise: 'The choice was refused.' },
  [EX_UNKNOWN_MODE]: { done: true, otherwise: 'This coai-mcp cannot record a choice. Update coai-mcp, then open the file again.', own: true },
};

/** An exit `--gate-choose` does not name: nothing was recorded, and the person may try again. */
const unknownExit = (code: number): GateChooseResult =>
  ({ type: 'result', done: false, sentence: code < 0 ? 'coai-mcp did not answer. Try again.' : `coai-mcp did not record the choice (exit ${code}).` });

/** What `--gate-choose` answered, for the person: 0 recorded, 75 stale, 65 a bad request, 64 an older server. */
export function chooseResult(code: number, output: string): GateChooseResult {
  const known = CHOOSE_EXITS[code];
  if (known === undefined) {
    return unknownExit(code);
  }
  const said = known.own ? '' : serverSentence(output);
  return { type: 'result', done: known.done, sentence: said || known.otherwise };
}
