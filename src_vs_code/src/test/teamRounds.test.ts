import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { Usage } from '../teamServerApi';
import { teamRoundsBlock } from '../teamRounds';
import { pageTree } from './pageTree';

/**
 * The Team server's own round counts, read and drawn (story 5.2 of research/PLAN_every_round_is_counted.md).
 *
 * <p>An older server is judged by the SHAPE of its answer, never its status: today's server binds only `window`, so it
 * answers `?windows=5h,24h,week` with 200 and today's range — no `windows`, no count fields. Every test of "unavailable"
 * here is built on exactly that 200, never on a refusal.</p>
 */

const counts = (rounds: number, extra: Partial<Record<string, number>> = {}) => ({
  rounds,
  runsWithoutRound: 0,
  retries: 0,
  repairs: 0,
  followUps: 0,
  cancelled: 0,
  noBudget: 0,
  launchesByKind: { review: rounds },
  ...extra,
});

/** A newer server's company answer: its window, and the three round windows beside it. */
function newer(): Usage {
  const codex = (rounds: number, extra: Partial<Record<string, number>> = {}) => ({
    vendor: 'codex', runs: rounds * 4, failed: 0, tokensIn: 1, tokensOut: 1, seconds: 1, models: [], ...counts(rounds, extra),
  });
  const window = (name: string, rounds: number, extra: Partial<Record<string, number>> = {}) => ({
    window: name,
    fromUtc: '2026-10-11T07:00:01+00:00',
    toUtc: '2026-10-11T12:00:01+00:00',
    vendors: [codex(rounds, extra)],
    people: [{ email: 'dev@example.com', vendors: [codex(rounds, extra)] }],
  });

  return {
    window: 'week',
    vendors: [codex(40, { runsWithoutRound: 3, retries: 2, repairs: 1, followUps: 4, cancelled: 5, noBudget: 6 })],
    daily: { fromUtc: '', toUtc: '', days: [] },
    windows: [
      window('5h', 3),
      window('24h', 12),
      window('week', 40, { runsWithoutRound: 3, retries: 2, repairs: 1, followUps: 4, cancelled: 5, noBudget: 6 }),
    ],
  };
}

test('a hostile vendor id renders as text', () => {
  const hostile = newer();
  const evil = '<img src=x onerror=alert(1)>';
  const swapped = { ...hostile, windows: hostile.windows!.map((one) => ({ ...one, vendors: one.vendors.map((row) => ({ ...row, vendor: evil })) })) };

  const tree = pageTree(teamRoundsBlock(swapped, () => 'var(--c)'));

  assert.equal(tree.find((node) => node.tagName === 'IMG').length, 0);
  assert.match(tree.text(), /<img src=x/);
});
