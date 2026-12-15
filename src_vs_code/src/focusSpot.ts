import { jsonForScript } from './webviewHtml';

/**
 * Where the caret was in the control a person was typing in, as the page reported it: the control's name, the selection and — only
 * where the page had them — the selection's direction and a text area's scroll.
 */
export interface PanelFocus {
  readonly id: string;
  readonly start: number;
  readonly end: number;
  /** `forward`, `backward` or `none` — a DOM's `selectionDirection`; absent for a control that has none. */
  readonly direction?: string | undefined;
  /** A text area's `scrollTop` when it was left; absent when it had not been scrolled. */
  readonly scroll?: number | undefined;
}

/**
 * Where a page put the caret, as a literal its own script can hold — moved out of `panelView.ts` with the focus restore
 * (`typingScript.ts`), which is the only reader.
 */

/**
 * `setting|vendor|role|caller`, each of them a name — and, on a split-order model picker only, a
 * fifth `|kind`. Nothing that could end a script or open a tag.
 *
 * <p>The fourth part arrived with the consultant rows, and it had to arrive HERE as well as in the
 * page's identity function: an id this pattern does not match is dropped whole rather than escaped, so a
 * forgotten segment does not fail loudly — it silently stops putting the caret back, in every
 * control on the panel. Eight tests said so within a second of the id gaining its fourth part. The
 * fifth (issue #117) was forgotten here exactly that way, and CodeRabbit found it on the PR.</p>
 *
 * <p>And a list's search box holds the caret under its select's identity behind a literal `search|`
 * (`selectSearch.ts`); a prompt picker's identity is `prompt|role|round|`, the same four parts. The
 * search box's caret was forgotten here the same way a third time, and its page test went red with
 * "the caret is back in the box" before this prefix existed (research/PLAN_model_search_and_busy_marks.md).</p>
 *
 * <p>The preset, role and command fields use the same four parts (`chatPresets|row|list|field`, `roles|role|prompt|field`,
 * `ctl|id||`): every list item is named by its stable id, never by its place in the list, so a removed or reordered row
 * never hands its caret to another.</p>
 */
export const FOCUS_ID = /^(search\|)?[A-Za-z0-9_.-]+\|[\p{L}\p{N}_. -]*\|[\p{L}\p{N}_. -]*\|[\p{L}\p{N}_. -]*(\|[A-Za-z0-9_.:-]+)?$/u;

const DIRECTIONS: readonly string[] = ['forward', 'backward', 'none'];

const whole = (value: number | undefined): number => (value !== undefined && Number.isFinite(value) ? Math.max(0, Math.trunc(value)) : 0);

/**
 * {@link PanelFocus} as a literal the page's own script can hold, or `null`.
 *
 * <p>Three layers, because this value is echoed back from a message the WEBVIEW sent and is written
 * into a `<script>`: the id must match {@link FOCUS_ID} or the whole thing is dropped rather than
 * escaped — no legitimate control id needs a quote — the caret is coerced to two ordered
 * non-negative integers (and the box's scroll to one), the direction must be one of the three a DOM names, and the serialiser is the repository's one
 * escaper for a script (`jsonForScript`), so that widening the pattern one day cannot reopen the hole. The code round asked for a serialiser instead of a whitelist; it
 * has both, because a whitelist alone is a guarantee that depends on nobody editing it.</p>
 */
export function focusLiteral(focus: PanelFocus | undefined): string {
  if (focus === undefined || !FOCUS_ID.test(focus.id)) {
    return 'null';
  }
  const start = whole(focus.start);
  const place = { id: focus.id, start, end: Math.max(start, whole(focus.end)), ...directionOf(focus), ...scrollOf(focus) };

  return jsonForScript(place);
}

/** The direction of the selection, when it is one of the three a DOM names. */
function directionOf(focus: PanelFocus): { readonly direction?: string } {
  return focus.direction !== undefined && DIRECTIONS.includes(focus.direction) ? { direction: focus.direction } : {};
}

/** The box's scroll, as one non-negative integer, when the page reported it. */
function scrollOf(focus: PanelFocus): { readonly scroll?: number } {
  return focus.scroll === undefined ? {} : { scroll: whole(focus.scroll) };
}
