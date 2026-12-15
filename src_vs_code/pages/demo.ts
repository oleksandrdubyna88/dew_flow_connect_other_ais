// A small page that exists to be RUN by a test (v2 epoch 4 E4 s1 t3): the kit's `DataTable` filtered by the facet chips, built the way a real page builds it. It is bundled to
// `dist/test-pages/demo.js` (a row of `scripts/bundle-entries.json`), is not in the list of pages and is not in the package. `src/test/facetChips.test.ts` runs the bundle, and
// then runs it again with the line that gives the table its filtered rows taken out, and the same assertions must fail.
import { createDataTable } from '@oleksandrdubyna88/vscode-webview-kit/components';
import { register, type Connection } from './connect';
import { createFacetChips } from './facetChips';

interface Row {
  readonly name: string;
  readonly facets: readonly string[];
  readonly overridden: boolean;
  readonly bytes: number;
}

const ROWS: readonly Row[] = [
  { name: 'gate plan', facets: ['gates'], overridden: false, bytes: 4000 },
  { name: 'gate code', facets: ['gates'], overridden: true, bytes: 5200 },
  { name: 'review security', facets: ['review'], overridden: false, bytes: 900 },
  { name: 'review tests', facets: ['review'], overridden: true, bytes: 1100 },
  { name: 'both lists', facets: ['gates', 'review'], overridden: false, bytes: 300 },
  { name: 'document gate', facets: ['documents'], overridden: false, bytes: 2500 },
];

function mount(root: HTMLElement, connection: Connection): void {
  const table = createDataTable(document, {
    label: 'Demo prompts',
    columns: [
      { key: 'name', header: 'Name', value: (row: Row) => row.name },
      { key: 'facet', header: 'Facet', value: (row: Row) => row.facets.join(', ') },
      { key: 'bytes', header: 'Bytes', value: (row: Row) => row.bytes, align: 'end' },
    ],
    rows: ROWS,
    search: { label: 'Search the demo prompts' },
    emptyText: 'No prompt matches.',
  });
  const chips = createFacetChips({
    doc: document,
    label: 'Facets',
    groups: [
      { id: 'facet', label: 'Facet', values: [{ value: 'gates', label: 'gates' }, { value: 'review', label: 'review' }, { value: 'documents', label: 'documents' }] },
      { id: 'state', label: 'State', values: [{ value: 'overridden', label: 'overridden' }] },
    ],
    rows: ROWS,
    facetsOf: (row) => ({ facet: row.facets, state: row.overridden ? ['overridden'] : [] }),
    onChange: (keep) => { table.setRows(ROWS.filter(keep)); },
  });
  root.appendChild(chips.root);
  root.appendChild(table.root);
  connection.post({ type: 'ready' });
}

register(window, 'demo', { mount });
