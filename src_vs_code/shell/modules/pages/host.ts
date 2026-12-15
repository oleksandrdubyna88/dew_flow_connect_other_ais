// The page host (v2 epoch 4 E4 s1 t2; the pages became tabs of the Settings page in research/PLAN_settings_tabs.md): the list of the pages and the check of every message a page posts. It imports
// nothing at run time and never names `vscode`, so what it does is something a test runs, and a page's handler is the only code in the module that knows what a page is for. It makes no panel
// and no html: the Settings page shows the pages, and this host only hears them.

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

export class PageHost {
  constructor(private readonly log: (message: string, error: unknown) => void, private readonly pages: readonly PageDefinition[]) {}

  /** The ids a page may be heard by, in the order of the list. */
  legalIds(): readonly string[] {
    return this.pages.map((page) => page.id);
  }

  private find(id: unknown): PageDefinition | undefined {
    return typeof id === 'string' ? this.pages.find((page) => page.id === id) : undefined;
  }

  /**
   * What a page posted: heard only when the page is on the list and the message is a legal one of its definition (an object whose `type` is its own, with exactly its fields, each of its kind). Anything else
   * does nothing. A handler that fails is logged and the page is told only {@link FAILED_TEXT}. `send` is how the page is answered.
   */
  async hear(id: unknown, raw: unknown, send: (answer: PageMessage) => void): Promise<void> {
    const heard = this.accepted(id, raw);
    if (heard !== undefined) {
      await this.run(heard.page, heard.message, send);
    }
  }

  private accepted(id: unknown, raw: unknown): { readonly page: PageDefinition; readonly message: PageMessage } | undefined {
    const page = this.find(id);
    const message = page === undefined ? undefined : checkMessage(page.messages, raw);

    return page === undefined || message === undefined ? undefined : { page, message };
  }

  private async run(page: PageDefinition, message: PageMessage, send: (answer: PageMessage) => void): Promise<void> {
    try {
      await page.handle(message, send);
    } catch (error) {
      this.log(`the page ${page.id} failed on a ${String(message.type)} message`, error);
      send({ type: 'failed', text: FAILED_TEXT });
    }
  }
}
