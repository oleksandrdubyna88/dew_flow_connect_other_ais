/**
 * The databases on the Review rounds page, one card each, and the table "Where the data is" in Setup (issue #1256; the drawing that the person chose is `52164dcd.design-1`, variant 2).
 *
 * <p>Strings only. The script below runs in the page; the host decides everything else (`roundStores.ts`).</p>
 */
import { escapeHtml } from './escapeHtml';
import { claudeFolderHere, isLeftBehind, nameOf, newestStore, OWN, type RoundStore, type StoreProblem } from './roundStores';

const two = (n: number): string => String(n).padStart(2, '0');
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/** `today 10:42`, `11 Dec 16:20`, and the year when it is another one. Local time. */
export function newestText(utc: string, now: Date): string {
  const at = new Date(utc); // an empty text is no moment either
  if (Number.isNaN(at.getTime())) {
    return 'no rounds';
  }
  const time = `${two(at.getHours())}:${two(at.getMinutes())}`;
  const year = at.getFullYear() === now.getFullYear() ? '' : ` ${at.getFullYear()}`;

  return at.toDateString() === now.toDateString() ? `today ${time}` : `${at.getDate()} ${MONTHS[at.getMonth()]!}${year} ${time}`;
}

const dayText = (utc: string): string => {
  const at = new Date(utc);

  return `${at.getDate()} ${MONTHS[at.getMonth()]!} ${at.getFullYear()}`;
};

/** What each state says in the place of the newest round; `ready` says the round itself. */
const STATES: Readonly<Record<Exclude<RoundStore['state'], 'ready'>, string>> = {
  reading: 'reading…',
  old: 'its coai-mcp needs the update',
  unread: 'did not answer',
  stopped: 'not running',
  unreached: 'not reached from this window',
  ask: 'Ask now',
};

/** Why a store cannot be pressed, as the hint of its card. */
const HINTS: Partial<Readonly<Record<RoundStore['state'], string>>> = {
  stopped: 'It is not started for this. Start it, and its rounds can be shown here.',
  unreached: 'Open a window on that side to see its rounds.',
  old: 'Update coai-mcp there, and its rounds can be shown here.',
  ask: 'A server is asked only when you press.',
};

const said = (store: RoundStore, now: Date): string =>
  (store.state !== 'ready' ? STATES[store.state] : store.newest === '' ? 'no rounds' : `newest ${newestText(store.newest, now)}`);

const pressable = (store: RoundStore): boolean => store.key === OWN || ['ready', 'unread', 'ask'].includes(store.state);

function card(store: RoundStore, shownKey: string, now: Date): string {
  const on = store.key === shownKey;
  const title = [store.folder, store.why, HINTS[store.state]].filter((one) => one !== undefined && one !== '').join('\n');

  return `<button type="button" class="store${on ? ' on' : ''}" data-store="${escapeHtml(store.key)}" aria-pressed="${on}" title="${escapeHtml(title)}"${pressable(store) ? '' : ' disabled'}>`
    + `<span class="store-name">${on ? '✓ ' : ''}${escapeHtml(store.label)}</span><span class="store-path">${escapeHtml(store.folder)}</span><span class="store-said">${escapeHtml(said(store, now))}</span></button>`;
}

/** Everything that stands between the tabs and the table. */
export interface StoresView {
  readonly stores: readonly RoundStore[];
  readonly shown: RoundStore;
  readonly offer: RoundStore | undefined;
  readonly problem: StoreProblem | undefined;
}

const READ_ONLY = '<div class="store-note"><span class="badge done">read only</span> Only the database of this window can be changed here.</div>';

const offerLine = (offer: RoundStore, now: Date): string =>
  line('new', `${escapeHtml(capital(nameOf(offer)))} has a newer round: ${escapeHtml(newestText(offer.newest, now))}.`, `<button type="button" data-store="${escapeHtml(offer.key)}">Show it</button>`);

const line = (kind: string, text: string, button: string): string => `<div class="store-line ${kind}" role="status"><span>${text}</span>${button}</div>`;

function problemLine(problem: StoreProblem, shown: RoundStore): string {
  const stays = problem.key === shown.key ? 'The table still shows what it said before.' : `The table still shows ${nameOf(shown)}.`;

  return line('bad', `${escapeHtml(capital(problem.label))} did not answer (${escapeHtml(problem.why.replace(/\.$/, ''))}). ${escapeHtml(stays)}`, `<button type="button" data-store="${escapeHtml(problem.key)}">Try again</button>`);
}

const capital = (text: string): string => text.charAt(0).toUpperCase() + text.slice(1);

function leftBehindLine(shown: RoundStore): string {
  const last = shown.newest === '' ? 'It has no rounds.' : `Its last round was on ${dayText(shown.newest)}.`;

  return line('old', `Claude Code does not use this folder. ${last}`, '<button type="button" class="secondary" data-command="whereTheDataIs" data-id="setup">Where the data is…</button>');
}

export function storesHtml({ stores, shown, offer, problem }: StoresView, now = new Date()): string {
  return [
    `<div class="stores" role="group" aria-label="Databases">${stores.map((one) => card(one, shown.key, now)).join('')}</div>`,
    shown.own === true ? '' : READ_ONLY,
    isLeftBehind(shown, stores) ? leftBehindLine(shown) : '',
    drawn(offer, (one) => offerLine(one, now)),
    drawn(problem, (one) => problemLine(one, shown)),
  ].join('');
}

const drawn = <T>(one: T | undefined, draw: (one: T) => string): string => (one === undefined ? '' : draw(one));

/** The style of the cards; the colours are the ones VS Code gives. */
export const STORES_CSS = `
  .stores { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 8px; margin: 0 0 10px; }
  @media (max-width: 900px) { .stores { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
  button.store { display: flex; flex-direction: column; align-items: flex-start; gap: 2px; min-width: 0; padding: 8px 10px; text-align: left; border: 1px solid var(--vscode-panel-border); border-radius: 4px; background: var(--vscode-editorWidget-background); color: var(--vscode-foreground); }
  button.store:hover:not(:disabled) { background: var(--vscode-list-hoverBackground); }
  button.store.on { border-color: var(--vscode-focusBorder); background: var(--vscode-list-inactiveSelectionBackground); }
  button.store:disabled { opacity: .65; cursor: default; }
  .store-name { font-weight: 600; }
  .store-path, .store-said { max-width: 100%; font-size: .92em; color: var(--vscode-descriptionForeground); overflow: hidden; text-overflow: ellipsis; white-space: nowrap; min-height: 1.3em; }
  .store-note { margin: 0 0 8px; font-size: .92em; color: var(--vscode-descriptionForeground); }
  .store-line { display: flex; gap: 12px; align-items: center; justify-content: space-between; margin: 8px 0; padding: 7px 11px; border-left: 3px solid; }
  .store-line.old { border-color: var(--vscode-editorWarning-foreground); background: var(--vscode-inputValidation-warningBackground, transparent); }
  .store-line.new { border-color: var(--vscode-charts-blue); background: var(--vscode-inputValidation-infoBackground, transparent); }
  .store-line.bad { border-color: var(--vscode-errorForeground); background: var(--vscode-inputValidation-errorBackground, transparent); }
`;

/** The presses that write: the host refuses them for another store too (`extension.ts`). */
export const OWN_ONLY: readonly string[] = ['closeConsultation', 'forgetUsage', 'forgetChat'];

/** The hint of a press that is off. */
export const OWN_ONLY_HINT = 'Only the database of this window can be changed here. Choose this window above the rounds first.';

/** The tabs that are drawn from the chosen store. The other ones are about this window, or about every side. */
const STORE_TABS: readonly string[] = ['rounds', 'consultations', 'questions', 'spots'];

/**
 * The page's half. `STORE` is the token of the rows on the page: every read is sent back with it, so a row is never read from another database than the one it was drawn from.
 */
export const STORES_SCRIPT = `
  var STORE = document.getElementById('stores').getAttribute('data-of') || '${OWN}';
  function ownShown() { return STORE === '${OWN}' || STORE.indexOf('${OWN}#') === 0; }
  var touchedStores = false;
  function touched() {
    if (touchedStores) { return; }
    touchedStores = true;
    send({ type: 'command', command: 'touched', id: '1' }, null);
  }
  function storePressed(target) {
    var one = target.closest('[data-store]');
    if (!one) { return false; }
    touchedStores = true;
    send({ type: 'command', command: 'store', id: one.getAttribute('data-store') }, one);
    return true;
  }
  function storesOnTab(which) {
    document.getElementById('stores').hidden = ${JSON.stringify(STORE_TABS)}.indexOf(which) < 0;
  }
  function ownOnly() {
    var presses = document.querySelectorAll('[data-command]');
    for (var i = 0; i < presses.length; i++) {
      if (${JSON.stringify(OWN_ONLY)}.indexOf(presses[i].getAttribute('data-command')) < 0) { continue; }
      var off = !ownShown();
      if (off && !presses[i].disabled) { presses[i].disabled = true; presses[i].setAttribute('data-was', presses[i].getAttribute('title') || ''); presses[i].setAttribute('title', ${JSON.stringify(OWN_ONLY_HINT)}); }
      else if (!off && presses[i].getAttribute('data-was') !== null) { presses[i].disabled = false; presses[i].setAttribute('title', presses[i].getAttribute('data-was')); presses[i].removeAttribute('data-was'); }
    }
  }
  /** The rows of another database: nothing that was opened, ticked or read belongs to them. */
  function storePushed(message) {
    if (typeof message.stores !== 'string') { return false; }
    document.getElementById('stores').innerHTML = message.stores;
    var other = message.store !== STORE;
    STORE = message.store;
    if (other) {
      state.selected = {}; state.expanded = {}; firstPage();
      document.getElementById('consultations-body').innerHTML = ''; // the next push brings those of this database: none of the one before may be closed here
    }
    return other;
  }
  /** Only the cards: an answer about another database, while the rows stay. */
  function cardsPushed(message) {
    if (isOfThis(message)) { document.getElementById('stores').innerHTML = message.stores; }
  }
  /** The filters offer what the rows have. A value that the rows of ANOTHER database do not have is no filter there; of this one, a chosen value stays. A box in use is left alone until the focus leaves it, except when the database is another one: what it offers is gone. */
  var facetHtml = {};
  document.addEventListener('focusout', function (event) {
    if (event.target && event.target.getAttribute('data-filter')) { setTimeout(function () { facetsFit(true); }, 0); }
  });
  function facetsFit(stays) {
    var boxes = document.querySelectorAll('[data-filter]');
    for (var i = 0; i < boxes.length; i++) {
      if (!stays || boxes[i] !== document.activeElement) { facetFits(boxes[i], boxes[i].getAttribute('data-filter'), stays); }
    }
  }
  function facetFits(box, key, stays) {
    var names = {};
    var chosen = state.filters[key];
    ROWS.forEach(function (r) { [].concat(key === 'vendor' ? r.vendors : r[key]).forEach(function (v) { if (v) { names[v] = key === 'repoPath' ? r.repoName : v; } }); });
    if (stays && chosen && !Object.prototype.hasOwnProperty.call(names, chosen)) { names[chosen] = key === 'repoPath' ? chosen.split(/[\\\\/]/).pop() : chosen; }
    var kept = Object.prototype.hasOwnProperty.call(names, chosen) ? chosen : '';
    state.filters[key] = kept;
    var html = '<option value="">any</option>' + Object.keys(names).sort(function (a, b) { return a.localeCompare(b); }).map(function (v) { return '<option value="' + esc(v) + '">' + esc(names[v]) + '</option>'; }).join('');
    if (facetHtml[key] !== html) { facetHtml[key] = html; box.innerHTML = html; }
    box.value = kept;
  }
  /** What a message says is of the database on the page: an answer that was on its way to another one, or to a page before this one, is not. */
  function isOfThis(message) { return message.store === undefined || message.store === STORE; }
  /** A database whose rounds are all older than the dates on the page shows them, not an empty table. */
  function datesFit() {
    var rounds = ROWS.filter(function (r) { return inView(r, 'rounds'); });
    var inside = rounds.some(function (r) { return rowMatches(r, { from: state.filters.from, to: state.filters.to }, ''); });
    if (rounds.length === 0 || inside) { return; }
    fromInput.value = '';
    toInput.value = '';
    markPeriod('conversations', 'all');
    readDates();
  }
`;

// ---- Setup

const program = (store: RoundStore): string => (store.label.startsWith('WSL') ? `Claude in ${store.label}` : `Claude on ${store.label}`);

/** Who writes into a store, in words. */
function writer(store: RoundStore, here: string): string {
  if (store.kept === true) {
    return 'Nobody: the old folder';
  }
  const [own, other] = store.claude === true ? [`${program({ ...store, label: here })} and this VS Code window`, program(store)] : ['This VS Code window', store.label];

  return store.own === true ? own : other;
}

function rowState(store: RoundStore, newest: RoundStore | undefined): string {
  if (store.kept === true) {
    return 'kept, read only';
  }
  if (store.state !== 'ready') {
    return STATES[store.state];
  }

  return usedState(store, newest);
}

function usedState(store: RoundStore, newest: RoundStore | undefined): string {
  if (store.claude !== true) {
    return '';
  }

  return store.own === true ? '✓ one folder' : inUse(store.key === newest?.key);
}

const inUse = (isNewest: boolean): string => (isNewest ? '✓ in use' : '');

const ONE_FOLDER = '<button type="button" data-command="useOneFolder">Use one folder…</button>';

/** What the last press of "Use one folder" came to. */
export interface OneFolderResult {
  readonly done: boolean;
  readonly lines: readonly string[];
  /** The files that were in the new folder already with other content. */
  readonly already?: readonly string[];
}

const explained = (target: RoundStore): string =>
  `<div class="hint">“Use one folder” makes this window keep its data where ${escapeHtml(program(target))} keeps it: <code>${escapeHtml(target.folder)}</code>. Its chats are copied and checked first. The old folder stays as it is.</div>`;

const resultLines = ({ done, lines, already = [] }: OneFolderResult): string => lines.map((one) => `<div class="${done ? 'hint' : 'stale'}" role="status">${escapeHtml(one)}</div>`).join('\n') + notReplaced(already);

const notReplaced = (files: readonly string[]): string =>
  (files.length === 0 ? '' : `\n<details class="hint"><summary>The files that were not replaced (${files.length})</summary><ul>${files.map((one) => `<li><code>${escapeHtml(one)}</code></li>`).join('')}</ul></details>`);

/** The table that names every place where coai keeps data. Servers are not in it: they are asked only on the rounds page. */
export function dataPlacesHtml(stores: readonly RoundStore[], here: string, result: OneFolderResult | undefined, now = new Date()): string {
  const places = stores.filter((one) => one.state !== 'ask' && !one.key.startsWith('server:'));
  const newest = newestStore(places.filter((one) => one.claude === true));
  const target = claudeFolderHere(places);
  const last = (one: RoundStore): string => (one.own === true && target !== undefined ? ONE_FOLDER : escapeHtml(rowState(one, newest)));
  const rows = places.map((one) => `<tr><td>${escapeHtml(writer(one, here))}</td><td class="path">${escapeHtml(one.folder)}</td><td>${escapeHtml(one.state === 'ready' ? newestText(one.newest, now) : '')}</td>`
    + `<td title="${escapeHtml(one.why ?? '')}">${last(one)}</td></tr>`).join('');

  return `<h3>Where the data is</h3>
<table class="places"><thead><tr><th>Who writes</th><th>Folder</th><th>Newest round</th><th></th></tr></thead><tbody>${rows}</tbody></table>
${drawn(target, explained)}
${drawn(result, resultLines)}`;
}
