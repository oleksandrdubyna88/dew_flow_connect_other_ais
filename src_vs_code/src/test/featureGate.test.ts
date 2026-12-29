import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { FEATURE_SINCE } from '../featureGate';
import { serverSettingsJson } from '../serverSettingsFile';
import { DEFAULTS, envBlock } from '../settingsShape';
import { DEFAULT_VENDORS, Vendor } from '../vendors';
import { vendorsEnv } from '../vendorsWire';

function rowsOf(json: string): readonly { id: string; feature?: unknown }[] {
  return JSON.parse(json) as { id: string; feature?: unknown }[];
}

// ---------------------------------------------------------------- the file

test('the tick crosses to the server only when it is TRUE', () => {
  const vendors: Vendor[] = [{ ...DEFAULT_VENDORS[0]!, feature: true }, DEFAULT_VENDORS[1]!];
  const rows = rowsOf(vendorsEnv(vendors, FEATURE_SINCE));

  assert.equal(rows.find((row) => row.id === 'codex')?.feature, true);
  assert.ok(!('feature' in rows.find((row) => row.id === 'antigravity')!), 'absent is the server’s NO; false would be noise');
});

test('ticking features on the shipped reviewers is written to the file — it is not "the defaults"', () => {
  // `envBlock` writes COAI_VENDORS only when the list differs from the shipped one. Two default rows
  // with one tick added are NOT the defaults: dropping them would leave the server reading absent,
  // which is NO, while the card shows the box ticked.
  const vendors: Vendor[] = [{ ...DEFAULT_VENDORS[0]!, feature: true }, DEFAULT_VENDORS[1]!];
  const env = envBlock(DEFAULTS, vendors, FEATURE_SINCE);

  assert.ok(env['COAI_VENDORS'] !== undefined, 'the tick never reached the settings file');
  assert.equal(rowsOf(env['COAI_VENDORS']).find((row) => row.id === 'codex')?.feature, true);
  // And the settings file the sync writes carries it too.
  const written = JSON.parse(serverSettingsJson(DEFAULTS, vendors, '0.56.1', FEATURE_SINCE)) as Record<string, string>;
  assert.ok(written['COAI_VENDORS']!.includes('"feature":true'));
  // The pristine list still writes nothing.
  assert.equal(envBlock(DEFAULTS, DEFAULT_VENDORS, FEATURE_SINCE)['COAI_VENDORS'], undefined);
});
