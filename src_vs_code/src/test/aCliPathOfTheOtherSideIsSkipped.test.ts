import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { statSync as statSyncForProbe } from 'node:fs';
import { fileAt, useFileProbe } from '../pathFamily';

import { type FilePresence } from '../pathFamily';
import { DEFAULT_VENDORS, vendorsFrom, type Vendor } from '../vendors';
import { rowOnTheWire } from '../vendorsWire';

// The host's disk, as activation installs it (paths per side, E1.2) — the rule asks it about other-OS spellings.
useFileProbe(fileAt(statSyncForProbe));

/**
 * A CLI path spelled for the OTHER operating system is skipped — the runtime's CLI is looked up on PATH — never launched
 * and never sent to the server (research/PLAN_paths_per_side.md E1.2). VS Code's settings are shared by a WSL window and a
 * Windows window, so a reviewer row's `C:\…\codex.cmd` reaches the WSL side, whose server probed it as a file, found
 * nothing, and the card said "cannot review" for a row that is right on the side that wrote it.
 */

const row = (executablePath: string, extra: Record<string, unknown> = {}): Vendor =>
  vendorsFrom([{ ...DEFAULT_VENDORS[0]!, id: 'codex', runtime: 'codex', enabled: true, executablePath, ...extra }])[0]!;

/** The wire as a side with this family writes it, the disk answering `presence` for every path it is asked about. */
const wired = (vendor: Vendor, family: 'windows' | 'posix', presence: FilePresence = 'absent'): unknown =>
  rowOnTheWire(vendor, '', () => undefined, [], { family, systemDrive: 'C:', fileAt: () => presence })['executablePath'];

test('a Windows-side writer given a POSIX CLI path sends the server nothing — the PATH lookup — and keeps its own paths', () => {
  assert.equal(wired(row('/usr/local/bin/codex'), 'windows'), '', 'the WSL CLI is the other side\'s on Windows');
  assert.equal(wired(row('C:\\Users\\jinx\\AppData\\Roaming\\npm\\codex.cmd'), 'posix'), '', 'the Windows shim is the other side\'s in WSL');
  assert.equal(wired(row('/usr/local/bin/codex'), 'posix'), '/usr/local/bin/codex', 'kept on the side it was written for');
  assert.equal(wired(row('C:\\tools\\codex.exe'), 'windows'), 'C:\\tools\\codex.exe');
  assert.equal(wired(row(''), 'windows'), '', 'nothing set stays the PATH lookup');
});
