import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { DROPPED, KEPT, UNDECIDED, reviewPageHtml } from '../bugzReviewPage';
import { ReviewPair } from '../reviewPair';
import { RealMethod, RealRead } from '../realMethodView';
import { RevisionState } from '../revisionActions';
import { Tab } from '../tabStrip';
import { readable, unescaped } from './readableHtml';
import { type BusySnapshot } from '../busySnapshot';
import { busyBarOf, type Control as PageControl, PageClock } from './panelPageHarness';
import { LEAVES_THE_MACHINE } from '../reviewComment';

const pair = (findingId: number, keep = UNDECIDED): ReviewPair => ({
  findingId,
  symbolName: `Method${findingId}`,
  language: 'CSharp',
  skeletonBefore: 'method_1() { }',
  skeletonAfter: 'method_1() { lock { } }',
  keep,
  severity: 'Major',
  category: 'Reliability',
  title: 'a race',
  repoPath: 'D:/repo',
  headSha: 'aaaa111',
  fixSha: 'bbbb222',
  file: 'src/Totals.cs',
  line: 5,
  why: 'it races',
  fix: 'hold the lock',
  comment: '',
  sentUtc: '',
  commentLost: '',
});

interface Posted {
  readonly type: string;
  readonly keep?: number;
  readonly ids?: number[];
  readonly id?: number;
  readonly open?: boolean;
  readonly delta?: number;
  /** The zoom and tone controls are SHARED, and they post a field this page never fills. */
  readonly field?: string;
  /** A `fetchReal` carries the generation the row asked with; the host echoes it back. */
  readonly generation?: string;
  /** A `realText` press says which way the view went. */
  readonly on?: boolean;
  /** A `comment` carries what was in the box. */
  readonly text?: string;
}

/**
 * A pair's comment box, built from the markup the page rendered: its words, and whether it may change.
 *
 * <p>It sits in the DETAIL row, which carries `data-detail` and not `data-row`, so it answers
 * nothing about a pair row or a toggle — pressing it must therefore reach no branch of the click
 * handler, which is what the story's page test proves by pressing it.</p>
 */
class CommentBox {
  value: string;

  readonly id = '';

  constructor(readonly key: string, readonly readOnly: boolean, value: string) {
    this.value = value;
  }

  getAttribute(name: string): string | null {
    return name === 'data-comment' ? this.key : null;
  }

  closest(selector: string): CommentBox | null {
    return selector === '[data-comment]' ? this : null;
  }
}

/** A comment's counter — what the page's script rewrites as a person types. */
class Counter {
  constructor(readonly key: string, public textContent: string, public className: string) {}
}

/**
 * The `<tr>` a pair's controls sit inside — which is what makes `closest` mean anything here.
 *
 * <p>A shim whose elements answer `closest` only about THEMSELVES cannot see the defect this page
 * is most likely to grow: a branch that matches the ROW rather than the control, so that ticking a
 * box also opens the code under it. That is the `roundsLog.ts` failure PROJECT.md records, and a
 * flat shim is green through it.</p>
 */
class Row {
  constructor(readonly key: string) {}

  /** A `<tr>` has no `id` attribute here, and neither do the controls in it. */
  readonly id = '';

  getAttribute(name: string): string | null {
    return name === 'data-row' ? this.key : null;
  }

  closest(selector: string): Row | null {
    return selector === '[data-row]' ? this : null;
  }
}

/** A checkbox the script can find, tick and read back. */
class Box {
  checked = false;

  /** No `id` attribute, like the real one — an `id` here would answer branches it must not. */
  readonly id = '';

  constructor(readonly key: string, private readonly row: Row) {}

  getAttribute(name: string): string | null {
    return name === 'data-pick' ? this.key : null;
  }

  closest(selector: string): Box | Row | null {
    return selector === '[data-pick]' ? this : this.row.closest(selector);
  }
}

/** A plain control — a button, the select-all box — found by id. */
class Control {
  disabled = false;
  textContent = '';
  checked = false;

  /** The attributes the page sets on a control — `aria-pressed` on the real-code toggle. */
  readonly attributes: Record<string, string> = {};

  constructor(readonly id: string) {}

  getAttribute(name: string): string | null {
    return this.attributes[name] ?? null;
  }

  setAttribute(name: string, value: string): void {
    this.attributes[name] = value;
  }

  closest(): null {
    return null;
  }
}

/**
 * One half of a row's code — the skeleton, or the real method — as the page rendered it.
 *
 * <p>Both halves are on the row and the toggle only flips `hidden`; a fetch fills the real one.
 * So a test can see, without reading markup, WHICH text a row is showing and whether a response
 * landed in it. Built from the rendered markup like every other element here, `hidden` and the
 * initial contents included.</p>
 */
class Half {
  hidden: boolean;
  innerHTML: string;

  constructor(readonly key: string, hidden: boolean, contents: string) {
    this.hidden = hidden;
    this.innerHTML = contents;
  }
}

/**
 * A filter strip, so the tabs in it have a real ancestor to be found through.
 *
 * <p>Same argument as {@link Row}: the handler reads which strip a press came from by walking UP
 * from the button, so a shim whose tabs answer only about themselves would be green through a page
 * that rendered both strips without saying which was which — and the host would then narrow by
 * whichever axis it guessed. A tab is built from the rendered markup with the wrapper it was
 * actually inside.</p>
 */
class Strip {
  constructor(readonly which: string) {}

  readonly id = '';

  getAttribute(name: string): string | null {
    return name === 'data-strip' ? this.which : null;
  }

  closest(selector: string): Strip | null {
    return selector === '[data-strip]' ? this : null;
  }
}

/** One tab. It has an `id`, like the real button, and a strip above it. */
class TabButton {
  /** Whether the page put the keyboard on this one. */
  focused = false;

  constructor(readonly id: string, readonly key: string, private readonly strip: Strip) {}

  focus(): void {
    this.focused = true;
  }

  getAttribute(name: string): string | null {
    return name === 'data-tab' ? this.key : null;
  }

  closest(selector: string): TabButton | Strip | null {
    return selector === '[data-tab]' ? this : this.strip.closest(selector);
  }
}

/**
 * A row's disclosure button, which the click handler finds with `closest` — because the press can
 * land on the chevron inside it and an `id` test would miss that entirely.
 */
class Toggle {
  private showing: boolean;

  /** No `id` attribute, like the real button. */
  readonly id = '';

  constructor(readonly key: string, open: boolean, private readonly row: Row) {
    this.showing = open;
  }

  get open(): boolean {
    return this.showing;
  }

  getAttribute(name: string): string | null {
    if (name === 'data-toggle') {
      return this.key;
    }

    return name === 'aria-expanded' ? String(this.showing) : null;
  }

  setAttribute(name: string, value: string): void {
    if (name === 'aria-expanded') {
      this.showing = value === 'true';
    }
  }

  closest(selector: string): Toggle | Row | null {
    return selector === '[data-toggle]' ? this : this.row.closest(selector);
  }
}

/**
 * The descriptive part of a summary line — the severity, the title, the state word.
 *
 * <p>It exists to be CLICKED, and what it answers `closest` with is decided by where the page put
 * it: inside the disclosure button, or merely inside the row beside it. That is the difference
 * between a whole summary line that opens the pair and one where only the method name does.</p>
 */
class Line {
  readonly id = '';

  constructor(readonly key: string, private readonly within: Toggle | Row) {}

  getAttribute(): string | null {
    return null;
  }

  closest(selector: string): Toggle | Row | null {
    return this.within.closest(selector);
  }
}

/**
 * One of the two ways out of a row to the code — at its revision, or as it is now — found with
 * `closest` because the press can land on the text inside the button.
 *
 * <p>It sits in the DETAIL row, which carries `data-detail` and not `data-row`, so it answers
 * nothing about a pair row: a click handler that reached for `[data-row]` from here would find
 * nothing, exactly as it would in a browser.</p>
 */
/** What a missing opener means, so the failure names the ACTION rather than the attribute. */
const OFFERS: Readonly<Record<string, string>> = {
  'data-open-at': 'way to open the file at its revision',
  'data-open-current': 'way to open the current file',
  'data-open-tree': 'way to check the commit out in a new window',
  'data-calls': 'way to ask who calls this method',
};

class Opener {
  readonly id = '';

  constructor(readonly kind: 'data-open-at' | 'data-open-current' | 'data-open-tree' | 'data-calls', readonly key: string) {}

  getAttribute(name: string): string | null {
    return name === this.kind ? this.key : null;
  }

  closest(selector: string): Opener | null {
    return selector === `[${this.kind}]` ? this : null;
  }
}

/**
 * A row's *CoAI: choose* (issue #487). It sits in the PAIR row, beside the disclosure button and not
 * inside it, so `closest` finds the row from here exactly as a browser would — which is what a branch
 * that forgot to return before the row's own behaviour would trip over.
 */
class Chooser {
  readonly id = '';

  constructor(readonly key: string, private readonly row: Row) {}

  getAttribute(name: string): string | null {
    return name === 'data-choose' ? this.key : null;
  }

  closest(selector: string): Chooser | Row | null {
    return selector === '[data-choose]' ? this : this.row.closest(selector);
  }
}

/** The container a row's revision actions live in — what the host's `revisions` answer lands in. */
class Note {
  private text: string;

  /** How many times the page ASSIGNED this container's markup. An identical patch must not. */
  writes = 0;

  constructor(readonly key: string, contents: string) {
    this.text = contents;
  }

  get innerHTML(): string {
    return this.text;
  }

  set innerHTML(html: string) {
    this.writes += 1;
    this.text = html;
  }
}

/** A row's code, hidden until somebody asks for it. */
class Region {
  hidden: boolean;

  constructor(readonly key: string, open: boolean) {
    this.hidden = !open;
  }

  getAttribute(name: string): string | null {
    return name === 'data-detail' ? this.key : null;
  }

  closest(): null {
    return null;
  }
}

/** One button of the ± zoom or ± tone control: it listens for itself rather than being dispatched to. */
class Knob {
  private pressed: (() => void) | undefined;
  readonly dataset: Record<string, string>;

  constructor(kind: string, delta: string) {
    this.dataset = { [kind]: delta };
  }

  addEventListener(kind: string, handler: () => void): void {
    if (kind === 'click') {
      this.pressed = handler;
    }
  }

  press(): void {
    assert.ok(this.pressed !== undefined, 'the control was rendered but never wired');
    this.pressed();
  }
}

/** `document.body.style`, as much of it as the two shared scripts write to. */
class Style {
  fontSize = '';
  color = '';
  readonly custom: Record<string, string> = {};

  setProperty(name: string, value: string): void {
    this.custom[name] = value;
  }
}

/** The host's side of the conversation: what `pushUiScaleTo` / `pushTextToneTo` post into the page. */
class Host {
  private readonly heard: ((event: { data: unknown }) => void)[] = [];

  addEventListener(kind: string, handler: (event: { data: unknown }) => void): void {
    if (kind === 'message') {
      this.heard.push(handler);
    }
  }

  push(data: unknown): void {
    for (const handler of this.heard) {
      handler({ data });
    }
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
  /** The busy bar, or null when the page drew none. */
  readonly bar: PageControl | null;
  /** The containers one row's call answer is painted into. */
  readonly callBoxes: readonly Note[];
  readonly posted: readonly Posted[];
  readonly boxes: readonly Box[];
  readonly toggles: readonly Toggle[];
  readonly regions: readonly Region[];
  readonly lines: readonly Line[];
  readonly zoom: readonly Knob[];
  readonly tone: readonly Knob[];
  readonly style: Style;
  readonly host: Host;
  readonly controls: Readonly<Record<string, Control>>;
  /** Every tab on the page, with the strip it came out of. */
  readonly tabs: readonly TabButton[];
  /** Every way out of a row to the code, at its revision or as it is now. */
  readonly openers: readonly Opener[];
  /** Every row's *CoAI: choose*, from the markup. */
  readonly choosers: readonly Chooser[];
  click(what: Box | Control | Toggle | Line | TabButton | Opener | CommentBox | Chooser): void;
  /** One row's opener of one kind — asserting it is there, because a row with none has lost the action. */
  opener(findingId: number, kind: 'data-open-at' | 'data-open-current' | 'data-open-tree' | 'data-calls'): Opener;
  /** The container one row's revision actions were rendered into. */
  revision(findingId: number): Note;
  /** Whether the pair with this `findingId` is showing its code, as the page currently stands. */
  showing(findingId: number): boolean;
  /** The skeleton half of one pair's code. */
  skeleton(findingId: number): Half;
  /** The real-method half of one pair's code. */
  real(findingId: number): Half;
  /** Every comment box on the page, as rendered. */
  readonly comments: readonly CommentBox[];
  /** One pair's comment box — asserting it is there. */
  comment(findingId: number): CommentBox;
  /** One pair's counter, as the page's script last left it. */
  counter(findingId: number): Counter;
  /** The sentence beside one pair's box, as rendered — a VALUE, read off the element. */
  notice(findingId: number): string;
  /** A person typing: the words replace the box's value and the page hears `input`. */
  type(box: CommentBox, text: string): void;
  /** The box losing focus: the page hears `change`. */
  leave(box: CommentBox): void;
  /** Every pause the page is waiting out, run now. */
  waitOut(): void;
}

/** What the page is drawn with, beyond the pairs — every field optional, as the page has it. */
interface Options {
  readonly projects?: readonly Tab[];
  readonly languages?: readonly Tab[];
  readonly project?: string;
  readonly language?: string;
  readonly focus?: { readonly strip: string; readonly key: string };
  readonly trouble?: string;
  readonly expanded?: ReadonlySet<number>;
  readonly uiScale?: number;
  readonly textTone?: number;
  readonly realText?: boolean;
  readonly real?: ReadonlyMap<number, RealRead>;
  readonly revisions?: ReadonlyMap<number, RevisionState>;
  readonly calls?: ReadonlyMap<number, string>;
  readonly draw?: number;
  readonly comments?: ReadonlyMap<number, string>;
  /** What the host had running when the page was drawn — its busy mark's painted half. */
  readonly busy?: BusySnapshot;
  /** A clock the test moves; without one, the page's timers are the pauses `waitOut` runs. */
  readonly clock?: PageClock;
}

/**
 * Run the page over its own rows.
 *
 * <p>Every element is built from the MARKUP THE PAGE RENDERED — the `data-pick` ids, the
 * `data-detail` rows and whether each one came out `hidden`, the `aria-expanded` each toggle was
 * given — not from a list the test invented. A fixture handed to the shim would pass with no
 * checkbox on the page at all, which is the mistake the Bugz section test made first; the same
 * argument makes the collapse tests read their initial state from the page rather than assume it.</p>
 */
function run(pairs: readonly ReviewPair[], options: Options = {}): Page {
  const { clock, ...drawn } = options;
  const html = reviewPageHtml({ pairs, nonce: 'test-nonce', ...drawn });
  // The busy bar, read off the markup by the same fake every page runner shares.
  const bar = busyBarOf(html);
  // One `<tr>` per pair, and the controls of a pair are INSIDE it — so `closest` walks the same
  // way it does in a browser and a branch that matches the row is visible to these tests.
  const rows = new Map([...html.matchAll(/data-row="(\d+)"/g)].map((m) => [m[1]!, new Row(m[1]!)]));
  const rowFor = (key: string): Row => {
    const found = rows.get(key);
    assert.ok(found !== undefined, `the page rendered a control for pair ${key} outside any row`);

    return found;
  };
  const boxes = [...html.matchAll(/data-pick="(\d+)"/g)].map((m) => new Box(m[1]!, rowFor(m[1]!)));
  // Each strip with its own buttons, from the markup: the wrapper is matched first and its buttons
  // are taken from INSIDE it, so a tab can only be attributed to the strip it was really in.
  const tabs = [...html.matchAll(/<div class="tabs"[^>]*data-strip="(\w+)">([\s\S]*?)<\/div>/g)]
    .flatMap((strip) => {
      const above = new Strip(strip[1]!);

      return [...strip[2]!.matchAll(/id="([^"]+)"[^>]*data-tab="([^"]*)"/g)]
        .map((one) => new TabButton(one[1]!, one[2]!, above));
    });
  const regions = [...html.matchAll(/data-detail="(\d+)"( hidden)?>/g)]
    .map((m) => new Region(m[1]!, m[2] === undefined));
  // The two halves of each row's code, with what each was rendered holding. The real half's
  // contents run to the end of its element, which is the last thing in the cell.
  const halves = [...html.matchAll(/<div class="(skel|real)" data-(?:skel|real)="(\d+)"( hidden)?>/g)]
    .map((m) => {
      const opens = m.index! + m[0].length;
      const shuts = html.indexOf(m[1] === 'skel' ? '<div class="real"' : '</td>', opens);

      return { which: m[1]!, half: new Half(m[2]!, m[3] !== undefined, html.slice(opens, shuts).trim()) };
    });
  const halfOf = (which: string, key: string): Half | undefined =>
    halves.find((one) => one.which === which && one.half.key === key)?.half;
  const toggles = [...html.matchAll(/data-toggle="(\d+)"\s+aria-expanded="(true|false)"/g)]
    .map((m) => new Toggle(m[1]!, m[2] === 'true', rowFor(m[1]!)));
  // The revision actions, from the markup: each container with what it was rendered holding, and
  // each opener inside one. An opener rendered outside a container is a failure here, as a control
  // outside any row is above.
  const notes = [...html.matchAll(/<dd class="open" data-revision="(\d+)">([\s\S]*?)<\/dd>/g)]
    .map((m) => new Note(m[1]!, m[2]!.trim()));
  const callBoxes = [...html.matchAll(/<dd class="open" data-calls-for="(\d+)">([\s\S]*?)<\/dd>/g)]
    .map((m) => new Note(m[1]!, m[2]!.trim()));
  const openers = [...notes, ...callBoxes].flatMap((note) => [
    ...[...note.innerHTML.matchAll(/data-open-at="(\d+)"/g)].map((m) => new Opener('data-open-at', m[1]!)),
    ...[...note.innerHTML.matchAll(/data-open-current="(\d+)"/g)].map((m) => new Opener('data-open-current', m[1]!)),
    ...[...note.innerHTML.matchAll(/data-open-tree="(\d+)"/g)].map((m) => new Opener('data-open-tree', m[1]!)),
    ...[...note.innerHTML.matchAll(/data-calls="(\d+)"/g)].map((m) => new Opener('data-calls', m[1]!)),
  ]);
  // The severity/title line and the state word, with the element they are actually INSIDE. Whether
  // that is the disclosure button or merely the row is the whole of the defect a code reviewer
  // found — the first version wrapped only the chevron and the symbol, so pressing the title did
  // nothing — and it is a containment question, which is why the parent is computed from the
  // markup rather than asserted about it.
  const lines = toggles.map((toggle) => {
    const opens = html.indexOf(`data-toggle="${toggle.key}"`);
    const shuts = html.indexOf('</button>', opens);
    const inside = html.slice(opens, shuts);

    return new Line(toggle.key,
      inside.includes('class="said"') && inside.includes('class="state ')
        ? toggle
        : rowFor(toggle.key));
  });
  const choosers = [...html.matchAll(/data-choose="(\d+)"/g)].map((m) => new Chooser(m[1]!, rowFor(m[1]!)));
  const zoom = [...html.matchAll(/data-zoom="(-?\d+)"/g)].map((m) => new Knob('zoom', m[1]!));
  const tone = [...html.matchAll(/data-tone="(-?\d+)"/g)].map((m) => new Knob('tone', m[1]!));
  const controls: Record<string, Control> = {
    keep: new Control('keep'),
    drop: new Control('drop'),
    clear: new Control('clear'),
    picked: new Control('picked'),
    pickall: new Control('pickall'),
    expandAll: new Control('expandAll'),
    collapseAll: new Control('collapseAll'),
    zoomOffset: new Control('zoomOffset'),
    toneOffset: new Control('toneOffset'),
    realText: new Control('realText'),
  };
  // The toggle's rendered state, read off the markup as every other initial state here is.
  const pressed = /id="realText" aria-pressed="(true|false)"/.exec(html);
  assert.ok(pressed !== null, 'the page rendered no real-code toggle, or one without a state');
  controls['realText']!.setAttribute('aria-pressed', pressed[1]!);
  // Only the explanation the page ACTUALLY rendered exists, so a test can ask which one it got
  // without reading the markup for it.
  for (const id of ['nothing', 'trouble']) {
    if (html.includes(`id="${id}"`)) {
      controls[id] = new Control(id);
    }
  }

  // A comment box with the words it was rendered holding, decoded as a browser would decode them —
  // so a draft or a stored comment that comes back as the box's VALUE is what a person would see.
  const comments = [...html.matchAll(
    /<textarea id="comment-\d+" data-comment="(\d+)" maxlength="\d+" rows="2"( readonly)?>([\s\S]*?)<\/textarea>/g)]
    .map((m) => new CommentBox(m[1]!, m[2] !== undefined, unescaped(m[3]!)));
  const counters = [...html.matchAll(/<span class="(count(?: near)?)" data-count="(\d+)">([^<]*)<\/span>/g)]
    .map((m) => new Counter(m[2]!, m[3]!, m[1]!));
  const notices = new Map([...html.matchAll(/<p class="notice" data-notice="(\d+)">([^<]*)<\/p>/g)]
    .map((m) => [m[1]!, unescaped(m[2]!)] as const));

  const posted: Posted[] = [];
  const style = new Style();
  const host = new Host();
  let onClick: ((event: { target: unknown }) => void) | undefined;
  let onInput: ((event: { target: unknown }) => void) | undefined;
  let onChange: ((event: { target: unknown }) => void) | undefined;
  // The page's pauses, held rather than timed: a test that waited a real second and a half would be
  // slow, and one that raced a real timer would be flaky. `waitOut()` runs whatever is waiting.
  const pauses = new Map<number, () => void>();
  let nextPause = 1;

  const byAttribute: Record<string, readonly (Box | Region | Toggle | Knob)[]> = {
    '[data-pick]': boxes,
    '[data-detail]': regions,
    '[data-toggle]': toggles,
    'button[data-zoom]': zoom,
    'button[data-tone]': tone,
  };
  const document = {
    addEventListener: (kind: string, handler: (event: { target: unknown }) => void) => {
      if (kind === 'click') {
        onClick = handler;
      } else if (kind === 'input') {
        onInput = handler;
      } else if (kind === 'change') {
        onChange = handler;
      }
    },
    querySelectorAll: (selector: string): readonly unknown[] => byAttribute[selector] ?? [],
    querySelector: (selector: string): Region | Toggle | Half | Note | Counter | undefined => {
      const one = /^\[data-(detail|toggle|skel|real|revision|calls-for|count)="(\d+)"]$/.exec(selector);
      assert.ok(one !== null, `the page asked for a selector the shim cannot answer: ${selector}`);
      if (one[1] === 'count') {
        return counters.find((counter) => counter.key === one[2]);
      }
      if (one[1] === 'skel' || one[1] === 'real') {
        return halfOf(one[1], one[2]!);
      }
      if (one[1] === 'revision') {
        return notes.find((note) => note.key === one[2]);
      }
      if (one[1] === 'calls-for') {
        return callBoxes.find((note) => note.key === one[2]);
      }
      const among = one[1] === 'detail' ? regions : toggles;

      return (among as readonly (Region | Toggle)[]).find((e) => e.key === one[2]);
    },
    // Tabs as well as controls, because the page looks one up BY ID to give the keyboard back
    // what it was on, and a shim that knew only the controls would be green through that being
    // wired to nothing.
    getElementById: (id: string): Control | TabButton | PageControl | null | undefined =>
      (id === 'busy-bar' ? bar : controls[id] ?? tabs.find((one) => one.id === id)),
    body: { style },
  };

  const body = new Function('acquireVsCodeApi', 'document', 'window', 'setTimeout', 'clearTimeout', pageScript(html));
  body(
    () => ({ postMessage: (m: Posted) => posted.push(m) }),
    document,
    host,
    clock?.setTimeout ?? ((then: () => void): number => {
      const id = nextPause;
      nextPause += 1;
      pauses.set(id, then);

      return id;
    }),
    clock?.clearTimeout ?? ((id: number | undefined): void => {
      if (id !== undefined) {
        pauses.delete(id);
      }
    }),
  );

  assert.ok(onClick !== undefined, 'the page never attached a click listener');

  return {
    bar,
    callBoxes,
    posted,
    tabs,
    boxes,
    toggles,
    lines,
    regions,
    zoom,
    tone,
    style,
    host,
    controls,
    openers,
    choosers,
    click: (what) => onClick!({ target: what }),
    opener: (findingId, kind) => {
      const found = openers.find((one) => one.kind === kind && one.key === String(findingId));
      assert.ok(found !== undefined, `row ${findingId} offers no ${OFFERS[kind]}`);

      return found;
    },
    revision: (findingId) => {
      const found = notes.find((note) => note.key === String(findingId));
      assert.ok(found !== undefined, `pair ${findingId} rendered no revision actions`);

      return found;
    },
    showing: (findingId) => {
      const region = regions.find((r) => r.key === String(findingId));
      assert.ok(region !== undefined, `no pair ${findingId} is on this page`);

      return !region.hidden;
    },
    skeleton: (findingId) => {
      const half = halfOf('skel', String(findingId));
      assert.ok(half !== undefined, `pair ${findingId} rendered no skeleton half`);

      return half;
    },
    real: (findingId) => {
      const half = halfOf('real', String(findingId));
      assert.ok(half !== undefined, `pair ${findingId} rendered no real-method half`);

      return half;
    },
    comments,
    comment: (findingId) => {
      const box = comments.find((one) => one.key === String(findingId));
      assert.ok(box !== undefined, `pair ${findingId} rendered no comment box`);

      return box;
    },
    counter: (findingId) => {
      const counter = counters.find((one) => one.key === String(findingId));
      assert.ok(counter !== undefined, `pair ${findingId} rendered no counter`);

      return counter;
    },
    notice: (findingId) => {
      const said = notices.get(String(findingId));
      assert.ok(said !== undefined, `pair ${findingId} rendered no sentence beside its box`);

      return said;
    },
    type: (box, text) => {
      box.value = text;
      assert.ok(onInput !== undefined, 'the page never listened for typing');
      onInput({ target: box });
    },
    leave: (box) => {
      assert.ok(onChange !== undefined, 'the page never listened for a box being left');
      onChange({ target: box });
    },
    waitOut: () => {
      const waiting = [...pauses.values()];
      pauses.clear();
      for (const then of waiting) {
        then();
      }
    },
  };
}

/**
 * Ticking a box SELECTS it — the assertion story 4 says to make.
 *
 * <p>Not that a checkbox is in the markup: that the script, run, treats it as a selection and sends
 * that selection when a decision is pressed.</p>
 */
test('ticking two of three sends exactly those two', () => {
  const page = run([pair(1), pair(2), pair(3)]);

  page.click(page.boxes[0]!);
  page.click(page.boxes[2]!);
  page.click(page.controls['keep']!);

  const decided = page.posted.filter((m) => m.type === 'decide');
  assert.equal(decided.length, 1);
  assert.equal(decided[0]!.keep, KEPT);
  assert.deepEqual([...decided[0]!.ids!].sort((a, b) => a - b), [1, 3]);
});

test('ticking twice unticks, and sends nothing when nothing is selected', () => {
  const page = run([pair(1), pair(2)]);

  page.click(page.boxes[0]!);
  page.click(page.boxes[0]!);
  page.click(page.controls['keep']!);

  assert.equal(page.posted.filter((m) => m.type === 'decide').length, 0,
    'a decision about nothing is not a decision');
});

test('drop sends the drop decision, not the keep one', () => {
  const page = run([pair(1)]);

  page.click(page.boxes[0]!);
  page.click(page.controls['drop']!);

  assert.equal(page.posted.filter((m) => m.type === 'decide').at(-1)!.keep, DROPPED);
});

// --------------------------------------------------------------------------------------------
// What a row says about itself (story 2.1): where it was, why, the fix, and how complex.
// --------------------------------------------------------------------------------------------

/**
 * The `about` block of one pair's detail row — what the row says about itself, as markup.
 *
 * <p>Sliced from the detail row the page rendered for THAT id, so a block rendered for the wrong
 * pair, or outside any pair, is a failure here rather than a match elsewhere on the page.</p>
 */
function aboutOf(html: string, findingId: number): string {
  const detail = html.indexOf(`data-detail="${findingId}"`);
  assert.ok(detail >= 0, `no pair ${findingId} is on this page`);
  const opens = html.indexOf('<dl class="about">', detail);
  const shuts = html.indexOf('</dl>', opens);
  assert.ok(opens > detail && shuts > opens, `pair ${findingId} says nothing about itself`);

  return html.slice(opens, shuts);
}

const page = (one: ReviewPair): string =>
  reviewPageHtml({ pairs: [one], nonce: 'test-nonce', expanded: new Set([one.findingId]) });

/**
 * Reviewer prose is external data, and it renders as text — the same property the skeletons hold.
 *
 * <p>`why` and `fix` are what a model wrote about somebody's code, and they reach this page through
 * a JSON document. The assertion is the sequence-cannot-appear-AND-the-text-is-still-there pair
 * `codeHighlight.test.ts` uses, for the reason it gives: an escaper that dropped the payload would
 * pass every "cannot appear" line on its own.</p>
 */
test('reviewer prose full of markup renders as text, never as markup', () => {
  const hostile = {
    ...pair(1),
    why: 'because </script><img src=x onerror=alert(1)> races',
    fix: 'wrap it: <style>.pair{display:none}</style> <!-- and hide -->',
  };
  const about = aboutOf(page(hostile), 1);

  assert.ok(!about.includes('</script>'), 'a finding\'s cause could end the page\'s own script');
  assert.ok(!/<img[\s>]/iu.test(about), 'a finding\'s cause could add an element');
  assert.ok(!/<style[\s>]/iu.test(about), 'a finding\'s fix could restyle the page');
  assert.ok(!/<!--/u.test(about), 'a finding\'s fix could comment out the rest of the row');
  // And the words are all still there.
  assert.ok(readable(about).includes('<img src=x onerror=alert(1)> races'), 'the cause itself must survive');
  assert.ok(readable(about).includes('<style>.pair{display:none}</style>'), 'the fix itself must survive');
});

// --------------------------------------------------------------------------------------------
// The un-anonymised view (story 2.3): a toggle over what the rows already hold, never a payload.
// --------------------------------------------------------------------------------------------

/** The real method behind `pair(1)`, both sides readable, as `--real-method` would answer it. */
const REAL: RealMethod = {
  findingId: 1,
  language: 'CSharp',
  name: 'GetOrAdd',
  reason: '',
  before: {
    reason: '', className: 'Totals', kind: 'method_declaration', startLine: 7, endLine: 15,
    source: 'public int GetOrAdd(string key, int value)\n{\n    return _items[key];\n}',
  },
  after: {
    reason: '', className: 'Totals', kind: 'method_declaration', startLine: 7, endLine: 18,
    source: 'public int GetOrAdd(string key, int value)\n{\n    lock (_items) { return _items[key]; }\n}',
  },
};

const fetched = (method: RealMethod = REAL): RealRead => ({ ok: true, method });

test('the real text is escaped like the skeletons are', () => {
  const nasty = fetched({
    ...REAL,
    before: { ...REAL.before, source: 'var a = "</script><style>.pair{display:none}</style>";' },
    after: { ...REAL.after, source: 'var b = "<img src=x onerror=alert(1)>";', className: '<b>Totals</b>' },
  });
  const html = reviewPageHtml({ pairs: [pair(1)], nonce: 'test-nonce', expanded: new Set([1]), realText: true, real: new Map([[1, nasty]]) });
  const rows = html.slice(html.indexOf('<tbody>'), html.indexOf('</tbody>'));

  assert.ok(!rows.includes('</script>'), 'a real method could end the page’s own script early');
  assert.ok(!/<style[\s>]/iu.test(rows), 'a real method could hide the rows around it');
  assert.ok(!/<img[\s>]/iu.test(rows), 'a real method could add an element to the page');
  assert.ok(!/<b>Totals/u.test(rows), 'a class name is text, not markup');
  assert.ok(readable(rows).includes('<img src=x onerror=alert(1)>'), 'and the text is still all there');
});

// --------------------------------------------------------------------------------------------
// Reaching the code (story 3.1): the file at its revision, and the file as it is now — two
// actions, two guards, and the page paints neither answer itself.
// --------------------------------------------------------------------------------------------

// --------------------------------------------------------------------------------------------
// The live-patch channel: the container the page WRITES is the container a patch FINDS.
// --------------------------------------------------------------------------------------------

// --------------------------------------------------------------------------------------------
// A person's words about a pair (story 4.2 of PLAN_a_comment_crosses_the_machine_boundary.md).
// Every behaviour below is the script RUN; the sentence is read off the rendered element, which
// is a VALUE and inside the 2026-09-14 ruling's carve-out.
// --------------------------------------------------------------------------------------------

/** What the page posted because of something a person DID — its own `ready` announcement left out. */
const acted = (page: Page): readonly Posted[] => page.posted.filter((one) => one.type !== 'ready');

test('typing and then pausing posts the words once, for the pair they were typed on', () => {
  const page = run([pair(1), pair(2)], { expanded: new Set([2]) });

  page.type(page.comment(2), 'this one bit us');
  assert.deepEqual(acted(page).filter((one) => one.type === 'comment'), [],
    'nothing is WRITTEN on a keystroke — each write is a process');

  page.waitOut();
  assert.deepEqual(acted(page).filter((one) => one.type === 'comment'), [{ type: 'comment', id: 2, text: 'this one bit us' }]);
});

test('every unsent box says, beside it, that its words leave the machine in public', () => {
  const page = run([pair(1), pair(2), pair(3)]);

  for (const box of page.comments) {
    assert.equal(page.notice(Number(box.key)), LEAVES_THE_MACHINE,
      `pair ${box.key}'s box must say where its words go before a person chooses them`);
  }
  assert.equal(page.comments.length, 3, 'one box per pair, none forgotten');
});

// --------------------------------------------------------------------------------------------
// Line numbers (issue #488): a skeleton is numbered as the method's own lines, the real method as the
// file's lines at its commit.
// --------------------------------------------------------------------------------------------

// ---- The busy mark (research/PLAN_busy_marks_on_every_webview.md, E2) ----
// A decision is a server write and a re-read through coai-mcp (0.7-0.9 s measured), and the page had no mark for it.
