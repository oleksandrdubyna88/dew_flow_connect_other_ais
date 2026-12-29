import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert';
import { test } from 'node:test';
import { Notice } from '../notice';
import { NotificationRecord } from '../notifications';
import {
  RUN_BUDGET,
  Suppressor,
  suppressor,
} from '../suppression';

/**
 * What the ledger keeps when something goes wrong a hundred thousand times.
 *
 * <p>The module under test is the one place in this feature where being WRONG is silent: a bound
 * that is too tight drops the records somebody needed and a bound that is too loose fills a disk,
 * and neither shows up in a screenshot. So the assertions here are about the file that results, not
 * about the internal counters that produce it.</p>
 */

const START = Date.UTC(2026, 8, 17, 9, 0, 0);

function complaint(over: Partial<Notice> = {}): Notice {
  return {
    as: 'warning',
    class: 'failure',
    source: 'serverSettingsSync',
    code: 'the-mirror-stood-down',
    title: 'The settings mirror stood down',
    ...over,
  };
}

/**
 * What one run would actually write, as a list of records.
 *
 * <p>The verdicts are turned back into the ledger the funnel would produce — the occurrence when it
 * is admitted, plus any meta-alert — because every promise this module makes is a promise about the
 * FILE. A test asserting on `verdict.write` would pass on a build that never wrote the storm.</p>
 */
function ledgerOf(
  bounds: Suppressor,
  notice: Notice,
  times: number,
  everyMs = 1_000,
  fromMs = START,
): NotificationRecord[] {
  const kept: NotificationRecord[] = [];
  for (let n = 0; n < times; n += 1) {
    const at = new Date(fromMs + n * everyMs);
    const verdict = bounds.admit(notice, at);
    if (verdict.write) {
      kept.push({
        utc: at.toISOString(),
        class: notice.class,
        source: notice.source,
        code: notice.code,
        ...(notice.subject === undefined ? {} : { subject: notice.subject }),
        seq: verdict.seq,
      });
    }
    if (verdict.storm !== undefined) {
      kept.push(verdict.storm);
    }
  }

  return kept;
}

const occurrences = (kept: readonly NotificationRecord[]): NotificationRecord[] =>
  kept.filter((record) => record.class !== 'storm');

const storms = (kept: readonly NotificationRecord[]): NotificationRecord[] =>
  kept.filter((record) => record.class === 'storm');

test('a loop churning distinct subjects is stopped by the run budget, which eviction cannot reset', () => {
  // The hole the plan named and did not close. Its budget charged repeats of a `(code, subject)`;
  // an evicted key returns looking like a first occurrence, a first occurrence is never charged, so
  // the loop wrote for ever. The budget is charged against each CODE's first instead — a finite set
  // that is never evicted.
  const bounds = suppressor('r', 1);
  const kept: NotificationRecord[] = [];
  for (let n = 0; n < RUN_BUDGET * 3; n += 1) {
    kept.push(...ledgerOf(bounds, complaint({ class: 'refusal', subject: `path-${n}` }), 1));
  }

  assert.equal(occurrences(kept).length, RUN_BUDGET + 1, 'the budget, plus the code\u2019s free first');
  assert.equal(storms(kept).length, 1, 'said once, not once per refused record');
  assert.equal(storms(kept)[0]?.bound, RUN_BUDGET);
});
