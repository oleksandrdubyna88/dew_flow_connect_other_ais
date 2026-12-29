/**
 * The design and architecture gate files the sidebar lists (issue #1174, plan section 11).
 *
 * <p>The server owns the files: `coai-mcp --gates-json` prints every file that waits for a decision and the newest finished
 * ones per gate, and `--gate-choose` records a click. This module only reads that answer and draws the two sidebar lists;
 * the panel that opens a file is `gatePanel.ts`.</p>
 */
import { escapeHtml } from './escapeHtml';

/** The one-shot mode that lists the gate files. */
export const GATES_ARGS: readonly string[] = ['--gates-json'];

/** An older `coai-mcp` answers 64 to a mode it does not know. */
export const EX_UNKNOWN_MODE = 64;

export type GateKind = 'design' | 'architecture';

/** One variant's card, as the variants file wrote it (plain text). */
export interface GateCard {
  readonly id: string;
  readonly name: string;
  readonly summary: string;
  readonly good: readonly string[];
  readonly bad: readonly string[];
  readonly effort: string;
  readonly risk: string;
}

/** One gate file, as `--gates-json` lists it. */
export interface GateRow {
  readonly fileId: string;
  readonly gate: GateKind;
  readonly repo: string;
  readonly branch: string;
  readonly title: string;
  readonly created: string;
  /** `picking` | `waiting` | `chosen` | `redraw`. */
  readonly state: string;
  readonly chosen?: string;
  readonly by?: string;
  readonly note?: string;
  /** The built page, `gate.html`, in the data folder. */
  readonly path: string;
  readonly sha256: string;
  readonly pageScriptHash: string;
  readonly frameScriptHash: string;
  readonly cards: readonly GateCard[];
  readonly recommended: string;
}

/** What the last read said: the files, an older server, or why there is nothing to show. */
export type GatesRead =
  | { readonly kind: 'rows'; readonly rows: readonly GateRow[] }
  | { readonly kind: 'old' }
  | { readonly kind: 'none'; readonly why: string };

const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);
const text = (value: unknown): string => (typeof value === 'string' ? value : '');
const texts = (value: unknown): string[] => (Array.isArray(value) ? value.filter((one): one is string => typeof one === 'string') : []);
const list = (value: unknown): unknown[] => (Array.isArray(value) ? value : []);
/** An optional text field: present only when the server wrote a string. */
const maybe = <K extends string>(key: K, value: unknown): Partial<Record<K, string>> => (typeof value === 'string' ? { [key]: value } as Record<K, string> : {});
const SHA = /^[0-9a-f]{64}$/;
const SCRIPT_HASH = /^sha256-[A-Za-z0-9+/]{43}=$/;
const GATES: readonly string[] = ['design', 'architecture'];

function cardOf(raw: unknown): GateCard[] {
  if (!isRecord(raw) || text(raw['id']).length === 0) {
    return [];
  }
  return [{
    id: text(raw['id']), name: text(raw['name']), summary: text(raw['summary']),
    good: texts(raw['good']), bad: texts(raw['bad']), effort: text(raw['effort']), risk: text(raw['risk']),
  }];
}

/** A row the panel can open safely: a known gate, a file and a path, and hashes of the right shape (they reach a CSP). */
const fileSound = (row: GateRow): boolean => row.fileId.length > 0 && row.path.length > 0 && SHA.test(row.sha256);
const scriptsSound = (row: GateRow): boolean => SCRIPT_HASH.test(row.pageScriptHash) && SCRIPT_HASH.test(row.frameScriptHash);
const sound = (row: GateRow, gate: string): boolean => GATES.includes(gate) && fileSound(row) && scriptsSound(row);

function fieldsOf(raw: Record<string, unknown>): GateRow {
  return {
    fileId: text(raw['fileId']),
    gate: raw['gate'] === 'architecture' ? 'architecture' : 'design',
    repo: text(raw['repo']),
    branch: text(raw['branch']),
    title: text(raw['title']),
    created: text(raw['created']),
    state: text(raw['state']),
    ...maybe('chosen', raw['chosen']),
    ...maybe('by', raw['by']),
    ...maybe('note', raw['note']),
    path: text(raw['path']),
    sha256: text(raw['sha256']),
    pageScriptHash: text(raw['pageScriptHash']),
    frameScriptHash: text(raw['frameScriptHash']),
    cards: list(raw['cards']).flatMap(cardOf),
    recommended: text(raw['recommended']),
  };
}

/** One row, or none when it is not one the panel could open safely. */
function rowOf(raw: unknown): GateRow[] {
  if (!isRecord(raw)) {
    return [];
  }
  const row = fieldsOf(raw);
  return sound(row, text(raw['gate'])) ? [row] : [];
}

/** The listing's file rows, or why there are none. */
function listing(output: string): GatesRead {
  try {
    const parsed: unknown = JSON.parse(output);
    const files = isRecord(parsed) ? parsed['files'] : undefined;
    return Array.isArray(files)
      ? { kind: 'rows', rows: files.flatMap(rowOf) }
      : { kind: 'none', why: 'coai-mcp --gates-json printed no file list.' };
  } catch {
    return { kind: 'none', why: 'coai-mcp --gates-json printed something that is not JSON.' };
  }
}

/** What `--gates-json` answered, read: exit 64 is an older server; anything else that is not the listing says why. */
export function readGates(code: number, output: string): GatesRead {
  if (code === EX_UNKNOWN_MODE) {
    return { kind: 'old' };
  }
  if (code !== 0) {
    return { kind: 'none', why: code < 0 ? 'coai-mcp did not answer.' : `coai-mcp --gates-json exited ${code}.` };
  }
  return listing(output);
}

/** The variant's short name for a person: "Variant 2", or "Neither" for a redraw. */
export function variantName(id: string | undefined): string {
  const one = id ?? '';
  if (one === 'neither') {
    return 'Neither';
  }
  return /^v\d$/.test(one) ? `Variant ${one.slice(1)}` : one;
}

/** Panel-only states, never on the wire: a file a fresh listing no longer holds, and a file whose hash moved under an open panel. */
export const GATE_GONE = 'gone';
export const GATE_CHANGED = 'changed';

const STATE_WORDS: Readonly<Record<string, string>> = { picking: 'Models picking', waiting: 'Waiting for you', redraw: 'Redraw asked',
  [GATE_GONE]: 'No longer listed', [GATE_CHANGED]: 'Changed since this panel opened — close it and open the file again' };

/** The state of one file, in the words the sidebar and the panel use. */
export function gateStateText(row: GateRow): string {
  if (row.state === 'chosen') {
    return `Chosen: ${variantName(row.chosen)} (${row.by === 'models' ? 'models' : 'you'})`;
  }
  return STATE_WORDS[row.state] ?? row.state;
}

const repoName = (repo: string): string => repo.replace(/[\\/]+$/, '').split(/[\\/]/).pop() ?? repo;

const EMPTY: Readonly<Record<GateKind, string>> = {
  design: '<div class="empty">No design gate files. A plan that says <b>UI change: yes</b> brings one here after its plan round.</div>',
  architecture: '<div class="empty">No architecture gate files. A plan that says <b>Architecture change: yes</b> brings one here after its plan round.</div>',
};

/** What a list says instead of rows: still reading, an older server, or why there is nothing. */
function notRows(read: Exclude<GatesRead, { kind: 'rows' }> | undefined): string {
  if (read === undefined) {
    return '<div class="empty">Reading the gate files…</div>';
  }
  return read.kind === 'old'
    ? '<div class="empty">Update coai-mcp to see gate files.</div>'
    : `<div class="empty">${escapeHtml(read.why)}</div>`;
}

function fileRow(row: GateRow): string {
  const waiting = row.state === 'waiting';
  const line = `${escapeHtml(repoName(row.repo))} · ${escapeHtml(row.branch)} · ${escapeHtml(gateStateText(row))}`;
  return `<div class="gate-file${waiting ? ' waiting' : ''}">
  <div class="subject">${escapeHtml(row.title)}</div>
  <div class="line">${waiting ? `<b>${line}</b>` : line}</div>
  <button type="button" data-command="openGate" data-id="${escapeHtml(row.fileId)}">Open</button>
</div>`;
}

const isOpen = (row: GateRow): boolean => row.state === 'waiting' || row.state === 'picking';

/** One sidebar list: open files first (waiting in bold), then the rest, newest first; an empty list says what fills it. */
export function gatesBody(read: GatesRead | undefined, gate: GateKind): string {
  if (read?.kind !== 'rows') {
    return notRows(read);
  }
  const rows = read.rows
    .filter((row) => row.gate === gate)
    .sort((a, b) => Number(isOpen(b)) - Number(isOpen(a)) || b.created.localeCompare(a.created));
  return rows.length === 0 ? EMPTY[gate] : rows.map(fileRow).join('\n');
}

/** The rows of a read, or none. */
export const rowsOf = (read: GatesRead): readonly GateRow[] => (read.kind === 'rows' ? read.rows : []);

/**
 * Whether a new read leaves the last list on screen: a read that failed once (a slow disk, a cut answer) is not news, and
 * an empty list in its place would hide a file that waits for the person. An older server (64) always lands.
 */
export const keepsLastList = (read: GatesRead, last: GatesRead | undefined): boolean => read.kind === 'none' && last?.kind === 'rows';
