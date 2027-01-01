/**
 * The page of one gate file's panel, `coai.gateView` (issue #1174, plan sections 6 and 7).
 *
 * <p>The server built the gate page, `gate.html`; this page only frames it and draws the choice OUTSIDE that frame, so
 * nothing in the file can press a button. The frame is a sandboxed `srcdoc` (scripts, no same origin, no forms, no
 * popups); a `srcdoc` frame inherits this page's CSP and can only narrow it, so the CSP allows exactly the two kit
 * scripts the server stored for this file, by hash, besides this page's own nonce. The page ignores every message from the frame.</p>
 *
 * <p>One row, the same for both gates (issue #1248): the title, the choice, the note, Send, and two small tools. After the choice the same
 * buttons are off, the chosen one is marked, and the row says who chose and when. The page in the frame is told that the title is shown
 * here, so it hides its own; its one row of tools comes right below.</p>
 *
 * <p>A file drawn by coai 3.3 or older has a page of the older layout, which cannot hide its title: then it is not repeated here, and the
 * architecture gate keeps the rail with each variant's card, because that page hides its own. Such a file is all in English, and so is its rail.</p>
 */
import { BUTTONS_CSS } from './buttonsStyle';
import { escapeHtml } from './escapeHtml';
import { type GateLanguage } from './gateLanguage';
import { GATE_VIEW_WORDS, type GateView } from './gateView';
import { gateWhen, type GateWords, gateWords } from './gatePanelWords';
import { EX_UNKNOWN_MODE, GATE_CHANGED, GATE_GONE, type GateRow, gatePlace, gateStateText, isDecided, variantName } from './gatesList';

export interface GatePanelInput {
  readonly nonce: string;
  readonly row: GateRow;
  /** The built page, `gate.html`, as the server wrote it. */
  readonly gateHtml: string;
  /** The language of the words around the drawing. */
  readonly language: GateLanguage;
  /** The terminal session of the agent that asks; absent when it is not known. */
  readonly session?: string | undefined;
  /** How the person likes the page in the frame: it opens like that. */
  readonly view: GateView;
}

/** What every part of the page is drawn from. */
interface Drawn {
  readonly row: GateRow;
  readonly words: GateWords;
  readonly language: GateLanguage;
  /** The page in the frame has the one layout of both gates and hides its title when it is told to. */
  readonly oneLayout: boolean;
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

/** The page says its layout on its body; everything the agent wrote is escaped, so the first body tag is the builder's. */
const hasOneLayout = (gateHtml: string): boolean => /^<body class="coai-gate [^>]* data-layout="2"/m.test(gateHtml);

/** One button of the choice: its number and name, cut to one line by the style, and all of it in its tooltip. */
function choiceButton({ row }: Drawn, id: string, label: string, tip: string): string {
  const closed = isDecided(row) ? ' disabled' : '';
  const [chosen, mark] = closed !== '' && id === row.chosen ? [' chosen', '✓ '] : ['', ''];

  return `<button type="button" class="secondary choose${chosen}" data-choice="${escapeHtml(id)}" title="${escapeHtml(tip)}"${closed} aria-pressed="${chosen !== ''}">${mark}${escapeHtml(label)}</button>`;
}

/** The buttons of the choice, nothing preselected. Decided: all of them off, and the chosen one is marked. */
function buttonGroup(at: Drawn): string {
  const { row, words } = at;
  const variants = row.cards.map((one) => choiceButton(at, one.id, `${one.id.slice(1)} · ${one.name}`, `${words.variant} ${one.id.slice(1)} · ${one.name}`));

  return `<div class="buttons" role="group" aria-label="${row.by === 'models' ? words.modelsChoice : words.yourChoice}">
  ${[...variants, choiceButton(at, 'neither', words.neither, words.neitherTip)].join('\n  ')}
  </div>`;
}

/** The button that opens the note, and what it says while the note is closed. */
const noteButton = (label: string): string =>
  `<button type="button" class="secondary" id="add-note" aria-expanded="false" aria-controls="note-row">${label}</button>`;

/** Who chose, and when; for "Neither" also what was asked for. */
function decision(at: Drawn): string {
  const { row, words, language } = at;
  const parts = [row.by === 'models' ? words.models : words.you, gateWhen(row.decided, language), row.state === 'redraw' ? words.newDrawings : ''];

  return `<span id="state" role="status">${escapeHtml(parts.filter((one) => one !== '').join(', '))}</span>`
    + (hasNote(row) ? ` ${noteButton(`${words.note} ▾`)}` : '');
}

const hasNote = (row: GateRow): boolean => (row.note ?? '').trim() !== '';

/** What the row holds between the title and the tools: the choice, or, for a file nobody can choose at, its state. */
function choice(at: Drawn): string {
  const { row, words } = at;
  if (isDecided(row)) {
    return `${buttonGroup(at)}
  ${decision(at)}`;
  }
  if (row.state === 'waiting') {
    return `${buttonGroup(at)}
  ${noteButton(words.addNote)}
  <button type="button" id="send" disabled>${words.send}</button> <span id="said" role="status"></span>`;
  }
  const states: Readonly<Record<string, string>> = { picking: words.picking, [GATE_GONE]: words.gone, [GATE_CHANGED]: words.changed };
  return `<div id="state" role="status">${escapeHtml(states[row.state] ?? gateStateText(row))}</div>`;
}

/** The row under the buttons that opens on demand: a note to write, or the note that was sent. */
function noteRow({ row, words }: Drawn): string {
  if (row.state === 'waiting') {
    return `<div id="note-row" hidden><label for="note">${words.noteLabel}</label>
<textarea id="note" rows="2" placeholder="${words.notePlaceholder}"></textarea></div>`;
  }
  return isDecided(row) && hasNote(row) ? `<div id="note-row" hidden><div class="noted">${escapeHtml(row.note!)}</div></div>` : '';
}

/** The title and the gate, when the page in the frame hides its own. */
function title({ row, words, oneLayout }: Drawn): string {
  const gate = words[row.gate];

  return oneLayout
    ? `<h1 title="${escapeHtml([row.title, gate, gatePlace(row)].join('\n'))}">${escapeHtml(row.title)}</h1><span class="pill">${gate}</span>\n  `
    : '';
}

/** The panel's look: the bar, the rail beside the frame (an architecture file of the older layout), and full screen. A bar higher than half the window scrolls, so the drawing always keeps its half. */
const PANEL_STYLE = `  html, body { height: 100%; margin: 0; }
  [hidden] { display: none !important; }
  body { display: grid; grid-template-rows: auto minmax(0, 1fr); padding: 0; font-family: var(--vscode-font-family); font-size: var(--vscode-font-size);
    color: var(--vscode-foreground); background: var(--vscode-editor-background); }
  .bar { max-height: 50vh; overflow-y: auto; border-bottom: 1px solid var(--vscode-panel-border, var(--vscode-contrastBorder)); }
  .row { display: flex; flex-wrap: wrap; gap: 4px 6px; align-items: center; padding: 4px 10px; }
  /* It gives way first: the choice stays in one row as long as it can. */
  h1 { flex: 1 1 110px; max-width: max-content; margin: 0; font-size: 1em; font-weight: 600; }
  h1, button.choose { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .pill { flex: none; font-size: .85em; padding: 1px 7px; border-radius: 9px; color: var(--vscode-badge-foreground); background: var(--vscode-badge-background); }
  .buttons { display: flex; flex-wrap: wrap; gap: 4px; align-items: center; min-width: 0; }
  #state { color: var(--vscode-descriptionForeground); }
  .tools { display: flex; gap: 4px; margin-left: auto; min-width: 0; }
  #number { font-family: var(--vscode-editor-font-family); white-space: nowrap; }
  #go { max-width: 220px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
${BUTTONS_CSS}
  button { border: 1px solid var(--vscode-button-border, var(--vscode-contrastBorder, transparent)); padding: 3px 9px; }
  button:hover:not(:disabled) { outline: 1px dashed var(--vscode-contrastActiveBorder, transparent); outline-offset: 1px; }
  button:focus-visible, textarea:focus-visible { outline: 1px solid var(--vscode-focusBorder); outline-offset: 1px; }
  button.choose { max-width: 180px; text-align: left; }
  button.choose[aria-pressed="true"]:not(.chosen) { color: var(--vscode-inputOption-activeForeground, var(--vscode-foreground)); background: var(--vscode-inputOption-activeBackground);
    border-color: var(--vscode-inputOption-activeBorder, var(--vscode-focusBorder)); box-shadow: inset 0 0 0 1px var(--vscode-inputOption-activeBorder, var(--vscode-focusBorder)); }
  button.choose.chosen:disabled { opacity: 1; font-weight: 600; color: var(--vscode-foreground); background: transparent; border-color: var(--vscode-charts-green); box-shadow: inset 0 0 0 1px var(--vscode-charts-green); }
  #note-row { padding: 0 10px 8px; }
  .noted { white-space: pre-wrap; overflow-wrap: anywhere; max-height: 9em; overflow-y: auto; }
  textarea { display: block; width: 100%; box-sizing: border-box; margin-top: 3px; padding: 4px 6px; resize: vertical; font: inherit; color: var(--vscode-input-foreground); background: var(--vscode-input-background);
    border: 1px solid var(--vscode-input-border, var(--vscode-panel-border)); border-radius: 2px; }
  textarea::placeholder { color: var(--vscode-input-placeholderForeground); }
  textarea:disabled { opacity: .5; }
  .layout { min-height: 0; display: grid; }
  body.railed .layout { grid-template-columns: 300px minmax(0, 1fr); }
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
  body.full #note-row, body.full .row > :not(.tools), body.full .tools > :not(#full), body.full .rail { display: none; }
  body.full .layout { grid-template-columns: minmax(0, 1fr); }
`;

/**
 * The panel's own script: the choice, Send, the number, the way to the session, Save a copy and full screen. It posts only to VS Code, tells the frame once that
 * it is embedded, and ignores every message from the frame.
 */
const PANEL_SCRIPT = `(function () {
  'use strict';
  const vscode = acquireVsCodeApi();
  const words = JSON.parse(document.body.getAttribute('data-words'));
  const frame = document.getElementById('gate');
  const send = document.getElementById('send');
  const note = document.getElementById('note');
  const noteRow = document.getElementById('note-row');
  const addNote = document.getElementById('add-note');
  const said = document.getElementById('said');
  // A decided file has the buttons too, all off: nothing listens to them, and nothing turns them on.
  const choices = send ? Array.from(document.querySelectorAll('[data-choice]')) : [];
  let picked = '';

  // The page in the frame is told it is inside VS Code, and, when the title is shown here, to hide its own: now, and again once
  // it loaded, because a srcdoc frame can finish loading before this listener exists (the page takes the word twice alike).
  // With a chosen variant a page with tabs opens on it (one that an older server drew ignores that).
  // The target is '*' because a sandboxed srcdoc frame has an opaque origin no name can match; the message carries no secret.
  const chosen = document.body.getAttribute('data-chosen');
  const says = { coai: 'embedded', texts: document.body.getAttribute('data-texts'), screens: document.body.getAttribute('data-screens') };
  if (document.querySelector('h1')) {
    says.titled = true;
  }
  if (chosen) {
    says.chosen = chosen;
  }
  function embed() {
    frame.contentWindow.postMessage(says, '*'); // NOSONAR: an opaque-origin frame has no origin to name
  }
  frame.addEventListener('load', embed);
  embed();

  // The note opens on its button and with "Neither". A note that is written is sent also when its row is closed, so the button says that there is one.
  function showNote(on) {
    noteRow.hidden = !on;
    addNote.setAttribute('aria-expanded', String(on));
    if (note) {
      addNote.textContent = on ? words.hideNote : note.value.trim() === '' ? words.addNote : words.showNote;
    }
  }
  if (addNote) {
    addNote.addEventListener('click', function () {
      showNote(noteRow.hidden);
      if (note && !noteRow.hidden) {
        note.focus();
      }
    });
  }

  // What is picked and written but not sent is kept with this panel: the page is written again when the file is opened in another
  // language, and nothing the person did may be lost with it. It counts only for this very file.
  const file = document.body.getAttribute('data-file') + ' ' + document.body.getAttribute('data-sha');
  function keep() {
    vscode.setState({ file: file, picked: picked, note: note.value });
  }
  function pick(choice) {
    picked = choice;
    choices.forEach(function (other) { other.setAttribute('aria-pressed', String(other.getAttribute('data-choice') === picked)); });
    send.disabled = picked === '';
  }

  choices.forEach(function (button) {
    button.addEventListener('click', function () {
      pick(button.getAttribute('data-choice'));
      said.textContent = '';
      if (picked === 'neither') {
        showNote(true);
      }
      keep();
    });
  });

  if (send) {
    const kept = vscode.getState();
    if (kept && kept.file === file) {
      note.value = kept.note;
      pick(kept.picked);
      showNote(kept.note !== '' || picked === 'neither');
    }
    note.addEventListener('input', keep);
    send.addEventListener('click', function () {
      const text = note.value.trim();
      if (picked === '') {
        return;
      }
      if (picked === 'neither' && text === '') {
        said.textContent = words.needsNote;
        showNote(true);
        note.focus();
        return;
      }
      send.disabled = true;
      choices.forEach(function (button) { button.disabled = true; });
      said.textContent = words.sending;
      vscode.postMessage({ type: 'choose', fileId: document.body.getAttribute('data-file'), sha256: document.body.getAttribute('data-sha'), choice: picked, note: text });
    });
  }

  // The host knows the number and the session: the page only says what was pressed.
  [['save', 'save'], ['number', 'copyNumber'], ['go', 'goToSession']].forEach(function (one) {
    document.getElementById(one[0]).addEventListener('click', function () { vscode.postMessage({ type: one[1] }); });
  });

  const full = document.getElementById('full');
  function setFull(on) {
    document.body.classList.toggle('full', on);
    full.title = on ? words.exitFull : words.full;
    full.setAttribute('aria-label', full.title);
  }
  full.addEventListener('click', function () { setFull(!document.body.classList.contains('full')); });
  document.addEventListener('keydown', function (event) {
    if (event.key === 'Escape' && document.body.classList.contains('full')) {
      setFull(false);
    }
  });

  // The host sends results and what is kept. From the frame one thing is taken, a choice in the gear menu of coai's own page, and of it
  // only words that are known: how a gate page looks is all it can change. The agent's drawing lives in frames INSIDE that page.
  const view = ${JSON.stringify(GATE_VIEW_WORDS)};
  function heedView(message) {
    if (message && message.coai === 'view' && Object.keys(message).length === 3
      && Object.prototype.hasOwnProperty.call(view, message.set) && view[message.set].includes(message.value)) {
      vscode.postMessage({ type: 'view', set: message.set, value: message.value });
    }
  }
  window.addEventListener('message', function (event) {
    if (event.source === frame.contentWindow) {
      heedView(event.data);
      return;
    }
    // A frame nested inside the drawing reaches this page from its own window, with the opaque origin "null": ignored.
    if (event.origin === 'null') {
      return;
    }
    const message = event.data;
    if (message && message.type === 'kept') {
      frame.contentWindow.postMessage({ coai: 'kept', texts: message.texts, screens: message.screens }, '*'); // NOSONAR: as above
      return;
    }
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

/** The words the page's script writes itself, as data: the script is the same in every language. */
const scriptWords = ({ hideNote, addNote, showNote, needsNote, sending, full, exitFull }: GateWords): string =>
  escapeHtml(JSON.stringify({ hideNote, addNote, showNote, needsNote, sending, full, exitFull }));

const iconButton = (id: string, icon: string, says: string): string =>
  `<button type="button" class="secondary" id="${id}" title="${says}" aria-label="${says}">${icon}</button>`;

/** The number of the file, and the way to the agent that asks: both stay after the choice, because a decided file may be talked about too. */
function askerButtons(row: GateRow, words: GateWords, session: string | undefined): string {
  const [label, tip, off] = session === undefined ? [words.noTerminal, words.noTerminalTip, ' disabled'] : [`${words.goTo} ${session}`, `${words.goToTip}: ${session}`, ''];

  return `<button type="button" class="secondary" id="number" title="${words.number}" aria-label="${words.number}: ${escapeHtml(row.fileId)}">${escapeHtml(row.fileId)} ⧉</button>
  <button type="button" id="go" title="${escapeHtml(tip)}"${off}>&gt;_ ${escapeHtml(label)}</button>`;
}

/** The whole panel page. */
export function gatePanelHtml(input: GatePanelInput): string {
  const { nonce, row, gateHtml, language, view } = input;
  const words = gateWords(language);
  const at: Drawn = { row, words, language, oneLayout: hasOneLayout(gateHtml) };
  const railed = !at.oneLayout && row.gate === 'architecture';
  const rail = railed ? `<aside class="rail">${row.cards.map((_one, index) => card(row, index)).join('\n')}</aside>\n` : '';

  return `<!DOCTYPE html>
<html lang="${language}">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="${escapeHtml(gatePanelCsp(nonce, row))}">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${escapeHtml(`${words[row.gate]} · ${row.title}`)}</title>
<style>
${PANEL_STYLE}</style>
</head>
<body${railed ? ' class="railed"' : ''} data-file="${escapeHtml(row.fileId)}" data-sha="${escapeHtml(row.sha256)}" data-words="${scriptWords(words)}" data-texts="${view.texts}" data-screens="${view.screens}"${chosenMark(row)}>
<header class="bar">
<div class="row">
  ${title(at)}${choice(at)}
  <span class="tools">${askerButtons(row, words, input.session)}
  ${iconButton('save', '⤓', words.save)} ${iconButton('full', '⛶', words.full)}</span>
</div>
${noteRow(at)}</header>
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
