// The facet chips (v2 epoch 4 E4 s1 t3): one button for each value of each facet group, each with a count. A chip that is pressed filters; OR inside a group (a row that has ANY
// of the pressed values of one group stays), AND between groups (a row must pass every group that has a pressed value). The chips know nothing of a table: they give the page a
// predicate, and the page gives the rows that pass it to the kit's `DataTable` (`setRows`). Built with the kit's own document port (`KitDocument`), so a page's harness fakes one
// document and the chips need nothing the kit's components do not. They move to the kit itself with release 0.3.0 (v2/epoch-4/e4-local-pages/SPEC.md, decision 1).
import type { KitDocument, KitElement } from '@oleksandrdubyna88/vscode-webview-kit/components';

export interface FacetValue {
  /** What a row's facets are matched against. */
  readonly value: string;
  /** What the chip says. */
  readonly label: string;
}

export interface FacetGroup {
  /** The key of this group in `facetsOf`. `[a-z][a-z0-9-]*`. */
  readonly id: string;
  /** The group's accessible name. */
  readonly label: string;
  readonly values: readonly FacetValue[];
}

export interface FacetChipsOptions<E, Row> {
  /** The accessible name of the whole set of chips. */
  readonly label: string;
  readonly groups: readonly FacetGroup[];
  readonly rows: readonly Row[];
  /** For each group id, the values this row has (none, one or several). */
  readonly facetsOf: (row: Row) => Readonly<Record<string, readonly string[]>>;
  /** Told the new predicate when a chip is pressed or released, by a person or by `toggle` and `clear`. */
  readonly onChange: (keep: (row: Row) => boolean) => void;
  /** The document the chips are built in. */
  readonly doc: KitDocument<E>;
}

export interface FacetChipsView<E, Row> {
  readonly root: E;
  /** Whether a row passes: OR inside a group, AND between groups; every row passes when nothing is pressed. */
  keep(row: Row): boolean;
  /** What is pressed, by group id; a group with nothing pressed is absent. */
  selected(): Readonly<Record<string, readonly string[]>>;
  /** Presses or releases one chip, as a click does. An unknown group or value is a `RangeError`. */
  toggle(group: string, value: string): void;
  /** Releases every chip. */
  clear(): void;
  /** The count a chip shows: the rows that have the value and pass the OTHER groups' pressed chips. */
  count(group: string, value: string): number;
  /** New rows (a table that was read again): the counts follow, what is pressed stays. */
  setRows(rows: readonly Row[]): void;
}

interface Chip<E> {
  readonly group: string;
  readonly spec: FacetValue;
  readonly button: E;
}

const key = (group: string, value: string): string => `${group}\u0000${value}`;

/** What is pressed, and what a row must have to pass it. */
class Selection<Row> {
  readonly pressed = new Map<string, Set<string>>();

  constructor(private readonly facetsOf: FacetChipsOptions<never, Row>['facetsOf']) {}

  has(row: Row, group: string, value: string): boolean {
    return (this.facetsOf(row)[group] ?? []).includes(value);
  }

  /** Whether a row passes every group but `except`: OR inside a group, AND between groups. */
  passes(row: Row, except: string | undefined): boolean {
    return [...this.pressed].every(([group, values]) => group === except || [...values].some((value) => this.has(row, group, value)));
  }

  isOn(group: string, value: string): boolean {
    return this.pressed.get(group)?.has(value) === true;
  }

  flip(group: string, value: string): void {
    const held = this.pressed.get(group) ?? new Set<string>();
    if (!held.delete(value)) {
      held.add(value);
    }
    if (held.size === 0) {
      this.pressed.delete(group);
    } else {
      this.pressed.set(group, held);
    }
  }
}

const classOf = (on: boolean, total: number): string => `coai-chip${on ? ' coai-chip--on' : ''}${total === 0 ? ' coai-chip--empty' : ''}`;

/** Every chip as it is now: pressed or not, with its count in its text. */
function paintChips<E extends KitElement<E>, Row>(chips: Iterable<Chip<E>>, selection: Selection<Row>, count: (group: string, value: string) => number): void {
  for (const chip of chips) {
    const total = count(chip.group, chip.spec.value);
    const on = selection.isOn(chip.group, chip.spec.value);
    chip.button.setAttribute('aria-pressed', String(on));
    chip.button.className = classOf(on, total);
    chip.button.textContent = `${chip.spec.label} ${total}`;
  }
}

/** A group's holder, and one chip for each of its values, each button told to `press` when clicked. */
function groupOf<E extends KitElement<E>>(doc: KitDocument<E>, group: FacetGroup, press: (value: string) => void): { readonly holder: E; readonly chips: readonly Chip<E>[] } {
  const holder = doc.createElement('div');
  holder.className = 'coai-chips__group';
  holder.setAttribute('role', 'group');
  holder.setAttribute('aria-label', group.label);
  const chips = group.values.map((spec): Chip<E> => {
    const button = doc.createElement('button');
    button.setAttribute('type', 'button');
    button.setAttribute('data-kit-group', group.id);
    button.setAttribute('data-kit-value', spec.value);
    button.addEventListener('click', () => { press(spec.value); });
    holder.appendChild(button);

    return { group: group.id, spec, button };
  });

  return { holder, chips };
}

export function createFacetChips<E extends KitElement<E>, Row>(options: FacetChipsOptions<E, Row>): FacetChipsView<E, Row> {
  let rows = options.rows;
  const selection = new Selection<Row>(options.facetsOf);
  const chips = new Map<string, Chip<E>>();
  const keep = (row: Row): boolean => selection.passes(row, undefined);
  const count = (group: string, value: string): number => rows.filter((row) => selection.passes(row, group) && selection.has(row, group, value)).length;
  const paint = (): void => { paintChips(chips.values(), selection, count); };
  const changed = (): void => {
    paint();
    options.onChange(keep);
  };

  const root = options.doc.createElement('div');
  root.className = 'coai-chips';
  root.setAttribute('role', 'group');
  root.setAttribute('aria-label', options.label);
  for (const group of options.groups) {
    const { holder, chips: made } = groupOf(options.doc, group, (value) => { selection.flip(group.id, value); changed(); });
    root.appendChild(holder);
    for (const chip of made) {
      chips.set(key(chip.group, chip.spec.value), chip);
    }
  }
  paint();

  return {
    root,
    keep,
    selected: () => Object.fromEntries([...selection.pressed].map(([group, values]) => [group, [...values]])),
    toggle: (group, value) => {
      if (!chips.has(key(group, value))) {
        throw new RangeError(`There is no chip ${group}/${value}.`);
      }
      selection.flip(group, value);
      changed();
    },
    clear: () => {
      selection.pressed.clear();
      changed();
    },
    count,
    setRows: (next) => {
      rows = next;
      paint();
    },
  };
}
