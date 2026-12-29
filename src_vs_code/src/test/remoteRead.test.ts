import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { remoteRoad } from '../remoteRead';
import { HOSTS_SAID } from '../remoteHostsSaid';
import { KEY } from './hostsFakes';
import { RemoteCall } from '../remoteScript';
import {
  H, S, NAME, ID, ID2, KB, KB_FOLDER, NOW, answered, said, idFrame, fallbackFrame, titlesFrame, 
  Script, world, World, sequence, refusal, linesOf, id, FALLBACK_FOLDERS,
} from './remoteRoadFakes';

test('E2S1-T10: a per-host "yes" allows nothing — no ssh before the ONE permission, and the press that asked reads nothing', async () => {
  // Carries CUT-H1 (remoteHosts.test.ts, A1-T2), CUT-H2 and CUT-D1 (both purposes; the automatic row, a person's "yes" and a "no" row), CUT-D2..D5 (remoteKeeperDoor.test.ts and here).
  const list = [{ host: H, answer: 'yes', askedUtc: NOW }, { host: 'g', answer: 'yes', askedUtc: NOW, how: 'auto' }];
  for (const purpose of ['question', 'prompts'] as const) {
    for (const name of [NAME, 'Creds: g / s1']) {
      const notNow = world({ list, permitted: false, asked: 'not-now', live: () => name });
      const got = await remoteRoad(notNow.seams, name, purpose);
      assert.equal(refusal(got), HOSTS_SAID.notNow, 'Not now did not say W15\'s first sentence');
      assert.deepEqual([notNow.w.asks.length, notNow.w.runs.length], [1, 0], 'a "yes" row read a host with no permission, or asked more than once');
      assert.equal(notNow.w.view.updates.length, 0, 'Not now wrote something');

      const allowed = world({ list, permitted: false, asked: 'given', live: () => name });
      assert.equal(refusal(await remoteRoad(allowed.seams, name, purpose)), HOSTS_SAID.permissionGiven);
      assert.equal(allowed.w.runs.length, 0, 'the press that asked the question also read');
      await allowed.w.keeper.allow();
      assert.equal((await remoteRoad(allowed.seams, name, purpose)).kind, 'lines', 'the next press did not read');
      assert.equal(allowed.w.runs.length, 1);

      const notKept = world({ list, permitted: false, asked: { kind: 'not-kept', said: 'W16 words' }, live: () => name });
      assert.equal(refusal(await remoteRoad(notKept.seams, name, purpose)), 'W16 words');
      assert.equal(notKept.w.runs.length, 0);
    }
    const no = world({ list: [{ host: H, answer: 'no', askedUtc: NOW }], permitted: false });
    assert.deepEqual([refusal(await remoteRoad(no.seams, NAME, purpose)), no.w.runs.length, no.w.asks.length], [`Reading the Claude session on “${H}” is turned off. Only the text you copied can be sent; turn it on in CoAI: hosts read over ssh.`, 0, 0], 'a "no" read or asked');
  }
  // after a withdrawal a press runs nothing and asks again
  const after = world({ list });
  assert.equal((await remoteRoad(after.seams, NAME, 'question')).kind, 'lines');
  assert.equal(await after.w.keeper.withdraw(), 'withdrawn');
  const asksBefore = after.w.asks.length;
  assert.equal(refusal(await remoteRoad(after.seams, NAME, 'question')), HOSTS_SAID.notNow);
  assert.deepEqual([after.w.runs.length, after.w.asks.length], [1, asksBefore + 1], 'a press after a withdrawal read, or did not ask');
  // the list is the same value after 100 presses, and never written again
  const same = world({ list, permitted: false });
  const bytes = JSON.stringify(same.w.backing.values.get(KEY));
  for (let n = 0; n < 100; n += 1) {
    await remoteRoad(same.seams, NAME, 'question');
  }
  assert.equal(JSON.stringify(same.w.backing.values.get(KEY)), bytes, 'the list changed after 100 presses');
  assert.equal(same.w.view.updates.length, 0, 'the list was written again');
});

test('E2S1-T13 (T9): the door is asked before EVERY spawn; a "no" or a withdrawal saved meanwhile stops the next one, which never asks a person', async () => {
  const fallbacks = (): Script => sequence(
    answered(fallbackFrame(KB, FALLBACK_FOLDERS)),
    answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: S }])),
    answered(idFrame(ID, KB_FOLDER)),
  );
  // a "no" saved during the first spawn: the titles fallback does not spawn
  const saved: { w?: World['w'] } = {};
  const noDuring = world({ script: fallbacks(), askThrows: true, during: async (call) => { if (call === 0) { await saved.w?.keeper.commit({ kind: 'person', host: H, answer: 'no' }); } } });
  saved.w = noDuring.w;
  const turnedOff = await remoteRoad(noDuring.seams, NAME, 'prompts');
  assert.equal(noDuring.w.runs.length, 1, 'a "no" saved during the first spawn did not stop the second');
  assert.equal(refusal(turnedOff), `Reading the Claude session on “${H}” is turned off. Only the text you copied can be sent; turn it on in CoAI: hosts read over ssh.`);
  // a withdrawal saved then: one run, W15's third sentence, and no question
  const withdrawing: { w?: World['w'] } = {};
  const wDuring = world({ script: fallbacks(), askThrows: true, during: async (call) => { if (call === 0) { await withdrawing.w?.keeper.withdraw(); } } });
  withdrawing.w = wDuring.w;
  const withdrawn = await remoteRoad(wDuring.seams, NAME, 'prompts');
  assert.equal(wDuring.w.runs.length, 1, 'a withdrawal saved during the first spawn did not stop the second');
  assert.equal(refusal(withdrawn), HOSTS_SAID.withdrawnMeanwhile);
  assert.equal(wDuring.w.asks.length, 0, 'a later door asked the person');
  // the door still yes: the fallbacks run, and every spawn was asked
  const same = world({ script: fallbacks(), askThrows: true });
  assert.equal((await remoteRoad(same.seams, NAME, 'prompts')).kind, 'lines');
  assert.equal(same.w.runs.length, 3);
  assert.equal(same.w.doors, 3, 'the door was not asked once before each spawn');
  // a pick that is open while a "no" is saved: no spawn after it
  const pickHolder: { w?: World['w'] } = {};
  const picking = world({
    script: sequence(answered(fallbackFrame(KB, FALLBACK_FOLDERS)), answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: S }, { id: ID2, folder: KB_FOLDER, title: S }])), answered(idFrame(ID, KB_FOLDER))),
    choose: (rows) => rows[0]?.sessionId,
    beforePick: async () => { await pickHolder.w?.keeper.commit({ kind: 'person', host: H, answer: 'no' }); },
  });
  pickHolder.w = picking.w;
  await remoteRoad(picking.seams, NAME, 'prompts');
  assert.equal(picking.w.runs.length, 2, 'a "no" saved while the pick was open did not stop the spawn after it');
});

test('S3-T5: the fallback is at most three calls and picks only one exact title', async () => {
  const titlesCall: RemoteCall = { kind: 'titles', session: S, folders: [KB_FOLDER] };
  const idCall: RemoteCall = { kind: 'id', session: S, id: ID2 };
  const one = world({ script: sequence(
    answered(fallbackFrame(KB, FALLBACK_FOLDERS)),
    answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: 'other title' }, { id: ID2, folder: KB_FOLDER, title: S }])),
    answered(idFrame(ID2, KB_FOLDER)),
  ) });
  const got = await remoteRoad(one.seams, NAME, 'prompts');
  assert.deepEqual(one.w.runs, [[S], id(titlesCall), id(idCall)], 'the three calls are not registry, titles of the folders in common, then the id');
  assert.deepEqual(linesOf(got), [said('picked')]);
  assert.equal(one.w.picks.length, 0, 'a single exact title was put to a vote');

  const two = world({ script: sequence(
    answered(fallbackFrame(KB, FALLBACK_FOLDERS)),
    answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: S, mtime: 100 }, { id: ID2, folder: KB_FOLDER, title: S, mtime: 200 }])),
    answered(idFrame(ID, KB_FOLDER)),
  ), choose: (rows) => rows.find((row) => row.sessionId === ID)?.sessionId });
  await remoteRoad(two.seams, NAME, 'prompts');
  assert.equal(two.w.picks.length, 1, 'two sessions of one name and one was taken');
  assert.equal(two.w.runs.length, 3);
  assert.deepEqual(two.w.runs[2], [S, 'id', ID], 'the call after the pick is not for the id that was chosen');

  const stuck = world({ script: sequence(
    answered(fallbackFrame(KB, FALLBACK_FOLDERS)),
    answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: S }, { id: ID2, folder: KB_FOLDER, title: S }])),
  ), choose: () => undefined });
  await remoteRoad(stuck.seams, NAME, 'prompts');
  assert.equal(stuck.w.runs.length, 2, 'a third call was made before the choice');

  const none = (scan: string, skipped = false): World => world({ script: sequence(
    answered(fallbackFrame(KB, FALLBACK_FOLDERS)),
    answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: 'not it' }], scan, skipped)),
  ) });
  const all = await remoteRoad(none('all').seams, NAME, 'prompts');
  assert.ok(refusal(all).includes(H) && refusal(all).includes(S), 'the refusal names neither the host nor the session');
  assert.ok(!/not every session/iu.test(refusal(all)), 'a scan that read everything said it did not');
  for (const [why, skipped] of [['count', false], ['time', false], ['all', true]] as const) {
    const cut = await remoteRoad(none(why, skipped).seams, NAME, 'prompts');
    assert.match(refusal(cut), /not every session/iu, `a cut title scan was reported as no session (${why}, skipped ${skipped})`);
  }
});
