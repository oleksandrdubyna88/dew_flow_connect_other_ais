import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { ROOT_ANSWER_LIFETIME_MS, type FilePresence } from '../pathFamily';
import { PathProbes } from '../pathProbes';

/**
 * The bounded probes (research/PLAN_paths_per_side.md E5.1, the cadence consultant's amendment): every probe has a deadline
 * that answers `unknown`, at most one probe is outstanding per path however many renders and expiries pass, an unknown
 * answer is never kept as fresh, and a share that comes back clears the finding without any settings edit.
 */

/** A disk whose answers a test hands out by hand — a path with no answer yet is a probe that has not settled. */
function disk(): { readonly stat: (path: string) => Promise<FilePresence>; answer(path: string, said: FilePresence): void; asked(): readonly string[] } {
  const waiting = new Map<string, ((said: FilePresence) => void)[]>();
  const asked: string[] = [];

  return {
    stat: (path) => {
      asked.push(path);

      return new Promise((resolve) => { waiting.set(path, [...(waiting.get(path) ?? []), resolve]); });
    },
    answer: (path, said) => {
      for (const resolve of waiting.get(path) ?? []) {
        resolve(said);
      }
      waiting.set(path, []);
    },
    asked: () => asked,
  };
}

/** A clock and timers a test advances by hand. */
function clock(): { now(): number; later(work: () => void, ms: number): void; advance(ms: number): void } {
  let at = 1_000_000;
  let timers: { readonly due: number; readonly work: () => void }[] = [];

  return {
    now: () => at,
    later: (work, ms) => { timers = [...timers, { due: at + ms, work }]; },
    advance: (ms) => {
      at += ms;
      const due = timers.filter((one) => one.due <= at);
      timers = timers.filter((one) => one.due > at);
      for (const one of due) {
        one.work();
      }
    },
  };
}

const tick = (): Promise<void> => new Promise((resolve) => { setImmediate(resolve); });

test('a never-settling share beside a missing local folder: the local finding publishes, and the share stays ONE probe however many renders and expiries pass', async () => {
  const d = disk();
  const c = clock();
  const probes = new PathProbes(d.stat, { now: c.now, later: c.later });

  // Six renders, each asking about both paths, with the answer lifetime passing twice in between.
  for (let render = 0; render < 6; render += 1) {
    probes.presence('//nas/share', 'folder');
    probes.presence('D:\\old-project', 'folder');
    c.advance(ROOT_ANSWER_LIFETIME_MS + 1);
  }
  d.answer('D:\\old-project', 'absent');
  await tick();

  assert.equal(probes.presence('D:\\old-project', 'folder'), 'absent', 'the local folder\'s answer was held behind the stalled share');
  assert.equal(probes.presence('//nas/share', 'folder'), 'pending', 'a probe that has not answered is not an answer');
  assert.equal(d.asked().filter((one) => one === '//nas/share').length, 1, 'the share was asked more than once while its first probe was still running');
  assert.equal(probes.outstandingProbes(), 1, 'only the share is still being asked');
});
