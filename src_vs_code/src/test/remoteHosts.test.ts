import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { consentOf, readableOf } from '../remoteHosts';
import { EMPTY_FILE, RefusalsRead } from '../remoteRefusals';
import { Backing, FakeDisk, KEY, NOW_UTC as NOW, admit, consent, row, windowOver } from './hostsFakes';

/**
 * The store of the hosts (E1.S1): the rows, the merge, the cap, the damage rule, the keeper over both. Pure: a fake `globalState` that
 * several windows share, and a fake folder for the side's refusals file.
 */

const noWithdrawals = { files: [], crowded: false };
const noFile: RefusalsRead = { kind: 'file', file: EMPTY_FILE, waiting: [], withdrawn: noWithdrawals };
const fileWith = (...hosts: string[]): RefusalsRead => ({ kind: 'file', file: { ...EMPTY_FILE, gen: 1, by: 'x', refused: hosts.map((host) => ({ host, utc: NOW })) }, waiting: [], withdrawn: noWithdrawals });
const damagedFile: RefusalsRead = { kind: 'damaged' };

test('A1-T2 (E2S1-T11, the list half): the refusal half of the door over the stores, and a per-host "yes" is never an answer', () => {
  const stores: readonly (readonly [string, unknown, 'no' | 'open' | 'damaged'])[] = [
    ['empty', [], 'open'],
    ['never written', undefined, 'open'],
    ['a person yes (0.87.0)', [row('h', 'yes')], 'open'],
    ['an automatic yes (2.0.901)', [row('h', 'yes', NOW, 'auto')], 'open'],
    ['a no', [row('h', 'no')], 'no'],
    ['two rows, one a no', [row('h', 'yes'), row('h', 'no')], 'no'],
    ['junk', 'junk', 'damaged'],
    ['a bad entry beside a yes', [row('h', 'yes'), 'junk'], 'damaged'],
    ['a bad entry beside a no', [row('h', 'no'), 'junk'], 'no'],
  ];
  for (const [name, value, want] of stores) {
    assert.equal(consentOf(noFile, value, 'h'), want, name);
    assert.equal(consentOf(fileWith('h'), value, 'h'), 'no', `${name}: a refusal in the file is a no`);
    assert.equal(consentOf(damagedFile, value, 'h'), name.includes('no') && !name.includes('yes') ? 'no' : 'damaged', `${name}, a damaged file`);
  }
  // E2S1-T11: a list that holds a "yes" row or a how:'auto' row is not damaged
  assert.equal(readableOf([row('h', 'yes'), row('g', 'yes', NOW, 'auto')]).damaged, false);
});

test('A1-T3: a "no" against a read host, in both orders, with a stale window', async () => {
  for (const mode of ['one-key', 'whole-state'] as const) {
    const backing = new Backing();
    const disk = new FakeDisk();
    const a = windowOver(backing, disk, { mode });
    const b = windowOver(backing, disk, { mode });
    await b.keeper.allow();
    assert.deepEqual(await admit(b, 'h'), { kind: 'read', how: 'person', allowedNow: false });
    a.view.sync();
    await a.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
    assert.deepEqual(disk.refusedHosts(), ['h']);
    const updates = b.view.updates.length;
    assert.equal((await admit(b, 'h')).kind, 'refused', 'a "no" given in another window did not stop the second call');
    assert.equal(b.view.updates.length, updates, 'a stale window wrote while the host was refused');
    // (c) C is stale: it holds a list from before A's write.
    const c = windowOver(new Backing(), disk, { mode });
    assert.equal((await admit(c, 'h')).kind, 'refused', 'the store lost “Not this host” for h and the host was read');
    const other = await admit(c, 'g');
    assert.equal(other.kind, 'read');
    assert.equal((await admit(c, 'h')).kind, 'refused');
    assert.equal((await admit(a, 'h')).kind, 'refused');
    // (e) two refusals, each window stale to the other
    const d = windowOver(backing, disk, { mode });
    const e = windowOver(backing, disk, { mode });
    await d.keeper.commit({ kind: 'person', host: 'x', answer: 'no' });
    await e.keeper.commit({ kind: 'person', host: 'y', answer: 'no' });
    assert.ok(disk.refusedHosts().includes('x') && disk.refusedHosts().includes('y'), 'one of two refusals was lost');
    for (const w of [d, e]) {
      assert.equal((await admit(w, 'x')).kind, 'refused');
      assert.equal((await admit(w, 'y')).kind, 'refused');
    }
  }
});

test('A1-T26: a refusal the file did not take stops the SIDE and outlives the window that took the press', async () => {
  const backing = new Backing();
  const disk = new FakeDisk();
  const a = windowOver(backing, disk, { mode: 'whole-state' });
  const b = windowOver(backing, disk, { mode: 'whole-state' });
  await a.keeper.allow();
  disk.lock = { token: 'hung' };
  await a.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  // A is disposed. B is stale and writes a notice time: the copy is gone.
  await b.keeper.commitKey('coai.terminalAccountsState', {}, () => ({ next: { value: { n: 1 } }, result: 1 }));
  for (const reloaded of [b, windowOver(backing, disk, { mode: 'whole-state' })]) {
    assert.equal((await admit(reloaded, 'h')).kind, 'refused', 'a window that could not save a “Not this host” was closed, and another window of the same side read the host');
    assert.equal((await admit(reloaded, 'g')).kind, 'unwritten');
    assert.equal(await consent(reloaded, 'h'), 'no');
    assert.ok((await reloaded.keeper.standings()).some((one) => one.host === 'h' && one.answer === 'no'));
  }
  assert.ok(b.unkept.some((one) => one.host === 'h' && one.why === 'elsewhere'));
  disk.ownerAlive = false;
  const c = windowOver(backing, disk, { mode: 'whole-state' });
  assert.equal((await admit(c, 'g')).kind, 'read');
  assert.deepEqual(disk.refusedHosts(), ['h']);
  assert.equal(disk.markers().length, 0);
  // A torn marker is removed by nothing but a press
  disk.files.set('unsure-torn.json', '{');
  assert.equal((await admit(c, 'g')).kind, 'unwritten');
  assert.equal((await admit(c, 'g')).kind, 'unwritten');
  assert.equal(disk.markers().length, 1, 'a note that could not be read was dropped with no press');
  assert.equal((await c.keeper.saveWaiting()).kind, 'written');
  assert.equal(c.keeper.savedTorn(), true);
  assert.equal(disk.markers().length, 0);
  assert.equal(await c.keeper.roundStop(), 'stopped');
  // saveWaiting takes a lock whose owner lives
  const d = windowOver(backing, disk);
  disk.ownerAlive = true;
  disk.lock = { token: 'alive' };
  await d.keeper.commit({ kind: 'person', host: 'p', answer: 'no' });
  assert.equal(disk.markers().length, 1);
  assert.equal((await d.keeper.saveWaiting()).kind, 'written');
  assert.deepEqual(disk.claims.filter((one) => one === 'person').length > 0, true);
  assert.ok(disk.refusedHosts().includes('p'));
  assert.equal(disk.markers().length, 0);
});

test('A1-T27: a file that went back is written forward (the union)', async () => {
  const backing = new Backing();
  const disk = new FakeDisk();
  const a = windowOver(backing, disk);
  await a.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  await admit(a, 'x');
  const text = disk.files.get('refused.json') as string;
  await a.keeper.commit({ kind: 'person', host: 'g', answer: 'no' });
  // a stale writer renames an OLDER text over the newer file
  disk.files.set('refused.json', text);
  const decision = await admit(a, 'h');
  assert.equal(decision.kind, 'refused');
  assert.deepEqual(disk.refusedHosts(), ['g', 'h'], 'the union was not written back');
  // the file removed
  disk.files.delete('refused.json');
  assert.equal((await admit(a, 'g')).kind, 'refused');
  assert.deepEqual(disk.refusedHosts(), ['g', 'h']);
  // a lift that was written over comes back as a refusal (residual 4)
  await a.keeper.commit({ kind: 'forget', host: 'h' });
  assert.deepEqual(disk.refusedHosts(), ['g']);
});

test('A1-T23: a file that cannot be read contacts nobody, and its mend leaves the round stopped and no permission', async () => {
  for (const bad of ['not json', '[]', '{}', '{"v":2,"refused":[]}', '{"v":1}', '{"v":1,"gen":1,"by":"x","refused":["h"]}', '{"v":1,"gen":1,"by":"x","refused":[],"stop":5}']) {
    const backing = new Backing();
    backing.values.set(KEY, [row('p', 'yes'), row('n', 'no')]);
    const disk = new FakeDisk();
    disk.files.set('refused.json', bad);
    const w = windowOver(backing, disk);
    assert.equal((await admit(w, 'new')).kind, 'damaged', `a file that could not be read let a host be read: ${bad}`);
    assert.equal((await admit(w, 'p')).kind, 'damaged');
    assert.equal((await admit(w, 'n')).kind, 'refused');
    assert.equal(await w.keeper.roundStop(), 'damaged');
    assert.equal((await w.keeper.commit({ kind: 'forget', host: 'p' })).kind, 'damaged');
    assert.equal(disk.files.get('refused.json'), bad, 'the bytes on the disk changed');
    const mended = await w.keeper.commit({ kind: 'mend', host: 'q', answer: 'no' });
    assert.equal(mended.kind, 'written');
    assert.deepEqual(disk.refusedHosts(), ['n', 'q']);
    assert.ok(disk.file()?.stop !== undefined, 'a mend started a round that may have been stopped');
    assert.equal(await w.keeper.roundStop(), 'stopped');
    assert.equal((await admit(w, 'new')).kind, 'not-asked', 'a mended file kept a permission, or gave one');
    assert.equal((disk.file() as { grant?: unknown }).grant, undefined, 'a mend wrote a grant');
  }
  const disk = new FakeDisk();
  const w = windowOver(new Backing(), disk);
  await w.keeper.allow();
  disk.failReads = 1;
  assert.equal((await admit(w, 'a')).kind, 'read', 'a read that fails once made the file damaged');
  const none = new FakeDisk();
  none.failReads = 3;
  assert.equal(await windowOver(new Backing(), none).keeper.roundStop(), 'damaged');
  const unlisted = new FakeDisk();
  unlisted.failMarks = true;
  assert.equal((await admit(windowOver(new Backing(), unlisted), 'a')).kind, 'damaged');
  const stopOver = new FakeDisk();
  stopOver.files.set('refused.json', 'junk');
  const s = windowOver(new Backing(), stopOver);
  assert.equal((await s.keeper.stopRound()).kind, 'unwritten');
  assert.equal((await admit(s, 'a')).kind, 'damaged', 'damaged is answered before waiting (§ P8)');
  assert.equal((await s.keeper.startRound()).kind, 'damaged');
});
