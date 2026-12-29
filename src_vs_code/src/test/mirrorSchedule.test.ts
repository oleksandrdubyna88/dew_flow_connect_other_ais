import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ATTEMPTS, Clock, MirrorSchedule, Pending, WAITS_MS } from '../mirrorSchedule';
import { SyncOutcome } from '../serverSettingsSync';

/**
 * The settings mirror trying again, and saying when it stops.
 *
 * <p>Every case here is RUN. `MirrorSchedule` takes the sync, the timer and the reporters as
 * parameters for exactly that reason — a schedule tested by sleeping is slow when it passes and
 * flaky when it does not, and one tested by reading its source is not tested.</p>
 */

/** A clock whose timers fire only when a test says so, in the order they were armed. */
function heldClock(): Clock & { tick(): void; armed(): number; readonly waits: number[] } {
  const timers = new Map<number, () => void>();
  const waits: number[] = [];
  let next = 1;

  return {
    waits,
    later: (work, ms) => {
      waits.push(ms);
      timers.set(next, work);

      return next++;
    },
    stop: (pending: Pending) => {
      timers.delete(pending as number);
    },
    armed: () => timers.size,
    tick: () => {
      const [id, work] = [...timers][0] ?? [];
      assert.ok(work !== undefined, 'nothing is armed, so there is nothing to fire');
      timers.delete(id as number);
      work();
    },
  };
}

/** A sync that answers the given outcomes in order, and its last answer for ever after. */
function answering(...outcomes: readonly SyncOutcome[]): (() => Promise<SyncOutcome>) & { calls(): number } {
  let call = 0;
  const sync = async (): Promise<SyncOutcome> => {
    const answer = outcomes[Math.min(call, outcomes.length - 1)] as SyncOutcome;
    call += 1;

    return answer;
  };

  return Object.assign(sync, { calls: () => call });
}

/** Let every pending promise settle — the schedule awaits its sync before arming the next timer. */
const settle = async (): Promise<void> => {
  await Promise.resolve();
  await Promise.resolve();
  await Promise.resolve();
};

/** The four arguments, with the two reporters collecting what they were told. */
function scheduleFor(
  sync: () => Promise<SyncOutcome>,
  clock: Clock,
): {
  schedule: MirrorSchedule;
  readonly said: string[];
  readonly back: string[];
  readonly settled: string[];
} {
  const said: string[] = [];
  const back: string[] = [];
  const settled: string[] = [];

  return {
    said,
    back,
    settled,
    schedule: new MirrorSchedule(
      sync,
      clock,
      (outcome) => said.push(outcome),
      () => back.push('recovered'),
      (outcome) => settled.push(outcome),
    ),
  };
}

test('a lock that is busy every time reports ONCE, after the last attempt and not before', async () => {
  // Two halves, and a test with only one of them passes a broken build: asserting "it reports"
  // passes a build that reports on the first blip, and asserting "it tried three times" passes one
  // that never reports at all.
  const clock = heldClock();
  const sync = answering('busy');
  const { schedule, said } = scheduleFor(sync, clock);

  schedule.start();
  await settle();

  assert.equal(sync.calls(), 1);
  assert.deepEqual(said, [], 'nothing is said while there is still an attempt left');

  clock.tick();
  await settle();

  assert.equal(sync.calls(), 2);
  assert.deepEqual(said, [], 'nor after the second');

  clock.tick();
  await settle();

  assert.equal(sync.calls(), ATTEMPTS, 'three attempts, the first one counted');
  assert.deepEqual(said, ['busy'], 'and the report comes when there is nothing left to try');
  assert.equal(clock.armed(), 0, 'with no timer left ticking against a fault it cannot fix');
  assert.deepEqual(clock.waits, [...WAITS_MS], 'the waits are the ones the plan names, in order');
});
