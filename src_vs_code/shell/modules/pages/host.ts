// The page host (v2 epoch 4 E4 s1 t2): one panel for each page id, the content policy of its html, and the check of every message a page posts. It imports nothing at
// run time and never names `vscode` — the editor's own objects arrive through `HostPorts` — so what it does is something a test runs, and a page's handler is the only
// code in the module that knows what a page is for.
import { pageHtml } from './pageHtml';

/** The kind of one field of a message a page may post. Every field of a message is required; a string has a cap in characters. */
export type FieldSpec =
  | { readonly kind: 'string'; readonly max: number }
  | { readonly kind: 'number' }
  | { readonly kind: 'boolean' };

/** The fields of one message type, by name. */
export type MessageSpec = Readonly<Record<string, FieldSpec>>;

/** What a handler is told: the message, after the host has checked it, and a way to answer the page. */
export type PageMessage = Readonly<Record<string, unknown>>;

/** One page of the extension: its id (also the name of its bundle, `dist/pages/<id>.js`), its title, the messages it may post and what the host does with each. */
export interface PageDefinition {
  readonly id: string;
  readonly title: string;
  /** Message type → its fields. A type that is not here, and a field that is not named, does nothing. */
  readonly messages: Readonly<Record<string, MessageSpec>>;
  readonly handle: (message: PageMessage, send: (message: PageMessage) => void) => void | Promise<void>;
}

/** What the host needs of a webview's address. */
export interface UriLike {
  toString(): string;
}

export interface Subscription {
  dispose(): void;
}

/** What the host needs of a panel. */
export interface PanelLike {
  title: string;
  readonly webview: {
    html: string;
    options: unknown;
    readonly cspSource: string;
    asWebviewUri(uri: UriLike): UriLike;
    onDidReceiveMessage(listener: (message: unknown) => unknown): Subscription;
    postMessage(message: unknown): PromiseLike<boolean>;
  };
  reveal(): void;
  dispose(): void;
  onDidDispose(listener: () => unknown): Subscription;
}

/** The editor, as the host uses it: the module's `index.ts` fills it with the real one, a test with a fake. */
export interface HostPorts {
  /** A new panel of the one view type, with the page's title and the options of {@link HostPorts.options}. */
  createPanel(title: string): PanelLike;
  /** The webview options every page panel has (scripts on, the one folder of the pages as the only local resource root). */
  options(): unknown;
  /** An address inside the folder of the pages: `<name>` of `dist/pages`. */
  inPages(name: string): UriLike;
  /** A fresh nonce for one html. */
  nonce(): string;
  /** Where a failure of a handler is written; the page is only told that it failed. */
  log(message: string, error: unknown): void;
}

/** The sentence a page is given when a handler failed; the detail goes to the log, never to the page. */
export const FAILED_TEXT = 'This page could not finish that request.';

const isPlainObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

const holdsString = (value: unknown, max: number): boolean => typeof value === 'string' && value.length <= max;
const holdsNumber = (value: unknown): boolean => typeof value === 'number' && Number.isFinite(value);
const holdsBoolean = (value: unknown): boolean => typeof value === 'boolean';

function fieldHolds(spec: FieldSpec, value: unknown): boolean {
  return spec.kind === 'string' ? holdsString(value, spec.max) : spec.kind === 'number' ? holdsNumber(value) : holdsBoolean(value);
}

/** The message as an object, when its `type` is an own type of `messages`. (`Object.hasOwn`: a type named `constructor` or `__proto__` is not a type.) */
function typed(messages: Readonly<Record<string, MessageSpec>>, raw: unknown): Record<string, unknown> | undefined {
  return isPlainObject(raw) && typeof raw.type === 'string' && Object.hasOwn(messages, raw.type) ? raw : undefined;
}

/** The fields of `spec`, each read from `message` and each of its kind, and no other field: the message copied field by field, else `undefined`. */
function fieldsOf(spec: MessageSpec, message: Record<string, unknown>): PageMessage | undefined {
  const fields = Object.entries(spec);
  const named = Object.keys(message).filter((name) => name !== 'type');
  const holds = named.every((name) => Object.hasOwn(spec, name)) && fields.every(([name, field]) => fieldHolds(field, message[name]));

  return holds ? { type: message.type, ...Object.fromEntries(fields.map(([name]) => [name, message[name]])) } : undefined;
}

/**
 * The message when it is a legal one of the page, else `undefined`: an object whose `type` is an own type of `messages`, with exactly the fields of that type, each of its
 * kind. A message is copied field by field, so what the handler gets holds nothing the check did not read.
 */
export function checkMessage(messages: Readonly<Record<string, MessageSpec>>, raw: unknown): PageMessage | undefined {
  const message = typed(messages, raw);

  return message === undefined ? undefined : fieldsOf(messages[String(message.type)] as MessageSpec, message);
}

/** The state a page keeps with the editor (`setState`), by which a panel is taken over after a reload. */
export interface PageState {
  readonly page: string;
}

export class PageHost {
  private readonly open = new Map<string, PanelLike>();

  constructor(private readonly ports: HostPorts, private readonly pages: readonly PageDefinition[]) {}

  /** The ids a page may be opened by, in the order of the list. */
  legalIds(): readonly string[] {
    return this.pages.map((page) => page.id);
  }

  private find(id: unknown): PageDefinition | undefined {
    return typeof id === 'string' ? this.pages.find((page) => page.id === id) : undefined;
  }

  /** Opens the page, or shows it again when it is open. An id that is not on the list is refused with the ids that are. */
  openPage(id: unknown): void {
    const page = this.find(id);
    if (page === undefined) {
      throw this.refused(id);
    }
    const shown = this.open.get(page.id);
    if (shown !== undefined) {
      shown.reveal();

      return;
    }
    this.adopt(this.ports.createPanel(page.title), page);
  }

  private refused(id: unknown): Error {
    const named = typeof id === 'string' && id !== '' ? `"${id.slice(0, 40)}"` : 'no page id';

    return new Error(`ConnectOtherAIs: ${named} is not a page of this extension; legal pages: ${this.legalIds().join(', ')}`);
  }

  /** Takes over a panel the editor restored, by the page its state names; a panel with no legal page is closed. */
  restore(panel: PanelLike, state: unknown): void {
    const page = this.find(isPlainObject(state) ? state.page : undefined);
    if (page === undefined || this.open.has(page.id)) {
      panel.dispose();

      return;
    }
    panel.webview.options = this.ports.options();
    panel.title = page.title;
    this.adopt(panel, page);
  }

  private adopt(panel: PanelLike, page: PageDefinition): void {
    this.open.set(page.id, panel);
    const nonce = this.ports.nonce();
    panel.webview.html = pageHtml({
      page,
      nonce,
      script: panel.webview.asWebviewUri(this.ports.inPages(`${page.id}.js`)).toString(),
      kitStyles: panel.webview.asWebviewUri(this.ports.inPages('kit.css')).toString(),
      pageStyles: panel.webview.asWebviewUri(this.ports.inPages('pages.css')).toString(),
    });
    const heard = panel.webview.onDidReceiveMessage((raw) => this.hear(panel, page, raw));
    const gone = panel.onDidDispose(() => {
      if (this.open.get(page.id) === panel) {
        this.open.delete(page.id);
      }
      heard.dispose();
      gone.dispose();
    });
  }

  private async hear(panel: PanelLike, page: PageDefinition, raw: unknown): Promise<void> {
    const message = checkMessage(page.messages, raw);
    if (message === undefined) {
      return;
    }
    const send = (answer: PageMessage): void => { void panel.webview.postMessage(answer); };
    try {
      await page.handle(message, send);
    } catch (error) {
      this.ports.log(`the page ${page.id} failed on a ${String(message.type)} message`, error);
      send({ type: 'failed', text: FAILED_TEXT });
    }
  }
}
