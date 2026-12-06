// The `pages` module (v2 epoch 4 E4 s1 t2): the one lazy module that hosts every page built on the UI kit. `coai.openPage` takes a page id from the fixed list of
// `registry.ts`; each id has one panel, and an open page is shown again. The entry only registers the command and the `coaiPage` serializer — this module loads on the first
// open (or the first restored tab), never at activation, and a page's own bundle (`dist/pages/<id>.js`) is read by the webview, not by the extension host.
// `../../measure` FIRST: this bundle's own copy of the recorder evaluates before anything else here, and that moment is `moduleEval:pages`.
import { mark } from '../../measure';
import * as vscode from 'vscode';
import { webviewNonce } from '../../../src/webviewNonce';
import { OPEN_PAGE, OPEN_PROMPTS_PAGE, PAGE_COMMANDS, PANEL_PAGE } from '../../ids';
import type { PagesModule } from '../../lazy';
import { PageHost, type HostPorts, type PanelLike } from './host';
import { PROMPTS_PAGE } from './promptsPage';
import { pagesFor } from './registry';

mark('pagesBody');

/** The editor, as one window has it: the folder of the pages is `<extension>/dist/pages`, the only place a page panel may read from. */
function realPorts(context: vscode.ExtensionContext): HostPorts {
  const root = vscode.Uri.joinPath(context.extensionUri, 'dist', 'pages');
  const options = { enableScripts: true, localResourceRoots: [root] };

  return {
    createPanel: (title) => vscode.window.createWebviewPanel(PANEL_PAGE, title, vscode.ViewColumn.Active, options) as unknown as PanelLike,
    options: () => options,
    inPages: (name) => vscode.Uri.joinPath(root, name),
    nonce: webviewNonce,
    log: (message, error) => { console.error(`ConnectOtherAIs: ${message}`, error); },
  };
}

let host: PageHost | undefined;

/** The window's one host, made on first use. */
const hostOf = (context: vscode.ExtensionContext): PageHost => {
  host ??= new PageHost(realPorts(context), pagesFor(context));

  return host;
};

/** The page a command opens: `coai.openPage` opens the page its argument names, and each of the others is the menu entry of one page. */
const pageOf = (id: string, args: readonly unknown[]): unknown => (id === OPEN_PAGE ? args[0] : id === OPEN_PROMPTS_PAGE ? PROMPTS_PAGE : undefined);

export const command: PagesModule['command'] = (context, id, args) => {
  if (!PAGE_COMMANDS.includes(id)) {
    throw new Error(`ConnectOtherAIs: the command ${id} is registered by the shell for the pages module, but that module does not run it`);
  }
  hostOf(context).openPage(pageOf(id, args));
};

export const restorePanel: PagesModule['restorePanel'] = (context, panel, state) => {
  hostOf(context).restore(panel as unknown as PanelLike, state);
};

export const deactivate: PagesModule['deactivate'] = () => undefined;
