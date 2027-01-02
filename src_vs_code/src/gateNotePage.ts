/**
 * The note of a gate file as a column at the right of the drawing (issue #1255): the text, and under it every screenshot with a field for its own words.
 * After the choice it shows what was sent. It stands outside the frame, so the agent's drawing can read neither the words nor the pictures.
 *
 * <p>The page holds the words; the host holds the bytes of the pictures (`gatePictures.ts`). So a page that is written again asks for them, and Send names
 * only their numbers.</p>
 */
import { escapeHtml } from './escapeHtml';
import { filled, type GateWords } from './gatePanelWords';
import { type GateNotePicture, type GateRow, isDecided } from './gatesList';
import { MOST_PICTURE_BYTES, MOST_PICTURES } from './gatePictures';

/** What the column is written from. */
export interface NoteOf {
  readonly row: GateRow;
  readonly words: GateWords;
  /** How many pictures the page is to ask the host for. */
  readonly pictures: number;
}

/** The column: a note to write, or the one that was sent. Nothing for a file that has none. */
export function noteColumn(at: NoteOf): string {
  const inside = at.row.state === 'waiting' ? written(at) : sentNote(at);

  return inside === '' ? '' : `<aside id="note-row" hidden${asks(at)}>${inside}</aside>\n`;
}

/** Says that the host holds pictures for this page: the script asks for them, and Send waits until they are here. */
const asks = ({ pictures }: NoteOf): string => (pictures > 0 ? ' data-pictures' : '');

const written = ({ words, row }: NoteOf): string => `<label for="note">${words.noteLabel}</label>
<textarea id="note" rows="4" placeholder="${escapeHtml(row.side?.textOnly === true ? words.notePlaceholder : `${words.notePlaceholder} ${words.addPicture}`)}"></textarea>
<div id="pictures"></div>
<div id="more-pictures" class="hint" hidden>${escapeHtml(words.morePictures)}</div>`;

const sentNote = (at: NoteOf): string => (isDecided(at.row) ? `${noted(at.row.note ?? '')}${sentPictures(at, at.row.images ?? [])}` : '');

const noted = (text: string): string => (text.trim() === '' ? '' : `<div class="noted">${escapeHtml(text)}</div>`);

/** The pictures that were sent: each over its words, or, when they are on another side, the words alone and where the pictures are. */
function sentPictures(at: NoteOf, images: readonly GateNotePicture[]): string {
  if (images.length === 0) {
    return '';
  }
  const { words, row } = at;
  const label = ({ n }: GateNotePicture): string => `${words.picture} ${n}`;

  return at.pictures > 0
    ? images.map((one) => `<div class="picture"><div>${label(one)}</div><div data-slot="${one.n}"></div>${noted(one.text)}</div>`).join('')
    : images.map((one) => `<div class="noted">${label(one)}: ${escapeHtml(one.text)}</div>`).join('') + `<div class="hint">${escapeHtml(filled(words.picturesThere, sideName(row, words)))}</div>`;
}

/** The side of a file as the sentences about its server name it. */
export const sideName = (row: GateRow, words: GateWords): string => row.side?.label ?? words.thisSide;

/** The words that the note's script writes itself. `noPictures` is there only for a side that can never take one; the host knows about a server that is too old. */
export function noteWords(words: GateWords, row: GateRow): object {
  const { picture, pictureWords, removePicture, openPicture, pictureGone, readingPicture, sendingPictures, notPicture, tooLarge, tooMany } = words;
  const noPictures = row.side?.textOnly === true ? filled(words.textOnly, sideName(row, words)) : undefined;

  return { picture, pictureWords, removePicture, openPicture, pictureGone, readingPicture, sendingPictures, notPicture, tooLarge, tooMany, noPictures };
}

export const NOTE_STYLE = `  #note-row { width: min(340px, 42vw); box-sizing: border-box; overflow-y: auto; padding: 8px 10px; border-left: 1px solid var(--vscode-panel-border, var(--vscode-contrastBorder)); }
  .noted { white-space: pre-wrap; overflow-wrap: anywhere; margin-bottom: 6px; }
  .hint { margin-top: 8px; color: var(--vscode-descriptionForeground); }
  .picture { position: relative; margin-top: 8px; padding: 6px 8px; border: 1px solid var(--vscode-panel-border, var(--vscode-contrastBorder)); border-radius: 4px; }
  .picture .thumb { display: block; width: 100%; margin-top: 4px; padding: 0; background: transparent; cursor: zoom-in; }
  .picture .thumb img { display: block; max-width: 100%; max-height: 180px; margin: auto; }
  .picture .remove { position: absolute; top: 4px; right: 4px; padding: 0 6px; }
  #big { position: absolute; inset: 0; z-index: 1; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 6px; padding: 10px; border: 0; cursor: zoom-out;
    color: var(--vscode-foreground); background: var(--vscode-editor-background); }
  #big:hover:not(:disabled) { background: var(--vscode-editor-background); outline: none; }
  #big img { max-width: 100%; max-height: calc(100% - 2em); min-height: 0; object-fit: contain; }
`;

/** The cover that shows one picture large, over the drawing. */
export const bigPicture = (words: GateWords): string => `<button type="button" id="big" hidden><img alt=""><span>${escapeHtml(words.closePicture)}</span></button>`;

/**
 * What every page with pasted pictures shares (also `manualPageScript.ts`): the cover that shows one large, a small one that opens it, and the pictures of a paste. It stands inside a page's own script and
 * uses its `words` and `big`.
 */
export const PICTURE_TOOLS_SCRIPT = `  function showBig(src) {
    big.querySelector('img').setAttribute('src', src);
    big.hidden = false;
    big.focus();
  }
  function hideBig() {
    const was = big && !big.hidden;
    if (was) {
      big.hidden = true;
    }
    return was;
  }
  if (big) {
    big.addEventListener('click', hideBig);
  }
  function make(tag, name, title) {
    const one = document.createElement(tag);
    one.className = name;
    if (title) {
      one.title = title;
      one.setAttribute('aria-label', title);
    }
    if (tag === 'button') {
      one.setAttribute('type', 'button');
    }
    return one;
  }
  function thumb(src, n) {
    const button = make('button', 'thumb', words.openPicture + ': ' + words.picture + ' ' + n);
    const image = make('img', '');
    image.setAttribute('src', src);
    image.setAttribute('alt', '');
    button.appendChild(image);
    button.addEventListener('click', function () { showBig(src); });
    return button;
  }
  // A paste with words in it is a paste of words, also when a program put a picture of them beside (a table, a page).
  function picturesIn(data) {
    if (!data || data.getData('text/plain').trim() !== '') {
      return [];
    }
    return Array.from(data.items || [])
      .filter(function (item) { return item.kind === 'file' && item.type.indexOf('image/') === 0; })
      .map(function (item) { return item.getAsFile(); })
      .filter(Boolean);
  }
`;

/**
 * The note's part of the panel's script. It stands inside that script's function and uses its `vscode`, `words`, `send`, `note`, `noteRow`, `said`, `keep`, `showNote` and `refreshSend`.
 * `src` of a picture is a data: URL that the person pasted here or that the host read; nothing of the frame reaches it.
 */
export const NOTE_SCRIPT = `
  const box = document.getElementById('pictures');
  const big = document.getElementById('big');
  let pictures = []; // of a note that is being written: { n, text: its field, buttons, card }
  let reading = 0; // pictures that are not here yet: Send waits for them
  let closed = false; // sent, or over: nothing is added or taken away
  let pasted = 0;
  let refused = ''; // why a picture of the last paste was not added: it stays said while the others come
  let asked = false; // the host was asked for the pictures it holds, and has not answered
  const wait = {}; // what was given to the host and not answered yet, by the number of the paste

${PICTURE_TOOLS_SCRIPT}  // One card for each picture. Its words go up into the note when it is taken away.
  function addPicture(n, src, text) {
    const card = make('div', 'picture');
    const label = make('div', '');
    label.textContent = words.picture + ' ' + n;
    const remove = make('button', 'secondary remove', words.removePicture);
    remove.textContent = '✕';
    const field = make('textarea', '', words.picture + ' ' + n);
    field.setAttribute('rows', '2');
    field.setAttribute('placeholder', words.pictureWords);
    field.value = text;
    field.addEventListener('input', keep);
    const one = { n: n, text: field, remove: remove, card: card };
    remove.addEventListener('click', function () {
      if (closed) {
        return;
      }
      pictures = pictures.filter(function (other) { return other !== one; });
      card.remove();
      note.value = [note.value.trim(), field.value.trim()].filter(Boolean).join('\\n');
      vscode.postMessage({ type: 'removePicture', n: n });
      changed();
    });
    [label, thumb(src, n), remove, field].forEach(function (part) { card.appendChild(part); });
    box.appendChild(card);
    pictures.push(one);
    changed();
    return field;
  }
  function changed() {
    document.getElementById('more-pictures').hidden = pictures.length === 0;
    keep();
    refreshSend();
  }
  function pictureWords() {
    return pictures.map(function (one) { return { n: one.n, text: one.text.value.trim() }; });
  }
  function setClosed(on) {
    closed = on;
    note.disabled = on;
    pictures.forEach(function (one) { one.text.disabled = on; one.remove.disabled = on; });
  }

  function readDone(problem) {
    reading -= 1;
    refused = problem || refused;
    sayReading();
  }
  function sayReading() {
    said.textContent = refused || (reading > 0 ? words.readingPicture : '');
    refreshSend();
  }
  // What is refused here is not even read; the host checks the rest.
  function refusal(file) {
    if (words.noPictures) {
      return words.noPictures;
    }
    if (pictures.length + reading >= ${MOST_PICTURES}) {
      return words.tooMany;
    }
    return file.size > ${MOST_PICTURE_BYTES} ? words.tooLarge : '';
  }
  function readPicture(file) {
    const problem = refusal(file);
    if (problem) {
      refused = problem;
      sayReading();
      return;
    }
    reading += 1;
    sayReading();
    const reader = new FileReader();
    reader.onerror = function () { readDone(words.notPicture); };
    reader.onload = function () {
      pasted += 1;
      wait[pasted] = String(reader.result);
      vscode.postMessage({ type: 'picture', id: pasted, data: wait[pasted] });
    };
    reader.readAsDataURL(file);
  }
  if (send) {
    document.addEventListener('paste', function (event) {
      const files = closed ? [] : picturesIn(event.clipboardData);
      if (files.length > 0) {
        event.preventDefault();
        showNote(true);
        refused = '';
        files.forEach(readPicture);
      }
    });
  }

  // The host took a picture, or says why not.
  function heedPicture(message) {
    const src = wait[message.id];
    if (src === undefined) {
      return;
    }
    delete wait[message.id];
    readDone(message.problem || '');
    if (!message.problem) {
      addPicture(message.n, src, '').focus();
    }
  }
  // The pictures that the host holds for a page that was just written.
  function heedPictures(message) {
    if (!asked) {
      return;
    }
    asked = false;
    if (send) {
      message.images.forEach(function (one) { addPicture(one.n, one.src, (keptWords[one.n] || '')); });
      readDone('');
      showNote(true);
      return;
    }
    message.images.forEach(function (one) {
      const slot = noteRow.querySelector('[data-slot="' + one.n + '"]');
      if (!slot) {
        return;
      }
      slot.textContent = '';
      if (one.src) {
        slot.appendChild(thumb(one.src, one.n));
      } else {
        slot.textContent = words.pictureGone;
      }
    });
  }
  const heeds = { pictured: heedPicture, pictures: heedPictures };
  let keptWords = {};
  // Once for a page: at once for a note that is being written, and for a sent one when it is opened.
  function askForPictures() {
    if (noteRow && noteRow.hasAttribute('data-pictures')) {
      noteRow.removeAttribute('data-pictures');
      asked = true;
      reading += send ? 1 : 0;
      noteRow.querySelectorAll('[data-slot]').forEach(function (slot) { slot.textContent = words.readingPicture; });
      vscode.postMessage({ type: 'pictures' });
    }
  }
`;
