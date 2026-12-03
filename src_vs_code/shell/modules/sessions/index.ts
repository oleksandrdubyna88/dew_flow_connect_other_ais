// The `sessions` module (v2 epoch 4 E2, story s2): the view of the SAVED sessions, read through the creds MCP.
// `../../measure` FIRST: this bundle's own copy of the recorder evaluates before anything else here, and that moment is `moduleEval:sessions`.
//
// The shell loads this module when the view `coai.sessions` first asks for its rows or one of its two commands runs, and never at activation. It makes the
// window's one creds MCP client and one controller on first use; opening the view is one `creds_folders` call and one `creds_list` call and no ssh connection.
// The client's child (the creds MCP and its tree) ends in `deactivate`. This bundle holds no once-per-host state (`forbidInputs` of its bundle).
import { mark } from '../../measure';
import * as vscode from 'vscode';
import { CredsMcpClient } from '../../../src/credsMcpClient';
import { realClock } from '../../../src/credsMcpSession';
import { isSessionName } from '../../../src/credsSession';
import { SPIKE_FACTS } from '../../../src/credsSpikeFacts';
import { notify } from '../../../src/notify';
import { attachSession, createSession, resumeSession, type CommandResult, type CreateInput } from '../../../src/sessionCommands';
import { SessionsController } from '../../../src/sessionsController';
import { SessionsReconnector } from '../../../src/sessionsReconnector';
import type { ViewItem } from '../../../src/sessionsView';
import type { SessionsModule } from '../../lazy';

mark('sessionsBody');

interface Window {
  readonly client: CredsMcpClient;
  readonly controller: SessionsController;
  readonly reconnector: SessionsReconnector;
  readonly subscriptions: readonly vscode.Disposable[];
}

let window: Window | undefined;
/** The provider's own "read again" (set by `children`): the controller and the client's waiting list reach the view only through it. */
let fire: () => void = () => undefined;

/** The window's one client and controller, made on first use. */
function windowOf(): Window {
  if (window === undefined) {
    const client = new CredsMcpClient();
    const controller = new SessionsController(client, { terminalNames: () => vscode.window.terminals.map((terminal) => terminal.name) }, () => { fire(); }, () => { window?.reconnector.sessionsChanged(); });
    // The reconnect of a dropped session: attach only, through the attach of the node (SPEC section F). What the spike found about a drop is read from the facts file.
    const reconnector = new SessionsReconnector({
      window: vscode.window,
      clock: realClock,
      isSaved: (name) => controller.isSaved(name),
      attach: async (name) => {
        const entryId = controller.entryIdOfTerminal(name);

        return entryId !== undefined && (await attachSession(client, entryId, SPIKE_FACTS)).opened === true ? 'opened' : 'failed';
      },
      signal: () => SPIKE_FACTS.dropSignal,
      say: (message) => { void notify({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-reconnect-gave-up', title: message }); },
    });
    window = {
      client,
      controller,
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

/** Tells the person what a command came to, and reads the tree again when creds changed something. A refusal changes nothing and is shown in creds' own words. */
function report(result: CommandResult, open: Window): void {
  if (result.changed) {
    void notify({ as: 'information', class: 'outcome', source: 'sessions', code: 'sessions-command-done', title: result.sentence });
    open.controller.refresh();

    return;
  }
  void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-command-refused', title: result.sentence });
}

/** The name and the optional resume id of a new session. A cancel at either question ends it with nothing sent. */
async function askNameAndResume(host: { readonly id: string }): Promise<CreateInput | undefined> {
  const name = await vscode.window.showInputBox({ prompt: 'The name of the tmux session', validateInput: (text) => (isSessionName(text) ? undefined : 'Letters, digits, _ and - only; not first _ or -') });
  if (name === undefined) {
    return undefined;
  }
  const resume = await vscode.window.showInputBox({ prompt: 'The id of a Claude session to resume (leave empty for a new one)', validateInput: (text) => (text === '' || /^[0-9a-f-]{36}$/iu.test(text) ? undefined : 'A UUID, or empty') });

  return resume === undefined ? undefined : { hostEntryId: host.id, sessionName: name, resumeId: resume === '' ? undefined : resume };
}

/** The three questions of a new session: the host entry, the name, an optional Claude session id. */
async function createCommand(open: Window): Promise<void> {
  const hosts = open.controller.hostChoices();
  if (hosts.length === 0) {
    void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-no-host-entry', title: 'No host entry is open to agents in creds yet. Open one in creds, then refresh the view.' });

    return;
  }
  const host = await vscode.window.showQuickPick(hosts.map((one) => ({ label: one.name, id: one.id })), { placeHolder: 'The host entry of the new session' });
  const input = host === undefined ? undefined : await askNameAndResume(host);
  if (input !== undefined) {
    report(await createSession(open.client, input, SPIKE_FACTS), open);
  }
}

/** A row of the view: an object with a text `id`. */
const isIdRow = (row: unknown): row is { readonly id: string } => typeof row === 'object' && row !== null && typeof (row as { id?: unknown }).id === 'string';

/** The session of the row that a node's button was pressed on. */
const sessionOf = (open: Window, row: unknown): ReturnType<SessionsController['sessionOfRow']> => (isIdRow(row) ? open.controller.sessionOfRow(row.id) : undefined);

/** Resume: the id of the Claude session is read from the session's open terminal. The reader of `remoteSessionHost.ts` lives in the chat module's bundle and is not reachable from here yet, so the id is not read and resume attaches and says so (story s3 task t1, partial). */
const readNoId = (): Promise<string | undefined> => Promise.resolve(undefined);

async function nodeCommand(open: Window, id: string, row: unknown): Promise<void> {
  const session = sessionOf(open, row);
  if (session === undefined) {
    void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-no-session-row', title: 'Press the button on a session row of the view.' });

    return;
  }
  report(id === 'coai.attachSession'
    ? await attachSession(open.client, session.entryId, SPIKE_FACTS)
    : await resumeSession(open.client, { hostEntryId: open.controller.hostEntryId(session.vm), sessionName: session.name, entryId: session.entryId, readId: readNoId }, SPIKE_FACTS), open);
}

/** What each command of the module does, by its id. A Map: an id like `constructor` is no command. */
const RUN = new Map<string, (open: Window, id: string, args: readonly unknown[]) => unknown>([
  ['coai.refreshSessions', (open) => { open.controller.refresh(); }],
  ['coai.cancelSessionsWait', (open) => { open.client.cancelWaiting(); }],
  ['coai.createSession', (open) => createCommand(open)],
  ['coai.attachSession', (open, id, args) => nodeCommand(open, id, args[0])],
  ['coai.resumeSession', (open, id, args) => nodeCommand(open, id, args[0])],
]);

export const command: SessionsModule['command'] = (_context, id, args) => {
  const run = RUN.get(id);
  if (run === undefined) {
    throw new Error(`ConnectOtherAIs: the command ${id} is registered by the shell for the sessions module, but the module does not run it`);
  }

  return run(windowOf(), id, args);
};

export const children: SessionsModule['children'] = (element, changed) => {
  fire = changed;

  return element === undefined ? windowOf().controller.items().then((rows) => [...rows]) : Promise.resolve([...(element as ViewItem).children]);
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
