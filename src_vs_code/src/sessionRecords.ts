import { isSessionName } from './credsSession';
import { isLocalId } from './sessionLocalId';

/**
 * The saved record of a session, kept in coai's OWN storage (epoch 4 E2, story s3; owner decision 2026-12-12, option b). `creds_create` cannot make a terminal entry that depends on a host entry (creds
 * refuses `host` on a terminal), so a session that a person makes from the view is a record here: the host entry id, the session name, the text that is shown and an OPTIONAL Claude session id (a UUID;
 * owner 2026-12-12: it is not a credential and grants nothing; it is checked on write and on read and is never free text) and, for a local session, the folder its Claude ran in (issue #1233; a path of the folder class). No command, no key and no other free text is stored: the start of a
 * session is built at the call from fixed words (`sessionCommands.ts`), with this id and this folder.
 *
 * <p>The store is the editor's `globalState` (a `Memento`), registered with `setKeysForSync` so that the records follow the person to their other machines. A value that is not a record (a newer coai wrote
 * it) is never listed and never deleted: an add and a remove write the other values back as they were. Reading never writes. Nothing here is called with a failed or partial answer of creds: a record is
 * removed by the person's command only.</p>
 */

/** The ONE key of the store. */
export const SAVED_RECORDS_KEY = 'coai.sessions.saved';

/** What is stored of a session. `hostName` and `user` are shown; they are not trusted for any call. The `user` of a local target is the OS user that coai read there last (`localUserOf` of `sessionsLocal.ts`). */
export interface SavedRecord {
  readonly hostEntryId: string;
  readonly sessionName: string;
  readonly hostName: string;
  readonly user?: string | undefined;
  /** The id of the Claude session that runs in it (a UUID, lower case), when it is known: a typed id of a new session, or one that a later resume read. */
  readonly claudeSessionId?: string | undefined;
  /** The folder that the Claude of a LOCAL session ran in when coai read it last (`localClaude.ts`): Resume starts it there again. */
  readonly folder?: string | undefined;
  /** The ids that `claudeSessionId` replaced, the last one first, at most {@link EARLIER_MAX}: a terminal that the editor revives runs its OLD words again, so the id read then may be the older one (issue #1233). */
  readonly earlier?: readonly string[] | undefined;
  /** Set (only ever to `true`) when the person took the session out of "resume all"; absent means it is in. Anything but `true` reads as absent. */
  readonly excluded?: true | undefined;
}

/** What the store needs of `ExtensionContext.globalState`. */
export interface RecordMemento {
  get<T>(key: string, fallback?: T): T | undefined;
  update(key: string, value: unknown): Thenable<void>;
  setKeysForSync?(keys: readonly string[]): void;
}

/** A Claude session id: a UUID. */
const CLAUDE_SESSION_ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/iu;

export const isClaudeSessionId = (text: unknown): text is string => typeof text === 'string' && CLAUDE_SESSION_ID.test(text);

/** The class of a folder (creds' own rule for a start): an absolute path of letters, digits, a space and `/ . _ - + @`. */
const FOLDER = /^\/[A-Za-z0-9 ._+@/-]{0,1023}$/u;

export const isSessionFolder = (value: unknown): value is string => typeof value === 'string' && FOLDER.test(value);

/** A host entry id: creds' ids are short names or GUIDs; no space, quote, slash or shell character is in the class. */
const ENTRY_ID = /^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$/u;

/** The longest session name: tmux and `Creds SSH: <host> [<session>]` stay readable. */
export const SESSION_NAME_MAX = 64;

/** The longest text that is shown. */
const TEXT_MAX = 80;

/** The code points that are never shown from a record: control characters, the line and paragraph separators, and the bidi controls (as from, to). */
const HIDDEN: readonly (readonly [number, number])[] = [[0x0, 0x1f], [0x7f, 0x9f], [0x200e, 0x200f], [0x2028, 0x2029], [0x202a, 0x202e], [0x2066, 0x2069]];

const hidden = (character: string): boolean => HIDDEN.some(([from, to]) => (character.codePointAt(0) ?? 0) >= from && (character.codePointAt(0) ?? 0) <= to);

export const isEntryId = (text: string): boolean => ENTRY_ID.test(text);

/** The host of a session: a creds host entry id, or the id of a local target (`sessionLocalId.ts`; it has a `:`, which no creds id has). */
export const isHostId = (text: string): boolean => isEntryId(text) || isLocalId(text);

export const isSessionNameOfRecord = (text: string): boolean => isSessionName(text) && text.length <= SESSION_NAME_MAX;

/** Display text, cleaned and cut; empty when nothing is left. */
const shown = (value: unknown): string => (typeof value === 'string' ? [...value].filter((character) => !hidden(character)).join('').trim().slice(0, TEXT_MAX) : '');

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

const textAt = (value: Record<string, unknown>, key: string): string => (typeof value[key] === 'string' ? value[key] : '');

const userPart = (user: string): { readonly user?: string } => (user === '' ? {} : { user });

/** The id of a value that has one: a UUID in lower case, else none (a value that is not a UUID is no id, whatever it is). */
const idPart = (value: unknown): { readonly claudeSessionId?: string } => (isClaudeSessionId(value) ? { claudeSessionId: value.toLowerCase() } : {});

/** The folder of a value that has one of the class, else none. */
const folderPart = (value: unknown): { readonly folder?: string } => (isSessionFolder(value) ? { folder: value } : {});

/** How many replaced ids a record keeps. */
export const EARLIER_MAX = 5;

/** The replaced ids of a value: UUIDs only. */
const earlierPart = (value: unknown): { readonly earlier?: readonly string[] } => {
  const ids = (Array.isArray(value) ? value : []).filter(isClaudeSessionId).map((id) => id.toLowerCase()).slice(0, EARLIER_MAX);

  return ids.length === 0 ? {} : { earlier: ids };
};

/** The mark of a value: only `true` is a mark (an old record has none, and is in "resume all"). */
const markPart = (value: unknown): { readonly excluded?: true } => (value === true ? { excluded: true } : {});

/** The record of an object, or `undefined` when a class fails (the classes are checked here too, not only by the command). */
function recordFrom(value: Record<string, unknown>): SavedRecord | undefined {
  const hostEntryId = textAt(value, 'hostEntryId');
  const sessionName = textAt(value, 'sessionName');
  const hostName = shown(value.hostName);

  return isHostId(hostEntryId) && isSessionNameOfRecord(sessionName) && hostName !== '' ? { hostEntryId, sessionName, hostName, ...userPart(shown(value.user)), ...idPart(value.claudeSessionId), ...folderPart(value.folder), ...earlierPart(value.earlier), ...markPart(value.excluded) } : undefined;
}

/** The record of a raw value, or `undefined` when it is not one. */
export const recordOf = (value: unknown): SavedRecord | undefined => (isObject(value) ? recordFrom(value) : undefined);

/** Every record in a raw stored value; anything else in it is skipped. */
export const recordsIn = (raw: unknown): readonly SavedRecord[] => (Array.isArray(raw) ? raw.map(recordOf).filter((one): one is SavedRecord => one !== undefined) : []);

const sameKey = (value: unknown, hostEntryId: string, sessionName: string): boolean => {
  const one = recordOf(value);

  return one?.hostEntryId === hostEntryId && one.sessionName === sessionName;
};

/**
 * The raw list with `record` in it: it is written OVER the stored element of the same (host entry id, session name), so what that element holds and `record` does not say stays (its Claude session id, its mark, and
 * any field a newer coai wrote); else it is the last. When the id changes, the replaced one goes to `earlier`, and the folder of that conversation goes. The given list is not changed.
 */
export function withRecord(raw: readonly unknown[], record: SavedRecord): readonly unknown[] {
  const at = raw.findIndex((one) => sameKey(one, record.hostEntryId, record.sessionName));

  return at < 0 ? [...raw, record] : raw.map((one, index) => (index === at ? { ...keptOf(one, record), ...record } : one));
}

/** What stays of a stored element under `record`. */
function keptOf(one: unknown, record: SavedRecord): object {
  const ids = idsOf(recordOf(one));
  if ([undefined, ids[0]].includes(record.claudeSessionId)) {
    return one as object;
  }
  const { folder: _other, ...rest } = one as Record<string, unknown>;

  return { ...rest, ...earlierPart(ids.filter((id) => id !== record.claudeSessionId)) };
}

/** The id of a record, and the ones it replaced. */
const idsOf = (held: SavedRecord | undefined): readonly (string | undefined)[] => [held?.claudeSessionId, ...held?.earlier ?? []];

/** The raw list without the record of (host entry id, session name). The given list is not changed. */
export const withoutRecord = (raw: readonly unknown[], hostEntryId: string, sessionName: string): readonly unknown[] => raw.filter((one) => !sameKey(one, hostEntryId, sessionName));

/** The stored element with the mark set, or without the field: put back is no `excluded: false` (an old coai would ignore it anyway). */
function markedOver(one: unknown, excluded: boolean): unknown {
  const { excluded: _old, ...rest } = one as Record<string, unknown>;

  return excluded ? { ...rest, excluded: true } : rest;
}

const isMarked = (one: unknown): boolean => recordOf(one)?.excluded === true;

/** The raw list with the mark of `record` set or dropped, or `undefined` when nothing changes (put back with no record, or the mark is already so). */
function markedList(raw: readonly unknown[], record: SavedRecord, excluded: boolean): readonly unknown[] | undefined {
  const at = raw.findIndex((one) => sameKey(one, record.hostEntryId, record.sessionName));
  if (at < 0) {
    return excluded ? [...raw, { ...record, excluded: true }] : undefined;
  }

  return isMarked(raw[at]) === excluded ? undefined : raw.map((one, index) => (index === at ? markedOver(one, excluded) : one));
}

/** Whether a record says already what was learned (a folder that was not read says nothing). */
const holds = (held: SavedRecord, learned: Pick<SavedRecord, 'claudeSessionId' | 'folder'>): boolean =>
  held.claudeSessionId === learned.claudeSessionId && [undefined, held.folder].includes(learned.folder);

/** Whether the raw value is a record of the target without a user. */
const lacksUser = (value: unknown, hostEntryId: string): boolean => {
  const one = recordOf(value);

  return one?.hostEntryId === hostEntryId && one.user === undefined;
};

/** Registers the key for Settings Sync, when the host has the function (the editor's `globalState` has it). */
export function keepRecordsInSync(state: RecordMemento): void {
  if (typeof state.setKeysForSync === 'function') {
    state.setKeysForSync([SAVED_RECORDS_KEY]);
  }
}

/** The records of the person, in the store. */
export class SavedRecords {
  public constructor(private readonly store: RecordMemento) {}

  private raw(): readonly unknown[] {
    const held = this.store.get<unknown>(SAVED_RECORDS_KEY);

    return Array.isArray(held) ? held : [];
  }

  public list(): readonly SavedRecord[] {
    return recordsIn(this.raw());
  }

  /** Saves a record; `false` (and nothing written) when it fails its classes, a Claude session id that is not a UUID included. */
  public async add(record: SavedRecord): Promise<boolean> {
    const clean = recordOf(record);
    if (clean === undefined || (record.claudeSessionId !== undefined && clean.claudeSessionId === undefined)) {
      return false;
    }
    // A save with no Claude session id or no mark keeps what the stored record holds: a blank id is not a wish to forget it (`withRecord` writes over the stored element).
    await this.store.update(SAVED_RECORDS_KEY, withRecord(this.raw(), clean));

    return true;
  }

  /**
   * Takes the session out of "resume all" (`excluded` true) or puts it back. A session that has no record gets one when it is taken out (a row saved only in creds: the record holds the mark); putting back a
   * session with no record writes nothing. `false` (and nothing written) when the row fails the classes of a record or nothing changes. Unknown fields of the stored element stay.
   */
  public async mark(record: SavedRecord, excluded: boolean): Promise<boolean> {
    const clean = recordOf({ ...record, excluded: undefined });
    const next = clean === undefined ? undefined : markedList(this.raw(), clean, excluded);
    if (next === undefined) {
      return false;
    }
    await this.store.update(SAVED_RECORDS_KEY, next);

    return true;
  }

  /** A later resume or attach learned the Claude session id of a session: it is written into the record of the same session. `false` (and nothing written) when the id is not a UUID, the record is not there, or it holds this id already. What a newer coai wrote beside it stays. */
  public learn(hostEntryId: string, sessionName: string, id: string): Promise<boolean> {
    return this.keep(hostEntryId, sessionName, 'claudeSessionId', isClaudeSessionId(id) ? id.toLowerCase() : '');
  }

  /** An open of a local session read the OS user on its target: the record of that session shows it from now on, cleaned as any shown text. `false` (and nothing written) when no text is left, the record is not there, or it holds this user already. */
  public learnUser(hostEntryId: string, sessionName: string, user: string): Promise<boolean> {
    return this.keep(hostEntryId, sessionName, 'user', shown(user));
  }

  /**
   * The Claude that runs in a local session was read: the record of that session holds its id and its folder from now on, in ONE write. A folder that was not read stays only beside the same id (the folder of
   * another conversation is not this one's). `false` (and nothing written) when the id is not a UUID, the record is not there, or it holds both already.
   */
  public async learnClaude(hostEntryId: string, sessionName: string, claude: { readonly id: string; readonly folder?: string | undefined }): Promise<boolean> {
    const held = this.list().find((one) => sameKey(one, hostEntryId, sessionName));
    const learned = { claudeSessionId: claude.id.toLowerCase(), ...folderPart(claude.folder) };

    return held !== undefined && !holds(held, learned) && this.add({ hostEntryId, sessionName, hostName: held.hostName, ...learned });
  }

  /** The OS user of a local target was read with no open: every record of the target that has NO user now gets it, in one write. `false` (and nothing written) when no text is left, or no record lacks one. */
  public async learnMissingUser(hostEntryId: string, user: string): Promise<boolean> {
    const name = shown(user);
    const raw = this.raw();
    const next = raw.map((one) => (name !== '' && lacksUser(one, hostEntryId) ? { ...(one as object), user: name } : one));
    if (next.every((one, index) => one === raw[index])) {
      return false;
    }
    await this.store.update(SAVED_RECORDS_KEY, next);

    return true;
  }

  /** Writes one checked field (empty: nothing to write) over the stored record as it is NOW: a record that was removed meanwhile is not written back, and its other fields stay. */
  private async keep(hostEntryId: string, sessionName: string, key: 'claudeSessionId' | 'user', value: string): Promise<boolean> {
    const raw = this.raw();
    const at = raw.findIndex((one) => sameKey(one, hostEntryId, sessionName));
    const held = raw[at];
    if (value === '' || !isObject(held) || held[key] === value) {
      return false;
    }
    await this.store.update(SAVED_RECORDS_KEY, raw.map((one, index) => (index === at ? { ...held, [key]: value } : one)));

    return true;
  }

  /** Removes a record; `false` (and nothing written) when there was none. */
  public async remove(hostEntryId: string, sessionName: string): Promise<boolean> {
    const before = this.raw();
    const after = withoutRecord(before, hostEntryId, sessionName);
    if (after.length === before.length) {
      return false;
    }
    await this.store.update(SAVED_RECORDS_KEY, after);

    return true;
  }
}
