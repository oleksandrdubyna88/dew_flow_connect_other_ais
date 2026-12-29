// The Plans page (v2 epoch 4 E5 s2 t2): every plan as a tree — feature, epoch, epic, story (the last level) — with a status, its progress, its complexity and the security mark, on the kit's DataTable
// and the facet chips of E4. The host (`src/plansPageHost.ts`) finds the plans and runs `coai-mcp --plan-tree`; this page only shows what it is sent and says three things to it: `ready`,
// which plan to show, and "open a plan by path". The kit has no tree component in 0.2.0, so the fold is local: the table is given the rows that show, and the first cell of each is made here.
import { createDataTable, type DataTableView } from '@oleksandrdubyna88/vscode-webview-kit/components';
import { register, type Connection } from './connect';
import { createFacetChips, type FacetChipsView } from './facetChips';
import { childrenOf, depthOf, LEVELS, nameOf, progressOf, shown, startFolded, statusTone, statusWord, type Item, type Tree } from './planModel';
import { reportOf } from './planReport';

interface PlanEntry {
  readonly path: string;
  readonly label: string;
  readonly kept: boolean;
}

interface Cut {
  readonly kind: string;
  readonly limit: number;
}

const KEY = 'data-coai-key';
const STATUSES = ['open', 'in-progress', 'done'] as const;

/** Said when the server listed only the first of the validator's errors or notes (`truncated`): the reports of the items do not show them all. */
const TRUNCATED = 'The plan has more errors or notes than the server lists, so the reports of the items show only the first of them.';

/** What a mount is handed as saved state, read defensively: it came out of the webview's saved state, so each part is checked. */
const recordOf = (value: unknown): Record<string, unknown> => (typeof value === 'object' && value !== null ? value as Record<string, unknown> : {});
const textOf = (value: unknown): string => (typeof value === 'string' ? value : '');
const stringsOf = (value: unknown): string[] => (Array.isArray(value) ? value.filter((one): one is string => typeof one === 'string') : []);
/** The chips a person had pressed, as `{ group: [values] }`, read defensively. */
const filterOf = (value: unknown): Record<string, string[]> => Object.fromEntries(Object.entries(recordOf(value)).map(([group, values]) => [group, stringsOf(values)]));

function make(tag: string, text = '', className = ''): HTMLElement {
  const made = document.createElement(tag);
  made.textContent = text;
  made.className = className;

  return made;
}

function button(label: string, key: string): HTMLButtonElement {
  const made = make('button', label, 'coai-plans__button') as HTMLButtonElement;
  made.setAttribute('type', 'button');
  made.setAttribute(KEY, key);

  return made;
}

/** The kit's status mark (`span.kit-mark`): the glyph, hidden from a screen reader, and the word — colour is never the only signal. */
function markOf(tone: string, glyph: string, word: string): HTMLElement {
  const mark = make('span', '', `kit-mark kit-mark--${tone}`);
  const sign = make('span', glyph, 'kit-mark__glyph');
  sign.setAttribute('aria-hidden', 'true');
  mark.appendChild(sign);
  mark.appendChild(make('span', word, 'kit-mark__word'));

  return mark;
}

const GLYPHS: Readonly<Record<string, string>> = { neutral: '•', info: 'ℹ', ok: '✓', warning: '⚠' };

/** The key of the button an event came from, or empty. */
function keyOf(target: HTMLElement | null): string {
  return target?.closest(`button[${KEY}]`)?.getAttribute(KEY) ?? '';
}

/** The sentence that says the search was cut, with the limit that was met. */
export function cutSentence(cut: Cut): string {
  return cut.kind === 'depth'
    ? `The search for plans stopped at ${cut.limit} levels below the open folders; a plan deeper than that is not listed.`
    : `The search for plans stopped at ${cut.limit} plans; the others are not listed.`;
}

class PlansPage {
  private plans: PlanEntry[] = [];
  /** Whether the host has said which plans there are: until then the page does not say that there are none. */
  private plansHeard = false;
  private cuts: Cut[] = [];
  private selected = '';
  private tree: Tree | undefined;
  private treeText = '';
  private folded = new Set<string>();
  private known = new Set<string>();
  /** The item whose report is open; undefined when none is. An empty path is an item too: the feature of a plan at the top of a repository. */
  private reported: string | undefined;
  private filter: ((item: Item) => boolean) | undefined;
  /** The chips an earlier mount had pressed (`keep`), pressed again once the chips exist. */
  private wantedFilter: Record<string, string[]> = {};
  private visible: Item[] = [];
  private readonly notice = make('p', '', 'coai-page__failed');
  /** Above a tree that a later read could not refresh: it says that the tree may be out of date, and why. */
  private readonly stale = make('p', '', 'coai-plans__stale');
  private readonly chooser = make('div', '', 'coai-plans__chooser');
  private readonly report = make('div', '', 'coai-plans__report');
  private readonly table: DataTableView<HTMLElement, Item>;
  private readonly chips: FacetChipsView<HTMLElement, Item>;

  constructor(root: HTMLElement, private readonly host: Connection, saved: unknown) {
    this.restore(saved);
    this.notice.setAttribute('role', 'status');
    this.notice.hidden = true;
    this.stale.setAttribute('role', 'alert');
    this.stale.hidden = true;
    this.table = createDataTable<HTMLElement, Item>(document, {
      label: 'Plan items',
      columns: [
        { key: 'title', header: 'Item', value: (item) => nameOf(item), sortable: false },
        { key: 'status', header: 'Status', value: (item) => statusWord(item.status), sortable: false },
        { key: 'progress', header: 'Progress', value: (item) => progressOf(item), sortable: false },
        { key: 'complexity', header: 'Complexity', value: (item) => item.complexity ?? null, align: 'end', sortable: false },
        { key: 'security', header: 'Security', value: (item) => (item.security === true ? 'security' : ''), sortable: false },
      ],
      rows: [],
      emptyText: 'No item to show.',
      stack: 'never',
    });
    this.chips = createFacetChips<HTMLElement, Item>({
      doc: document,
      label: 'Filter the items',
      groups: [
        { id: 'status', label: 'Status', values: STATUSES.map((value) => ({ value, label: statusWord(value) })) },
        { id: 'level', label: 'Level', values: LEVELS.map((value) => ({ value, label: value })) },
      ],
      rows: [],
      facetsOf: (item) => ({ status: [item.status], level: [item.level] }),
      onChange: (keep) => { this.filter = Object.keys(this.chips.selected()).length === 0 ? undefined : keep; this.draw(); this.keep(); },
    });
    this.table.root.addEventListener('click', (event) => { this.pressed(event.target as HTMLElement | null); });
    this.chooser.addEventListener('click', (event) => { this.chosen(keyOf(event.target as HTMLElement | null)); });
    this.table.root.addEventListener('keydown', (event) => { this.keyed(event as KeyboardEvent); });
    this.table.root.addEventListener('keyup', (event) => { this.quieted(event as KeyboardEvent); });
    for (const part of [make('h1', 'Plans', 'coai-page__title'), this.notice, this.stale, this.chooser, this.chips.root, this.table.root, this.report]) {
      root.appendChild(part);
    }
    this.drawChooser();
    this.pressChips();
  }

  /** Starts listening to the host and asks it for the plans; the page is drawn by then, so no answer can arrive before the page can show it. */
  connect(): void {
    this.host.onMessage((message) => { this.hear(message); });
    this.host.post({ type: 'ready' });
  }

  /** What an earlier mount of this page kept (`keep`): the plan shown, the rows the person folded or opened, the item whose report was open. It came out of the saved state, so each part is checked. */
  private restore(saved: unknown): void {
    const kept = recordOf(saved);
    this.selected = textOf(kept['selected']);
    this.folded = new Set(stringsOf(kept['folded']));
    this.known = new Set(stringsOf(kept['known']));
    // A feature at the top of the repository has the path "": an empty string is a report that was open, and only a non-string (the null `keep` writes for none) is none.
    const reported = kept['reported'];
    this.reported = typeof reported === 'string' ? reported : undefined;
    this.wantedFilter = filterOf(kept['filter']);
  }

  /** Presses again the chips an earlier mount had pressed; a chip this build does not have is let go. */
  private pressChips(): void {
    for (const [group, values] of Object.entries(this.wantedFilter)) {
      for (const value of values) {
        try { this.chips.toggle(group, value); } catch { /* a chip of another build: nothing to press */ }
      }
    }
  }

  /** Keeps what a repaint of the Settings document would lose, at the moment it changes. */
  private keep(): void {
    this.host.save({ selected: this.selected, folded: [...this.folded], known: [...this.known], reported: this.reported ?? null, filter: this.chips.selected() });
  }

  /** What the host says: the plans, a tree, or a sentence to show. */
  private hear(message: unknown): void {
    const said = message as Record<string, unknown>;
    const handlers: Readonly<Record<string, () => void>> = {
      plans: () => { this.gotPlans(said as unknown as { plans: PlanEntry[]; cuts: Cut[]; selected: string }); },
      tree: () => { this.gotTreeFor(String(said['folder']), said['tree'] as Tree); },
      problem: () => { this.problem(String(said['folder'] ?? ''), String(said['text'])); },
      failed: () => { this.say(String(said['text'])); },
    };
    handlers[String(said['type'])]?.();
  }

  /** A tree is for the plan on the page, or it is late and dropped. */
  private gotTreeFor(folder: string, tree: Tree): void {
    if (folder === this.selected) {
      this.gotTree(tree);
    }
  }

  /**
   * A read that failed (a timeout, an exit code, a server too old for --plan-tree). When it is about the plan on the page and the page has a tree of it, the tree STAYS and is marked
   * stale with the reason; with no tree yet, the reason is the notice.
   */
  private problem(folder: string, text: string): void {
    if (folder.length > 0 && folder === this.selected && this.tree !== undefined) {
      this.markStale(text);
    } else {
      this.say(text);
    }
  }

  private markStale(text: string): void {
    this.stale.textContent = `This plan may be out of date: the last read failed, so the table shows the plan as it was read before. ${text}`;
    this.stale.hidden = false;
    this.table.root.setAttribute('data-coai-stale', 'true');
  }

  private markFresh(): void {
    this.stale.textContent = '';
    this.stale.hidden = true;
    this.table.root.removeAttribute('data-coai-stale');
  }

  private say(text: string): void {
    this.notice.textContent = text;
    this.notice.hidden = text.length === 0;
  }

  private gotPlans(said: { plans: PlanEntry[]; cuts: Cut[]; selected: string }): void {
    this.plansHeard = true;
    this.plans = said.plans;
    this.cuts = said.cuts;
    if (said.selected !== this.selected) {
      this.selected = said.selected;
      this.tree = undefined;
      this.treeText = '';
      this.markFresh();
      this.reported = undefined;
      this.known = new Set();
      this.keep();
      // The chips count the plan on the page; the plan before must not be counted beside the next one while it loads, or beside its failure.
      this.chips.setRows([]);
    }
    this.drawChooser();
    this.say(this.notices());
    this.draw();
  }

  /** What the notice says beside a plan: where the search for plans stopped, and whether the server listed only the first of the plan's errors and notes. */
  private notices(): string {
    return [...this.cuts.map(cutSentence), ...(this.tree?.truncated === true ? [TRUNCATED] : [])].join(' ');
  }

  /** A new answer: drawn only when it differs from the one on the page. */
  private gotTree(tree: Tree): void {
    const text = JSON.stringify(tree);
    // A good answer after a failed read is fresh again, also when it is the same tree as before.
    this.markFresh();
    if (text === this.treeText) {
      return;
    }
    this.treeText = text;
    this.tree = tree;
    this.foldNew(tree.items);
    this.keep();
    this.chips.setRows(tree.items);
    this.say(this.notices());
    this.draw();
  }

  /** An epoch the page has not seen starts folded, except the first that is not done; what the person folded or opened stays. */
  private foldNew(items: readonly Item[]): void {
    const fresh = items.filter((one) => !this.known.has(one.path));
    const start = startFolded(items);
    for (const one of fresh) {
      this.known.add(one.path);
      if (start.has(one.path)) {
        this.folded.add(one.path);
      }
    }
  }

  private drawChooser(): void {
    this.chooser.textContent = '';
    this.chooser.hidden = false;
    for (const choose of this.planButtons()) {
      this.chooser.appendChild(choose);
    }
    this.chooser.appendChild(button('Open a plan by path', 'open'));
    if (this.plansHeard && this.plans.length === 0) {
      this.chooser.appendChild(make('p', 'No plan was found in the open folders.'));
    }
  }

  /** One button per plan when there is more than one to choose from; none for one plan. */
  private planButtons(): readonly HTMLElement[] {
    if (this.plans.length < 2) {
      return [];
    }

    return this.plans.map((plan) => {
      const choose = button(plan.label, `plan:${plan.path}`);
      choose.setAttribute('aria-pressed', String(plan.path === this.selected));
      return choose;
    });
  }

  private draw(): void {
    const focused = this.focusedKey();
    const items = this.items();
    const byPath = new Map(items.map((one) => [one.path, one]));
    this.visible = shown(items, this.folded, this.filter);
    this.table.setRows(this.visible);
    this.decorate(childrenOf(items), byPath);
    this.drawReport(byPath);
    this.focusAgain(focused);
  }

  private items(): readonly Item[] {
    return this.tree === undefined ? [] : this.tree.items;
  }

  /** The key of the button that has the focus, so the new rows can give it back. */
  private focusedKey(): string | null {
    return document.activeElement === null ? null : document.activeElement.getAttribute(KEY);
  }

  private focusAgain(key: string | null): void {
    const again = [...this.table.root.querySelectorAll(`button[${KEY}]`)].find((one) => one.getAttribute(KEY) === key);
    (again as HTMLElement | undefined)?.focus();
  }

  /** A button of the plan chooser: show another plan, or ask the host for the folder dialog. */
  private chosen(key: string): void {
    if (key === 'open') {
      this.host.post({ type: 'openByPath' });
    } else if (key.startsWith('plan:')) {
      this.host.post({ type: 'select', folder: key.slice('plan:'.length) });
    }
  }

  /** The first and the status cells of every row the table drew: the fold button, the title button and the kit status mark. */
  private decorate(children: ReadonlyMap<string, Item[]>, byPath: ReadonlyMap<string, Item>): void {
    for (const row of this.table.root.querySelectorAll('tr[data-kit-row]')) {
      const item = this.visible[Number(row.getAttribute('data-kit-row'))];
      if (item !== undefined) {
        this.decorateRow([...row.querySelectorAll('td')], item, (children.get(item.path) ?? []).length > 0, depthOf(item, byPath));
      }
    }
  }

  private decorateRow(cells: readonly Element[], item: Item, parent: boolean, depth: number): void {
    const [first, status] = cells;
    if (first === undefined || status === undefined) {
      return;
    }
    this.firstCell(first, item, parent, depth);
    status.textContent = '';
    status.appendChild(markOf(statusTone(item.status), GLYPHS[statusTone(item.status)] ?? '•', statusWord(item.status)));
    this.securityCell(cells[4], item);
  }

  /** A story that is marked `security: true` shows the kit's warning mark with its word. */
  private securityCell(cell: Element | undefined, item: Item): void {
    if (cell !== undefined && item.security === true) {
      cell.textContent = '';
      cell.appendChild(markOf('warning', GLYPHS['warning'] ?? '⚠', 'security'));
    }
  }

  private firstCell(cell: Element, item: Item, parent: boolean, depth: number): void {
    cell.textContent = '';
    cell.className = `kit-table__cell coai-plans__level-${this.filter === undefined ? depth : 0}`;
    if (parent && this.filter === undefined) {
      cell.appendChild(this.foldButton(item));
    }
    const title = button(nameOf(item), `item:${item.path}`);
    title.setAttribute('aria-pressed', String(item.path === this.reported));
    cell.appendChild(title);
  }

  private foldButton(item: Item): HTMLElement {
    const folded = this.folded.has(item.path);
    const fold = button(folded ? '▸' : '▾', `fold:${item.path}`);
    fold.setAttribute('aria-label', `${folded ? 'Unfold' : 'Fold'} ${nameOf(item)}`);
    fold.setAttribute('aria-expanded', String(!folded));

    return fold;
  }

  private drawReport(byPath: ReadonlyMap<string, Item>): void {
    this.report.textContent = '';
    const item = this.reported === undefined ? undefined : byPath.get(this.reported);
    if (item !== undefined) {
      this.report.appendChild(reportOf(document, item));
    }
  }

  private pressed(target: HTMLElement | null): void {
    this.act(keyOf(target));
  }

  private act(key: string): void {
    const [what, ...rest] = key.split(':');
    const path = rest.join(':');
    if (what === 'fold') {
      this.toggle(path);
    } else if (what === 'item') {
      this.reported = this.reported === path ? undefined : path;
      this.keep();
      this.draw();
    }
  }

  private toggle(path: string): void {
    if (!this.folded.delete(path)) {
      this.folded.add(path);
    }
    this.keep();
    this.draw();
  }

  /** Enter and Space on a button of the table act at once and the browser's own press is stopped, so a key never presses twice. */
  private keyed(event: KeyboardEvent): void {
    const key = keyOf(event.target as HTMLElement | null);
    if (key.length > 0 && (event.key === 'Enter' || event.key === ' ')) {
      event.preventDefault();
      this.act(key);
    }
  }

  private quieted(event: KeyboardEvent): void {
    if (event.key === ' ') {
      event.preventDefault();
    }
  }
}

register(window, 'plans', { mount: (root, connection, saved) => { new PlansPage(root, connection, saved).connect(); } });
