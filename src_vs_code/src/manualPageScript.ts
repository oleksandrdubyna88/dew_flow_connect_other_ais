/**
 * The script of the manual tests page (issue #1264). The page was written with the answers that the host keeps, so the script only follows what the person does: it tells the host
 * each change at once, and Send sends what the host holds. Pictures travel as data: URLs; the host keeps their bytes and gives each its number.
 */
import { PICTURE_TOOLS_SCRIPT } from './gateNotePage';
import { MOST_PICTURE_BYTES, MOST_PICTURES } from './gatePictures';

export const MANUAL_SCRIPT = `(function () {
  'use strict';
  const vscode = acquireVsCodeApi();
  const words = JSON.parse(document.body.getAttribute('data-words'));
  const all = function (query, root) { return Array.from((root || document).querySelectorAll(query)); };
  const big = document.getElementById('big');
  const send = document.getElementById('send');
  const said = document.getElementById('said');
  const steps = all('[data-step]');
  const ends = JSON.parse(document.body.getAttribute('data-ends'));
  let at = '0';
  let reading = 0; // pictures that are not here yet: Send waits for them
  let closed = !send; // sent, or on the way: nothing changes any more
  let asked = 0;
  const wait = {}; // what was given to the host and not answered yet
${PICTURE_TOOLS_SCRIPT}
  function press(id, type) {
    const one = document.getElementById(id);
    if (one) {
      one.addEventListener('click', function () { vscode.postMessage({ type: type }); });
    }
  }
  [['number', 'copyNumber'], ['go', 'goToSession'], ['copy', 'copyPrepare'], ['clear', 'clear'], ['newer', 'newer']].forEach(function (one) { press(one[0], one[1]); });
  all('[data-round]').forEach(function (tab) {
    tab.addEventListener('click', function () { vscode.postMessage({ type: 'round', fileId: tab.getAttribute('data-round') }); });
  });
  all('[data-width]').forEach(function (button) {
    button.addEventListener('click', function () {
      const wide = button.getAttribute('data-width') === 'wide';
      document.body.classList.toggle('wide', wide);
      all('[data-width]').forEach(function (other) { other.setAttribute('aria-pressed', String(other === button)); });
      vscode.postMessage({ type: 'width', wide: wide });
    });
  });

  // One step is open; where the person is stays with the panel when the page is written again.
  function open(step) {
    at = step;
    steps.forEach(function (one) { one.hidden = one.getAttribute('data-step') !== step; });
    all('.rail [data-to]').forEach(function (one) {
      if (one.getAttribute('data-to') === step) { one.setAttribute('aria-current', 'step'); } else { one.removeAttribute('aria-current'); }
    });
    vscode.setState({ file: document.body.getAttribute('data-file'), step: step });
  }
  all('[data-to]').forEach(function (button) { button.addEventListener('click', function () { open(button.getAttribute('data-to')); }); });
  const kept = vscode.getState();
  open(kept && kept.file === document.body.getAttribute('data-file') ? kept.step : document.body.getAttribute('data-first'));

  // ---- the answers
  const answers = all('.answer').map(function (root) {
    return { id: root.getAttribute('data-test'), step: root.getAttribute('data-of'), root: root, words: root.querySelector('textarea'), box: root.querySelector('.pictures'), value: root.getAttribute('data-is'), pictures: [] };
  });
  const byId = function (id) { return answers.find(function (one) { return one.id === id; }); };
  const hasWords = function (one) { return one.words.value.trim() !== '' || one.pictures.some(function (picture) { return picture.text.value.trim() !== ''; }); };
  // No picture goes into the issue, so the reason of a skip stands in the words themselves.
  const isBare = function (one) { return one.value !== '' && one.value !== 'passed' && !(one.value === 'skipped' ? one.words.value.trim() !== '' : hasWords(one)); };
  const ending = function () { return answers.some(function (one) { return ends.indexOf(one.value) >= 0; }); };
  function refresh() {
    if (!send) {
      return;
    }
    const open = answers.filter(function (one) { return one.value === ''; }).length;
    send.disabled = closed || reading > 0 || (open > 0 && !ending());
    answers.forEach(function (one) {
      const now = one.root.querySelector('.early');
      if (now) { now.hidden = !(ends.indexOf(one.value) >= 0 && open > 0); }
    });
  }
  function show(one) {
    all('[data-answer]', one.root).forEach(function (button) { button.setAttribute('aria-pressed', String(button.getAttribute('data-answer') === one.value)); });
    all('[data-says]', one.root).forEach(function (line) { line.hidden = line.getAttribute('data-says') !== one.value; });
    all('[data-of-test="' + one.step + '"]').forEach(function (mark) {
      mark.setAttribute('data-is', one.value);
      if (mark.classList.contains('small')) { mark.textContent = words.states[one.value]; }
    });
  }
  // The words of the pictures go along; a picture itself goes only by its own button, because the kept ones may not be on the page yet.
  function tell(one) {
    vscode.postMessage({ type: 'draft', id: one.id, answer: one.value, words: one.words.value, pictures: one.pictures.map(function (picture) { return { n: picture.n, text: picture.text.value }; }) });
    refresh();
  }
  function addPicture(one, n, src, text) {
    const card = make('div', 'picture');
    card.appendChild(thumb(src, n));
    const field = make('textarea', '', words.picture + ' ' + n);
    field.setAttribute('rows', '2');
    field.setAttribute('placeholder', words.pictureWords);
    field.value = text;
    field.disabled = closed;
    const picture = { n: n, text: field };
    field.addEventListener('input', function () { tell(one); });
    card.appendChild(field);
    if (send) {
      const remove = make('button', 'secondary', words.takeAway);
      remove.textContent = '×';
      remove.addEventListener('click', function () {
        if (closed) { return; }
        one.pictures = one.pictures.filter(function (other) { return other !== picture; });
        card.remove();
        vscode.postMessage({ type: 'removePicture', id: one.id, n: n });
        refresh();
      });
      card.appendChild(remove);
    }
    one.box.appendChild(card);
    one.pictures.push(picture);
    return field;
  }
  function say(text) {
    if (said) { said.textContent = text; }
  }
  function readDone(problem) {
    reading -= 1;
    say(problem || (reading > 0 ? words.readingPicture : ''));
    refresh();
  }
  // What is refused here is not even read; the host checks the rest.
  function readPicture(one, file) {
    const problem = words.noPictures || (one.pictures.length + (one.reading || 0) >= ${MOST_PICTURES} ? words.tooManyHere : file.size > ${MOST_PICTURE_BYTES} ? words.tooLarge : '');
    if (problem) {
      say(problem);
      return;
    }
    reading += 1;
    one.reading = (one.reading || 0) + 1;
    say(words.readingPicture);
    refresh();
    const reader = new FileReader();
    reader.onerror = function () { one.reading -= 1; readDone(words.notPicture); };
    reader.onload = function () {
      asked += 1;
      wait[asked] = { one: one, src: String(reader.result) };
      vscode.postMessage({ type: 'picture', key: asked, id: one.id, data: wait[asked].src });
    };
    reader.readAsDataURL(file);
  }
  function heedPictured(message) {
    const was = wait[message.key];
    if (!was) { return; }
    delete wait[message.key];
    was.one.reading -= 1;
    readDone(message.problem || '');
    if (!message.problem) {
      const field = addPicture(was.one, message.n, was.src, '');
      tell(was.one);
      field.focus();
    }
  }

  if (send) {
    answers.forEach(function (one) {
      all('[data-answer]', one.root).forEach(function (button) {
        button.addEventListener('click', function () {
          if (closed) { return; }
          one.value = button.getAttribute('data-answer');
          show(one);
          say('');
          tell(one);
        });
      });
      one.words.addEventListener('input', function () { tell(one); });
      const file = one.root.querySelector('input');
      one.root.querySelector('.shot').addEventListener('click', function () { file.click(); });
      file.addEventListener('change', function () {
        Array.from(file.files).forEach(function (each) { readPicture(one, each); });
        file.value = '';
      });
    });
    document.addEventListener('paste', function (event) {
      const one = answers.find(function (answer) { return answer.step === at; });
      const files = closed || !one ? [] : picturesIn(event.clipboardData);
      if (files.length > 0) {
        event.preventDefault();
        files.forEach(function (file) { readPicture(one, file); });
      }
    });
    send.addEventListener('click', function () {
      const bare = answers.find(isBare);
      if (send.disabled) { return; }
      if (bare) {
        open(bare.step);
        say(words.needsWords);
        bare.words.focus();
        return;
      }
      lock(true);
      say(words.sending);
      vscode.postMessage({ type: 'send' });
    });
  }
  function lock(on) {
    closed = on;
    all('.answer button, .answer textarea, #clear').forEach(function (one) { one.disabled = on; });
    refresh();
  }

  // ---- what the host says
  const heeds = {
    pictured: heedPictured,
    // The pictures that are known for this page: of the answers, and of the words of an earlier round.
    pictures: function (message) {
      reading -= 1;
      message.images.forEach(function (image) {
        const one = image.id === undefined ? undefined : byId(image.id);
        if (one && image.src) { addPicture(one, image.n, image.src, image.text); return; }
        all('[data-slot="' + (image.slot || '') + '"]').forEach(function (slot) {
          slot.textContent = '';
          if (image.src) { slot.appendChild(thumb(image.src, image.n)); } else { slot.textContent = words.pictureGone; }
        });
      });
      refresh();
    },
    result: function (message) { say(message.sentence); lock(false); },
    copied: function (message) { document.getElementById('copied').textContent = message.ok ? words.copied : words.notCopied; },
    notKept: function () { say(words.notKept); },
  };
  window.addEventListener('message', function (event) {
    const message = event.data;
    if (message && Object.prototype.hasOwnProperty.call(heeds, message.type)) { heeds[message.type](message); }
  });
  document.addEventListener('keydown', function (event) { if (event.key === 'Escape') { hideBig(); } });
  if (document.body.hasAttribute('data-pictures')) {
    reading = 1;
    vscode.postMessage({ type: 'pictures' });
  }
  refresh();
})();
`;
