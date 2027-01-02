import { lstat, readdir, readlink, realpath, stat } from 'node:fs/promises';
import { dirname, isAbsolute, join, parse, resolve, sep } from 'node:path';
import { asText } from './asText';
import { DATABASE_FILE, HISTORY_THAT_CLASHES } from './dataDir';

/**
 * Whether a data directory may be moved, and whether the move that happened worked.
 *
 * <p>Free of `vscode` so every one of these decisions is a test rather than something checked by
 * clicking. The dialogs, the folder picker and the copy itself are `extension.ts`'s; what is here is
 * every judgement they make, because a judgement behind a dialog is a judgement nobody checks.</p>
 *
 * <p><b>Read this next to `dataChoice.ts`, which holds the opposite rule about the same folder.</b>
 * Adopting a folder at install time is reading a history that is already there: a non-empty folder
 * is the whole point. Moving is writing where nothing is: a non-empty destination is refused,
 * because copying a database over a side's own history destroys it — and destroys it before the
 * "check your history before deleting anything" step could possibly notice.</p>
 */

/** What is running, or left behind by something that was. */
export interface SourceActivity {
  /** `coai.db-wal` / `coai.db-shm`, if they are there. */
  readonly sidecars: readonly string[];
  /** Reviewer processes this data directory says are alive. */
  readonly livePids: number;
}

/** What a directory holds, counted rather than described, so two of them can be compared. */
export interface StorageFingerprint {
  /** Rounds, counted in SQL by the server rather than over a page of results. */
  readonly rounds: number;
  /** Session files. */
  readonly sessions: number;
  /** Lines of the spending ledger. */
  readonly usageLines: number;
  /**
   * Whether the counts above were actually READ.
   *
   * <p><b>Without this, two failures verify each other.</b> `readLog` turns an unreadable database
   * into an empty log and the filesystem helpers turn every error into a zero — so a source that
   * could not be read and a destination that could not be read produce identical all-zero
   * fingerprints, `verificationFailure` finds no difference, and the move is recorded as verified.
   * The delete is then offered for a directory nothing ever successfully read. (CodeRabbit, Major.)</p>
   */
  readonly read: boolean;
  /**
   * How many entries each moved DIRECTORY holds, by name.
   *
   * <p>Three counts could not see an edited prompt, a replaced picture or an audit record — they
   * cover the database, the sessions and the ledger, and the inventory moves sixteen things (codex,
   * code round). This sees anything added to or removed from the rest of them.</p>
   *
   * <p>What it deliberately does NOT see is a file edited in place without changing the count. The
   * cure for that is hashing every byte of a copy that is on a network drive by definition, and the
   * price is not worth the last increment — so it is said here rather than implied.</p>
   *
   * <p>Optional, because a record written before this existed has none, and a comparison that cannot
   * be made must not read as one that passed.</p>
   */
  readonly entries?: Readonly<Record<string, number>>;
}

/** What is known about the last move, kept so the delete can be offered later — or refused. */
export interface MoveRecord {
  readonly from: string;
  readonly to: string;
  readonly verified: boolean;
  /**
   * What the SOURCE held when the copy was taken.
   *
   * <p>Optional because a record written by an older build has none — and that is treated as
   * "cannot compare", never as "nothing changed". See {@link sourceChangedSince}.</p>
   */
  readonly held?: StorageFingerprint;
}

/**
 * Why this destination cannot be moved into, or empty.
 *
 * <p>Anything that CARRIES history refuses it, not only the database. A destination holding
 * `sessions/` and no `coai.db` is somebody's half-finished attempt, and copying into it merges two
 * histories into a third that belongs to neither — the same loss, arrived at by a route the
 * obvious check does not cover.</p>
 *
 * <p>What is NOT moved is not consulted: a `logs/` or a `servers/` in the destination was written by
 * whatever already runs there, carries nothing this move would overwrite, and refusing on it would
 * refuse most of the real destinations somebody would pick.</p>
 */
/**
 * Why this destination cannot be the one, on the grounds of WHERE it is, or empty.
 *
 * <p><b>The worst finding of the code round</b> (codex, Blocking). `C:\coai` moved into
 * `C:\coai\new` passes every other check — the destination is empty, nothing is running, the copy
 * succeeds and verifies. Then deleting the source takes the copy inside it, and the configuration is
 * left pointing at a directory that no longer exists.</p>
 *
 * <p>Both paths are compared after canonicalising, and a separator is appended before the prefix
 * test so that `C:\coai2` is not read as living inside `C:\coai`.</p>
 *
 * @param within Whether the second path is the first, or sits inside it. Injected so the rule is
 *   testable without a filesystem, and so the caller supplies the platform's own comparison.
 */
export function destinationPlaceRefusal(source: string, destination: string, within: (outer: string, inner: string) => boolean): string {
  if (within(source, destination)) {
    return `${destination} is inside ${source}, which is the folder being copied. The copy would `
      + 'land inside its own source, and deleting the old folder afterwards would take the copy with '
      + 'it. Choose a folder outside this one.';
  }

  if (within(destination, source)) {
    return `${destination} contains ${source}, the folder being copied. Choose a folder that is not `
      + 'above this one.';
  }

  return '';
}

export function destinationRefusal(holds: readonly string[]): string {
  const clashes = holds.filter((entry) => HISTORY_THAT_CLASHES.includes(entry));
  if (clashes.length === 0) {
    return '';
  }

  return `That folder already holds ${clashes.join(', ')}, which means it has a history of its own. `
    + 'Copying into it would write over that history before anything could check it. Choose an empty '
    + 'folder, or a side name inside this one that is not in use.';
}

/**
 * Why this directory cannot be copied FROM right now, or empty.
 *
 * <p>A database being written while it is read copies as a file missing its newest transactions —
 * and because the journal mode is WAL, those transactions are sitting in a sidecar this move would
 * have to take as well. A sidecar that exists means either that something has the database open, or
 * that something was killed while it did; neither is a state to copy from.</p>
 *
 * <p>The extension cannot stop the server: the MCP client owns that process. So it refuses and says
 * what to stop, which is the only honest thing available to it.</p>
 */
export function sourceRefusal(activity: SourceActivity): string {
  if (activity.livePids > 0) {
    return `${activity.livePids} reviewer ${activity.livePids === 1 ? 'process is' : 'processes are'} `
      + 'still running against this folder. Let them finish, or stop them, before moving what they '
      + 'are writing to.';
  }

  return '';
}

/**
 * What is worth saying about the source before copying it, or empty.
 *
 * <p><b>A write-ahead log used to refuse the move, and that was wrong twice over</b> (codex, plan
 * round). It made the feature unreachable for exactly the installations most likely to want it: an
 * unclean stop leaves a sidecar behind and nothing removes it by itself, so those installations
 * could never move at all. And it contradicted the inventory, which copies BOTH sidecars precisely
 * because they carry committed rounds — with nothing running, copying the three files together IS a
 * consistent snapshot.</p>
 *
 * <p>So it is said rather than enforced. What the extension genuinely cannot know is whether the MCP
 * client has a server attached, because the server opens the database per write and closes it: an
 * absent sidecar proves nothing either. The defence that actually holds is
 * {@link sourceChangedSince}, read immediately before the delete.</p>
 */
/**
 * What a PARTITIONED move is about to leave behind, or empty.
 *
 * <p><b>All three vendors of the plan round found this independently, one of them Blocking.</b> The
 * server writes its logs to the ROOT of a chosen directory and not to the side inside it, because
 * `SettingsFile.DataDirFrom` applies no side — so a move reading `<root>/<side>` finds no `logs/`
 * there to take, succeeds, and leaves them on the machine the person is about to reformat.</p>
 *
 * <p>The first draft called that a caveat and wrote it in the inventory fixture and a code comment.
 * Neither is a thing anybody opens while moving their data: at the moment it mattered it was still a
 * silent omission of the one thing this change was asked for. So it is SAID, where the decision is
 * made.</p>
 *
 * <p><b>Said rather than compensated for.</b> Copying the root's logs into the side directory would
 * put them where the server will never write again — trading a gap somebody can see for a divergence
 * nobody can. Where the server writes them is the other half's defect
 * and needs a release.</p>
 *
 * @param side The side in effect, or empty. No side means the logs are inside the folder being moved.
 * @param rootLogs Where they actually are — empty when there are none to mention.
 */
export function logsStrandedInTheRoot(side: string, rootLogs: string, source: StorageFingerprint): string {
  // Decided from what the SOURCE actually holds, never from a probe of the root. The probe had three
  // defects between them worth more than it was: `chosenRoot()` is EMPTY on a default directory, so
  // a side configured there — a machine about to be reformatted — got no warning at all; `exists()`
  // answers 'no' for a permission error exactly as for absence, so an unreadable root silently
  // suppressed it; and it ran when the modal opened, which is a wait of unbounded length on a share.
  //
  // Reading the fingerprint instead removes all three AND self-corrects: when the server's own fix
  // puts logs inside the side directory, the source will hold them, this returns nothing, and
  // nobody has to remember to edit it. (gemini and codex, code round.)
  if (side.trim().length === 0 || rootLogs.trim().length === 0) {
    return '';
  }

  if ((source.entries?.['logs/'] ?? 0) > 0) {
    return '';
  }

  return `Your logs are NOT part of this move. This installation is partitioned as '${side}', and the `
    + `server writes its logs to ${rootLogs} — outside the folder being copied — so they stay where `
    + 'they are. Copy that folder yourself if you want them, and keep it if you are about to reformat '
    + 'this machine.';
}

export function sourceWarning(activity: SourceActivity): string {
  if (activity.sidecars.length === 0) {
    return '';
  }

  return `${activity.sidecars.join(' and ')} ${activity.sidecars.length === 1 ? 'is' : 'are'} beside `
    + 'the database, which means something has it open or was stopped while it did. They are copied '
    + 'with it, so the rounds in them travel too — but if your MCP client is running, stop it first: '
    + 'a database copied while it is being written to arrives missing whatever was written during the '
    + 'copy.';
}

/**
 * Why the old folder must not be deleted after all, or empty.
 *
 * <p><b>The one defence available against a writer nobody can enumerate.</b> The extension cannot
 * stop the MCP client's server, and cannot detect one attached — so a move can copy, verify, and
 * then have the server append another round to the SOURCE before anybody presses delete. Both codex
 * and gemini raised it, from different directions.</p>
 *
 * <p>Reading the source again immediately before deleting it turns that silent loss into a refusal.
 * A record with no fingerprint — written by an older build — cannot be compared, and "cannot
 * compare" is not "nothing changed": it refuses, because the alternative is deleting a directory
 * nobody checked.</p>
 */
export function sourceChangedSince(record: MoveRecord, now: StorageFingerprint): string {
  if (!now.read) {
    return `${record.from} could not be read, so there is no way to tell whether anything has been `
      + 'written to it since it was copied. It has not been deleted.';
  }

  if (record.held === undefined) {
    return `${record.from} was moved by an older version of this extension, which did not record what `
      + 'it held. There is nothing to compare it against, so it is not deleted — remove it yourself '
      + 'once you have seen your history in the new folder.';
  }

  const moved = differences(record.held, now);

  return moved.length === 0
    ? ''
    : `${record.from} has been written to since it was copied — ${moved}. Something is still using `
      + 'it, which is almost always an MCP client that has not been restarted with the new folder. '
      + 'Nothing has been deleted.';
}

/** The counts that differ, as a person reads them — or empty when none do. */
function differences(before: StorageFingerprint, after: StorageFingerprint): string {
  const wrong: string[] = [];
  const exactly = (what: string, from: number, to: number): void => {
    if (from !== to) {
      wrong.push(`${what}: ${from} before, ${to} after`);
    }
  };

  exactly('rounds', before.rounds, after.rounds);
  exactly('sessions', before.sessions, after.sessions);
  exactly('ledger lines', before.usageLines, after.usageLines);

  // Compared only when BOTH sides have them. One side without is a comparison that cannot be made,
  // and reporting "0 before, 40 after" for a record that simply predates this field would refuse
  // every move made by an older build.
  if (before.entries !== undefined && after.entries !== undefined) {
    const named = [...new Set([...Object.keys(before.entries), ...Object.keys(after.entries)])];
    for (const name of named.sort((a, b) => a.localeCompare(b))) {
      const from = before.entries[name] ?? 0;
      const to = after.entries[name] ?? 0;

      if (HISTORY_THAT_CLASHES.includes(name)) {
        exactly(name, from, to);
      } else if (to < from) {
        // An entry that may legitimately MERGE is held to "at least as many" rather than equal.
        // `logs/` is the one, because a destination is ALLOWED to hold logs already — so the copy
        // adds to them and the count is higher by whatever was there. Demanding equality made every
        // move into such a folder fail its own verification, never repoint and never unlock the
        // delete: a bug this change introduced by permitting that destination in the first place.
        // (gemini, code round.) Fewer still fails, so a partial copy is caught exactly as before.
        wrong.push(`${name}: ${from} before, only ${to} after`);
      }
    }
  }

  return wrong.join('; ');
}

/**
 * Why a completed move cannot be called verified, or empty.
 *
 * <p>Three counts rather than one, because they fail differently: the database is a single file and
 * nearly always arrives whole, while the sessions are a hundred small ones and are exactly what a
 * partial copy loses. A verification that counted only rounds would call that move a success.</p>
 *
 * <p><b>More is a failure too.</b> A destination that reads back more than the source is not a
 * destination this move filled — it held a history the refusal should have caught, or two moves are
 * racing. "At least as many" would pass both.</p>
 */
export function verificationFailure(before: StorageFingerprint, after: StorageFingerprint): string {
  // A count nobody could read is not a count. Two of them agreeing at zero is the one way this
  // function can call a move verified without anything having been verified at all.
  if (!before.read || !after.read) {
    return `${before.read ? 'The new folder' : 'The old folder'} could not be read back, so this move `
      + 'has not been checked. Nothing has been deleted, and the old folder is exactly as it was.';
  }

  const said = differences(before, after);

  return said.length === 0
    ? ''
    : `The new folder does not read back what the old one held — ${said}. Nothing has been deleted, `
      + 'and the old folder is exactly as it was; check what is missing before using either.';
}

/**
 * Whether the old copy of a moved directory may be deleted.
 *
 * <p>Only after a move that VERIFIED. A copy that did not verify is a copy that may have lost
 * something, and the old folder is then the only place that something still exists — which is why
 * the delete is a separate action rather than the tail of the same click.</p>
 *
 * <p>The same-directory case cannot arise from the flow and is refused all the same: a record left
 * by an older build, or a hand-edited setting, would otherwise delete the directory in use. A guard
 * against a state that "cannot happen" costs one comparison.</p>
 */
export function mayDeleteTheOldCopy(record: MoveRecord | undefined): boolean {
  return record !== undefined && record.verified && record.from !== record.to;
}

/**
 * Whether the backup home of `backupFolder` — `<folder>/coai-backups/<name>` — sits inside `oldFolder`, the folder a delete would remove (D17 step 5).
 *
 * <p>The home's own name is not needed: a backup folder that is the old folder or inside it puts the home inside it, and one above it (the old ROOT of a side that lives beside the home) does not. `within`
 * is the platform's comparison, handed in so this is a test without a filesystem.</p>
 */
export function backupHomeInside(oldFolder: string, backupFolder: string, within: (outer: string, inner: string) => boolean): boolean {
  return backupFolder.trim() !== '' && within(oldFolder, join(backupFolder, 'coai-backups'));
}

/** The sentence that refuses deleting the old data folder while a backup home is inside it, or empty when it may go on. */
export function deleteRefusalForBackup(oldFolder: string, backupFolder: string, within: (outer: string, inner: string) => boolean): string {
  return backupHomeInside(oldFolder, backupFolder, within)
    ? `${oldFolder} holds your backup (${join(backupFolder, 'coai-backups')}), so deleting it would delete the backup with it. Choose the backup folder somewhere else first (the command Choose the backup folder), then delete the old folder.`
    : '';
}

/** The real path of a folder (every link resolved), or the reason it cannot be: a drive that is not there, a folder that was removed. */
export type RealPathOf = (path: string) => Promise<string>;

const realPathOnDisk: RealPathOf = (path) => realpath(path);

/**
 * The refusal of the delete again, on REAL paths: a spelled path says nothing when a link stands in it (a backup folder that is a link into the old folder, a `coai-backups` that is one, an old folder reached
 * through one), so the old folder, the backup folder and the home are resolved first and compared as they are on the disk. When either cannot be resolved the delete is refused, never allowed: a backup that cannot
 * be looked at cannot be promised to survive. Empty when no backup folder is set (nothing to protect) or the delete may go on.
 */
export async function deleteRefusalForRealPaths(
  oldFolder: string,
  backupFolder: string,
  within: (outer: string, inner: string) => boolean,
  resolveReal: RealPathOf = realPathOnDisk,
): Promise<string> {
  if (backupFolder.trim() === '') {
    return '';
  }
  try {
    return await realRefusal(oldFolder, backupFolder, within, resolveReal);
  } catch (error: unknown) {
    return unresolvable(oldFolder, backupFolder, error);
  }
}

function unresolvable(oldFolder: string, backupFolder: string, error: unknown): string {
  return `${oldFolder} or the backup folder ${backupFolder} could not be looked at (${error instanceof Error ? error.message : String(error)}), so it cannot be told whether deleting ${oldFolder} would delete the backup. Reconnect the drive or choose the backup folder again, then delete the old folder.`;
}

async function realRefusal(oldFolder: string, backupFolder: string, within: (outer: string, inner: string) => boolean, resolveReal: RealPathOf): Promise<string> {
  const [oldReal, folderReal] = await Promise.all([resolveReal(oldFolder), resolveReal(backupFolder)]);
  const home = await resolveReal(join(backupFolder, 'coai-backups')).catch(() => join(folderReal, 'coai-backups'));

  return within(oldReal, home)
    ? `${oldFolder} holds your backup (${home}), so deleting it would delete the backup with it. Choose the backup folder somewhere else first (the command Choose the backup folder), then delete the old folder.`
    : '';
}

/**
 * Whether one path is the other, or sits inside it — the platform's own comparison.
 *
 * <p>Case-insensitive on Windows, where `C:\Coai` and `c:\coai` are one directory, and a separator
 * is appended before the prefix test so `C:\coai2` is not read as living inside `C:\coai`.</p>
 */
export function isInside(outer: string, inner: string): boolean {
  const fold = (path: string): string => (process.platform === 'win32' ? path.toLowerCase() : path);
  const a = fold(resolve(outer));
  const b = fold(resolve(inner));

  return b === a || b.startsWith(a.endsWith(sep) ? a : `${a}${sep}`);
}

/** A folder that coai uses, and what the person is told when the old folder is, or holds, that one. */
export interface FolderInUse {
  readonly folder: string;
  readonly cure: string;
}

/**
 * Why the old folder must stay because coai uses it, or empty (issue #1293). Asked as the paths are spelled and then as they are on the disk, link by link: a folder in use can be reached through a link that stands inside the old folder and
 * leads out of it again, and that link would go with the folder. A folder that is not there or cannot be looked at refuses.
 */
export async function useRefusal(old: string, used: readonly FolderInUse[]): Promise<string> {
  const distinct = used.filter(({ folder }, at) => used.findIndex((one) => one.folder === folder) === at);
  try {
    const one = distinct.find(({ folder }) => isInside(old, folder)) ?? await usedOnDisk(old, distinct);

    return one === undefined ? '' : inUse(old, one);
  } catch (error: unknown) {
    return `${old} is not deleted: it cannot be told whether coai still uses it (${asText(error)}). Make that folder reachable, then try again.`;
  }
}

const inUse = (old: string, { folder, cure }: FolderInUse): string =>
  `${old} is not deleted: ${isInside(folder, old) ? 'it' : `${folder}, which is in it or is reached through it,`} is still in use. ${cure}`;

async function usedOnDisk(old: string, used: readonly FolderInUse[]): Promise<FolderInUse | undefined> {
  const oldReal = await realpath(old);
  const ways = await Promise.all(used.map(({ folder }) => wayOnDisk(folder)));

  return used.find((_, at) => ways[at]?.some((place) => isInside(oldReal, place)) === true);
}

/** Where the folder really is, and where every link stands that leads there. `realpath` comes first: it refuses a circle of links. */
const wayOnDisk = async (folder: string): Promise<readonly string[]> => [await realpath(folder), ...await linksFrom('', stepsOf(resolve(folder)))];

/** The parts of a path as it is written, the root first when it has one. A `..` stays: after a link it leads out of the folder that the link points to. */
const stepsOf = (path: string): readonly string[] => {
  const { root } = parse(path);

  return [root, ...path.slice(root.length).split(sep === '/' ? '/' : /[\\/]/u)].filter((part) => part !== '' && part !== '.');
};

async function linksFrom(at: string, [part, ...rest]: readonly string[]): Promise<readonly string[]> {
  if (part === undefined) {
    return [];
  }
  if (part === '..') {
    return linksFrom(dirname(at), rest); // `at` holds no link: each was replaced by where it points.
  }
  const here = join(at, part);
  if (!(await lstat(here)).isSymbolicLink()) {
    return linksFrom(here, rest);
  }
  const [above, target] = [await realpath(at), await readlink(here)];

  return [join(above, part), ...await linksFrom(startOf(target, above), [...stepsOf(target), ...rest])];
}

const startOf = (target: string, above: string): string => (isAbsolute(target) ? '' : above);

/** Why the old folder must stay because another side keeps its data in a folder of it, or empty: the move takes the data of one side only. */
export async function otherSideRefusal(old: string): Promise<string> {
  const names = await readdir(old);
  const held = await Promise.all(names.map((name) => stat(join(old, name, DATABASE_FILE)).then(() => true, () => false)));
  const sides = names.filter((_, at) => held[at] === true);

  return sides.length === 0
    ? ''
    : `${old} is not deleted: it also holds the data of another side (${sides.join(', ')}), which was not copied. Move that data from its own side first, or delete only the other files yourself.`;
}

/** Whether nothing stands at the path while the folder above it can be read. A drive that cannot be reached, and a link whose target is away, are no such answer. */
export const isGone = async (old: string): Promise<boolean> => await lstat(old).then(() => false, notThere) && await stat(dirname(old)).then((above) => above.isDirectory(), () => false);

const notThere = (error: unknown): boolean => (error as { readonly code?: unknown }).code === 'ENOENT';

/** What the move's last notice offers as **Back up to the old drive**: this folder as the backup folder, or — when the home would sit inside the old data — a pick beside it. */
export type BackupOffer =
  | { readonly kind: 'folder'; readonly folder: string }
  | { readonly kind: 'pick'; readonly start: string };

/**
 * D17 step 3 and 5: the old ROOT becomes the backup folder when the old data lives in a side beside where the home goes; an old folder with no side (or the default location, which has no named root) would
 * put the home inside the folder to delete, so the person picks a folder beside the old one, the picker starting in its parent.
 */
export function backupOfferAfterMove(oldRoot: string, oldDirectory: string, within: (outer: string, inner: string) => boolean): BackupOffer {
  return oldRoot !== '' && !backupHomeInside(oldDirectory, oldRoot, within)
    ? { kind: 'folder', folder: oldRoot }
    : { kind: 'pick', start: dirname(oldDirectory) };
}

/** The offer a command argument carries, validated at the boundary: anything that is not exactly one of the two shapes is no offer (the palette passes none). */
export function backupOfferOf(argument: unknown): BackupOffer | undefined {
  if (typeof argument !== 'object' || argument === null) {
    return undefined;
  }
  const one = argument as Readonly<Record<string, unknown>>;

  return folderOffer(one) ?? pickOffer(one);
}

function folderOffer(one: Readonly<Record<string, unknown>>): BackupOffer | undefined {
  const folder = one['folder'];

  return one['kind'] === 'folder' && typeof folder === 'string' && folder.trim() !== '' ? { kind: 'folder', folder } : undefined;
}

function pickOffer(one: Readonly<Record<string, unknown>>): BackupOffer | undefined {
  const start = one['start'];

  return one['kind'] === 'pick' && typeof start === 'string' ? { kind: 'pick', start } : undefined;
}
