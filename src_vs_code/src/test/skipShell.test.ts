import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Inspected } from '../modelKeys';
import {
  ADD,
  SKIP_SHELL_IDS,
  checkSkipShell,
  offered,
  type RepositoryLayer,
  type SkipShellSeams,
} from '../skipShell';

/**
 * The skip-shell check, over its seams (research/PLAN_the_chat_opens_from_a_terminal_E3.md, S3-T1…T8 and T12).
 *
 * <p>The road is pure: every effect — the layers of the setting, the offer, the notice, the write, the memory — is a fake that
 * records what it was asked and when. The write target (the user layer) belongs to the host and is held by `skipShellWiring.test.ts`.</p>
 */

const [ASK, GOTO] = SKIP_SHELL_IDS;
const BOTH = [...SKIP_SHELL_IDS];
const NOW = new Date('2026-11-16T08:00:00.000Z');

interface Fake {
  readonly seams: SkipShellSeams;
  readonly log: string[];
  readonly writes: (readonly string[])[];
  readonly asked: (readonly string[])[];
  readonly told: { readonly layer: RepositoryLayer; readonly ids: readonly string[] }[];
  readonly failures: string[];
  memory: unknown;
  /** The layers the next `inspect()` answers; a function is called per read, so the answer can change with the call number. */
  layers: (call: number) => Inspected | undefined;
}

/** A fake setting: `inspect` answers `layers(call)`, and `update` (unless it is made to reject) puts the value into the user layer. */
function fake(options: {
  readonly layers: (call: number) => Inspected | undefined;
  readonly answer?: string | undefined;
  readonly reject?: boolean;
  readonly applies?: boolean;
  readonly memory?: unknown;
}): Fake {
  const log: string[] = [];
  let reads = 0;
  let applied: readonly string[] | undefined;
  const state: Fake = {
    log,
    writes: [],
    asked: [],
    told: [],
    failures: [],
    memory: options.memory ?? [],
    layers: options.layers,
    seams: {
      inspect: () => {
        log.push('inspect');
        const read = state.layers(reads);
        reads += 1;

        return applied === undefined || options.applies === false ? read : { ...read, globalValue: applied };
      },
      ask: async (ids) => {
        log.push('ask');
        state.asked.push(ids);

        return options.answer;
      },
      tell: async (layer, ids) => {
        log.push('tell');
        state.told.push({ layer, ids });
      },
      update: async (next) => {
        log.push('update');
        state.writes.push(next);
        if (options.reject === true) {
          throw new Error('the settings file is read-only');
        }
        applied = next;
      },
      memory: {
        read: () => state.memory,
        write: async (next) => {
          log.push('remember');
          state.memory = next;
        },
      },
      failed: async (sentence) => {
        log.push('failed');
        state.failures.push(sentence);
      },
      now: () => NOW,
    },
  };

  return state;
}

test('S3-T5 the write uses the list as it is at the press', async () => {
  const grew = fake({ layers: (call) => ({ globalValue: call === 0 ? ['a'] : ['a', 'c'] }), answer: ADD });
  assert.equal(await checkSkipShell(grew.seams), 'added', 'the write did not end as added');
  assert.deepEqual(grew.writes, [['a', 'c', ASK, GOTO]], 'an entry the person added while the notice was open was lost');

  const done = fake({ layers: (call) => ({ globalValue: call === 0 ? ['a'] : ['a', ...BOTH] }), answer: ADD });
  assert.equal(await checkSkipShell(done.seams), 'added');
  assert.equal(done.writes.length, 0, 'ids the person had added by hand were written again');
  assert.deepEqual(offered(BOTH, done.memory), [], 'the ids found already there were not remembered as added');

  const moved = fake({ layers: (call) => (call === 0 ? { globalValue: ['a'] } : { globalValue: ['a'], workspaceValue: ['w'] }), answer: ADD });
  assert.equal(await checkSkipShell(moved.seams), 'nothing');
  assert.equal(moved.writes.length, 0, 'a workspace value that appeared while the notice was open was written over');
});
