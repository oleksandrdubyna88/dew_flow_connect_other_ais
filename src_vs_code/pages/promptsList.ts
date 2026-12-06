// One tab of the Prompts and Commands page (v2 epoch 4 E4 s3 t1): the facet chips above the kit's DataTable. The chips give a predicate, the table gets the rows that pass it, and the
// table's own text search works on those rows, so a chip and a search text work together. A row is opened by a click, or by Enter on it (each row of the table is made focusable).
import { createDataTable, type DataColumn } from '@oleksandrdubyna88/vscode-webview-kit/components';
import { createFacetChips, type FacetGroup } from './facetChips';
import type { Row } from './promptsRows';

/** The facets a chip filters by, in the order of the owner's list: `chat` is the page's own, `overridden` is computed from the source of a row. */
const FACETS = ['gates', 'review', 'documents', 'cons', 'consask', 'chat', 'roles', 'coder'];
const OVERRIDDEN = 'overridden';

export const GROUPS: readonly FacetGroup[] = [
  { id: 'facet', label: 'Facet', values: FACETS.map((value) => ({ value, label: value })) },
  { id: 'state', label: 'State', values: [{ value: OVERRIDDEN, label: OVERRIDDEN }] },
];

const COLUMNS: readonly DataColumn<Row>[] = [
  { key: 'name', header: 'Name', value: (row) => row.title },
  { key: 'facet', header: 'Facet', value: (row) => row.facet },
  { key: 'source', header: 'Source', value: (row) => row.source },
  { key: 'bytes', header: 'Bytes', value: (row) => row.bytes, align: 'end' },
  // Tokens are an estimate (bytes / 4), and the cell says so with its sign.
  { key: 'tokens', header: 'Tokens (estimate)', value: (row) => row.tokens, format: (value) => `~${String(value)}`, align: 'end' },
  { key: 'long', header: 'Long', value: (row) => (row.long ? 1 : 0), format: (value) => (value === 1 ? 'long' : '') },
];

const ROW_SELECTOR = 'tr[data-kit-row]';

export interface ListView {
  readonly root: HTMLElement;
  /** New rows, and the sentence of the failure that left the tab with none (or with fewer than it should have). */
  setRows(rows: readonly Row[], problem: string): void;
}

const facetsOf = (row: Row): Readonly<Record<string, readonly string[]>> => ({ facet: [row.facet], state: row.source === 'override' ? [OVERRIDDEN] : [] });

/** The row the table's element belongs to, when it is a row of the body. */
function rowIndexOf(target: EventTarget | null): number {
  return Number((target as Element | null)?.closest(ROW_SELECTOR)?.getAttribute('data-kit-row') ?? -1);
}

/** A row opens on a click and on Enter; a row is made focusable after every change of what the table shows. */
function listenToRows(table: HTMLElement, rowAt: (index: number) => Row | undefined, open: (row: Row) => void): () => void {
  const opens = (target: EventTarget | null): void => {
    const row = rowAt(rowIndexOf(target));
    if (row !== undefined) {
      open(row);
    }
  };
  const focusable = (): void => {
    for (const row of table.querySelectorAll(ROW_SELECTOR)) {
      row.setAttribute('tabindex', '0');
    }
  };
  table.addEventListener('click', (event) => { opens(event.target); focusable(); });
  table.addEventListener('keydown', (event) => { if (event.key === 'Enter') { opens(event.target); } });
  table.addEventListener('input', focusable);

  return focusable;
}

export function createList(doc: Document, name: string, open: (row: Row) => void): ListView {
  let all: readonly Row[] = [];
  let shown: readonly Row[] = [];
  const table = createDataTable(doc, {
    label: name, columns: COLUMNS, rows: shown, search: { label: `Search the ${name.toLowerCase()}` }, emptyText: 'No row matches.',
    sort: { key: 'bytes', direction: 'descending' },
  });
  const focusable = listenToRows(table.root, (index) => shown[index], open);
  const chips = createFacetChips({
    doc, label: `${name} by facet`, groups: GROUPS, rows: all, facetsOf,
    onChange: (keep) => { shown = all.filter(keep); table.setRows(shown); focusable(); },
  });
  const problem = doc.createElement('p');
  problem.className = 'coai-page__failed';
  problem.setAttribute('role', 'alert');
  problem.hidden = true;
  const root = doc.createElement('div');
  for (const part of [problem, chips.root, table.root]) {
    root.appendChild(part);
  }
  // Nothing to draw until the host has answered, and nothing to draw when it had no rows: a sentence says why, never an empty table.
  const drawn = (has: boolean): void => { chips.root.hidden = !has; table.root.hidden = !has; };
  drawn(false);

  return {
    root,
    setRows: (rows, sentence) => {
      all = rows;
      chips.setRows(rows);
      shown = rows.filter(chips.keep);
      table.setRows(shown);
      focusable();
      problem.textContent = sentence;
      problem.hidden = sentence === '';
      drawn(rows.length > 0);
    },
  };
}
