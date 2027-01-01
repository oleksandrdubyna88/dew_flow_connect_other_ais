/**
 * Which terminal session asks at a gate file (issue #1254), and the way to it. Pure: the records, the terminals and the clipboard are ports.
 *
 * <p>The server says two things of the agent that drew a file: the name of its tmux session and the id of its conversation. The conversation decides: a name can be given to another session after a rename, and a
 * conversation cannot. So the one saved session that holds this conversation comes first, and the name is taken when there is none. Only saved sessions of the file's own side count.</p>
 */
import { TITLE_PREFIX } from './credsSessionContract';
import type { CopyDecision, TextCopier } from './copyText';
import type { GateRow, GateServer } from './gatesList';
import { isLocalId, localIdOf, type LocalTarget } from './sessionLocalId';
import { isSessionNameOfRecord, type SavedRecord } from './sessionRecords';
import { type LocalHere, localLabel, localTitle } from './sessionsLocal';

/** The session that asks at a file. */
export interface GateSession {
  readonly name: string;
  /** Where a press leads NOW: the saved sessions and the terminals may have changed since the button was drawn. */
  readonly way: (ports: GateGoPorts) => Way;
}

/** Into the one terminal that is open, to the saved session, or nowhere, and why. */
type Way = { readonly go: () => void } | { readonly why: string };

const WSL_SIDE = 'wsl:';

/** The local target of a side: this machine for the window's own files, a distro for a WSL side; none for a server, and none for Windows itself, where no tmux runs. */
function targetOfSide(side: string | undefined, here: LocalHere): LocalTarget | undefined {
  if (side !== undefined) {
    return side.startsWith(WSL_SIDE) ? { kind: 'wsl', machine: here.machine, distro: side.slice(WSL_SIDE.length) } : undefined;
  }
  const own = here.window;

  return own.kind === 'windows' ? undefined : ownTarget(own, here);
}

const ownTarget = (own: Exclude<LocalHere['window'], { readonly kind: 'windows' }>, here: LocalHere): LocalTarget =>
  (own.kind === 'wsl' ? { kind: 'wsl', machine: here.machine, distro: own.distro } : { kind: 'this', machine: here.machine, host: here.host });

/** What a file's side says of sessions: whose records they are, and which terminals are there. */
interface Place {
  readonly owns: (record: SavedRecord) => boolean;
  /** Whether `owns` is certain. Without it only the conversation proves that a record is of this side. */
  readonly certain: boolean;
  /** Whether a terminal is of this session here; `unsure` when its title fits and two servers have that title. */
  readonly fits: (terminal: GateTerminal, session: string) => 'yes' | 'no' | 'unsure';
}

const localPlace = (target: LocalTarget, here: LocalHere): Place => ({
  owns: (record) => record.hostEntryId === localIdOf(target),
  certain: true,
  fits: ({ name }, session) => (name === localTitle(localLabel(target, here), session) ? 'yes' : 'no'),
});

/** A server whose entry in CredsForDevs is not known may be any of the saved ones: only the conversation says which. */
const serverPlace = (server: GateServer): Place => ({
  owns: ({ hostEntryId }) => (server.entry === undefined ? !isLocalId(hostEntryId) : hostEntryId === server.entry),
  certain: server.entry !== undefined,
  fits: (terminal, session) => (server.names.some((name) => terminal.name === `${TITLE_PREFIX}${name} [${session}]`) ? sameServer(server, terminal.place) : 'no'),
});

/** The title fits. The place decides where both say one: the servers may have changed since the gate files were read. */
function sameServer(server: GateServer, place: string | undefined): 'yes' | 'no' | 'unsure' {
  const unsaid = [server.place, place].includes(undefined);
  const same = unsaid ? server.shared !== true : place === server.place;
  const otherwise = unsaid ? 'unsure' : 'no';

  return same ? 'yes' : otherwise;
}

function placeOf(row: GateRow, here: LocalHere): Place | undefined {
  const target = targetOfSide(row.side?.key, here);

  return target === undefined ? placeOfServer(row.side?.server) : localPlace(target, here);
}

const placeOfServer = (server: GateServer | undefined): Place | undefined => (server === undefined ? undefined : serverPlace(server));

/** The saved sessions that hold this conversation, now or before. No id is no conversation. */
const talkedIn = (caller: string, records: readonly SavedRecord[]): readonly SavedRecord[] =>
  (caller === '' ? [] : records.filter((one) => [one.claudeSessionId, ...(one.earlier ?? [])].includes(caller)));

/** What the saved sessions say: the conversation first, and the stored name only when none of them holds it. Two that hold it say nothing for certain. */
function nameIn(row: GateRow, caller: string, records: readonly SavedRecord[]): string | undefined {
  const talked = talkedIn(caller, records);

  return talked.length === 0 ? storedName(row.terminal) : theOnly(talked)?.sessionName;
}

const storedName = (terminal = ''): string | undefined => (isSessionNameOfRecord(terminal) ? terminal : undefined);

const theOnly = (records: readonly SavedRecord[]): SavedRecord | undefined => (records.length === 1 ? records[0] : undefined);

/**
 * The session that asks at this file, or `undefined` when nobody can say it for certain.
 *
 * @param records the saved sessions; asked again at a press, because a session may be saved or removed while the file is open
 */
export function gateSession(row: GateRow, records: () => readonly SavedRecord[], here: LocalHere): GateSession | undefined {
  const place = placeOf(row, here);

  return place === undefined ? undefined : sessionAt(place, row, records);
}

function sessionAt(place: Place, row: GateRow, records: () => readonly SavedRecord[]): GateSession | undefined {
  const caller = (row.caller ?? '').toLowerCase();
  const nameNow = (): string | undefined => nameIn(row, caller, records().filter(place.owns));
  const name = nameNow();

  return name === undefined ? undefined : {
    name,
    way: (ports) => (nameNow() === name ? openWay(name, place, savedOf(name, place, caller, records), ports) : { why: `“${name}” is not the session of this file any more. Close the file and open it again.` }),
  };
}

/** The saved session of this name that is certainly the one that asks; `unsure` when there is one, and nothing says that it is the one. */
function savedOf(name: string, place: Place, caller: string, records: () => readonly SavedRecord[]): SavedRecord | 'unsure' | undefined {
  const named = records().filter((one) => place.owns(one) && one.sessionName === name);

  return theOnly(place.certain ? named : talkedIn(caller, named)) ?? (named.length === 0 ? undefined : 'unsure');
}

// ---- the way there

/** A terminal of this window whose process still runs. */
export interface GateTerminal {
  readonly name: string;
  /** Where its own ssh goes, `user@host:port`, when its words say it. */
  readonly place?: string | undefined;
  readonly show: () => void;
}

export interface GateGoPorts {
  readonly copier: TextCopier;
  readonly terminals: () => readonly GateTerminal[];
  /** Attaches a saved session in a terminal. */
  readonly attach: (saved: SavedRecord) => void;
  /** One sentence for the person, when nothing was opened. */
  readonly say: (sentence: string) => void;
}

/** The number alone: a press on it. */
export const numberCopy = (fileId: string): Extract<CopyDecision, { kind: 'copy' }> => ({ kind: 'copy', text: fileId, done: `Copied ${fileId}.`, failed: `The number could not be copied. It is ${fileId}.` });

function openWay(name: string, place: Place, saved: SavedRecord | 'unsure' | undefined, ports: GateGoPorts): Way {
  const open = ports.terminals().filter((one) => place.fits(one, name) !== 'no');
  if (open.length === 0) {
    return savedWay(name, saved, ports);
  }

  return open.length === 1 && place.fits(open[0]!, name) === 'yes' ? { go: open[0]!.show } : { why: `More than one terminal or server of this window can be “${name}”, so coai does not choose one.` };
}

function savedWay(name: string, saved: SavedRecord | 'unsure' | undefined, ports: GateGoPorts): Way {
  if (saved === 'unsure') {
    return { why: `“${name}” is not open in this window, and coai cannot say for certain that the saved session of this name is the one that asks. Open it in Saved Sessions.` };
  }

  return saved === undefined ? { why: `“${name}” is not open in this window and is not in Saved Sessions.` } : { go: () => { ports.attach(saved); } };
}

/** “Go to …”: the number is copied first, so it is there to paste when the terminal shows. A clipboard that refuses does not stop the way. */
export async function goToGateSession(fileId: string, session: GateSession, ports: GateGoPorts): Promise<void> {
  const number = numberCopy(fileId);
  const report = await ports.copier.copy(() => ('go' in session.way(ports) ? { ...number, done: `Copied ${fileId}. Paste it into “${session.name}”.` } : number));
  const way = session.way(ports); // asked after the wait: the saved sessions may have changed while the clipboard took its time
  if ('go' in way) {
    way.go();
  } else {
    ports.say(`${way.why} ${report.copied ? number.done : number.failed}`);
  }
}
