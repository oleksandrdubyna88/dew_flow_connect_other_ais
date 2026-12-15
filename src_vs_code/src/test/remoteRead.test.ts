import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { projectDirNames } from '../claudeSessions';
import { Picked, RoadSeams, readsKey, remoteRoad } from '../remoteRead';
import { HOSTS_SAID } from '../remoteHostsSaid';
import { KEY } from './hostsFakes';
import { RemoteCall } from '../remoteScript';
import {
  H, S, NAME, ID, ID2, ID3, KB, KB_FOLDER, NOW, answered, refusedRun, frame, said, registryFrame, idFrame, goneFrame, fallbackFrame, titlesFrame, twoPanes, onePane,
  Script, Options, yesFor, world, World, sequence, refusal, linesOf, id, FALLBACK_FOLDERS,
} from './remoteRoadFakes';

/**
 * The one road from a terminal to its remote Claude session (E2.S3, contract C4): the consent, the registry path, the fallback, the pick list and the picked id. The fakes of the road are
 * `remoteRoadFakes.ts`; the meaning of a cut, the context key, the prompts and the re-check before each spawn are `remoteReadCut.test.ts`.
 */
test('S3-T1: a "no" is kept per host, a "yes" row is no answer, and a damaged list is not a "yes"', async () => {
  const w = world({ list: [] });
  assert.equal(await w.w.keeper.may('session', 'h'), 'yes');
  await w.w.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  assert.equal(await w.w.keeper.may('session', 'h'), 'no');
  assert.equal(await w.w.keeper.may('session', 'H'), 'yes', 'a host is compared exactly, not by case');
  assert.equal(await w.w.keeper.may('session', 'h2'), 'yes');
  await w.w.keeper.commit({ kind: 'forget', host: 'h' });
  assert.equal(await w.w.keeper.may('session', 'h'), 'yes', 'Read this host again did not lift the "no"');

  for (const damaged of ['junk', null, 7, {}, [{ host: 'h' }], [{ host: 'h', answer: 'yes' }], [{ host: 'h', answer: 'maybe', askedUtc: NOW }],
    [{ host: '', answer: 'yes', askedUtc: NOW }], [{ host: 'h', answer: 'yes', askedUtc: 5 }], [null], ['h'],
    [{ host: 'h', answer: 'yes', askedUtc: NOW }, 'junk']]) {
    const bad = world({ list: damaged });
    assert.equal(await bad.w.keeper.may('session', 'h'), 'damaged', `a damaged list let ssh run: ${JSON.stringify(damaged)}`);
    const road = await remoteRoad(bad.seams, NAME, 'question');
    assert.equal(refusal(road), HOSTS_SAID.cannotRead, 'the road did not say the list cannot be read');
    assert.equal(bad.w.asks.length + bad.w.runs.length, 0, 'a damaged list was asked about or read');
    assert.equal(bad.w.backing.values.get(KEY), damaged, 'a damaged list was written over by the road');
  }
});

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

test('E2S1-T12 (T8): a held "no", a held withdrawal, a marker of another window and a torn marker say W12, never W6; a damaged list or file says W6', async () => {
  const via = async (setup: (w: World['w']) => Promise<void> | void): Promise<{ readonly said: string; readonly runs: number }> => {
    const one = world({ list: [] });
    await one.w.keeper.may('session', H);
    await setup(one.w);

    return { said: refusal(await remoteRoad(one.seams, NAME, 'question')), runs: one.w.runs.length };
  };
  const held = await via(async (w) => { w.disk.lock = { token: 'hung' }; await w.keeper.commit({ kind: 'person', host: 'g', answer: 'no' }); });
  assert.equal(held.said, HOSTS_SAID.waiting, 'a held "no" for another host said something else');
  assert.equal(held.said, 'A “Not this host”, a stop or a withdrawal is not saved yet on this side, so nothing was read. Choose “Save now” — the first row of CoAI: hosts read over ssh.');
  const withdrawal = await via(async (w) => { w.disk.failWithdrawn = true; await w.keeper.withdraw(); });
  assert.equal(withdrawal.said, HOSTS_SAID.waiting, 'a held withdrawal said something else');
  const marker = await via((w) => { w.disk.lock = { token: 'hung' }; w.disk.files.set('unsure-x.json', JSON.stringify({ v: 1, kind: 'refuse', host: 'g', utc: NOW })); });
  assert.equal(marker.said, HOSTS_SAID.waiting, 'a marker of another window said something else');
  const torn = await via((w) => { w.disk.files.set('unsure-torn.json', '{'); });
  assert.equal(torn.said, HOSTS_SAID.waiting, 'a torn marker said something else');
  for (const one of [held, withdrawal, marker, torn]) {
    assert.equal(one.runs, 0, 'a press read while something waited');
  }
  const damagedList = world({ list: 'junk' });
  assert.equal(refusal(await remoteRoad(damagedList.seams, NAME, 'question')), HOSTS_SAID.cannotRead);
  const damagedFile = world({ list: [] });
  damagedFile.w.disk.files.set('refused.json', 'junk');
  assert.equal(refusal(await remoteRoad(damagedFile.seams, NAME, 'question')), HOSTS_SAID.cannotRead);
  assert.notEqual(HOSTS_SAID.waiting, HOSTS_SAID.cannotRead);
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

test('a Creds SSH terminal is refused with its own sentence before any consent or ssh: coai has no road to the host behind its entry name, and the entry name is never an ssh host', async () => {
  const titled = world({ list: [] });
  const said = refusal(await remoteRoad(titled.seams, 'Creds SSH: vms / vm1 [work]', 'question'));
  assert.match(said, /opened by creds over its own connection/u);
  assert.match(said, /Only the text you copied can be sent/u);
  assert.equal(titled.w.asks.length + titled.w.runs.length + titled.w.view.updates.length, 0, 'it asked, wrote or spawned');
  assert.equal(readsKey('Creds SSH: vms / vm1 [work]', []), false, 'the overflow items are not shown for it');
});

test('S3-T3b: a name that is not a creds name is refused before any consent or ssh', async () => {
  const other = world({ list: [] });
  assert.equal(refusal(await remoteRoad(other.seams, 'bash', 'question')), 'This is not a creds terminal, so it has no Claude session to read.');
  const bad = world({ list: [] });
  const malformed = refusal(await remoteRoad(bad.seams, 'Creds: -oProxyCommand=x / s', 'question'));
  assert.match(malformed, /not a name ssh can be given safely/u);
  for (const one of [other, bad]) {
    assert.equal(one.w.asks.length + one.w.runs.length + one.w.view.updates.length, 0, 'a name that is not a session asked, wrote or spawned');
  }
});

test('S3-T4: the registry path is ONE call', async () => {
  const one = world({ script: () => answered(registryFrame([said('first'), said('second')])) });
  const got = await remoteRoad(one.seams, NAME, 'prompts');
  assert.equal(one.w.runs.length, 1, 'the registry path made more than one call');
  assert.deepEqual(one.w.runs[0], [S]);
  assert.deepEqual(linesOf(got), [said('first'), said('second')]);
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

test('S3-T5b: the folders of the fallback are the pane\'s own, in order, at most three; none is a refusal that says what was not listed', async () => {
  const wanted = projectDirNames(KB);
  assert.ok(wanted.length >= 2, 'the fixture path has several spellings');
  const both = world({ script: sequence(answered(fallbackFrame(KB, ['-z-other', ...[...wanted].reverse(), '-home-git-a'])), refusedRun('stop')) });
  await remoteRoad(both.seams, NAME, 'prompts');
  assert.deepEqual(both.w.runs[1], [S, 'titles', ...wanted], 'the folders were not the pane\'s own, in projectDirNames order');

  const miss = (skipped: number, more: boolean): World => world({ script: sequence(answered(fallbackFrame(KB, ['-z-other'], skipped, more))) });
  const none = miss(0, false);
  const plain = refusal(await remoteRoad(none.seams, NAME, 'prompts'));
  assert.equal(none.w.runs.length, 1, 'a call was made for a folder the VM does not have');
  assert.ok(plain.includes(H) && plain.includes(S) && plain.includes(KB), 'the refusal does not name host, session and folder');
  assert.ok(!/could not be listed/u.test(plain));
  assert.match(refusal(await remoteRoad(miss(2, false).seams, NAME, 'prompts')), /could not be listed/u);
  assert.match(refusal(await remoteRoad(miss(0, true).seams, NAME, 'prompts')), /could not be listed/u);
});

test('S3-T6: an ambiguity is a list, even of one', async () => {
  const two = world({ script: sequence(answered(twoPanes()), answered(idFrame(ID2, '-home-git-b'))), choose: (rows) => rows[1]?.sessionId });
  const got = await remoteRoad(two.seams, NAME, 'prompts');
  assert.equal(two.w.picks.length, 1, 'a two-pane session was read without a choice');
  assert.deepEqual(two.w.picks[0]?.map((row) => row.sessionId).sort(), [ID, ID2].sort());
  assert.deepEqual(two.w.runs[1], [S, 'id', ID2]);
  assert.equal(got.kind, 'lines');

  const lone = world({ script: sequence(answered(onePane()), answered(idFrame(ID, '-home-git-a'))), choose: (rows) => rows[0]?.sessionId });
  await remoteRoad(lone.seams, NAME, 'prompts');
  assert.equal(lone.w.picks.length, 1, 'a two-pane session was read without a choice');
  assert.equal(lone.w.picks[0]?.length, 1);

  const nobody = world({ script: sequence(answered(frame('COAI-PANE 0.0 %1 1000', 'COAI-PANE 0.1 %2 1001'))) });
  const none = await remoteRoad(nobody.seams, NAME, 'prompts');
  assert.ok(refusal(none).includes(H) && refusal(none).includes(S));
  assert.equal(nobody.w.picks.length, 0, 'a list of nothing was shown');

  const cancelled = world({ script: sequence(answered(twoPanes())), choose: () => undefined });
  const no = await remoteRoad(cancelled.seams, NAME, 'prompts');
  assert.equal(refusal(no), 'No session was chosen, so nothing was read.');
  assert.equal(cancelled.w.runs.length, 1, 'a cancelled pick still spawned');
  assert.equal(cancelled.w.kept.length, 0, 'a cancelled pick kept or dropped an id');
});

test('S3-T6b: a pick list is newest first', async () => {
  const sessions = [{ id: ID, folder: KB_FOLDER, title: S, mtime: 100 }, { id: ID2, folder: KB_FOLDER, title: S, mtime: 300 }, { id: ID3, folder: KB_FOLDER, title: S, mtime: 200 }];
  const one = world({ script: sequence(answered(fallbackFrame(KB, FALLBACK_FOLDERS)), answered(titlesFrame(sessions))), choose: () => undefined });
  await remoteRoad(one.seams, NAME, 'prompts');
  assert.deepEqual(one.w.picks[0]?.map((row) => row.sessionId), [ID2, ID3, ID], 'the pick list is not newest first');
});

test('S3-T7: a picked id is sent, and kept or dropped by the parent\'s rule only', async () => {
  const picked: Picked = { id: ID2, folders: ['-home-git-b'], host: H, session: S };

  // A pick from an ambiguity sets it; the call that follows asks for it.
  const first = world({ script: sequence(answered(twoPanes()), refusedRun('“h” did not answer over ssh within 15 s.')), choose: (rows) => rows.find((row) => row.sessionId === ID2)?.sessionId });
  const slow = await remoteRoad(first.seams, NAME, 'prompts');
  assert.equal(slow.kind, 'refused');
  assert.deepEqual(first.w.kept, [{ id: ID2, folders: projectDirNames('/home/git/b'), host: H, session: S }], 'a slow host made the person choose again');
  assert.deepEqual(first.w.runs[1], [S, 'id', ID2]);

  // The next press sends it, on its FIRST call.
  const next = world({ script: () => answered(idFrame(ID2, '-home-git-b')) });
  const got = await remoteRoad(next.seams, NAME, 'prompts', picked);
  assert.deepEqual(next.w.runs, [[S, 'id', ID2]], 'the next press did not send the picked id');
  assert.equal(got.kind, 'lines');
  assert.deepEqual(next.w.kept, [], 'a good read by id dropped it');

  // Kept through every failure that is not the file's.
  const keepers: ReadonlyArray<readonly [string, Script, Options['choose']?]> = [
    ['an ssh refusal', () => refusedRun('ssh could not read from “h”: Permission denied.')],
    ['a timeout', () => refusedRun('“ai1-dev2” did not answer over ssh within 15 s.')],
    ['a cap', () => refusedRun('“ai1-dev2” sent more than 8 MiB, so the read was stopped.')],
    ['an unreadable answer', () => answered('Welcome\nnothing else\n')],
    ['a folder refusal', () => answered(idFrame(ID2, '-home-git-elsewhere'))],
    ['a cancel', () => answered(twoPanes()), () => undefined],
  ];
  for (const [what, script, choose] of keepers) {
    const one = world({ script, ...(choose === undefined ? {} : { choose }) });
    const answer = await remoteRoad(one.seams, NAME, 'prompts', picked);
    assert.equal(answer.kind, 'refused', what);
    assert.ok(!one.w.kept.includes(undefined), `a slow host made the person choose again: ${what} dropped the picked id`);
  }

  // Dropped by a registry success and by `gone`.
  const registry = world({ script: () => answered(registryFrame()) });
  await remoteRoad(registry.seams, NAME, 'prompts', picked);
  assert.deepEqual(registry.w.kept, [undefined], 'a registry success did not drop the picked id');
  const gone = world({ script: () => answered(goneFrame(ID2)) });
  await remoteRoad(gone.seams, NAME, 'prompts', picked);
  assert.deepEqual(gone.w.kept, [undefined], 'a vanished file did not drop the picked id');
});

test('S3-T16: a picked id is not sent to another host or session after a rename', async () => {
  const picked: Picked = { id: ID2, folders: ['-home-git-b'], host: H, session: S };
  for (const renamed of ['Creds: h2 / s', `Creds: ${H} / s2`]) {
    const one = world({ list: [...yesFor('h2'), ...yesFor(H)], live: () => renamed, script: () => answered(registryFrame()) });
    const got = await remoteRoad(one.seams, renamed, 'prompts', picked);
    assert.equal(got.kind, 'lines');
    assert.notDeepEqual(one.w.runs[0]?.slice(1), ['id', ID2], `a picked id of another host was sent to this one (${renamed})`);
    assert.equal(one.w.runs[0]?.length, 1, `the first call of a renamed terminal is not the registry path (${renamed})`);
    assert.ok(!one.w.kept.includes(undefined), 'a registry success of ANOTHER host dropped the id that was picked for this one');
  }
  const same = world({ script: () => answered(idFrame(ID2, '-home-git-b')) });
  await remoteRoad(same.seams, NAME, 'prompts', picked);
  assert.deepEqual(same.w.runs[0], [S, 'id', ID2], 'the id of the same host and session was not sent');
});

test('S3-T8: a picked file gone between the pick and the next press', async () => {
  let current: Picked | undefined;
  const press = async (script: Script, choose?: Options['choose']) => {
    const one = world({ script, ...(choose === undefined ? {} : { choose }) });
    const seams: RoadSeams = { ...one.seams, keep: (picked) => { current = picked; } };
    const answer = await remoteRoad(seams, NAME, 'prompts', current);

    return { answer, runs: one.w.runs };
  };

  const first = await press(sequence(answered(twoPanes()), refusedRun('“h” did not answer over ssh within 15 s.')), (rows) => rows.find((row) => row.sessionId === ID2)?.sessionId);
  assert.equal(first.answer.kind, 'refused');
  assert.equal(current?.id, ID2, 'press 1 did not keep the id it picked');

  const second = await press(() => answered(goneFrame(ID2)));
  const sentence = refusal(second.answer);
  assert.ok(sentence.includes(ID2) && sentence.includes(H), 'a vanished pick was reported as no session');
  assert.equal(sentence, `The session you chose for this terminal (${ID2}) is no longer on “${H}”. Press again to look for it.`);
  assert.equal(second.runs.length, 1, 'press 2 went on to the fallback');
  assert.equal(current, undefined, 'press 3 asked for a file that is gone');

  const third = await press(sequence(
    answered(fallbackFrame(KB, FALLBACK_FOLDERS)),
    answered(titlesFrame([{ id: ID, folder: KB_FOLDER, title: S }])),
    answered(idFrame(ID, KB_FOLDER)),
  ));
  assert.deepEqual(third.runs[0], [S], 'press 3 asked for a file that is gone');
  assert.equal(third.runs.length, 3);
  assert.equal(third.answer.kind, 'lines');
});

