// The report of one item of the Plans page (v2 epoch 4 E5 s2 t3): the gates and rounds, the counts of cons and consask, the role jobs, the execution time, the sizes, and — for a story — its
// dod items; the errors of the validator for any item. Every number is the server's: a story (the unit of work) shows its own events and a parent shows the numbers the server computed for it AND everything
// below it (`rollup`), so this file adds nothing and a number that was not recorded is a dash. A text from a plan is set with `textContent`, never read as markup.
import { DASH, duration, isUnit, nameOf, statusWord, type Item, type Totals } from './planModel';

const PARTIAL = 'partial';

function node(doc: Document, tag: string, text: string, className = ''): HTMLElement {
  const made = doc.createElement(tag);
  made.textContent = text;
  if (className.length > 0) {
    made.className = className;
  }

  return made;
}

/** One term and its value in a definition list; `note` is a word that follows the value (`partial`). */
function pair(doc: Document, list: HTMLElement, name: string, value: string, note = ''): void {
  list.appendChild(node(doc, 'dt', name));
  list.appendChild(node(doc, 'dd', note.length === 0 ? value : `${value} (${note})`));
}

const tokens = (size: Totals['sizeIn']): string => (size.known && size.tokens !== null ? String(size.tokens) : DASH);
const noteOf = (flag: boolean): string => (flag ? PARTIAL : '');

/** The numbers of a set of events. A parent's `partial` is shown beside the heading of the numbers by the caller. */
function numbers(doc: Document, totals: Totals): HTMLElement {
  const list = doc.createElement('dl');
  list.className = 'coai-report__numbers';
  pair(doc, list, 'Gates run', String(totals.gates));
  pair(doc, list, 'Rounds', String(totals.rounds));
  pair(doc, list, 'Consultations (cons)', String(totals.cons));
  pair(doc, list, 'Questions (consask)', String(totals.consask));
  pair(doc, list, 'Role jobs', `${totals.roleJobs.count}, ${totals.roleJobs.succeeded} succeeded`);
  pair(doc, list, 'Execution time', duration(totals.wallSeconds, totals.firstUtc), noteOf(totals.wallPartial));
  pair(doc, list, 'Tokens in', tokens(totals.sizeIn), noteOf(totals.sizeIn.partial));
  pair(doc, list, 'Tokens out', tokens(totals.sizeOut), noteOf(totals.sizeOut.partial));

  return list;
}

/** The status of an item in words: its status, what differs from the declared one, "not gated", "not reviewed" and the server's reason. */
export function statusLine(item: Item): string {
  const flags: readonly (readonly [boolean, string])[] = [
    [item.statusMismatch === true, `declared ${item.declaredStatus ?? DASH}`],
    [item.notGated === true, 'not gated'],
    [item.notReviewed === true, 'not reviewed'],
  ];
  const head = [`Status: ${statusWord(item.status)}`, ...flags.filter(([on]) => on).map(([, words]) => words)].join(', ');
  const reason = item.statusReason ?? '';

  return reason.length > 0 ? `${head}. ${reason}` : head;
}

/** A heading and a list of lines — or nothing when there are no lines. */
function listOf(doc: Document, heading: string, lines: readonly string[]): HTMLElement[] {
  if (lines.length === 0) {
    return [];
  }
  const section = doc.createElement('div');
  section.appendChild(node(doc, 'h3', heading));
  const list = doc.createElement('ul');
  for (const line of lines) {
    list.appendChild(node(doc, 'li', line));
  }
  section.appendChild(list);

  return [section];
}

function details(doc: Document, item: Item): HTMLElement[] {
  return [
    ...listOf(doc, 'Definition of done', (item.dod ?? []).map((one) => `${one.id}: ${one.item}`)),
    ...listOf(doc, 'Errors of the validator', item.errors.map((one) => `${one.code}: ${one.message}`)),
    ...listOf(doc, 'Notes of the validator', item.notes),
  ];
}

/** The heading of the numbers: a story's are its own; a parent's cover everything below it, and a partial one says so. */
function headingOf(item: Item, totals: Totals): string {
  const base = isUnit(item) ? 'Numbers' : 'Numbers of this item and every item below it';

  return totals.partial && !isUnit(item) ? `${base} (${PARTIAL})` : base;
}

/** The report of `item`, as one element: a heading, the status, the numbers (the item's own events for a story, the item and everything below it for a parent), its dod items and its errors. */
export function reportOf(doc: Document, item: Item): HTMLElement {
  const root = doc.createElement('section');
  root.className = 'coai-report';
  root.setAttribute('aria-label', `Report of ${nameOf(item)}`);
  root.appendChild(node(doc, 'h2', nameOf(item)));
  root.appendChild(node(doc, 'p', item.path, 'coai-report__path'));
  root.appendChild(node(doc, 'p', statusLine(item)));
  const totals = isUnit(item) ? item.report : item.rollup;
  root.appendChild(node(doc, 'h3', headingOf(item, totals)));
  root.appendChild(numbers(doc, totals));
  for (const part of details(doc, item)) {
    root.appendChild(part);
  }

  return root;
}
