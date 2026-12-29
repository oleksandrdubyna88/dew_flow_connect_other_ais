import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { teamGaugeBlock, type GaugeBlockView } from '../teamGauge';
import type { CatalogVendor, GaugeReading } from '../teamServerApi';

/**
 * The Team server tab's gauge block (story 6.2 of research/PLAN_every_round_is_counted.md): per vendor whose account the
 * server read, the vendor's own windows from the CATALOG, and beside them each window's rounds per 1 % from the USAGE
 * answer — the figure, or why there is none — and, when a price is typed and the figure is shown, the plan's share.
 * Both answers are a stranger's: every field is read by hand, and absent is never zero.
 */

const NOW = Date.parse('2026-10-12T12:00:00Z');

const READING: GaugeReading = {
  observedUtc: '2026-10-12T11:48:00+00:00', planType: 'prolite', rateLimitReachedType: '', ordinaryUsageAllowed: true,
  resetCreditsAvailable: null, stale: false,
  windows: [{ limitId: 'codex', kind: 'primary', usedPercent: 37, windowDurationMins: 10080, resetsAtUtc: '2026-10-15T07:00:00Z' }],
};

function vendor(id: string, gauge?: GaugeReading): CatalogVendor {
  return { id, runtime: id, models: [], slots: { total: 1, ready: 1, coolingDown: 0, needsSignIn: 0, ...(gauge === undefined ? {} : { gauge }) } };
}

const HIDDEN = {
  vendor: 'codex', limitId: 'codex', windowMins: 10080, roundsPerPercent: null, intervals: 0,
  unavailable: 'consumer-not-counted', missingConsumer: 'direct-codex-use',
};

function view(over: Partial<GaugeBlockView> = {}): GaugeBlockView {
  return {
    serverId: 'ts', vendors: [vendor('codex', READING), vendor('antigravity')], usage: { gauges: [HIDDEN] }, prices: {},
    now: NOW, palette: () => '#123', timeZone: 'UTC', ...over,
  };
}

test('every word from the wire is escaped', () => {
  const html = teamGaugeBlock(view({ vendors: [vendor('<b>x</b>', { ...READING, windows: [{ ...READING.windows[0]!, limitId: '<i>y</i>' }] })] }));

  assert.doesNotMatch(html, /<b>x<\/b>|<i>y<\/i>/);
});
