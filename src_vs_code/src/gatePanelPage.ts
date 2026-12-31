/**
 * The page of one gate file's panel, `coai.gateView` (issue #1174, plan sections 6 and 7).
 *
 * <p>The server built the gate page, `gate.html`; this page only frames it and draws the choice OUTSIDE that frame, so
 * nothing in the file can press a button. The frame is a sandboxed `srcdoc` (scripts, no same origin, no forms, no
 * popups); a `srcdoc` frame inherits this page's CSP and can only narrow it, so the CSP allows exactly the two kit
 * scripts the server stored for this file, by hash, besides this page's own nonce. The choice is one bar at the top, the same for
 * both gates (issue #1228): the variants, "Neither", the note and Send in one row that wraps, and after the choice a green strip that says
 * what was chosen over the same buttons, all off. The title is not repeated here: the page in the frame starts with it. The architecture gate
 * (layout B) also gets a rail on the left with each variant's card, as the file wrote it, as plain text. The page ignores every message from the frame.</p>
 */
import { BUTTONS_CSS } from './buttonsStyle';
import { escapeHtml } from './escapeHtml';
import { chosenName, EX_UNKNOWN_MODE, type GateRow, gateStateText, isDecided, variantName, whenText } from './gatesList';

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
  /** The server recorded this very choice: the panel is drawn again with it. */
  readonly recorded?: true;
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
  const list = (kind: 'good' | 'bad', label: string, items: readonly string[]): string => items.length === 0
    ? ''
    : `<div class="${kind}"><div class="label">${label}</div><ul>${items.map((item) => `<li>${escapeHtml(item)}</li>`).join('')}</ul></div>`;
  return `<section class="card" data-card="${escapeHtml(one.id)}">
  <h3>${escapeHtml(variantName(one.id))} · ${escapeHtml(one.name)}${one.id === row.recommended ? ' <span class="badge">Recommended</span>' : ''}</h3>
  <p>${escapeHtml(one.summary)}</p>
  ${list('good', 'Good', one.good)}${list('bad', 'Bad', one.bad)}
  <div class="facts">Effort: ${escapeHtml(one.effort)} · Risk: ${escapeHtml(one.risk)}</div>
</section>`;
}

const NEITHER = 'Neither — draw new ones';

const openButton = (id: string, label: string): string =>
  `<button type="button" class="secondary choose" data-choice="${escapeHtml(id)}" aria-pressed="false">${escapeHtml(label)}</button>`;
const closedButton = (id: string, label: string, chosen: boolean): string =>
  `<button type="button" class="secondary choose${chosen ? ' chosen' : ''}" data-choice="${escapeHtml(id)}" disabled aria-pressed="${chosen}">${chosen ? '✓ Chosen: ' : ''}${escapeHtml(label)}</button>`;

/** The buttons of the choice. Open: nothing preselected. Decided: all of them off, and the chosen one says that it is. */
function choiceButtons(row: GateRow): string {
  const button = isDecided(row) ? (id: string, label: string): string => closedButton(id, label, id === row.chosen) : openButton;
  return [...row.cards.map((one) => button(one.id, `${variantName(one.id)} · ${one.name}`)), button('neither', NEITHER)].join('\n  ');
}

const orNothing = (said: string, before: string): string => (said.length === 0 ? '' : `${before}${said}`);

/** The buttons with a label in front, in the same row: the tabs right below, in the drawing, have the same words. It names the group for a screen reader too. */
const buttonGroup = (row: GateRow): string => `<div class="buttons" role="group" aria-labelledby="choice-label"><span id="choice-label">${row.by === 'models' ? 'The models’ choice:' : 'Your choice:'}</span>
  ${choiceButtons(row)}
  </div>`;

/** The strip over the buttons once somebody chose: what, who, when, and the note. */
function strip(row: GateRow): string {
  const what = row.state === 'redraw' ? 'Neither, new drawings were asked for' : chosenName(row);
  const who = `chosen by ${row.by === 'models' ? 'the models' : 'you'}${orNothing(whenText(row.decided), ' on ')}.`;
  return `<div class="strip" id="state" role="status">✓ <b>${escapeHtml(what)}</b> — ${escapeHtml(who + orNothing(row.note ?? '', ' Note: '))}</div>`;
}

/** The buttons, a note that opens when it is needed or asked for, and Send. */
const openChoice = (row: GateRow): string => `${buttonGroup(row)}
  <button type="button" class="secondary" id="add-note" aria-expanded="false" aria-controls="note-row">Add a note</button>
  <button type="button" id="send" disabled>Send</button> <span id="said" role="status"></span>`;

const NOTE_ROW = `<div id="note-row" hidden><label for="note">Note (needed for "Neither")</label>
<textarea id="note" rows="2" placeholder="What the agent should keep in mind, or what new drawings must do differently"></textarea></div>`;

/** What the bar holds before the tools, its row still open: the choice, or, for a file nobody can choose at, its state. */
function choice(row: GateRow): string {
  if (isDecided(row)) {
    return `${strip(row)}<div class="row">${buttonGroup(row)}`;
  }
  if (row.state === 'waiting') {
    return `<div class="row">${openChoice(row)}`;
  }
  const more = row.state === 'picking' ? ' The person is asked only if they do not agree.' : '';
  return `<div class="row"><div id="state" role="status">${escapeHtml(gateStateText(row))}.${more}</div>`;
}

/** The panel's look: the bar, the rail beside the frame (architecture), and full screen. A bar higher than half the window scrolls, so the drawing always keeps its half. */
const PANEL_STYLE = `  html, body { height: 100%; margin: 0; }
  [hidden] { display: none !important; }
  body { display: grid; grid-template-rows: auto minmax(0, 1fr); padding: 0; font-family: var(--vscode-font-family); font-size: var(--vscode-font-size);
    color: var(--vscode-foreground); background: var(--vscode-editor-background); }
  .bar { max-height: 50vh; overflow-y: auto; border-bottom: 1px solid var(--vscode-panel-border, var(--vscode-contrastBorder)); }
  .strip { padding: 4px 10px; border-bottom: 1px solid var(--vscode-charts-green); background: color-mix(in srgb, var(--vscode-charts-green) 16%, var(--vscode-editor-background));
    white-space: pre-wrap; overflow-wrap: anywhere; max-height: 6em; overflow-y: auto; }
  .row { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; padding: 6px 10px; }
  .buttons { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; min-width: 0; }
  #choice-label { font-weight: 600; margin-right: 2px; }
  .tools { display: flex; gap: 6px; margin-left: auto; }
${BUTTONS_CSS}
  button { border: 1px solid var(--vscode-button-border, var(--vscode-contrastBorder, transparent)); padding: 3px 9px; }
  button:hover:not(:disabled) { outline: 1px dashed var(--vscode-contrastActiveBorder, transparent); outline-offset: 1px; }
  button:focus-visible, textarea:focus-visible { outline: 1px solid var(--vscode-focusBorder); outline-offset: 1px; }
  button.choose { max-width: 100%; text-align: left; overflow-wrap: anywhere; }
  button.choose[aria-pressed="true"]:not(.chosen) { color: var(--vscode-inputOption-activeForeground, var(--vscode-foreground)); background: var(--vscode-inputOption-activeBackground);
    border-color: var(--vscode-inputOption-activeBorder, var(--vscode-focusBorder)); box-shadow: inset 0 0 0 1px var(--vscode-inputOption-activeBorder, var(--vscode-focusBorder)); }
  button.choose.chosen:disabled { opacity: 1; font-weight: 600; color: var(--vscode-foreground); background: transparent; border-color: var(--vscode-charts-green); box-shadow: inset 0 0 0 1px var(--vscode-charts-green); }
  #note-row { padding: 0 10px 8px; }
  textarea { display: block; width: 100%; box-sizing: border-box; margin-top: 3px; padding: 4px 6px; resize: vertical; font: inherit; color: var(--vscode-input-foreground); background: var(--vscode-input-background);
    border: 1px solid var(--vscode-input-border, var(--vscode-panel-border)); border-radius: 2px; }
  textarea::placeholder { color: var(--vscode-input-placeholderForeground); }
  textarea:disabled { opacity: .5; }
  .layout { min-height: 0; display: grid; }
  body.gate-architecture .layout { grid-template-columns: 300px minmax(0, 1fr); }
  .stage { min-height: 0; display: flex; }
  .stage iframe { flex: 1; border: 0; width: 100%; height: 100%; background: #1e1e1e; }
  .rail { overflow-y: auto; padding: 8px 10px; border-right: 1px solid var(--vscode-panel-border, var(--vscode-contrastBorder)); }
  .card { border: 1px solid var(--vscode-panel-border, var(--vscode-contrastBorder)); border-radius: 4px; padding: 6px 8px; margin: 0 0 8px; }
  .card h3 { font-size: 1em; margin: 0 0 4px; }
  .card p { margin: 0 0 4px; } .card ul { margin: 0 0 4px; padding-left: 18px; }
  .label { font-weight: 600; } .facts { opacity: .85; }
  .good { color: color-mix(in srgb, var(--vscode-charts-green) 75%, var(--vscode-foreground)); } .good li::marker { content: "+ "; }
  .bad { color: color-mix(in srgb, var(--vscode-charts-red) 75%, var(--vscode-foreground)); } .bad li::marker { content: "− "; }
  .badge { font-size: .85em; padding: 0 4px; border: 1px solid currentColor; border-radius: 3px; }
  body.full .strip, body.full #note-row, body.full .row > :not(.tools), body.full .tools > :not(#full), body.full .rail { display: none; }
  body.full .layout { grid-template-columns: minmax(0, 1fr); }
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
  const noteRow = document.getElementById('note-row');
  const addNote = document.getElementById('add-note');
  const said = document.getElementById('said');
  // A decided file has the buttons too, all off: nothing listens to them, and nothing turns them on.
  const choices = send ? Array.from(document.querySelectorAll('[data-choice]')) : [];
  let picked = '';

  // The page in the frame is told it is inside VS Code, so it hides its own rail and full-screen button: now, and again once
  // it loaded, because a srcdoc frame can finish loading before this listener exists (the page takes the word twice alike).
  // With a chosen variant a page with tabs opens on it (one that an older server drew ignores that).
  // The target is '*' because a sandboxed srcdoc frame has an opaque origin no name can match; the message carries no secret.
  const chosen = document.body.getAttribute('data-chosen');
  function embed() {
    frame.contentWindow.postMessage(chosen ? { coai: 'embedded', chosen: chosen } : { coai: 'embedded' }, '*'); // NOSONAR: an opaque-origin frame has no origin to name
  }
  frame.addEventListener('load', embed);
  embed();

  // The note opens on its button and with "Neither". A note that is written is sent also when its row is closed, so the button says that there is one.
  function showNote(on) {
    noteRow.hidden = !on;
    addNote.setAttribute('aria-expanded', String(on));
    addNote.textContent = on ? 'Hide the note' : note.value.trim() === '' ? 'Add a note' : 'Show the note (it is sent too)';
  }

  choices.forEach(function (button) {
    button.addEventListener('click', function () {
      picked = button.getAttribute('data-choice');
      choices.forEach(function (other) { other.setAttribute('aria-pressed', String(other === button)); });
      send.disabled = false;
      said.textContent = '';
      if (picked === 'neither') {
        showNote(true);
      }
    });
  });

  if (send) {
    addNote.addEventListener('click', function () {
      showNote(noteRow.hidden);
      if (!noteRow.hidden) {
        note.focus();
      }
    });
    send.addEventListener('click', function () {
      const text = note.value.trim();
      if (picked === '') {
        return;
      }
      if (picked === 'neither' && text === '') {
        said.textContent = '"Neither" needs a note: say what the new drawings must do differently.';
        showNote(true);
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

/** A file drawn before issue #1228 calls the mouse mode "Use", which reads like a choice. The label is no script, so the hashes of the CSP stay good. */
const OLD_LABEL = '<button type="button" data-mode="use" class="on">Use</button>';
const framed = (gateHtml: string): string => gateHtml.replace(OLD_LABEL, OLD_LABEL.replace('>Use<', '>Interact<'));

/** The chosen variant of a decided file for the panel's script, which tells the frame; nothing for an open one. */
const chosenMark = (row: GateRow): string => (isDecided(row) ? ` data-chosen="${escapeHtml(row.chosen ?? '')}"` : '');

/** The whole panel page. */
export function gatePanelHtml(input: GatePanelInput): string {
  const { nonce, row, gateHtml } = input;
  const kind = row.gate === 'design' ? 'Design' : 'Architecture';
  const rail = row.gate === 'design' ? '' : `<aside class="rail">${row.cards.map((_one, index) => card(row, index)).join('\n')}</aside>\n`;

  return `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="${escapeHtml(gatePanelCsp(nonce, row))}">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${escapeHtml(`${kind} gate · ${row.title}`)}</title>
<style>
${PANEL_STYLE}</style>
</head>
<body class="gate-${row.gate}" data-file="${escapeHtml(row.fileId)}" data-sha="${escapeHtml(row.sha256)}"${chosenMark(row)}>
<header class="bar">
${choice(row)}
  <span class="tools"><button type="button" class="secondary" id="save">Save a copy</button> <button type="button" class="secondary" id="full">Full screen</button></span>
</div>
${row.state === 'waiting' ? NOTE_ROW : ''}</header>
<div class="layout">
${rail}<main class="stage"><iframe id="gate" sandbox="${GATE_FRAME_SANDBOX}" title="${escapeHtml(row.title)}" srcdoc="${escapeHtml(framed(gateHtml))}"></iframe></main>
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
const CHOOSE_EXITS: Readonly<Record<number, { readonly done: boolean; readonly otherwise: string; readonly own?: true; readonly more?: { readonly recorded: true } }>> = {
  0: { done: true, otherwise: 'Recorded. The agent continues.', more: { recorded: true } },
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
  return { type: 'result', done: known.done, sentence: said || known.otherwise, ...known.more };
}
