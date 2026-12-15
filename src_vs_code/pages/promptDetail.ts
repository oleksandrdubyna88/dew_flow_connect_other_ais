// The open row of the Prompts and Commands page (v2 epoch 4 E4 s3 t1, t2): the text the server uses, as TEXT; for a prompt the server calls editable an editor with Save and Restore;
// for everything else the server's reason and nothing to press but Copy (a chat preset also gets a button to its setting). The page decides nothing about what may be written: it
// posts the id and the text, and the host asks the server again and refuses what the server did not call editable. The cap is the SERVER's (`overrideCapBytes` of its answer, the most it reads of
// an override file) and it is checked here too, so a text the server would not read posts nothing and the override in force stays.
import { isRecord, keyOf, promptKey, type Row } from './promptsRows';

const BYTES_PER_KIB = 1024;

/** What Save says when the server's answer named no cap: nothing is written that the server might not read. */
export const NO_CAP = 'The server did not say how large an override it reads, so nothing was saved: update the server.';

export type Post = (message: Readonly<Record<string, unknown>>) => void;

/** Keeps something across a repaint of the Settings document (`Connection.save`): written the moment it is known, never later. */
export type Remember = (record: Readonly<Record<string, unknown>>) => void;

/** Said under the box while the text in it is not the text the server uses. */
export const DRAFT_NOTE = 'This text is not saved yet. Save keeps it; Cancel puts back the text the server uses.';

export interface Detail {
  readonly root: HTMLElement;
  /** Opens a row, or closes the pane for `undefined`. */
  show(row: Row | undefined): void;
  /** The key of the open row, or empty. */
  openKey(): string;
  /** A line under the buttons: what happened to the last press. */
  say(text: string): void;
  /** What an earlier mount kept (`{ open, draft }`): the open row and its unsaved text. Draws nothing — the row is drawn when the host's data arrives. */
  restore(saved: unknown): void;
  /** Whether there is text in the box that the host has not confirmed as saved. */
  hasDraft(): boolean;
  /** The host confirmed the submission `ref` (a Save or a Restore this page posted): the draft of the row it was for is dropped when the box still holds what it sent. True when a draft was dropped. */
  confirmed(ref: string): boolean;
  /** The host answered the submission `ref` without confirming it (a refusal): nothing is dropped, the submission is no longer waited for. */
  settled(ref: string): void;
}

/** The bytes of a text as UTF-8: one to four for each character. */
export function utf8Length(value: string): number {
  let bytes = 0;
  for (const character of value) {
    bytes += widthOf(character.codePointAt(0));
  }

  return bytes;
}

/** The UTF-8 width of a code point: one byte below 0x80, two below 0x800, three below 0x10000, else four. */
const widthOf = (code: number | undefined): number => 1 + [0x80, 0x800, 0x10000].filter((limit) => (code ?? 0) >= limit).length;

/** The sentence for a text above the server's cap, naming the size and the cap. */
export const overCap = (bytes: number, capBytes: number): string =>
  `The text is ${(bytes / BYTES_PER_KIB).toFixed(1)} KiB; the server reads an override of at most ${capBytes / BYTES_PER_KIB} KiB. Nothing was saved, and the text it uses now stays.`;

/** Why this many bytes may not be saved under this cap, or empty when they may. */
export function capRefusal(bytes: number, capBytes: number | undefined): string {
  if (capBytes === undefined) {
    return NO_CAP;
  }

  return bytes > capBytes ? overCap(bytes, capBytes) : '';
}

function made<K extends keyof HTMLElementTagNameMap>(doc: Document, tag: K, className: string, text?: string): HTMLElementTagNameMap[K] {
  const element = doc.createElement(tag);
  element.className = className;
  if (text !== undefined) {
    element.textContent = text;
  }

  return element;
}

function button(doc: Document, label: string, press: () => void): HTMLButtonElement {
  const one = made(doc, 'button', 'coai-detail__button', label);
  one.setAttribute('type', 'button');
  one.addEventListener('click', press);

  return one;
}

/** The text of the row: a box to edit for an editable prompt, a block to read for the rest. Either way it is set as text, never as markup. */
function textOf(doc: Document, row: Row, draft: string | undefined): HTMLTextAreaElement | HTMLElement {
  if (!row.editable) {
    return made(doc, 'pre', 'coai-detail__text', row.text);
  }
  const box = made(doc, 'textarea', 'coai-detail__box');
  box.setAttribute('aria-label', `Text of ${row.title}`);
  box.value = draft ?? row.text;

  return box;
}

/** The cap the server stated in its last answer, asked at the moment of the Save. */
export type CapOf = () => number | undefined;

/** What Save does with the text in the box: refuse it above the server's cap (posting nothing), restore on an empty one, else save. */
function saveOf(row: Row, box: HTMLTextAreaElement | HTMLElement, post: Post, say: (text: string) => void, capOf: CapOf): () => void {
  return () => {
    const typed = (box as HTMLTextAreaElement).value;
    const refused = typed.trim() === '' ? '' : capRefusal(utf8Length(typed), capOf());
    if (refused !== '') {
      say(refused);
    } else if (typed.trim() === '') {
      post({ type: 'restore', id: row.id });
    } else {
      post({ type: 'save', id: row.id, text: typed });
    }
  };
}

/** The buttons of a row: Copy for every row, Save and Restore for an editable prompt, the setting for a chat preset. */
function actionsOf(doc: Document, row: Row, box: HTMLTextAreaElement | HTMLElement, post: Post, say: (text: string) => void, capOf: CapOf, cancel: () => void): HTMLElement {
  const actions = made(doc, 'div', 'coai-detail__actions');
  actions.appendChild(button(doc, 'Copy', () => { post({ type: 'copy', kind: row.kind, id: row.id }); }));
  if (row.editable) {
    actions.appendChild(button(doc, 'Save', saveOf(row, box, post, say, capOf)));
    actions.appendChild(button(doc, 'Cancel', cancel));
    actions.appendChild(button(doc, 'Restore', () => { post({ type: 'restore', id: row.id }); }));
  }
  if (row.kind === 'chat') {
    actions.appendChild(button(doc, 'Open the setting', () => { post({ type: 'openSetting' }); }));
  }

  return actions;
}

/** The lines that say what the row is and why it may not be edited. */
function factsOf(doc: Document, row: Row): HTMLElement[] {
  const facts = [made(doc, 'div', 'coai-detail__title', `${row.title} (${row.id})`)];
  if (!row.editable) {
    facts.push(made(doc, 'p', 'coai-detail__reason', `Read-only: ${row.reason}`));
  }
  if (row.refused !== '') {
    facts.push(made(doc, 'p', 'coai-detail__reason', `The server does not use the override file: ${row.refused}`));
  }

  return facts;
}

/** Below an override, the shipped text it replaces. */
function shippedOf(doc: Document, row: Row): HTMLElement[] {
  return row.source === 'override' ? [made(doc, 'div', 'coai-detail__title', 'Shipped text'), made(doc, 'pre', 'coai-detail__text', row.shipped)] : [];
}

/** The text a draft is kept as: an open row's key, and what was typed. */
interface Draft {
  readonly key: string;
  readonly text: string;
}

const textOrUndefined = (value: unknown): string | undefined => (typeof value === 'string' ? value : undefined);

/** A Save or a Restore posted and not yet answered: the row it was for, the text of the box when it was pressed, and whether anything was typed since (then its answer can no longer clear a draft). */
interface Sent {
  readonly key: string;
  readonly text: string;
  readonly typedSince?: true;
}

const isSentShape = (one: unknown): one is { readonly key: string; readonly text: string; readonly typedSince?: unknown } =>
  isRecord(one) && typeof one.key === 'string' && typeof one.text === 'string';

/** One kept submission, or undefined for a record that is not the right shape. */
function sentRecordOf(one: unknown): Sent | undefined {
  if (!isSentShape(one)) {
    return undefined;
  }

  return one.typedSince === true ? { key: one.key, text: one.text, typedSince: true } : { key: one.key, text: one.text };
}

/** The submissions an earlier mount kept, by their `ref`; a record that is not the right shape is left out. */
function sentOf(value: unknown): Map<string, Sent> {
  const kept = (isRecord(value) ? Object.entries(value) : []).map(([ref, one]): [string, Sent | undefined] => [ref, sentRecordOf(one)]);

  return new Map(kept.filter((entry): entry is [string, Sent] => entry[1] !== undefined));
}

/** The `ref` after the greatest one in use: a new mount never reuses the ref of an answer that is still to come. */
const afterRefs = (sent: ReadonlyMap<string, Sent>): number => 1 + Math.max(0, ...[...sent.keys()].map(Number).filter(Number.isFinite));

const draftOf = (open: string, text: string | undefined): Draft | undefined => (open !== '' && text !== undefined ? { key: open, text } : undefined);

/** What an earlier mount kept, read defensively: it came out of the webview's saved state. */
function savedOf(saved: unknown): { readonly open: string; readonly draft: Draft | undefined; readonly sent: Map<string, Sent> } {
  const record = isRecord(saved) ? saved : {};
  const open = textOrUndefined(record.open) ?? '';

  return { open, draft: draftOf(open, textOrUndefined(record.draft)), sent: sentOf(record.sent) };
}

/**
 * The open row. The text in the box that the host has not confirmed as saved (the draft) is written to the saved state at every input, before the handler returns, and it is dropped only by a
 * confirmation of the host (`note` for this row), by Cancel, or by opening another row — never by pressing Save, so a failed Save keeps it.
 */
class DetailPane implements Detail {
  readonly root: HTMLElement;
  private readonly note: HTMLElement;
  private open = '';
  private draft: Draft | undefined;
  /** Each Save or Restore pressed and not yet answered, by the `ref` the host echoes: its confirmation clears the draft of ITS row, and only when nothing was typed since the press and the box still holds exactly the text it sent. */
  private sent = new Map<string, Sent>();
  private next = 1;

  constructor(private readonly doc: Document, private readonly post: Post, private readonly capOf: CapOf, private readonly remember: Remember) {
    this.root = made(doc, 'div', 'coai-detail');
    this.root.hidden = true;
    this.note = made(doc, 'p', 'coai-detail__note');
    this.note.setAttribute('role', 'status');
  }

  readonly say = (text: string): void => { this.note.textContent = text; };

  openKey(): string {
    return this.open;
  }

  hasDraft(): boolean {
    return this.draft !== undefined;
  }

  restore(saved: unknown): void {
    const kept = savedOf(saved);
    this.open = kept.open;
    this.draft = kept.draft;
    this.sent = kept.sent;
    this.next = afterRefs(kept.sent);
  }

  /** The host confirmed the submission `ref`. The draft goes only if it is the draft of that submission's row, nothing was typed since the press, and it is still what was submitted: what was typed after the press stays, and another row's confirmation touches nothing. */
  confirmed(ref: string): boolean {
    const had = this.isDraftOf(this.sent.get(ref));
    this.settled(ref);
    if (had) {
      this.drop();
    }

    return had;
  }

  private isDraftOf(one: Sent | undefined): boolean {
    return one !== undefined && one.typedSince !== true && this.holds(one);
  }

  private holds(one: Sent): boolean {
    return this.draft?.key === one.key && this.draft.text === one.text;
  }

  /** Something was typed: no submission pressed before it can clear the draft any more, even if the text comes back to what it sent (a late answer would throw away a newer edit). */
  private typed(): void {
    if ([...this.sent.values()].some((one) => one.typedSince !== true)) {
      this.sent = new Map([...this.sent].map(([ref, one]): [string, Sent] => [ref, { ...one, typedSince: true }]));
      this.keepSent();
    }
  }

  settled(ref: string): void {
    if (this.sent.delete(ref)) {
      this.keepSent();
    }
  }

  private keepSent(): void {
    this.remember({ sent: this.sent.size === 0 ? null : Object.fromEntries(this.sent) });
  }

  show(row: Row | undefined): void {
    const key = row === undefined ? '' : keyOf(row);
    this.settle(key);
    this.root.textContent = '';
    this.root.hidden = row === undefined;
    if (row !== undefined) {
      this.draw(row, key);
    }
  }

  private drop(): void {
    if (this.draft !== undefined) {
      this.draft = undefined;
      this.remember({ draft: null });
    }
  }

  /** Another row (or none) than the one the draft belongs to drops the draft; a new open row is kept. */
  private settle(key: string): void {
    if (this.draft !== undefined && this.draft.key !== key) {
      this.drop();
    }
    if (key !== this.open) {
      this.open = key;
      this.remember({ open: key });
    }
  }

  private draw(row: Row, key: string): void {
    const box = textOf(this.doc, row, this.draft?.text);
    if (row.editable) {
      this.watch(box as HTMLTextAreaElement, key);
    }
    const cancel = (): void => { this.drop(); (box as HTMLTextAreaElement).value = row.text; this.say(''); };
    for (const part of [...factsOf(this.doc, row), box, actionsOf(this.doc, row, box, this.submitting(box), this.say, this.capOf, cancel), this.note, ...shippedOf(this.doc, row)]) {
      this.root.appendChild(part);
    }
    this.tell();
  }

  /** The post of this row's buttons: a Save or a Restore gets a `ref` and notes the row and the text it was pressed with, so its own answer can tell whether the person has typed since, and no other answer can be taken for it. */
  private submitting(box: HTMLTextAreaElement | HTMLElement): Post {
    return (message) => {
      if (message.type === 'save' || message.type === 'restore') {
        const ref = String(this.next++);
        this.sent.set(ref, { key: promptKey(String(message.id)), text: (box as HTMLTextAreaElement).value });
        this.keepSent();
        this.post({ ...message, ref });

        return;
      }
      this.post(message);
    };
  }

  /** Every input is a draft, kept before the handler returns. */
  private watch(box: HTMLTextAreaElement, key: string): void {
    box.addEventListener('input', () => {
      this.draft = { key, text: box.value };
      this.typed();
      this.remember({ open: key, draft: box.value });
      this.say(DRAFT_NOTE);
    });
  }

  private tell(): void {
    this.say(this.draft === undefined ? '' : DRAFT_NOTE);
  }
}

export const createDetail = (doc: Document, post: Post, capOf: CapOf, remember: Remember): Detail => new DetailPane(doc, post, capOf, remember);
