  // Layout A (design gate): tabs Today / Variant 1 / Variant 2 (/ Variant 3) / Compare, the notes panel on the right.
  // One pane for a single view; Compare shows two panes side by side, each with its own picker.
  var tabs = $$('[data-tab]');
  var first = panes[0];
  var second = panes[1];
  var ids = Object.keys(docs);

  function pickers() {
    return panes.map(function (pane) { return $('.coai-pick', pane.element); });
  }

  function cards(shown) {
    $$('[data-card]').forEach(function (card) {
      card.hidden = shown.length > 0 && shown.indexOf(card.getAttribute('data-card')) < 0;
    });
  }

  // A drawing opens whole in width: at 100% its right side could lie outside the pane, in Compare most of all. Compare always
  // opens so; leaving it goes back to the zoom from before.
  var before = { scale: 1, autoFit: fitWidth };
  function zoomFor(compare) {
    if (compare && second.element.hidden) {
      before = { scale: state.scale, autoFit: state.autoFit };
      state.autoFit = fitWidth;
    } else if (!compare && !second.element.hidden) {
      state.autoFit = before.autoFit;
      setScale(before.scale);
    }
  }

  function choose(tab) {
    tabs.forEach(function (button) {
      var on = button.getAttribute('data-tab') === tab;
      button.classList.toggle('on', on);
      button.setAttribute('aria-selected', on ? 'true' : 'false');
    });
    var compare = tab === 'compare';
    zoomFor(compare);
    second.element.hidden = !compare;
    pickers().forEach(function (picker) {
      if (picker) {
        picker.hidden = !compare;
      }
    });
    document.body.classList.toggle('coai-comparing', compare);
    if (compare) {
      var left = pickers()[0];
      var right = pickers()[1];
      show(first, left.value);
      show(second, right.value);
      cards([left.value, right.value]);
    } else {
      show(first, tab);
      cards(tab === 'today' ? [] : [tab]);
    }
    refit();
  }

  pickers().forEach(function (picker, index) {
    if (!picker) {
      return;
    }
    ids.forEach(function (id) {
      var option = document.createElement('option');
      option.value = id;
      option.textContent = docs[id].name;
      picker.appendChild(option);
    });
    picker.value = index === 0 ? ids[0] : ids[1];
    picker.addEventListener('change', function () { choose('compare'); });
  });

  tabs.forEach(function (button) {
    button.addEventListener('click', function () {
      opensOn = null; // the person chose what to look at
      choose(button.getAttribute('data-tab'));
    });
  });

  opensOn = choose;
  state.autoFit = fitWidth;
  choose(docs.v1 ? 'v1' : ids[0]);
