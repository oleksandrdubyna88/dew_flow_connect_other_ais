import { pageTree, PageNode } from './pageTree';

/**
 * A small DOM the Review rounds page can actually RUN on — for the tests that must see what the page does to its own
 * document: a section that stays hidden, a card a push must not close, cards a search hides and a sort reorders.
 *
 * <p>The page's older stub (`roundsLogPageHarness.ts` `runningPage`) invents an element for ANY id and answers every
 * `querySelectorAll` with nothing, so none of that could be observed — a hidden section, an absent one and a present
 * one all looked alike. This one is built from the html the page really rendered (parsed by `pageTree.ts`'s reader):
 * an id that is not in the page is `null`, and a selector finds what is there.</p>
 *
 * <p><b>Stricter than a browser, never more permissive</b> (`testing.md`): a selector this DOM does not
 * understand THROWS rather than matching nothing, so a page that starts using one fails its test instead of passing
 * it on an empty list. What it understands: a tag, `#id`, `.class`, `[attr]` and `[attr="value"]`, compounded, joined by the descendant
 * (space) and child (`>`) combinators, and in comma lists (the gate kit's selectors, issue #1174). `pageDom.test.ts` holds it to that, and to the null for an absent id.</p>
 */

type Listener = (event: DomEvent) => void;

/** An event as the page's handlers see it. */
export interface DomEvent {
  readonly type: string;
  readonly target: DomElement;
  defaultPrevented: boolean;
  preventDefault(): void;
  /** What an event carries beyond these — a key, a pointer position, a wheel delta — as {@link DomDocument.dispatch} was given it. */
  readonly [field: string]: unknown;
}

/** What a selector asks: a tag, and attribute tests. */
interface Compound {
  readonly tag: string;
  readonly tests: readonly { readonly name: string; readonly value?: string; readonly word?: boolean }[];
}

const PART = /^(?:#([\w-]+)|\.([\w-]+)|\[([\w-]+)(?:="([^"]*)")?\])/;

/** One compound selector, parsed — or a refusal naming what this DOM will not pretend to understand. */
export function compound(selector: string): Compound {
  if (selector === '*') {
    return { tag: '', tests: [] };
  }
  const tagMatch = /^[a-z][\w-]*/.exec(selector);
  const tag = tagMatch?.[0] ?? '';
  let rest = selector.slice(tag.length);
  const tests: { name: string; value?: string; word?: boolean }[] = [];
  while (rest.length > 0) {
    const part = PART.exec(rest);
    if (part === null) {
      throw new Error(`pageDom does not understand the selector "${selector}" — it takes a tag, #id, .class and [attr], compounded`);
    }
    tests.push(part[1] !== undefined ? { name: 'id', value: part[1] }
      : part[2] !== undefined ? { name: 'class', value: part[2], word: true }
        : { name: part[3]!, ...(part[4] === undefined ? {} : { value: part[4] }) });
    rest = rest.slice(part[0].length);
  }
  if (tag.length === 0 && tests.length === 0) {
    throw new Error(`pageDom was asked for an empty selector "${selector}"`);
  }

  return { tag, tests };
}

/** One compound of a chain, and whether it is joined to the one before it by `>` (a child) rather than a space (any descendant). */
interface Step {
  readonly compound: Compound;
  readonly child: boolean;
}

/** The words of one selector of a list: compounds and `>`, a quoted attribute value kept whole. */
function words(text: string): string[] {
  const found: string[] = [];
  let word = '';
  let quoted = false;
  for (const c of text) {
    if (c === '"') {
      quoted = !quoted;
    }
    if (!quoted && (c === '>' || /\s/.test(c))) {
      if (word.length > 0) { found.push(word); }
      word = '';
      if (c === '>') { found.push('>'); }
      continue;
    }
    word += c;
  }
  if (word.length > 0) { found.push(word); }

  return found;
}

/** A selector list, parsed: each selector a chain of compounds — or a refusal naming what this DOM will not pretend to understand. */
export function selectorList(selector: string): Step[][] {
  return selector.split(',').map((one) => {
    const steps: Step[] = [];
    let child = false;
    for (const word of words(one)) {
      if (word === '>') {
        if (steps.length === 0 || child) {
          throw new Error(`pageDom does not understand the selector "${selector}" — a ">" needs a compound on each side`);
        }
        child = true;
        continue;
      }
      steps.push({ compound: compound(word), child });
      child = false;
    }
    if (steps.length === 0 || child) {
      throw new Error(`pageDom was asked for an empty or unfinished selector "${selector}"`);
    }

    return steps;
  });
}

/** A layout box: this DOM lays nothing out, so every element answers the box a test gave it, or nothing. */
export interface DomRect {
  readonly left: number;
  readonly top: number;
  readonly right: number;
  readonly bottom: number;
  readonly width: number;
  readonly height: number;
}

const VOID = new Set(['input', 'br', 'meta', 'img', 'hr', 'link', 'col', 'area', 'base', 'source', 'wbr']);

function escapeText(text: string): string {
  return text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
}

function escapeAttribute(text: string): string {
  return escapeText(text).replace(/"/g, '&quot;');
}

/**
 * Takes the named own properties out of what `util.inspect` prints and what `assert.deepStrictEqual` compares (they become non-enumerable); code still reads and writes them.
 *
 * <p><b>Why (2026-12-05).</b> A failing `assert.equal(rowA, rowB, message)` makes Node print BOTH values for its diff — with a message of the test's own too — at depth
 * 1000, and diff the two texts with a Myers diff that keeps a copy of its whole work array for every step. An element that lists its `parent`, its `document` and its
 * children prints the whole page from any node of it, so the diff grew with the square of the page: 560 MB for one compare on a page of 261 nodes, and the planted page of
 * `plansPage.test.ts` grew to 13.5 GB until the out-of-memory killer took the machine down. So the way up and the way down are not listed: an element lists its
 * {@link DomElement.outerHTML} — what it holds, as one line — and nothing that leads elsewhere. `pageDom.test.ts` holds the message of such a compare to a size that does
 * not grow with the page.</p>
 */
function unlisted(target: object, names: readonly string[]): void {
  for (const name of names) {
    Object.defineProperty(target, name, { enumerable: false, writable: true, configurable: true, value: Reflect.get(target, name) });
  }
}

/** A text node: only what an element's textContent and innerHTML need of it. */
export class DomText {
  parent: DomElement | undefined;

  constructor(readonly data: string) {
    unlisted(this, ['parent']);
  }
}

export class DomElement {
  readonly attributes = new Map<string, string>();
  readonly childNodes: (DomElement | DomText)[] = [];
  parent: DomElement | undefined;
  private readonly listeners = new Map<string, Listener[]>();
  /** An input's or a select's live value, once anything set it; until then, the markup's. */
  private typed: string | undefined;
  readonly style: Record<string, string> = {};
  indeterminate = false;
  /** Layout this DOM does not compute: zero until a test sets it, as a page in a hidden frame would read. */
  clientWidth = 0;
  clientHeight = 0;
  scrollWidth = 0;
  scrollHeight = 0;
  offsetWidth = 0;
  offsetHeight = 0;
  scrollLeft = 0;
  scrollTop = 0;
  /** The box {@link DomElement.getBoundingClientRect} answers. */
  box: DomRect = { left: 0, top: 0, right: 0, bottom: 0, width: 0, height: 0 };
  /** The pointer ids {@link DomElement.setPointerCapture} took. */
  readonly captured: number[] = [];
  /** The element and everything in it, as markup — and the one view of its content that an assertion prints and compares (see {@link unlisted}). */
  declare readonly outerHTML: string;

  constructor(readonly document: DomDocument, readonly tag: string) {
    unlisted(this, ['document', 'parent', 'childNodes', 'listeners']);
    Object.defineProperty(this, 'outerHTML', { enumerable: true, configurable: false, get: () => this.markup() });
  }

  get tagName(): string { return this.tag.toUpperCase(); }

  get id(): string { return this.getAttribute('id') ?? ''; }

  getAttribute(name: string): string | null { return this.attributes.get(name) ?? null; }

  setAttribute(name: string, value: string): void { this.attributes.set(name, String(value)); }

  removeAttribute(name: string): void { this.attributes.delete(name); }

  hasAttribute(name: string): boolean { return this.attributes.has(name); }

  private flag(name: string, on: boolean): void {
    if (on) { this.setAttribute(name, ''); } else { this.removeAttribute(name); }
  }

  get hidden(): boolean { return this.hasAttribute('hidden'); }

  set hidden(on: boolean) { this.flag('hidden', on); }

  get open(): boolean { return this.hasAttribute('open'); }

  set open(on: boolean) { this.flag('open', on); }

  get disabled(): boolean { return this.hasAttribute('disabled'); }

  set disabled(on: boolean) { this.flag('disabled', on); }

  get checked(): boolean { return this.hasAttribute('checked'); }

  set checked(on: boolean) { this.flag('checked', on); }

  get className(): string { return this.getAttribute('class') ?? ''; }

  set className(value: string) { this.setAttribute('class', value); }

  /** The class attribute as a set of words, as the browser's `classList` is. */
  get classList(): { add(name: string): void; remove(name: string): void; toggle(name: string, on?: boolean): boolean; contains(name: string): boolean } {
    const words = (): string[] => this.className.split(/\s+/).filter((word) => word.length > 0);
    const write = (next: string[]): void => { this.className = next.join(' '); };
    const contains = (name: string): boolean => words().includes(name);

    return {
      add: (name) => { if (!contains(name)) { write([...words(), name]); } },
      remove: (name) => { write(words().filter((word) => word !== name)); },
      toggle: (name, on) => {
        const want = on ?? !contains(name);
        write(want ? [...words().filter((word) => word !== name), name] : words().filter((word) => word !== name));
        return want;
      },
      contains,
    };
  }

  get children(): DomElement[] { return this.childNodes.filter((node): node is DomElement => node instanceof DomElement); }

  get value(): string {
    if (this.tag === 'select') {
      return this.selectedOption()?.optionValue() ?? '';
    }
    if (this.tag === 'option') {
      return this.optionValue();
    }
    if (this.tag === 'textarea') {
      return this.typed ?? this.textContent;
    }

    return this.typed ?? this.getAttribute('value') ?? '';
  }

  set value(next: string) {
    if (this.tag === 'option') {
      // As a browser does: an option's value IS its value attribute.
      this.setAttribute('value', String(next));
      return;
    }
    if (this.tag !== 'select') {
      this.typed = String(next);
      return;
    }
    // As a browser does: the option with that value is selected, and a value no option has selects none.
    for (const option of this.querySelectorAll('option')) {
      option.flag('selected', option.optionValue() === next);
    }
  }

  private optionValue(): string { return this.getAttribute('value') ?? this.textContent; }

  private selectedOption(): DomElement | undefined {
    const options = this.querySelectorAll('option');

    return options.find((option) => option.hasAttribute('selected')) ?? options.find((option) => !option.disabled);
  }

  get textContent(): string {
    return this.childNodes.map((node) => (node instanceof DomText ? node.data : node.textContent)).join('');
  }

  set textContent(text: string) {
    this.replaceChildren([new DomText(String(text))]);
  }

  get innerHTML(): string {
    return this.childNodes.map((node) => (node instanceof DomText ? escapeText(node.data) : node.outerHTML)).join('');
  }

  set innerHTML(html: string) {
    this.replaceChildren(this.document.parse(String(html)));
  }

  private markup(): string {
    const attributes = [...this.attributes].map(([name, value]) => (value === '' ? ` ${name}` : ` ${name}="${escapeAttribute(value)}"`)).join('');

    return VOID.has(this.tag) ? `<${this.tag}${attributes}>` : `<${this.tag}${attributes}>${this.innerHTML}</${this.tag}>`;
  }

  private replaceChildren(nodes: readonly (DomElement | DomText)[]): void {
    for (const node of this.childNodes) { node.parent = undefined; }
    this.childNodes.length = 0;
    for (const node of nodes) { this.adopt(node); }
  }

  private adopt(node: DomElement | DomText): void {
    node.parent = this;
    this.childNodes.push(node);
  }

  /** Takes this element out of its parent, as the browser's `remove()` does; an element in no tree does nothing. */
  remove(): void {
    this.parent?.childNodes.splice(this.parent.childNodes.indexOf(this), 1);
    this.parent = undefined;
  }

  /** Moves a node here, from wherever it was — which is how a page reorders a list. */
  appendChild(node: DomElement): DomElement {
    node.parent?.childNodes.splice(node.parent.childNodes.indexOf(node), 1);
    this.adopt(node);

    return node;
  }

  /** Every element under this one, in document order. */
  descendants(): DomElement[] {
    return this.children.flatMap((child) => [child, ...child.descendants()]);
  }

  matches(selector: string): boolean {
    return selectorList(selector).some((steps) => this.ends(steps, steps.length - 1));
  }

  private is(wanted: Compound): boolean {
    return (wanted.tag === '' || wanted.tag === this.tag) && wanted.tests.every((one) => this.passes(one));
  }

  /** Whether this element is step `at` of a chain whose earlier steps its ancestors are. */
  private ends(steps: readonly Step[], at: number): boolean {
    if (!this.is(steps[at]!.compound)) {
      return false;
    }
    if (at === 0) {
      return true;
    }
    if (steps[at]!.child) {
      return this.parent?.ends(steps, at - 1) ?? false;
    }
    for (let up = this.parent; up !== undefined; up = up.parent) {
      if (up.ends(steps, at - 1)) {
        return true;
      }
    }

    return false;
  }

  private passes(test: { readonly name: string; readonly value?: string; readonly word?: boolean }): boolean {
    const held = this.getAttribute(test.name);
    if (held === null || test.value === undefined) {
      return held !== null;
    }

    return test.word === true ? held.split(/\s+/).includes(test.value) : held === test.value;
  }

  querySelectorAll(selector: string): DomElement[] {
    selectorList(selector);

    return this.descendants().filter((node) => node.matches(selector));
  }

  querySelector(selector: string): DomElement | null {
    return this.querySelectorAll(selector)[0] ?? null;
  }

  closest(selector: string): DomElement | null {
    return this.matches(selector) ? this : (this.parent?.closest(selector) ?? null);
  }

  addEventListener(type: string, listener: Listener): void {
    this.listeners.set(type, [...(this.listeners.get(type) ?? []), listener]);
  }

  removeEventListener(type: string, listener: Listener): void {
    this.listeners.set(type, (this.listeners.get(type) ?? []).filter((one) => one !== listener));
  }

  getBoundingClientRect(): DomRect { return this.box; }

  /** Laid out only where a test gave it a box. */
  getClientRects(): DomRect[] { return this.box.width > 0 ? [this.box] : []; }

  get parentElement(): DomElement | undefined { return this.parent; }

  get parentNode(): DomElement | undefined { return this.parent; }

  /** Puts a node before one of this element's children, from wherever it was. */
  insertBefore(node: DomElement, before: DomElement): DomElement {
    node.remove();
    const at = this.childNodes.indexOf(before);
    if (at < 0) {
      throw new Error('insertBefore was given a node that is not a child of this element');
    }
    node.parent = this;
    this.childNodes.splice(at, 0, node);

    return node;
  }

  setPointerCapture(pointerId: number): void { this.captured.push(pointerId); }

  /** This element's own listeners for an event — the document runs them on the way up. */
  hear(event: DomEvent): void {
    for (const listener of this.listeners.get(event.type) ?? []) { listener(event); }
  }

  focus(): void { this.document.activeElement = this; }

  /** Whether that element is this one or inside it. */
  contains(other: DomElement): boolean {
    return other === this || (other.parent !== undefined && this.contains(other.parent));
  }

  /** The `data-*` attributes under the names a browser gives them, read and written through to the attributes. */
  get dataset(): Record<string, string | undefined> {
    const attribute = (name: string | symbol): string => `data-${String(name).replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`)}`;

    return new Proxy<Record<string, string | undefined>>({}, {
      get: (_, name) => this.getAttribute(attribute(name)) ?? undefined,
      set: (_, name, value) => { this.setAttribute(attribute(name), String(value)); return true; },
      deleteProperty: (_, name) => { this.removeAttribute(attribute(name)); return true; },
    });
  }

  /** Where the caret was put. */
  caret: readonly [number, number] = [0, 0];

  get selectionStart(): number { return this.caret[0]; }

  get selectionEnd(): number { return this.caret[1]; }

  setSelectionRange(start: number, end: number): void { this.caret = [start, end]; }

  get type(): string { return this.getAttribute('type') ?? ''; }

  /** A select's options. */
  get options(): DomElement[] { return this.querySelectorAll('option'); }

  /** A press, as a browser delivers it: here, every ancestor, then the document. */
  click(): void { this.document.dispatch('click', this); }
}

/** The document: the rendered page's tree, its listeners, and which element has focus. */
export class DomDocument {
  readonly root: DomElement;
  activeElement: DomElement | null = null;
  private readonly listeners = new Map<string, Listener[]>();

  constructor(html: string) {
    unlisted(this, ['listeners']);
    this.root = new DomElement(this, '#document');
    for (const node of this.parse(html)) { this.root.appendChild(node as DomElement); }
  }

  /** Html into nodes, through `pageTree.ts`'s reader — script and style bodies skipped, as that reader does. */
  parse(html: string): (DomElement | DomText)[] {
    return pageTree(html).parts.map((part) => this.convert(part));
  }

  private convert(part: string | PageNode): DomElement | DomText {
    if (typeof part === 'string') {
      return new DomText(part);
    }
    const element = new DomElement(this, part.tagName.toLowerCase());
    for (const [name, value] of Object.entries(part.attrs)) { element.setAttribute(name, value); }
    for (const child of part.parts) {
      const node = this.convert(child);
      node.parent = element;
      element.childNodes.push(node);
    }

    return element;
  }

  /** The document's `head` and `body`, or null when the markup has none (a page that needs one then fails loudly rather than finding an invented stand-in). */
  get head(): DomElement | null { return this.querySelector('head'); }

  get body(): DomElement | null { return this.querySelector('body'); }

  get documentElement(): DomElement | null { return this.querySelector('html'); }

  createTextNode(text: string): DomText { return new DomText(String(text)); }

  /** A new element, in no tree until a page appends it — what a page that BUILDS its nodes needs. */
  createElement(tag: string): DomElement { return new DomElement(this, tag.toLowerCase()); }

  /** An id that is not in the page is NULL — never an invented stand-in. */
  getElementById(id: string): DomElement | null {
    return this.root.descendants().find((node) => node.id === id) ?? null;
  }

  querySelectorAll(selector: string): DomElement[] { return this.root.querySelectorAll(selector); }

  querySelector(selector: string): DomElement | null { return this.root.querySelector(selector); }

  addEventListener(type: string, listener: Listener): void {
    this.listeners.set(type, [...(this.listeners.get(type) ?? []), listener]);
  }

  /** An event at `target`, carrying `fields` too: its own listeners and every ancestor's, then the document's. */
  dispatch(type: string, target: DomElement, fields: Readonly<Record<string, unknown>> = {}): DomEvent {
    const event: DomEvent = { ...fields, type, target, defaultPrevented: false, preventDefault() { event.defaultPrevented = true; } };
    for (let at: DomElement | undefined = target; at !== undefined; at = at.parent) { at.hear(event); }
    for (const listener of this.listeners.get(type) ?? []) { listener(event); }

    return event;
  }
}
