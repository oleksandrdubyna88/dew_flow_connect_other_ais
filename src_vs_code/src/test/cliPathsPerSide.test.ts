import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { pathForThisSide, type ExecutableBySide, type ExecutableSide, type PathFamily } from '../pathFamily';
import { DEFAULT_VENDORS, vendorsFrom, type Vendor } from '../vendors';
import { rowOnTheWire } from '../vendorsWire';

/**
 * A reviewer row stores a CLI path PER SIDE (research/PLAN_paths_per_side.md E3.1, design (b) O2 and (c) rule 1): VS Code
 * shares `coai.vendors` between a Windows window and a WSL window, and one `executablePath` cannot hold both a
 * `C:\…\codex.cmd` and a `/usr/local/bin/codex`. `executablePathBySide: { windows?, posix?, mirrored? }` is additive
 * on the row — an older extension ignores it, coai-mcp never sees it — and a PRESENT per-side value wins over the
 * legacy one, an empty one included (it is the PATH lookup, never a fall-through to the legacy value).
 */

const WIN = 'C:\\tools\\codex.cmd';
const POSIX = '/opt/codex/bin/codex';

/** A stored row read through the real reader, so what the tests hold is what a save writes back. */
function row(executablePath: string, executablePathBySide?: ExecutableBySide): Vendor {
  const stored: Record<string, unknown> = { ...DEFAULT_VENDORS[0]!, id: 'codex', runtime: 'codex', enabled: true, executablePath, executablePathBySide };

  return vendorsFrom([stored])[0]!;
}

/** The side the row is judged on; the disk answers absent for every path, so a legacy value of the other OS is skipped. */
function side(family: PathFamily): ExecutableSide {
  return { family, systemDrive: 'C:', fileAt: () => 'absent' };
}

/** The `executablePath` this side's writer puts into COAI_VENDORS for the row. */
function wired(vendor: Vendor, family: PathFamily): unknown {
  return rowOnTheWire(vendor, '', () => undefined, [], side(family))['executablePath'];
}

test('a row whose per-side value for THIS side is present sends that value — not the legacy value of the other side it skipped today', () => {
  const both = row(WIN, { posix: POSIX });

  assert.equal(wired(both, 'posix'), POSIX, 'the WSL side runs its own per-side value');
  assert.equal(wired(both, 'windows'), WIN, 'the Windows side, with no per-side value of its own, still runs the legacy one');
  assert.deepEqual(pathForThisSide(both, side('posix')), { path: POSIX, otherSide: '' }, 'nothing was skipped: the per-side value is this side\'s');
});

test('a present but EMPTY per-side value is the PATH lookup — it never resurrects the legacy value', () => {
  // The cadence consultation for epics 4-6 (finding a): an emptied field that fell through to a legacy `//server/share/codex`
  // — spelled for neither OS — would have run that share on both sides.
  const cleared = row('//server/share/codex', { windows: '', posix: POSIX });

  assert.equal(wired(cleared, 'windows'), '', 'cleared on Windows: PATH');
  assert.equal(wired(cleared, 'posix'), POSIX);
  assert.deepEqual(pathForThisSide(cleared, side('windows')), { path: '', otherSide: '' }, 'nothing was skipped either: the field is empty on purpose');
});
