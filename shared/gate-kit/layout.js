  // The one layout of both gates (issue #1248): tabs Today / 1 / 2 (/ 3) / Compare / All in the row of the tools, and the
  // texts in a panel at the right, narrow or wide (issue #1263). The two gates differ in what a pane shows and in the tab
  // that opens first (data-first on the body): a design opens on its first variant, an architecture on All.
  var tabs = $$('[data-tab]');
  var ids = Object.keys(docs);
  var picks = panes.slice(0, 2).map(function (pane) { return $('.coai-pick', pane.element); });
  var firstTab = document.body.getAttribute('data-first');
  // A drawing opens whole in width; a diagram is small, so it opens whole in both directions.
  var opensAt = document.body.classList.contains('coai-arch') ? fit : fitWidth;

  // What a tab shows, pane by pane.
  function viewsOf(tab) {
    if (tab === 'all') {
      return ids;
    }
    return tab === 'compare' ? picks.map(function (pick) { return pick.value; }) : [tab];
  }

  // Going from one drawing to several fits them; going back to one drawing goes back to its zoom from before.
  var before = { scale: 1, autoFit: opensAt };
  var several = false;
  function zoomFor(many) {
    if (many && !several) {
      before = { scale: state.scale, autoFit: state.autoFit };
      state.autoFit = opensAt;
    } else if (!many && several) {
      state.autoFit = before.autoFit;
      setScale(before.scale);
    }
    several = many;
  }

  function choose(tab) {
    tabs.forEach(function (button) {
      var on = button.getAttribute('data-tab') === tab;
      button.classList.toggle('on', on);
      button.setAttribute('aria-selected', on ? 'true' : 'false');
    });
    var views = viewsOf(tab);
    zoomFor(views.length > 1);
    panes.forEach(function (pane, index) {
      pane.element.hidden = index >= views.length;
      if (index < views.length) {
        show(pane, views[index]);
      }
    });
    document.body.classList.toggle('coai-comparing', tab === 'compare');
    document.body.classList.toggle('coai-alone', views.length === 1);
    $$('[data-card]').forEach(function (card) {
      card.classList.toggle('on', views.length === 1 && card.getAttribute('data-card') === tab);
    });
    renderScreens();
    refit();
  }

  picks.forEach(function (pick, index) {
    ids.forEach(function (id) {
      var option = document.createElement('option');
      option.value = id;
      option.textContent = docs[id].name;
      pick.appendChild(option);
    });
    pick.value = ids[index];
    pick.addEventListener('change', function () { choose('compare'); });
  });

  tabs.forEach(function (button) {
    button.addEventListener('click', function () {
      opensOn = null; // the person chose what to look at
      choose(button.getAttribute('data-tab'));
    });
  });

  var notes = $('#coai-notes');
  var widths = $$('[data-texts]');
  var texts = 'narrow'; // or 'wide', or 'hidden'
  setTexts = function (word) {
    texts = word;
    notes.hidden = word === 'hidden';
    notes.classList.toggle('coai-wide', word === 'wide');
    widths.forEach(function (button) {
      var on = button.getAttribute('data-texts') === word;
      button.classList.toggle('on', on);
      button.setAttribute('aria-pressed', on ? 'true' : 'false');
    });
    refit(); // the panes got wider or narrower
  };
  // The width that is on, pressed again, hides the texts.
  widths.forEach(function (button) {
    button.addEventListener('click', function () {
      var width = button.getAttribute('data-texts');
      setTexts(width === texts ? 'hidden' : width);
    });
  });

  // The gear: what the panel keeps for the gates that are opened later. The menu shows what is KEPT, which may be another thing
  // than what this page shows now; a choice changes its own part of the page and tells the panel that one thing.
  var gear = $('#coai-gear');
  var menu = $('#coai-menu');
  var answers = $$('[data-keep]', menu);
  function may(question, value) {
    return answers.some(function (one) { return one.getAttribute('data-keep') === question && one.value === value; });
  }
  heedKept = function (message) {
    if (!may('texts', message.texts) || !may('screens', message.screens)) {
      return false;
    }
    answers.forEach(function (one) { one.checked = one.value === message[one.getAttribute('data-keep')]; });
    gear.hidden = false;
    return true;
  };
  function openMenu(on) {
    menu.hidden = !on;
    gear.setAttribute('aria-expanded', on ? 'true' : 'false');
  }
  gear.addEventListener('click', function () { openMenu(menu.hidden); });
  // A press in a drawing, or in the panel around the page, never reaches this document: the page only loses the focus.
  window.addEventListener('blur', function () { openMenu(false); });
  document.addEventListener('pointerdown', function (event) {
    if (!(event.target instanceof Element && event.target.closest('.coai-settings'))) {
      openMenu(false);
    }
  });
  document.addEventListener('keydown', function (event) {
    if (event.key === 'Escape' && !menu.hidden) {
      openMenu(false);
      gear.focus();
    }
  });
  answers.forEach(function (one) {
    one.addEventListener('change', function () {
      var question = one.getAttribute('data-keep');
      if (question === 'texts') {
        setTexts(one.value);
      } else {
        state.screensAs = one.value;
        renderScreens();
        refit(); // a row came or went
      }
      // The panel checks that this page sent it; it holds one of the words above and nothing else, and the panel's id is not told here.
      window.parent.postMessage({ coai: 'view', set: question, value: one.value }, '*'); // NOSONAR
    });
  });

  opensOn = choose; // a decided file opens on the chosen variant
  state.autoFit = opensAt;
  choose(firstTab === 'all' || docs[firstTab] ? firstTab : ids[0]);
