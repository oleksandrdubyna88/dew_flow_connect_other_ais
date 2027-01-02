/**
 * Where the map of the gates leads to on the Review rounds page (issue #1274): the page's half. Every date is shown and no other filter stays, so what
 * is on the screen is what the map counted. No import of `vscode`.
 */

/**
 * A place in another database is taken twice: at once, and again when the rows of that database are on the page, for its arrival clears the filters.
 * A press in between is the person's own way, and the second time is left out.
 */
export const PLACE_SCRIPT = `
  var going = null;
  var placed = null;
  function goTo(place) {
    placed = null;
    going = place.store && STORE !== place.store && STORE.indexOf(place.store + '#') !== 0 ? place : null;
    touched();
    showTab(place.tab);
    if (place.tab === 'consultations') { choosePeriod('consultations', 'all'); }
    document.getElementById('place').hidden = true;
    if (place.tab !== 'rounds') { return; }
    state.filters = {};
    state.search = '';
    document.getElementById('search').value = '';
    for (var i = 0; i < selects.length; i++) { selects[i].value = ''; }
    fromInput.value = '';
    toInput.value = '';
    markPeriod('conversations', 'all');
    if (place.stage) { onlyStage(place.stage); }
    readDates();
  }
  function onlyStage(stage) {
    var box = document.querySelector('[data-filter="stage"]');
    var offered = Array.prototype.some.call(box.querySelectorAll('option'), function (one) { return one.getAttribute('value') === stage; });
    if (!offered) { box.innerHTML += '<option value="' + esc(stage) + '">' + esc(stage) + '</option>'; }
    box.value = stage;
    state.filters.stage = stage;
    placed = stage;
    placeLine();
  }
  /** Said only when every file is read: until then the stage may still come. */
  function placeLine() {
    if (placed === null) { return; }
    var rounds = ROWS.filter(function (r) { return inView(r, 'rounds'); });
    var none = !FILLING && state.filters.stage === placed && !rounds.some(function (r) { return r.stage === placed; });
    var line = document.getElementById('place');
    line.hidden = !none;
    line.textContent = none ? 'No ' + placed + ' among the ' + rounds.length + ' newest rows that this page loaded. Older ones are in the database and are not shown here.' : '';
  }
  function arrived() {
    if (going) { goTo(Object.assign({}, going, { store: '' })); }
  }
  document.addEventListener('click', function () { going = null; }, true);
`;
