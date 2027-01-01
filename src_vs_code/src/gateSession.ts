/**
 * Which terminal session asks at a gate file (issue #1254), and the way to it. Pure: the records, the terminals and the clipboard are ports.
 *
 * <p>The server says two things of the agent that drew a file: the name of its tmux session and the id of its conversation. The conversation decides: a name can be given to another session after a rename, and a
 * conversation cannot. So the one saved session that holds this conversation comes first, and the name is taken when there is none. Only saved sessions of the file's own side count.</p>
 */
import { terminalMatches } from './credsSessionContract';
import type { CopyDecision, TextCopier } from './copyText';
import type { GateRow } from './gatesList';
import { type LocalTarget, parseLocalId } from './sessionLocalId';
import { isSessionNameOfRecord, type SavedRecord } from './sessionRecords';
import { type LocalHere, localLabel, localTitle, targetHere } from './sessionsLocal';

/** The session that asks at a file. */
export interface GateSession {
  readonly name: string;
  /** Whether the title of an open terminal is that of this session. */
  readonly fits: (title: string) => boolean;
  /** The saved session, when there is exactly one: it can be attached. */
  readonly saved?: SavedRecord;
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

/** A server's label without the place that is added when two servers have one name (`gateRoadServers.ts`): a terminal's title never has it. */
const serverName = (label: string): string => label.replace(/ \([^()]*@[^()]*\)$/, '');

/** What a file's side says of sessions: whose records they are, and what the title of a terminal there is. */
interface Place {
  readonly owns: (record: SavedRecord) => boolean;
  readonly fits: (name: string) => (title: string) => boolean;
}

const localPlace = (target: LocalTarget, here: LocalHere): Place => ({
  owns: (record) => JSON.stringify(targetHere(record.hostEntryId, here)) === JSON.stringify(target),
  fits: (name) => (title) => title === localTitle(localLabel(target, here), name),
});

const serverPlace = (name: string): Place => ({
  owns: (record) => parseLocalId(record.hostEntryId) === undefined && (name === record.hostName || name.endsWith(` / ${record.hostName}`)),
  fits: (session) => (title) => terminalMatches(title, `${name} [${session}]`),
});

function placeOf(row: GateRow, here: LocalHere): Place | undefined {
  const target = targetOfSide(row.side?.key, here);
  if (target !== undefined) {
    return localPlace(target, here);
  }

  return row.side === undefined ? undefined : serverPlace(serverName(row.side.label));
}

/** Whether the session holds this conversation, now or before. */
const holds = (record: SavedRecord, conversation: string): boolean => [record.claudeSessionId, ...(record.earlier ?? [])].includes(conversation);

const only = <T>(all: readonly T[]): T | undefined => (all.length === 1 ? all[0] : undefined);

/** The one saved session of the conversation. An empty id is no conversation. */
const byConversation = (caller: string | undefined, records: readonly SavedRecord[]): SavedRecord | undefined =>
  (caller === undefined || caller === '' ? undefined : only(records.filter((one) => holds(one, caller.toLowerCase()))));

const byName = (name: string, records: readonly SavedRecord[]): SavedRecord | undefined => only(records.filter((one) => one.sessionName === name));

/** The session that asks at this file, or `undefined` when nobody can say it for certain. */
export function gateSession(row: GateRow, records: readonly SavedRecord[], here: LocalHere): GateSession | undefined {
  const place = placeOf(row, here);

  return place === undefined ? undefined : sessionAt(place, row, records.filter(place.owns));
}

function sessionAt(place: Place, row: GateRow, records: readonly SavedRecord[]): GateSession | undefined {
  const talked = byConversation(row.caller, records);
  const name = talked?.sessionName ?? row.terminal;

  return isName(name) ? sessionNamed(name, place, savedOf(name, talked, records)) : undefined;
}

const isName = (name: string | undefined): name is string => name !== undefined && isSessionNameOfRecord(name);

const savedOf = (name: string, talked: SavedRecord | undefined, records: readonly SavedRecord[]): SavedRecord | undefined => talked ?? byName(name, records);

const sessionNamed = (name: string, place: Place, saved: SavedRecord | undefined): GateSession => ({ name, fits: place.fits(name), ...(saved === undefined ? {} : { saved }) });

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

function wayTo(session: GateSession, ports: GateGoPorts): Way {
  const open = ports.terminals().filter((one) => session.fits(one.name));
  if (open.length > 1) {
    return { why: `${open.length} terminals of “${session.name}” are open in this window, so coai does not choose one.` };
  }

  return open.length === 1 ? { go: open[0]!.show } : savedWay(session, ports);
}

const savedWay = ({ name, saved }: GateSession, ports: GateGoPorts): Way =>
  (saved === undefined ? { why: `“${name}” is not open in this window and is not in Saved Sessions.` } : { go: () => { ports.attach(saved); } });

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
