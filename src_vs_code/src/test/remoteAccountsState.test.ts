import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import {
  STATE_KEY, armFor, isStopped, runRound, stateMerge, stopTheRound,
} from '../remoteAccountsRound';
import type { RoundSeams } from '../remoteAccountsRound';
import { Backing, FakeDisk, windowOver } from './hostsFakes';
import type { Window } from './hostsFakes';
import { OFF, accounts, world } from './roundFakes';

/**
 * The Stop and the state row (E1.S3, A3-T23) and what a round leaves in the store (A3-T24): two or more windows of one profile over ONE
 * backing `globalState` in `'whole-state'` mode and ONE fake disk — S1's own fakes. The Stop is the refusals file's; the state row holds a copy.
 */

const T = '2026-11-24T10:00:00.000Z';
const T2 = '2026-11-24T11:00:00.000Z';

const stateOf = (w: Window): unknown => w.view.get(STATE_KEY);
const stoppedIn = (w: Window): Promise<boolean> => isStopped(w.keeper, () => stateOf(w));
/** What the timer decides for a window with an eligible host and nothing armed, given whether the round is stopped. */
const armWhen = (stopped: boolean): string => armFor({ eligible: true, permitted: true, armed: false, stopped, running: false });
const whole = (backing: Backing, disk: FakeDisk): Window => windowOver(backing, disk, { mode: 'whole-state' });

/** A round in window `w`: its own `stopped` seam, the keeper's own door counted; a fake call that answers one account. */
function roundIn(w: Window): { readonly seams: RoundSeams; readonly admitted: string[]; readonly called: string[] } {
  const base = world({ hosts: ['a', 'b'], reply: accounts({ a: 'x@example.test', b: 'x@example.test' }) });
  const admitted: string[] = [];
  const called: string[] = [];
  const seams: RoundSeams = {
    ...base.seams,
    stopped: () => stoppedIn(w),
    may: (host) => { admitted.push(host); return w.keeper.may('round', host); },
    call: (host, mode) => { called.push(`${host} ${mode}`); return base.seams.call(host, mode); },
  };

  return { seams, admitted, called };
}

test('A3-T23: the Stop holds against a stale window\'s view, and survives a reload', async () => {
  const backing = new Backing();
  const disk = new FakeDisk();
  const a = whole(backing, disk);
  const b = whole(backing, disk);

  await stopTheRound(a.keeper, T);
  assert.equal(await stoppedIn(a), true);
  // B was not synced: its own stale copy is what `stateMerge` is handed, and its write puts that whole copy back.
  await b.keeper.commitKey(STATE_KEY, { canBeShown: T2 }, stateMerge);
  assert.equal((backing.values.get(STATE_KEY) as { stoppedUtc?: string }).stoppedUtc, undefined, 'the fixture did not lose the copy, so this test proves nothing');

  assert.equal(await stoppedIn(b), true, 'a stale window\'s notice write started a stopped round');
  const round = roundIn(b);
  await runRound(round.seams, new Map(), 0, 'timer', OFF);
  assert.deepEqual([round.called, round.admitted], [[], []], 'a stale window\'s notice write started a stopped round');
  assert.equal(armWhen(await stoppedIn(b)), 'clear');

  const reloaded = [whole(backing, disk), whole(backing, disk)];
  for (const w of reloaded) {
    assert.equal(await stoppedIn(w), true, 'a reload forgot the Stop');
    assert.equal(armWhen(await stoppedIn(w)), 'clear', 'a timer was armed after a reload');
  }

  // The copy alone stops too: the file says running, the row has a `stoppedUtc` (another side's Stop).
  const copyBacking = new Backing();
  copyBacking.values.set(STATE_KEY, { stoppedUtc: T });
  const copyWindow = whole(copyBacking, new FakeDisk());
  assert.equal(await copyWindow.keeper.roundStop(), 'running');
  assert.equal(await stoppedIn(copyWindow), true, 'the copy of the Stop in the row did not stop the round');
});
