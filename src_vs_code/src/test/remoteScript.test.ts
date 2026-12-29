import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import test from 'node:test';
import {
  RemoteCall,
  operandsOf,
  shQuoted,
} from '../remoteScript';

/**
 * The operands (C2a), their quoting for the remote login shell, and the text of the script that is sent (E2.S2).
 *
 * <p>The behaviour of the script is `remoteScriptRuns.test.ts`, which runs it with a real `sh`. This file holds the three things
 * that need no process but one `sh -c`: the grammar of what is asked, the quoting that makes each operand ONE word for a
 * shell, and the shape of the script's own text (a scan, each rule with a companion that proves the scan sees what it scans).</p>
 */

const S = 'small-tasks';
const ID = '0b2e6a52-1f6c-4d0e-8a43-1c9d1d5e7f10';

/** A real `sh`, or the reason there is none. On the Linux runner of CI a missing `sh` is a failure, never a skip (S2-T44). */
function shAvailable(): string | undefined {
  const probe = spawnSync('sh', ['-c', 'exit 0']);

  return probe.error === undefined ? undefined : 'no POSIX sh on this machine';
}

const needsSh = (): string | undefined => {
  const missing = shAvailable();
  if (missing !== undefined && process.env['CI'] === 'true' && process.platform === 'linux') {
    assert.fail(`${missing}: on the Linux runner of CI the sh tests MUST run (S2-T44)`);
  }

  return missing;
};

/** What `sh -c "printf '%s\n' <quoted words>"` prints: each word on a line, if and only if each was ONE literal word. */
function printedByShell(words: readonly string[]): string {
  const run = spawnSync('sh', ['-c', `printf '%s\\n' ${words.map(shQuoted).join(' ')}`], { encoding: 'utf8' });
  assert.equal(run.status, 0, `the shell did not even parse the command: ${run.stderr}`);

  return run.stdout;
}

const HOSTILE: readonly string[] = [
  '$(id)', '`id`', ';', '|', '&', '*', '~', ' ', '\t', '"', "'", '\\', '--', '-', '$HOME', '${HOME}', '$((1+1))', '!', '#', '(', ')',
  '{a,b}', '<x', '>x', "it's", "'; id; '", '"; id; "', 'a b  c', '*/*', '', 'é',
  // RIGHT-TO-LEFT OVERRIDE, built from its number: a literal one is the Trojan Source shape (src_bugs scans for it).
  String.fromCodePoint(0x202e),
];

test('S2-T4: every operand reaches the remote shell as ONE literal word (a real sh -c)', (context) => {
  const missing = needsSh();
  if (missing !== undefined) {
    context.skip(missing);

    return;
  }
  const calls: readonly RemoteCall[] = [
    { kind: 'session', session: S },
    { kind: 'id', session: S, id: ID },
    { kind: 'titles', session: S, folders: ['-home-git-kb', 'C--Users-x', 'a.b_c-d'] },
  ];
  for (const call of calls) {
    const words = operandsOf(call);
    assert.equal(printedByShell(words), words.map((word) => `${word}\n`).join(''), `${call.kind}: an operand was not one literal word`);
  }
  assert.ok(HOSTILE.length >= 25, 'the fixture has fewer than the 25 hostile strings of M-Q1');
  assert.equal(printedByShell(HOSTILE), HOSTILE.map((word) => `${word}\n`).join(''), 'a hostile string was not printed exactly: $(id) would be run');
});
