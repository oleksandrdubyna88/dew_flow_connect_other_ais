import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { resolve } from 'node:path';
import {
  NOTHING_CHOSEN,
  chooseStorage,
  useStorageSettings,
} from '../dataDir';
import { serverRun } from '../roundsDbRead';

/**
 * The directory a person CHOSE, as opposed to one they exported into a shell.
 *
 * <p><b>Why there are layers at all.</b> `COAI_DATA_DIR` reaches the MCP server through the client
 * entry that spawns it; it does not reach a VS Code window, which has no such variable. So a choice
 * made in the panel has to be persisted where the extension host can read it — and the day it is,
 * there are two places an answer can come from and a person is entitled to know which one answered.
 * A panel reading `%LOCALAPPDATA%` while the server writes to a NAS is the exact state the storage
 * section exists to diagnose; this is the machinery that stops it being the NORMAL state for
 * everybody who uses the feature.</p>
 *
 * <p><b>The pair travels together.</b> A side partitions a directory, so the layer that names the
 * DIRECTORY names the side as well. Taking a directory from one layer and a side from another would
 * compose a path nobody configured — and the failure is silent, because the path exists and is
 * simply empty.</p>
 */

const ROOT = resolve('/srv/coai');
const NAS = resolve('/mnt/nas/coai');

const NOTHING = NOTHING_CHOSEN;

// ---------- the order the layers are asked in ----------

test('the environment beats a directory this side chose', () => {
  // A window launched from a shell that exports the variable should agree with a server launched
  // from that same shell — and it mirrors the server's own rule, where a variable beats the file.
  const chosen = chooseStorage({ directory: ROOT, side: 'windows' }, { directory: NAS, side: 'wsl' }, NOTHING);

  assert.equal(chosen.directory, ROOT);
  assert.equal(chosen.side, 'windows');
  assert.equal(chosen.source, 'environment');
});

// ---------- a shared directory of the other OS (research/PLAN_paths_per_side.md E1.4) ----------

test('a SHARED directory spelled for the other OS is not resolved here — this side falls to the default', () => {
  // VS Code shares the setting between a WSL and a Windows window: `Z:\coai` written from Windows, read in WSL, was
  // resolved against the extension host's working directory — a folder nobody chose, created on first write.
  const inWsl = chooseStorage(NOTHING, NOTHING, { directory: 'Z:\\coai', side: 'wsl' }, 'posix');
  const onWindows = chooseStorage(NOTHING, NOTHING, { directory: '/mnt/z/coai', side: '' }, 'windows');

  assert.deepEqual([inWsl.source, inWsl.directory, inWsl.skippedShared], ['default', '', 'Z:\\coai']);
  assert.equal(inWsl.ignoredSide, 'wsl', 'the side it named is still reported as doing nothing');
  assert.deepEqual([onWindows.source, onWindows.directory, onWindows.skippedShared], ['default', '', '/mnt/z/coai']);
});

// ---------- and it reaches the process that reads the database ----------

test('a spawned read of the database is given the directory this window resolved', async () => {
  // The other half of the same defect, and the one nothing else would catch: the rounds list is
  // drawn by SPAWNING the server binary, which resolves its own directory from its own environment.
  // A child that inherits this window's environment — which has no COAI_DATA_DIR, because the choice
  // is a setting — asks the default directory about a history on a NAS and is told there is none.
  //
  // `process.execPath` stands in for the binary: node is certainly present, since it is running this.
  useStorageSettings({ directory: NAS, side: 'windows' }, NOTHING);
  const saved = { dir: process.env['COAI_DATA_DIR'], side: process.env['COAI_DATA_SIDE'] };
  delete process.env['COAI_DATA_DIR'];
  delete process.env['COAI_DATA_SIDE'];

  try {
    const answer = await serverRun(process.execPath)(
      ['-e', 'process.stdout.write(`${process.env.COAI_DATA_DIR}|${process.env.COAI_DATA_SIDE}`)'],
      10_000);

    assert.equal(answer.code, 0);
    assert.equal(answer.output, `${NAS}|windows`);
  } finally {
    useStorageSettings(NOTHING, NOTHING);
    if (saved.dir !== undefined) { process.env['COAI_DATA_DIR'] = saved.dir; }
    if (saved.side !== undefined) { process.env['COAI_DATA_SIDE'] = saved.side; }
  }
});
