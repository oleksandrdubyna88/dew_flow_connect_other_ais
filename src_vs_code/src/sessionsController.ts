import type { CredsMcpClient } from './credsMcpClient';
import type { CredsOutcome } from './credsMcpWire';
import type { TitleIdentity } from './credsSessionContract';
import type { SessionTarget } from './sessionCommands';
import type { SavedRecord } from './sessionRecords';
import { buildRecordsTree, buildSessionsTree, uniqueByName, UNREADABLE_SENTENCE, type LocalHere, type SessionLeaf, type TreeResult } from './sessionsTree';
import { viewItems, type Load, type ViewItem } from './sessionsView';

/**
 * What the view of the saved sessions reads and when (epoch 4 E2, story s2, task t3).
 *
 * <p>Opening the view is ONE `creds_folders` call and ONE `creds_list` call, made together, and no ssh connection; what they answered
 * is kept until a refresh. A refresh forgets it and asks the view to read again. A change of the open terminals builds the tree again
 * from what was kept and calls creds no more. A call that failed is a sentence in the view, never an empty tree.</p>
 *
 * <p>The client and the list of open terminals are given, so a test hands in a client of its own (a fake creds MCP child) and a fixed list.</p>
 */

/** What the controller needs of the editor: the names of the terminals that are open in this window. */
export interface SessionsHost {
  readonly terminalNames: () => readonly string[];
}

interface Kept {
  readonly entries: unknown;
  readonly folders: unknown;
  readonly foldersNote: string;
}

type Read = { readonly kind: 'ok'; readonly kept: Kept } | { readonly kind: 'failed'; readonly load: Load };

/** The sentence of an outcome that is not a body: a failure's own sentence, or the error and hint of a refusal. */
function problemOf(outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): { readonly sentence: string; readonly hint: string } {
  return outcome.kind === 'refused' ? { sentence: outcome.error, hint: outcome.hint } : { sentence: outcome.sentence, hint: '' };
}

/** A problem as one text: the sentence, then the hint when there is one. */
const joined = (problem: { readonly sentence: string; readonly hint: string }): string => (problem.hint === '' ? problem.sentence : `${problem.sentence} ${problem.hint}`);

/** A host entry that a new session can be bound to. */
export interface HostChoice {
  readonly id: string;
  readonly name: string;
  /** The user of the host entry, when it has one: shown with the session. */
  readonly user?: string | undefined;
  /** The folder of the host entry ('' for none): it is in the title of the terminal that creds opens, so it tells this host entry from another of the same name. */
  readonly folder: string;
}

/** Where ssh goes for a host entry. */
export interface HostAddress {
  readonly destination: string;
  /** 22 when the entry has none. */
  readonly port: number;
}

/** A saved session with what a terminal's title is matched by. */
export interface TitledSession extends TitleIdentity {
  readonly session: string;
}

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

/** Whether the body of `creds_list` has a shape that is read: an array, or an object with an array `entries` (an empty one is a list that holds nothing). */
const isList = (body: unknown): boolean => Array.isArray(body) || (isObject(body) && Array.isArray(body.entries));

/** The elements of the body of `creds_list` (an array, or an object with `entries`). */
function listOf(body: unknown): readonly unknown[] {
  if (Array.isArray(body)) {
    return body;
  }

  return isObject(body) && Array.isArray(body.entries) ? body.entries : [];
}

/** The host choice an `ssh` entry makes, when it has an id and a name. */
const hostOf = (one: unknown): HostChoice | undefined => (isObject(one) && one.kind === 'ssh' ? named(one) : undefined);

/** The user of a host entry as a field that is there only when it is a nonempty text. */
const userOf = (one: Record<string, unknown>): { readonly user?: string } => (typeof one.user === 'string' && one.user !== '' ? { user: one.user } : {});

/** The address of an entry; none without a host, or with a port that is not one. */
export function addressOf(entry: Record<string, unknown>): HostAddress | undefined {
  const port = Number(entry.port ?? 22);

  return isText(entry.host) && isPort(port) ? { destination: [...Object.values(userOf(entry)), entry.host].join('@'), port } : undefined;
}

const isText = (value: unknown): value is string => typeof value === 'string' && value !== '';

const isPort = (port: number): boolean => Number.isInteger(port) && port > 0 && port < 65_536;

const named = (one: Record<string, unknown>): HostChoice | undefined => (typeof one.id === 'string' && typeof one.name === 'string' ? { id: one.id, name: one.name, folder: typeof one.folder === 'string' ? one.folder : '', ...userOf(one) } : undefined);

/** What the controller needs of the records of coai's own storage. */
export interface RecordsSource {
  readonly list: () => readonly SavedRecord[];
}

/** The session leaves of a tree. */
const leavesOf = (tree: TreeResult | undefined): readonly SessionLeaf[] =>
  (tree?.kind === 'tree' ? tree.vms.flatMap((vm) => vm.users.flatMap((user) => user.sessions.flatMap((one) => (one.kind === 'session' ? [one] : [])))) : []);

/** The Claude session id of the coai record of a session, as the field of its target: the resume takes it before the id of the saved command; and whether a coai record keeps what a resume learns. */
const recordIdOf = (session: SessionLeaf): { readonly recordId?: string; readonly recordFolder?: string; readonly recordKept: boolean } => ({ ...(session.folder === undefined ? {} : { recordFolder: session.folder }), ...(session.claudeSessionId === undefined ? {} : { recordId: session.claudeSessionId }), recordKept: session.source !== 'creds' });

/** The session leaves under a VM or user row of a tree (`vm:<key>` or `user:<vm key>/<user key>`); none for any other id. */
function leavesUnder(tree: TreeResult | undefined, rowId: string): readonly SessionLeaf[] {
  const vms = tree?.kind === 'tree' ? tree.vms : [];
  const users = vms.flatMap((vm) => (vm.id === rowId ? vm.users : vm.users.filter((user) => user.id === rowId)));

  return users.flatMap((user) => user.sessions.flatMap((one) => (one.kind === 'session' ? [one] : [])));
}

/** The sentence of a read that failed, or `undefined` for one that worked. */
const failureOf = (read: Read): string | undefined => (read.kind === 'failed' && read.load.kind === 'failed' ? joined(read.load) : undefined);

export class SessionsController {
  private loading: Promise<Read> | undefined;
  private tree: TreeResult | undefined;
  /** What the last read that worked answered: kept so that a later read that fails can still build the creds half of the tree against the records of now. */
  private lastGood: Kept | undefined;
  /** The records alone, built when the list of creds could not be read: they are still rows, and the reconnect still finds them. */
  private recordsTree: TreeResult | undefined;
  private entries: unknown;
  /** The sentence of the last read that failed; `undefined` when the last read worked or none has ended. */
  private failure: string | undefined;

  public constructor(
    private readonly client: Pick<CredsMcpClient, 'call' | 'waiting'>,
    private readonly host: SessionsHost,
    private readonly changed: () => void,
    /** Called each time the tree is built from what was read: the reconnect machines compare their sessions with the saved ones. */
    private readonly onTree: () => void = () => undefined,
    /** The records of coai's own storage; none when the module has no storage. A failed or partial read of creds never changes them. */
    private readonly records: RecordsSource = { list: () => [] },
    /** Whether a local target (a WSL distro, this machine) can be opened from this window: a local record that cannot has no target. */
    private readonly localHere: LocalHere = () => false,
  ) {}

  /** The rows of the view. The first call reads; the next calls answer what was read, until {@link refresh}. */
  public async items(): Promise<readonly ViewItem[]> {
    const loading = this.loading ?? this.read();
    this.loading = loading;
    const read = await loading;
    if (this.loading !== loading) {
      // A refresh began a newer read while this one waited, and creds may answer out of order: this one's result is not the state of the view. The caller gets the newer rows.
      return this.items();
    }
    this.failure = failureOf(read);

    return read.kind === 'failed' ? this.renderFailed(read.load) : this.render(read.kept);
  }

  /** Why the last read of creds failed, as one sentence; `undefined` when it did not. */
  public readFailure(): string | undefined {
    return this.failure;
  }

  /**
   * The records changed (one was added or removed): the trees are built again from what was kept at once, so a removed record stops being a row (and the reconnect hears of it) before the view reads again, which
   * may be late or never (a hidden view); creds is not asked.
   */
  public recordsChanged(): void {
    this.rebuild();
    this.changed();
  }

  /** Forgets what was read and asks the view to read again. */
  public refresh(): void {
    this.loading = undefined;
    this.changed();
  }

  /** The open terminals changed: the states are read again from the editor, creds is not asked. */
  public terminalsChanged(): void {
    this.changed();
  }

  /** The sessions under a VM row or a user row of the view, as the last trees have them: what "resume all" of that row works on. */
  public sessionsUnder(rowId: string): readonly SessionLeaf[] {
    // The tree the view shows: after a failed read only the records are shown (the creds half of the last good read is kept for the reconnect, not shown).
    return leavesUnder(this.recordsTree ?? this.tree, rowId);
  }

  /** The label of a VM row or a user row (`''` when there is none): what the summary of "resume all" names. */
  public labelOf(rowId: string): string {
    const vms = [this.tree, this.recordsTree].flatMap((tree) => (tree?.kind === 'tree' ? tree.vms : []));

    return [...vms, ...vms.flatMap((vm) => vm.users)].find((row) => row.id === rowId)?.label ?? '';
  }

  /** The session of a row of the view (`session:<entry id>` or `record:<host entry id>/<session>`), as the last tree has it. */
  public sessionOfRow(rowId: string): SessionLeaf | undefined {
    return this.sessions().find((one) => one.id === rowId);
  }

  /** The key (row id) of the session `session` on the host entry `hostEntryId`, or `undefined` when the view has none: a terminal that opened late is tracked by it. */
  public rowKeyOf(hostEntryId: string, session: string): string | undefined {
    return this.sessions().find((one) => one.hostEntryId === hostEntryId && one.name === session)?.id;
  }

  /** The host entry of the session of a row (its id and its folder), or `undefined` when the row is gone or has no host entry id (a creds entry whose VM is a folder): what keeps a session the same session when only its row key changes, and what tells two host entries of one name apart in a terminal's title. */
  public hostOfRow(key: string): { readonly hostEntryId: string; readonly folder: string | undefined } | undefined {
    const session = this.sessionOfRow(key);

    return session === undefined || session.hostEntryId === '' ? undefined : { hostEntryId: session.hostEntryId, folder: session.hostFolder };
  }

  /**
   * The row of a session as it will be when it is used: the key (row id) of the row that shows the session of `key` NOW, asked later, because a row key changes while the session stays (a creds entry came or went, the
   * record stayed) and a wait (a consent dialog, a button on a notice) is long enough for that. `undefined` when no row shows the session any more (it was removed). A session that has no host entry id stands for its row.
   */
  public followRow(key: string): () => string | undefined {
    const session = this.sessionOfRow(key);
    if (session === undefined || session.hostEntryId === '') {
      return () => (this.isSaved(key) ? key : undefined);
    }
    const { hostEntryId, name } = session;

    return () => this.rowKeyOf(hostEntryId, name);
  }

  /** Whether the session with this key (the id of its row, `session:<entry id>` or `record:<host entry id>/<session>`) is still a row of the view (a creds entry or a coai record). */
  public isSaved(key: string): boolean {
    return this.sessionOfRow(key) !== undefined;
  }

  /** Whether the row `key` still shows THIS session: its name, and its host entry when that is known. The key of a creds entry stays when the entry is edited into another session. */
  public shows(key: string, name: string, hostEntryId: string | undefined): boolean {
    const row = this.sessionOfRow(key);

    return row?.name === name && (hostEntryId === undefined || row.hostEntryId === hostEntryId);
  }

  /** What `creds_open_terminal` takes for the session with this key: the host entry, the tmux session name, and what its saved command starts in a new session. `undefined` when the session is gone or its host is not ONE ssh entry. */
  public targetOf(key: string): SessionTarget | undefined {
    const session = this.sessionOfRow(key);

    return session === undefined ? undefined : this.targetFor(session);
  }

  /** The target of a leaf: the host entry it records, else the one ssh entry that has its VM's name. A session whose host entry this machine lacks has none: creds is never called with a stale id. */
  private targetFor(session: SessionLeaf): SessionTarget | undefined {
    if (session.hostMissing) {
      return undefined;
    }
    const hostEntryId = session.hostEntryId === '' ? this.hostEntryId(session.vm) : session.hostEntryId;

    return hostEntryId === undefined ? undefined : { hostEntryId, session: session.name, saved: session.saved, ...recordIdOf(session) };
  }

  /** The `ssh` host entries of the last list: what a new session can be bound to. */
  public hostChoices(): readonly HostChoice[] {
    return listOf(this.entries).flatMap((one) => hostOf(one) ?? []);
  }

  /** The id of the host entry named `name`, when exactly one `ssh` entry has that name. */
  public hostEntryId(name: string): string | undefined {
    return uniqueByName(this.hostChoices(), name)?.id;
  }

  /** The host entry `id` as ssh is given it: `user@host` (or the host alone) and its port; `undefined` when creds does not list it as an ssh entry with a host. */
  public hostAddress(id: string): HostAddress | undefined {
    const entry = listOf(this.entries).find((one): one is Record<string, unknown> => isObject(one) && one.kind === 'ssh' && one.id === id);

    return entry === undefined ? undefined : addressOf(entry);
  }

  /** Every saved session as the title of a terminal can tell it, one for each host entry and name. */
  public titledSessions(): readonly TitledSession[] {
    const all = this.sessions().map((one): TitledSession => ({ terminal: one.terminal, folder: one.hostFolder, hostEntryId: this.targetFor(one)?.hostEntryId, session: one.name }));

    return [...new Map(all.map((one) => [`${one.hostEntryId ?? ''}/${one.terminal}`, one])).values()];
  }

  private sessions(): readonly SessionLeaf[] {
    return [...leavesOf(this.tree), ...leavesOf(this.recordsTree)];
  }

  /** The trees again, from the last read and the records of now: what `render` and `renderFailed` build, without the rows. Nothing was read yet, nothing is built. */
  private rebuild(): void {
    if (this.failure !== undefined) {
      this.recordsTree = buildRecordsTree(this.records.list(), this.host.terminalNames(), undefined, this.lastGood?.entries, this.localHere);
    }
    if (this.lastGood !== undefined) {
      this.tree = buildSessionsTree({ entries: this.lastGood.entries, folders: this.lastGood.folders, openTerminals: this.host.terminalNames(), records: this.records.list(), localHere: this.localHere });
    }
    this.onTree();
  }

  private render(kept: Kept): readonly ViewItem[] {
    const tree = buildSessionsTree({ entries: kept.entries, folders: kept.folders, openTerminals: this.host.terminalNames(), records: this.records.list(), localHere: this.localHere });
    this.tree = tree;
    this.lastGood = kept;
    this.recordsTree = undefined;
    this.entries = kept.entries;
    this.onTree();

    return viewItems(this.client.waiting(), { kind: 'ready', tree, foldersNote: kept.foldersNote });
  }

  /** The list could not be read: the problem, and the records of coai's own storage under it. The creds half of the last good read is kept for the reconnect (built again against the records of now), not shown. */
  private renderFailed(load: Load): readonly ViewItem[] {
    const records = buildRecordsTree(this.records.list(), this.host.terminalNames(), undefined, this.lastGood?.entries, this.localHere);
    this.recordsTree = records;
    this.tree = this.lastGood === undefined ? this.tree : buildSessionsTree({ entries: this.lastGood.entries, folders: this.lastGood.folders, openTerminals: this.host.terminalNames(), records: this.records.list(), localHere: this.localHere });
    this.onTree();

    return viewItems(this.client.waiting(), load.kind === 'failed' ? { ...load, records } : load);
  }

  private async read(): Promise<Read> {
    const [folders, entries] = await Promise.all([this.client.call('creds_folders').result, this.client.call('creds_list').result]);
    // An answer that is no list is no read either: it must not replace the last good one, and the new-session command must say that the list could not be read.
    if (entries.kind !== 'ok' || !isList(entries.body)) {
      return { kind: 'failed', load: { kind: 'failed', ...(entries.kind === 'ok' ? { sentence: UNREADABLE_SENTENCE, hint: '' } : problemOf(entries)) } };
    }

    return { kind: 'ok', kept: keptOf(entries.body, folders) };
  }
}

/** What a read that worked keeps: the list, and the folders when they were read (else the note that says why sessions are grouped by host entry only). */
const keptOf = (entries: unknown, folders: CredsOutcome): Kept => ({
  entries,
  folders: folders.kind === 'ok' ? folders.body : undefined,
  foldersNote: folders.kind === 'ok' ? '' : `The folders could not be read, so sessions are grouped by host entry only. ${joined(problemOf(folders))}`,
});
