import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import {
  
  blockedAfter
  ,
} from '../remoteAccountsRound';
import type { Memory } from '../remoteAccountsRound';
import type { DoorAnswer } from '../remotePermission';
import {
  OFF, READ_OK, accounts, callsOf, claudeFound, memoryOf, remembered, roundOf, usageCalls, world,
} from './roundFakes';

test('A3-T13: the door is asked before EVERY call, and its answer holds', async () => {
  const kinds: ReadonlyArray<readonly [Exclude<DoorAnswer, 'yes' | 'no-permission' | 'stopped'>, string]> = [['no', 'refused'], ['damaged', 'damaged'], ['waiting', 'unwritten']];
  for (const [answer, kind] of kinds) {
    const w = world({ hosts: ['a'], door: () => answer });
    const result = await roundOf(w, memoryOf(['a', remembered('a', 'x@example.test')]));
    assert.equal(w.calls.length, 0, `a host answered ${answer} was called`);
    assert.equal(result.memory.get('a')?.admission, kind, `${answer} was not kept in the host's memory`);
    assert.equal(result.memory.get('a')?.reading === undefined, answer === 'no', `${answer}: the reading of a host is dropped by a refusal and by nothing else`);
  }
  const all = world({ hosts: ['a', 'b', 'c'], door: () => 'waiting' });
  await roundOf(all);
  assert.equal(all.calls.length, 0, 'a window that could not save a refusal called a host');

  // `a` is read; after its call the door says `refused` for `b`: a "no" given during the round.
  const during = world({ hosts: ['a', 'b'], door: (host, _asked, w) => (host === 'b' && w.calls.length >= 1 ? 'no' : READ_OK) });
  const result = await roundOf(during, memoryOf(['b', remembered('b', 'x@example.test')]), 0, 'timer', OFF);
  assert.deepEqual(during.calls.map((call) => call.host), ['a'], 'a "no" given during a round did not stop the next call');
  assert.equal(result.memory.get('b')?.reading, undefined, 'a refusal kept the reading');

  // A later `read` clears the kept kind.
  const again = world({ hosts: ['a'] });
  const cleared = await roundOf(again, memoryOf(['a', { admission: 'not-asked' }]), 0, 'timer', OFF);
  assert.equal(cleared.memory.get('a')?.admission, undefined);
});

test('A3-T16: a usage read that went wrong is not repeated blindly', async () => {
  const wrong = (why: 'model-call' | 'format' | 'timeout', version: (round: number) => string) => {
    let round = 0;
    const w = world({ hosts: ['b'], reply: (_host, mode) => claudeFound('x@example.test', { version: version(round), usage: mode === 'claude-usage' ? { state: 'failed', why } : undefined }) });

    return { w, next: async (memory: Memory): Promise<ReturnType<typeof roundOf>> => { round += 1; return roundOf(w, memory, round); }, first: (): ReturnType<typeof roundOf> => roundOf(w, new Map(), 0) };
  };
  for (const why of ['model-call', 'format'] as const) {
    const run = wrong(why, (round) => (round < 4 ? '2.1.5' : '2.2.0'));
    let memory = (await run.first()).memory;
    assert.deepEqual(callsOf(run.w), ['b N', 'b U'], `${why}: the first usage read did not happen`);
    for (let round = 1; round < 4; round += 1) {
      memory = new Map((await run.next(memory)).memory);
    }
    assert.equal(usageCalls(run.w), 1, `${why}: a model call was made six times an hour`);
    await run.next(memory);
    assert.equal(usageCalls(run.w), 2, `${why}: a host that reports another version stayed blocked`);
  }
  const timeout = wrong('timeout', () => '2.1.5');
  await timeout.next((await timeout.first()).memory);
  assert.equal(usageCalls(timeout.w), 2, 'a timeout blocked the host');
  const reload = world({ hosts: ['b'], reply: accounts({ b: 'x@example.test' }) });
  await roundOf(reload, new Map());
  assert.equal(usageCalls(reload), 1, 'a reload (a new Memory) did not unblock the host');
  assert.equal(blockedAfter(claudeFound('x@example.test', { version: null, usage: { state: 'failed', why: 'model-call' } })) !== undefined, true, 'a reading with no version cannot be blocked');
  assert.equal(blockedAfter(claudeFound('x@example.test', { usage: { state: 'failed', why: 'timeout' } })), undefined);
});

// ───────────────── A3-T29, A3-T30: a Stop or a refusal while a call is held open ─────────────────
