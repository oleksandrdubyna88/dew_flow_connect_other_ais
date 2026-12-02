import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { HostStanding, choicesOf, listedHosts } from '../remoteHosts';
import type { KeeperSeams } from '../remoteKeeper';
import { textOf } from '../remoteRefusals';
import { refusalsStore } from '../remoteRefusalsStore';
import { Backing, FakeDisk, KEY, NOW_UTC as NOW, admit, consent, instant, row, rowOver, view, windowOver } from './hostsFakes';

/**
 * The store of the hosts (E1.S1), the sub-cases and the checks the first pass left out (`remoteHosts.test.ts` holds the first pass): the door of the round, the lifts inside the lag,
 * the copy-in and the cap of markers, and the keeper's take-over. The fixtures are those of `hostsFakes.ts`.
 */

const SIDE_STATE = 'coai.terminalAccountsState';

test('A1-T15: the door of the round never asks, and names no member for damage', async () => {
  const disk = new FakeDisk();
  const state = view(new Backing());
  const base = {
    state, key: KEY, refusals: refusalsStore(disk, () => 0, instant), now: () => NOW, row: rowOver(state, disk),
    changed: () => undefined, unkept: () => undefined, unkeptWithdrawal: () => undefined,
  };
  // @ts-expect-error — a seam that asks a person is not a KeeperSeams
  const withAsk: KeeperSeams = { ...base, ask: async () => 'yes' };
  // @ts-expect-error — a seam for a notice of damage is not a KeeperSeams (a damaged list or file has no notice of its own)
  const withDamaged: KeeperSeams = { ...base, damaged: () => undefined };
  assert.ok(withAsk !== withDamaged);
  assert.ok(!Object.keys(base).some((name) => name.toLowerCase().includes('ask') || name.toLowerCase().includes('raise')), 'a member of the seams holds "ask"');
  // and at compile time, over every member of KeeperSeams, optional ones too: none is named for asking or raising
  type AskOrRaise = { [K in keyof KeeperSeams]-?: Lowercase<K & string> extends `${string}ask${string}` | `${string}raise${string}` ? K : never }[keyof KeeperSeams];
  const noAskOrRaise: [AskOrRaise] extends [never] ? true : false = true;
  assert.ok(noAskOrRaise);
  const w = windowOver(new Backing(), new FakeDisk());
  for (let n = 0; n < 100; n += 1) {
    const admission = await admit(w, `new${n}`);
    assert.equal(admission.kind, 'not-asked', `the door answered ${admission.kind} with no permission`);
  }
  assert.deepEqual(w.unkept, [], 'the door of the round raised something');
});

test('A1-T3 (b) and (d): no with a fresh view, and a stale commitKey erases the copy', async () => {
  const backing = new Backing();
  const disk = new FakeDisk();
  const a = windowOver(backing, disk, { mode: 'whole-state' });
  const b = windowOver(backing, disk, { mode: 'whole-state' });
  // (d) a window opened before A's write: its view of the SAME state is stale
  const stale = windowOver(backing, disk, { mode: 'whole-state' });
  await a.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  b.view.sync();
  assert.equal((await admit(b, 'h')).kind, 'refused', '(b) no, with a fresh view');
  const copied = (): boolean => JSON.stringify(backing.values.get(KEY) ?? null).includes('"h"');
  assert.ok(copied(), '(d) the copy of the refusal is in the shared state before the stale write');
  // the stale window writes the state row: the whole object goes out, and the copy of the refusal with it
  await stale.keeper.commitKey(SIDE_STATE, { n: 1 }, () => ({ next: { value: { n: 1 } }, result: 1 }));
  assert.ok(!copied(), '(d) the stale write did not erase the copy, so the check below proves nothing');
  for (const w of [a, b, stale]) {
    w.view.sync();
    assert.equal((await admit(w, 'h')).kind, 'refused', '(d) h was read after a stale write of another key');
  }
});

test('A1-T6 (b2), (c2), (d), (e): the sub-cases of a lift inside the lag', async () => {
  // (b2) Read this host again in B while A is stale: A copies the old "no" back into the file (residual 4)
  const backing = new Backing();
  const disk = new FakeDisk();
  const a = windowOver(backing, disk);
  const b = windowOver(backing, disk);
  await a.keeper.allow();
  await a.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  b.view.sync();
  await b.keeper.commit({ kind: 'forget', host: 'h' });
  assert.deepEqual(disk.refusedHosts(), []);
  assert.equal((await admit(a, 'h')).kind, 'refused', '(b2) the stale view did not copy the old no in');
  assert.deepEqual(disk.refusedHosts(), ['h']);
  a.view.sync();
  assert.equal((await admit(a, 'h')).kind, 'refused');
  assert.equal((await admit(b, 'h')).kind, 'refused');
  await a.keeper.commit({ kind: 'forget', host: 'h' });
  assert.equal((await admit(b, 'h')).kind, 'read', 'one more Read this host again after the sync did not lift it');
  assert.deepEqual(disk.refusedHosts(), []);
  // (c2) Forget in B, A reads inside the lag
  const backing2 = new Backing();
  const disk2 = new FakeDisk();
  const c = windowOver(backing2, disk2);
  const d = windowOver(backing2, disk2);
  await c.keeper.commit({ kind: 'person', host: 'k', answer: 'no' });
  d.view.sync();
  await d.keeper.commit({ kind: 'forget', host: 'k' });
  assert.equal((await admit(c, 'k')).kind, 'refused', '(c2) the refusal did not come back inside the lag');
  // (d) Forget in A with an admit of A queued behind it
  const backing3 = new Backing();
  const disk3 = new FakeDisk();
  const e = windowOver(backing3, disk3);
  await e.keeper.allow();
  await e.keeper.commit({ kind: 'person', host: 'm', answer: 'no' });
  const forget = e.keeper.commit({ kind: 'forget', host: 'm' });
  const next = admit(e, 'm');
  await forget;
  assert.deepEqual(await next, { kind: 'read', how: 'person', allowedNow: false }, '(d) the lift was met half-way by the queued admit');
  assert.deepEqual(disk3.refusedHosts(), []);
  // (e) an old no is put back by a stale whole-state write
  backing3.values.set(KEY, [row('m', 'no')]);
  e.view.sync();
  assert.equal((await admit(e, 'm')).kind, 'refused', '(e) the old no put back was read');
  assert.deepEqual(disk3.refusedHosts(), ['m']);
  await e.keeper.commit({ kind: 'forget', host: 'm' });
  assert.equal((await admit(e, 'm')).kind, 'read');
});

test('A1-T24 (the rest): no marker either; a closed window; a Read this host again for a held host', async () => {
  // No marker either: only this window knows (residual 5d)
  const disk = new FakeDisk();
  const a = windowOver(new Backing(), disk);
  await a.keeper.allow();
  disk.lock = { token: 'hung' };
  disk.failMark = true;
  assert.deepEqual(await a.keeper.commit({ kind: 'person', host: 'h', answer: 'no' }), { kind: 'unwritten', why: 'busy' });
  assert.deepEqual(a.unkept, [{ host: 'h', why: 'busy', marked: false }]);
  assert.equal((await admit(a, 'g')).kind, 'unwritten');
  assert.equal(disk.markers().length, 0);
  assert.equal((await admit(windowOver(new Backing(), disk), 'g')).kind, 'read', 'residual 5d: another window of the side reads on');
  // The window is closed while it holds one, with its marker made: after a reload with the lock free the first admit lands it
  const disk2 = new FakeDisk();
  const backing2 = new Backing();
  const first = windowOver(backing2, disk2);
  await first.keeper.allow();
  disk2.lock = { token: 'hung' };
  await first.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  assert.equal(disk2.markers().length, 1);
  disk2.ownerAlive = false;
  const reloaded = windowOver(backing2, disk2);
  assert.equal((await admit(reloaded, 'g')).kind, 'read');
  assert.deepEqual(disk2.refusedHosts(), ['h'], 'the file has no h after a reload');
  // A Read this host again for a held host leaves the memory and removes its marker
  const disk3 = new FakeDisk();
  const c = windowOver(new Backing(), disk3);
  await c.keeper.allow();
  disk3.lock = { token: 'hung' };
  await c.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  assert.equal(await c.keeper.held(), 1);
  assert.deepEqual(await c.keeper.commit({ kind: 'forget', host: 'h' }), { kind: 'unwritten', why: 'busy' }, 'a lift under a held lock is not written');
  disk3.lock = undefined;
  await c.keeper.commit({ kind: 'forget', host: 'h' });
  assert.equal(await c.keeper.held(), 0);
  assert.equal(disk3.markers().length, 0, 'the marker of a lifted refusal stayed');
  assert.equal((await admit(c, 'g')).kind, 'read');
  assert.deepEqual(disk3.refusedHosts(), [], 'a lifted refusal was written later');
});

test('A1-T25 (the rest): a refused copy-in, a deleted file, a damaged list, the two sides', async () => {
  const backing = new Backing();
  const disk = new FakeDisk();
  const a = windowOver(backing, disk);
  await a.keeper.allow();
  backing.values.set(KEY, [row('n1', 'no')]);
  a.view.sync();
  disk.failReplace = true;
  assert.equal((await admit(a, 'z')).kind, 'unwritten', 'a copy-in the disk refuses was not held');
  assert.ok(a.unkept.some((one) => one.host === 'n1' && one.why === 'disk'));
  assert.equal(disk.markers().length, 1);
  assert.equal((await consent(a, 'n1')), 'no', 'the row did not count as a copy');
  disk.failReplace = false;
  assert.equal((await admit(a, 'z')).kind, 'read', 'the next admit did not try again');
  assert.deepEqual(disk.refusedHosts(), ['n1']);
  assert.deepEqual(backing.values.get(KEY), [row('n1', 'no')], 'the copy-in changed the shared list, or the door wrote an automatic row');
  // a file deleted after the first copy-in: it held the grant too, so the permission is gone (residual 7) and the refusal is written forward again
  disk.files.delete('refused.json');
  assert.equal((await admit(a, 'z')).kind, 'not-asked');
  assert.deepEqual(disk.refusedHosts(), ['n1'], 'the deleted file was not written again');
  // a damaged list: no copy-in; after the mend the copy-in runs
  const b2 = new Backing();
  const d2 = new FakeDisk();
  b2.values.set(KEY, [row('n2', 'no'), 'junk']);
  const w = windowOver(b2, d2);
  assert.equal((await admit(w, 'z')).kind, 'damaged');
  assert.equal(d2.file(), undefined, 'a damaged list was copied in');
  await w.keeper.commit({ kind: 'mend', host: 'q', answer: 'no' });
  await admit(w, 'z');
  assert.ok(d2.refusedHosts().includes('n2'), 'the copy-in did not run after the mend');
  // two sides: the copy lost BEFORE the other side has read (residual 2), then Forget and Read per side
  const shared = new Backing();
  const side1 = new FakeDisk();
  const side2 = new FakeDisk();
  const s1 = windowOver(shared, side1, { mode: 'whole-state' });
  const s2 = windowOver(shared, side2, { mode: 'whole-state' });
  await s2.keeper.allow();
  await s1.keeper.commit({ kind: 'person', host: 'q', answer: 'no' });
  shared.values.set(KEY, []);
  s2.view.sync();
  assert.equal((await admit(s1, 'q')).kind, 'refused');
  assert.equal((await admit(s2, 'q')).kind, 'read', 'residual 2 was not asserted');
  const back = new Backing();
  const d1 = new FakeDisk();
  const dd2 = new FakeDisk();
  const x1 = windowOver(back, d1);
  const x2 = windowOver(back, dd2);
  await x1.keeper.allow();
  await x2.keeper.allow();
  await x1.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  x2.view.sync();
  assert.equal((await admit(x2, 'h')).kind, 'refused');
  await x2.keeper.commit({ kind: 'forget', host: 'h' });
  assert.equal((await admit(x2, 'h')).kind, 'read', 'Read this host again on side 2 did not allow it there');
  assert.equal((await admit(x1, 'h')).kind, 'refused', 'Read this host again on side 2 reached side 1');
  await x1.keeper.commit({ kind: 'forget', host: 'h' });
  assert.equal((await admit(x1, 'h')).kind, 'read');
});

test('A1-T26 (the rest): the cap of markers, a marker already in the file, a disk that refuses the file', async () => {
  const disk = new FakeDisk();
  const w = windowOver(new Backing(), disk);
  await w.keeper.allow();
  disk.lock = { token: 'hung' };
  for (let n = 0; n < 32; n += 1) {
    disk.files.set(`unsure-${n}.json`, JSON.stringify({ v: 1, kind: 'refuse', host: `m${n}`, utc: NOW }));
  }
  assert.equal((await admit(w, 'g')).kind, 'unwritten', 'the side is stopped by the 32 markers already there');
  await w.keeper.commit({ kind: 'person', host: 'x', answer: 'no' });
  assert.deepEqual(w.unkept.find((one) => one.host === 'x'), { host: 'x', why: 'busy', marked: false }, 'the 33rd marker was made');
  // a marker whose change is already in the file stops nothing and is removed
  const d2 = new FakeDisk();
  const store = refusalsStore(d2, () => d2.now, instant);
  await store.commit({ kind: 'refuse', host: 'h', utc: NOW });
  d2.files.set('unsure-a.json', JSON.stringify({ v: 1, kind: 'refuse', host: 'h', utc: NOW }));
  const w2 = windowOver(new Backing(), d2);
  await w2.keeper.allow();
  assert.equal((await admit(w2, 'g')).kind, 'read');
  assert.equal(d2.markers().length, 0, 'a marker whose change is in the file was not removed');
  // the disk refuses the file and takes the marker
  const d3 = new FakeDisk();
  const bk = new Backing();
  await windowOver(bk, d3).keeper.allow();
  d3.failReplace = true;
  const w3 = windowOver(bk, d3);
  await w3.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  assert.equal(d3.markers().length, 1);
  assert.equal((await admit(windowOver(bk, d3), 'g')).kind, 'unwritten');
  d3.failReplace = false;
  assert.equal((await admit(windowOver(bk, d3), 'g')).kind, 'read');
  assert.deepEqual(d3.refusedHosts(), ['h']);
});

test('A1-T27 (the keeper half): a writer that woke up after a take-over loses nobody\'s refusal', async () => {
  const disk = new FakeDisk();
  const backing = new Backing();
  const b = windowOver(backing, disk, { mode: 'whole-state' });
  const c = windowOver(backing, disk, { mode: 'whole-state' });
  await b.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  await admit(c, 'probe');
  // the copy in the list is gone too (a stale whole-state write), so only the memory of the newest file can bring the refusal back
  backing.values.set(KEY, []);
  b.view.sync();
  c.view.sync();
  const written = disk.file() as { gen: number };
  // a stale writer renames a file of the same gen and another writer over it: it holds g and not h
  disk.files.set('refused.json', textOf({ v: 1, gen: written.gen, by: 'woke-up', refused: [{ host: 'g', utc: NOW }] }));
  assert.equal((await admit(b, 'h')).kind, 'refused', 'the remembered refusal did not count between the rename and the union');
  assert.deepEqual(disk.refusedHosts(), ['g', 'h'], 'the union was not written');
  // B is closed before its next read; a third window that had read the newer file writes the union
  assert.notEqual((await admit(c, 'probe')).kind, 'refused');
  await b.keeper.commit({ kind: 'person', host: 'y', answer: 'no' });
  backing.values.set(KEY, []);
  b.view.sync();
  c.view.sync();
  assert.notEqual((await admit(c, 'probe')).kind, 'refused');
  disk.files.set('refused.json', textOf({ v: 1, gen: written.gen + 1, by: 'woke-up-too', refused: [{ host: 'g', utc: NOW }] }));
  assert.notEqual((await admit(c, 'probe')).kind, 'refused');
  assert.deepEqual(disk.refusedHosts(), ['g', 'h', 'y'], 'a window that saw the newer file did not write the union of all three refusals');
  // no window that saw it: the copy is gone too, the host is not refused (residual 5b, asserted so that it is seen)
  const d = new FakeDisk();
  const bk = new Backing();
  await windowOver(bk, d).keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  d.files.set('refused.json', textOf({ v: 1, gen: 9, by: 'woke-up', refused: [] }));
  bk.values.set(KEY, []);
  assert.notEqual((await admit(windowOver(bk, d), 'h')).kind, 'refused', 'residual 5b: nothing remembered and no copy');
});

test('A1-T15 (T15): the choices of the hosts list are the listed hosts and the hosts of the standings, the keeper\'s standing first', async () => {
  const refused: HostStanding = { host: 'h', answer: 'no', how: 'person', askedUtc: NOW };
  // an empty list, and a file that refuses `h`: the standings hold `h`, the list does not
  assert.deepEqual(choicesOf(listedHosts([], []), [refused]).map((one) => [one.host, one.standing?.answer]), [['h', 'no']]);
  // both hold it: the keeper's standing wins
  const asked = choicesOf(listedHosts([row('h', 'yes')], []), [refused]);
  assert.deepEqual(asked.map((one) => [one.host, one.standing?.answer]), [['h', 'no']]);
  // the host of a live terminal with no answer stays — over a list that can be read too — and the order is by code unit
  const mixed = choicesOf(listedHosts([row('z', 'yes'), 'junk'], ['q']), [refused]);
  assert.deepEqual(mixed.map((one) => one.host), ['h', 'q', 'z']);
  assert.equal(mixed.find((one) => one.host === 'q')?.standing, undefined);
  const readable = choicesOf(listedHosts([row('z', 'yes')], ['q', 'a']), [refused]);
  assert.deepEqual(readable.map((one) => one.host), ['a', 'h', 'q', 'z'], 'refused ∪ live ∪ stored, in code-unit order');
  // through the keeper: a refusal only in the file is among the standings
  const disk = new FakeDisk();
  const a = windowOver(new Backing(), disk);
  await a.keeper.commit({ kind: 'person', host: 'h', answer: 'no' });
  const b = windowOver(new Backing(), disk);
  const standings = await b.keeper.standings();
  assert.deepEqual(choicesOf(listedHosts(b.keeper.stored(), []), standings).map((one) => one.host), ['h'], 'a refusal that is only in the side file could not be chosen to be changed');
});

