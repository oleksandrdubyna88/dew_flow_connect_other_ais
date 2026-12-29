import '../../scripts/inRunFolder.cjs';
import * as fs from 'node:fs';
import * as path from 'node:path';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import * as mount from '../../../.agents/conventions/tools/lib/owned.mjs';
import * as ownedModule from '../../scripts/owned.mjs';
import * as runner from '../../scripts/run-tests.mjs';

const { startOfRunSweep } = runner;

/**
 * The extension runner's start-of-run sweep (E5 S2-B, `todo/PLAN_test_leftovers_E5_S2_spec.md` B.4 N-S1..N-S9, L5): the MOUNTED reference with this
 * repository's token bound LAST, behind the ONE switch `shared/leftovers-sweep.json`, over the REAL temp root, before the runner makes anything.
 *
 * The private roots here are owned folders of the wrap (`ownedDir`, claimed first), inside the run folder (this file is outside `src_mcp/tests/Leftovers`).
 * A dead owner is a pid the injected probe calls `dead`: never the real probe on an exited child's pid (Windows hands exited pids to the next process),
 * except N-S9, which exists to run the real wrapper and the real reference on a real Windows runner.
 */

const here = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.join(here, '..', '..', '..');
const minute = 60_000;
const DEAD_PID = 4_000_000;
const owner = mount.thisOwner();
const ownerToken = mount.thisOwnerToken();
const otherOwner = ownerToken === 'u1001' ? 'u1002' : 'u1001';
const probe = (pid) => (pid === DEAD_PID ? { state: 'dead' } : mount.processProbe(pid));

function privateRoot(t) {
  const { owned } = ownedModule;
  const root = owned.ownedDir(t, 'leftovers-sweep');
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  return root;
}

/** A folder with a sentinel, its claim beside it, both 11 minutes old. `claim` undefined: no claim file. */
function plant(root, name, claim, { old = true } = {}) {
  const dir = path.join(root, name);
  fs.mkdirSync(dir);
  fs.writeFileSync(path.join(dir, 'sentinel.txt'), `still ${name}`);
  if (claim !== undefined) fs.writeFileSync(`${dir}.owner`, claim);
  if (old) {
    const then = new Date(Date.now() - 11 * minute);
    fs.utimesSync(dir, then, then);
    if (claim !== undefined) fs.utimesSync(`${dir}.owner`, then, then);
  }
  return dir;
}

const claimOf = (pid) => `${mount.formatOwner({ ...owner, pid })}\n`;

// The legacy run folder the sweep must LIST and never remove: the name from before the owner segment is this test's meaning, so it is one plain literal.
// testsToDelete-exempt: legacy-name — the sweep lists legacy run folders, so this fixture must be the legacy name itself
const LEGACY_RUN = 'testsToDelete-coai-run-1a2b3c';

/** What N-S2 plants: a dead owner's folder, a live one, another owner's, a legacy one, a chat that is nobody's business. */
function plantTheFive(root) {
  return {
    dead: plant(root, `testsToDelete-${ownerToken}-coai-run-abc123`, claimOf(DEAD_PID)),
    live: plant(root, `testsToDelete-${ownerToken}-coai-run-live123`, claimOf(process.pid)),
    foreign: plant(root, `testsToDelete-${otherOwner}-coai-x-abc123`, undefined),
    legacy: plant(root, LEGACY_RUN, `devbox@linux:${DEAD_PID}:17`),
    chat: plant(root, 'coai-chat-live', undefined),
  };
}

const quarantinesIn = (root) => fs.readdirSync(root).filter((name) => /quarantine/i.test(name));

test('N-S2 the reference collects a gone owner\'s coai folder, keeps a live one, lists a foreign one and a legacy one, and never looks at coai-*', async (t) => {
  const root = privateRoot(t);
  const planted = plantTheFive(root);
  const lines = [];

  const result = await startOfRunSweep({
    owned: ownedModule, log: (line) => lines.push(line), root, repo: repoRoot, mode: 'collect', sweepOptions: { probe, mine: () => true, now: Date.now() },
  });

  assert.ok(fs.existsSync(planted.live), 'a live owner keeps its folder');
  assert.ok(fs.existsSync(path.join(planted.live, 'sentinel.txt')));
  assert.ok(fs.existsSync(planted.foreign), 'another owner\'s folder is listed and kept');
  assert.ok(fs.existsSync(planted.legacy), 'a legacy name is listed and never collected');
  assert.equal(fs.readFileSync(path.join(planted.chat, 'sentinel.txt'), 'utf8'), 'still coai-chat-live', 'coai-chat-live keeps its bytes');
  const everything = [...result.removed, ...result.preserved.map((p) => p.path), ...result.listed, ...result.errors];
  assert.ok(!everything.some((line) => line.includes('coai-chat-live')), 'coai-chat-live is in no list');
  assert.ok(result.listed.some((line) => line.startsWith(`foreign: folder ${path.basename(planted.foreign)} — owner ${otherOwner}`)), `foreign line in ${JSON.stringify(result.listed)}`);
  assert.ok(result.listed.some((line) => line.startsWith(`legacy: folder ${LEGACY_RUN} — remove with: `)), `legacy line in ${JSON.stringify(result.listed)}`);
  assert.ok(lines.some((line) => line.startsWith(`run-tests: legacy: folder ${LEGACY_RUN}`)), 'and the runner says it');
  if (process.platform === 'win32') {
    assert.deepEqual(result.removed, [], 'on Windows the reference lists and changes nothing (F16)');
    assert.ok(result.listed.some((line) => line.startsWith('unverified: ')), 'it lists the dead one instead');
    assert.ok(fs.existsSync(planted.dead));
  } else {
    assert.deepEqual(result.removed, [planted.dead], 'the gone owner\'s folder is the one removal');
    assert.ok(!fs.existsSync(planted.dead) && !fs.existsSync(`${planted.dead}.owner`), 'folder and claim are gone');
    assert.ok(result.preserved.some((p) => p.path === planted.live && p.reason === 'live'), `live in ${JSON.stringify(result.preserved)}`);
    assert.deepEqual(quarantinesIn(root), [], 'no quarantine entry is left behind');
  }
});
