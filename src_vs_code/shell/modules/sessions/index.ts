// The `sessions` module (v2 epoch 4 E2, story s2): the view of the SAVED sessions, read through the creds MCP.
// `../../measure` FIRST: this bundle's own copy of the recorder evaluates before anything else here, and that moment is `moduleEval:sessions`.
//
// The shell loads this module when the view `coai.sessions` first asks for its rows or one of its two commands runs, and never at activation. It makes the
// window's one creds MCP client and one controller on first use; opening the view is one `creds_folders` call and one `creds_list` call and no ssh connection.
// The client's child (the creds MCP and its tree) ends in `deactivate`. This bundle holds no once-per-host state (`forbidInputs` of its bundle).
import { mark } from '../../measure';
import * as vscode from 'vscode';
import { CredsMcpClient } from '../../../src/credsMcpClient';
import { SessionsController } from '../../../src/sessionsController';
import type { ViewItem } from '../../../src/sessionsView';
import type { SessionsModule } from '../../lazy';

mark('sessionsBody');

interface Window {
  readonly client: CredsMcpClient;
  readonly controller: SessionsController;
  readonly subscriptions: readonly vscode.Disposable[];
}

let window: Window | undefined;
/** The provider's own "read again" (set by `children`): the controller and the client's waiting list reach the view only through it. */
let fire: () => void = () => undefined;

/** The window's one client and controller, made on first use. */
function windowOf(): Window {
  if (window === undefined) {
    const client = new CredsMcpClient();
    const controller = new SessionsController(client, { terminalNames: () => vscode.window.terminals.map((terminal) => terminal.name) }, () => { fire(); });
    window = {
      client,
      controller,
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

export const command: SessionsModule['command'] = (_context, id) => {
  switch (id) {
    case 'coai.refreshSessions':
      windowOf().controller.refresh();

      return undefined;
    case 'coai.cancelSessionsWait':
      windowOf().client.cancelWaiting();

      return undefined;
    default:
      throw new Error(`ConnectOtherAIs: the command ${id} is registered by the shell for the sessions module, but the module does not run it`);
  }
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
  open?.subscriptions.forEach((subscription) => { subscription.dispose(); });

  return open?.client.stop();
};
