// The `sessions` module (v2 epoch 4 E2, story s2): the view of the SAVED sessions, read through the creds MCP.
// `../../measure` FIRST: this bundle's own copy of the recorder evaluates before anything else here, and that moment is `moduleEval:sessions`.
//
// The shell loads this module when the view `coai.sessions` first asks for its rows or one of its two commands runs, and never at activation. It makes the
// window's one creds MCP client and one controller on first use; opening the view is one `creds_folders` call and one `creds_list` call and no ssh connection.
// The client's child (the creds MCP and its tree) ends in `deactivate`. This bundle holds no once-per-host state (`forbidInputs` of its bundle).
import { mark } from '../../measure';
import { homedir } from 'node:os';
import * as vscode from 'vscode';
import { CredsMcpClient } from '../../../src/credsMcpClient';
import { realClock } from '../../../src/credsMcpSession';
import { factsWithRoad, findCredsRoad, hostRoadPorts, type RoadAnswer } from '../../../src/credsRoad';
import { isSessionName } from '../../../src/credsSession';
import { SPIKE_FACTS } from '../../../src/credsSpikeFacts';
import { notify, notifyAndAsk } from '../../../src/notify';
import { attachSession, createSession, NO_HOST_SENTENCE, reconnectAttach, removeSession, resumeSession, rowIdOf, type CommandResult, type CreateInput } from '../../../src/sessionCommands';
import { keepRecordsInSync, SavedRecords } from '../../../src/sessionRecords';
import { SessionsController, type HostChoice } from '../../../src/sessionsController';
import { SessionsReconnector } from '../../../src/sessionsReconnector';
import type { SessionLeaf } from '../../../src/sessionsTree';
import type { ViewItem } from '../../../src/sessionsView';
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
  readonly subscriptions: readonly vscode.Disposable[];
}

let window: Window | undefined;
/** The provider's own "read again" (set by `children`): the controller and the client's waiting list reach the view only through it. */
let fire: () => void = () => undefined;

/** Where the creds MCP is for this host (`credsRoad.ts`): the Windows storage folder of the creds extension, or the Linux half of a Remote-WSL host. */
const roadOf = (context: vscode.ExtensionContext): RoadAnswer => findCredsRoad(hostRoadPorts(context.globalStorageUri.fsPath, homedir()));

/** Ends a window that has no road and no child: its listeners go and its client is disposed. */
function retire(old: Window): void {
  old.reconnector.dispose();
  old.subscriptions.forEach((subscription) => { subscription.dispose(); });
  old.client.dispose();
}

/** A window that was made without a road is ended when the road is there now (the person installed creds meanwhile); its child never started, so nothing else ends with it. */
function retireWhenRoadAppeared(context: vscode.ExtensionContext): void {
  if (window !== undefined && !window.roadFound && roadOf(context).found) {
    retire(window);
    window = undefined;
  }
}

/** The window's one client and controller, made on first use. */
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
      isSaved: (key) => controller.isSaved(key),
      attach: (key) => reconnectAttach(client, controller.targetOf(key)),
      say: (message, why) => {
        void notify(why === 'gave-up'
          ? { as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-reconnect-gave-up', title: 'A saved session dropped and was not attached again.', shown: message }
          : { as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-reconnect-ended', title: 'A saved session ended and was not attached again.', shown: message });
      },
    });
    window = {
      client,
      roadFound: road.found,
      controller,
      records,
      reconnector,
      subscriptions: [
        { dispose: client.onWaiting(() => { fire(); }) },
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
const endOf = (result: CommandResult): 'update' | 'done' | 'refused' => (result.update === true ? 'update' : (result.changed || result.opened === true ? 'done' : 'refused'));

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
  const name = await vscode.window.showInputBox({ prompt: 'The name of the tmux session', validateInput: (text) => (isSessionName(text) ? undefined : 'Letters, digits, _ and - only; not first _ or -') });
  if (name === undefined) {
    return undefined;
  }
  const resume = await vscode.window.showInputBox({ prompt: 'The id of a Claude session to resume (leave empty for a new one)', validateInput: (text) => (text === '' || /^[0-9a-f-]{36}$/iu.test(text) ? undefined : 'A UUID, or empty') });

  return resume === undefined ? undefined : { hostEntryId: host.id, sessionName: name, hostName: host.name, user: host.user, resumeId: resume === '' ? undefined : resume };
}

/** The three questions of a new session: the host entry, the name, an optional Claude session id. */
async function createCommand(open: Window): Promise<void> {
  const hosts = open.controller.hostChoices();
  if (hosts.length === 0) {
    void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-no-host-entry', title: 'No host entry is open to agents in creds yet. Open one in creds, then refresh the view.' });

    return;
  }
  const host = await vscode.window.showQuickPick(hosts.map((one) => ({ label: one.name, id: one.id, name: one.name, user: one.user })), { placeHolder: 'The host entry of the new session' });
  const input = host === undefined ? undefined : await askNameAndResume(host);
  if (input !== undefined) {
    report(await createSession(open.client, open.records, input), open);
  }
}

/** The session of the row that a node's button was pressed on. */
const sessionOf = (open: Window, row: unknown): ReturnType<SessionsController['sessionOfRow']> => {
  const id = rowIdOf(row);

  return id === undefined ? undefined : open.controller.sessionOfRow(id);
};

/** Resume: the id of the Claude session is read from the session's open terminal. The reader of `remoteSessionHost.ts` lives in the chat module's bundle and is not reachable from here yet, so the id is not read and resume attaches and says so (story s3 task t1, partial). */
const readNoId = (): Promise<string | undefined> => Promise.resolve(undefined);

/** Runs the node's command for the session: a PERSON's attach makes the tmux session when the host has none (the reconnect never does). */
function runNode(open: Window, id: string, session: SessionLeaf): Promise<CommandResult> {
  const target = open.controller.targetOf(session.id);
  if (id !== 'coai.attachSession') {
    return resumeSession(open.client, { target, readId: readNoId });
  }

  return target === undefined ? Promise.resolve({ sentence: NO_HOST_SENTENCE, changed: false }) : attachSession(open.client, target, 'create-or-attach');
}

async function nodeCommand(open: Window, id: string, row: unknown): Promise<void> {
  const session = sessionOf(open, row);
  if (session === undefined) {
    saySessionRowNeeded();

    return;
  }
  const result = await runNode(open, id, session);
  if (result.opened === true && result.terminal !== undefined) {
    open.reconnector.attached(session.id, session.name, result.terminal, result.started === true);
  }
  report(result, open);
}

/** The one notice for a command that was not pressed on a session row. */
function saySessionRowNeeded(): void {
  void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-no-session-row', title: 'Press the button on a session row of the view.' });
}

/** The label of the button of a confirmed remove. */
const REMOVE_BUTTON = 'Remove';

/** Remove: a coai record is removed after the person confirms; a creds entry is never deleted from here, and the sentence says so. */
async function removeCommand(open: Window, row: unknown): Promise<void> {
  const session = sessionOf(open, row);
  if (session === undefined) {
    saySessionRowNeeded();

    return;
  }
  const sure = session.source === 'creds' ? REMOVE_BUTTON : await notifyAndAsk({ as: 'warning', class: 'confirmation', source: 'sessions', code: 'sessions-remove-confirm', modal: true, title: `Remove “${session.name}” from coai's list?`, detail: 'The tmux session on the host and the creds entries are not touched.', actions: [REMOVE_BUTTON] });
  if (sure === REMOVE_BUTTON) {
    report(await removeSession(open.records, session), open);
  }
}

/** What each command of the module does, by its id. A Map: an id like `constructor` is no command. */
const RUN = new Map<string, (open: Window, id: string, args: readonly unknown[]) => unknown>([
  ['coai.refreshSessions', (open) => { open.controller.refresh(); }],
  ['coai.cancelSessionsWait', (open) => { open.client.cancelWaiting(); }],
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
  open?.reconnector.dispose();
  open?.subscriptions.forEach((subscription) => { subscription.dispose(); });

  return open?.client.stop();
};
