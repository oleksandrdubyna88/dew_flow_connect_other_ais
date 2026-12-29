import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { KeyRow } from '../bugsAdminApi';
import { Users, View, usersPageHtml } from '../bugsKeysPage';
import { type BusySnapshot, IDLE } from '../busySnapshot';
import { PLAIN_TEXT } from '../textControls';
import { busyBarOf, type Control as PageControl, PageClock } from './panelPageHarness';

/**
 * The Users tab, RUN — because a list with a Revoke button is exactly where wiring goes wrong.
 *
 * <p>`.agents/PROJECT.md` refuses a new behavioural assertion over page source text, and this is
 * the page that earns the rule rather than merely obeying it: the defect that matters here is a
 * revoke wired to the neighbouring row, and every regex anybody could write about the markup passes
 * while that is true. So the shipped script is executed and what it POSTS is what is asserted.</p>
 *
 * <p>The plan round named the assertions this file must make — two distinct keys, each row's own
 * control clicked, the confirmation naming THAT row — because "the page is run by its test" can
 * otherwise mean a test that executes the script and asserts nothing anybody would notice.</p>
 */

const key = (id: string, note: string, extra: Partial<KeyRow> = {}): KeyRow => ({
  id,
  note,
  createdUtc: '2026-09-17T10:00:00.0000000Z',
  lastSeenMonth: '2026-09',
  sent: 3,
  waiting: 1,
  ...extra,
});

interface Posted {
  readonly type: string;
  readonly id?: string;
}

/** A control the script finds by id, or a revoke button it finds by `data-revoke`. */
class Control {
  disabled = false;

  constructor(readonly id: string, private readonly revokes = '') {}

  getAttribute(name: string): string | null {
    return name === 'data-revoke' && this.revokes.length > 0 ? this.revokes : null;
  }

  closest(selector: string): Control | null {
    return selector === '[data-revoke]' && this.revokes.length > 0 ? this : null;
  }
}

/** The page's own script, cut out of the page it ships in. */
function pageScript(html: string): string {
  const open = html.lastIndexOf('<script');
  const start = html.indexOf('>', open) + 1;
  const end = html.indexOf('</script>', start);
  assert.ok(open >= 0 && end > start, 'the page has no script to run');

  return html.slice(start, end);
}

interface Page {
  readonly html: string;
  readonly posted: readonly Posted[];
  /** The busy bar, or null when the page drew none. */
  readonly bar: PageControl | null;
  /** A message from the host, as the page's own listeners receive it. */
  deliver(message: unknown): void;
  /** One per row the page ACTUALLY rendered a revoke button for, in order. */
  readonly revokeButtons: readonly Control[];
  control(id: string): Control;
  click(what: Control): void;
}

/**
 * Run the page.
 *
 * <p>The revoke buttons are built from the ids the page RENDERED, read out of its own markup — not
 * from the fixture. A shim handed the fixture's ids would pass with no button on the page at all,
 * and would pass just as well if every button carried the first row's id, which is the defect.</p>
 */
function run(users: Users, clock?: PageClock, painted: BusySnapshot = IDLE): Page {
  const html = usersPageHtml(users, 'test-nonce', PLAIN_TEXT, painted);
  const bar = busyBarOf(html);
  const heard: ((event: { data: unknown }) => void)[] = [];
  const revokeButtons = [...html.matchAll(/data-revoke="([^"]+)"/gu)]
    .map((m) => new Control('', m[1]!));
  const controls = new Map<string, Control>();
  const posted: Posted[] = [];
  let onClick: ((event: { target: unknown }) => void) | undefined;

  const document = {
    addEventListener: (kind: string, handler: (event: { target: unknown }) => void) => {
      if (kind === 'click') {
        onClick = handler;
      }
    },
    querySelectorAll: (): readonly Control[] => [],
    getElementById: (id: string): Control | PageControl | null | undefined => (id === 'busy-bar' ? bar : controls.get(id)),
  };

  // The host's pushes arrive on window: the busy mark's `settled` and `busy` are delivered by a test; the text controls'
  // are the page census's job (everyPageHasBothTextControls), and no test here sends one.
  const window = {
    addEventListener: (kind: string, listener: (event: { data: unknown }) => void): void => {
      if (kind === 'message') {
        heard.push(listener);
      }
    },
  };
  // The page's timers run on the test's clock when one is given, and on the real ones otherwise.
  const body = new Function('acquireVsCodeApi', 'document', 'window', 'setTimeout', 'clearTimeout', pageScript(html));
  body(() => ({ postMessage: (m: Posted) => posted.push(m) }), document, window,
    clock?.setTimeout ?? setTimeout, clock?.clearTimeout ?? clearTimeout);

  assert.ok(onClick !== undefined, 'the page never attached a click listener');

  return {
    html,
    posted,
    bar,
    deliver: (message: unknown) => { heard.forEach((one) => { one({ data: message }); }); },
    revokeButtons,
    control: (id: string) => {
      assert.ok(html.includes(`id="${id}"`), `the page rendered no control with id ${id}`);
      const made = controls.get(id) ?? new Control(id);
      controls.set(id, made);

      return made;
    },
    click: (what: Control) => onClick!({ target: what }),
  };
}

const listing = (rows: readonly KeyRow[], over: Partial<Extract<View, { kind: 'keys' }>> = {}): Users => ({
  view: {
    kind: 'keys',
    rows,
    total: rows.length,
    hasNext: false,
    hasBack: false,
    said: '',
    pagedPastTheEnd: false,
    ...over,
  },
});

/**
 * THE assertion this file exists for: each row's control revokes ITS OWN row.
 *
 * <p>Two keys, because one cannot tell a button wired to its own row from a button wired to the
 * first. Both are clicked and both are checked, because a page that always posts the LAST id passes
 * a test that only clicks the last one.</p>
 */
test('each row revokes the key in that row, not its neighbour', () => {
  const page = run(listing([key('aaaa1111', 'alice'), key('bbbb2222', 'bob')]));

  assert.equal(page.revokeButtons.length, 2, 'a row with no control cannot be revoked');

  page.click(page.revokeButtons[0]!);
  page.click(page.revokeButtons[1]!);

  assert.deepEqual(
    page.posted.filter((m) => m.type === 'revoke').map((m) => m.id),
    ['aaaa1111', 'bbbb2222'],
    'each button must carry the id of the row it sits in',
  );
});

/**
 * A pending issuance offers BOTH ways out, and says what discarding does.
 *
 * <p>The copy-before-dismiss promise cannot be kept by a modal — a webview cannot veto its own
 * disposal — so the key is held in `SecretStorage` and this block is what a person meets on the
 * next open. Discard REVOKES; a discard that merely forgot would leave a live key nobody holds,
 * which is the defect the whole rule was written against.</p>
 */
test('a key that was never copied offers copy and discard, and says discard revokes', () => {
  const page = run({
    view: {
      kind: 'keys', rows: [], total: 0, hasNext: false, hasBack: false, said: '', pagedPastTheEnd: false,
    },
    pending: {
      id: 'aaaa1111',
      key: 'the-key-itself',
      note: 'a workshop',
      createdUtc: '2026-09-17T10:00:00.0000000Z',
      server: 'https://bugs.example',
    },
  });

  page.click(page.control('copy'));
  page.click(page.control('discard'));

  assert.deepEqual(page.posted.map((m) => m.type), ['ready', 'copy', 'discard']);
  assert.match(page.html, /revokes it on the server/u, 'discarding must say that it revokes');
  assert.ok(page.html.includes('the-key-itself'), 'the key it is offering must be the one it holds');
});

/** A note is somebody else's text and reaches the page as markup otherwise. */
test('a note that is markup is escaped', () => {
  const page = run(listing([key('aaaa1111', '<img src=x onerror=alert(1)>')]));

  assert.ok(!page.html.includes('<img src=x'), 'a note must never reach the page as an element');
  assert.match(page.html, /&lt;img src=x/u);
});

/** An orphaned attempt cannot show the key, so it says what IS knowable. */
test('an issuance nobody heard the answer to points at the newest row', () => {
  const page = run({
    view: { kind: 'keys', rows: [], total: 0, hasNext: false, hasBack: false, said: '', pagedPastTheEnd: false },
    orphaned: { server: 'https://bugs.example', note: 'the tuesday workshop' },
  });

  assert.match(page.html, /may have been issued/u);
  assert.match(page.html, /NEWEST row/u);
  // Asserted INSIDE the orphan block and in its sentence, rather than as a substring of the whole
  // page: `html.includes('https://…')` is the shape of an incomplete URL check, and CodeQL's
  // js/incomplete-url-substring-sanitization read this test as one. It was never sanitising
  // anything — but a test that makes a scanner cry wolf on every run costs more than it is worth,
  // and pinning the sentence is a stronger assertion anyway.
  assert.match(page.html, /The request was sent to\s+https:\/\/bugs\.example for "the tuesday workshop"/u,
    'and which server it was asked of');

  page.click(page.control('dismiss'));
  assert.deepEqual(page.posted.map((m) => m.type), ['ready', 'dismiss']);
});

// ---- The busy mark (research/PLAN_busy_marks_on_every_webview.md, E2) ----
// Every action on this tab ends in a network round trip to the bugs server. `Turns` disables the buttons at once, which
// says "wait"; the bar says "working", once the trip outlasts half a second.
