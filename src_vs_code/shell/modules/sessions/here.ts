// The editor's terminals for the local road of the sessions (issue #1167).
import * as vscode from 'vscode';
import type { LocalLaunch } from '../../../src/sessionsLocal';

/** The editor's terminals for the local road: the one of a title is shown, or a new one starts and is shown. */
export const editorTerminals = {
  show: (name: string): boolean => {
    const found = vscode.window.terminals.find((terminal) => terminal.name === name);
    found?.show();

    return found !== undefined;
  },
  open: (launch: LocalLaunch): void => {
    vscode.window.createTerminal({ name: launch.name, shellPath: launch.shellPath, shellArgs: [...launch.shellArgs], ...(launch.cwd === undefined ? {} : { cwd: launch.cwd }), ...(launch.env === undefined ? {} : { env: { ...launch.env } }) }).show();
  },
};
