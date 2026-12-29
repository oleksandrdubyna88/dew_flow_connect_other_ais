import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { savedCliPath } from '../cliPathSave';
import { pathForThisSide, type ExecutableBySide, type ExecutableSide, type FilePresence, type PathFamily } from '../pathFamily';
import { DEFAULT_VENDORS, vendorsFrom, type Vendor } from '../vendors';

/**
 * Save → resolve (research/PLAN_paths_per_side.md E3.2, design (c) as amended by the cadence consultation for epics 4-6).
 *
 * <p>ONE write rule in every mode: every save of a CLI-path field writes `executablePathBySide[<its family>]`; a save of
 * THIS side's field also mirrors the value into the legacy `executablePath` (what every older extension reads) and
 * records it as `mirrored`, so a later save by an extension that does not know the per-side field is DETECTED (legacy ≠
 * mirrored) and wins for the family it is spelled for. What a side resolves is what was last saved for it, whatever the
 * mode (one field or two) was at either moment.</p>
 *
 * <p>Every row goes through the real reader and a JSON round trip, as `coai.vendors` does between a save and a read.</p>
 */

const W = 'C:\\tools\\codex.cmd';
const W2 = 'D:\\other\\codex.exe';
const P = '/opt/codex/bin/codex';
const P2 = '/usr/local/bin/codex';
const SHARE = '//server/share/codex';

/** A stored row read back the way the extension reads `coai.vendors`. */
function row(executablePath: string, executablePathBySide?: ExecutableBySide): Vendor {
  const stored = { ...DEFAULT_VENDORS[0]!, id: 'codex', runtime: 'codex', enabled: true, executablePath, ...(executablePathBySide === undefined ? {} : { executablePathBySide }) };

  return vendorsFrom(JSON.parse(JSON.stringify([stored])) as unknown)[0]!;
}

/** A save of one field, by a window on `here`, then the row read back. */
function saved(before: Vendor, value: string, field: PathFamily, here: PathFamily): Vendor {
  return vendorsFrom(JSON.parse(JSON.stringify([{ ...before, ...savedCliPath(before, value, field, here) }])) as unknown)[0]!;
}

/** What a side of this family runs for the row — the disk answering `disk` (by default "absent" to every other-OS spelling). */
function resolved(stored: Vendor, family: PathFamily, disk: (path: string) => FilePresence = () => 'absent'): string {
  const side: ExecutableSide = { family, systemDrive: 'C:', fileAt: disk };

  return pathForThisSide(stored, side).path;
}

/** Stored states a row can be in: legacy only (four spellings), a newer save, an older save after one. */
const STATES: readonly Vendor[] = [
  row(''), row(W), row(P), row(SHARE), row('codex'),
  row(W, { windows: W, mirrored: W }), row(P, { posix: P, mirrored: P }), row(W, { windows: W, posix: P, mirrored: W }),
  row(P2, { windows: W, posix: P, mirrored: W }), row(W2, { windows: W, posix: P, mirrored: W }), row(SHARE, { windows: '', posix: P, mirrored: '' }),
  row(SHARE, { posix: '' }),
];

/** The three answers a disk can give about every other-OS spelling it is asked about (`FilePresence`). */
const DISKS: readonly FilePresence[] = ['absent', 'here', 'unknown'];

test('every save leaves every OTHER family resolving exactly what it did — the only thing a save changes is its own field', () => {
  for (const presence of DISKS) {
    const disk = (): FilePresence => presence;
    for (const before of STATES) {
      for (const [field, here, value] of [['windows', 'windows', W2], ['posix', 'windows', P2], ['posix', 'posix', P2], ['windows', 'posix', W2], ['windows', 'windows', '']] as const) {
        const after = saved(before, value, field, here);
        const other: PathFamily = field === 'windows' ? 'posix' : 'windows';
        const label = `${JSON.stringify(before)} saved ${field}=${value} from ${here}, the disk saying ${presence}`;

        assert.equal(resolved(after, field, disk), value, `${label}: the field saved`);
        assert.equal(resolved(after, other, disk), resolved(before, other, disk), `${label}: the other family moved`);
        assert.equal(after.executablePathBySide?.mirrored, after.executablePath, `${label}: mirrored records the legacy value`);
      }
    }
  }
});
