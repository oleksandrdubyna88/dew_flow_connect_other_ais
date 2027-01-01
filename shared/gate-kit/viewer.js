  // coai gate kit, the page around the frames. The layout script (layout.js) follows it inside the same function and the same
  // <script> element, so the page has one script hash. Neither writes a word of its own: the labels are in the page, in its
  // language, so the hash is the same in every language.
  // Shared: the views (Today and the variants, each a srcdoc kept in #coai-docs), the panes that show them, zoom and move
  // for all panes together, the change-mark switch, the screen switcher, and the full-screen button of a saved copy.
  var $ = function (selector, root) { return (root || document).querySelector(selector); };
  var $$ = function (selector, root) { return Array.prototype.slice.call((root || document).querySelectorAll(selector)); };

  var docs = {};
  $$('#coai-docs > [data-view]').forEach(function (element) {
    var screens = [];
    try {
      screens = JSON.parse(element.getAttribute('data-screens') || '[]');
    } catch (ignored) {
      screens = [];
    }
    docs[element.getAttribute('data-view')] = {
      name: element.getAttribute('data-name') || '',
      screens: Array.isArray(screens) ? screens : [],
      srcdoc: element.getAttribute('data-srcdoc') || ''
    };
  });

  var state = { marks: true, scale: 1, mode: 'use', syncing: false, autoFit: null, screensAs: 'list' }; // autoFit: fit, fitWidth, or null
  var MIN = 0.25;
  var MAX = 3;
  var READABLE = 0.6; // a fitted drawing is never smaller: what does not fit then is scrolled
  var LARGEST_FIT = 1.5;
  var LONGEST = 40000;
  var panes = $$('.coai-pane').map(function (element) {
    return {
      element: element,
      frame: $('iframe', element),
      viewport: $('.coai-viewport', element),
      zoom: $('.coai-zoom', element),
      caption: $('.coai-cap', element),
      view: '',
      screen: '', // the screen its frame last said it shows
      crop: null, // the part of the frame that is shown: what is drawn, without the empty margin around it
      baseWidth: Number(element.getAttribute('data-width')) || 960,
      baseHeight: Number(element.getAttribute('data-height')) || 600,
      width: Number(element.getAttribute('data-width')) || 960,
      height: Number(element.getAttribute('data-height')) || 600
    };
  });

  function visiblePanes() {
    return panes.filter(function (pane) { return !pane.element.hidden; });
  }

  function cropOf(pane) {
    return pane.crop || { x: 0, y: 0, w: pane.width, h: pane.height };
  }

  // The crop a frame told, inside that frame whatever it says.
  function heedCrop(pane, told) {
    var ok = told && typeof told === 'object' && [told.x, told.y, told.w, told.h].every(function (value) { return Number.isFinite(value); });
    if (!ok) {
      pane.crop = null;
      return;
    }
    var x = Math.max(0, Math.min(pane.width - 1, told.x));
    var y = Math.max(0, Math.min(pane.height - 1, told.y));
    pane.crop = { x: x, y: y, w: Math.max(1, Math.min(pane.width - x, told.w)), h: Math.max(1, Math.min(pane.height - y, told.h)) };
  }

  function layoutPane(pane) {
    var crop = cropOf(pane);
    pane.frame.style.width = pane.width + 'px';
    pane.frame.style.height = pane.height + 'px';
    pane.frame.style.transform = 'scale(' + state.scale + ') translate(' + -crop.x + 'px,' + -crop.y + 'px)';
    pane.zoom.style.width = Math.floor(crop.w * state.scale) + 'px';
    pane.zoom.style.height = Math.floor(crop.h * state.scale) + 'px';
  }

  // The drawings stand in one row when each is readable there; three or four that are not, two and two; and in a narrow window
  // one above the other, and then the place around them scrolls. Counted from the stage, whose width does not depend on the
  // answer.
  var stage = $('.coai-stage');
  function stacked() {
    return document.body.classList.contains('coai-stacked');
  }

  // The width one drawing gets with so many beside each other: without the stage's padding, the gaps, a border and a scrollbar.
  function roomIn(columns) {
    return (stage.clientWidth - 12 - 8 * (columns - 1)) / columns - 22;
  }

  function arrange() {
    var shown = visiblePanes();
    var need = Math.max.apply(null, shown.map(function (pane) { return cropOf(pane).w; })) * READABLE;
    var known = stage.clientWidth > 0;
    var columns = [shown.length, 2].filter(function (count) { return count <= shown.length && (!known || roomIn(count) >= need); })[0] || 1;
    document.body.classList.toggle('coai-grid', columns === 2 && shown.length > 2);
    document.body.classList.toggle('coai-stacked', columns === 1 && shown.length > 1);
  }

  // What moves a pane up and down: its own viewport, or the place around the stacked panes.
  function upright(pane) {
    return stacked() ? pane.element.parentElement : pane.viewport;
  }

  function setScale(scale) {
    applyScale(Math.max(MIN, Math.min(MAX, Math.round(scale * 100) / 100)));
  }

  // Rounded down: up would overflow.
  function fitScale(scale) {
    applyScale(Math.max(READABLE, Math.floor(scale * 100) / 100));
  }

  function applyScale(scale) {
    state.scale = scale;
    panes.forEach(layoutPane);
    var value = $('#coai-zoom-value');
    if (value) {
      value.textContent = Math.round(state.scale * 100) + '%';
    }
  }

  // Every shown drawing whole; when that would be too small to read, or the panes are stacked, whole in width.
  function fit() {
    var shown = visiblePanes();
    if (shown.length === 0) {
      return;
    }
    var scale = LARGEST_FIT;
    shown.forEach(function (pane) {
      var crop = cropOf(pane);
      scale = Math.min(scale, (pane.viewport.clientWidth - 4) / crop.w, (pane.viewport.clientHeight - 4) / crop.h);
    });
    if (stacked() || scale < READABLE) {
      fitWidth();
    } else {
      fitScale(scale);
    }
  }

  // Every shown drawing whole in width, never enlarged.
  function fitWidth() {
    fitScale(visiblePanes().reduce(function (scale, pane) {
      var room = pane.viewport.clientWidth - 4;
      return room > 0 ? Math.min(scale, room / cropOf(pane).w) : scale;
    }, 1));
  }

  function refit() {
    arrange();
    if (state.autoFit) {
      state.autoFit();
    }
  }

  // The target is '*' because a frame sandboxed without allow-same-origin has an opaque origin that no name can match; the
  // message is posted to that pane's own window object, so nobody else receives it.
  function post(pane, message) {
    if (pane.frame.contentWindow) {
      pane.frame.contentWindow.postMessage(message, '*'); // NOSONAR: an opaque-origin frame has no origin to name (see above)
    }
  }

  // The screens of everything that is shown, once: a choice goes to every shown drawing that has a screen of that name. The
  // person chooses from a list or from a row of buttons (issue #1263); both say the same.
  var screens = $('#coai-screens');
  var screenRow = $('#coai-screen-buttons');
  var listed = ''; // the names the list holds now: every answer of a frame comes here, and an open list must not be rebuilt under the person
  function screensOf(pane) {
    return docs[pane.view] ? docs[pane.view].screens : [];
  }

  function renderScreens() {
    var shown = visiblePanes().filter(function (pane) { return screensOf(pane).length > 1; });
    var names = [];
    shown.forEach(function (pane) {
      screensOf(pane).forEach(function (name) {
        if (names.indexOf(name) < 0) {
          names.push(name);
        }
      });
    });
    screens.hidden = names.length === 0 || state.screensAs === 'buttons';
    screenRow.hidden = names.length === 0 || state.screensAs !== 'buttons';
    if (JSON.stringify(names) !== listed) {
      listed = JSON.stringify(names);
      screens.textContent = '';
      screenRow.textContent = '';
      names.forEach(function (name) {
        var button = document.createElement('button');
        button.type = 'button';
        button.textContent = name;
        button.title = name;
        button.addEventListener('click', function () { chooseScreen(name); });
        screenRow.appendChild(button);
        var option = document.createElement('option');
        option.value = name;
        option.textContent = name;
        screens.appendChild(option);
      });
    }
    // Two drawings on different screens (a press inside one of them): the list shows none, so each of them can be picked again.
    var now = shown.map(function (pane) { return pane.screen; });
    var one = now.every(function (name) { return name === now[0]; }) ? now[0] || '' : '';
    screens.value = one;
    $$('button', screenRow).forEach(function (button, index) {
      var on = names[index] === one;
      button.classList.toggle('on', on);
      button.setAttribute('aria-pressed', on ? 'true' : 'false');
    });
  }

  function chooseScreen(name) {
    visiblePanes().forEach(function (pane) {
      if (screensOf(pane).indexOf(name) >= 0) {
        post(pane, { coai: 'screen', name: name });
      }
    });
  }

  screens.addEventListener('change', function () { chooseScreen(screens.value); });

  function show(pane, view) {
    var doc = docs[view];
    if (!doc) {
      return;
    }
    if (pane.caption) {
      pane.caption.textContent = doc.name;
    }
    if (pane.view === view) {
      return;
    }
    pane.view = view;
    pane.element.setAttribute('data-view', view);
    pane.frame.setAttribute('title', doc.name);
    pane.width = pane.baseWidth;
    pane.height = pane.baseHeight;
    pane.crop = null;
    layoutPane(pane);
    pane.frame.srcdoc = doc.srcdoc;
    pane.screen = doc.screens[0] || '';
  }

  panes.forEach(function (pane) {
    pane.frame.addEventListener('load', function () {
      post(pane, { coai: 'marks', on: state.marks });
      post(pane, { coai: 'hello', w: pane.baseWidth, h: pane.baseHeight });
    });
    // A browser fires the scroll a pane got from another one later, after this handler ended; when that pane is shorter its
    // position is clamped, and passing it back would pull the taller pane up. So each pane remembers where it was put and
    // ignores the one scroll that lands there.
    pane.viewport.addEventListener('scroll', function () {
      var echo = pane.echo;
      pane.echo = null;
      if (state.syncing || (echo && echo.left === pane.viewport.scrollLeft && echo.top === pane.viewport.scrollTop)) {
        return;
      }
      state.syncing = true;
      visiblePanes().forEach(function (other) {
        var before = { left: other.viewport.scrollLeft, top: other.viewport.scrollTop };
        if (other !== pane) {
          other.viewport.scrollLeft = pane.viewport.scrollLeft;
          other.viewport.scrollTop = pane.viewport.scrollTop;
          var after = { left: other.viewport.scrollLeft, top: other.viewport.scrollTop };
          other.echo = after.left !== before.left || after.top !== before.top ? after : null;
        }
      });
      state.syncing = false;
    });
    pane.viewport.addEventListener('wheel', function (event) {
      if (state.mode !== 'move' && !event.ctrlKey) {
        return;
      }
      state.autoFit = null;
      event.preventDefault();
      // The point of the drawing under the pointer stays there: it is measured, because a drawing narrower than its pane is
      // centred and moves on its own while it grows.
      var from = pane.zoom.getBoundingClientRect();
      var x = (event.clientX - from.left) / state.scale;
      var y = (event.clientY - from.top) / state.scale;
      setScale(state.scale * (event.deltaY < 0 ? 1.1 : 1 / 1.1));
      var to = pane.zoom.getBoundingClientRect();
      pane.viewport.scrollLeft += to.left + x * state.scale - event.clientX;
      upright(pane).scrollTop += to.top + y * state.scale - event.clientY;
    }, { passive: false });
    var shield = $('.coai-shield', pane.element);
    if (shield) {
      shield.addEventListener('pointerdown', function (event) {
        var pointer = event.pointerId;
        var startX = event.clientX;
        var startY = event.clientY;
        var left = pane.viewport.scrollLeft;
        var tall = upright(pane);
        var top = tall.scrollTop;
        shield.setPointerCapture(event.pointerId);
        function move(next) {
          if (next.pointerId !== pointer) {
            return;
          }
          pane.viewport.scrollLeft = left - (next.clientX - startX);
          tall.scrollTop = top - (next.clientY - startY);
        }
        // A drag ends on the button going up, and also when the browser cancels it or the capture is lost (a context menu,
        // Alt+Tab, a touch gesture) — or the pane would follow the pointer with no button held.
        var ends = ['pointerup', 'pointercancel', 'lostpointercapture'];
        function up() {
          shield.removeEventListener('pointermove', move);
          ends.forEach(function (type) { shield.removeEventListener(type, up); });
        }
        shield.addEventListener('pointermove', move);
        ends.forEach(function (type) { shield.addEventListener(type, up); });
      });
    }
  });

  // Messages: from a pane's own frame only a size or a screen name; from the window around the page (the VS Code panel)
  // only "embedded", with the variant that was chosen when there is one, and with "titled" when that window shows the title and
  // the gate itself: then this page hides its own row with them, and its texts start closed. A panel of coai 3.3 and older does
  // not say "titled", and a saved copy hears nothing: there the page shows all of it. A panel that keeps how the person likes
  // the page says that too, "texts" and "screens", and again in "kept" after a choice (layout.js). Anything else is ignored.
  // A pane's frame is sandboxed without allow-same-origin, so its messages carry the opaque origin, the word 'null'; that is
  // checked with its window. The window around the page has a real origin, but a different one in every editor (a webview id
  // this page is not told), so there the window object is the check, and "embedded" only hides what the panel draws itself and
  // picks the view a page with tabs opens on (once: the panel may say the word twice, and a pressed tab stays).
  var opensOn = null; // set by the layout, until the person presses a tab: shows one view
  var setTexts = null; // set by the layout: hides the texts, or shows them narrow or wide
  var heedKept = null; // set by the layout: takes what the panel keeps, and says whether that was anything
  window.addEventListener('message', function (event) {
    var message = event.data;
    if (!message || typeof message !== 'object') {
      return;
    }
    if (window.parent !== window && event.source === window.parent) {
      if (message.coai === 'embedded' && !document.body.classList.contains('coai-embedded')) {
        document.body.classList.add('coai-embedded');
        if (message.titled === true) {
          document.body.classList.add('coai-titled');
          setTexts('hidden');
        }
        if (heedKept(message)) {
          setTexts(message.texts);
          state.screensAs = message.screens;
          renderScreens();
        }
        if (opensOn && typeof message.chosen === 'string' && Object.prototype.hasOwnProperty.call(docs, message.chosen)) {
          opensOn(message.chosen);
        }
        refit(); // rows are gone: the panes got higher
      } else if (message.coai === 'kept') {
        heedKept(message);
      }
      return;
    }
    var pane = panes.filter(function (candidate) { return candidate.frame.contentWindow === event.source; })[0];
    if (!pane || event.origin !== 'null') {
      return;
    }
    if (message.coai === 'size' && typeof message.w === 'number' && typeof message.h === 'number') {
      pane.width = Math.max(pane.baseWidth, Math.min(LONGEST, Math.ceil(message.w)));
      pane.height = Math.max(1, Math.min(LONGEST, Math.ceil(message.h)));
      heedCrop(pane, message.crop);
      layoutPane(pane);
      refit();
    } else if (message.coai === 'screen' && typeof message.name === 'string') {
      pane.screen = message.name;
      renderScreens();
    }
  });

  var marks = $('#coai-marks');
  if (marks) {
    marks.addEventListener('change', function () {
      state.marks = marks.checked;
      panes.forEach(function (pane) { post(pane, { coai: 'marks', on: state.marks }); });
    });
  }

  function setMode(mode) {
    state.mode = mode === 'move' ? 'move' : 'use';
    document.body.classList.toggle('coai-moving', state.mode === 'move');
    $$('[data-mode]').forEach(function (button) {
      button.classList.toggle('on', button.getAttribute('data-mode') === state.mode);
    });
  }

  $$('[data-mode]').forEach(function (button) {
    button.addEventListener('click', function () { setMode(button.getAttribute('data-mode')); });
  });

  $$('[data-zoom]').forEach(function (button) {
    button.addEventListener('click', function () {
      var what = button.getAttribute('data-zoom');
      state.autoFit = what === 'fit' ? fit : null;
      if (what === 'in') {
        setScale(state.scale * 1.15);
      } else if (what === 'out') {
        setScale(state.scale / 1.15);
      } else if (what === 'fit') {
        fit();
      } else {
        setScale(1);
      }
    });
  });

  // A fitted page stays fitted when the panel or window changes size, full screen included.
  window.addEventListener('resize', refit);

  document.addEventListener('keydown', function (event) {
    var target = event.target;
    if (target instanceof Element && target.closest('input,textarea,select')) {
      return;
    }
    if (['+', '=', '-', '0'].indexOf(event.key) >= 0) {
      state.autoFit = null;
    }
    if (event.key === '+' || event.key === '=') {
      setScale(state.scale * 1.15);
    } else if (event.key === '-') {
      setScale(state.scale / 1.15);
    } else if (event.key === '0') {
      setScale(1);
    }
  });

  var full = $('#coai-full');
  if (full && window.parent === window && document.documentElement.requestFullscreen) {
    full.hidden = false;
    full.addEventListener('click', function () {
      if (document.fullscreenElement) {
        void document.exitFullscreen();
      } else {
        void document.documentElement.requestFullscreen();
      }
    });
  }

