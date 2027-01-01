import * as vscode from 'vscode';
import { saveChoice } from './dataCommands';
import { coaiDataDir, whereData } from './dataDir';
import { notify, notifyAndAsk } from './notify';
import { copiedLines, copyWindowData, notSwitchedLine, stoppedLine } from './oneFolder';
import { claudeFolderHere, type RoundStore } from './roundStores';
import { samePlace } from './roundStoresHost';
import type { OneFolderResult } from './roundStoresHtml';
import { overlaySide } from './sideConfig';

/**
 * The press "Use one folder…" in Setup (issue #1256): asks, copies what this window wrote (`oneFolder.ts`), and only then changes the setting. The old folder stays as it is, and is remembered, so that its rounds can still be read.
 */
const KEPT = 'coai.keptDataFolders@';

const keyOf = (context: vscode.ExtensionContext): string => `${KEPT}${overlaySide(context)}`;

/** The folders that this window used before, without the one it uses now. */
export function keptFolders(context: vscode.ExtensionContext): readonly string[] {
  const stored = context.globalState.get<unknown>(keyOf(context));
  const now = coaiDataDir();

  return Array.isArray(stored) ? stored.filter((one): one is string => typeof one === 'string' && one !== now) : [];
}

/** What came of the press; nothing when the person said no. */
export async function useOneFolder(context: vscode.ExtensionContext, stores: readonly RoundStore[]): Promise<OneFolderResult | undefined> {
  const from = coaiDataDir();
  const target = claudeFolderHere(stores);
  if (target === undefined) {
    return stopped('there is no second folder of Claude Code on this side now, or it did not answer', from);
  }
  if (whereData(() => false).source === 'environment') {
    return stopped('the folder of this window comes from the environment variable COAI_DATA_DIR, which wins over the setting. Take it out first', from);
  }

  return await said(from, target.folder) ? copyAndSwitch(context, from, target.folder) : undefined;
}

const stopped = (why: string, folder: string): OneFolderResult => ({ done: false, lines: [stoppedLine(why, folder)] });

/** The same sentences as under the table of Setup, for a person who does not see that one. */
export const sayResult = ({ done, lines }: OneFolderResult): void => {
  void notify({ as: done ? 'information' : 'warning', class: 'outcome', source: 'dataDirectory', code: 'use-one-folder-result', title: lines[0]!, detail: lines.slice(1).join(' ') });
};

const GO = 'Use one folder';

const said = async (from: string, to: string): Promise<boolean> => await notifyAndAsk({
  as: 'information',
  class: 'confirmation',
  source: 'dataDirectory',
  code: 'use-one-folder',
  subject: to,
  modal: true,
  title: `Keep this window's data in ${to}?`,
  detail: `The chats of ${from} are copied there and checked first. Nothing is overwritten and nothing is deleted. The old folder stays as it is, and its rounds can still be read on the Review rounds page.`,
  action: GO,
}) === GO;

async function copyAndSwitch(context: vscode.ExtensionContext, from: string, to: string): Promise<OneFolderResult> {
  const copied = await vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: 'Copying the chats…' }, (progress) =>
    copyWindowData(from, to, { pid: process.pid, now: Date.now, step: (path) => { progress.report({ message: path }); } }));
  if (copied.kind === 'stopped') {
    return stopped(copied.why, from);
  }
  // First: a window that ends right after the setting changed must still know where the old rounds are. `keptFolders` leaves out the folder of now, so a switch that fails shows nothing of it.
  await context.globalState.update(keyOf(context), [...new Set([...keptFolders(context), from])]);
  if (await saveChoice(context, to, '') !== 'saved' || !await samePlace(coaiDataDir(), to)) {
    return { done: false, lines: [notSwitchedLine(to, coaiDataDir())] };
  }

  return { done: true, lines: copiedLines(copied), already: copied.already };
}
