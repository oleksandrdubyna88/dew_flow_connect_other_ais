  // The one layout of both gates (issue #1248): tabs Today / 1 / 2 (/ 3) / Compare / All in the row of the tools, and the
  // texts in a panel at the right that a button opens and closes. The two gates differ in what a pane shows and in the tab
  // that opens first (data-first on the body): a design opens on its first variant, an architecture on All.
  var tabs = $$('[data-tab]');
  var ids = Object.keys(docs);
  var picks = panes.slice(0, 2).map(function (pane) { return $('.coai-pick', pane.element); });
  var firstTab = document.body.getAttribute('data-first');
  // A drawing opens whole in width; a diagram is small, so it opens whole in both directions.
  var opensAt = firstTab === 'all' ? fit : fitWidth;

  // What a tab shows, pane by pane.
  function viewsOf(tab) {
    if (tab === 'all') {
      return ids;
    }
    return tab === 'compare' ? picks.map(function (pick) { return pick.value; }) : [tab];
  }

  // Several drawings beside each other always open fitted; going back to one drawing goes back to its zoom from before.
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
  var notesButton = $('#coai-texts');
  setNotes = function (on) {
    notes.hidden = !on;
    notesButton.classList.toggle('on', on);
    notesButton.setAttribute('aria-expanded', on ? 'true' : 'false');
    refit(); // the panes got wider or narrower
  };
  notesButton.addEventListener('click', function () { setNotes(notes.hidden); });

  // A decided design opens on the chosen variant. An architecture stays on All, where the variants are seen together.
  opensOn = firstTab === 'all' ? null : choose;
  state.autoFit = opensAt;
  choose(firstTab === 'all' || docs[firstTab] ? firstTab : ids[0]);
