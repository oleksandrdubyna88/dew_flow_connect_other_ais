(function () {
  'use strict';
  // coai gate kit, inside one mockup or diagram frame (a sandboxed srcdoc, no same origin).
  // It switches screens (data-goto), shows and hides elements (data-toggle), turns the change marks on and off when the
  // page asks, shows hover text (data-note, data-explain) and tells the page its size and its screen.
  // It takes messages only from the page around it, and sends that page only a size and a screen name.
  var body = document.body;
  var screens = Array.prototype.slice.call(document.querySelectorAll('.coai-screen'));
  var tip = document.getElementById('coai-tip');
  var MAX = 40000;
  var AROUND = 12; // kept free around the drawing
  var LEAST = { w: 320, h: 160 }; // a hover text has room in this
  var MOST_UNASKED = 120; // reports in a row without a person's action: two seconds of a moving part
  var SHAPES = 'rect,circle,ellipse,line,polyline,polygon,path,text,image,use';
  var MARKED = '[data-change="added"],[data-change="changed"],[data-change="removed"]'; // "same" has no mark
  var UNDRAWN = 'script,style,defs,marker,symbol,pattern,mask,clipPath';
  var CONTROLS = 'img,input,button,select,textarea,progress,meter,hr';
  var nominal = null; // the size the content is laid out for, told by the page in "hello"
  var sent = '';
  var unasked = 0;
  var due = false;
  var hovers = false; // the drawing has a :hover rule of its own, so the pointer can change its size
  var crop = { x: 0, y: 0, w: 0, h: 0 }; // the part of the frame the pane shows
  var bars = document.createElement('div');
  bars.setAttribute('id', 'coai-bars');
  // Beside the body, not in it: they are placed by the frame, also when the body is what fixed elements are placed by.
  [bars, tip].forEach(function (layer) {
    if (layer) {
      document.documentElement.appendChild(layer);
    }
  });

  function each(root, selector, work) {
    Array.prototype.slice.call(root.querySelectorAll(selector)).forEach(function (element) { work(element); });
  }

  // The target is '*' because the page around a sandboxed srcdoc frame is reached by its window object, and the frame cannot
  // know its origin (a saved copy is a file: page). The messages carry only a size and a screen name.
  function post(message) {
    if (window.parent !== window) {
      window.parent.postMessage(message, '*'); // NOSONAR: the frame cannot know its parent's origin (see above)
    }
  }

  // The frame is always as large as its content: it has no scrollbar (frame.css), the pane around it scrolls. For that the
  // content must not depend on the frame's own size, or each measure would change the next one: the document is laid out at the
  // width the page names, and vw and vh count from that nominal size.
  function pin(style) {
    Array.prototype.slice.call(style).forEach(function (name) {
      var value = style.getPropertyValue(name);
      if (/["']|url\(/.test(value)) { // a text or an address may contain "100vh"; it is no length
        return;
      }
      var pinned = value.replace(/([\d.]{1,9})[dsl]?v(w|h|min|max|i|b)\b/gi, function (all, count, unit) {
        var sides = { w: nominal.w, i: nominal.w, h: nominal.h, b: nominal.h, min: Math.min(nominal.w, nominal.h), max: Math.max(nominal.w, nominal.h) };
        return (Number(count) * sides[unit.toLowerCase()] / 100) + 'px';
      });
      if (pinned !== value) {
        style.setProperty(name, pinned, style.getPropertyPriority(name));
      }
    });
  }

  function pinRules(rules) {
    Array.prototype.slice.call(rules).forEach(function (rule) {
      if (rule.style) {
        pin(rule.style);
      }
      if (rule.cssRules) {
        pinRules(rule.cssRules);
      }
    });
  }

  function layOutAt(width, height) {
    nominal = { w: width, h: height };
    document.documentElement.style.setProperty('width', width + 'px', 'important');
    Array.prototype.slice.call(document.styleSheets).forEach(function (sheet, index) {
      pinRules(sheet.cssRules);
      // The first sheet is the kit's own; its hover rule only thickens a line. A nested rule is in the text of the one around it.
      hovers = hovers || (index > 0 && Array.prototype.slice.call(sheet.cssRules).some(function (rule) { return /:hover/.test(rule.cssText); }));
    });
    Array.prototype.slice.call(document.querySelectorAll('[style]')).forEach(function (element) { pin(element.style); });
  }

  // A fixed element (a dialog over the page) is placed by the window, here by the frame, and takes no room in the content. When
  // there is one, the body takes the window's part (frame.css) and is as high as the nominal size: then the dialog does not
  // depend on the frame's size, and one that reaches below the page counts as content.
  function holdFixed() {
    body.classList.toggle('coai-fixed', Array.prototype.slice.call(body.querySelectorAll('*')).some(function (element) {
      return window.getComputedStyle(element).position === 'fixed' && element.getClientRects().length > 0;
    }));
  }

  function paints(style) {
    return style.backgroundImage !== 'none' || style.boxShadow !== 'none' || !/^transparent$|, 0\)$/.test(style.backgroundColor) ||
      ['Top', 'Right', 'Bottom', 'Left'].some(function (side) { return parseFloat(style['border' + side + 'Width']) > 0; });
  }

  // What ::before and ::after paint: nothing, something inside the element's own box, or something placed anywhere (no
  // script can measure that one).
  function pseudo(element) {
    return ['::before', '::after'].reduce(function (most, which) {
      var style = window.getComputedStyle(element, which);
      if (style.content === 'none' || style.content === 'normal') {
        return most;
      }
      return style.position === 'static' && style.transform === 'none' ? Math.max(most, 1) : 2;
    }, 0);
  }

  function addText(element, add) {
    Array.prototype.slice.call(element.childNodes).forEach(function (node) {
      if (node.nodeType === 3 && node.textContent.trim()) {
        var range = document.createRange();
        range.selectNodeContents(node);
        add(range.getBoundingClientRect());
      }
    });
  }

  // Adds what an HTML element draws to the box; false when a part of it cannot be measured.
  function addElement(element, add) {
    var style = window.getComputedStyle(element);
    if (style.visibility === 'hidden') {
      return true;
    }
    var beside = pseudo(element);
    var rect = element.getBoundingClientRect();
    if (beside === 1 || element.matches(CONTROLS) || element.matches(MARKED) || paints(style)) {
      add(rect);
    }
    if (style.display === 'list-item') { // its bullet, number or triangle: at the start of the box, or before it
      add({ left: rect.left - (style.listStylePosition === 'outside' ? 30 : 0), top: rect.top, right: rect.left, bottom: rect.bottom, width: 1, height: rect.height });
    }
    addText(element, add);
    return beside < 2;
  }

  // The box of what is really drawn. A wrapper that paints nothing does not count: it is as wide as the page, and a small
  // drawing would stand in an empty margin. Null: not known, show the whole frame.
  function drawn() {
    var box = { left: Infinity, top: Infinity, right: -Infinity, bottom: -Infinity };
    var known = true;
    function add(rect) {
      if (rect.width > 0 || rect.height > 0) {
        box.left = Math.min(box.left, rect.left);
        box.top = Math.min(box.top, rect.top);
        box.right = Math.max(box.right, rect.right);
        box.bottom = Math.max(box.bottom, rect.bottom);
      }
    }
    each(body, '*', function (element) {
      if (element.closest(UNDRAWN)) {
        return;
      }
      if (element.getClientRects().length === 0) {
        // Not shown, or a wrapper with no box of its own, whose text is drawn all the same.
        if (!element.closest('[hidden]') && window.getComputedStyle(element).display === 'contents') {
          addText(element, add);
        }
      } else if (!element.ownerSVGElement) {
        known = addElement(element, add) && known;
      } else if (element.matches(SHAPES)) {
        add(element.getBoundingClientRect());
      }
    });
    return known && box.right > box.left ? box : null;
  }

  // The drawn box with a margin; not smaller than a hover text needs, not larger than the frame.
  function cropOf(width, height) {
    var box = drawn();
    if (!box) {
      return { x: 0, y: 0, w: width, h: height };
    }
    var x = Math.min(Math.max(0, Math.floor(box.left - AROUND)), Math.max(0, width - LEAST.w));
    var y = Math.min(Math.max(0, Math.floor(box.top - AROUND)), Math.max(0, height - LEAST.h));
    return {
      x: x,
      y: y,
      w: Math.min(width - x, Math.max(LEAST.w, Math.ceil(box.right + AROUND) - x)),
      h: Math.min(height - y, Math.max(LEAST.h, Math.ceil(box.bottom + AROUND) - y))
    };
  }

  // The bar of a mark stands beside its element, not on its first letters. The bars have a layer of their own, so nothing in
  // the drawing moves. Beside a word in a line there is only the space before it.
  function drawBars() {
    bars.textContent = '';
    if (!body.classList.contains('coai-marks')) {
      return;
    }
    var found = []; // first all places are read, then all bars are written: one layout, not one for each bar
    each(body, MARKED, function (element) {
      var rect = element.getBoundingClientRect();
      if (!element.ownerSVGElement && rect.width > 0 && rect.height > 0) {
        var gap = window.getComputedStyle(element).display === 'inline' ? 4 : 8;
        found.push({ kind: element.getAttribute('data-change'), left: Math.max(0, rect.left - gap), top: rect.top, height: rect.height });
      }
    });
    found.forEach(function (place) {
      var bar = document.createElement('i');
      bar.className = place.kind;
      bar.style.left = place.left + 'px';
      bar.style.top = place.top + 'px';
      bar.style.height = place.height + 'px';
      bars.appendChild(bar);
    });
  }

  function size() {
    // A rule that still answers to the frame's size (a height media query) could go on for ever.
    if (!nominal || unasked >= MOST_UNASKED) {
      return;
    }
    holdFixed();
    drawBars();
    var box = body.getBoundingClientRect();
    var width = Math.max(nominal.w, box.left + body.scrollWidth);
    var height = Math.max(LEAST.h, document.documentElement.getBoundingClientRect().height, box.top + body.scrollHeight);
    var message = { coai: 'size', w: Math.min(MAX, Math.ceil(width)), h: Math.min(MAX, Math.ceil(height)) };
    crop = message.crop = cropOf(message.w, message.h);
    if (JSON.stringify(message) !== sent) {
      sent = JSON.stringify(message);
      unasked += 1;
      post(message);
    }
  }

  // After something the person did: its effect (a fold that opens, a checkbox that shows a part) comes after the event.
  function sizeSoon() {
    unasked = 0;
    if (!due) {
      due = true;
      window.setTimeout(function () { due = false; size(); }, 0);
    }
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

  window.addEventListener('resize', size);
  if (window.ResizeObserver) {
    new window.ResizeObserver(size).observe(body);
  }
  // What the observer cannot see: a part that opens outside the flow (a menu on click or hover), a picture that arrives.
  ['click', 'input', 'change', 'toggle', 'load', 'transitionend', 'animationend', 'focusin', 'focusout'].forEach(function (type) {
    document.addEventListener(type, sizeSoon, true);
  });
  ['mouseover', 'mouseout'].forEach(function (type) {
    document.addEventListener(type, function () {
      if (hovers) {
        sizeSoon();
      }
    }, true);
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
      drawBars();
    } else if (message.coai === 'screen' && typeof message.name === 'string') {
      unasked = 0;
      show(message.name);
    } else if (message.coai === 'hello') {
      layOutAt(Number(message.w) || 960, Number(message.h) || 600);
      body.style.setProperty('--coai-height', nominal.h + 'px');
      sent = '';
      unasked = 0;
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
    var left = Math.min(x + 14, crop.x + crop.w - tip.offsetWidth - 4);
    var top = Math.min(y + 14, crop.y + crop.h - tip.offsetHeight - 4);
    tip.style.left = Math.max(crop.x + 4, left) + 'px';
    tip.style.top = Math.max(crop.y + 4, top) + 'px';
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
