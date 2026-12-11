/**
 * The key a consultant's health files are filed under (D13 of todo/PLAN_cons_asks_several_consultants.md): the caller kind for a caller's
 * FIRST consultant — today's files, unchanged — and `also-<kind>-<name>` for each further one, beside the `model-<row id>` of a catalog row's
 * own check.
 *
 * <p>The server builds the same key in `ConsultHealthKeys`; the two are held level by the seam leg that runs the real binary and reads
 * what it names (`scripts/seam-consultant-many.mjs`), not by copying. A module of its own so the file reader, the state and the move can
 * all name a consultant the same way without one importing another.</p>
 */

/** What every further consultant's key starts with — and what the server's beat looks for. */
export const FURTHER_PREFIX = 'also-';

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
  return position === 0 ? kind : `${FURTHER_PREFIX}${kind}-${safe(name)}`;
}

/**
 * The key each row of a survey is filed under, in order: a caller's first row by the kind, a further one by `also-<kind>-<name>`. The
 * server writes a caller's first row before its further ones (a page older than the member finds the first by the kind), so the first
 * row met for a kind is its first consultant — and a report from before the `consultant` member has no further rows at all.
 */
export function rowKeys(rows: readonly { readonly callerKind: string; readonly consultant: string }[]): readonly string[] {
  const met = new Set<string>();

  return rows.map((row) => {
    const first = !met.has(row.callerKind);
    met.add(row.callerKind);

    return first ? row.callerKind : healthKey(row.callerKind, 1, row.consultant);
  });
}
