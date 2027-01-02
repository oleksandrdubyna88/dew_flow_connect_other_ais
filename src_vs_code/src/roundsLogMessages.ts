import { type ConsultChoice, choiceOf } from './consultTab';
import { LogPeriod, periodOf } from './logPeriod';
import { OWN } from './roundStores';

/**
 * What a message from the rounds log page MEANS, decided without a host.
 *
 * <p>The same reasoning as [chatMessages.ts](chatMessages.ts), and the same shape: the only code
 * that turns a webview message into an action lived inside a class importing `vscode`, which no unit
 * test in this suite can construct. So the DECISION lives here and the panel keeps the wiring, which
 * is the half a test genuinely cannot reach.</p>
 *
 * <p>It matters more here than it looks, because one of these words is now load-bearing: `ready` is
 * what tells the panel the page can actually receive a push. A typo in that branch would ship with
 * every test green and leave the page exactly as empty as the defect this module was written
 * for.</p>
 *
 * <p><b>An unknown message is IGNORED</b>, for the reason `chatMessages.ts` sets out at length: a
 * retained webview can be older or newer than the extension talking to it, and refusing a word would
 * break the half that had done nothing wrong.</p>
 */

/** Anything the page might post. Every field optional, because the page is not to be trusted. */
export interface LogPageMessage {
  readonly type?: unknown;
  readonly command?: unknown;
  readonly id?: unknown;
  /** The model half of a CHAT row's identity — a vendor alone cannot name one of those rows. */
  readonly model?: unknown;
  /**
   * The three fields the rounds database keys a round by, carried BY the request.
   *
   * <p>They used to be looked up in a module-level copy of the last rows the extension built, which
   * is shared mutable state that answers wrongly for any row a later refresh dropped. Three
   * reviewers of the code round objected to it independently; the row already holds these, so it
   * sends them.</p>
   */
  readonly session?: unknown;
  readonly stage?: unknown;
  readonly number?: unknown;
  /**
   * The ROWS an export is about, sent by the page rather than looked up here.
   *
   * <p>The host's newest rows are the unfiltered set as of the last tick, and a row somebody
   * selected may already have left it — so looking a selection up in host-held state answers
   * wrongly for exactly the rows a person cared about. It is the same objection three reviewers
   * made about the findings request, and the same answer: the request carries what it is about.</p>
   */
  readonly rounds?: unknown;
  /** Which database the page drew its rows from (`ShownStore.token`): a read goes there, whatever is shown by now. */
  readonly store?: unknown;
}

export type LogCommand =
  | { readonly kind: 'ready' }
  | { readonly kind: 'usageWindow'; readonly window: string }
  /** The period *What it keeps missing* is counted over — the server counts it, so the host is asked. */
  | { readonly kind: 'spotsPeriod'; readonly period: LogPeriod }
  /** The period of the Consultations tab, which a server that counts them counts over too (issue #1266). */
  | { readonly kind: 'consultPeriod'; readonly period: LogPeriod }
  /** A work or a step on that tab, or every one again. */
  | { readonly kind: 'consultChoice'; readonly choice: ConsultChoice; readonly store: string }
  | { readonly kind: 'forget'; readonly provider: string; readonly store: string }
  /** Record how a consultation ended. The id is the consultation, not a round. */
  | { readonly kind: 'closeConsultation'; readonly id: string; readonly store: string }
  /** One CHAT row, which is a vendor AND a model — one id cannot name the pair. */
  | { readonly kind: 'forgetChat'; readonly provider: string; readonly model: string; readonly store: string }
  | {
    readonly kind: 'findings';
    readonly key: string;
    readonly sessionId: string;
    readonly stage: string;
    readonly number: number;
    readonly store: string;
  }
  | { readonly kind: 'export'; readonly rows: readonly ExportedRow[]; readonly store: string }
  /** The press on a database (issue #1256). */
  | { readonly kind: 'store'; readonly key: string }
  /** The person began to read the table: from now on no other database takes its place by itself. */
  | { readonly kind: 'touched' }
  /** *Where the data is…*: that table of Setup. */
  | { readonly kind: 'whereTheDataIs' }
  /**
   * The Team server tab (1.3). A window chip's id is `<serverId>|<window>` and is
   * its OWN kind: reusing `usageWindow` would move the spending tab. Refresh and the server picker carry the server
   * id; an id-less command is dropped above, like every other.
   */
  | { readonly kind: 'openGate'; readonly key: string }
  | { readonly kind: 'refreshGates' }
  | { readonly kind: 'teamWindow'; readonly id: string }
  | { readonly kind: 'teamRefresh'; readonly server: string }
  | { readonly kind: 'teamServer'; readonly server: string }
  /** The Team server tab became the one showing, or stopped being it — company figures are asked only meanwhile. */
  | { readonly kind: 'teamTab'; readonly shown: boolean }
  | { readonly kind: 'ignore' };

/**
 * One row of an export request, believed only as far as its shape.
 *
 * <p>Deliberately NOT `LogRow`. The page is not trusted, and thirty fields validated one by one
 * would be a story of its own; what must be true here is that the thing is an object with a key —
 * everything downstream treats each value as untrusted anyway, because the one cell writer in
 * `roundsCsv` escapes whatever it is handed and renders what it cannot use as empty.</p>
 */
export interface ExportedRow {
  readonly key: string;
  readonly [field: string]: unknown;
}

const IGNORE: LogCommand = { kind: 'ignore' };

/** A period the page named, or nothing — a word the switch never offers is not a period. */
function periodPressOf(kind: 'spotsPeriod' | 'consultPeriod', id: string): LogCommand {
  const period = periodOf(id);

  return period === undefined ? IGNORE : { kind, period };
}

function consultChoiceOf(message: LogPageMessage, id: string): LogCommand {
  const choice = choiceOf(id);

  return choice === undefined ? IGNORE : { kind: 'consultChoice', choice, store: storeOf(message) };
}

/** The tab's two states, named; any other word is not one of them. */
function teamTabOf(id: string): LogCommand {
  return id === 'shown' || id === 'hidden' ? { kind: 'teamTab', shown: id === 'shown' } : IGNORE;
}

/** A string, or nothing at all — the page's values arrive over a bridge and are not typed there. */
function text(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

/** The presses on the databases above the table; any other word is not one of them. */
function storePressOf(command: unknown, id: string): LogCommand {
  switch (command) {
    case 'store':
      return { kind: 'store', key: id };
    case 'touched':
    case 'whereTheDataIs':
      return { kind: command };
    default:
      return IGNORE;
  }
}

/** A page that names no database is an older one: its rows are this window's own. */
const storeOf = (message: LogPageMessage): string => text(message.store) || OWN;

/**
 * A findings request, believed only as far as it is complete.
 *
 * <p>A round with no session or no stage cannot be looked up, and asking the server for one would
 * spend a process to be told so. A message missing either is IGNORED, which is what this module does
 * with everything it cannot read.</p>
 */
function findingsOf(message: LogPageMessage, key: string): LogCommand {
  const sessionId = text(message.session);
  const stage = text(message.stage);
  const number = typeof message.number === 'number' && Number.isInteger(message.number)
    ? message.number
    : -1;

  return sessionId.length > 0 && stage.length > 0 && number >= 0
    ? { kind: 'findings', key, sessionId, stage, number, store: storeOf(message) }
    : IGNORE;
}

/**
 * An export request, believed only as far as it is usable.
 *
 * <p>A request naming no rows is IGNORED rather than answered: it would open a save dialog for an
 * empty file. Anything in the list that is not an object with a key is dropped, and a list that is
 * nothing but those is the same as an empty one.</p>
 */
function exportOf(message: LogPageMessage): LogCommand {
  const rows = Array.isArray(message.rounds) ? message.rounds : [];
  const usable = rows.filter((row): row is ExportedRow =>
    typeof row === 'object' && row !== null && typeof (row as { key?: unknown }).key === 'string'
    && (row as { key: string }).key.length > 0);

  return usable.length === 0 ? IGNORE : { kind: 'export', rows: usable, store: storeOf(message) };
}

/**
 * One message, read.
 *
 * <p>`ready` carries nothing: it is a page saying its listeners are attached, and the panel answers
 * it from its own newest state rather than from anything the page claims.</p>
 */
export function logCommandOf(message: LogPageMessage | undefined | null): LogCommand {
  if (typeof message !== 'object' || message === null || message === undefined) {
    return IGNORE;
  }
  if (message.type === 'ready') {
    return { kind: 'ready' };
  }
  if (message.type !== 'command') {
    return IGNORE;
  }

  const id = text(message.id);
  if (id.length === 0) {
    return IGNORE;
  }

  switch (message.command) {
    case 'usageWindow':
      return { kind: 'usageWindow', window: id };
    case 'spotsPeriod':
    case 'consultPeriod':
      return periodPressOf(message.command, id);
    case 'consultChoice':
      return consultChoiceOf(message, id);
    case 'closeConsultation':
      return { kind: 'closeConsultation', id, store: storeOf(message) };
    case 'forgetUsage':
      return { kind: 'forget', provider: id, store: storeOf(message) };
    case 'forgetChat':
      return { kind: 'forgetChat', provider: id, model: text(message.model), store: storeOf(message) };
    case 'findings':
      return findingsOf(message, id);
    case 'export':
      return exportOf(message);
    case 'openGate':
      return { kind: 'openGate', key: id };
    case 'refreshGates':
      return { kind: 'refreshGates' };
    case 'teamWindow':
      return { kind: 'teamWindow', id };
    case 'teamRefresh':
      return { kind: 'teamRefresh', server: id };
    case 'teamServer':
      return { kind: 'teamServer', server: id };
    case 'teamTab':
      return teamTabOf(id);
    default:
      return storePressOf(message.command, id);
  }
}

export interface RoundsLogHooks {
  /** Today / Week / Month / Year on the spending tab. */
  readonly onUsageWindow: (window: string) => Promise<void>;
  /** Today … All on *What it keeps missing*, which the server counts, so the host is asked. */
  readonly onSpotsPeriod: (period: LogPeriod) => Promise<void>;
  /** Today … All on the Consultations tab. */
  readonly onConsultPeriod: (period: LogPeriod) => Promise<void>;
  /** A work or a step on the Consultations tab, in the rows of the database `store`. */
  readonly onConsultChoice: (choice: ConsultChoice, store: string) => Promise<void>;
  /** ✕ beside a vendor on the spending tab. */
  readonly onForget: (provider: string, store: string) => Promise<void>;
  /** Record how a consultation ended — the log is where every one of them is, lapsed included. */
  readonly onCloseConsultation: (id: string, store: string) => Promise<void>;
  /** The ✕ beside a CHAT row on the spending tab — a vendor and a model, not a vendor. */
  readonly onForgetChat: (provider: string, model: string, store: string) => Promise<void>;
  /**
   * A row was opened, and wants to know what that round found.
   *
   * <p>The list stopped carrying findings — measured at 3.78 MB of a 3.83 MB payload, for rounds
   * nobody had opened — so this is the read that replaces them, for the one round somebody clicked
   * on. It answers with the state as well as the findings, because an empty list and a failed read
   * are different things to say about a round.</p>
   */
  /**
   * The person asked for these rounds as a file.
   *
   * <p>The rows travel WITH the request rather than being looked up here, for the same reason the
   * findings request carries its round's identity: `latest.rows` is the unfiltered set as of the
   * last tick, and a row somebody selected may already have left it.</p>
   */
  readonly onExport: (rows: readonly ExportedRow[], store: string) => Promise<void>;
  readonly onFindings: (
    key: string,
    round: { readonly sessionId: string; readonly stage: string; readonly number: number },
    store: string,
  ) => Promise<void>;
  /** A database was pressed: its rounds are shown once its whole log was read. */
  readonly onStore: (key: string) => Promise<void>;
  /** The person began to read the table. */
  readonly onTouched: () => Promise<void>;
  /** *Where the data is…*: open that table of Setup. */
  readonly onWhereTheDataIs: () => Promise<void>;
  /** Open on the Gates tab: the panel of that gate file. */
  readonly onOpenGate: (key: string) => Promise<void>;
  /** ⟳ on the Gates tab: every side now, and the servers that are open in the terminals. */
  readonly onRefreshGates: () => Promise<void>;
  /** A window chip on the Team server tab — `<serverId>|<window>`. */
  readonly onTeamWindow: (id: string) => Promise<void>;
  /** Refresh on the Team server tab: ask that server again now, whatever is fresh. */
  readonly onTeamRefresh: (server: string) => Promise<void>;
  /** The Team server tab's server picker. */
  readonly onTeamServer: (server: string) => Promise<void>;
  /** The Team server tab became the one showing, or stopped being it. */
  readonly onTeamTab: (shown: boolean) => Promise<void>;
  /**
   * The page came to the front or went behind another editor tab — VS Code's view state, not a page message: a page
   * that is not seen asks no company figures (teamTabHost.ts).
   */
  readonly onVisible: (visible: boolean) => void;
}

/** A command of one kind, as the table below receives it. */
type CommandOf<K extends LogCommand['kind']> = Extract<LogCommand, { readonly kind: K }>;

/** What each kind of command asks the host to do. `ready` and `ignore` ask for nothing, so they are not here. */
const WORK: { readonly [K in Exclude<LogCommand['kind'], 'ready' | 'ignore'>]: (command: CommandOf<K>, hooks: RoundsLogHooks) => Promise<void> } = {
  usageWindow: (command, hooks) => hooks.onUsageWindow(command.window),
  spotsPeriod: (command, hooks) => hooks.onSpotsPeriod(command.period),
  consultPeriod: (command, hooks) => hooks.onConsultPeriod(command.period),
  consultChoice: (command, hooks) => hooks.onConsultChoice(command.choice, command.store),
  forget: (command, hooks) => hooks.onForget(command.provider, command.store),
  closeConsultation: (command, hooks) => hooks.onCloseConsultation(command.id, command.store),
  forgetChat: (command, hooks) => hooks.onForgetChat(command.provider, command.model, command.store),
  export: (command, hooks) => hooks.onExport(command.rows, command.store),
  findings: (command, hooks) => hooks.onFindings(command.key, { sessionId: command.sessionId, stage: command.stage, number: command.number }, command.store),
  store: (command, hooks) => hooks.onStore(command.key),
  touched: (_command, hooks) => hooks.onTouched(),
  whereTheDataIs: (_command, hooks) => hooks.onWhereTheDataIs(),
  openGate: (command, hooks) => hooks.onOpenGate(command.key),
  refreshGates: (_command, hooks) => hooks.onRefreshGates(),
  teamWindow: (command, hooks) => hooks.onTeamWindow(command.id),
  teamRefresh: (command, hooks) => hooks.onTeamRefresh(command.server),
  teamServer: (command, hooks) => hooks.onTeamServer(command.server),
  teamTab: (command, hooks) => hooks.onTeamTab(command.shown),
};

/**
 * The work a command asks the host for, or nothing when it asks for none — what the page's busy mark is held for
 * (E1). Extracted from `RoundsLogPanel.received`, which cannot be built in a
 * test, so that the mapping is run rather than read; it was eight `if`s there, each `void`ing its hook.
 */
export function workFor(command: LogCommand, hooks: RoundsLogHooks): (() => Promise<void>) | undefined {
  if (command.kind === 'ready' || command.kind === 'ignore') {
    return undefined;
  }
  const run = WORK[command.kind] as (one: LogCommand, hooks: RoundsLogHooks) => Promise<void>;

  return () => run(command, hooks);
}
