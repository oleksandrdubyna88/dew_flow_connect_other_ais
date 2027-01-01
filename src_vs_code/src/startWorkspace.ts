import { whereIs, type Place } from './recentWorkspaces';

/**
 * The workspace that comes back when VS Code starts (issue #1260): what the person chose, whether this is a start of VS Code, and which window the workspace opens in. Free of `vscode`; `shell/modules/start.ts` runs it.
 *
 * <p>It opens in the FIRST window of a start, once, and only when that window is empty. `shell/startMarks.ts` gives that window its claim,
 * once for a start: a reload, Close Folder and a window opened by hand have none. A window that Close Remote made empty can have one, and {@link justStarted} refuses it by the time that the remote window left.</p>
 */

/** The first window of a start of VS Code (`StartClaim` of the shell). */
export interface Claim {
  readonly start: string;
  readonly remoteAt: unknown;
}

/** A start longer ago than this is none any more: coai was installed or switched on in a VS Code that runs already. */
export const START_LASTS_MS = 5 * 60_000;

/** The instant that the name of the start's log folder says: its LOCAL time, or NaN. */
export function startedAt(start: string): number {
  // A date and time without an offset is read as local time.
  return Date.parse(start.replace(/^(\d{4})(\d\d)(\d\d)T(\d\d)(\d\d)(\d\d)$/u, '$1-$2-$3T$4:$5:$6'));
}

/** A remote window started after this start of VS Code: this window may be that one, made empty by Close Remote. A time in the future is another clock's and says nothing. */
const remoteSince = (remoteAt: unknown, from: number, now: number): boolean => typeof remoteAt === 'number' && remoteAt >= from && remoteAt <= now;

/** Whether VS Code has just started and this is its first window, which was not a remote one. */
export function justStarted(claim: Claim, now: number): boolean {
  const from = startedAt(claim.start);

  return now >= from && now - from <= START_LASTS_MS && !remoteSince(claim.remoteAt, from, now);
}

/** An editor tab, as far as this reads it. */
export interface TabUse {
  readonly label: string;
  /** What the editor says of its content: nothing for the Welcome page and a few other pages of VS Code. */
  readonly known: boolean;
}

/** What is in the window now. */
export interface WindowUse {
  readonly empty: boolean;
  readonly unsaved: boolean;
  readonly tabs: readonly TabUse[];
  readonly terminals: number;
  /** Saved sessions were open in this window; they come back into it. */
  readonly sessions: boolean;
}

/** The name of the Welcome page in English and in the language packs of VS Code (`gettingStartedInput` / `getStarted` of microsoft/vscode-loc). In any other language the tab counts as the person's: a new window opens. */
const WELCOME: ReadonlySet<string> = new Set([
  'Welcome', 'Willkommen', 'Bienvenido', 'Приветствие', 'Bienvenue', 'Introduzione', 'Bem-vindo', 'Witamy', 'Vítejte', 'Hoş Geldiniz', 'ようこそ', '시작', '欢迎', '歡迎',
]);

const isWelcome = (tab: TabUse): boolean => !tab.known && WELCOME.has(tab.label);

/** Whether the workspace may take this window: nothing of the person's is in it. Otherwise it opens in a new one, and this one stays as it is. */
export const mayReplace = (use: WindowUse): boolean =>
  [use.empty, !use.unsaved, use.terminals === 0, !use.sessions, use.tabs.every(isWelcome)].every(Boolean);

/** The person's Cancel. */
export interface Stop {
  readonly isCancellationRequested: boolean;
}

/** What the start needs of the window. */
export interface StartPorts<S extends Stop = Stop> {
  readonly now: () => number;
  readonly chosen: () => Place | undefined;
  readonly use: () => WindowUse;
  /** Why a place on this PC cannot be opened, or `undefined` when it is there. Answers in a bounded time, and at once when the person cancels. */
  readonly missing: (place: Place, stop: S) => Promise<string | undefined>;
  readonly open: (place: Place, replace: boolean) => Promise<void>;
  /** Shows that the place is being opened while `work` runs: a drive that sleeps may take half a minute to answer. */
  readonly showing: (place: Place, work: (stop: S) => Promise<void>) => Promise<void>;
  /** Tells the person why the place was not opened. */
  readonly say: (place: Place, why: string) => void;
}

/** Opens the chosen workspace when this is the first, empty window of a start of VS Code. */
export async function openAtStart<S extends Stop>(claim: Claim, ports: StartPorts<S>): Promise<void> {
  const place = ports.chosen();
  if (place !== undefined && justStarted(claim, ports.now()) && ports.use().empty) {
    await ports.showing(place, (stop) => openWhenThere(place, stop, ports));
  }
}

/**
 * The check of the path may take a while, so what is in the window and what is chosen are read after it, right before the open. A person who went on meanwhile (cancelled, opened a folder, chose another place or nothing) is not
 * disturbed, neither by the open nor by the reason why there is none.
 */
async function openWhenThere<S extends Stop>(place: Place, stop: S, ports: StartPorts<S>): Promise<void> {
  const why = await ports.missing(place, stop);
  const use = ports.use();
  if (use.empty && stillWanted(place, stop, ports)) {
    await (why === undefined ? openNow(place, mayReplace(use), ports) : ports.say(place, why));
  }
}

const stillWanted = (place: Place, stop: Stop, ports: Pick<StartPorts, 'chosen'>): boolean => !stop.isCancellationRequested && ports.chosen()?.uri === place.uri;

const openNow = (place: Place, replace: boolean, ports: Pick<StartPorts, 'open' | 'say'>): Promise<void> =>
  ports.open(place, replace).catch((error: unknown) => { ports.say(place, `VS Code answered “${error instanceof Error ? error.message : String(error)}”.`); });

/** The words of the first row of Saved Sessions. */
export function startRowWords(place: Place | undefined, unknown: boolean): { readonly label: string; readonly tooltip: string } {
  if (place === undefined) {
    return { label: 'When VS Code starts: nothing', tooltip: 'Nothing comes back. Press the row to choose a workspace.' };
  }
  const how = unknown
    ? 'coai cannot tell a start of this VS Code, so nothing opens by itself. Press the row to change the choice.'
    : 'It opens when VS Code starts, in one window. Press the row to change the choice.';

  return { label: `When VS Code starts: ${place.label}`, tooltip: `${whereIs(place)}. ${how}` };
}
