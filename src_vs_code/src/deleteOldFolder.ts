import * as vscode from 'vscode';
import { asText } from './asText';
import { coaiDataDir } from './dataDir';
import { deleteRefusalForBackup, deleteRefusalForRealPaths, type FolderInUse, isGone, isInside, mayDeleteTheOldCopy, type MoveRecord, otherSideRefusal, sourceChangedSince, type StorageFingerprint, useRefusal } from './dataMove';
import { isStill, readMove, writeMove } from './moveRecord';
import { notify, notifyAndAsk } from './notify';
import { backupFolderThisSide, overlaySide, storedDataDir } from './sideConfig';

/**
 * Delete what a verified move left behind, and only that.
 *
 * <p>Separate from the move on purpose, and gated on a record the move wrote: a copy that did not verify is a copy that may have lost something, and the old folder is then the only place that something still exists. The
 * gate survives a window reload because the record does.</p>
 *
 * <p>The record belongs to the side that moved (`moveRecord.ts`, issue #1293). Everything that can change while the question is open is looked at again after it.</p>
 */
export type CountAt = (resolvedDirectory: string) => Promise<StorageFingerprint>;

const GO = 'Delete it';

/** `startedWith` is the data folder this window had when it started: its panel and its chats read that one until the window is reloaded. */
export async function deleteTheOldDataFolder(context: vscode.ExtensionContext, countAt: CountAt, startedWith: string): Promise<void> {
  const record = readMove(context.globalState, overlaySide(context));
  if (record === undefined || !mayDeleteTheOldCopy(record)) {
    sayNothingToDelete(record);

    return;
  }
  if (await isGone(record.from)) {
    await forget(context, record);
    sayDeleted(record, `${record.from} is not there any more, so there is nothing to delete.`);

    return;
  }
  await unlessRefused(await refusalBefore(context, record, startedWith), record, async () => {
    if (await confirmed(record)) {
      await unlessRefused(await refusalAfter(context, record, countAt, startedWith), record, () => remove(context, record));
    }
  });
}

/** The record as the page may show it: nothing when the old folder is used again by this window or in this side's settings, or when it cannot be told which folder is used. A read of memory. */
export function moveShown(context: vscode.ExtensionContext): MoveRecord | undefined {
  const record = readMove(context.globalState, overlaySide(context));
  try {
    return record === undefined || [coaiDataDir(), storedDataDir(context)].some((used) => isInside(record.from, used)) ? undefined : record;
  } catch {
    return undefined; // The name of this side cannot be used; the page says so in its own place.
  }
}

/** A record the person's own clean-up made useless is dropped, and one that came meanwhile stays. */
async function forget(context: vscode.ExtensionContext, record: MoveRecord): Promise<void> {
  if (isStill(context.globalState, overlaySide(context), record)) {
    await writeMove(context.globalState, overlaySide(context), undefined);
  }
}

interface Refusal {
  readonly code: string;
  readonly title: string;
}

const refusalOf = (code: string, title: string): Refusal | undefined => (title.length === 0 ? undefined : { code, title });

async function unlessRefused(refusal: Refusal | undefined, { from }: MoveRecord, go: () => Promise<void>): Promise<void> {
  if (refusal === undefined) {
    await go();

    return;
  }
  void notify({ as: 'warning', class: 'refusal', source: 'dataDirectory', subject: from, ...refusal });
}

/** What needs no second read of the old folder: a move without counts cannot be compared later either, so the person is not asked. */
const refusalBefore = async (context: vscode.ExtensionContext, record: MoveRecord, startedWith: string): Promise<Refusal | undefined> =>
  (record.held === undefined ? refusalOf('delete-refused-the-old-folder-changed', sourceChangedSince(record, NOT_COUNTED)) : folderRefusal(context, record.from, startedWith));

const NOT_COUNTED: StorageFingerprint = { rounds: 0, sessions: 0, usageLines: 0, read: true };

/**
 * After the question, which may have been open for hours: the counts of the old folder, because a server that this extension can neither stop nor see may have written to it since the copy; then its use and the backup again; the record and the choices last, with nothing to wait for after them.
 */
async function refusalAfter(context: vscode.ExtensionContext, record: MoveRecord, countAt: CountAt, startedWith: string): Promise<Refusal | undefined> {
  const chosen = choicesOf(context);

  return refusalOf('delete-refused-the-old-folder-changed', sourceChangedSince(record, await countAt(record.from)))
    ?? await folderRefusal(context, record.from, startedWith)
    ?? changedRefusal(context, record, chosen);
}

const changedRefusal = (context: vscode.ExtensionContext, record: MoveRecord, chosen: string): Refusal | undefined =>
  (isStill(context.globalState, overlaySide(context), record) && choicesOf(context) === chosen
    ? undefined
    : refusalOf('delete-refused-the-move-changed', `${record.from} is not deleted: this side's data or backup folder was changed meanwhile. Look at Setup again.`));

/** The folders chosen for this side, to see whether one was changed while the disk was read; a network drive can take long. */
const choicesOf = (context: vscode.ExtensionContext): string => {
  try {
    return JSON.stringify([coaiDataDir(), storedDataDir(context), backupFolderThisSide(context)]);
  } catch {
    return ''; // The name of this side cannot be used, and `usedRefusal` says so.
  }
};

async function folderRefusal(context: vscode.ExtensionContext, old: string, startedWith: string): Promise<Refusal | undefined> {
  const backupFolder = backupFolderThisSide(context);

  return refusalOf('delete-refused-the-folder-is-in-use', await usedRefusal(context, old, startedWith))
    ?? refusalOf('delete-refused-a-backup-is-inside', deleteRefusalForBackup(old, backupFolder, isInside) || await deleteRefusalForRealPaths(old, backupFolder, isInside));
}

const usedRefusal = async (context: vscode.ExtensionContext, old: string, startedWith: string): Promise<string> => {
  try {
    return await useRefusal(old, foldersInUse(context, startedWith)) || await otherSideRefusal(old);
  } catch (error) {
    return `${old} is not deleted: it cannot be told whether coai still uses it (${asText(error)}).`;
  }
};

/** What this window uses, what is stored for this side now (another window may have chosen again), and what this window started with. */
const foldersInUse = (context: vscode.ExtensionContext, startedWith: string): readonly FolderInUse[] => [
  { folder: coaiDataDir(), cure: 'coai keeps its data there now.' },
  { folder: storedDataDir(context), cure: 'It is the data folder in the settings of this side.' },
  { folder: startedWith, cure: 'This window has read it since it started. Reload the window, then delete the folder.' },
];

/** The most destructive question this product asks, so both the asking and the answer are written down — a decline too, which nobody can otherwise account for afterwards. */
const confirmed = async ({ from, to }: MoveRecord): Promise<boolean> => await notifyAndAsk({
  as: 'warning',
  class: 'confirmation',
  source: 'dataDirectory',
  code: 'delete-the-old-data-folder',
  subject: from,
  modal: true,
  title: `Delete ${from}?`,
  detail: `Its contents were copied to ${to} and read back the same.\n\nBefore you press `
    + 'this: every MCP client must already have been given the new block and restarted. A client '
    + 'still configured for this folder will recreate it and write there, and you will be reading '
    + 'one history while it writes another.\n\nWhat is checked is that nothing has been ADDED to '
    + 'or removed from the old folder since the copy. A file edited in place is not something '
    + 'this can see.\n\nThe folder goes to the trash where this system has one. It is the last copy of anything the move did '
    + 'not take — the sign-in tokens and the scratch worktrees are deliberately not copied.',
  action: GO,
}) === GO;

async function remove(context: vscode.ExtensionContext, record: MoveRecord): Promise<void> {
  try {
    await vscode.workspace.fs.delete(vscode.Uri.file(record.from), { recursive: true, useTrash: true });
  } catch (error) {
    void notify({
      as: 'error',
      class: 'failure',
      source: 'dataDirectory',
      code: 'old-folder-not-deleted',
      subject: record.from,
      title: `${record.from} was not deleted: ${asText(error)}`,
      detail: asText(error),
    });

    return;
  }
  await forget(context, record);
  sayDeleted(record, `${record.from} is gone. Your data is in ${record.to}.`);
}

const sayDeleted = ({ from }: MoveRecord, title: string): void => {
  void notify({ as: 'information', class: 'outcome', source: 'dataDirectory', code: 'old-folder-deleted', subject: from, title });
};

const sayNothingToDelete = (record: MoveRecord | undefined): void => {
  void notify({
    as: 'information',
    class: 'refusal',
    source: 'dataDirectory',
    code: 'nothing-to-delete',
    ...(record === undefined ? NO_MOVE : NOT_VERIFIED),
  });
};

const NO_MOVE = {
  subject: 'no-move',
  title: 'This version of coai knows of no move of the data folder on this side, so there is no old folder to delete. If an older version moved it, delete the old folder yourself once you have seen your history in the new one.',
};

const NOT_VERIFIED = {
  subject: 'move-did-not-verify',
  title: 'That move did not check out, so its old folder is the only copy of anything it missed. Nothing will be deleted until a move verifies.',
};
