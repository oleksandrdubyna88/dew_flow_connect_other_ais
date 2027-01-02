/**
 * The design and architecture gate files (issue #1174, plan section 11) and the rounds of manual tests (issue #1264), and the three sidebar lists of those that wait for the person.
 *
 * <p>The server owns the files: `coai-mcp --gates-json` prints every open file and the newest finished ones, and `--gate-choose` records a click.
 * This module only reads that answer and draws the sidebar's lists; the files that do not wait are on the Gates tab of the Review rounds page
 * (`gateLog.ts`, issue #1228), and the panel that opens a file is `gatePanel.ts`.</p>
 */
import { escapeHtml } from './escapeHtml';
import { agoWords } from './gaugeWords';
import { type ManualFeature, manualFeaturesOf, manualPartOf, type ManualRowPart } from './manualTests';
import { repoNameOf } from './pathTail';

/** The one-shot mode that lists the gate files. */
const GATES_ARGS: readonly string[] = ['--gates-json'];

/** The words of one listing. `--history` asks for up to 200 finished files instead of 20 per gate; a server before issue #1228 passes the word over and answers the short list. */
export const gatesArgs = (history: boolean): readonly string[] => (history ? [...GATES_ARGS, '--history'] : GATES_ARGS);

/** An older `coai-mcp` answers 64 to a mode it does not know. */
export const EX_UNKNOWN_MODE = 64;

export type GateKind = 'design' | 'architecture' | 'manual';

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

/** Another side of this window (issue #1217): its key and the words a person reads, `WSL: Ubuntu`. */
export interface GateSideName {
  readonly key: string;
  readonly label: string;
  /** What the terminals and the saved sessions of a server know it by; a side that is no server has none. */
  readonly server?: GateServer;
  /** The way to it gives the command no stdin and only a little room, so the pictures of a note cannot go there. */
  readonly textOnly?: true;
}

/** A screenshot of a note: its number, the person's words under it, and its file on the side that owns it; without `path` the file is missing. */
export interface GateNotePicture {
  readonly n: number;
  readonly text: string;
  readonly path?: string;
}

/** A server as the titles of its terminals say it, and its entry in CredsForDevs when that is known for certain. */
export interface GateServer {
  /** The names in the titles of its terminals, and the title of its entry when that is known. */
  readonly names: readonly string[];
  /** Where it is, `user@host:port`, when a terminal or the entry says it. */
  readonly place?: string;
  /** The title of its terminals, when they do not say where they go. */
  readonly title?: string;
  readonly entry?: string;
  /** Another server that is open has one of these names too: then a title does not say which of them it is. */
  readonly shared?: true;
}

/** One gate file, as `--gates-json` lists it. */
export interface GateRow {
  /** The side that owns the file, when it is not this window's own. Set by `gateSides.ts`, never by a server. */
  readonly side?: GateSideName;
  readonly fileId: string;
  readonly gate: GateKind;
  /** The checkout that the file was drawn in: often a worktree, whose folder does not say which repository it is. */
  readonly repo: string;
  /** The name of the repository; a file of an older server has none, and then the folder is shown. */
  readonly repoName?: string;
  /** What a round of manual tests says more; there for the gate `manual` and only for it. */
  readonly manual?: ManualRowPart;
  readonly branch: string;
  readonly title: string;
  readonly created: string;
  /** `picking` | `waiting` | `chosen` | `redraw`. */
  readonly state: string;
  readonly chosen?: string;
  readonly by?: string;
  readonly note?: string;
  /** When the choice was recorded (UTC); a server before issue #1228 does not say it. */
  readonly decided?: string;
  /** The built page, `gate.html`, in the data folder. */
  readonly path: string;
  readonly sha256: string;
  readonly pageScriptHash: string;
  readonly frameScriptHash: string;
  readonly cards: readonly GateCard[];
  readonly recommended: string;
  /** The tmux session of the agent that drew the file, and its conversation (issue #1254); absent when the server does not know, or is older. */
  readonly terminal?: string;
  readonly caller?: string;
  /** The screenshots of the note (issue #1255); absent when it has none. */
  readonly images?: readonly GateNotePicture[];
  /** The `coai-mcp` that listed the file takes pictures in a note. */
  readonly takesPictures?: true;
  /** The `coai-mcp` that listed the file draws the page of a waiting one in its own look (issue #1305). */
  readonly drawsPages?: true;
}

/** What is known of one other side: its last files, and why it was not read when the last read failed. */
export interface SideGates {
  readonly side: GateSideName;
  readonly rows: readonly GateRow[];
  /** Why the last read gave nothing; the files of the read before it stay. */
  readonly unread?: string;
  /** Its `coai-mcp` does not know these modes. */
  readonly old?: true;
  /** It has older finished files that it did not list. */
  readonly more?: true;
  /** Its work with manual tests that stand in no round. */
  readonly features?: readonly ManualFeature[];
}

/** What the last read said: the files, an older server, or why there is nothing to show. */
export type GatesRead =
  | { readonly kind: 'rows'; readonly rows: readonly GateRow[]; readonly more?: true; readonly features?: readonly ManualFeature[] }
  | { readonly kind: 'old' }
  | { readonly kind: 'none'; readonly why: string };

const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);
const text = (value: unknown): string => (typeof value === 'string' ? value : '');
const texts = (value: unknown): string[] => (Array.isArray(value) ? value.filter((one): one is string => typeof one === 'string') : []);
const list = (value: unknown): unknown[] => (Array.isArray(value) ? value : []);
/** An optional text field: present only when the server wrote a string. */
const maybe = <K extends string>(key: K, value: unknown): Partial<Record<K, string>> => (typeof value === 'string' ? { [key]: value } as Record<K, string> : {});
const SHA = /^[0-9a-f]{64}$/;
/** Only a hash of this shape reaches a CSP. */
export const SCRIPT_HASH = /^sha256-[A-Za-z0-9+/]{43}=$/;
const GATES: readonly GateKind[] = ['design', 'architecture', 'manual'];

function cardOf(raw: unknown): GateCard[] {
  if (!isRecord(raw) || text(raw['id']).length === 0) {
    return [];
  }
  return [{
    id: text(raw['id']), name: text(raw['name']), summary: text(raw['summary']),
    good: texts(raw['good']), bad: texts(raw['bad']), effort: text(raw['effort']), risk: text(raw['risk']),
  }];
}

const isNumbered = (raw: unknown): raw is Record<string, unknown> & { readonly n: number } => isRecord(raw) && Number.isInteger(raw['n']);

function imagesIn(raw: unknown): { readonly images?: readonly GateNotePicture[] } {
  const images = list(raw).filter(isNumbered).map((one) => ({ n: one.n, text: text(one['text']), ...maybe('path', one['path']) }));

  return images.length === 0 ? {} : { images };
}

/** A row the panel can open safely: a known gate, a file and a path, and hashes of the right shape (they reach a CSP). */
const fileSound = (row: GateRow): boolean => row.fileId.length > 0 && row.path.length > 0 && SHA.test(row.sha256);
const scriptsSound = (row: GateRow): boolean => SCRIPT_HASH.test(row.pageScriptHash) && SCRIPT_HASH.test(row.frameScriptHash);
/** A round of manual tests has no page of its own: the panel draws it, so there are no scripts to trust. */
const sound = (row: GateRow): boolean => fileSound(row) && (row.gate === 'manual' ? row.manual !== undefined : scriptsSound(row));

function manualIn(gate: GateKind, raw: unknown): { readonly manual?: ManualRowPart } {
  const manual = gate === 'manual' ? manualPartOf(raw) : undefined;

  return manual === undefined ? {} : { manual };
}

function fieldsOf(raw: Record<string, unknown>, gate: GateKind): GateRow {
  return {
    fileId: text(raw['fileId']),
    gate,
    ...manualIn(gate, raw['manual']),
    repo: text(raw['repo']),
    ...maybe('repoName', raw['repoName']),
    branch: text(raw['branch']),
    title: text(raw['title']),
    created: text(raw['created']),
    state: text(raw['state']),
    ...maybe('chosen', raw['chosen']),
    ...maybe('by', raw['by']),
    ...maybe('note', raw['note']),
    ...maybe('decided', raw['decided']),
    path: text(raw['path']),
    sha256: text(raw['sha256']),
    pageScriptHash: text(raw['pageScriptHash']),
    frameScriptHash: text(raw['frameScriptHash']),
    cards: list(raw['cards']).flatMap(cardOf),
    recommended: text(raw['recommended']),
    ...maybe('terminal', raw['terminal']),
    ...maybe('caller', raw['caller']),
    ...imagesIn(raw['images']),
  };
}

/** One row, or none when it is not one the panel could open safely. */
function rowOf(raw: unknown): GateRow[] {
  const gate = isRecord(raw) ? GATES.find((one) => one === raw['gate']) : undefined;
  if (gate === undefined) {
    return [];
  }
  const row = fieldsOf(raw as Record<string, unknown>, gate);
  return sound(row) ? [row] : [];
}

const moreOf = (said: Record<string, unknown>): { readonly more?: true } => (said['more'] === true ? { more: true } : {});

const featuresIn = (said: Record<string, unknown>): { readonly features?: readonly ManualFeature[] } => {
  const features = manualFeaturesOf(said['manualFeatures']);

  return features.length === 0 ? {} : { features };
};

/** What the server that printed the list can do; an older one does not say it. */
const abilitiesOf = (said: Record<string, unknown>): Pick<GateRow, 'takesPictures' | 'drawsPages'> =>
  ({ ...(said['noteImages'] === true ? { takesPictures: true } : {}), ...(said['drawsPages'] === true ? { drawsPages: true } : {}) });

/** The listing's file rows, or why there are none. */
function listing(output: string): GatesRead {
  try {
    const parsed: unknown = JSON.parse(output);
    const said = isRecord(parsed) ? parsed : {};
    const files = said['files'];
    return Array.isArray(files)
      ? { kind: 'rows', rows: files.flatMap(rowOf).map((row) => ({ ...row, ...abilitiesOf(said) })), ...moreOf(said), ...featuresIn(said) }
      : { kind: 'none', why: 'coai-mcp --gates-json printed no file list.' };
  } catch {
    return { kind: 'none', why: 'coai-mcp --gates-json printed something that is not JSON.' };
  }
}

/** The folder a listing was read from, which the server says only when it was asked for Claude Code's folder. */
export function sideDataDir(output: string): string | undefined {
  const parsed: unknown = JSON.parse(output);

  return isRecord(parsed) && text(parsed['dataDir']).length > 0 ? text(parsed['dataDir']) : undefined;
}

/** The key of a file across the sides: two sides may hold files of the same id. */
export const gateKey = (row: GateRow): string => (row.side === undefined ? row.fileId : `${row.side.key}/${row.fileId}`);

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

/** The chosen variant in full, `Variant 2 · Filters on the left`, or "Neither". */
export function chosenName(row: GateRow): string {
  const name = row.cards.find((one) => one.id === row.chosen)?.name ?? '';

  return name.length === 0 ? variantName(row.chosen) : `${variantName(row.chosen)} · ${name}`;
}

/** Whether somebody chose already. That is for good: a file never waits again after it. */
export const isDecided = (row: GateRow): boolean => row.state === 'chosen' || row.state === 'redraw';

/** The row after a choice was recorded, before the side that owns the file is asked again. */
export const decidedRow = (row: GateRow, choice: string, note: string, now: Date, images: readonly GateNotePicture[] = []): GateRow =>
  ({ ...row, state: choice === 'neither' ? 'redraw' : 'chosen', chosen: choice, by: 'person', note, decided: now.toISOString(),
    ...(images.length === 0 ? {} : { images: images.map(({ n, text: words }) => ({ n, text: words })) }) });

/** Everything the person wrote at a file: the note, and the words under each picture, as the server hands them to the agent. */
export const wordsOf = (row: GateRow): string =>
  [row.note ?? '', ...(row.images ?? []).map((one) => `image ${one.n}: ${one.text === '' ? '(no words)' : one.text}`)].filter((one) => one !== '').join('\n');

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
const two = (n: number): string => String(n).padStart(2, '0');

/** A UTC instant as this PC's clock says it, `30 Dec 2026, 14:05`; nothing for something that is no instant. */
export function whenText(iso: string | undefined): string {
  const at = new Date(iso ?? '');

  return Number.isNaN(at.getTime()) ? '' : `${at.getDate()} ${MONTHS[at.getMonth()]} ${at.getFullYear()}, ${two(at.getHours())}:${two(at.getMinutes())}`;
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

/** What an empty list says, and what fills it. */
const EMPTY: Readonly<Record<GateKind, readonly [string, string]>> = {
  design: ['No design gate file waits', 'A plan that says <b>UI change: yes</b> brings one here after its plan round. Decided files are in the log, on its <b>Gates</b> tab.'],
  architecture: ['No architecture gate file waits', 'A plan that says <b>Architecture change: yes</b> brings one here after its plan round. Decided files are in the log, on its <b>Gates</b> tab.'],
  manual: ['No manual test waits', 'An agent brings one here when something can be checked only by you. Sent rounds are in the log, on its <b>Gates</b> tab.'],
};

/** What the other sides said, or that none of them has answered yet. */
export type OtherGates = readonly SideGates[] | 'reading';

export const notRead = (one: SideGates): boolean => one.unread !== undefined || one.old === true;

/** Where an empty list was looked for: with other sides it names the ones that were read, and only them. */
export function whereRead(others: readonly SideGates[]): string {
  const read = others.filter((one) => !notRead(one)).map((one) => one.side.label);

  return others.length === 0 ? '' : ` here${read.length === 0 ? '' : ` or in ${read.join(', ')}`}`;
}

function emptyText(gate: GateKind, others: readonly SideGates[]): string {
  const [none, filledBy] = EMPTY[gate];

  return `<div class="empty">${none} for you${escapeHtml(whereRead(others))}. ${filledBy}</div>`;
}

/** The line of a side that gave no list: it is never passed over, because its files may wait for the person. */
export function unreadLine(one: SideGates): string {
  const said = one.old === undefined ? `${one.side.label} was not read: ${(one.unread ?? '').replace(/\.$/, '')}.` : `Update coai-mcp in ${one.side.label} to see its gate files.`;

  return `<div class="gate-side warn">${escapeHtml(said)}</div>`;
}

/** What a list says instead of rows: still reading, an older server, or why there is nothing. */
export function notRows(read: Exclude<GatesRead, { kind: 'rows' }> | undefined): string {
  if (read === undefined) {
    return '<div class="empty">Reading the gate files…</div>';
  }
  return read.kind === 'old'
    ? '<div class="empty">Update coai-mcp to see gate files.</div>'
    : `<div class="empty">${escapeHtml(read.why)}</div>`;
}

/** Where a file is from: its side when that is not this window's own, its repository and its branch. Of an older server the folder of the checkout has to do. */
export const gatePlace = (row: GateRow): string => [...(row.side === undefined ? [] : [row.side.label]), row.repoName ?? repoNameOf(row.repo), row.branch].join(' · ');

/** {@link gatePlace} as HTML: the folder of the checkout is its tooltip. */
export const placeHtml = (row: GateRow, tag: 'b' | 'span' = 'span'): string => `<${tag} title="${escapeHtml(row.repo)}">${escapeHtml(gatePlace(row))}</${tag}>`;

const plural = (n: number, one: string): string => `${n} ${one}${n === 1 ? '' : 's'}`;

/** Before or after the release, and then of which version. */
export const manualKindText = ({ kind, version }: ManualRowPart): string => (kind === 'before' ? 'Before the release' : ['After the release', ...(version === undefined ? [] : [version])].join(' · '));

/** What a round of manual tests says more in its list: when it is due, how long it is, and since when it waits. */
function manualLines(row: GateRow): string {
  const { manual } = row;
  const asked = Date.now() - Date.parse(row.created);

  return manual === undefined ? '' : `
  <div class="line"><span class="gate-kind ${manual.kind}">${escapeHtml(manualKindText(manual))}</span></div>
  <div class="line">Round ${manual.round} · ${plural(manual.tests, 'test')} · asked ${agoWords(asked)}</div>`;
}

/** One file of a list. Every file here waits for the person, so the row does not say it. */
function fileRow(row: GateRow): string {
  return `<div class="gate-file waiting">
  <div class="subject">${escapeHtml(row.title)}</div>
  <div class="line">${placeHtml(row, 'b')}</div>${manualLines(row)}
  <button type="button" data-command="openGate" data-id="${escapeHtml(gateKey(row))}">Open</button>
</div>`;
}

/** The name of the terminal session that asks at a file, or nothing when it is not known (`gateSession.ts`). */
export type GateAsker = (row: GateRow) => string | undefined;

/** The files of one terminal session. */
interface Group {
  readonly name: string | undefined;
  /** The key of the side, which tells two sides apart; its label may be any word, also “here”. */
  readonly at: string | undefined;
  readonly side: string;
  readonly rows: readonly GateRow[];
}

const sameAsker = (one: Pick<Group, 'name' | 'at'>, other: Pick<Group, 'name' | 'at'>): boolean => one.name === other.name && one.at === other.at;
const sideOf = (row: GateRow): string => row.side?.label ?? 'here';

/** The files by the session that asks, the session of the newest file first; the files nobody can name come last. */
function groupsOf(rows: readonly GateRow[], asker: GateAsker): readonly Group[] {
  const named = rows.map((row) => ({ row, name: asker(row), at: row.side?.key, side: sideOf(row) }));
  const known = named.filter((one) => one.name !== undefined);
  const heads = known.filter((one, at) => known.findIndex((other) => sameAsker(one, other)) === at);
  const unknown = named.filter((one) => one.name === undefined).map((one) => one.row);

  return [...heads.map((head) => ({ name: head.name, at: head.at, side: head.side, rows: known.filter((one) => sameAsker(one, head)).map((one) => one.row) })),
    ...(unknown.length === 0 ? [] : [{ name: undefined, at: undefined, side: '', rows: unknown }])];
}

/** A group under its terminal's name, which says its side only when another side has a session of this name. */
function groupHtml(group: Group, all: readonly Group[]): string {
  const twin = group.name !== undefined && all.filter((one) => one.name === group.name).length > 1;
  const heading = group.name === undefined ? '<i>?</i><span>Terminal not known</span>' : `<i>&gt;_</i><span>${escapeHtml(group.name)}</span>`;

  return `<section class="gate-group"><div class="gate-terminal">${heading}${twin ? `<small>· ${escapeHtml(group.side)}</small>` : ''}</div>
${group.rows.map(fileRow).join('\n')}</section>`;
}

/** The files under the terminals that ask. With no terminal known at all a heading says nothing, so there is none. */
function grouped(rows: readonly GateRow[], asker: GateAsker): readonly string[] {
  const groups = groupsOf(rows, asker);

  return groups.every((one) => one.name === undefined) ? rows.map(fileRow) : groups.map((one) => groupHtml(one, groups));
}

/** The rows of a read, or none. */
export const rowsOf = (read: GatesRead | undefined): readonly GateRow[] => (read?.kind === 'rows' ? read.rows : []);

/**
 * One sidebar list, of this window's own side and the others: only the files that wait for the person (issue #1228), newest first; an empty list says what fills it, and a side that was not read is named at the end.
 *
 * @param asker who asks at a file: the files stand under that terminal's name (issue #1254)
 * @param others the other sides, or `reading` until the first of them answered: an empty list may not be claimed yet
 */
export function gatesBody(read: GatesRead | undefined, gate: GateKind, others: OtherGates = [], asker: GateAsker = () => undefined): string {
  const rows = allRows(read, others)
    .filter((row) => row.gate === gate && row.state === 'waiting')
    .sort((a, b) => holdsNothing(a) - holdsNothing(b) || b.created.localeCompare(a.created));
  const drawn = [...grouped(rows, asker), ...ownNotRead(read)];

  return [...(drawn.length === 0 ? [emptyOf(gate, others)] : drawn), ...laterLine(gate, allFeatures(read, others)), ...sidesOf(others).filter(notRead).map(unreadLine)].join('\n');
}

/** The tests after a release stand below everything that holds one back. */
const holdsNothing = (row: GateRow): number => (row.manual?.kind === 'after' ? 1 : 0);

/** The work of every side whose manual tests stand in no round. */
export const allFeatures = (read: GatesRead | undefined, others: OtherGates): readonly ManualFeature[] =>
  [...(read?.kind === 'rows' ? read.features ?? [] : []), ...sidesOf(others).flatMap((one) => one.features ?? [])];

/** The checks that wait for a release: one quiet line, because there is nothing to do yet. */
function laterLine(gate: GateKind, features: readonly ManualFeature[]): readonly string[] {
  const waiting = features.filter((one) => gate === 'manual' && one.later.length > 0);
  const count = waiting.reduce((sum, one) => sum + one.later.length, 0);
  const rows = waiting.flatMap((one) => one.later.map((title) => `<div>${escapeHtml(title)} · ${escapeHtml(one.repoName)} · ${escapeHtml(one.branch)}</div>`));

  return count === 0 ? [] : [`<details class="gate-later"><summary>After a release: ${plural(count, 'test')}, nothing to do yet</summary>${rows.join('')}</details>`];
}

export const ownNotRead = (read: GatesRead | undefined): readonly string[] => (read?.kind === 'rows' ? [] : [notRows(read)]);
export const sidesOf = (others: OtherGates): readonly SideGates[] => (others === 'reading' ? [] : others);

/** The files of every side: this window's own first. */
export const allRows = (read: GatesRead | undefined, others: OtherGates): readonly GateRow[] => [...rowsOf(read), ...sidesOf(others).flatMap((one) => one.rows)];

const emptyOf = (gate: GateKind, others: OtherGates): string => (others === 'reading' ? notRows(undefined) : emptyText(gate, others));

/** The ⟳ at the right of a gate section's header: look now, on this side and the others. Off while that look runs (`data-pending-label`). */
export const LOOK_BUTTON = '<button type="button" class="look" data-command="refreshGates" data-pending-label="⟳" title="Look for gate files now" aria-label="Look for gate files now">⟳</button>';

/**
 * Whether a new read leaves the last list on screen: a read that failed once (a slow disk, a cut answer) is not news, and
 * an empty list in its place would hide a file that waits for the person. An older server (64) always lands.
 */
export const keepsLastList = (read: GatesRead, last: GatesRead | undefined): boolean => read.kind === 'none' && last?.kind === 'rows';
