import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { createContext, Script } from 'node:vm';

import { DomDocument, DomElement } from './pageDom';

/**
 * A gate page as the server writes it, RUN: the page's script against the page, each frame's script against its frame
 * document, and the messages between them delivered later, as a browser delivers them (issue #1174, plan test 2).
 *
 * <p>The kit's files run as they are on disk, each under its own file name, so what runs is what is measured; the test
 * first holds the page to containing exactly those files. A frame is "loaded" when the page has set a new `srcdoc` on it:
 * a fresh document, a fresh frame script, then the frame's and the iframe's `load` events.</p>
 */

const REPO = resolve(__dirname, '..', '..', '..');
const KIT = join(REPO, 'shared', 'gate-kit');

const lf = (text: string): string => text.replace(/\r\n/g, '\n');

/** A kit file as the builder embeds it. */
export const kitFile = (name: string): string => lf(readFileSync(join(KIT, name), 'utf8'));

/** A page the builder wrote, committed beside the tests (`TheExtensionRunsThePagesTheBuilderWritesTests` keeps it current). */
export const builtPage = (name: string): string => lf(readFileSync(join(REPO, 'src_vs_code', 'src', 'test', 'fixtures', name), 'utf8'));

/**
 * The bodies of a document's inline scripts. The pages come from the builder, which writes exactly `<script>` and `</script>`;
 * this reads them, it filters nothing (so no tag pattern of a sanitizer is needed here).
 */
export const inlineScripts = (html: string): string[] => {
  const bodies: string[] = [];
  let start = html.indexOf('<script>');
  while (start >= 0) {
    const end = html.indexOf('</script>', start);
    if (end < 0) {
      break;
    }
    bodies.push(html.slice(start + '<script>'.length, end));
    start = html.indexOf('<script>', end);
  }
  return bodies;
};

type Listener = (event: Record<string, unknown>) => void;

/** What a script sees as `window`: its listeners, its parent, and how big it is. */
export class FakeWindow {
  parent: unknown;
  innerWidth = 1200;
  innerHeight = 800;
  private readonly listeners = new Map<string, Listener[]>();
  /** What `ResizeObserver` was given: called when the observed content changes its size. */
  private readonly observers: (() => void)[] = [];
  private readonly timers: (() => void)[] = [];
  readonly ResizeObserver: unknown;

  constructor(parent?: unknown) {
    this.parent = parent ?? this;
    const observers = this.observers;
    this.ResizeObserver = class {
      constructor(private readonly callback: () => void) {}
      observe(): void { observers.push(this.callback); }
    };
  }

  addEventListener(type: string, listener: Listener): void {
    this.listeners.set(type, [...(this.listeners.get(type) ?? []), listener]);
  }

  /** An element that paints nothing of its own, with no ::before or ::after. */
  getComputedStyle(): Record<string, string> {
    return { position: 'static', display: 'block', visibility: 'visible', content: 'none', transform: 'none', backgroundImage: 'none', backgroundColor: 'transparent', boxShadow: 'none' };
  }

  setTimeout(work: () => void): void { this.timers.push(work); }

  /** Runs what waits for a later turn, and says whether anything did. */
  runTimers(): boolean {
    const due = this.timers.splice(0);
    for (const work of due) { work(); }
    return due.length > 0;
  }

  /** The content changed its size with no event a script of the page took part in, as an opened fold does. */
  contentResized(): void {
    for (const callback of this.observers) { callback(); }
  }

  fire(type: string, fields: Record<string, unknown> = {}): void {
    for (const listener of this.listeners.get(type) ?? []) { listener({ type, ...fields }); }
  }
}

/** What the other side holds of a window: only `postMessage`, which queues a delivery. */
export interface Handle {
  postMessage(data: unknown, target: string): void;
}

/** A sandboxed or file: document has an opaque origin, which a message carries as this word. */
const OPAQUE = 'null';

/** One frame of the page: its document and window while loaded, and the handle the page reaches it by. */
export interface Frame {
  readonly iframe: DomElement;
  readonly handle: Handle;
  doc: DomDocument | undefined;
  win: FakeWindow | undefined;
  loaded: string | undefined;
}

/** A context with these names, and `Element` for the kit's `instanceof Element`. */
function contextOf(names: Record<string, unknown>): object {
  return createContext({ ...names, Element: DomElement });
}

/** Runs a kit file in a context — under its own file name, so coverage lands on the file. */
function run(file: string, context: object): void {
  new Script(kitFile(file), { filename: pathToFileURL(join(KIT, file)).href }).runInContext(context);
}

/** A built page, run. */
export class GateWorld {
  readonly doc: DomDocument;
  readonly win: FakeWindow;
  readonly frames: Frame[];
  /** What the page sent the window around it, when there is one. */
  readonly toHost: unknown[] = [];
  readonly hostHandle: Handle;
  fullscreen: string[] = [];
  private readonly queue: (() => void)[] = [];

  constructor(html: string, layout: 'design.js' | 'architecture.js', embedded = false) {
    const page = inlineScripts(html);
    assert.equal(page.length, 1, 'the page has the one kit script');
    assert.ok(page[0]!.includes(kitFile('viewer.js').trimEnd()), 'the page runs viewer.js as it is on disk');
    assert.ok(page[0]!.includes(kitFile(layout).trimEnd()), `the page runs ${layout} as it is on disk`);

    this.doc = new DomDocument(html);
    this.hostHandle = { postMessage: (data) => { this.toHost.push(data); } };
    this.win = new FakeWindow(embedded ? this.hostHandle : undefined);
    const root = this.doc.documentElement!;
    Object.assign(root, { requestFullscreen: async () => { this.fullscreen.push('enter'); } });
    Object.assign(this.doc, { fullscreenElement: null, exitFullscreen: async () => { this.fullscreen.push('exit'); } });
    this.frames = this.doc.querySelectorAll('.coai-pane iframe').map((iframe) => {
      const frame: Frame = {
        iframe,
        handle: { postMessage: (data) => { this.deliver(() => frame.win, data, this.parentOf(frame), OPAQUE); } },
        doc: undefined,
        win: undefined,
        loaded: undefined,
      };
      Object.assign(iframe, { contentWindow: frame.handle });

      return frame;
    });

    // In the page the layout script continues the viewer's function; here the two run in one context, so it reads the viewer's names.
    const context = contextOf({ document: this.doc, window: this.win });
    run('viewer.js', context);
    run(layout, context);
    this.settle();
  }

  /** The handle a frame holds as its `window.parent`: a message from it reaches the page from this frame's handle. */
  private readonly parents = new Map<Frame, Handle>();

  private parentOf(frame: Frame): Handle {
    let parent = this.parents.get(frame);
    if (parent === undefined) {
      parent = { postMessage: (data) => { this.deliver(() => this.win, data, frame.handle, OPAQUE); } };
      this.parents.set(frame, parent);
    }

    return parent;
  }

  private deliver(to: () => FakeWindow | undefined, data: unknown, source: unknown, origin: string): void {
    this.queue.push(() => { to()?.fire('message', { data: structuredClone(data), source, origin }); });
  }

  /** A message from the window around the page. */
  fromHost(data: unknown): void {
    this.deliver(() => this.win, data, this.hostHandle, 'vscode-webview://panel');
    this.settle();
  }

  /** A message from a frame's window after another site was loaded into it: the window is known, the origin is not. */
  fromFrameOfAnotherSite(index: number, data: unknown): void {
    this.deliver(() => this.win, data, this.frame(index).handle, 'https://example.invalid');
    this.settle();
  }

  /** A message to the page from somebody it does not know. */
  fromStranger(data: unknown): void {
    this.deliver(() => this.win, data, { postMessage() { /* nobody */ } }, OPAQUE);
    this.settle();
  }

  /** Loads every frame whose srcdoc changed, then delivers every message, until nothing moves. */
  settle(): void {
    for (let round = 0; round < 50; round++) {
      let moved = false;
      for (const frame of this.frames) {
        const srcdoc = (frame.iframe as unknown as { srcdoc?: string }).srcdoc;
        if (srcdoc !== undefined && srcdoc !== frame.loaded) {
          this.load(frame, srcdoc);
          moved = true;
        }
      }
      while (this.queue.length > 0) {
        this.queue.shift()!();
        moved = true;
      }
      for (const win of [this.win, ...this.frames.map((frame) => frame.win)]) {
        moved = (win?.runTimers() ?? false) || moved;
      }
      if (!moved) {
        return;
      }
    }
    assert.fail('the page and its frames never settled');
  }

  private load(frame: Frame, srcdoc: string): void {
    const scripts = inlineScripts(srcdoc);
    assert.deepEqual(scripts, [kitFile('frame.js')], 'a frame runs frame.js as it is on disk, and nothing else');
    frame.loaded = srcdoc;
    frame.doc = new DomDocument(srcdoc);
    Object.assign(frame.doc, { styleSheets: [] });
    Object.assign(frame.doc.documentElement!.style, { setProperty() { /* the layout width: nothing is laid out here */ } });
    Object.assign(frame.doc.body!.style, { setProperty() { /* the same for the nominal height */ } });
    frame.win = new FakeWindow(this.parentOf(frame));
    run('frame.js', contextOf({ document: frame.doc, window: frame.win }));
    frame.win.fire('load');
    this.doc.dispatch('load', frame.iframe);
  }

  /** The frame of the pane at `index`. */
  frame(index: number): Frame { return this.frames[index]!; }

  click(element: DomElement, fields: Record<string, unknown> = {}): void {
    this.doc.dispatch('click', element, fields);
    this.settle();
  }

  /** An event at an element of the page. */
  at(element: DomElement, type: string, fields: Record<string, unknown> = {}): void {
    this.doc.dispatch(type, element, fields);
    this.settle();
  }

  /** An event at an element inside a frame. */
  inFrame(index: number, element: DomElement, type: string, fields: Record<string, unknown> = {}): void {
    this.frame(index).doc!.dispatch(type, element, fields);
    this.settle();
  }

  one(selector: string): DomElement {
    const found = this.doc.querySelector(selector);
    assert.ok(found !== null, `the page has ${selector}`);

    return found;
  }
}
