(function () {
  'use strict';
  // coai gate kit, inside one mockup or diagram frame (a sandboxed srcdoc, no same origin).
  // It switches screens (data-goto), shows and hides elements (data-toggle), turns the change marks on and off when the
  // page asks, shows hover text (data-note, data-explain) and tells the page its size and its screen.
  // It takes messages only from the page around it, and sends that page only a size and a screen name.
  var body = document.body;
  var screens = Array.prototype.slice.call(document.querySelectorAll('.coai-screen'));
  var tip = document.getElementById('coai-tip');
  var MAX = 8000;
  var paneWidth = Infinity; // what the page made this frame, told in "hello"
  var waiting = false;

  // The target is '*' because the page around a sandboxed srcdoc frame is reached by its window object, and the frame cannot
  // know its origin (a saved copy is a file: page). The messages carry only a size and a screen name.
  function post(message) {
    if (window.parent !== window) {
      window.parent.postMessage(message, '*'); // NOSONAR: the frame cannot know its parent's origin (see above)
    }
  }

  function size() {
    var root = document.documentElement;
    // A frame of a pane that was only just shown runs before it has the pane's width; a height measured then is wrong and
    // would cut the drawing off. So it is measured when the width arrives (the resize below). 2: rounding under browser zoom.
    waiting = window.innerWidth < paneWidth - 2;
    if (waiting) {
      return;
    }
    post({
      coai: 'size',
      w: Math.min(MAX, Math.ceil(Math.max(root.scrollWidth, body.scrollWidth))),
      // The height of the content alone: the root is never shorter than the frame, so measuring it would never let a pane
      // shrink after a tall screen or an opened toggle.
      h: Math.min(MAX, Math.ceil(body.scrollHeight))
    });
  }

  function show(name) {
    var found = null;
    screens.forEach(function (screen) {
      if (screen.getAttribute('data-screen') === name) {
        found = screen;
      }
    });
    if (!found) {
      return;
    }
    screens.forEach(function (screen) {
      screen.hidden = screen !== found;
    });
    post({ coai: 'screen', name: name });
    size();
  }

  // A diagram without its own size would be drawn at 300 x 150; give it the size of its viewBox.
  Array.prototype.slice.call(document.querySelectorAll('.coai-diagram > svg')).forEach(function (svg) {
    var box = svg.viewBox && svg.viewBox.baseVal;
    if (box && box.width > 0 && !svg.getAttribute('width')) {
      svg.setAttribute('width', String(box.width));
      svg.setAttribute('height', String(box.height));
    }
  });

  Array.prototype.slice.call(document.querySelectorAll('[data-explain],[data-note]')).forEach(function (element) {
    if (!element.hasAttribute('tabindex')) {
      element.setAttribute('tabindex', '0');
    }
  });

  window.addEventListener('resize', function () {
    if (waiting) {
      size();
    }
  });

  // The window object is the check, not the origin: this frame cannot know the origin of the page around it (a saved file, or
  // a page that is itself sandboxed, and then the origin is only the word 'null').
  window.addEventListener('message', function (event) { // NOSONAR: no origin to compare with (see above)
    if (event.source !== window.parent) {
      return;
    }
    var message = event.data;
    if (!message || typeof message !== 'object') {
      return;
    }
    if (message.coai === 'marks') {
      body.classList.toggle('coai-marks', message.on === true);
    } else if (message.coai === 'screen' && typeof message.name === 'string') {
      show(message.name);
    } else if (message.coai === 'hello') {
      paneWidth = Number(message.w) || 0;
      var visible = screens.filter(function (screen) { return !screen.hidden; })[0];
      if (visible) {
        post({ coai: 'screen', name: visible.getAttribute('data-screen') });
      }
      size();
    }
  });

  document.addEventListener('click', function (event) {
    var target = event.target instanceof Element ? event.target : null;
    if (!target) {
      return;
    }
    var go = target.closest('[data-goto]');
    if (go) {
      event.preventDefault();
      show(go.getAttribute('data-goto'));
      return;
    }
    var toggle = target.closest('[data-toggle]');
    if (toggle) {
      var element = document.getElementById(toggle.getAttribute('data-toggle'));
      if (element) {
        event.preventDefault();
        element.hidden = !element.hidden;
        size();
      }
    }
  });

  function explained(target) {
    return target instanceof Element ? target.closest('[data-explain],[data-note]') : null;
  }

  function showTip(element, x, y) {
    if (!tip) {
      return;
    }
    tip.textContent = '';
    var name = element.getAttribute('data-block');
    if (name) {
      var bold = document.createElement('b');
      bold.textContent = name;
      tip.appendChild(bold);
    }
    tip.appendChild(document.createTextNode(element.getAttribute('data-explain') || element.getAttribute('data-note') || ''));
    tip.hidden = false;
    var left = Math.min(x + 14, window.innerWidth - tip.offsetWidth - 4);
    var top = Math.min(y + 14, window.innerHeight - tip.offsetHeight - 4);
    tip.style.left = Math.max(4, left) + 'px';
    tip.style.top = Math.max(4, top) + 'px';
  }

  function hideTip() {
    if (tip) {
      tip.hidden = true;
    }
  }

  document.addEventListener('mousemove', function (event) {
    var element = explained(event.target);
    if (element) {
      showTip(element, event.clientX, event.clientY);
    } else {
      hideTip();
    }
  });
  document.addEventListener('mouseleave', hideTip);
  document.addEventListener('focusin', function (event) {
    var element = explained(event.target);
    if (element) {
      var box = element.getBoundingClientRect();
      showTip(element, box.left, box.bottom);
    }
  });
  document.addEventListener('focusout', hideTip);

  if (screens.length > 0) {
    show(screens[0].getAttribute('data-screen'));
  } else {
    size();
  }
})();
