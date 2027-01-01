// The workspace that comes back when VS Code starts (issue #1260): the first row of Saved Sessions, and the choice it opens.
import * as vscode from 'vscode';
import { notify } from '../../../src/notify';
import { keepPlace, localUriOf, recentPlaces, storedPlace, whereIs, type Place } from '../../../src/recentWorkspaces';
import { startRowWords } from '../../../src/startWorkspace';
import type { ViewItem } from '../../../src/sessionsView';
import { START_UNKNOWN_KEY, START_WORKSPACE_KEY } from '../../ids';
import { placeWindow } from '../placeWindow';

const COMMAND = 'coai.chooseStartWorkspace';

const chosenIn = (context: vscode.ExtensionContext): Place | undefined => storedPlace(context.globalState.get(START_WORKSPACE_KEY));

/** The first row of the view. */
export function startRow(context: vscode.ExtensionContext): ViewItem {
  const words = startRowWords(chosenIn(context), context.globalState.get(START_UNKNOWN_KEY) === true);

  return { ...words, id: 'start:workspace', description: '', icon: 'rocket', collapsible: 'none', contextValue: 'coai.start', command: COMMAND, children: [] };
}

/** The `TreeItem` of a row, with the command of its press when it has one. */
export function pressable(row: ViewItem, item: vscode.TreeItem): vscode.TreeItem {
  return row.command === undefined ? item : Object.assign(item, { command: { command: row.command, title: row.label } });
}

/** What a row of the choice does: the place it names, nothing, or a dialog that names one. */
type Pick = vscode.QuickPickItem & { readonly take?: () => Promise<Place | undefined | 'nothing'> };

const mark = (chosen: boolean): string => (chosen ? '   ✓ chosen' : '');

/** The rows: the workspaces opened last with the chosen one marked, nothing, and the two dialogs (one dialog cannot offer a folder and a file on Windows and Linux). */
function rows(places: readonly Place[], chosen: Place | undefined): readonly Pick[] {
  return [
    ...places.map((place): Pick => ({ label: `$(window) ${place.label}`, description: `${whereIs(place)}${mark(place.uri === chosen?.uri)}`, take: () => Promise.resolve(place) })),
    { label: '', kind: vscode.QuickPickItemKind.Separator },
    { label: '$(circle-slash) Nothing', description: mark(chosen === undefined).trim(), take: () => Promise.resolve('nothing') },
    { label: '$(folder-opened) Browse for a folder…', take: () => browse({ canSelectFolders: true, canSelectFiles: false }) },
    { label: '$(file) Browse for a workspace file…', take: () => browse({ canSelectFolders: false, canSelectFiles: true, filters: { 'VS Code workspace': ['code-workspace'] } }) },
  ];
}

const TITLE = 'The workspace that comes back when VS Code starts';

/** The place picked in a dialog of the editor; one that a local window cannot open is refused, and the choice stays. */
async function browse(what: vscode.OpenDialogOptions): Promise<Place | undefined> {
  const [uri] = await vscode.window.showOpenDialog({ ...what, canSelectMany: false, title: TITLE, openLabel: 'Choose' }) ?? [];
  if (uri === undefined) {
    return undefined;
  }
  const text = localUriOf(uri, placeWindow());
  if (text === undefined) {
    void notify({
      as: 'warning', class: 'refusal', source: 'sessions', code: 'start-workspace-refused', title: 'The workspace was not chosen:',
      shown: `“${uri.path}” is not on this PC. coai can open a workspace at the start only when it is on this PC or in a WSL distro of it. The choice stays as it was.`,
    });
  }

  return storedPlace({ uri: text });
}

const taken = (picked: Pick | undefined): Promise<Place | 'nothing' | undefined> => picked?.take?.() ?? Promise.resolve(undefined);

/** The choice: the workspaces opened last, nothing, or one from a dialog, which then joins the list. `changed` draws the view again. */
export async function chooseStart(context: vscode.ExtensionContext, changed: () => void): Promise<void> {
  const store = context.globalState;
  const picked = await vscode.window.showQuickPick(rows(recentPlaces(store), chosenIn(context)), { title: TITLE, matchOnDescription: true });
  const place = await taken(picked);
  if (place !== undefined) {
    await store.update(START_WORKSPACE_KEY, place === 'nothing' ? undefined : { uri: place.uri });
    changed();
    await keepPicked(store, place);
  }
}

/** The place joins the list after the choice is stored and shown: a failure of this write loses nothing that was asked for. A place that is in the list already keeps its time. */
async function keepPicked(store: vscode.Memento, place: Place | 'nothing'): Promise<void> {
  if (place !== 'nothing' && !recentPlaces(store).some((one) => one.uri === place.uri)) {
    await keepPlace(store, place.uri, Date.now(), place.uri);
  }
}
