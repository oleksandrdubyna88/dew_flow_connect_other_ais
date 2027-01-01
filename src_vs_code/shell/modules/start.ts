// The `start` module (issue #1260): what a window does about the workspace that comes back when VS Code starts. The entry loads it about a second after the window started, and only when the window holds a workspace, or
// when it is the first window of a start and the person chose a workspace. The rules are in `src/startWorkspace.ts`; this file gives them the editor.
import { mark } from '../measure';
import * as vscode from 'vscode';
import { notifyThen } from '../../src/notify';
import { keepPlace, openedUri, storedPlace, type Place } from '../../src/recentWorkspaces';
import { openAtStart, type WindowUse } from '../../src/startWorkspace';
import { remembersTabs, START_WORKSPACE_KEY } from '../ids';
import type { StartModule } from '../lazy';
import { placeWindow } from './placeWindow';

mark('startBody');

const CHOOSE_ANOTHER = 'Choose another';

const isEmpty = (): boolean => vscode.workspace.workspaceFile === undefined && vscode.workspace.workspaceFolders === undefined;

function useOf(context: vscode.ExtensionContext, hadSessions: boolean): WindowUse {
  return {
    empty: isEmpty(),
    unsaved: vscode.workspace.textDocuments.some((document) => document.isDirty),
    tabs: vscode.window.tabGroups.all.flatMap((group) => group.tabs.map((tab) => ({ label: tab.label, known: tab.input !== undefined }))),
    terminals: vscode.window.terminals.length,
    sessions: hadSessions || remembersTabs(context.workspaceState),
  };
}

const isAbsent = (error: unknown): boolean => error instanceof vscode.FileSystemError && error.code === 'FileNotFound';

/** How long a drive may take to answer: one that sleeps needs half a minute at most, a share that is gone may never answer. */
const ANSWER_MS = 30_000;

/** Why a place on this PC cannot be opened. A place in a WSL distro is not looked at: a local window cannot, and VS Code says it itself. */
async function missing(place: Place, stop: vscode.CancellationToken): Promise<string | undefined> {
  return place.distro === '' ? firstOf(look(place), stop, `${place.path} did not answer in ${ANSWER_MS / 1_000} seconds.`) : undefined;
}

const look = (place: Place): Promise<string | undefined> =>
  Promise.resolve(vscode.workspace.fs.stat(vscode.Uri.parse(place.uri))).then(() => undefined, (error: unknown) => `${place.path} ${isAbsent(error) ? 'is not there' : 'cannot be read now'}.`);

/** The answer of the drive, or `late` when it takes too long; a cancel ends the wait at once. */
function firstOf(asked: Promise<string | undefined>, stop: vscode.CancellationToken, late: string): Promise<string | undefined> {
  return new Promise((resolve) => {
    const timer = setTimeout(() => { resolve(late); }, ANSWER_MS);
    const cancel = stop.onCancellationRequested(() => { resolve(undefined); });
    void asked.then(resolve).finally(() => { clearTimeout(timer); cancel.dispose(); });
  });
}

/** One notice; the choice stays, because the drive may only be unplugged. */
function say(place: Place, why: string): void {
  void notifyThen({ as: 'warning', class: 'failure', source: 'sessions', code: 'start-workspace-not-opened', title: `“${place.label}” was not opened:`, shown: why, action: CHOOSE_ANOTHER }, (button) => {
    if (button === CHOOSE_ANOTHER) {
      void vscode.commands.executeCommand('coai.chooseStartWorkspace');
    }
  });
}

const showing = (place: Place, work: (stop: vscode.CancellationToken) => Promise<void>): Promise<void> =>
  Promise.resolve(vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: `Opening ${place.label}…`, cancellable: true }, (_progress, stop) => work(stop)));

async function open(place: Place, replace: boolean): Promise<void> {
  await vscode.commands.executeCommand('vscode.openFolder', vscode.Uri.parse(place.uri), replace ? { forceReuseWindow: true } : { forceNewWindow: true });
}

/** Keeps the workspace of this window in the list of the last ones. */
async function keepOpened(context: vscode.ExtensionContext): Promise<void> {
  const uri = openedUri({ file: vscode.workspace.workspaceFile, folders: (vscode.workspace.workspaceFolders ?? []).map((folder) => folder.uri) }, placeWindow());
  if (uri !== undefined) {
    await keepPlace(context.globalState, uri, Date.now(), storedPlace(context.globalState.get(START_WORKSPACE_KEY))?.uri);
  }
}

export const atStart: StartModule['atStart'] = async (context, claim, hadSessions) => {
  await keepOpened(context);
  if (claim !== undefined) {
    await openAtStart(claim, { now: Date.now, chosen: () => storedPlace(context.globalState.get(START_WORKSPACE_KEY)), use: () => useOf(context, hadSessions), missing, showing, open, say });
  }
};
