import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { readRemote } from '../remoteFrame';
import { RemoteCall } from '../remoteScript';

/**
 * The parser of what a VM answers (E2.S2, C2): `readRemote` turns the frame of marker lines and data lines into ONE arm of
 * `RemoteRead`. Pure — the frames are typed out here; `remoteScriptRuns.test.ts` feeds it what the REAL script prints.
 *
 * <p>Each negative row changes ONE thing of a fixture the parser accepts (asserted first: `REG()` gives a `found`), so a
 * red names the thing that was changed and not an accident of the fixture.</p>
 */

const S = 'small-tasks';
const ID = '0b2e6a52-1f6c-4d0e-8a43-1c9d1d5e7f10';
const ID2 = '7c1d44b0-2a9e-4c55-9b3e-5f0a8e2d6c21';
const CALL: RemoteCall = { kind: 'session', session: S };
const KB = '/home/git/knowledge_base';

const ok = (stdout: string): { code: number; stdout: string } => ({ code: 0, stdout });
const frame = (...lines: readonly string[]): string => ['COAI-BEGIN 1', ...lines, 'COAI-END', ''].join('\n');
/** Data lines: each line of the text with the `:` the script puts before it. */
const data = (...lines: readonly string[]): string[] => lines.map((line) => `:${line}`);

/** The `why` values this file has reached — compared with every key of `UNREADABLE_SAID` by the last test. */
const reached = new Set<string>();

/** A registry file that IS valid; each test changes one field of it. */
function REG(over: Readonly<Record<string, unknown>> = {}): string {
  return JSON.stringify({ pid: 2000, sessionId: ID, cwd: KB, name: 'kb', procStart: '41288', status: 'busy', ...over });
}

/** Two panes, each with one `claude`; `names` says each registry (`undefined` = `none`). */
function twoPanes(first: string | undefined, second: string | undefined, tail: readonly string[]): string {
  const part = (pane: string, pid: number, registry: string | undefined): string[] => [
    `COAI-PANE 0.${pane} %${Number(pane) + 1} ${pid - 1000}`,
    `COAI-CLAUDE 0.${pane} ${pid} 5`,
    ...(registry === undefined ? [`COAI-REGISTRY ${pid} none`] : [`COAI-REGISTRY ${pid} ok`, ...data(registry)]),
  ];

  return frame(...part('0', 2000, first), ...part('1', 2001, second), ...tail);
}

const regA = (): string => REG({ pid: 2000, sessionId: ID, cwd: '/home/git/a', name: 'A', procStart: undefined });
const regB = (): string => REG({ pid: 2001, sessionId: ID2, cwd: '/home/git/b', name: 'B', procStart: undefined });

test('S2-T32: several panes or processes are a list', () => {
  const two = readRemote(ok(twoPanes(regA(), regB(), [])), CALL);
  assert.deepEqual(two, {
    kind: 'ambiguous',
    why: 'panes',
    candidates: [
      { pane: '0.0', pid: 2000, sessionId: ID, name: 'A', cwd: '/home/git/a' },
      { pane: '0.1', pid: 2001, sessionId: ID2, name: 'B', cwd: '/home/git/b' },
    ],
    unnamed: 0,
  }, 'a two-pane session was read without a choice');

  const twoProcesses = frame(
    'COAI-PANE 0.0 %1 1000',
    'COAI-CLAUDE 0.0 2000 5', 'COAI-REGISTRY 2000 ok', ...data(regA()),
    'COAI-CLAUDE 0.0 2001 6', 'COAI-REGISTRY 2001 none',
  );
  assert.deepEqual(readRemote(ok(twoProcesses), CALL), {
    kind: 'ambiguous', why: 'processes', candidates: [{ pane: '0.0', pid: 2000, sessionId: ID, name: 'A', cwd: '/home/git/a' }], unnamed: 1,
  });

  const none = frame('COAI-PANE 0.0 %1 1000', 'COAI-PANE 0.1 %2 1001');
  assert.deepEqual(readRemote(ok(none), CALL), { kind: 'ambiguous', why: 'panes', candidates: [], unnamed: 0 });
  // A candidate whose registry file is not right is unnamed, not dropped and not a fault of the whole answer.
  const bad = readRemote(ok(twoPanes(regA(), '{not json', [])), CALL);
  assert.ok(bad.kind === 'ambiguous' && bad.candidates.length === 1 && bad.unnamed === 1);
  assert.deepEqual(readRemote(ok(frame('COAI-PANE 0.0 %1 1000', 'COAI-CLAUDE 0.1 2000 5', 'COAI-REGISTRY 2000 none')), CALL), { kind: 'unreadable', why: 'frame' }, 'a claude on a pane that was never listed');
  reached.add('frame');
});
