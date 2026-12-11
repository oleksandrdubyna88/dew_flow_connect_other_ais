import { promises as fsp } from 'node:fs';
import { healthPaths } from './consultantHealthRead';

/**
 * The health files that follow a caller's FIRST consultant when it changes (D14 of todo/PLAN_cons_asks_several_consultants.md, as the
 * plan gate of 2026-12-10 added it).
 *
 * <p>The server keeps one set of health files per consultant: `<kind>.*` for a caller's first consultant — today's files, unchanged —
 * and `also-<kind>-<name>.*` for each further one (D13). When the first changes (removed, replaced or promoted), `<kind>.*` would
 * go on describing the one that is no longer first. So the same write that changes the setting moves the promoted consultant's files
 * into `<kind>.*` and deletes the removed one's, and the page never shows one consultant's health under another's name.</p>
 *
 * <p>Pure planning ({@link planHealthMoves}), then a small applying step ({@link applyHealthPlan}) over a folder. The files are the
 * server's: nothing here is written, only renamed or removed, and a file that is not there is not an error — a consultant never
 * asked has none.</p>
 */

/** What a caller's health files do in one write: the ones to delete first, then the ones to move into their new key. */
export interface HealthPlan {
  readonly deletes: readonly string[];
  readonly moves: readonly { readonly from: string; readonly to: string }[];
}

/**
 * The characters a file name cannot hold on either family of OS — the server's `FileName.Safe` swaps its own platform's for `_`.
 * The extension swaps the Windows set (and every control character), a superset of Linux's: a name with a colon in it would be kept
 * by a Linux server and swapped here, which is the one place the two can differ — a row id is a short lower-case word in practice.
 */
const UNSAFE = '<>:"/\\|?*';

/** A name as a file name holds it. */
function safe(name: string): string {
  return Array.from(name, (one) => (one.charCodeAt(0) < 32 || UNSAFE.includes(one) ? '_' : one)).join('');
}

/** The key a consultant's health files are filed under: the caller kind for the first, `also-<kind>-<name>` for each further one. */
export function healthKey(kind: string, position: number, name: string): string {
  return position === 0 ? kind : `also-${kind}-${safe(name)}`;
}

/**
 * What to do with the health files when a caller's consultants go from `before` to `after` (names, in order).
 *
 * <p>A consultant keeps its files when its key does not change. One that leaves the list loses them (they describe a consultant
 * that is no longer asked), and one whose key changes — an `also` promoted to first, or the first demoted — takes them to the new
 * key. Deletes come first so a move never lands on a file that is about to be deleted, and moves are ordered so none overwrites
 * another's source: a promoted consultant's files go to `<kind>` only after the old first's are gone, and a demoted first
 * moves out of `<kind>` before the promoted one moves in.</p>
 */
export function planHealthMoves(kind: string, before: readonly string[], after: readonly string[]): HealthPlan {
  const keyIn = (names: readonly string[], name: string): string | undefined => {
    const at = names.findIndex((one) => one.toLowerCase() === name.toLowerCase());

    return at < 0 ? undefined : healthKey(kind, at, names[at]!);
  };
  const deletes = before.flatMap((name) => (keyIn(after, name) === undefined ? [healthKey(kind, before.indexOf(name), name)] : []));
  const moves = before.flatMap((name) => {
    const from = keyIn(before, name)!;
    const to = keyIn(after, name);

    // A key that differs only by case is the same file on a case-insensitive disk: renaming it onto itself would delete it.
    return to === undefined || to.toLowerCase() === from.toLowerCase() ? [] : [{ from, to }];
  });
  // A move OUT of `<kind>` (a demoted first) goes before the move INTO it, so the target is free.
  const ordered = [...moves.filter((one) => one.from === kind), ...moves.filter((one) => one.from !== kind)];

  return { deletes: [...new Set(deletes)], moves: ordered };
}

/** Whether a plan changes anything. */
export function isEmpty(plan: HealthPlan): boolean {
  return plan.deletes.length === 0 && plan.moves.length === 0;
}

/** Tries one step of a plan: a file that is not there is passed over, any other failure is kept as the sentence to say. */
type Attempt = (what: string, run: () => Promise<void>) => Promise<void>;

function attemptInto(problems: string[]): Attempt {
  return async (what, run) => {
    try {
      await run();
    } catch (error: unknown) {
      if ((error as NodeJS.ErrnoException).code !== 'ENOENT') {
        problems.push(`${what}: ${error instanceof Error ? error.message : String(error)}`);
      }
    }
  };
}

async function removeFiles(files: readonly string[], attempt: Attempt): Promise<void> {
  for (const file of files) {
    await attempt(`removing ${file}`, () => fsp.rm(file, { force: true }));
  }
}

async function moveFiles(sources: readonly string[], targets: readonly string[], attempt: Attempt): Promise<void> {
  for (const [at, source] of sources.entries()) {
    // What the key held before is about whoever had the key, not about the one arriving — gone first, then the move.
    await attempt(`clearing ${targets[at]!}`, () => fsp.rm(targets[at]!, { force: true }));
    await attempt(`moving ${source}`, () => fsp.rename(source, targets[at]!));
  }
}

/**
 * Apply a plan to one side's data folder: its `consultations/health/<key>.{answer,failure,check}.json`. A file that is not there is
 * passed over; any other failure is returned as the sentence to say, and the rest of the plan still runs — a health file is a
 * fact about the past, and one stuck file must not hold back the setting the person just saved.
 */
export async function applyHealthPlan(dataDir: string, plan: HealthPlan): Promise<readonly string[]> {
  const paths = healthPaths(dataDir);
  const of = (key: string): readonly string[] => [paths.answer(key), paths.failure(key), paths.check(key)];
  const problems: string[] = [];
  const attempt = attemptInto(problems);
  for (const key of plan.deletes) {
    await removeFiles(of(key), attempt);
  }
  for (const { from, to } of plan.moves) {
    await moveFiles(of(from), of(to), attempt);
  }

  return problems;
}
