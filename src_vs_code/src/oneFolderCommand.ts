import * as vscode from 'vscode';
import { saveChoice } from './dataCommands';
import { coaiDataDir, whereData } from './dataDir';
import { notify, notifyAndAsk } from './notify';
import { changesSince, copiedLines, copyWindowData, type CopyOutcome, lateLines, notSwitchedLine, oneCopyInto, stoppedLine } from './oneFolder';
import type { RoundStore } from './roundStores';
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

/** What came of the press; nothing when the person said no. `target` asks which folder Claude Code uses now. */
export async function useOneFolder(context: vscode.ExtensionContext, target: () => Promise<RoundStore | undefined>): Promise<OneFolderResult | undefined> {
  const from = coaiDataDir();
  if (whereData(() => false).source === 'environment') {
    return stopped('the folder of this window comes from the environment variable COAI_DATA_DIR, which wins over the setting. Take it out first', from);
  }
  const to = await target();

  return to === undefined
    ? stopped('there is no second folder of Claude Code on this side now, or it did not answer', from)
    : askAndCopy(context, from, to.folder, target);
}

const askAndCopy = async (context: vscode.ExtensionContext, from: string, to: string, target: () => Promise<RoundStore | undefined>): Promise<OneFolderResult | undefined> =>
  (await said(from, to) ? oneByOne(from, to, () => copyAndSwitch(context, from, to, target)) : undefined);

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

async function oneByOne(from: string, to: string, copy: () => Promise<OneFolderResult>): Promise<OneFolderResult> {
  const result = await oneCopyInto(to, copy);

  return 'held' in result ? stopped(result.held, from) : result;
}

/** One progress for all of it: the last look reads the old folder whole again. */
const copyAndSwitch = async (context: vscode.ExtensionContext, from: string, to: string, target: () => Promise<RoundStore | undefined>): Promise<OneFolderResult> =>
  vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: 'Copying the chats…' }, async (progress) => {
    const step = (path: string): void => { progress.report({ message: path }); };
    const copied = await copyWindowData(from, to, { pid: process.pid, now: Date.now, step });
    if (copied.kind === 'stopped') {
      return stopped(copied.why, from);
    }
    // The person may have read the question for a while, and the copy took its time.
    step('the folder of Claude Code');
    const why = whyNotThere(await target(), to);

    return why === undefined ? switchTo(context, { from, to, step }, copied) : { done: false, lines: [notSwitchedLine(to, from, why)] };
  });

function whyNotThere(now: RoundStore | undefined, to: string): string | undefined {
  if (now === undefined) {
    return 'coai could not ask again which folder Claude Code uses';
  }

  return now.folder === to ? undefined : 'Claude Code uses another folder now';
}

interface Move {
  readonly from: string;
  readonly to: string;
  readonly step: (path: string) => void;
}

async function switchTo(context: vscode.ExtensionContext, { from, to, step }: Move, copied: Extract<CopyOutcome, { readonly kind: 'copied' }>): Promise<OneFolderResult> {
  step('the setting');
  // First: a window that ends right after the setting changed must still know where the old rounds are. `keptFolders` leaves out the folder of now, so a switch that fails shows nothing of it.
  await context.globalState.update(keyOf(context), [...new Set([...keptFolders(context), from])]);
  if (await saveChoice(context, to, '') !== 'saved' || !await samePlace(coaiDataDir(), to)) {
    return { done: false, lines: [notSwitchedLine(to, coaiDataDir(), 'the setting could not be changed')] };
  }

  return { done: true, lines: [...copiedLines(copied), ...lateLines(await changesSince(from, copied.read, step), from)], already: copied.already };
}
