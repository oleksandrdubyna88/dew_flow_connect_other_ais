import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  ChildRecord,
  afterSweep,
  filesToSweep,
  NEAR_ENOUGH_MS,
  killOutcome,
  namesOf,
  parseLedger,
  safeImage,
  settled,
  verifyAndKill,
  worthAsking,
} from '../chatLedger';

/**
 * The ledger that stops a force-killed editor from leaving an authenticated CLI running.
 *
 * <p>Every rule here is about the ONE dangerous thing this feature does: end a process that a file
 * says was ours. The launcher's own comment explains why that is dangerous — a pid is not an
 * identity and Windows hands used numbers out again — and these are the tests that make it safe.</p>
 */

const ours: ChildRecord = { pid: 4242, image: 'agy.exe', startedMs: 1_700_000_000_000 };

test('an image name that could not appear in a command is never put in one', () => {
  // It comes from a reviewer's `executablePath`, which is a person's own text, and the
  // verify-and-kill command carries it. A file name has no business holding a quote.
  for (const bad of ["agy'.exe", 'agy" ; calc', 'a b.exe', 'agy$x', '', '..', "'"]) {
    assert.strictEqual(safeImage(bad), false, `it would have put this in a script: ${bad}`);
  }
  for (const fine of ['agy.exe', 'codex.cmd', 'claude', 'node-22.exe', 'a_b+c.exe']) {
    assert.strictEqual(safeImage(fine), true, `it refused an ordinary name: ${fine}`);
  }
  assert.deepStrictEqual([...worthAsking([{ ...ours, image: "a'b" }], ours.startedMs)], []);
});

test('the command checks all three facts and ends a TREE, in one invocation', () => {
  // One invocation, because a query followed by a kill is a window in which the verified process can
  // exit and its number be handed on — and small windows around killing are the thing this module
  // exists to close. A tree, because a Windows shim is `cmd.exe` running the real program.
  const command = verifyAndKill(ours);

  assert.match(command, /ProcessId=4242/, 'the pid is not in the query');
  assert.match(command, /\$p\.Name -eq 'agy\.exe'/, 'the image is not compared');
  assert.match(command, new RegExp(`Abs\\(\\$started - ${ours.startedMs}\\)`), 'the start time is not compared');
  assert.match(command, new RegExp(`-le ${NEAR_ENOUGH_MS}`), 'the tolerance is not the documented one');
  assert.match(command, /taskkill \/pid 4242 \/t \/f/, 'only the top process would be ended');
  assert.match(command, /Get-CimInstance/, 'Get-Process reports a name with no extension');
  // The epoch conversion happens in PowerShell, so no date format, locale or time zone crosses over.
  assert.match(command, /TotalMilliseconds/);
});

test('anything else is unknown — and unknown kills nothing and KEEPS the record', () => {
  // The direction this whole module errs in. An entry nobody could ask about is retried at the next
  // activation, because dropping it is how an orphan becomes permanent.
  for (const [code, said] of [[1, 'killed'], [0, ''], [0, 'Get-CimInstance : access denied'], [0, 'huh']] as const) {
    assert.strictEqual(killOutcome(code, said), 'unknown', `it read a verdict out of: ${code} / ${said}`);
  }
  assert.strictEqual(settled('unknown'), false);
  for (const outcome of ['killed', 'not ours', 'gone'] as const) {
    assert.strictEqual(settled(outcome), true);
  }
});

test('a ledger a force-kill left half-written is no ledger, not a crash at activation', () => {
  // This file is read while the extension is starting. A half-written line is exactly the shape the
  // failure it exists for leaves behind, and it must cost at most one missed tidy-up.
  for (const junk of ['', '[{"pid":42', 'null', '"a string"', '{}', '[1,2,3]']) {
    assert.deepStrictEqual([...parseLedger(junk)], [], `it read something out of: ${junk}`);
  }
});

test('a row missing any of the three facts is not a row worth killing on', () => {
  const text = JSON.stringify([
    { pid: 0, image: 'agy.exe', startedMs: 1 },
    { pid: -3, image: 'agy.exe', startedMs: 1 },
    { pid: 1.5, image: 'agy.exe', startedMs: 1 },
    { pid: 7, image: '', startedMs: 1 },
    { pid: 8, image: 'agy.exe' },
    { pid: 9, image: 'agy.exe', startedMs: 'soon' },
    ours,
  ]);

  assert.deepStrictEqual([...parseLedger(text)], [ours]);
});

test('a taskkill that was REFUSED is not a kill, and keeps the record', () => {
  // It used to print "killed" whatever taskkill did, so an access-denied refusal struck out the
  // record and left the process running — the exact outcome this module exists to prevent.
  assert.match(verifyAndKill(ours), /LASTEXITCODE/, 'the kill reports success without checking it');
  assert.strictEqual(killOutcome(0, 'refused'), 'unknown');
  assert.strictEqual(settled(killOutcome(0, 'refused')), false, 'a refused kill struck out its record');
});

test('a file whose owner is still running is not opened at all', () => {
  // The whole reason the owner's pid is in the name. Opening it would mean verifying processes that
  // really ARE this extension's — every check would pass — and killing a conversation somebody is
  // reading in another VS Code window.
  const alive = (pid: number): boolean => pid === 200;
  const files = filesToSweep(
    ['chat-children-100.json', 'chat-children-200.json', 'chat-children-300.json', 'settings.json'],
    300,
    alive,
  );

  assert.deepStrictEqual([...files], [{ name: 'chat-children-100.json', owner: 100 }]);
});

test('a ledger is removed only when everything in it was asked AND answered', () => {
  const record = { pid: 1, image: 'agy.exe', startedMs: 5 };

  assert.strictEqual(afterSweep([], true), 'remove');
  // Something nobody could resolve, or a sweep that ran out of time: the file stays, because one
  // kept too long costs a few hundred bytes and one removed too early costs a process nobody can find.
  assert.strictEqual(afterSweep([record], true), 'rewrite');
  assert.strictEqual(afterSweep([], false), 'rewrite');
  assert.strictEqual(afterSweep([record], false), 'rewrite');
});

test('a process answers to its comm and to the first two words of its command line, and to nothing else', () => {
  // A native binary: argv[0] is its own path. A shebang script: the kernel runs the interpreter, so
  // argv[0] is the interpreter and the name we recorded is at argv[1] — measured, and the reason
  // this takes two positions rather than one.
  assert.deepStrictEqual(namesOf('claude', ['/usr/bin/claude', '--print']), ['claude']);
  assert.deepStrictEqual(
    namesOf('sh', ['/bin/sh', '/mnt/c/Users/x/AppData/Roaming/npm/codex', 'exec']),
    ['sh', 'codex'],
  );
  // And it stops at two: an argument that happens to be a vendor's name is an argument.
  assert.deepStrictEqual(namesOf('python3', ['/usr/bin/python3', 'job.py', 'codex']), ['python3', 'job.py']);
});
