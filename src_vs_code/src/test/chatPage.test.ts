import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ChatProvider } from '../chatModels';
import { ChatPageState, NO_MARKS, chatMessagesHtml, chatPageHtml, chatPickerHtml } from '../chatPage';
import { ChatModelChoice } from '../chatContracts';
import { chatCommandOf } from '../chatMessages';

/**
 * The page, as a string.
 *
 * <p>Every value it renders comes from somewhere untrusted — the passage is another AI's answer, the
 * model captions come from a Team server's catalog, and the title is a tab somebody named. So the
 * escaping is not a nicety here: it is the only thing between a webview and text that was written to
 * be executed somewhere else.</p>
 */

const MODELS: readonly ChatModelChoice[] = [
  { id: 'antigravity', label: 'Gemini 3.8 Flash', caption: 'local · keeps the conversation' },
  { id: 'remsoftdev-codex', label: 'GPT-5.6 (team)', caption: 'remote · no memory, the transcript is re-sent' },
];

function state(over: Partial<ChatPageState> = {}): ChatPageState {
  return {
    id: 'conversation-1',
    title: 'привет',
    promptId: '',
    passage: 'The reviewers are read-only.',
    messages: [],
    models: MODELS,
    providers: [],
    reask: '',
    canRetry: false,
    attached: '',
    spend: '',
    promptPresets: [],
    modelPresets: [],
    providerId: 'antigravity',
    chosenModelId: 'antigravity',
    fromSession: true,
    asked: [],
    carryFrom: 0,
    modelId: 'antigravity',
    running: false,
    capped: false,
    turn: 0,
    waiting: [],
    failure: '',
    draft: '',
    marks: NO_MARKS,
    uiScale: 0,
    access: 'text',
    agentOffered: false,
    textTone: 0,
    ...over,
  };
}

test('a passage that is markup is escaped, not rendered', () => {
  const html = chatPageHtml(state({ passage: '<img src=x onerror=alert(1)>' }), 'n0nce');

  assert.ok(!html.includes('<img src=x'), 'the passage reached the page as markup');
  assert.ok(html.includes('&lt;img src=x'), 'the passage was not escaped');
});

/**
 * The page's script, RUN.
 *
 * <p>Every test above reads the page as a string, which is the right shape for markup and escaping
 * and the wrong one for a lock, a focus or a scroll — those are behaviour, and a string match on
 * behaviour asserts that a line was written rather than that it works.</p>
 *
 * <p>`bundledPage.test.ts` already RUNS the shipped script — bundled and minified, which is the only
 * place a minifier-renamed binding shows up — but against a stub that answers every id and records
 * nothing. This harness is the other half: the script from source, elements only where the page
 * renders one, listeners captured by name, and host messages delivered through the same `window`
 * listener the webview uses. Neither replaces the other and both are cheap.</p>
 *
 * <p>Modelled on `runPage()` in `theLogLosesItsFirstPush.test.ts`. The fakes record what the page
 * did — listeners by event name, focus calls, the three scroll numbers — and `deliver` pushes a
 * host message through the same `window` listener the webview would.</p>
 */
interface Fake {
  innerHTML: string;
  /** A region learning the elements a push just wrote into it. */
  reparse?: ((markup: string) => void) | undefined;
  /** Called when the page writes innerHTML — an insertion, which is what makes the region taller. */
  onWrite?: (value: string) => void;
  textContent: string;
  hidden: boolean;
  value: string;
  disabled: boolean;
  focused: number;
  /** The element's `data-*` attributes, as the page wrote them. */
  dataset: Record<string, string>;
  scrollTop: number;
  clientHeight: number;
  scrollHeight: number;
  style: Record<string, string>;
  listeners: Record<string, Array<(event: unknown) => void>>;
  addEventListener(type: string, fn: (event: unknown) => void): void;
  focus(): void;
  /** What the page has actually set, because a no-op setter makes an aria assertion meaningless. */
  attributes: Record<string, string>;
  getAttribute(name: string): string | null;
  setAttribute(name: string, value: string): void;
  removeAttribute(name: string): void;
  querySelectorAll(): never[];
}

/** A style bag the page writes into. Its own function so no fixture needs an `as` cast. */
function emptyStyle(): Record<string, string> {
  return {};
}

function fake(): Fake {
  let written = '';

  return {
    get innerHTML() { return written; },
    set innerHTML(value: string) {
      written = value;
      // What a push writes into a region IS new elements — the page looks them up by id and reads
      // their attributes, so the registry has to learn them or every such read comes back stale.
      this.reparse?.(value);
      this.onWrite?.(value);
    },
    textContent: '', hidden: false, value: '', disabled: false, focused: 0, dataset: {}, attributes: {},
    scrollTop: 0, clientHeight: 0, scrollHeight: 0, style: emptyStyle(), listeners: {},
    addEventListener(type, fn) { (this.listeners[type] ??= []).push(fn); },
    reparse: undefined,
    focus() { this.focused += 1; },
    getAttribute(name: string) { return this.attributes[name] ?? null; },
    setAttribute(name: string, value: string) { this.attributes[name] = value; },
    removeAttribute(name: string) { delete this.attributes[name]; },
    querySelectorAll: () => [],
  };
}

interface RunningPage {
  seen: Record<string, Fake>;
  posted: Array<Record<string, unknown>>;
  fire(id: string, type: string, event?: Record<string, unknown>): void;
  deliver(message: Record<string, unknown>): void;
  frames(): void;
  /** Put the reader at the bottom of a page tall enough to have one, and make writes grow it. */
  scrolledToBottom(): Fake;
  /** Put the reader a screen above the bottom, same page. */
  scrolledUp(): Fake;
  /** Resolve `document.fonts.ready`. Await it: what it queued runs on the microtask queue. */
  fontsSettle(): Promise<void>;
  /** The composer's height changed — what a growing or shrinking box does to the footer. */
  composerResized(): void;
  /** Put the keyboard on an element, as a person tabbing to it would. */
  focusOn(id: string): void;
  /** Every copy control the page has actually rendered, read out of the markup it wrote. */
  copyControls(): Fake[];
  /** An attribute the page's script wrote onto `<body>` — how its right-click context is read back. */
  bodyAttribute(name: string): string;
  /** Run what the page asked to happen later — the second a copy acknowledgement lasts.
   *  `count` runs only the oldest N, so one press's timer can fire while another's is still pending. */
  secondPasses(count?: number): void;
}

/**
 * An element whose content growing makes the SCROLLING REGION taller, which is what an arriving
 * answer does. Without this the before/after ordering the gate flagged as blocking is invisible: a
 * test whose scrollHeight never moves passes whichever side of the write the snapshot is taken.
 */
function growsTheRegion(region: Fake, by: number): (value: string) => void {
  return (value: string) => {
    if (value.length > 0) {
      region.scrollHeight += by;
    }
  };
}

interface RunOptions extends Partial<ChatPageState> {
  /** Model an older engine: the same hosts that lack `field-sizing` are the case this guards. */
  readonly withoutResizeObserver?: boolean;
}

function runChatPage(over: RunOptions = {}): RunningPage {
  const { withoutResizeObserver, ...state_ } = over;
  const html = chatPageHtml(state(state_), 'n0nce');
  const body = html.split('<script nonce="n0nce">')[1].split('</script>')[0];
  // THE DOCUMENT, NOT ITS SOURCE. The page embeds its own regions into the script as JSON, so a
  // search over the whole file finds every control TWICE — once as an element and once as a string
  // the script will write later. Only what a browser would have parsed into the DOM counts.
  //
  // Cut on the two exact delimiters the line above already splits on, never with a regex over
  // `<script …>`: that shape IS a broken sanitiser (it misses `<SCRIPT>`, and a `</script` inside a
  // string leaves the rest behind), CodeQL says so, and the next reader would reasonably take it for
  // one. The page has exactly one script, which is asserted rather than assumed.
  const opens = html.indexOf('<script nonce="n0nce">');
  const closes = html.indexOf('</script>', opens);
  assert.ok(opens >= 0 && closes > opens, 'the page ships no script to separate from its markup');
  assert.equal(
    html.indexOf('<script', closes), -1,
    'the page has grown a second script, so the markup below is no longer the whole of it',
  );
  const drawn = html.slice(0, opens) + html.slice(closes + '</script>'.length);
  const seen: Record<string, Fake> = {};
  const posted: Array<Record<string, unknown>> = [];
  const pending: Array<() => void> = [];
  const onWindow: Record<string, Array<(event: unknown) => void>> = {};
  // Only the ids the page actually RENDERS answer, and each starts in the state the markup gives it.
  // A registry that fabricates an element for any id asked of it lets a test pass against a page
  // that has nothing to click — the listener is attached to a fake, the behaviour is asserted on a
  // fake, and the shipped webview is inert. (The gate raised this looking ahead to story 3's jump
  // control.) The `disabled` attribute is read across for the same reason: a page rendered locked
  // whose fakes start unlocked is a page the tests cannot see the lock on.
  const taggedIn = (markup: string): Map<string, string> => new Map(
    [...markup.matchAll(/<[a-z]+[^>]*\bid="([^"]+)"[^>]*>/g)].map((match) => [match[1] ?? '', match[0] ?? '']),
  );
  const seed = (element: Fake, tag: string): void => {
    element.disabled = / disabled(?=[ >])/.test(tag);
    element.hidden = / hidden(?=[ >])/.test(tag);
    element.dataset = {};
    for (const attribute of tag.matchAll(/ data-([a-z-]+)="([^"]*)"/g)) {
      element.dataset[attribute[1] ?? ''] = attribute[2] ?? '';
    }
  };
  // WHAT A TEXTAREA HOLDS, not only its attributes. The composer is rendered with the draft already
  // in it, and a fake that starts empty cannot see anything the page does with that text — which is
  // exactly the defect these tests exist for: the box's own text is drawn transparent, so a page
  // that never paints its backdrop renders a composer that LOOKS empty while holding a whole turn.
  const written = (markup: string): Map<string, string> => new Map(
    [...markup.matchAll(/<textarea[^>]*\bid="([^"]+)"[^>]*>([\s\S]*?)<\/textarea>/g)]
      .map((match) => [match[1] ?? '', (match[2] ?? '')
        .replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&amp;/g, '&')]),
  );
  const drafts = written(html);
  const rendered = taggedIn(html);
  const reparse = (markup: string): void => {
    for (const [id, tag] of taggedIn(markup)) {
      rendered.set(id, tag);
      if (seen[id] !== undefined) {
        seed(seen[id], tag);
      }
    }
  };
  // The page corrects its opening scroll once the fonts have settled. A test that cannot say WHEN
  // that happens cannot show what a reader who moved in the meantime experiences.
  let settleFonts = () => { /* replaced by the promise below */ };
  const fontsReady = new Promise<void>((resolve) => { settleFonts = () => { resolve(); }; });
  let focused: Fake | undefined;
  // THE CONTROLS INSIDE A REGION, which have no id and so cannot come through `getElementById`.
  // Derived from the markup the page has actually written, read lazily off the region's own
  // innerHTML — so a state push that rebuilds #messages yields FRESH elements carrying only the
  // attributes in the new markup, which is what assigning innerHTML really does. Memoised per
  // markup, and the memo is dropped the moment the markup changes.
  //
  // Selectors are served BY NAME, from a table. Teaching it a pattern language was the tempting
  // shape and the wrong one: a grammar answers something for a selector it half understands, and
  // "something" here means a test binding to the wrong element. A name it has not been taught throws.
  const SERVED: Record<string, { readonly region: boolean; readonly holds: (tag: string) => boolean }> = {
    // Inside #messages, which a push replaces wholesale.
    '.copy': { region: true, holds: (tag) => /class="[^"]*\bcopy\b[^"]*"/.test(tag) },
    // Page chrome, rendered once. Before this table both answered [], so neither stepper's wiring had
    // ever been exercised by anything — found the moment the harness refused rather than shrugged,
    // which is the whole argument for refusing.
    'button[data-zoom]': { region: false, holds: (tag) => / data-zoom="/.test(tag) },
    'button[data-tone]': { region: false, holds: (tag) => / data-tone="/.test(tag) },
  };
  const lastMarkup: Record<string, string> = {};
  const found: Record<string, Map<string, Fake>> = {};
  const serve = (selector: string): Fake[] => {
    const rule = SERVED[selector];
    if (rule === undefined) {
      throw new Error(
        `the page asked document.querySelectorAll(${JSON.stringify(selector)}), which this harness does not `
        + 'model — answering [] would let a test pass while the page found nothing. Teach the harness that selector.',
      );
    }
    const region = seen['messages'];
    const markup = rule.region && region !== undefined && region.innerHTML.length > 0 ? region.innerHTML : drawn;
    const memo = (found[selector] ??= new Map());
    if (lastMarkup[selector] !== markup) {
      memo.clear();
      lastMarkup[selector] = markup;
    }

    return [...markup.matchAll(/<button[^>]*>/g)]
      .map((match) => match[0] ?? '')
      .filter(rule.holds)
      .map((tag) => {
        let one = memo.get(tag);
        if (one === undefined) {
          one = fake();
          seed(one, tag);
          memo.set(tag, one);
        }

        return one;
      });
  };
  const copyControls = (): Fake[] => serve('.copy');
  // The body is an element too: the page writes its right-click context onto it (issue #314), and a
  // real DOM answers setAttribute there as anywhere else.
  const attributes: Record<string, string> = {};
  const bodyOf = {
    style: emptyStyle(),
    attributes,
    setAttribute(name: string, value: string) { attributes[name] = value; },
  };
  const document_ = {
    get activeElement() { return focused; },
    getElementById: (id: string) => {
      const tag = rendered.get(id);
      if (tag === undefined) {
        return null;
      }
      if (seen[id] === undefined) {
        seen[id] = fake();
        // Boolean attributes are read ACROSS from the markup. A fake that starts open where the page
        // renders it locked, or visible where the page renders it hidden, is a fake the tests cannot
        // see the initial state on — and both of those were caught by tests that then passed for the
        // wrong reason until this was here.
        seen[id].reparse = reparse;
        seed(seen[id], tag);
        seen[id].value = drafts.get(id) ?? '';
      }

      return seen[id];
    },
    // IT REFUSES WHAT IT CANNOT SERVE. This answered `[]` for every selector, which is the quietest
    // way a test can pass against a page that found nothing: the loop runs zero times, the assertion
    // "the mark did not land on the wrong control" is true because it landed on no control at all,
    // and the shipped webview never paints. An unmodelled selector is a loud failure here, the same
    // rule `cssRules.ts` follows by answering `undefined` rather than guessing a match.
    querySelectorAll: (selector: string) => serve(selector),
    addEventListener() { /* the page listens on window */ },
    body: bodyOf,
    fonts: { ready: fontsReady },
  };
  const window_ = {
    addEventListener(type: string, fn: (event: unknown) => void) { (onWindow[type] ??= []).push(fn); },
  };
  // Captured so a test can say "the composer changed height", which is the event story 4 reacts to.
  let observed: (() => void) | undefined;
  // What a browser gives the page for reading a pasted file. Node has none, and the page correctly
  // refuses without one — so a harness without it tests the refusal rather than the paste.
  class FakeFileReader {
    public result = '';
    public onload: (() => void) | undefined;
    readAsDataURL(): void {
      this.result = 'data:image/png;base64,iVBORw0KGgo=';
      this.onload?.();
    }
  }
  class FakeResizeObserver {
    constructor(callback: () => void) { observed = callback; }
    observe() { /* the page observes one element */ }
    disconnect() { /* nothing to release in a fake */ }
  }

  // COLLECTED, not run. A tick that clears itself after a second would otherwise make every test
  // that presses a copy control wait a real second, or race it. The test says when the second is up.
  const later: Array<() => void> = [];
  const held: Record<string, unknown> = {};
  new Function(
    'document', 'window', 'acquireVsCodeApi', 'requestAnimationFrame', 'ResizeObserver', 'FileReader', 'setTimeout',
    body,
  )(
    document_,
    window_,
    // `setState` as well as `postMessage`: the page tells VS Code which conversation it is the
    // moment it loads, so a fake without it is a fake the real page cannot run against.
    // `getState` as well: the page reads the stored object back before merging into it, and a fake
    // without it made the whole `fresh` path throw the first time a test delivered one — which is to
    // say that path had never been run.
    () => ({
      postMessage: (message: Record<string, unknown>) => posted.push(message),
      setState: () => undefined,
      getState: () => held,
    }),
    (fn: () => void) => { pending.push(fn); },
    withoutResizeObserver === true ? undefined : FakeResizeObserver,
    FakeFileReader,
    (fn: () => void): number => later.push(fn),
  );

  const region = () => {
    // The page's own opening scroll has already happened by the time a reader scrolls anywhere, so
    // run it out first. Leaving it queued would mean a test that positions a reader and then lets a
    // frame run is watching the page OPEN, not the page follow.
    for (const fn of pending.splice(0)) {
      fn();
    }
    const scroll = document_.getElementById('scroll');
    assert.ok(scroll, 'the page has no scrolling region');
    scroll.clientHeight = 500;
    scroll.scrollHeight = 2000;
    for (const id of ['messages', 'thinking', 'capped', 'failure']) {
      const written = document_.getElementById(id);
      if (written) {
        written.onWrite = growsTheRegion(scroll, 400);
      }
    }

    return scroll;
  };

  return {
    seen,
    posted,
    // Both fire the scroll event a real reader's movement fires. A test that placed somebody
    // silently would be testing a position nobody can reach: you get anywhere in a scrolling region
    // BY scrolling, and the page is entitled to learn where they are the same way.
    scrolledToBottom() {
      const scroll = region();
      scroll.scrollTop = 1500;
      this.fire('scroll', 'scroll');

      return scroll;
    },
    scrolledUp() {
      const scroll = region();
      scroll.scrollTop = 200;
      this.fire('scroll', 'scroll');

      return scroll;
    },
    focusOn(id) {
      const element = document_.getElementById(id);
      assert.ok(element, `the page renders no #${id} to focus`);
      focused = element;
    },
    copyControls: () => copyControls(),
    bodyAttribute: (name: string) => bodyOf.attributes[name] ?? '',
    secondPasses(count = Number.POSITIVE_INFINITY) {
      // The OLDEST first, and only as many as asked — because "the first press's timer fires while
      // the second press still has half its second left" is a real sequence, and draining every
      // pending timer at once cannot express it.
      const due = later.splice(0, Math.min(count, later.length));
      for (const fn of due) {
        fn();
      }
    },
    composerResized() {
      assert.ok(observed, 'the page is not watching the composer for a height change');
      observed();
    },
    fontsSettle() {
      settleFonts();
      // Awaited by the caller: the page registered its own `.then` first, so by the time this
      // resolves for us it has already run. A synchronous "drain" does not drain anything, and a
      // test written that way passes because the callback never ran at all.
      return fontsReady;
    },
    fire(id, type, event = {}) {
      assert.ok(seen[id], `the page never asked for #${id}, so nothing is listening on it`);
      for (const fn of seen[id]?.listeners[type] ?? []) {
        fn({ preventDefault() { /* the page calls this on Enter */ }, ...event });
      }
    },
    deliver(message) {
      for (const fn of onWindow['message'] ?? []) {
        fn({ data: message });
      }
    },
    frames() {
      for (const fn of pending.splice(0)) {
        fn();
      }
    },
  };
}

test('the Send button and Enter share one send, wired inside the nonced script', () => {
  const html = chatPageHtml(state(), 'n0nce');
  const script = html.split('<script nonce="n0nce">')[1].split('</script>')[0];
  const body = html.slice(html.indexOf('<body>'), html.indexOf('<script'));

  assert.strictEqual(script.split('function send()').length - 1, 1, 'there is more than one way to send');
  assert.match(html, /<button type="button" id="send"/, 'Send is not a plain button');
  // CSP is `script-src 'nonce-…'`, so an inline handler would be blocked and the button would be
  // dead. Every listener is attached in the nonced script.
  assert.doesNotMatch(body, / on[a-z]+="/, 'a control carries an inline handler the CSP will block');

  // Both paths reach that one send — with the turn between them finished, because a send now locks
  // the composer until the host says the turn is over. Firing them back to back would be asserting
  // the defect the gate found rather than the two callers.
  const page = runChatPage();
  page.seen['say'].value = 'what does this do';
  page.fire('send', 'click');
  page.deliver({ type: 'state', running: false, capped: false });
  page.seen['say'].value = 'and this';
  page.fire('say', 'keydown', { key: 'Enter', shiftKey: false });

  const sends = page.posted.filter((message) => message['command'] === 'send');
  assert.strictEqual(sends.length, 2, 'the button and Enter did not both send');
  assert.deepStrictEqual(sends.map((message) => message['text']), ['what does this do', 'and this']);
});

/** A stop control as the page sees one: a click on the region, with the control as its target. */
function pressStop(page: RunningPage, control: { dataset: { turn: string }; disabled: boolean }): void {
  page.fire('thinking', 'click', { target: { closest: () => control } });
}

test('pressing stop names its turn, and cannot name it twice', () => {
  // Delegated on the region, because the thinking line is replaced wholesale on every push and a
  // listener bound to the old button dies with it — the same reason the answers' links are.
  const page = runChatPage({ running: true, turn: 7 });
  const control = { dataset: { turn: '7' }, disabled: false };

  pressStop(page, control);
  pressStop(page, control);

  assert.deepStrictEqual(
    page.posted.filter((message) => message['command'] === 'stop'),
    [{ type: 'command', command: 'stop', turn: 7 }],
    'the second press sent a second stop, which by then could be the next turn',
  );
  assert.strictEqual(control.disabled, true, 'the control stayed pressable after being pressed');
});

test('a model label that is markup is escaped like everything else', () => {
  // It comes from a Team server's catalog, which is somebody else's text.
  const html = chatMessagesHtml([
    { role: 'model', text: 'x', model: { id: 'a', label: '<img src=x onerror=alert(1)>' } },
  ]);

  assert.doesNotMatch(html, /<img/i, 'a model label reached the page as markup');
  assert.match(html, /&lt;img/, 'the label was dropped rather than shown');
});

/* ------------------------------------------------------------------------------------------------
 * Entry 21: the picker was one flat list of configured ROWS, each labelled with the one model it
 * happened to be set to — so choosing a different model meant leaving the tab and reconfiguring a
 * reviewer. Two steps: the provider, then its models.
 * ---------------------------------------------------------------------------------------------- */

const PROVIDERS: readonly ChatProvider[] = [
  {
    id: 'antigravity',
    vendor: 'antigravity',
    label: 'antigravity · gemini-3.8-flash',
    caption: 'local · antigravity · keeps the conversation',
    models: [{ id: 'gemini-3.8-flash', label: 'Gemini 3.8 Flash' }, { id: 'gemini-3.8-pro', label: 'Gemini 3.8 Pro' }],
  },
  {
    id: 'remsoftdev-codex',
    vendor: 'remote',
    label: 'remsoftdev-codex · gpt-5.6',
    caption: 'team server · no memory',
    models: [{ id: 'gpt-5.6', label: 'GPT-5.6' }],
  },
];

test('a provider label that is markup is escaped', () => {
  const html = chatPickerHtml(
    {
      providers: [{ id: 'x', vendor: 'antigravity', label: '<img src=x onerror=alert(1)>', caption: '<b>c</b>', models: [{ id: 'm', label: '<i>m</i>' }] }],
      refused: [],
    },
    'x',
    'm',
  );

  assert.doesNotMatch(html, /<img|<b>|<i>/, 'a catalog label reached the page as markup');
});

/* ------------------------------------------------------------------------------------------------
 * Entries 12 and 21b: two rows of buttons above the composer — the prompts a person saved, and the
 * models they saved. TWO rows and not one merged list, decided 2026-09-09: they are two kinds of
 * decision, what shall be ASKED and what shall ANSWER, and one button that sets both silently is a
 * button whose effect cannot be predicted from its name.
 * ---------------------------------------------------------------------------------------------- */

/**
 * THE SEAM, asserted in one place — what the page posts is what the host accepts.
 *
 * <p>Reported 2026-09-11 as "I press the model button and the dropdown below stays gemini". The
 * button was one half of it; the other half is that the PICKER had been dead since the two-step
 * choice shipped. The page posts `{command: 'pick', provider, model}` and `chatCommandOf` read
 * `message.id`, which the page has not sent since — so every model switch in an open tab resolved to
 * `ignore` and nothing happened.</p>
 *
 * <p><b>Both suites were green about opposite wire formats</b>, which is the exact failure
 * the "contract across the seam" plan was written for after 0.31.1 shipped a sign-in nobody could use:
 * `chatPage.test.ts` asserted the page posts the pair, `chatMessages.test.ts` asserted the parser
 * takes an id, and neither ever met the other. This test is where they meet.</p>
 */
test('every message the picker posts is one the host understands', () => {
  const page = runChatPage({ providers: [...PROVIDERS], providerId: 'antigravity', modelId: 'gemini-3.8-flash' });

  page.seen['provider'].value = 'remsoftdev-codex';
  page.fire('provider', 'change');
  page.seen['model'].value = 'gpt-5.6';
  page.fire('model', 'change');

  const picks = page.posted.filter((message) => message['command'] === 'pick');
  assert.ok(picks.length > 0, 'the picker posted nothing at all');
  for (const posted of picks) {
    assert.notStrictEqual(chatCommandOf(posted).kind, 'ignore',
      `the host ignores what the page posts: ${JSON.stringify(posted)}`);
  }
});

test('a session file full of markup cannot break out of the page either', () => {
  // The same guarantee as the message above, by a different route: what the host reads off disk
  // arrives as a script LITERAL rather than as markup, and jsonForScript encodes its angle brackets.
  const closing = '</' + 'script>';
  const html = chatPageHtml(state({ fromSession: true, asked: [closing + '<img src=x onerror=alert(1)>'] }), 'n0nce');

  assert.strictEqual(html.split('<script').length - 1, 1, 'a session file opened a second script element');
});

// ---------------------------------------------------------------------------------------------
// Issue #346: the failure box and its Try again ran into each other, and a long failure left the box.
// ---------------------------------------------------------------------------------------------
