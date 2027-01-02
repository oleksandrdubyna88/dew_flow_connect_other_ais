import { access } from 'node:fs/promises';
import { join } from 'node:path';
import { asText } from './asText';
import { alsoWatchDataDirectories } from './alsoWatch';
import { chosenRoot, coaiDataDir, type DataLocation, dataSideName, whereData } from './dataDir';
import { usableDirs, type WatchedDir, watchedDirs } from './escalationDirs';

/**
 * Where this window keeps its data — and never an exception, whatever the environment says.
 *
 * <p>`coaiDataDir()` THROWS on an unusable `COAI_DATA_SIDE`, which is right for every other caller:
 * the server refuses to start on it, and a token written to a guessed path would be worse than
 * none. It is wrong for the panel. That value is exactly when a person opens this section to find
 * out what is wrong, and an exception here would empty the whole panel and take the sentence that
 * explains it with them.</p>
 *
 * <p>`whereData` already returns the refusal as a state rather than throwing. This wrapper exists
 * for the other half of the same finding (codex, plan round): anything ELSE the environment or the
 * filesystem can throw — a permission error on the existence check, a path the platform rejects —
 * must also reach the page as a sentence instead of a blank section.</p>
 */
export async function whereThisWindowKeepsItsData(): Promise<DataLocation> {
  try {
    // The two paths are probed BEFORE the pure rule runs, off the event loop. The primary use case
    // for a chosen directory is a NAS, and a synchronous existsSync against a disconnected SMB share
    // blocks the extension host for as long as the share takes to time out — every panel
    // interaction hung, with nothing on screen to say why. Raised on the code round by codex and
    // gemini. A probe that throws is a probe that answered "not there", which is the honest reading
    // of a permission error on a path we are only describing.
    const present = await presentOf(probePaths());

    // WITH the other installations' directories. `whereData` is pure and cannot read a setting, and
    // the panel is the one surface where a mistyped path can be seen at all — a directory that cannot
    // be read contributes no questions and throws nothing, which is the silence this feature exists
    // to end, and would be the silence again one level up.
    const resolved = whereData((path) => present.has(path));

    return {
      ...resolved,
      alsoWatched: await probeWatched(resolved.directory.length > 0 ? resolved.directory : coaiDataDir()),
    };
  } catch (error) {
    return {
      directory: '',
      side: dataSideName(),
      ignoredSide: '',
      refusal: `This window could not work out where its data lives: ${asText(error)}`,
      notes: [],
      alsoWatched: [],
      env: {},
      // Nothing resolved, so no layer answered. Naming one here would be this surface guessing about
      // the very question it has just failed to answer.
      source: 'default',
    };
  }
}

/** Those of the paths that are there, asked one after another: on a share that is down each question holds a file thread of its own. */
async function presentOf(paths: readonly string[]): Promise<ReadonlySet<string>> {
  const present = new Set<string>();
  for (const path of paths) {
    if (await reachable(path)) {
      present.add(path);
    }
  }

  return present;
}

/** The two paths the notes ask about — the shared root's database, and this side's directory. */
function probePaths(): readonly string[] {
  // The chosen ROOT, from whichever layer named it — never the variable, which stopped being the
  // whole answer when a directory could be chosen in a setting.
  const root = chosenRoot();
  if (root.length === 0) {
    return [];
  }

  // The ROOT itself too (E5.7): `whereData` keeps its quiet "not there yet" note for a side folder inside an existing
  // root alone — a missing named root is the watch's bright mark, not a note.
  return [root, join(root, 'coai.db'), coaiDataDir()];
}

/**
 * The watched directories, each PROBED, so the panel says what is really being read.
 *
 * <p>`watchedDirs` refuses what cannot work on this host — a POSIX path named from a Windows window.
 * A path that is merely absent, unmounted or permission-refused passes that and then contributes no
 * questions and throws nothing, which is indistinguishable from an installation that has asked
 * nothing. That is the exact silence `coai.alsoWatchDataDirectories` exists to end, so leaving it off
 * this surface would be the same bug one level up. (codex and gemini, the code round.)</p>
 *
 * <p>Probed off the event loop, for the reason every other probe in this file is: the use case is a
 * NAS, and a synchronous check against a disconnected share hangs the extension host. The window's
 * OWN directory is not probed here — `whereData` has already answered for it.</p>
 */
async function probeWatched(own: string): Promise<readonly WatchedDir[]> {
  const asked = watchedDirs(own, alsoWatchDataDirectories(), process.platform);

  return Promise.all(asked.map(async (dir, at) => (
    // Never the window's own, never a refused one, never the other side's (no path at all): nothing to probe there.
    at === 0 || dir.path.length === 0 || await reachable(dir.path)
      ? dir
      : {
        ...dir,
        refusal: 'this window cannot read that folder — check the path, and that the machine or share holding it is up',
      })));
}

/** The other installations' data directories this window was told about, usable from this host — the window's own is left out. */
export function otherDirectories(own: string): readonly string[] {
  return usableDirs(watchedDirs(own, alsoWatchDataDirectories(), process.platform)).slice(1);
}

/** Whether a path is there, without ever throwing and without blocking the host. */
export async function reachable(path: string): Promise<boolean> {
  try {
    await access(path);
    return true;
  } catch {
    return false;
  }
}
