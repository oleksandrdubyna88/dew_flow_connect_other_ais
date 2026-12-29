// The `sessions` module (v2 epoch 4 E2, story s2): the view of the SAVED sessions, read through the creds MCP.
// `../../measure` FIRST: this bundle's own copy of the recorder evaluates before anything else here, and that moment is `moduleEval:sessions`.
//
// The shell loads this module when the view `coai.sessions` first asks for its rows or one of its commands runs, and never at activation. It makes the
// window's one creds MCP client and one controller on first use; opening the view is one `creds_folders` call and one `creds_list` call and no ssh connection.
// The client's child (the creds MCP and its tree) ends in `deactivate`. This bundle holds no once-per-host state (`forbidInputs` of its bundle).
import { mark } from '../../measure';
import { homedir } from 'node:os';
import * as vscode from 'vscode';
import { CredsMcpClient } from '../../../src/credsMcpClient';
import { realClock } from '../../../src/credsMcpSession';
import { factsWithRoad, findCredsRoad, hostRoadPorts, type RoadAnswer } from '../../../src/credsRoad';
import { SPIKE_FACTS } from '../../../src/credsSpikeFacts';
import { notify, notifyAndAsk, notifyThen } from '../../../src/notify';
import { hostPicks, hostsForNew, nameBoxProblem, resumeBoxProblem } from '../../../src/sessionAsk';
import { attachSession, createSession, noTargetSentence, reconnectAttach, removeSession, resumeSession, rowIdOf, type CommandResult, type CreateInput, type PendingSaves } from '../../../src/sessionCommands';
import { armAfterRefresh, ProvisionalRecords, type Confirmed } from '../../../src/sessionRecordConfirm';
import { keepRecordsInSync, SavedRecords, type SavedRecord } from '../../../src/sessionRecords';
import { SessionsController, type HostChoice } from '../../../src/sessionsController';
import { createBusySentence, LateOpens } from '../../../src/sessionsLate';
import { SessionsReconnector, type SayWhy } from '../../../src/sessionsReconnector';
import type { SessionLeaf } from '../../../src/sessionsTree';
import { waitingCallOf, type ViewItem } from '../../../src/sessionsView';
import type { SessionsModule } from '../../lazy';

mark('sessionsBody');

interface Window {
  readonly client: CredsMcpClient;
  /** Whether the road to the creds MCP was found when this window was made; a window without one is made again when the view is read again (the person may have installed creds meanwhile). */
  readonly roadFound: boolean;
  readonly controller: SessionsController;
  /** The saved records, in coai's own storage (`globalState`): the sessions that were made from the view. */
  readonly records: SavedRecords;
  readonly reconnector: SessionsReconnector;
  /** The records of new sessions, kept provisional until their terminal has proved itself (re-review finding 4). */
  readonly provisional: ProvisionalRecords;
  /** What is done with an "opened" that creds answers after coai stopped waiting (re-review finding 5). */
  readonly late: LateOpens;
  readonly subscriptions: readonly vscode.Disposable[];
}

let window: Window | undefined;
/** The provider's own "read again" (set by `children`): the controller and the client's waiting list reach the view only through it. */
let fire: () => void = () => undefined;

/** Where the creds MCP is for this host (`credsRoad.ts`): the Windows storage folder of the creds extension, or the Linux half of a Remote-WSL host. */
const roadOf = (context: vscode.ExtensionContext): RoadAnswer => findCredsRoad(hostRoadPorts(context.globalStorageUri.fsPath, homedir()));

/** A record of a new session was written: the view is drawn again, and when its terminal is still open the reconnect is armed for the row (re-review round 2, finding 0). */
function confirmedRecord(info: Confirmed): Promise<void> {
  const open = window;
  if (open === undefined) {
    return Promise.resolve();
  }
  open.controller.recordsChanged();

  const rowKey = (record: SavedRecord): string => open.controller.rowKeyOf(record.hostEntryId, record.sessionName) ?? `record:${record.hostEntryId}/${record.sessionName}`;

  return armAfterRefresh(info, open.controller.items(), rowKey, (key, session, terminal, started) => { open.reconnector.attached(key, session, terminal, started); }, () => window === open);
}

/** The label of the button of the one message of a stopped reconnect. */
const ATTACH_AGAIN = 'Attach again';

/** The one message of a reconnect that ended: it gave up after its tries, the session ended by itself, or an attach that no retry mends was stopped (with the button for the manual attach). */
function sayReconnect(message: string, why: SayWhy, key: string | undefined): void {
  if (why === 'stopped') {
    sayStopped(message, key);
  } else if (why === 'gave-up') {
    void notify({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-reconnect-gave-up', title: 'A saved session dropped and was not attached again.', shown: message });
  } else {
    void notify({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-reconnect-ended', title: 'A saved session ended and was not attached again.', shown: message });
  }
}

/** The message of an attach that no retry mends, with its button. The button may be pressed long after: the session is followed to the row that shows it then, which is not always the row of now. */
function sayStopped(message: string, key: string | undefined): void {
  const later = sessionLater(key);
  void notifyThen({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-reconnect-stopped', title: 'A saved session dropped and was not attached again.', shown: message, action: ATTACH_AGAIN }, (button) => {
    if (button === ATTACH_AGAIN) {
      void attachAgain(later());
    }
  });
}

/** Asked later: the session of the row `key` of this window, as the row shows it then; `undefined` when it is gone or this window ended. */
function sessionLater(key: string | undefined): () => SessionLeaf | undefined {
  const open = window;
  const follow = open === undefined || key === undefined ? undefined : open.controller.followRow(key);

  return () => (window === open ? rowSession(follow?.()) : undefined);
}

/** The session of the row `key` of the window now. */
const rowSession = (key: string | undefined): SessionLeaf | undefined => (key === undefined ? undefined : window?.controller.sessionOfRow(key));

/** The manual attach of the button of a stopped reconnect: the same attach as the node's, for the session that its row shows now. */
async function attachAgain(session: SessionLeaf | undefined): Promise<void> {
  if (window === undefined || session === undefined) {
    saySessionRowNeeded();

    return;
  }
  await runAndFinish(window, 'coai.attachSession', session);
}

/** Ends a window that has no road and no child: its listeners go and its client is disposed. */
function retire(old: Window): void {
  endListeners(old);
  old.client.dispose();
}

/** The window's listeners and timers end: the reconnect, the provisional records and the subscriptions. */
function endListeners(open: Window): void {
  open.reconnector.dispose();
  open.provisional.dispose();
  open.subscriptions.forEach((subscription) => { subscription.dispose(); });
}

/** A window that was made without a road is ended when the road is there now (the person installed creds meanwhile); its child never started, so nothing else ends with it. */
function retireWhenRoadAppeared(context: vscode.ExtensionContext): void {
  if (window !== undefined && !window.roadFound && roadOf(context).found) {
    retire(window);
    window = undefined;
  }
}

/** The window's one client and controller, made on first use. */
/** What becomes of an open that creds answers after coai stopped waiting. */
function lateOpensOf(client: CredsMcpClient, controller: SessionsController, reconnector: SessionsReconnector, provisional: ProvisionalRecords): LateOpens {
  return new LateOpens({
    provisional,
    rowKeyOf: (hostEntryId, session) => controller.rowKeyOf(hostEntryId, session),
    lingering: (hostEntryId, session) => lingers(client, hostEntryId, session),
    attached: (key, session, terminal, started) => { reconnector.attached(key, session, terminal, started); },
    say: (message) => { void notify({ as: 'information', class: 'outcome', source: 'sessions', code: 'sessions-opened-late', title: 'Saved sessions:', shown: message }); },
  });
}

/** Whether an earlier open of this host entry and session was given up and may still be answered. */
const lingers = (client: CredsMcpClient, hostEntryId: string, session: string): boolean => client.lingering('creds_open_terminal', { entry: hostEntryId, session });

function windowOf(context: vscode.ExtensionContext): Window {
  retireWhenRoadAppeared(context);
  if (window === undefined) {
    const road = roadOf(context);
    const client = new CredsMcpClient({ facts: factsWithRoad(SPIKE_FACTS, road) });
    // The key of the records follows the person to their other machines (Settings Sync); nothing but this key is registered.
    keepRecordsInSync(context.globalState);
    const records = new SavedRecords(context.globalState);
    const controller = new SessionsController(client, { terminalNames: () => vscode.window.terminals.map((terminal) => terminal.name) }, () => { fire(); }, () => { window?.reconnector.sessionsChanged(); }, records);
    // The reconnect of a dropped session: attach only, through the attach of the node (SPEC section F). The signal is the close of the session terminal with ssh's exit code (255 = lost
    // connection; `sessionReconnect.ts`); the attach asks for `attach-only`, so a reconnect never makes a session that the host no longer has.
    const reconnector = new SessionsReconnector({
      window: vscode.window,
      clock: realClock,
      isSaved: (key, session, hostEntryId) => controller.shows(key, session, hostEntryId),
      hostOf: (key) => controller.hostOfRow(key),
      rowKeyOf: (hostEntryId, session) => controller.rowKeyOf(hostEntryId, session),
      hosts: () => controller.hostChoices(),
      attach: (key) => reconnectAttach(client, controller.targetOf(key)),
      say: (message, why, key) => { sayReconnect(message, why, key); },
    });
    const provisional = new ProvisionalRecords({
      window: vscode.window,
      clock: realClock,
      add: (record) => records.add(record),
      say: (message) => { void notify({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-record-dropped', title: 'A new session was not saved.', shown: message }); },
      confirmed: (info) => confirmedRecord(info),
      hosts: () => controller.hostChoices(),
      closedWhileConfirming: (terminal) => { reconnector.terminalClosed(terminal); },
    });
    const late = lateOpensOf(client, controller, reconnector, provisional);
    window = {
      client,
      roadFound: road.found,
      controller,
      records,
      reconnector,
      provisional,
      late,
      subscriptions: [
        { dispose: client.onWaiting(() => { fire(); }) },
        { dispose: client.onLate((answer) => { late.answer(answer); }) },
        vscode.window.onDidOpenTerminal(() => { controller.terminalsChanged(); }),
        vscode.window.onDidCloseTerminal(() => { controller.terminalsChanged(); }),
      ],
    };
  }

  return window;
}

const COLLAPSIBLE = {
  none: vscode.TreeItemCollapsibleState.None,
  expanded: vscode.TreeItemCollapsibleState.Expanded,
  collapsed: vscode.TreeItemCollapsibleState.Collapsed,
} as const;

/** The `TreeItem` of one row. */
function treeItem(row: ViewItem): vscode.TreeItem {
  const item = new vscode.TreeItem(row.label, COLLAPSIBLE[row.collapsible]);
  item.id = row.id;
  if (row.description !== '') {
    item.description = row.description;
  }
  item.tooltip = row.tooltip;
  item.contextValue = row.contextValue;
  if (row.icon !== '') {
    item.iconPath = new vscode.ThemeIcon(row.icon);
  }

  return item;
}

/** How a command ended, for the notice: a creds older than the session road, something done (a terminal opened, or creds changed something), or a refusal. */
function endOf(result: CommandResult): 'update' | 'done' | 'refused' {
  if (result.update === true) {
    return 'update';
  }

  return result.changed || result.opened === true ? 'done' : 'refused';
}

/**
 * Tells the person what a command came to, and reads the tree again when creds changed something. A refusal changes nothing and is shown in creds' own words; a creds that is older than
 * the session road is a notice of its own ("update creds"), and a terminal that opened is an outcome, not a refusal.
 */
function report(result: CommandResult, open: Window): void {
  const end = endOf(result);
  if (end === 'update') {
    void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-creds-update', title: 'Saved sessions need a newer creds:', shown: result.sentence });
  } else if (end === 'done') {
    void notify({ as: 'information', class: 'outcome', source: 'sessions', code: 'sessions-command-done', title: 'Saved sessions:', shown: result.sentence });
    refreshIfChanged(result, open);
  } else {
    void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-command-refused', title: 'Saved sessions, not done:', shown: result.sentence });
  }
}

/** A record was added or removed: the view is built again from what creds answered, which is not asked again. */
const refreshIfChanged = (result: CommandResult, open: Window): void => {
  if (result.changed) {
    open.controller.recordsChanged();
  }
};

/** The name and the optional resume id of a new session. A cancel at either question ends it with nothing sent. */
async function askNameAndResume(host: HostChoice): Promise<CreateInput | undefined> {
  const name = await vscode.window.showInputBox({ prompt: 'The name of the tmux session', validateInput: nameBoxProblem });
  if (name === undefined) {
    return undefined;
  }
  const resume = await vscode.window.showInputBox({ prompt: 'The id of a Claude session to resume (leave empty for a new one)', validateInput: resumeBoxProblem });

  return resume === undefined ? undefined : { hostEntryId: host.id, sessionName: name, hostName: host.name, user: host.user, hostFolder: host.folder, resumeId: resume === '' ? undefined : resume };
}

/** Shows the loading state of the host list while it is read: a progress line in the status bar, which ends with the read. */
const showLoading = (work: Promise<unknown>): Promise<unknown> =>
  Promise.resolve(vscode.window.withProgress({ location: vscode.ProgressLocation.Window, title: 'Saved sessions: reading the host entries from creds…' }, () => work));

/** The three questions of a new session: the host entry, the name, an optional Claude session id. */
async function createCommand(open: Window): Promise<void> {
  const answer = await hostsForNew(open.controller, showLoading);
  if (answer.kind === 'none') {
    void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-no-host-entry', title: 'Saved sessions, not done:', shown: answer.sentence });

    return;
  }
  const host = await vscode.window.showQuickPick(hostPicks(answer.hosts), { placeHolder: 'The host entry of the new session' });
  const input = host === undefined ? undefined : await askNameAndResume(host);
  if (input !== undefined) {
    await createWith(open, input);
  }
}

/**
 * A new session: the create is expected until it ends in time (a late answer is then reconciled, `sessionsLate.ts`); a terminal that opened starts a PROVISIONAL record, which is written when the terminal
 * has proved itself (`sessionRecordConfirm.ts`). The notice is the sentence of the command.
 */
async function createWith(open: Window, input: CreateInput): Promise<void> {
  const result = await open.late.expecting(input, () => createSession(open.client, input)) ?? { sentence: createBusySentence(input.sessionName), changed: false };
  if (result.pending !== undefined && result.terminal !== undefined) {
    open.provisional.start(result.pending, result.terminal);
  }
  report(result, open);
}

/** The session of the row that a node's button was pressed on. */
const sessionOf = (open: Window, row: unknown): ReturnType<SessionsController['sessionOfRow']> => {
  const id = rowIdOf(row);

  return id === undefined ? undefined : open.controller.sessionOfRow(id);
};

/**
 * Resume's reader stage reads nothing, on purpose (owner's decision): creds cuts the output of `creds_exec` at 256 KB, so a read of a transcript would be cut, and every read opens a consent dialog; the resume road also refuses a
 * `Creds SSH:` title. The id is kept in the coai record instead (typed at create, or learned), and `resumeSession` takes it after the reader's: the record, then the saved command, else it attaches and says so.
 */
const readNoId = (): Promise<string | undefined> => Promise.resolve(undefined);

/** Runs the node's command for the session: a PERSON's attach makes the tmux session when the host has none (the reconnect never does). */
function runNode(open: Window, id: string, session: SessionLeaf): Promise<CommandResult> {
  const target = open.controller.targetOf(session.id);
  if (session.hostMissing) {
    return Promise.resolve({ sentence: noTargetSentence(session), changed: false });
  }
  if (id !== 'coai.attachSession') {
    return resumeSession(open.client, { target, readId: readNoId });
  }

  return target === undefined ? Promise.resolve({ sentence: noTargetSentence(session), changed: false }) : attachSession(open.client, target, 'create-or-attach');
}

async function nodeCommand(open: Window, id: string, row: unknown): Promise<void> {
  const session = sessionOf(open, row);
  if (session === undefined) {
    saySessionRowNeeded();

    return;
  }
  await runAndFinish(open, id, session);
}

/** Runs the node's command and ends it. The row key of the session may change during the wait (a consent dialog): the row is asked again when the command has ended. */
async function runAndFinish(open: Window, id: string, session: SessionLeaf): Promise<void> {
  const follow = open.controller.followRow(session.id);
  const result = await runNode(open, id, session);
  finishNode(open, session, result, window === open ? follow() : undefined);
}

/** The terminal that the command opened, or `undefined`. */
const openedTerminal = (result: CommandResult): string | undefined => (result.opened === true ? result.terminal : undefined);

/** A node's command ended: a terminal that opened is tracked by the reconnect under the row `key` that shows the session now (none when it was removed, or the window ended: nothing is tracked; none while the terminal is a new session's that is still being confirmed: the confirmation arms it), and the person is told. */
function finishNode(open: Window, session: SessionLeaf, result: CommandResult, key: string | undefined): void {
  const terminal = openedTerminal(result);
  if (terminal !== undefined && key !== undefined && !open.provisional.proving(session.hostEntryId, session.name, terminal)) {
    open.reconnector.attached(key, session.name, terminal, result.started === true);
  }
  report(result, open);
  void keepLearned(open, session, result);
}

/** A resume that read the Claude session id of a session that has a coai record: the record keeps the id, and the view is drawn again when it changed. */
async function keepLearned(open: Window, session: SessionLeaf, result: CommandResult): Promise<void> {
  if (result.learnedId !== undefined && session.source !== 'creds' && await open.records.learn(session.hostEntryId, session.name, result.learnedId)) {
    open.controller.recordsChanged();
  }
}

/** The one notice for a command that was not pressed on a session row. */
function saySessionRowNeeded(): void {
  void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-no-session-row', title: 'Press the button on a session row of the view.' });
}

/** The label of the button of a confirmed remove. */
const REMOVE_BUTTON = 'Remove';

/** What a removal calls off: the save of a new session that still waits for the proof of its terminal, and the create whose late answer would make one. */
const pendingSavesOf = (open: Window): PendingSaves => ({
  cancel: (hostEntryId, sessionName) => {
    open.provisional.cancel(hostEntryId, sessionName);
    open.late.forgetCreate(hostEntryId, sessionName);
  },
});

/** Remove: a coai record is removed after the person confirms; a creds entry is never deleted from here, and the sentence says so. */
async function removeCommand(open: Window, row: unknown): Promise<void> {
  const session = sessionOf(open, row);
  if (session === undefined) {
    saySessionRowNeeded();

    return;
  }
  const sure = session.source === 'creds' ? REMOVE_BUTTON : await notifyAndAsk({ as: 'warning', class: 'confirmation', source: 'sessions', code: 'sessions-remove-confirm', modal: true, title: `Remove “${session.name}” from coai's list?`, detail: 'The tmux session on the host and the creds entries are not touched.', actions: [REMOVE_BUTTON] });
  if (sure === REMOVE_BUTTON) {
    report(await removeSession(open.records, session, pendingSavesOf(open)), open);
  }
}

/** What each command of the module does, by its id. A Map: an id like `constructor` is no command. */
const RUN = new Map<string, (open: Window, id: string, args: readonly unknown[]) => unknown>([
  ['coai.refreshSessions', (open) => { open.controller.refresh(); }],
  ['coai.cancelSessionsWait', (open, _id, args) => { open.client.cancelWaiting(waitingCallOf(args[0])); }],
  ['coai.createSession', (open) => createCommand(open)],
  ['coai.attachSession', (open, id, args) => nodeCommand(open, id, args[0])],
  ['coai.resumeSession', (open, id, args) => nodeCommand(open, id, args[0])],
  ['coai.removeSession', (open, _id, args) => removeCommand(open, args[0])],
]);

export const command: SessionsModule['command'] = (context, id, args) => {
  const run = RUN.get(id);
  if (run === undefined) {
    throw new Error(`ConnectOtherAIs: the command ${id} is registered by the shell for the sessions module, but the module does not run it`);
  }

  return run(windowOf(context), id, args);
};

export const children: SessionsModule['children'] = (element, changed, context) => {
  fire = changed;

  return element === undefined ? windowOf(context).controller.items().then((rows) => [...rows]) : Promise.resolve([...(element as ViewItem).children]);
};

export const item: SessionsModule['item'] = (element) => treeItem(element as ViewItem);

/** The window ends: the subscriptions go, and the answer waits (a few seconds at most) until the child's tree has ended, SIGKILL included. */
export const deactivate: SessionsModule['deactivate'] = () => {
  const open = window;
  window = undefined;
  if (open === undefined) {
    return undefined;
  }
  endListeners(open);

  return open.client.stop();
};
