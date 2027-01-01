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
  /** Whether the title of an open terminal is that of this session. */
  readonly fits: (title: string) => boolean;
  /** A title does not say which server it is of: two that are open have one name. */
  readonly shared: boolean;
  /** Whether the file still leads to this name: the saved sessions may have changed since the button was drawn, and another agent may have the name. */
  readonly still: () => boolean;
  /** The saved session of this name as it is NOW, when there is exactly one for certain: it can be attached. */
  readonly saved: () => SavedRecord | undefined;
}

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

/** What a file's side says of sessions: whose records they are, and what the title of a terminal there is. */
interface Place {
  readonly owns: (record: SavedRecord) => boolean;
  /** Whether `owns` is certain. Without it only the conversation proves that a record is of this side. */
  readonly certain: boolean;
  readonly shared: boolean;
  readonly titles: (session: string) => readonly string[];
}

const localPlace = (target: LocalTarget, here: LocalHere): Place => ({
  owns: (record) => record.hostEntryId === localIdOf(target),
  certain: true,
  shared: false,
  titles: (session) => [localTitle(localLabel(target, here), session)],
});

/** A server whose entry in CredsForDevs is not known has only names, and two servers may have one. */
const serverPlace = ({ names, entry, shared }: GateServer): Place => ({
  owns: entry === undefined ? (record) => !isLocalId(record.hostEntryId) && names.some((name) => name === record.hostName || name.endsWith(` / ${record.hostName}`)) : (record) => record.hostEntryId === entry,
  certain: entry !== undefined,
  shared: shared === true,
  titles: (session) => names.map((name) => `${TITLE_PREFIX}${name} [${session}]`),
});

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
  const name = nameIn(row, caller, records().filter(place.owns));

  return name === undefined ? undefined : { ...sessionNamed(name, place, caller, records), still: () => nameIn(row, caller, records().filter(place.owns)) === name };
}

const sessionNamed = (name: string, place: Place, caller: string, records: () => readonly SavedRecord[]): Omit<GateSession, 'still'> => ({
  name,
  fits: (title) => place.titles(name).includes(title),
  shared: place.shared,
  saved: () => {
    const named = records().filter((one) => place.owns(one) && one.sessionName === name);

    return theOnly(place.certain ? named : talkedIn(caller, named));
  },
});

// ---- the way there

/** A terminal of this window whose process still runs. */
export interface GateTerminal {
  readonly name: string;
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
export const numberCopy = (fileId: string): CopyDecision => ({ kind: 'copy', text: fileId, done: `Copied ${fileId}.`, failed: `The number could not be copied. It is ${fileId}.` });

/** Where a press can lead: into the one terminal that is open, to the saved session, or nowhere, and why. */
type Way = { readonly go: () => void } | { readonly why: string };

const notOne = (open: readonly GateTerminal[], session: GateSession): boolean => open.length > 1 || (open.length === 1 && session.shared);

function wayTo(session: GateSession, ports: GateGoPorts): Way {
  return session.still() ? openWay(session, ports) : { why: `“${session.name}” is not the session of this file any more. Close the file and open it again.` };
}

function openWay(session: GateSession, ports: GateGoPorts): Way {
  const open = ports.terminals().filter((one) => session.fits(one.name));
  if (notOne(open, session)) {
    return { why: `More than one terminal or server of this window can be “${session.name}”, so coai does not choose one.` };
  }

  return open.length === 1 ? { go: open[0]!.show } : savedWay(session, ports);
}

function savedWay(session: GateSession, ports: GateGoPorts): Way {
  const saved = session.saved();

  return saved === undefined ? { why: `“${session.name}” is not open in this window and is not in Saved Sessions.` } : { go: () => { ports.attach(saved); } };
}

/** “Go to …”: the number is copied first, so it is there to paste when the terminal shows. A clipboard that refuses does not stop the way. */
export async function goToGateSession(fileId: string, session: GateSession, ports: GateGoPorts): Promise<void> {
  const way = wayTo(session, ports);
  const number = numberCopy(fileId);
  const report = await ports.copier.copy(() => ('go' in way ? { ...number, done: `Copied ${fileId}. Paste it into “${session.name}”.` } : number));
  if ('go' in way) {
    way.go();
  } else {
    ports.say(`${way.why} ${report.said}`);
  }
}
