import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { type ExecutableSide, type FilePresence, type PathFamily } from '../pathFamily';
import { DEFAULT_VENDORS, vendorsFrom, type Vendor } from '../vendors';
import { rowOnTheWire } from '../vendorsWire';

/**
 * Compatibility of the per-side CLI path with extensions that do not know it (research/PLAN_paths_per_side.md E3.5).
 *
 * <p>VS Code shares `coai.vendors` between a Windows window and a WSL window, and a WSL remote installs its OWN copy of
 * the extension, which can lag a version. So one row is read and written by two extension versions at once. These tests
 * run in CI on this build alone; `scripts/live-paths-per-side-compat.mjs` runs the same three questions against the
 * RELEASED extension and the released coai-mcp.</p>
 *
 * <ol>
 *   <li>A row an older extension wrote (the legacy `executablePath` only) resolves exactly as before — every shared
 *       executable vector, as a stored row, on the wire — and is written back without a per-side member.</li>
 *   <li>Mixed versions, the limitation named by the cadence consultation for epics 4-6 (finding b): an older reader
 *       sends the ONE legacy value, which is what the side that saved last mirrored.</li>
 *   <li>An older extension's save rewrites the list through its own reader, which drops the field it does not know: a
 *       newer reader then resolves that save, for the family it is spelled for.</li>
 * </ol>
 */

const W = 'C:\\tools\\codex.cmd';
const P = '/opt/codex/bin/codex';
const P2 = '/usr/local/bin/codex';

/** A stored row read back the way the extension reads `coai.vendors` — a JSON round trip, then the real reader. */
function stored(row: Readonly<Record<string, unknown>>): Vendor {
  return vendorsFrom(JSON.parse(JSON.stringify([{ ...DEFAULT_VENDORS[0]!, id: 'codex', runtime: 'codex', enabled: true, ...row }])) as unknown)[0]!;
}

/** A side of `family`, its disk answering `presence` for every path it is asked about. */
function sideOf(family: PathFamily, presence: FilePresence = 'absent', systemDrive = 'C:'): ExecutableSide {
  return { family, systemDrive, fileAt: () => presence };
}

/** The CLI path one row carries in `COAI_VENDORS`, as a side of `side` writes the file. */
function wired(row: Vendor, side: ExecutableSide): unknown {
  return rowOnTheWire(row, '', () => undefined, [], side)['executablePath'];
}

test('mixed versions: an older save that leaves the per-side member as it was (a hand edit, a writer that keeps unknown fields) is detected through mirrored', () => {
  const after = stored({ executablePath: P2, executablePathBySide: { windows: W, posix: P, mirrored: W } });

  assert.equal(wired(after, sideOf('posix')), P2, 'legacy ≠ mirrored: the older save wins for the family it is spelled for');
  assert.equal(wired(after, sideOf('windows')), W, 'and the Windows reader keeps its own value');
});
