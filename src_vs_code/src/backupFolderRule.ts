/**
 * Why a folder cannot be the backup folder on the grounds of WHERE it is, or empty — the picker's half of `folder-overlaps-data` (D3 of `research/PLAN_data_folder_backup.md`).
 *
 * <p>The folder must not be the data folder, inside it, or contain it. The server checks it again on real paths (links and mount points resolve there); this is the early, cheap one, so a person is told
 * before anything is saved. `within` is the platform's own comparison (`dataCommands.ts` `isInside`: case-insensitive on Windows, a separator before the prefix test), handed in so the rule is a test
 * without a filesystem.</p>
 */
export function backupFolderRefusal(folder: string, dataDirectory: string, within: (outer: string, inner: string) => boolean): string {
  if (folder.trim() === '') {
    return 'No folder was chosen.';
  }
  if (within(dataDirectory, folder)) {
    return `${folder} is your data folder or inside it. A backup there would be lost with the data it protects. Choose a folder on another drive.`;
  }
  if (within(folder, dataDirectory)) {
    return `${folder} contains your data folder, so the backup would copy itself into itself. Choose a folder that is not above it.`;
  }

  return '';
}
