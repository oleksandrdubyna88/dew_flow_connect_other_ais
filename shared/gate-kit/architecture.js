  // Layout B (architecture gate): compare first. The "Show" switch puts Today and the variants side by side (all of them
  // at the start); a click on a variant card in the rail shows Today next to that variant. The rail and the explanation
  // strip are plain text; in VS Code the panel draws its own rail with the choice and hides this one.
  var switches = $$('[data-show]');

  function choose(list) {
    var wanted = list.split(' ').filter(function (id) { return docs[id]; });
    panes.forEach(function (pane, index) {
      pane.element.hidden = index >= wanted.length;
      if (index < wanted.length) {
        show(pane, wanted[index]);
      }
    });
    switches.forEach(function (button) {
      button.classList.toggle('on', button.getAttribute('data-show') === list);
    });
    $$('[data-card]').forEach(function (card) {
      card.classList.toggle('on', wanted.indexOf(card.getAttribute('data-card')) >= 0);
    });
    if (state.autoFit) {
      fit();
    }
  }

  switches.forEach(function (button) {
    button.addEventListener('click', function () { choose(button.getAttribute('data-show')); });
  });

  $$('[data-card]').forEach(function (card) {
    card.addEventListener('click', function () {
      var id = card.getAttribute('data-card');
      var pair = (docs.today ? 'today ' : '') + id;
      var match = switches.filter(function (button) { return button.getAttribute('data-show') === pair; })[0];
      // With no Today (a new system) there is no "Today | n" button: the card shows its variant alone.
      choose(match ? pair : id);
    });
  });

  if (switches.length > 0) {
    choose(switches[0].getAttribute('data-show'));
  }
  state.autoFit = true;
  fit();
