import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ProcEntry, endIfOursPosix } from '../chatOrphans';
import { ChildRecord } from '../chatLedger';

/**
 * Ending a vendor CLI a force-kill left behind, on the side that is not Windows.
 *
 * <p>The Windows half asks its three facts and kills inside one PowerShell command and is not tested,
 * because faking a PowerShell round trip costs more than it proves. This half had no such excuse: it
 * reads two files and sends one signal, so both are injected and every branch is a test — including
 * the ones a real machine would only produce by accident, like a pid that dies between the read and
 * the signal.</p>
 *
 * <p>`'unknown'` is the outcome that KEEPS a row and asks again. Everything here turns on which
 * failures are allowed to be it: too many and an orphan is immortal, too few and a row is struck out
 * over a process still running.</p>
 */

const RECORD: ChildRecord = { pid: 4242, image: 'codex', startedMs: 1_789_000_000_000 };

/** The kernel's own field 22 for the fixture, as the pre-signal re-read would return it. */
const TICKS = 430830;

const found = (names: readonly string[], startedMs = RECORD.startedMs, startTicks = TICKS): ProcEntry =>
  ({ kind: 'found', names, startedMs, startTicks });

/** The re-read immediately before the signal, agreeing by default. */
const sameProcess = async (): Promise<number> => TICKS;

test('a namesake started at another time is not ours, however well the name matches', async () => {
  const killed: number[] = [];
  const longAfter = RECORD.startedMs + 60_000;

  const outcome = await endIfOursPosix(RECORD, async () => found(['codex'], longAfter), (pid) => {
    killed.push(pid);
  });

  assert.strictEqual(outcome, 'not ours');
  assert.deepStrictEqual(killed, [], 'a pid the kernel had recycled onto a namesake was killed');
});

test('a start time nobody could read keeps the row rather than striking it out', async () => {
  // The sharpest finding of the code round. `startedAtMs` answers -1 when either half is missing —
  // an unparsable /proc, a permission — and reading that as "not ours" SETTLES the record, which
  // would leave a running orphan with nothing to find it by ever again. Unknown asks again.
  const killed: number[] = [];

  const outcome = await endIfOursPosix(RECORD, async () => found(['codex'], -1), (pid) => {
    killed.push(pid);
  }, sameProcess);

  assert.strictEqual(outcome, 'unknown');
  assert.deepStrictEqual(killed, []);
});

test('a pid re-created between the check and the signal is not killed', async () => {
  // What is left of the pid-reuse race after it was narrowed as far as Node allows: the identity is
  // re-read immediately before the signal, and the comparison is the kernel's own tick count rather
  // than the ten-second tolerance `stillOurs` has to work to.
  const killed: number[] = [];

  const outcome = await endIfOursPosix(RECORD, async () => found(['codex']), (pid) => {
    killed.push(pid);
  }, async () => TICKS + 1);

  assert.strictEqual(outcome, 'not ours');
  assert.deepStrictEqual(killed, [], 'a process the kernel had put on that pid since was killed');
});

test('a tree kill whose group or descendant signal was REFUSED is not "killed": the row is kept, and the sweep says why', async () => {
  const warned: string[] = [];
  const realWarn = console.warn;
  console.warn = (line: unknown) => { warned.push(String(line)); };
  try {
    const outcome = await endIfOursPosix(RECORD, async () => found(['codex']), () => ['kill EPERM'], sameProcess);

    assert.strictEqual(outcome, 'unknown', 'a refused tree was reported as ended, and its row struck out');
    assert.match(warned.join('\n'), /pid 4242.*not fully ended.*kill EPERM/u);
  } finally {
    console.warn = realWarn;
  }
});
