import { credsSession, credsTerminalName } from './credsSession';
import { LOCAL_TITLE_PREFIX, uniqueTitleMatch, type TitleIdentity } from './credsSessionContract';
import { isLocalId } from './sessionLocalId';
import type { SavedRecord } from './sessionRecords';
import { readSavedStart, readTmux, type SavedStart, type TmuxReading } from './sessionsTmux';

/**
 * The tree of SAVED sessions: VM, then OS user, then session (epoch 4 E2, story s2, task t3; SPEC section D).
 *
 * <p>A PURE function of the two answers that opening the view reads, `creds_folders` and `creds_list`, and of the names of the
 * terminals that are open in this window. It makes no call and opens no connection. The tree lists what is SAVED as a creds
 * entry; a tmux session that was started in another way is not in it, and no text here says otherwise.</p>
 *
 * <p>The shapes it reads are the creds MCP's own (`dew_flow_creds_for_devs` · `src_mcp/src/McpJsonContext.cs`): `creds_list` answers an
 * array of entries <code>{id, name, kind, folder, host?, user?, command?, dependsOn}</code> and `creds_folders` an array of folders
 * <code>{id, name, parent?}</code> (the object forms <code>{entries}</code> and <code>{folders}</code> are read too). An element that
 * has not the fields it needs is counted, never guessed.</p>
 *
 * <ul>
 *   <li><b>Session</b>: a <code>terminal</code> entry whose saved command starts or attaches a named tmux session (`sessionsTmux.ts`).</li>
 *   <li><b>VM</b>: the one <code>ssh</code> host entry that the terminal entry depends on (<code>dependsOn</code> holds names); else the
 *       folder of the terminal entry when that folder is a folder of another one (a folder of the sessions folder). A session whose
 *       VM is not that clear is shown as text with the reason: the tree does not guess a host.</li>
 *   <li><b>OS user</b>: the user of the terminal entry, else the user of the host entry, else "user not known". A local target has no entry: the user that its record keeps.</li>
 * </ul>
 *
 * <p>A session whose VM name or tmux name does not pass the classes of `credsSession.ts` is a text node with the refusal of that
 * file, and has no action: the classes are reused through {@link credsSession}, not copied. A state that was not read is "not known",
 * never "stopped": the only state this tree can read is "open in this window".</p>
 */

/** The sentence of an empty `creds_list`: creds' own meaning (an empty list is nothing opened to agents, not an empty vault). */
export const NOTHING_OPENED_SENTENCE = 'Nothing is opened to agents in creds yet. In creds, open a host entry and a folder for sessions to agents. An empty list means that nothing was opened, not that the vault is empty.';

/** The sentence of an answer in a shape this reader does not know. */
export const UNREADABLE_SENTENCE = 'creds answered in a shape that coai cannot read. Update the CredsForDevs extension and coai.';

/** What the tree knows of a session's terminal: it is open in this window, or it is not known. Never "stopped". */
export type SessionState = 'open-here' | 'not-known';

/** Where a session is saved: a creds entry, a coai record (`sessionRecords.ts`), or both (one row; the entry of creds wins). */
export type SessionSource = 'creds' | 'coai' | 'both';

/** A session that has a legal VM name and a legal tmux name: the only node that may get an action. */
export interface SessionLeaf {
  readonly kind: 'session';
  readonly id: string;
  /** The tmux session's name. */
  readonly name: string;
  /** The name of the creds entry that saves it. */
  readonly entryName: string;
  /** The id of the creds entry (what a command sends to creds); empty for a coai record. */
  readonly entryId: string;
  /** The id of the host entry the session runs on (what `creds_open_terminal` takes); empty when the entry has no host entry (a folder of the sessions folder). */
  readonly hostEntryId: string;
  /** True when creds was read and does not list the host entry of this saved session on this machine (a record synced from another machine): it has no target, and creds is never called with its id. */
  readonly hostMissing: boolean;
  /** The Claude session id that the coai record of this session holds (a UUID), apart from the id of the saved command of a creds entry. */
  readonly claudeSessionId?: string | undefined;
  /** The folder that the coai record of a local session holds, and the Claude session ids that its id replaced (issue #1233). */
  readonly folder?: string | undefined;
  readonly earlier?: readonly string[] | undefined;
  /** True when the coai record of this session takes it out of "resume all" (the person's minus); it can still be resumed by hand. */
  readonly excluded?: true | undefined;
  /** The folder that creds lists for the host entry (`''` for none or not viewable); `undefined` when the host entry is not known. See `TitleIdentity`. */
  readonly hostFolder?: string | undefined;
  readonly source: SessionSource;
  readonly vm: string;
  /** `<vm> [<session>]`: what creds answers as the `terminal` of the call, the last part of the editor terminal's title (`Creds SSH: [folder / ]<vm> [<session>]`). */
  readonly terminal: string;
  /** What the saved command starts in a NEW session (creds plan section 16). */
  readonly saved: SavedStart;
  readonly state: SessionState;
}

/** A node that is shown as text, with the reason, and has no action. */
export interface TextLeaf {
  readonly kind: 'text';
  readonly id: string;
  readonly label: string;
  readonly reason: string;
}

export interface UserNode {
  readonly kind: 'user';
  readonly id: string;
  readonly label: string;
  /** False when neither the entry nor its host says the user (or, for a local target, when coai has not read it). */
  readonly known: boolean;
  /** True under a local target (`sessionLocalId.ts`): no creds entry says its user, coai reads it. */
  readonly local: boolean;
  readonly sessions: readonly (SessionLeaf | TextLeaf)[];
}

export interface VmNode {
  readonly kind: 'vm';
  readonly id: string;
  readonly label: string;
  readonly users: readonly UserNode[];
}

/** What the two answers make. */
export type TreeResult =
  | { readonly kind: 'tree'; readonly vms: readonly VmNode[]; readonly noVm: readonly TextLeaf[]; readonly unreadable: number; readonly notice?: string }
  | { readonly kind: 'nothing-opened'; readonly sentence: string }
  | { readonly kind: 'no-sessions'; readonly sentence: string }
  | { readonly kind: 'unreadable'; readonly sentence: string };

export interface TreeInput {
  /** The body of `creds_list`. */
  readonly entries: unknown;
  /** The body of `creds_folders`; `undefined` when it was not read (no folder is then known). */
  readonly folders: unknown;
  /** The names of the terminals open in this window; `undefined` when they were not read. */
  readonly openTerminals: readonly string[] | undefined;
  /** The records of coai's own storage. They are shown whatever creds answered (a locked, refused or partial answer never removes one); `notice` then says what creds answered. */
  readonly records?: readonly SavedRecord[] | undefined;
  /** Whether a LOCAL target (`sessionLocalId.ts`) can be opened from this window; a local record that cannot is shown as not on this machine. Absent: none can. */
  readonly localHere?: LocalHere | undefined;
}

/** Whether the local target of this id can be opened from this window (this PC, and from a WSL window its own distro only). */
export type LocalHere = (id: string) => boolean;

const NO_LOCAL: LocalHere = () => false;

interface Entry {
  readonly id: string;
  readonly name: string;
  readonly kind: string;
  readonly folder: string;
  readonly user: string | undefined;
  readonly command: string | undefined;
  readonly dependsOn: readonly string[];
}

interface Folder {
  readonly id: string;
  readonly name: string;
  readonly parent: string | undefined;
}

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);
const isString = (value: unknown): value is string => typeof value === 'string';
const text = (value: unknown): string | undefined => (isString(value) && value !== '' ? value : undefined);

/** The array in an answer: the array itself, or the array under `key` of an object. */
function listIn(body: unknown, key: string): readonly unknown[] | undefined {
  if (Array.isArray(body)) {
    return body;
  }

  return isObject(body) && Array.isArray(body[key]) ? body[key] : undefined;
}

/** The texts of the `keys` of an object, all of them, or `undefined` when one is missing or empty. */
function requiredTexts(value: Record<string, unknown>, keys: readonly string[]): readonly string[] | undefined {
  const found = keys.map((key) => text(value[key])).filter(isString);

  return found.length === keys.length ? found : undefined;
}

function entryOf(value: Record<string, unknown>): Entry | undefined {
  const required = requiredTexts(value, ['id', 'name', 'kind']);

  return required === undefined ? undefined : entryFrom(required, value);
}

const entryFrom = ([id, name, kind]: readonly string[], value: Record<string, unknown>): Entry => ({
  id, name, kind, folder: text(value.folder) ?? '', user: text(value.user), command: text(value.command),
  dependsOn: Array.isArray(value.dependsOn) ? value.dependsOn.filter(isString) : [],
});

function folderOf(value: Record<string, unknown>): Folder | undefined {
  const required = requiredTexts(value, ['id', 'name']);

  return required === undefined ? undefined : { id: required[0], name: required[1], parent: text(value.parent) };
}

/** Every element that reads, and how many did not. */
function readAll<T>(list: readonly unknown[], read: (value: Record<string, unknown>) => T | undefined): { readonly items: readonly T[]; readonly skipped: number } {
  const items = list.map((one) => (isObject(one) ? read(one) : undefined)).filter((item): item is T => item !== undefined);

  return { items, skipped: list.length - items.length };
}

type Vm = { readonly kind: 'vm'; readonly key: string; readonly label: string; readonly user: string | undefined; readonly hostId?: string; readonly folder?: string };

/** Why a session has no VM, as a text node: it is shown, and nothing is guessed. */
const AMBIGUOUS_HOSTS = 'This entry depends on more than one host entry, so coai does not know which VM the session runs on.';
const NO_HOST = 'creds does not say which host this session runs on: the entry depends on no host entry and is not in a folder of the sessions folder.';

/** The VM that a host entry is, or `undefined` when the session depends on no host entry. More than one host entry is `'ambiguous'`. */
function hostVm(session: Entry, hosts: readonly Entry[]): Vm | 'ambiguous' | undefined {
  const named = hosts.filter((host) => session.dependsOn.includes(host.name));
  const [host] = named;
  if (named.length > 1 || host === undefined) {
    return named.length > 1 ? 'ambiguous' : undefined;
  }

  return { kind: 'vm', key: `host:${host.id}`, label: host.name, user: host.user, hostId: host.id, folder: host.folder };
}

/** The VM that a folder of the sessions folder is: the one folder of that name, when it has a parent. */
function folderVm(session: Entry, folders: readonly Folder[]): Vm | undefined {
  const matches = folders.filter((folder) => folder.name === session.folder);
  const [folder] = matches;

  return matches.length === 1 && folder.parent !== undefined ? { kind: 'vm', key: `folder:${folder.id}`, label: folder.name, user: undefined } : undefined;
}

/** The VM of a session entry, or the reason it has none; see the file's remark. */
function vmOf(session: Entry, hosts: readonly Entry[], folders: readonly Folder[]): Vm | string {
  const host = hostVm(session, hosts);

  return host === 'ambiguous' ? AMBIGUOUS_HOSTS : (host ?? folderVm(session, folders) ?? NO_HOST);
}

function byLabel(a: { readonly label: string }, b: { readonly label: string }): number {
  if (a.label === b.label) {
    return 0;
  }

  return a.label < b.label ? -1 : 1;
}

const textLeaf = (entry: Entry, reason: string): TextLeaf => ({ kind: 'text', id: `text:${entry.id}`, label: entry.name, reason });

const UNNAMED = 'The saved command starts tmux without a session name, so coai cannot tell which session it is.';
const OWN_SOCKET = 'The saved command uses a tmux server of its own (-L or -S), which coai cannot ask creds for, so it offers no action: a session of the same name on the default server is another one.';
const UNREADABLE_COMMAND = 'coai cannot read the saved command (a quote or a backslash that is not closed, or a stray semicolon), so it offers no action. Correct the command in the saved entry.';
/** Why a saved command that names no session that coai can open has no action. */
const NO_ACTION: Readonly<Record<Exclude<TmuxReading['kind'], 'named'>, string>> = { none: UNNAMED, unnamed: UNNAMED, unreadable: UNREADABLE_COMMAND, 'own-socket': OWN_SOCKET };
const NOT_A_CREDS_NAME = 'This name is not a creds terminal name.';

function sessionLeaf(entry: Entry, read: { readonly host: string; readonly session: string }, around: { readonly hostId: string; readonly folder: string | undefined }): SessionLeaf {
  const terminal = `${read.host} [${read.session}]`;

  return {
    kind: 'session', id: `session:${entry.id}`, name: read.session, entryName: entry.name, entryId: entry.id, hostMissing: false, hostEntryId: around.hostId, source: 'creds', vm: read.host, terminal,
    saved: readSavedStart(entry.command ?? ''), hostFolder: around.folder,
    state: 'not-known',
  };
}

/** The leaf of a session entry whose command starts the tmux session `name`, in the VM `vm`: a session when both names are legal, else text with the refusal. */
function namedLeaf(entry: Entry, name: string, vm: Vm): SessionLeaf | TextLeaf {
  const read = credsSession(credsTerminalName(vm.label, name));
  if (read.kind === 'session') {
    return sessionLeaf(entry, read, { hostId: vm.hostId ?? '', folder: vm.folder });
  }

  return textLeaf(entry, read.kind === 'malformed' ? read.refusal : NOT_A_CREDS_NAME);
}

/** The leaf of a session entry whose command starts a tmux session (`reading`), in the VM `vm`. */
const leafOf = (entry: Entry, reading: TmuxReading, vm: Vm): SessionLeaf | TextLeaf =>
  (reading.kind === 'named' ? namedLeaf(entry, reading.name, vm) : textLeaf(entry, NO_ACTION[reading.kind]));

interface UserGroup { readonly label: string; readonly known: boolean; readonly leaves: (SessionLeaf | TextLeaf)[] }

interface Group { readonly label: string; readonly users: Map<string, UserGroup> }

interface Placed { readonly vms: Map<string, Group>; readonly noVm: TextLeaf[]; readonly open: readonly string[] | undefined; readonly hosts: readonly Entry[]; readonly localHere: LocalHere }

/** The value under `key`, made and stored first when there is none. */
function getOrCreate<K, V>(map: Map<K, V>, key: K, make: () => V): V {
  let value = map.get(key);
  if (value === undefined) {
    value = make();
    map.set(key, value);
  }

  return value;
}

/** Puts a leaf under its VM and its user, making either when it is new. */
function place(vms: Map<string, Group>, vm: Vm, entry: Entry, leaf: SessionLeaf | TextLeaf): void {
  placeUnder(vms, vm, entry.user ?? vm.user, leaf);
}

/** Puts a leaf under its VM and the user `userName`. */
function placeUnder(vms: Map<string, Group>, vm: Vm, userName: string | undefined, leaf: SessionLeaf | TextLeaf): void {
  const group = getOrCreate(vms, vm.key, () => ({ label: vm.label, users: new Map() }));
  const user = getOrCreate(group.users, userName ?? '', () => ({ label: userName ?? 'user not known', known: userName !== undefined, leaves: [] }));
  user.leaves.push(leaf);
}

/** The one item that has this name; none or several give `undefined`: no host is guessed. The rule by which a folder or a VM name is resolved to its ssh host entry, for the tree and the controller alike. */
export function uniqueByName<T extends { readonly name: string }>(items: readonly T[], name: string): T | undefined {
  const named = items.filter((item) => item.name === name);

  return named.length === 1 ? named[0] : undefined;
}

/** A VM that has no host entry (a folder of the sessions folder) gets the one ssh entry that has its name, as the controller resolves it; none or several leave it as it is: no host is guessed. */
function withHost(vm: Vm, hosts: readonly Entry[]): Vm {
  const host = vm.hostId === undefined ? uniqueByName(hosts, vm.label) : undefined;

  return host === undefined ? vm : { ...vm, hostId: host.id, folder: host.folder, user: host.user };
}

function placeOne(placed: Placed, entry: Entry, around: { readonly hosts: readonly Entry[]; readonly folders: readonly Folder[] }): void {
  const reading = readTmux(entry.command ?? '');
  if (reading.kind === 'none') {
    return;
  }
  const vm = vmOf(entry, around.hosts, around.folders);
  if (typeof vm === 'string') {
    placed.noVm.push(textLeaf(entry, vm));

    return;
  }
  const placedVm = withHost(vm, around.hosts);
  place(placed.vms, placedVm, entry, leafOf(entry, reading, placedVm));
}

const isTerminalWithCommand = (entry: Entry): boolean => entry.kind === 'terminal' && entry.command !== undefined;

function placeAll(entries: readonly Entry[], folders: readonly Folder[], open: readonly string[] | undefined, localHere: LocalHere | undefined): Placed {
  const hosts = entries.filter((entry) => entry.kind === 'ssh');
  const placed: Placed = { vms: new Map(), noVm: [], open, hosts, localHere: localHere ?? NO_LOCAL };
  const around = { hosts, folders };
  for (const entry of entries.filter(isTerminalWithCommand)) {
    placeOne(placed, entry, around);
  }

  return placed;
}

const leafLabel = (leaf: SessionLeaf | TextLeaf): string => (leaf.kind === 'session' ? leaf.name : leaf.label);

function toUser(vmKey: string, userKey: string, user: UserGroup): UserNode {
  return {
    kind: 'user', id: `user:${vmKey}/${userKey}`, label: user.label, known: user.known, local: isLocalKey(vmKey),
    sessions: [...user.leaves].sort((a, b) => byLabel({ label: leafLabel(a) }, { label: leafLabel(b) })),
  };
}

function toVm(key: string, group: Group): VmNode {
  const users = [...group.users.entries()].map(([userKey, user]) => toUser(key, userKey, user)).sort(byLabel);

  return { kind: 'vm', id: `vm:${key}`, label: group.label, users };
}

const entriesOf = (count: number): string => `${count} ${count === 1 ? 'entry' : 'entries'}`;

const noSessions = (count: number, skipped: number): TreeResult => ({
  kind: 'no-sessions',
  sentence: `creds lists ${entriesOf(count + skipped)}, and none ${skipped === 0 ? 'of them' : 'that could be read'} is a saved tmux session: a terminal entry whose command is tmux new or tmux attach with a session name.${skipped === 0 ? '' : ` ${entriesOf(skipped)} could not be read.`}`,
});

/** Puts the records among the placed sessions: a record of a session that creds saves too marks that row, any other is a row of its own under the VM of its host entry. */
function placeRecords(placed: Placed, records: readonly SavedRecord[], hosts: readonly Entry[] | undefined): void {
  for (const record of records) {
    if (!markedBoth(placed, record)) {
      placeRecord(placed, record, hosts);
    }
  }
}

/** What a record says of its row besides the names: the Claude session id, its folder, the ids it replaced and the mark; only the fields that the record holds. */
const idOf = (record: SavedRecord): Pick<SavedRecord, 'claudeSessionId' | 'folder' | 'earlier' | 'excluded'> =>
  Object.fromEntries((['claudeSessionId', 'folder', 'earlier', 'excluded'] as const).filter((key) => record[key] !== undefined).map((key) => [key, record[key]]));

/** Marks EVERY row of creds that is the session of `record` as saved in both (two entries may save the same host entry and session); `false` when creds has no such row. */
function markedBoth(placed: Placed, record: SavedRecord): boolean {
  let marked = false;
  for (const group of placed.vms.values()) {
    for (const user of group.users.values()) {
      user.leaves.forEach((one, at) => {
        if (one.kind === 'session' && one.hostEntryId === record.hostEntryId && one.name === record.sessionName) {
          user.leaves[at] = { ...one, source: 'both', ...idOf(record) };
          marked = true;
        }
      });
    }
  }

  return marked;
}

/** The VM of a record: the host entry when creds lists it (its name and user), else the record's own text. */
const recordVm = (record: SavedRecord, host: Entry | undefined): Vm => (host === undefined
  ? { kind: 'vm', key: `host:${record.hostEntryId}`, label: record.hostName, user: record.user, hostId: record.hostEntryId }
  : { kind: 'vm', key: `host:${host.id}`, label: host.name, user: host.user, hostId: host.id, folder: host.folder });

/** The row of a record, as it is shown under the VM named `label`. */
function recordLeaf(record: SavedRecord, vm: Vm, hostMissing: boolean): SessionLeaf {
  const label = vm.label;
  // A local session's terminal text is its whole title (`credsSessionContract.ts`, LOCAL_TITLE_PREFIX): it never matches a creds title.
  const terminal = `${isLocalId(record.hostEntryId) ? LOCAL_TITLE_PREFIX : ''}${label} [${record.sessionName}]`;

  return {
    kind: 'session', id: `record:${record.hostEntryId}/${record.sessionName}`, name: record.sessionName, entryName: '', entryId: '', hostEntryId: record.hostEntryId, hostMissing, source: 'coai',
    vm: label, terminal, saved: { kind: 'claude' }, ...idOf(record), hostFolder: vm.folder, state: 'not-known',
  };
}

/** The row of a record that creds does not save (`hosts` is `undefined` when no list of creds was read: then no record is marked as missing its host): under the VM of its host entry, under the user of the host entry or of the record. */
function placeRecord(placed: Placed, record: SavedRecord, hosts: readonly Entry[] | undefined): void {
  if (isLocalId(record.hostEntryId)) {
    // A local target is never listed by creds: it is "not on this machine" only when this window cannot open it (another PC, or a WSL window of another distro).
    const local: Vm = { kind: 'vm', key: `host:${record.hostEntryId}`, label: record.hostName, user: record.user, hostId: record.hostEntryId, folder: '' };
    placeUnder(placed.vms, local, local.user, recordLeaf(record, local, !placed.localHere(record.hostEntryId)));

    return;
  }
  const host = hosts?.find((one) => one.id === record.hostEntryId);
  const vm = recordVm(record, host);
  placeUnder(placed.vms, vm, vm.user, recordLeaf(record, vm, hosts !== undefined && host === undefined));
}

type PlacedTree = Extract<TreeResult, { readonly kind: 'tree' }>;

/** A session as a terminal title can tell it: its identity, the terminal text and the folder of its host entry. */
interface RowIdentity extends TitleIdentity {
  readonly key: string;
}

/** What two rows of one session share: the host entry and the session name (a row with no host entry id stands for itself). */
const identityOf = (leaf: SessionLeaf): string => (leaf.hostEntryId === '' ? leaf.id : `${leaf.hostEntryId}/${leaf.name}`);

/**
 * Sets the state of every session row from the terminals that are open in this window: "open in this window" when the title of one of them names the session, else "not known". A title holds an entry
 * NAME and a folder, not a host entry id, so it names a session only when no other host entry's session answers to it too (`uniqueTitleMatch`): two host entries that share a name are told apart by their
 * folders, and when that does not decide, neither row is called open.
 */
function stated(placed: Placed): void {
  const named = namedSessions(placed);
  for (const group of placed.vms.values()) {
    for (const user of group.users.values()) {
      user.leaves.forEach((one, at) => {
        user.leaves[at] = one.kind === 'session' && named.has(identityOf(one)) ? { ...one, state: 'open-here' } : one;
      });
    }
  }
}

/** The sessions (by identity) that the title of an open terminal names. */
function namedSessions(placed: Placed): ReadonlySet<string> {
  const identities = new Map<string, RowIdentity>();
  for (const group of placed.vms.values()) {
    for (const user of group.users.values()) {
      user.leaves.forEach((one) => { addIdentity(identities, one); });
    }
  }

  return new Set((placed.open ?? []).flatMap((name) => uniqueTitleMatch(name, [...identities.values()], placed.hosts)?.key ?? []));
}

function addIdentity(identities: Map<string, RowIdentity>, leaf: SessionLeaf | TextLeaf): void {
  if (leaf.kind === 'session') {
    identities.set(identityOf(leaf), { key: identityOf(leaf), terminal: leaf.terminal, folder: leaf.hostFolder, hostEntryId: leaf.hostEntryId === '' ? undefined : leaf.hostEntryId });
  }
}

/** The tree of the placed rows, or `undefined` when nothing was placed. */
function treeOfPlaced(placed: Placed, unreadable: number): PlacedTree | undefined {
  stated(placed);

  return placed.vms.size === 0 && placed.noVm.length === 0 ? undefined : { kind: 'tree', vms: localFirst(sortedByLabel([...placed.vms.entries()].map(([key, group]) => toVm(key, group)))), noVm: sortedByLabel(placed.noVm), unreadable };
}

/** The VMs of local targets first (issue #1167), each part in the order it had. */
const localFirst = (vms: readonly VmNode[]): VmNode[] => [...vms.filter(isLocalVm), ...vms.filter((vm) => !isLocalVm(vm))];

/** Whether the key of a VM (`host:<id>`) is a local target's. What is left of a `folder:<id>` key starts with `r:`, which no local id does. */
const isLocalKey = (key: string): boolean => isLocalId(key.slice('host:'.length));

const isLocalVm = (vm: VmNode): boolean => isLocalKey(vm.id.slice('vm:'.length));

/** The nodes in the order of their labels; the list that was given is sorted in place. */
function sortedByLabel<T extends { readonly label: string }>(nodes: T[]): T[] {
  nodes.sort(byLabel);

  return nodes;
}

function treeOfEntries(entries: { readonly items: readonly Entry[]; readonly skipped: number }, input: TreeInput): TreeResult {
  const folders = readAll(listIn(input.folders, 'folders') ?? [], folderOf).items;
  const placed = placeAll(entries.items, folders, input.openTerminals, input.localHere);
  placeRecords(placed, input.records ?? [], placed.hosts);

  return treeOfPlaced(placed, entries.skipped) ?? noSessions(entries.items.length, entries.skipped);
}

/** The tree of what creds answered alone. */
function treeOfCreds(input: TreeInput): TreeResult {
  const entryList = listIn(input.entries, 'entries');
  if (entryList === undefined) {
    return { kind: 'unreadable', sentence: UNREADABLE_SENTENCE };
  }

  return entryList.length === 0 ? { kind: 'nothing-opened', sentence: NOTHING_OPENED_SENTENCE } : treeOfEntries(readAll(entryList, entryOf), input);
}

/** The ssh host entries of a list of creds that was read, or `undefined` when none was (locked, refused, unreachable, not a list): only a list that was read can say that a host is not on this machine. */
function hostsRead(entries: unknown): readonly Entry[] | undefined {
  const list = listIn(entries, 'entries');

  return list === undefined ? undefined : readAll(list, entryOf).items.filter((entry) => entry.kind === 'ssh');
}

/** The tree of the records alone (no list of creds was read: it is locked, refused, unreachable or not read yet), or `undefined` when there is no record. Nothing here says anything of creds.
 * `lastEntries` is the list of the last read that worked: its host entries only tell whose an open terminal is (another host may have the same title); they never say that a host is missing now. */
export function buildRecordsTree(records: readonly SavedRecord[], openTerminals: readonly string[] | undefined, hosts?: readonly Entry[], lastEntries?: unknown, localHere: LocalHere = NO_LOCAL): PlacedTree | undefined {
  const placed: Placed = { vms: new Map(), noVm: [], open: openTerminals, hosts: hosts ?? hostsRead(lastEntries) ?? [], localHere };
  placeRecords(placed, records, hosts);

  return treeOfPlaced(placed, 0);
}

/**
 * The tree of the saved sessions in `input`; see the file's remark. The records of coai's own storage are rows whatever creds answered: when creds answered no list (nothing opened, no session, a shape that is not
 * read), the result is a tree of the records with the creds sentence as its `notice`. With no records the result is exactly what creds' answer makes.
 */
export function buildSessionsTree(input: TreeInput): TreeResult {
  const creds = treeOfCreds(input);

  if (creds.kind === 'tree') {
    return creds;
  }
  const only = buildRecordsTree(input.records ?? [], input.openTerminals, hostsRead(input.entries), undefined, input.localHere);

  return only === undefined ? creds : { ...only, notice: creds.sentence };
}
