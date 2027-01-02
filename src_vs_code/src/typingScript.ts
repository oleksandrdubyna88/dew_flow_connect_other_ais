import { TYPING_QUIET_MS, TYPING_REPORT_MS } from './typingHold';

/**
 * What the page does so that a repaint never replaces text a person is typing, written into
 * the shared page script (`pageDocument`, `panelView.ts`) — the Settings page and the sidebar run the same one.
 *
 * <p>Three jobs, in four pieces each held to the fifty lines a function may take:</p>
 * <ul>
 *   <li><b>One name for a control.</b> {@link typingScript} defines `focusKey`: the identity a control is reported under and
 *       looked up by. A setting is `setting|vendor|role|caller`, a preset `chatPresets|row|list|field`, a role's box
 *       `roles|role|prompt|field`, a search box `search|…`, any other box with an id `ctl|id||`. A list item is named by its
 *       stable id, never by its place, and a control with no stable id has no name, so nothing is restored into it.</li>
 *   <li><b>Say when somebody types.</b> Every text control — text area, text, number, password — reports an `input`, a paste
 *       included, at once for the first key after a pause and at most every {@link TYPING_REPORT_MS} ms after that. An input
 *       method's composition counts as typing for as long as it lasts.</li>
 *   <li><b>Have the last word.</b> The host sends `mayRepaint` with a number before it paints under a focused text control;
 *       the page saves what it has not saved (a typed box in a setting, which otherwise saves when it is left), and answers
 *       with that number and whether a key is younger than {@link TYPING_QUIET_MS} ms or a composition is open.</li>
 * </ul>
 *
 * <p>No message carries a field's value, only the control's name, the caret and numbers. Time is the page's timers
 * (`setTimeout`), never `Date`: a test moves them.</p>
 */

const BOXES = `
  // ---- A name for a control, the boxes a person types in, and where the caret is (typingScript.ts) ----
  const TEXT_TYPES = ['', 'text', 'search', 'password', 'number', 'email', 'url', 'tel'];
  // A number or an email field has no caret to read: Chromium throws from setSelectionRange there and answers null to selectionStart.
  const CARET_TYPES = ['', 'text', 'search', 'password', 'url', 'tel'];
  const TEXT_CONTROLS = 'textarea, input';
  const isTyped = (el) => !!el && (el.tagName === 'TEXTAREA' || (el.tagName === 'INPUT' && TEXT_TYPES.indexOf(el.type || '') >= 0));
  const hasCaret = (el) => !!el && (el.tagName === 'TEXTAREA' || (el.tagName === 'INPUT' && CARET_TYPES.indexOf(el.type || '') >= 0));
  const closestOf = (el, selector) => (typeof el.closest === 'function' ? el.closest(selector) : null);
  // A preset: the row it is in, the list it belongs to and its field. A row with no id has no name.
  const presetKey = (el) => {
    const row = closestOf(el, '[data-chp-id]');
    return row && row.dataset.chpId ? 'chatPresets|' + row.dataset.chpId + '|' + (el.dataset.chpList || '') + '|' + (el.dataset.chpField || 'main') : '';
  };
  // A role's box: the role, the prompt in it when it is one, and the field.
  const roleKey = (el) => {
    const role = closestOf(el, '[data-id]');
    const prompt = closestOf(el, '[data-role-prompt]');
    return role && role.dataset.id ? 'roles|' + role.dataset.id + '|' + (prompt ? prompt.dataset.rolePrompt : '') + '|' + el.dataset.field : '';
  };
  // The ONE identity of a control, for the report and for the restore.
  const focusKey = (el) => {
    const d = el.dataset || {};
    if (d.setting !== undefined) { return idOf(el); }
    if (d.searchFor !== undefined) { return 'search|' + d.searchFor; }
    if (d.chpField !== undefined || d.chpMain !== undefined) { return presetKey(el); }
    if (d.field !== undefined) { return roleKey(el); }
    return el.id ? 'ctl|' + el.id + '||' : '';
  };
  // Where the caret is, and a text area's scroll: the caret of a number field is never read.
  const placeOf = (el) => {
    if (!hasCaret(el)) { return { start: 0, end: 0 }; }
    const place = { start: typeof el.selectionStart === 'number' ? el.selectionStart : 0, end: typeof el.selectionEnd === 'number' ? el.selectionEnd : 0 };
    if (typeof el.selectionDirection === 'string') { place.direction = el.selectionDirection; }
    if (el.tagName === 'TEXTAREA' && typeof el.scrollTop === 'number' && el.scrollTop > 0) { place.scroll = Math.round(el.scrollTop); }
    return place;
  };
  const sendFocus = (el, editing) => vscode.postMessage(Object.assign({ type: 'focus', id: focusKey(el), editing: editing }, placeOf(el)));
`;

const REPORT = `
  // ---- Say when somebody types ----
  const TYPING_QUIET_MS = ${TYPING_QUIET_MS};
  const TYPING_REPORT_MS = ${TYPING_REPORT_MS};
  // A key pressed within the quiet time, or a composition still open, is somebody typing. Held by a timer, never by the clock.
  let quietTimer = 0;
  let composing = false;
  let reportShut = false;
  let owed = null;
  const typingBusy = () => composing || quietTimer !== 0;
  const sendTyping = (el) => vscode.postMessage(Object.assign({ type: 'typing', id: focusKey(el) }, placeOf(el)));
  // At once for the first key after a pause; a key inside the window is owed one report when it closes.
  const reportTyping = (el) => {
    if (reportShut) { owed = el; return; }
    reportShut = true;
    sendTyping(el);
    setTimeout(() => {
      reportShut = false;
      const again = owed;
      owed = null;
      if (again !== null) { reportTyping(again); }
    }, TYPING_REPORT_MS);
  };
  const noteKey = (el) => {
    if (quietTimer !== 0) { clearTimeout(quietTimer); }
    quietTimer = setTimeout(() => { quietTimer = 0; }, TYPING_QUIET_MS);
    reportTyping(el);
  };
  document.addEventListener('input', (event) => { if (isTyped(event.target)) { noteKey(event.target); } });
  document.addEventListener('compositionstart', (event) => { if (isTyped(event.target)) { composing = true; reportTyping(event.target); } });
  document.addEventListener('compositionend', (event) => { if (isTyped(event.target)) { composing = false; noteKey(event.target); } });
`;

const FOCUS = `
  // ---- Focus in and out of the boxes nothing else wires: presets, roles and every other text box ----
  // A setting and a search box report focus on their own listeners; the rest are heard here, once, at the document. A list of its own (a filter) too: a repaint
  // under it would close it while it is open.
  const wired = (el) => !!el.dataset && (el.dataset.setting !== undefined || el.dataset.searchFor !== undefined);
  const roleOwned = (el) => !!el.dataset && el.dataset.field !== undefined && !!closestOf(el, '[data-id]');
  const tracked = (el) => !!el && !!el.dataset && !wired(el) && (isTyped(el) || roleOwned(el) || el.dataset.chpField !== undefined || el.dataset.chpMain !== undefined || el.tagName === 'SELECT');
  document.addEventListener('focusin', (event) => { if (tracked(event.target)) { sendFocus(event.target, true); } });
  document.addEventListener('focusout', (event) => {
    const next = event.relatedTarget;
    // The report owed to the box being left is dropped: the focus report says where the person is now, and a late typing report would name the old box.
    if (owed === event.target) { owed = null; }
    // Moving from one control to the next is not a moment to rebuild the page: the next one's focus says where the caret is.
    if (tracked(event.target) && !(next && (tracked(next) || wired(next)))) { sendFocus(event.target, false); }
  });
`;

const ANSWER = `
  // ---- The last word before a repaint ----
  // What a typed box has not saved is saved first: a text box in a setting saves when it is left, a text area after a pause.
  const flushTyped = () => {
    flush();
    for (const el of document.querySelectorAll('[data-setting]')) {
      if (isTyped(el) && String(real.get(el)) !== el.value) { save(el); }
    }
  };
  window.addEventListener('message', (event) => {
    const said = event.data;
    if (said && said.type === 'mayRepaint') {
      flushTyped();
      vscode.postMessage({ type: 'repaintAnswer', n: said.n, busy: typingBusy() });
    }
  });
`;

/** The page's naming, typing report, focus report and answer: a fragment of the shared script, after the settings' own wiring it uses (`save`, `flush`, `real`). */
export function typingScript(): string {
  return `${BOXES}${REPORT}${FOCUS}${ANSWER}`;
}

/**
 * Puts the caret back where the host says it was — the boxes of the page as drawn, found by their one name.
 *
 * @param literal the host's {@link focusLiteral} or `null`: a script literal, never the markup
 */
export function focusRestoreScript(literal: string): string {
  return `
  // A repaint that could not be withheld any longer lands under a focused control. The host names it, and the caret comes
  // back to where it was — the selection, its direction and the box's scroll, for a box that has them.
  const focusOn = ${literal};
  const restoreFocus = (spot) => {
    const boxes = searchBoxes.concat(Array.prototype.slice.call(document.querySelectorAll('[data-setting]')),
      Array.prototype.slice.call(document.querySelectorAll(TEXT_CONTROLS)));
    const back = boxes.find((el) => focusKey(el) === spot.id);
    if (back === undefined) { return; }
    back.focus();
    if (hasCaret(back) && typeof back.setSelectionRange === 'function') {
      // Clamped: the value the page was rebuilt with can be shorter than the one the caret was measured in.
      const end = Math.min(spot.end, back.value.length);
      back.setSelectionRange(Math.min(spot.start, end), end, spot.direction || 'none');
    }
    if (back.tagName === 'TEXTAREA' && typeof spot.scroll === 'number') { back.scrollTop = spot.scroll; }
  };
  if (focusOn !== null) { restoreFocus(focusOn); }
`;
}
